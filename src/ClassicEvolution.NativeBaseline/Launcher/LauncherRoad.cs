#if ORIGINAL_NEW_GENERATION
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

// The way to a server on another PC (docs/DECISION.md, part S5). The client knows only the address in its signed Server.dat, and
// Login then names the private address of the game server. Both stay as they are. With server-address.txt beside the launcher,
// Play gives these two addresses to this PC until the next restart (Windows asks for administrator rights), and the launcher carries
// what the client sends there to the door of the server. The client is not touched. Without the file nothing of this happens: the
// server is then on this PC or reached directly.
internal static partial class Launcher
{
#if PLAY_HELPER
    static int Main(string[] args)
    {
        return args.Length==3 && args[0]=="--play-loopback" ? PlayLoopback(args[1],args[2]) : 5;
    }
    static IPAddress NewGenerationPrivateAddress() { return IPAddress.Parse(OriginalClientPin.PrivateAddress); }
#else
    const string ServerAddressFile="server-address.txt";

    sealed class Road
    {
        public string Host;
        public int Port;
        IPAddress Find()
        {
            foreach(var address in Dns.GetHostAddresses(Host)) if(address.AddressFamily==AddressFamily.InterNetwork) return address;
            throw new SocketException((int)SocketError.HostNotFound);
        }
        // Whether that server answers behind the door. No address of the game is needed for this.
        public bool Answers(int wanted)
        {
            try { using(var way=Task.Run(()=>Passage.Through(Find(),Port,wanted)).Result) return way!=null; }
            catch(AggregateException error) { Note("ROAD "+error.GetBaseException().GetType().Name); return false; }
        }
        public Passage Listen(IPAddress address,int port,int wanted)
        {
            // Only the games of this PC come in here, and their number has no limit (docs/DECISION.md).
            return new Passage(address,port,int.MaxValue,int.MaxValue,async client=>
            {
                using(var way=await Passage.Through(Find(),Port,wanted).ConfigureAwait(false))
                    if(way!=null) await Passage.Join(client,way).ConfigureAwait(false);
            });
        }
    }

    // One line: an IPv4 address or a name, and :port when it is not the usual one. Null without the file.
    static Road ReadRoad(string path)
    {
        if(!File.Exists(path)) return null;
        Ordinary(path);
        const string wrong="server-address.txt must hold one address, for example 192.168.1.20 or play.example.com.";
        Require(new FileInfo(path).Length<=300,wrong);
        var match=System.Text.RegularExpressions.Regex.Match(File.ReadAllText(path).Trim(),@"\A([A-Za-z0-9][A-Za-z0-9.-]{0,252})(?::([0-9]{1,5}))?\z");
        Require(match.Success,wrong);
        int port=match.Groups[2].Success?Int32.Parse(match.Groups[2].Value):Passage.DoorPort;
        Require(port>0&&port<=65535,wrong);
        string host=match.Groups[1].Value;
        // These two belong to this PC while the game runs, so they cannot be the way out of it.
        Require(host!=OriginalClientPin.EndpointAddress&&host!=OriginalClientPin.PrivateAddress,"server-address.txt holds an address of the game itself. Ask for the address of the server.");
        return new Road{Host=host,Port=port};
    }
    static Road FindRoad() { return ReadRoad(Path.Combine(Root,ServerAddressFile)); }

    // Asked behind the door when there is one, otherwise directly.
    static bool ServerPortReachable(string address,int port)
    {
        var road=FindRoad();
        return road==null?OriginalPortReachable(address,port):road.Answers(port);
    }

    static readonly List<Passage> RoadPassages=new List<Passage>(); // open from the first Play until this launcher closes
    static string RoadTarget;
    static bool RoadIsOpen { get { lock(RoadPassages) return RoadPassages.Count!=0; } }

