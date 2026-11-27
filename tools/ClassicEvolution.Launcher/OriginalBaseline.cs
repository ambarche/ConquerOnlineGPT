#if ORIGINAL_CLIENT_BASELINE && LOCAL_ALBETROS_EVALUATION
#error Select exactly one launcher target.
#endif
#if ORIGINAL_CLIENT_BASELINE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

internal static partial class Launcher
{
    // Build-time pin must be generated from an independently qualified original
    // installation with a documented, authorized launch/endpoint contract.
    // A matching manifest alone is not a malware or compatibility assessment.
    static string VerifyOriginal(out string executable)
    {
        Ordinary(Root);
        string root=Path.Combine(Root,"OriginalClient");
        Ordinary(root);
        string manifest=Path.Combine(Root,"original-client-manifest.txt");
        Require(Matches(manifest,OriginalClientPin.ManifestHash),"Original client manifest integrity check failed.");
        Require(OriginalClientPin.EntryFile=="play.exe"||OriginalClientPin.EntryFile=="Conquer.exe","Invalid original entry point.");
        var expected=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string line in File.ReadLines(manifest)){
            int i=line.IndexOf('|');
            Require(i==64&&IsHash(line.Substring(0,i)),"Invalid original manifest entry.");
            string relative=line.Substring(i+1);
            Require(relative.Length>0&&!Path.IsPathRooted(relative)&&relative.IndexOf(':')<0&&relative.IndexOf('/')<0,"Invalid original file path.");
            foreach(string segment in relative.Split('\\')){
                Require(segment.Length>0&&segment!="."&&segment!=".."&&segment.TrimEnd(' ','.')==segment,"Invalid original file path.");
            }
            Require(!expected.ContainsKey(relative),"Duplicate original file.");
            expected.Add(relative,line.Substring(0,i));
        }
        Require(expected.ContainsKey(OriginalClientPin.EntryFile)&&expected.ContainsKey("version.dat"),"Original entry or version missing.");
        var pending=new Stack<string>();pending.Push(root);
        while(pending.Count>0){
            string dir=pending.Pop();Ordinary(dir);
            foreach(string item in Directory.GetFileSystemEntries(dir)){
                Ordinary(item);
                if(Directory.Exists(item)){pending.Push(item);continue;}
                string relative=item.Substring(root.Length+1), hash;
                Require(expected.TryGetValue(relative,out hash),"Unexpected original client file: "+relative);
                Require(Matches(item,hash),"Original client integrity check failed: "+relative);
                expected.Remove(relative);
            }
        }
        Require(expected.Count==0,"Original client files missing.");
        Require(File.ReadAllText(Path.Combine(root,"version.dat")).Trim()==OriginalClientPin.Version,"Original client version mismatch.");
        executable=Path.Combine(root,OriginalClientPin.EntryFile);
        return OriginalClientPin.Version+"-original";
    }

    static ProcessStartInfo OriginalStartInfo(string executable)
    {
        // Never inject a DLL, patch an executable, rewrite authentication, or
        // redirect a connection. Entry and arguments are fixed at build time.
        return new ProcessStartInfo(executable,OriginalClientPin.Arguments){
            WorkingDirectory=Path.GetDirectoryName(executable),
            UseShellExecute=false,
            CreateNoWindow=false
        };
    }
}
#endif
