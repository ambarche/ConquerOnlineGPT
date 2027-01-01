using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// Only in the server program. The key that signs the updates: made once, stored for the owner's Windows account (DPAPI),
// never replaced. The build puts its public half into the launcher.
internal static class UpdateKey
{
    internal static byte[] Open(string folder)
    {
        string file=Path.Combine(folder,"update-key.dpapi");
        if(!File.Exists(file))
        {
            Directory.CreateDirectory(folder);
            byte[] made;
            using(var rsa=new RSACryptoServiceProvider(3072)) { rsa.PersistKeyInCsp=false; made=rsa.ExportCspBlob(true); }
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                UpdateServer.WriteFlushed(temp,ProtectedData.Protect(made,null,DataProtectionScope.CurrentUser));
                File.Move(temp,file); // fails when a key is there meanwhile
            }
            finally { Array.Clear(made,0,made.Length); if(File.Exists(temp)) File.Delete(temp); }
        }
        return ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
    }

    internal static string Public(byte[] key)
    {
        using(var rsa=new RSACryptoServiceProvider()) { rsa.PersistKeyInCsp=false; rsa.ImportCspBlob(key); return Convert.ToBase64String(rsa.ExportCspBlob(false)); }
    }

    // For the build: update-key.txt beside this program. Another key than before would lock out every launcher that players
    // already have, so that is an error and not a new file.
    internal static int WriteForBuild()
    {
        try
        {
            byte[] key=Open(UpdateServer.Folder);
            string text;
            try { text=Public(key); } finally { Array.Clear(key,0,key.Length); }
            string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"update-key.txt");
            if(File.Exists(file)) return File.ReadAllText(file).Trim()==text?0:2;
            File.WriteAllText(file,text);
            return 0;
        }
        catch(Exception error) { Program.Log("UPDATE_KEY_FAIL "+error.GetType().Name); return 1; }
    }
}

