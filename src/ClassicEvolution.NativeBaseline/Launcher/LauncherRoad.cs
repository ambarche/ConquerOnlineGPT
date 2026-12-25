#if ORIGINAL_NEW_GENERATION
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

// The way to a server on another PC (docs/DECISION.md, part S5). The client knows only the address in its signed Server.dat, and
// Login then names the private address of the game server. Both stay as they are. With server-address.txt beside the launcher,
// Play gives these two addresses to this PC until the next restart (Windows asks for administrator rights), and the launcher carries
// what the client sends there to the door of the server. The client is not touched. Without the file nothing of this happens: the
// server is then on this PC or reached directly.
internal static partial class Launcher
{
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
            return new Passage(address,port,64,64,async client=>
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

    // For the internal loopback interface only, so no other PC sees these addresses, and not stored: a restart of Windows removes them.
    static string AddressCommand(string netsh,IEnumerable<string> addresses)
    {
        return "/d /c \""+String.Join(" & ",addresses.Select(x=>"\""+netsh+"\" interface ipv4 add address name="+
            System.Net.NetworkInformation.NetworkInterface.LoopbackInterfaceIndex+" address="+x+" mask=255.255.255.255 store=active skipassource=true"))+"\"";
    }
    static void GiveAddresses(string[] addresses)
    {
        const string refused="Windows did not give the addresses of the game to this PC. Press Play again and answer Yes.";
        var missing=addresses.Where(x=>!Passage.IsAddressOfThisPc(x)).ToArray();
        if(missing.Length==0) return;
        Progress("Windows asks for administrator rights now. Answer Yes, so that the game finds the server.\nThis is needed once after each start of the PC.",0);
        string system=Environment.SystemDirectory;
        var info=new ProcessStartInfo(Path.Combine(system,"cmd.exe"),AddressCommand(Path.Combine(system,"netsh.exe"),missing)) {
            UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=system };
        const int limit=30000; // counted from the Yes; Windows closes its question itself after 2 minutes
        Process process;
        try { process=Process.Start(info); }
        catch(System.ComponentModel.Win32Exception error) { Note("ROAD_ADDRESS "+error.NativeErrorCode); throw new InvalidDataException(refused); }
        var ended=process==null?Task.FromResult(true):Task.Run(()=>{ using(process) process.WaitForExit(limit); return true; });
        Require(Passage.AwaitAddresses(()=>missing.All(Passage.IsAddressOfThisPc),ended,limit,CancellationToken.None),refused);
        Note("ROAD_ADDRESS PASS");
    }

    // The games talk through this program, so the window stays until the last one is closed.
    static bool RoadInUse()
    {
        if(!RoadIsOpen) return false;
        try { return RunningClients(Root).Count!=0; }
        catch(Exception) { return false; /* no readable record of a game */ }
    }
}
#endif