    // Right before the client starts.
    static void OpenRoad()
    {
        var road=FindRoad();
        string target=road==null?null:road.Host+":"+road.Port;
        // All games share the listeners and each has its own connections. Closing the listeners would cut the games that run.
        Require(target==RoadTarget||!RoadInUse(),"The address of the server was changed. Close all games first, then press Play.");
        if(road==null) { CloseRoad(); return; }
        var login=IPAddress.Parse(OriginalClientPin.EndpointAddress); var game=NewGenerationPrivateAddress();
        GiveAddresses(new[]{login.ToString(),game.ToString()}); // before the lock: the window must not wait for the answer of the player
        lock(RoadPassages)
        {
            if(RoadPassages.Count!=0&&RoadTarget==target) return;
            CloseRoad();
            try
            {
                foreach(int port in new[]{9959,9960}) RoadPassages.Add(road.Listen(login,port,port));
                RoadPassages.Add(road.Listen(game,OriginalClientPin.GamePort,OriginalClientPin.GamePort));
                RoadTarget=target;
            }
            catch(SocketException error)
            {
                CloseRoad(); Note("ROAD_OPEN "+error.SocketErrorCode);
                throw new InvalidDataException("Another launcher or a server on this PC already uses the address of the game. Close it first.");
            }
        }
        Note("ROAD_OPEN PASS");
    }
    static void CloseRoad()
    {
        lock(RoadPassages) { foreach(var passage in RoadPassages) passage.Dispose(); RoadPassages.Clear(); RoadTarget=null; }
    }

#endif
    // For the internal loopback interface only, so no other PC sees these addresses, and not stored: a restart of Windows removes them.
    const int PlayLimit=30000;
    // Consent can be given by a different administrator in this session.
    static Mutex PlayMutex(string name)
    {
        var acl=new MutexSecurity();
        acl.AddAccessRule(new MutexAccessRule(WindowsIdentity.GetCurrent().User,MutexRights.FullControl,AccessControlType.Allow));
        acl.AddAccessRule(new MutexAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),
            MutexRights.Synchronize|MutexRights.Modify,AccessControlType.Allow));
        bool created;
        return new Mutex(false,name,out created,acl);
    }
    static EventWaitHandle PlayEvent(string name)
    {
        var acl=new EventWaitHandleSecurity();
        acl.AddAccessRule(new EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User,EventWaitHandleRights.FullControl,AccessControlType.Allow));
        acl.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),
            EventWaitHandleRights.Synchronize,AccessControlType.Allow));
        bool created;
        return new EventWaitHandle(true,EventResetMode.ManualReset,name,out created,acl);
    }

    static int PlayLoopback(string id,string started)
    {
        Guid token;
        int tick;
        if(!Guid.TryParseExact(id,"N",out token) || !Int32.TryParse(started,out tick)) return 5;
        try
        {
            string request="ClassicEvolutionPlay"+token.ToString("N");
            using(var gate=Mutex.OpenExisting(request+"Running"))
            using(var owner=Mutex.OpenExisting(request+"Owner"))
            using(var active=EventWaitHandle.OpenExisting(request,EventWaitHandleRights.Synchronize))
            {
                if(!gate.WaitOne(0)) return 5;
                try
                {
                    return ApplyPlayAddresses(token,tick,Passage.IsAddressOfThisPc,info=>{
                        if(!PlayOwnerAlive(owner)) return false;
                        using(var child=Process.Start(info))
                            return child!=null && WaitPlayChild(child,active,tick,owner);
                    });
                }
                finally { gate.ReleaseMutex(); }
            }
        }
        catch(Exception) { return 5; }
    }
    // A helper handle keeps the event alive, but cannot keep the launcher thread's mutex owned.
    static bool PlayOwnerAlive(Mutex owner)
    {
        try { if(!owner.WaitOne(0)) return true; }
        catch(AbandonedMutexException) { /* launcher died, ownership passed to us */ }
        owner.ReleaseMutex();
        return false;
    }
    static bool WaitPlayChild(Process child,EventWaitHandle active,int tick,Mutex owner)
    {
        try
        {
            while(active.WaitOne(0) && PlayOwnerAlive(owner))
            {
                uint elapsed=unchecked((uint)(Environment.TickCount-tick));
                if(elapsed>=PlayLimit) break;
                if(child.WaitForExit(Math.Min(100,PlayLimit-(int)elapsed))) return child.ExitCode==0;
            }
            return false;
        }
        finally
        {
            if(!child.HasExited)
            {
                try { child.Kill(); }
                catch(InvalidOperationException) { /* exited between check and kill */ }
                finally
                {
                    if(!child.WaitForExit(5000)) throw new TimeoutException("Address command did not exit.");
                }
            }
        }
    }
