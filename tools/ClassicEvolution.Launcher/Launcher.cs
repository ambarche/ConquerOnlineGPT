using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

// Independently authored local preview launcher for the existing WindowsLogin client.
// The local manifest is an integrity baseline, not a signed update authority.
internal static class Launcher {
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Client=Path.Combine(Root,"WindowsClient");
    static readonly string[] Required={"ClassicEvolution.WindowsLogin.deps.json","ClassicEvolution.WindowsLogin.dll","ClassicEvolution.WindowsLogin.exe","ClassicEvolution.WindowsLogin.runtimeconfig.json"};
    static string Hash(string path) { using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-",""); }
    static void Require(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    static bool IsHash(string value){if(value==null||value.Length!=64)return false;foreach(char c in value)if(!Uri.IsHexDigit(c))return false;return true;}
    static void Ordinary(string path){Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"Unexpected link: "+Path.GetFileName(path));}
    static void Log(string text){File.AppendAllText(Path.Combine(Root,"launcher-result.log"),DateTime.UtcNow.ToString("o")+" "+text+Environment.NewLine);}
    static string Verify(out string runtime){
        Ordinary(Root);Ordinary(Client);
        string[] lines=File.ReadAllLines(Path.Combine(Root,"client-manifest.txt"));
        Require(lines.Length==Required.Length+1&&lines[0].StartsWith("version="),"Invalid client manifest.");
        string version=lines[0].Substring(8);
        Require(version.Length==7,"Invalid snapshot version.");
        foreach(char c in version)Require(Uri.IsHexDigit(c),"Invalid snapshot version.");
        var expected=new HashSet<string>(Required,StringComparer.Ordinal);
        Require(Directory.GetFileSystemEntries(Client).Length==Required.Length,"Unexpected client files. Restore the approved package.");
        for(int i=1;i<lines.Length;i++){
            string[] fields=lines[i].Split(new[]{' '},2);
            Require(fields.Length==2&&IsHash(fields[0])&&expected.Remove(fields[1]),"Invalid manifest entry.");
            string path=Path.Combine(Client,fields[1]);Ordinary(path);
            Require(String.Equals(Hash(path),fields[0],StringComparison.OrdinalIgnoreCase),"Integrity check failed: "+fields[1]);
        }
        Require(expected.Count==0,"Incomplete client manifest.");
        string[] runtimeConfig=File.ReadAllLines(Path.Combine(Root,"runtime-local.txt"));
        Require(runtimeConfig.Length==2&&Path.IsPathRooted(runtimeConfig[0])&&IsHash(runtimeConfig[1]),"Invalid local runtime configuration.");
        runtime=Path.GetFullPath(runtimeConfig[0]);Require(Path.GetFileName(runtime).Equals("dotnet.exe",StringComparison.OrdinalIgnoreCase),"Expected .NET host.");
        Ordinary(runtime);Require(String.Equals(Hash(runtime),runtimeConfig[1],StringComparison.OrdinalIgnoreCase),"Runtime host integrity check failed.");
        return version;
    }
    static Process StartClient(){
        string runtime;string version=Verify(out runtime);
        string dll=Path.Combine(Client,"ClassicEvolution.WindowsLogin.dll");
        var info=new ProcessStartInfo(runtime,"\""+dll+"\" --port 18080"){
            WorkingDirectory=Client,UseShellExecute=false,CreateNoWindow=true};
        var p=Process.Start(info);Require(p!=null,"Client could not be started.");
        try{
            var timer=Stopwatch.StartNew();
            while(timer.ElapsedMilliseconds<10000){
                p.Refresh();
                Require(!p.HasExited,"Client exited during startup.");
                if(p.MainWindowHandle!=IntPtr.Zero&&p.Responding){
                    Log("CLIENT_WINDOW PASS version="+version+" pid="+p.Id);
                    return p;
                }
                Thread.Sleep(150);
            }
            throw new InvalidOperationException("Client window did not become ready within 10 seconds.");
        }catch{
            // On failure, close only the child process started by this launcher.
            try{if(!p.HasExited&&p.CloseMainWindow())p.WaitForExit(2000);}catch{}
            p.Dispose();throw;
        }
    }
    [STAThread] static int Main(string[] args){
        try{
            if(args.Length==1&&args[0]=="--check"){
                string runtime;Log("INTEGRITY PASS version="+Verify(out runtime));return 0;
            }
            if(args.Length==1&&args[0]=="--startup-test"){
                using(var p=StartClient()){
                    Require(p.CloseMainWindow()&&p.WaitForExit(5000),"Test client did not close normally.");
                    Log("STARTUP_TEST PASS normal close exit="+p.ExitCode);
                    return p.ExitCode==0?0:1;
                }
            }
            Require(args.Length==0,"Unsupported arguments.");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var form=new Form{Text="Classic Evolution | Launcher Preview",ClientSize=new Size(490,220),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,StartPosition=FormStartPosition.CenterScreen}){
                var heading=new Label{Text="CONQUER CLASSIC EVOLUTION",Font=new Font("Segoe UI",15,FontStyle.Bold),AutoSize=true,Location=new Point(22,22)};
                var note=new Label{Text="Private GMTest client • Local server only",AutoSize=true,Location=new Point(24,58)};
                var status=new Label{Text="Checking installed files...",AutoSize=false,Size=new Size(440,62),Location=new Point(24,86)};
                var verify=new Button{Text="Verify files",Size=new Size(140,38),Location=new Point(24,155)};
                var play=new Button{Text="Play",Size=new Size(140,38),Location=new Point(324,155),Enabled=false};
                Action check=delegate{try{string runtime;string version=Verify(out runtime);status.Text="Version "+version+" | Files verified.\nReady to open the existing Windows client.";play.Enabled=true;Log("INTEGRITY PASS version="+version);}catch(Exception ex){status.Text=ex.Message;play.Enabled=false;Log("INTEGRITY FAIL "+ex.GetType().Name);}};
                verify.Click+=delegate{check();};
                play.Click+=delegate{play.Enabled=false;verify.Enabled=false;status.Text="Starting client...";status.Refresh();try{using(var p=StartClient()){}form.Close();}catch(Exception ex){status.Text=ex.Message;verify.Enabled=true;Log("STARTUP FAIL "+ex.GetType().Name);}};
                form.Controls.AddRange(new Control[]{heading,note,status,verify,play});
                form.Shown+=delegate{check();};Application.Run(form);return 0;
            }
        }catch(Exception ex){try{Log("FAIL "+ex.GetType().Name+" "+ex.Message);}catch{}return 1;}
    }
}
