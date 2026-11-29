using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

// Stable private bootstrap. Trust root is compiled in; the HTTP host is untrusted.
// A signed release authorizes only the exact launcher bytes and release sequence.
internal static class Bootstrap {
#if ORIGINAL_NEW_GENERATION_PORTABLE
    static readonly string Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,NewGenerationInstallation.StateDirectory);
#else
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
#endif
    static readonly string Exe=Path.Combine(Root,"Classic Evolution Launcher.exe");
    static readonly string Installed=Path.Combine(Root,"launcher-installed.signed");
    const string Origin="http://127.0.0.1:18765/";
#if ORIGINAL_NEW_GENERATION
    const string ReleaseFormat="CCE-private-new-generation-launcher-v1";
#elif ORIGINAL_CLIENT_BASELINE
    const string ReleaseFormat="CCE-private-original-launcher-v1";
#else
    const string ReleaseFormat="CCE-private-launcher-v1";
#endif
    sealed class Release {
        public int Sequence;
        public int Length;
        public string Hash;
        public byte[] Envelope;
    }
    static void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
    static void Ordinary(string p){Require((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"Unexpected file link.");}
    static string Hash(byte[] b){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","");}
    static void Log(string text){
        string path=Path.Combine(Root,"bootstrap.log");
#if ORIGINAL_NEW_GENERATION_PORTABLE
        NewGenerationInstallation.GameDirectory(Root);
        if(File.Exists(path))Ordinary(path);
#endif
        File.AppendAllText(path,DateTime.UtcNow.ToString("o")+" "+text+Environment.NewLine);
    }
    static byte[] Local(string path,int max){
        Ordinary(path);var f=new FileInfo(path);Require(f.Length>0&&f.Length<=max,"Invalid file length.");
        return File.ReadAllBytes(path);
    }
    static Release Parse(byte[] envelope){
        Require(envelope.Length>0&&envelope.Length<=8192,"Invalid signed descriptor.");
        string[] lines=Encoding.ASCII.GetString(envelope).TrimEnd('\r','\n').Split('\n');
        Require(lines.Length==2,"Invalid signed descriptor.");
        byte[] payload=Convert.FromBase64String(lines[0].TrimEnd('\r'));
        byte[] sig=Convert.FromBase64String(lines[1].TrimEnd('\r'));
        using(var rsa=new RSACryptoServiceProvider(new CspParameters(24))){
            rsa.PersistKeyInCsp=false;
            rsa.ImportParameters(new RSAParameters{Modulus=Convert.FromBase64String(ReleasePublicKey.Modulus),Exponent=Convert.FromBase64String(ReleasePublicKey.Exponent)});
            Require(rsa.VerifyData(payload,CryptoConfig.MapNameToOID("SHA256"),sig),"Launcher release signature is invalid.");
        }
        string[] fields=Encoding.ASCII.GetString(payload).Split('\n');
        Require(fields.Length==4&&fields[0]==ReleaseFormat&&fields[1].StartsWith("sequence=")&&fields[2].StartsWith("length=")&&fields[3].StartsWith("sha256="),"Invalid signed release format.");
        int seq=0,len=0;string hash=fields[3].Substring(7);
        Require(int.TryParse(fields[1].Substring(9),out seq)&&seq>=1&&int.TryParse(fields[2].Substring(7),out len)&&len>0&&len<=16777216,"Invalid signed release range.");
        Require(hash.Length==64,"Invalid signed release hash.");foreach(char c in hash)Require(Uri.IsHexDigit(c),"Invalid signed release hash.");
        return new Release{Sequence=seq,Length=len,Hash=hash,Envelope=envelope};
    }
    static byte[] Download(string name,int max){
        var request=(HttpWebRequest)WebRequest.Create(Origin+name);
        request.AllowAutoRedirect=false;request.Proxy=null;request.Timeout=4000;request.ReadWriteTimeout=4000;
        using(var response=(HttpWebResponse)request.GetResponse()){
            Require(response.StatusCode==HttpStatusCode.OK&&response.ContentLength>0&&response.ContentLength<=max,"Invalid download response.");
            using(var input=response.GetResponseStream())using(var output=new MemoryStream()){
                byte[] buffer=new byte[32768];long remain=response.ContentLength;var watch=Stopwatch.StartNew();
                while(remain>0){Require(watch.ElapsedMilliseconds<20000,"Download timeout.");int n=input.Read(buffer,0,(int)Math.Min(remain,buffer.Length));Require(n>0,"Incomplete download.");output.Write(buffer,0,n);remain-=n;}
                Require(input.ReadByte()==-1,"Download length mismatch.");return output.ToArray();
            }
        }
    }
    static bool Matches(Release release){
        if(!File.Exists(Exe))return false;
        Ordinary(Exe);var info=new FileInfo(Exe);
        return info.Length==release.Length&&String.Equals(Hash(Local(Exe,16777216)),release.Hash,StringComparison.OrdinalIgnoreCase);
    }
    static void Replace(string path,byte[] content,string backup=null){
        string temp=Path.Combine(Root,".bootstrap-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(content,0,content.Length);file.Flush(true);}
            if(File.Exists(path)){Ordinary(path);File.Replace(temp,path,backup);}else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static void Update(){
        Ordinary(Root);
        Release old=File.Exists(Installed)?Parse(Local(Installed,8192)):null;
        Release target;
        try{target=Parse(Download("launcher-release.signed",8192));}
        catch(WebException e){
            if((e.Status!=WebExceptionStatus.ConnectFailure&&e.Status!=WebExceptionStatus.Timeout)||old==null||!Matches(old))throw;
            Log("OFFLINE VERIFIED sequence="+old.Sequence);return;
        }
        if(old!=null){
            Require(target.Sequence>=old.Sequence,"Signed launcher rollback rejected.");
            Require(target.Sequence!=old.Sequence||String.Equals(target.Hash,old.Hash,StringComparison.OrdinalIgnoreCase)&&target.Length==old.Length,"Conflicting signed launcher sequence.");
        }
        bool changed=!Matches(target);
        string backup=null;bool replaced=false;
        try{
            if(changed){
                byte[] bytes=Download("launcher-next.exe",16777216);
                Require(bytes.Length==target.Length&&String.Equals(Hash(bytes),target.Hash,StringComparison.OrdinalIgnoreCase),"Downloaded launcher does not match signed release.");
                if(File.Exists(Exe)){Ordinary(Exe);backup=Path.Combine(Root,".launcher-backup-"+Guid.NewGuid().ToString("N")+".tmp");}
                Replace(Exe,bytes,backup);replaced=true;
            }
            Require(Matches(target),"Launcher verification failed.");
            if(old==null||old.Sequence!=target.Sequence)Replace(Installed,target.Envelope);
        }catch{
            if(replaced){
                try{
                    Require(Matches(target),"Updated launcher changed before rollback.");
                    if(backup!=null){
                        Ordinary(backup);File.Replace(backup,Exe,null);
                    }else File.Delete(Exe);
                    Require(old==null||Matches(old),"Previous signed launcher could not be verified.");
                    Log("LAUNCHER_ROLLBACK PASS");
                }catch(Exception ex){Log("LAUNCHER_ROLLBACK FAIL "+ex.GetType().Name);}
            }
            throw;
        }
        // After descriptor commit, cleanup is not part of rollback.
        if(backup!=null&&File.Exists(backup)){
            try{File.Delete(backup);}catch(IOException){Log("LAUNCHER_BACKUP_RETAINED");}
            catch(UnauthorizedAccessException){Log("LAUNCHER_BACKUP_RETAINED");}
        }
        Log("SIGNED LAUNCHER PASS sequence="+target.Sequence+" changed="+(changed?1:0));
    }
    [STAThread] static int Main(string[] args){
        try{
            bool valid=args.Length==0||args.Length==1&&(args[0]=="--update-only"||args[0]=="--check"||args[0]=="--patch"||args[0]=="--startup-test"||args[0]=="--startup-test-maximized");
#if ORIGINAL_NEW_GENERATION_PORTABLE
            valid=valid||args.Length==2&&args[0]=="--realm-status"&&(args[1]=="local"||args[1]=="private");
            NewGenerationInstallation.VerifyStateDirectory(Root);
#endif
            Require(valid,"Unsupported arguments.");
            using(var gate=new FileStream(Path.Combine(Root,"bootstrap.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
                using(var launcherGate=new FileStream(Path.Combine(Root,"launcher.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))Update();
                if(args.Length==1&&args[0]=="--update-only")return 0;
                var info=new ProcessStartInfo(Exe,String.Join(" ",args)){WorkingDirectory=Root,UseShellExecute=false};
                using(var p=Process.Start(info)){
                    Require(p!=null,"Could not start the verified launcher.");
                    if(args.Length>0){p.WaitForExit();return p.ExitCode;}
                }
                return 0;
            }
        }catch(Exception ex){try{Log("FAIL "+ex.GetType().Name+" "+ex.Message);}catch{}
            if(args.Length==0)MessageBox.Show(ex.Message,"Classic Evolution Launcher",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;}
    }
}
