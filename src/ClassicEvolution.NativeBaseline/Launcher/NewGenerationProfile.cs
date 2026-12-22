#if ORIGINAL_NEW_GENERATION
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;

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
                "The Albetros profile requires Login 9959/9960 and Game 5816.");
            return new[]{9959,9960,5816};
        }
        Require(login>0&&login<=65535&&game>0&&game<=65535&&login!=game,
            "New Generation requires distinct Login and Game ports.");
        return new[]{login,game};
    }

    // Server.dat is pinned and names one public address. The client may start only
    // while that address belongs to this PC. The launcher does not contact it before
    // that is known, and Play does not start the client against a stranger's server.
    static void RequireLocalEndpoint(string configured,int[] ports)
    {
        Require(IsAddressOfThisPc(configured),"The client's login address "+configured+
            " is not set up on this PC. Run Client-Address-ON.cmd, then start the server again.");
        foreach(int port in ports)
            Require(OriginalPortReachable(configured,port),"The local login server does not answer on "+configured+":"+port+". Play is unavailable.");
    }

    // Windows lets a socket bind only to an address of this PC. Nothing is sent.
    internal static bool IsAddressOfThisPc(string address)
    {
        try
        {
            using(var probe=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp))
                probe.Bind(new IPEndPoint(IPAddress.Parse(address),0));
            return true;
        }
        catch(SocketException){return false;}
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
