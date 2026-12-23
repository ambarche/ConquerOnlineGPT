using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// The signed list of an update. Both programs hold this file: the server program writes and signs the list, the launcher
// reads it. Lines: header, client, version, one "size|SHA256|path" for each file, and the signature of all lines before it.
internal sealed class UpdateFile
{
    internal readonly string Path, Hash;
    internal readonly long Size;
    internal UpdateFile(string path,string hash,long size) { Path=path; Hash=hash; Size=size; }
}

internal sealed class UpdateList
{
    internal const int Port=18765, MaxBytes=8388608;
    internal const long MaxFile=1073741824;
    internal const string ListName="updates.txt", FilePrefix="files/", Unfinished=".update-new", Before="update-before", State="update-state";
    const string Header="CLASSIC-EVOLUTION-UPDATE 1", SignatureLine="signature=";
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);

    internal long Version;
    internal readonly Dictionary<string,UpdateFile> Files=new Dictionary<string,UpdateFile>(StringComparer.OrdinalIgnoreCase);

    // Files that the game writes itself: settings, logs and screenshots of the player. The launcher does not check them
    // (see OriginalBaseline.cs, where each name comes from) and no update may touch them.
    internal static bool WrittenByGame(string relative)
    {
        return Regex.IsMatch(relative,
            @"\A(ini\\(GameSetup|MsgBoxEx|GuiSetup|chatSetup|CHATGUI)\.ini|(debug|leavewordsystem)\.log|debug\\[^\\]+\.(log|dmp)|Log\\([^\\]+\\)?[0-9]+\\setup\.ini|Log\\[^\\]+\\[0-9]+\\CHAT\\[^\\]+\.(log|txt|dat)|temp\\Slient_[0-9]+\.tmp|screenshot\\[^\\]+\.(bmp|jpg|png|tga))\z",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }

    // Null when an update may bring this file, otherwise the reason.
    internal static string Refusal(string relative)
    {
        if(relative.Length==0 || relative.Length>180) return "the path is empty or too long";
        foreach(string part in relative.Split('\\'))
            if(part.Length==0 || part.TrimEnd(' ','.')!=part || part.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                Regex.IsMatch(part,@"~[0-9]|\A(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|\z)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
                return "the path is not a plain path inside the game folder";
        if(WrittenByGame(relative) || relative.StartsWith("screenshot\\",StringComparison.OrdinalIgnoreCase)) return "it belongs to the player";
        // Windows checks these by exact hash or signature, and the launcher knows only the address and version it was built for.
        if(Regex.IsMatch(relative,@"\.(exe|dll|ocx|drv|sys|ax|cpl|scr|com|pif|bat|cmd|ps1|vbs|vbe|js|jse|wsf|wsh|hta|msi|lnk|url)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) ||
            relative.Equals("Server.dat",StringComparison.OrdinalIgnoreCase) || relative.Equals("version.dat",StringComparison.OrdinalIgnoreCase))
            return "a program, Server.dat and version.dat come only with a new launcher";
        if(relative.EndsWith(Unfinished,StringComparison.OrdinalIgnoreCase) || relative.Split('\\')[0].Equals(Before,StringComparison.OrdinalIgnoreCase) ||
            relative.Split('\\')[0].Equals(State,StringComparison.OrdinalIgnoreCase)) return "the name is used while an update is installed";
        return null;
    }

    // All lines before the signature.
    internal static byte[] Body(long version,IEnumerable<UpdateFile> files)
    {
        var text=new StringBuilder(Header+"\nclient=5987\nversion="+version.ToString(CultureInfo.InvariantCulture)+"\n");
        foreach(var file in files) text.Append(file.Size.ToString(CultureInfo.InvariantCulture)).Append('|').Append(file.Hash).Append('|').Append(file.Path).Append('\n');
        return Utf8.GetBytes(text.ToString());
    }
    internal static byte[] Join(byte[] body,byte[] signature)
    {
        byte[] end=Utf8.GetBytes(SignatureLine+Convert.ToBase64String(signature)+"\n");
        var all=new byte[body.Length+end.Length];
        body.CopyTo(all,0); end.CopyTo(all,body.Length);
        return all;
    }

    static void Require(bool valid) { if(!valid) throw new InvalidDataException("The update list is damaged."); }

    // Nothing in the list is looked at before its signature fits the public key.
    internal static UpdateList Read(byte[] bytes,string publicKey)
    {
        Require(bytes.Length>2 && bytes.Length<=MaxBytes && bytes[bytes.Length-1]==10);
        int start=Array.LastIndexOf(bytes,(byte)10,bytes.Length-2)+1;
        var body=new byte[start]; Array.Copy(bytes,body,start);
        bool signed=false;
        try
        {
            string last=Utf8.GetString(bytes,start,bytes.Length-start-1);
            if(last.StartsWith(SignatureLine,StringComparison.Ordinal))
                using(var rsa=new RSACryptoServiceProvider())
                {
                    rsa.PersistKeyInCsp=false;
                    rsa.ImportCspBlob(Convert.FromBase64String(publicKey));
                    signed=rsa.VerifyData(body,"SHA256",Convert.FromBase64String(last.Substring(SignatureLine.Length)));
                }
        }
        catch(FormatException) { }
        catch(ArgumentException) { }
        catch(CryptographicException) { }
        if(!signed) throw new InvalidDataException("The update list is not signed by the owner of the server.");

        string[] lines;
        try { lines=Utf8.GetString(body).Split('\n'); } // the last one is empty
        catch(ArgumentException) { throw new InvalidDataException("The update list is damaged."); }
        var list=new UpdateList();
        Require(lines.Length>4 && lines[0]==Header && lines[1]=="client=5987" && lines[2].StartsWith("version=",StringComparison.Ordinal) &&
            Int64.TryParse(lines[2].Substring(8),NumberStyles.None,CultureInfo.InvariantCulture,out list.Version) && list.Version>0);
        for(int i=3;i<lines.Length-1;i++)
        {
            string[] fields=lines[i].Split(new[]{'|'},3);
            long size=0;
            Require(fields.Length==3 && Int64.TryParse(fields[0],NumberStyles.None,CultureInfo.InvariantCulture,out size) && size>0 && size<=MaxFile &&
                Regex.IsMatch(fields[1],@"\A[0-9A-F]{64}\z") && !list.Files.ContainsKey(fields[2]));
            string refusal=Refusal(fields[2]);
            if(refusal!=null) throw new InvalidDataException("The update has a file that is not allowed: "+fields[2]);
            list.Files.Add(fields[2],new UpdateFile(fields[2],fields[1],size));
        }
        return list;
    }
}