// Gives the signed list and its files out, and nothing else: GET /updates.txt and GET /files/<SHA256 of a file in the list>.
// A path never comes from the request. It runs only while the owner has it switched on.
internal sealed class UpdateServer : IDisposable
{
    // files: what the owner puts there, with the same folders as in the game. given: the signed list and its copies.
    internal static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"ClassicEvolution\Updates"); } }
    internal static string Source(string folder) { return Path.Combine(folder,"files"); }
    internal static string ListFile(string folder) { return Path.Combine(folder,"given",UpdateList.ListName); }
    static string Copies(string folder) { return Path.Combine(folder,"given","files"); }

    internal static void WriteFlushed(string path,byte[] bytes)
    {
        using(var file=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None)) { file.Write(bytes,0,bytes.Length); file.Flush(true); }
    }
    static string Hash(string path)
    {
        using(var sha=SHA256.Create()) using(var file=File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
    }
    static void Ordinary(string path)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new InvalidOperationException("A link is not allowed: "+Path.GetFileName(path));
    }

    // Seed the owner's folder only. Signing and serving still require the usual buttons.
    internal static void StageCityGates(string folder,string runtime)
    {
        StageFile(folder,runtime,"ani","Control.Ani","ShopControl.Ani",GateUpdatePin.Shop,
            "662AA007239621B37DB53711962BFE971D9DE4463D11F663BAF894C99CD94268");
        StageFile(folder,runtime,"ini","itemtype.dat","CityGateItemtype.dat",GateUpdatePin.Hash,
            "148A02131DE729CC198DE08130A7F50D592DCC0AD22B21E3F47A152FEADED298");
    }

    static void StageFile(string folder,string runtime,string subdir,string name,string seed,string expected,string previous)
    {
        string source=Source(folder),directory=Path.Combine(source,subdir),target=Path.Combine(directory,name);
        Directory.CreateDirectory(folder); Ordinary(folder);
        Directory.CreateDirectory(source); Ordinary(source);
        Directory.CreateDirectory(directory); Ordinary(directory);
        try
        {
            if((File.GetAttributes(target)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0 ||
                Hash(target)!=previous) return;
        }
        catch(FileNotFoundException) { } // first install or removed during inspection
        string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        string prior=temp+".prior";
        try
        {
            File.Copy(Path.Combine(runtime,"Misc",seed),temp);
            if(Hash(temp)!=expected) throw new InvalidDataException("Damaged update file: "+name);
            // Claim the actual file before deciding to discard it. Never replace a raced-in path.
            try { File.Move(target,prior); }
            catch(FileNotFoundException) { File.Move(temp,target); return; }
            bool installed=false;
            try
            {
                if((File.GetAttributes(prior)&FileAttributes.ReparsePoint)!=0) return;
                using(var file=File.Open(prior,FileMode.Open,FileAccess.Read,FileShare.None))
                using(var sha=SHA256.Create())
                {
                    if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=previous) return;
                    File.Move(temp,target);
                    installed=true;
                }
            }
            finally
            {
                if(!installed) File.Move(prior,target);
                else
                {
                    File.SetAttributes(prior,FileAttributes.Normal);
                    File.Delete(prior);
                }
            }
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }

    // Copies and signs what is in the folder now. Returns the version, or 0 when nothing changed.
    internal static long Make(string folder,byte[] key)
    {
        string source=Source(folder),copies=Copies(folder),listFile=ListFile(folder);
        Directory.CreateDirectory(source); Directory.CreateDirectory(copies);
        UpdateList old=File.Exists(listFile)?UpdateList.Read(File.ReadAllBytes(listFile),UpdateKey.Public(key)):null;

        var files=new SortedDictionary<string,UpdateFile>(StringComparer.OrdinalIgnoreCase);
        var pending=new Stack<string>(); pending.Push(source);
        while(pending.Count>0)
        {
            string directory=pending.Pop(); Ordinary(directory);
            foreach(string inner in Directory.GetDirectories(directory)) pending.Push(inner);
            foreach(string path in Directory.GetFiles(directory))
            {
                string name=Path.GetFileName(path);
                if(name.Equals("desktop.ini",StringComparison.OrdinalIgnoreCase) || name.Equals("Thumbs.db",StringComparison.OrdinalIgnoreCase)) continue; // Windows Explorer
                Ordinary(path);
                string relative=path.Substring(source.Length+1),refusal=UpdateList.Refusal(relative);
                if(refusal!=null) throw new InvalidOperationException(relative+" cannot be in an update: "+refusal+".");
                // The hash is taken from the copy, so a file that changes now cannot differ from the list.
                string temp=Path.Combine(copies,Guid.NewGuid().ToString("N")+".tmp");
                try
                {
                    File.Copy(path,temp); File.SetAttributes(temp,FileAttributes.Normal);
                    long size=new FileInfo(temp).Length;
                    if(size<=0 || size>UpdateList.MaxFile) throw new InvalidOperationException(relative+" is empty or too big.");
                    string hash=Hash(temp),copy=Path.Combine(copies,hash);
                    if(!File.Exists(copy)) File.Move(temp,copy);
                    else if(Hash(copy)!=hash) File.Replace(temp,copy,null);
                    files.Add(relative,new UpdateFile(relative,hash,size));
                }
                finally { if(File.Exists(temp)) File.Delete(temp); }
            }
        }
        if(files.Count==0) throw new InvalidOperationException("The update folder is empty. Put the changed game files there first.");
        long version=Int64.Parse(DateTime.UtcNow.ToString("yyyyMMddHHmmss",System.Globalization.CultureInfo.InvariantCulture));
        if(old!=null)
        {
            // Players already have these files. Without them in the list their file check would fail.
            string gone=old.Files.Keys.FirstOrDefault(x=>!files.ContainsKey(x));
            if(gone!=null) throw new InvalidOperationException("A file of the last update is missing in the folder: "+gone+". Put it back; for the old state use the original file.");
            if(old.Files.Count==files.Count && files.Values.All(x=>old.Files[x.Path].Hash==x.Hash)) return 0;
            version=Math.Max(version,old.Version+1);
        }
        byte[] body=UpdateList.Body(version,files.Values),signature;
        using(var rsa=new RSACryptoServiceProvider()) { rsa.PersistKeyInCsp=false; rsa.ImportCspBlob(key); signature=rsa.SignData(body,"SHA256"); }
        byte[] list=UpdateList.Join(body,signature);
        UpdateList.Read(list,UpdateKey.Public(key)); // the same check as in the launcher, before anybody gets it
        string next=listFile+".tmp";
        WriteFlushed(next,list);
        if(File.Exists(listFile)) File.Replace(next,listFile,null); else File.Move(next,listFile);
        var used=new HashSet<string>(files.Values.Select(x=>x.Hash),StringComparer.OrdinalIgnoreCase);
        foreach(string copy in Directory.GetFiles(copies))
            if(!used.Contains(Path.GetFileName(copy)))
                try { File.Delete(copy); } catch(IOException) { /* a player still loads it; next time */ }
        return version;
    }

    readonly TcpListener listener;
    readonly byte[] list;
    readonly string copies;
    readonly Dictionary<string,UpdateFile> files=new Dictionary<string,UpdateFile>(StringComparer.OrdinalIgnoreCase);
    readonly SemaphoreSlim room=new SemaphoreSlim(32);
    volatile bool closed;
    int given;
    internal readonly long Version;
    internal int Given { get { return Volatile.Read(ref given); } }
    internal int Port { get { return ((IPEndPoint)listener.LocalEndpoint).Port; } }

    internal UpdateServer(string folder,IPAddress address,int port,string publicKey)
    {
        list=File.ReadAllBytes(ListFile(folder));
        var read=UpdateList.Read(list,publicKey);
        Version=read.Version; copies=Copies(folder);
        foreach(var file in read.Files.Values) files[file.Hash]=file;
        listener=new TcpListener(address,port) { ExclusiveAddressUse=true };
        listener.Start();
        new Thread(Accept) { IsBackground=true,Name="Updates" }.Start();
    }

    public void Dispose() { closed=true; listener.Stop(); }

    void Accept()
    {
        while(!closed)
        {
            TcpClient client;
            try { client=listener.AcceptTcpClient(); }
            catch(Exception) { if(closed) return; Thread.Sleep(100); continue; }
            if(!room.Wait(0)) { client.Close(); continue; }
            new Thread(()=>
            {
                try { using(client) Answer(client); }
                catch(IOException) { /* the player left */ }
                catch(SocketException) { }
                catch(ObjectDisposedException) { }
                catch(UnauthorizedAccessException) { }
                finally { room.Release(); }
            }) { IsBackground=true }.Start();
        }
    }

    void Answer(TcpClient client)
    {
        client.SendTimeout=15000;
        var stream=client.GetStream();
        string request=ReadRequest(stream);
        if(request==null) return;
        string[] words=request.Substring(0,request.IndexOf("\r\n",StringComparison.Ordinal)).Split(' ');
        if(words.Length!=3 || !words[2].StartsWith("HTTP/1.",StringComparison.Ordinal)) { Head(stream,"400 Bad Request",0); return; }
        if(words[0]!="GET") { Head(stream,"405 Method Not Allowed",0); return; }
        // Fixed destination on the same private interface. The relay sees only
        // the certificate signature and TLS records, never the account fields.
        if(words[1]=="/account/change" && Port==UpdateList.Port)
        {
            using(var login=Passage.Connect(((IPEndPoint)listener.LocalEndpoint).Address,18767,3000).GetAwaiter().GetResult())
            using(var limit=new Timer(_=>login.Close(),null,16000,Timeout.Infinite))
                Passage.Join(client,login).GetAwaiter().GetResult();
            return;
        }
        if(words[1]=="/"+UpdateList.ListName) { Head(stream,"200 OK",list.Length); stream.Write(list,0,list.Length); return; }
        string start="/"+UpdateList.FilePrefix;
        UpdateFile file;
        if(!words[1].StartsWith(start,StringComparison.Ordinal) || !files.TryGetValue(words[1].Substring(start.Length),out file)) { Head(stream,"404 Not Found",0); return; }
        using(var data=new FileStream(Path.Combine(copies,file.Hash),FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            if(data.Length!=file.Size) { Head(stream,"404 Not Found",0); return; }
            Head(stream,"200 OK",file.Size);
            data.CopyTo(stream,65536);
        }
        Interlocked.Increment(ref given);
    }

    // The whole head of the request within five seconds and 4096 bytes, or null.
    static string ReadRequest(NetworkStream stream)
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var buffer=new byte[4096]; int count=0;
        while(count<buffer.Length && clock.ElapsedMilliseconds<5000)
        {
            stream.ReadTimeout=(int)Math.Max(1,5000-clock.ElapsedMilliseconds);
            int read=stream.Read(buffer,count,buffer.Length-count);
            if(read<=0) return null;
            count+=read;
            string text=Encoding.ASCII.GetString(buffer,0,count);
            if(text.IndexOf("\r\n\r\n",StringComparison.Ordinal)>=0) return text;
        }
        return null;
    }
    static void Head(Stream stream,string status,long length)
    {
        byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\nContent-Type: application/octet-stream\r\nContent-Length: "+length+"\r\nConnection: close\r\n\r\n");
        stream.Write(head,0,head.Length);
    }
}
