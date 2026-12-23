#if ORIGINAL_NEW_GENERATION
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static partial class Launcher
{
    static string NewGenerationDirectory()
    {
#if ORIGINAL_NEW_GENERATION_PORTABLE
        string game=NewGenerationInstallation.GameDirectory(Root);
        Require(Matches(Path.Combine(game,NewGenerationInstallation.EntryFile),OriginalClientPin.BootstrapHash),
            "The installed Classic Evolution bootstrap failed its integrity check.");
        return game;
#else
        string locator=Path.Combine(Root,"new-generation-local.txt");
        string path="OriginalClient";
        if(File.Exists(locator))
        {
            Ordinary(locator);
            Require(new FileInfo(locator).Length<=1024,"The New Generation installation path is too long.");
            path=File.ReadAllText(locator).Trim();
            Require(path.Length>0&&path.IndexOfAny(new[]{'\r','\n','\0'})<0,"Invalid New Generation installation path.");
        }
        string root=Path.GetFullPath(Path.Combine(Root,path));
        string volume=Path.GetPathRoot(root);
        Require(volume.Length==3&&volume[1]==':'&&root.IndexOf(':',2)<0&&
            new DriveInfo(volume).DriveType!=DriveType.Network,"Select a local New Generation installation.");
        var directory=new DirectoryInfo(root);
        Require(directory.Exists&&directory.Parent!=null,"The New Generation installation folder could not be found.");
        for(DirectoryInfo current=directory;current!=null;current=current.Parent) Ordinary(current.FullName);
        return directory.FullName.TrimEnd(Path.DirectorySeparatorChar);
#endif
    }

    static bool IsNewGenerationDependency(string relative)
    {
        string name=Path.GetFileName(relative);
        if(name.Equals("-NewGeneration-.exe",StringComparison.OrdinalIgnoreCase)||
            name.Equals("CSV1Hook.dll",StringComparison.OrdinalIgnoreCase)||
            name.Equals("CSV3Hook.dll",StringComparison.OrdinalIgnoreCase)||
            (name.StartsWith("Flash",StringComparison.OrdinalIgnoreCase)&&
            Path.GetExtension(name).Equals(".ocx",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Unapproved New Generation startup component: "+relative);

        switch(Path.GetExtension(name).ToLowerInvariant())
        {
            case ".exe": case ".dll": case ".ocx": case ".drv": case ".sys":
            case ".ax": case ".cpl": case ".scr": return true;
            default: return false;
        }
    }

    // The client keeps its window size in ini\GameSetup.ini and knows exactly these four modes
    // (read at 0x6C0B60 to 0x6C0CF2, set at 0x6C07DF). The number is ScreenModeRecord; FullScrType 1 is a window.
    static readonly string[] ScreenModes={"Window 800 x 600","Full screen 800 x 600","Window 1024 x 768","Full screen 1024 x 768"};
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern uint GetPrivateProfileIntW(string section,string key,int missing,string path);
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    static extern bool WritePrivateProfileSectionW(string section,string lines,string path);
    static string ScreenModeFile(){return Path.Combine(NewGenerationDirectory(),@"ini\GameSetup.ini");}
    static int ReadScreenMode(string path)
    {
        Require(File.Exists(path),"ini\\GameSetup.ini is missing in the client.");Ordinary(Path.GetDirectoryName(path));Ordinary(path);
        uint mode=GetPrivateProfileIntW("ScreenMode","ScreenModeRecord",2,path);
        return mode<ScreenModes.Length?(int)mode:2;
    }
    static void SaveScreenMode(string path,int mode)
    {
        Require(mode>=0&&mode<ScreenModes.Length,"Unknown screen mode.");
        Require(File.Exists(path),"ini\\GameSetup.ini is missing in the client.");Ordinary(Path.GetDirectoryName(path));Ordinary(path);
        // All four values in one call; the section holds nothing else.
        string lines="ScrWidth="+(mode<2?"800":"1024")+"\0ScrHeight="+(mode<2?"600":"768")+
            "\0FullScrType="+(mode%2==0?"1":"0")+"\0ScreenModeRecord="+mode+"\0";
        Require(WritePrivateProfileSectionW("ScreenMode",lines,path),"The screen mode could not be saved.");
    }

    static void VerifyNewGenerationVersion(string path)
    {
        Require(new FileInfo(path).Length<=128,"Invalid New Generation version file.");
        string[] fields=File.ReadAllText(path).Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        Require(fields.Length>=1&&fields[0]=="5987"&&
            (fields.Length==1||fields.Length==2&&fields[1]=="-NewGeneration-"),"New Generation client version must be 5987.");
    }

    static IPAddress NewGenerationPrivateAddress()
    {
        IPAddress ip;
        string configured=OriginalClientPin.PrivateAddress;
        Require(IPAddress.TryParse(configured,out ip)&&ip.AddressFamily==AddressFamily.InterNetwork&&
            ip.ToString()==configured,"A private IPv4 address is required for New Generation.");
        byte[] octets=ip.GetAddressBytes();
        Require(octets[0]==10||octets[0]==172&&octets[1]>=16&&octets[1]<=31||
            octets[0]==192&&octets[1]==168||octets[0]==169&&octets[1]==254&&octets[2]>0&&octets[2]<255,
            "The configured New Generation address is outside the private network.");
        return ip;
    }

    static int[] NewGenerationPorts()
    {
        int login=OriginalClientPin.LoginPort,game=OriginalClientPin.GamePort;
        // The private Albetros profile requires both Login listeners.
        if(NewGenerationPrivateAddress().ToString()=="169.254.68.168")
        {
            Require((login==9959||login==9960)&&game==5816,
                "The server uses the ports 9959, 9960 and 5816.");
            return new[]{9959,9960,5816};
        }
        Require(login>0&&login<=65535&&game>0&&game<=65535&&login!=game,
            "New Generation requires distinct Login and Game ports.");
        return new[]{login,game};
    }

    // Null when both servers answer, otherwise the reason. It does not matter on which PC they run (docs/DECISION.md, 2026-12-23).
    // Server.dat is pinned and names one public address, which belongs to a stranger where the owner's server is not reached. So the
    // game server is asked first, at the private address that Login gives to the client; without its answer the launcher does not
    // contact the public address, and Play does not start the client against it.
    static string AskServers(string login,int[] loginPorts,string game,int gamePort)
    {
        if(!OriginalPortReachable(game,gamePort))
            return "The game server does not answer. It is closed, or this PC cannot reach it.";
        foreach(int port in loginPorts)
            if(!OriginalPortReachable(login,port)) return "The game server runs, but the login server does not answer at "+login+":"+port+".";
        return null;
    }
    static string ServerRefusal()
    {
        NewGenerationPorts();
        return AskServers(OriginalClientPin.EndpointAddress,new[]{9959,9960},NewGenerationPrivateAddress().ToString(),OriginalClientPin.GamePort);
    }
    static void RequireNewGenerationRealmReady()
    {
        string refusal=ServerRefusal();
        Require(refusal==null,refusal);
    }

    static volatile bool WaitingForServer; // the files are right, only the server did not answer yet

    // Play follows the game and the server by itself.
    static void InstallPlayControls(Form form,Label status,Button verify,Button play,Action check)
    {
        string program=Application.ExecutablePath;
        DateTime built=File.GetLastWriteTimeUtc(program);
        bool asking=false;
        int seconds=0;
#if OWNER_TEST_BUILD
        // Only for the owner's tests with two players (docs/DECISION.md); the launcher for the players does not hold it.
        form.ClientSize=new System.Drawing.Size(600,540);
        var second=new Button{Text="Play second game",Location=new System.Drawing.Point(24,488),Size=new System.Drawing.Size(160,32),Enabled=false};
        form.Controls.Add(second);
        bool starting=false;
        second.Click+=async delegate{
            if(starting)return;
            starting=true;second.Enabled=false;status.Text="Starting the second game...";
            try{await Task.Run(()=>StartSecondClient());if(!form.IsDisposed)status.Text="The second game is starting. Log in there with another account.";}
            catch(Exception error){
                if(!form.IsDisposed)status.Text=error.Message;
                try{Log("SECOND_CLIENT_FAIL "+error.GetType().Name);}catch{}
            }
            finally{starting=false;}
        };
#endif
        var timer=new Timer{Interval=1000};
        timer.Tick+=async delegate{
            if(File.GetLastWriteTimeUtc(program)!=built){
                // This window belongs to the version before.
                play.Enabled=false;
                status.Text=File.Exists(program)?"A new version is ready. Close this window and open the launcher again.":
                    "A new version is being made. Wait a minute, then close this window and open the launcher again.";
                return;
            }
            if(!form.Enabled)return;
            bool running;
            try{using(var client=TrackedClient(Path.Combine(Root,"client-process.txt")))running=client!=null;}
            catch(Exception){return;/* the record is being written; look again in a second */}
            if(running)ClientStarted=true;
#if OWNER_TEST_BUILD
            try{second.Enabled=running&&!starting&&!SecondClientRunning();}catch(Exception){second.Enabled=false;}
#endif
            if(running||!verify.Enabled)return;
            if(ClientStarted){
                // The game was closed: Play comes back by itself.
                ClientStarted=false;
                if(!play.Enabled)check();
                return;
            }
            // Asked every ten seconds, and only while Play waits for the server.
            if(!WaitingForServer||asking||++seconds<10)return;
            seconds=0;asking=true;
            try{
                string refusal=await Task.Run(()=>ServerRefusal());
                // Not when a new check of the files began meanwhile.
                if(form.IsDisposed||!WaitingForServer||!verify.Enabled)return;
                if(refusal==null&&!UpdatesAsked){WaitingForServer=false;check();} // the server came later than the launcher: updates first
                else if(refusal==null){WaitingForServer=false;status.Text="Files verified.\nReady to play."+UpdateNotice;play.Enabled=true;}
                else status.Text="Files verified.\n"+refusal+UpdateNotice;
            }
            catch(Exception error){try{Log("SERVER_STATUS "+error.GetType().Name);}catch{}}
            finally{asking=false;}
        };
        form.Disposed+=delegate{timer.Dispose();};
        timer.Start();
    }

    static void VerifyNewGenerationEndpoint(string root,Dictionary<string,string> manifest)
    {
        // The signed launcher declares a publisher-supported config that was
        // independently qualified for these endpoints. The existing manifest
        // pins that file's exact bytes. There is no runtime rewrite or redirect.
        string config=OriginalClientPin.EndpointConfiguration;
        Require(!string.IsNullOrWhiteSpace(config),
            "New Generation: no qualified native endpoint file is pinned. Play is unavailable.");
        string file=Path.GetFileName(config),extension=Path.GetExtension(config).ToLowerInvariant();
        Require((extension==".dat"||extension==".ini")&&
            !file.Equals("csv3config.ini",StringComparison.OrdinalIgnoreCase)&&!file.Equals("version.dat",StringComparison.OrdinalIgnoreCase),
            "New Generation: unsupported native endpoint file.");
        Require(manifest.ContainsKey(config),"New Generation: endpoint file is not in the approved manifest.");
        string path=Path.Combine(root,config);
        Require(File.Exists(path)&&new FileInfo(path).Length>0,
            "New Generation: pinned endpoint file is missing or empty.");
        NewGenerationPrivateAddress();
        NewGenerationPorts();
    }
}
#endif