#if !PLAY_HELPER
    // The build pins the standalone loopback helper before compiling the launcher.
    static ProcessStartInfo PlayCommand(string source,string folder,Guid token,int tick,string expected)
    {
        Require(IsHash(expected),"Invalid address helper pin.");
        Require(source.IndexOf('%')<0 && folder.IndexOf('%')<0,"The temporary or program folder has a % in its name. Choose a folder without it.");
        string system=Environment.SystemDirectory, hash=expected.ToLowerInvariant();
        string copy=Path.Combine(folder,"PlayAddress.exe");
        string spaced=String.Join(" ",Enumerable.Range(0,hash.Length/2).Select(i=>hash.Substring(i*2,2))); // Windows before 10 prints it so
        // Variables of the player must not load other code into the copy.
        string clean=String.Concat(new[]{"COR_ENABLE_PROFILING","COR_PROFILER","COR_PROFILER_PATH","APPDOMAIN_MANAGER_ASM","APPDOMAIN_MANAGER_TYPE",
            "COMPLUS_InstallRoot","COMPLUS_Version"}.Select(x=>"set \""+x+"=\"&"));
        string remove="del /q \""+copy+"\"&rd \""+folder+"\"";
        return new ProcessStartInfo(Path.Combine(system,"cmd.exe"),
            "/d /e:on /v:off /s /c \""+clean+"mkdir \""+folder+"\"||exit 5&(copy /b /y \""+source+"\" \""+copy+"\">nul"+
            "&&\""+Path.Combine(system,"certutil.exe")+"\" -hashfile \""+copy+"\" SHA256|\""+Path.Combine(system,"findstr.exe")+
            "\" /i /x /l /c:\""+hash+"\" /c:\""+spaced+"\">nul"+
            "&&start \"\" /wait /b \""+copy+"\" --play-loopback "+token.ToString("N")+" "+
            tick.ToString(System.Globalization.CultureInfo.InvariantCulture)+
            "&&("+remove+"&exit 0))&"+remove+"&exit 5\"") {
            UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=system };
    }
#endif
    static int ApplyPlayAddresses(Guid token,int tick,Func<string,bool> present,Func<ProcessStartInfo,bool> run)
    {
        EventWaitHandle active;
        if(!EventWaitHandle.TryOpenExisting("ClassicEvolutionPlay"+token.ToString("N"),EventWaitHandleRights.Synchronize,out active)) return 5;
        using(active)
        {
            // Only the two pinned addresses can reach netsh, never command-line input.
            foreach(string address in new[]{OriginalClientPin.EndpointAddress,NewGenerationPrivateAddress().ToString()})
            {
                if(present(address)) continue;
                var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"netsh.exe"),
                    "interface ipv4 add address name="+System.Net.NetworkInformation.NetworkInterface.LoopbackInterfaceIndex+
                    " address="+address+" mask=255.255.255.255 store=active skipassource=true") {
                    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory };
                if(!active.WaitOne(0) || unchecked((uint)(Environment.TickCount-tick))>=PlayLimit) return 5;
                if(!run(info)) return 1;
            }
            return 0;
        }
    }
#if !PLAY_HELPER
    static void GiveAddresses(string[] addresses)
    {
        const string refused="Windows did not give the addresses of the game to this PC. Press Play again and answer Yes.";
        var missing=addresses.Where(x=>!Passage.IsAddressOfThisPc(x)).ToArray();
        if(missing.Length==0) return;
        Progress("Windows asks for administrator rights now. Answer Yes, so that the game finds the server.\nThis is needed once after each start of the PC.",0);
        Guid id=Guid.NewGuid();
        string request="ClassicEvolutionPlay"+id.ToString("N");
        string source=Path.Combine(Path.GetTempPath(),request+".exe");
        var file=new FileStream(source,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        try
        {
            using(file)
            using(var helper=typeof(Launcher).Assembly.GetManifestResourceStream("PlayAddress"))
                helper.CopyTo(file);
            GiveAddressesWithHelper(missing,id,request,source,refused);
        }
        finally { File.Delete(source); }
        Note("ROAD_ADDRESS PASS");
    }

    static void GiveAddressesWithHelper(string[] missing,Guid id,string request,string source,string refused)
    {
        const int limit=PlayLimit;
        using(new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var owner=PlayMutex(request+"Owner"))
        using(var gate=PlayMutex(request+"Running"))
        using(var active=PlayEvent(request))
        {
            Require(owner.WaitOne(0),refused);
            try
            {
                var info=PlayCommand(source,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),request),id,Environment.TickCount,PlayPin.Sha256);
                // Shell execution can block on the consent dialog itself.
                var ended=Task.Run(()=>
                {
                    try
                    {
                        using(var process=Process.Start(info))
                            return process==null || (process.WaitForExit(limit) && process.ExitCode==0);
                    }
                    catch(System.ComponentModel.Win32Exception) { return false; }
                });
                Require(Passage.AwaitAddresses(()=>missing.All(Passage.IsAddressOfThisPc),ended,limit,CancellationToken.None),refused);
            }
            finally
            {
                active.Reset();
                owner.ReleaseMutex();
                try { Require(gate.WaitOne(6000),"Windows is still closing the address command."); }
                catch(AbandonedMutexException) { /* helper exited while holding the gate */ }
                gate.ReleaseMutex();
            }
        }
    }

    // The games talk through this program, so the window stays until the last one is closed.
    static bool RoadInUse()
    {
        if(!RoadIsOpen) return false;
        try { return RunningClients(Root).Count!=0; }
        catch(Exception) { return false; /* no readable record of a game */ }
    }
#endif
}
#endif
