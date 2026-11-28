using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;

// Private fixed-file patch endpoint. No directory listing, uploads or public binding.
// --test-interrupt deliberately cuts the first DLL response short for acceptance.
internal static class PatchHost {
    static readonly string[] Names={"client-manifest.txt","ClassicEvolution.WindowsLogin.deps.json","ClassicEvolution.WindowsLogin.dll","ClassicEvolution.WindowsLogin.exe","ClassicEvolution.WindowsLogin.runtimeconfig.json"};
    static int Main(string[] args){
        if(args.Length!=1&&args.Length!=2)return 2;
        string root=Path.GetFullPath(args[0]);bool interrupt=args.Length==2&&args[1]=="--test-interrupt";
        bool original=args.Length==2&&args[1]=="--original-repair";
        if(args.Length==2&&!interrupt&&!original)return 2;
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return 2;
        var files=new Dictionary<string,string>(StringComparer.Ordinal);
        if(original){
            // Explicitly staged, content-addressed objects only. No recursive tree serving.
            string list=Path.Combine(root,"original-repair-objects.txt");
            if(!File.Exists(list)||(File.GetAttributes(list)&FileAttributes.ReparsePoint)!=0)return 2;
            foreach(string n in File.ReadLines(list)){
                if(n.Length!=77||!n.StartsWith("original-",StringComparison.Ordinal)||!n.EndsWith(".bin",StringComparison.Ordinal))return 2;
                foreach(char ch in n.Substring(9,64))if(!Uri.IsHexDigit(ch))return 2;
                string p=Path.Combine(root,n);
                if(!File.Exists(p)||(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0||files.ContainsKey("/"+n))return 2;
                files.Add("/"+n,p);
            }
            if(files.Count==0)return 2;
        }else{
        foreach(string n in Names){
            string p=Path.Combine(root,n);
            if(!File.Exists(p)||(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return 2;
            files.Add("/"+n,p);
        }
        // Optional signed bootstrap release pair; never expose arbitrary files.
        string[] updates={"launcher-release.signed","launcher-next.exe"};
        int present=0;
        foreach(string n in updates){
            string path=Path.Combine(root,n);
            if(File.Exists(path)){
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return 2;
                files.Add("/"+n,path);present++;
            }
        }
        if(present!=0&&present!=updates.Length)return 2;
        }
        using(var listener=new HttpListener()){
            listener.Prefixes.Add("http://127.0.0.1:18765/");
            listener.Start();Console.WriteLine("PATCH_HOST_READY");
            while(true){
                var c=listener.GetContext();
                try{
                    string p;
                    if(!IPAddress.IsLoopback(c.Request.RemoteEndPoint.Address)||c.Request.HttpMethod!="GET"||c.Request.Url.Query!=""||!files.TryGetValue(c.Request.Url.AbsolutePath,out p)){
                        c.Response.StatusCode=404;c.Response.Close();continue;
                    }
                    using(var f=File.OpenRead(p)){
                        c.Response.ContentType="application/octet-stream";
                        c.Response.ContentLength64=f.Length;
                        if(interrupt&&p.EndsWith(".dll",StringComparison.Ordinal)){
                            interrupt=false;byte[] prefix=new byte[128];int n=f.Read(prefix,0,prefix.Length);
                            c.Response.OutputStream.Write(prefix,0,n);c.Response.Abort();Console.WriteLine("TEST_INTERRUPTED "+Path.GetFileName(p));continue;
                        }
                        f.CopyTo(c.Response.OutputStream);
                    }
                    c.Response.Close();Console.WriteLine("SERVED "+Path.GetFileName(p));
                }catch(Exception e){Console.WriteLine("REQUEST_FAILED "+e.GetType().Name);try{c.Response.Abort();}catch{}}
            }
        }
    }
}
