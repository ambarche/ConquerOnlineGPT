using System;
using System.IO;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
class ActivateAlbetrosGame {
    const string OldHash="9779E98E8290321375AD05FD1B410272BDEB64625030D75672DC8415A269FA2F";
    const string NewHash="B852F2E2B717CE116245A0272659CCCB25171F2EC277CD4D27DC58FFE7CC783A";
    static string Hash(string path){using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
    static bool Busy(){foreach(var p in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())if(p.Port==9959||p.Port==9960||p.Port==5816)return true;return Process.GetProcessesByName("StartAlbetros").Length>0||Process.GetProcessesByName("Albetros.Login").Length>0||Process.GetProcessesByName("Albetros.Game").Length>0;}
    static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static int Main(string[] args){
        bool check=args.Length==1&&args[0]=="--check";
        try{
            var root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
            var live=Path.Combine(root,@"Runtime-Local\Albetros.Game\bin\Debug\Albetros.Game.exe");
            var staged=Path.Combine(root,@"CharacterCreation-Stage\Albetros.Game.exe");
            var launcher=Path.Combine(root,@"RuntimeLauncher\bin\Release\net48\StartAlbetros.exe");
            var backup=Path.Combine(root,@"CharacterCreation-Stage\Albetros.Game.previous.exe");
            Require(File.Exists(launcher),"Original launcher missing");
            Require(Hash(staged)==NewHash,"Staged executable hash mismatch");
            var current=Hash(live);
            Require(current==OldHash||current==NewHash,"Unexpected current Game executable; no changes made.");
            if(current==NewHash)Require(File.Exists(backup)&&Hash(backup)==OldHash,"Rollback backup missing");
            else if(File.Exists(backup))Require(Hash(backup)==OldHash,"Rollback backup hash mismatch");
            if(check){Console.WriteLine("PREFLIGHT PASS; server busy="+Busy()+"; no files changed.");return 0;}
            Console.Title="Albetros - Activate corrected Game";
            Console.WriteLine("Corrected Game Server is ready.");
            if(Busy()){
                Console.WriteLine("In the existing Albetros startup window, press Enter to stop its processes.");
                Console.WriteLine("Then return to this window and press Enter.");
                Console.ReadLine();
            }
            Require(!Busy(),"Albetros is still running. No files changed.");
            if(current==OldHash){
                if(!File.Exists(backup))File.Copy(live,backup,false);
                Require(Hash(backup)==OldHash,"Rollback backup verification failed");
                var temp=live+".staged";
                Require(!File.Exists(temp),"Staged temp already exists; no overwrite");
                File.Copy(staged,temp,false);
                Require(Hash(temp)==NewHash,"Temporary file hash mismatch");
                File.Replace(temp,live,null);
                Require(Hash(live)==NewHash,"Activation verification failed");
            }
            Console.WriteLine("Corrected Game activated. Enter the MySQL password in the original launcher.");
            var info=new ProcessStartInfo(launcher){WorkingDirectory=Path.GetDirectoryName(launcher),UseShellExecute=false};
            using(var proc=Process.Start(info)){proc.WaitForExit();}
            Console.WriteLine("Launcher finished. Rollback backup retained.");
            return 0;
        }catch(Exception ex){Console.WriteLine("Activation stopped: "+ex.Message);if(!check){Console.WriteLine("Press Enter to close.");Console.ReadLine();}return 1;}
    }
}
