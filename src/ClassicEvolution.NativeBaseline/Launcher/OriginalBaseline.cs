#if ORIGINAL_CLIENT_REPAIR && !ORIGINAL_CLIENT_BASELINE
#error Original repair requires the original client profile.
#endif
#if ORIGINAL_CLIENT_BASELINE && LOCAL_ALBETROS_EVALUATION
#error Select exactly one launcher target.
#endif
#if ORIGINAL_NEW_GENERATION && (!ORIGINAL_CLIENT_BASELINE || (ORIGINAL_CLIENT_REPAIR && !ORIGINAL_NEW_GENERATION_PORTABLE))
#error New Generation requires the original client baseline and uses repair only in portable installations.
#endif
#if ORIGINAL_CLIENT_BASELINE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;

internal static partial class Launcher
{
    // Build-time pin must be generated from an independently qualified original
    // installation with a documented, authorized launch/endpoint contract.
    // A matching manifest alone is not a malware or compatibility assessment.
    static Dictionary<string,string> ReadOriginalManifest()
    {
        Ordinary(Root);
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
                Require(segment.Length>0&&segment!="."&&segment!=".."&&segment.TrimEnd(' ','.')==segment&&segment.IndexOfAny(Path.GetInvalidFileNameChars())<0,"Invalid original file path.");
            }
#if ORIGINAL_NEW_GENERATION_PORTABLE
            Require(!NewGenerationInstallation.IsLauncherPath(relative),"The game manifest includes a launcher-owned path.");
#endif
            Require(!expected.ContainsKey(relative),"Duplicate original file.");
            expected.Add(relative,line.Substring(0,i));
        }
        Require(expected.ContainsKey(OriginalClientPin.EntryFile)&&expected.ContainsKey("version.dat"),"Original entry or version missing.");
        return expected;
    }

    static bool IsOriginalEntry(string relative)
    {
        return String.Equals(relative,OriginalClientPin.EntryFile,StringComparison.OrdinalIgnoreCase)||
            String.Equals(Path.GetFileName(relative),"Conquer.exe",StringComparison.OrdinalIgnoreCase);
    }
    // Files the game itself writes while it is played, exactly as found in the owner's own folder
    // compared with his rar: its settings, debug\*.log and *.dmp, and Log\server\character\setup.ini.
    // Pictures in screenshot are added. Without this, Play works once and is refused ever after.
    static bool WrittenByClient(string relative)
    {
        return System.Text.RegularExpressions.Regex.IsMatch(relative,
            @"\A(ini\\GameSetup\.ini|debug\\[^\\]+\.(log|dmp)|Log\\[^\\]+\\[0-9]+\\setup\.ini|screenshot\\[^\\]+\.(bmp|jpg|png|tga))\z",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }
    static void CheckOriginalTree(string root,Dictionary<string,string> manifest,HashSet<string> repairable)
    {
        Ordinary(root);
        var expected=new Dictionary<string,string>(manifest,StringComparer.OrdinalIgnoreCase);
        var pending=new Stack<string>();pending.Push(root);
        while(pending.Count>0){
            string dir=pending.Pop();Ordinary(dir);
            foreach(string item in Directory.GetFileSystemEntries(dir)){
                Ordinary(item);
                string relative=item.Substring(root.Length+1);
#if ORIGINAL_NEW_GENERATION_PORTABLE
                if(NewGenerationInstallation.IsLauncherPath(relative))continue;
#endif
                if(Directory.Exists(item)){pending.Push(item);continue;}
                if(WrittenByClient(relative)){expected.Remove(relative);continue;}
                string hash;
                Require(expected.TryGetValue(relative,out hash),"Unexpected original client file: "+relative);
                if(!repairable.Contains(relative))
                    Require(Matches(item,hash),"Original client integrity check failed: "+relative);
                // Hash pinning does not establish publisher trust. Check launchable game
                // entry points even when every byte matches the approved manifest.
                if(IsOriginalEntry(relative)
#if ORIGINAL_NEW_GENERATION
                    || IsNewGenerationDependency(relative)
#endif
                )
                    VerifyOriginalExecutableTrust(item,relative);
                expected.Remove(relative);
            }
        }
        foreach(string relative in expected.Keys)
            Require(repairable.Contains(relative)||WrittenByClient(relative),"Original client file missing: "+relative);
        string version=Path.Combine(root,"version.dat");
#if ORIGINAL_NEW_GENERATION
        VerifyNewGenerationVersion(version);
        VerifyNewGenerationEndpoint(root,manifest);
#else
        Require(File.ReadAllText(version).Trim()==OriginalClientPin.Version,"Original client version mismatch.");
#endif
    }

    static string OriginalClientDirectory()
    {
#if ORIGINAL_NEW_GENERATION
        return NewGenerationDirectory();
#else
        return Path.Combine(Root,"OriginalClient");
#endif
    }

    static string VerifyOriginal(out string executable)
    {
        string root=OriginalClientDirectory();
#if ORIGINAL_NEW_GENERATION
        Require(OriginalClientPin.EntryFile=="Conquer.exe"&&OriginalClientPin.Version=="5987",
            "Invalid New Generation launcher profile.");
        if(!File.Exists(Path.Combine(Root,"original-client-manifest.txt")))
        {
            // The Windows trust verdict is useful before a package can be approved.
            // A standalone file can never satisfy the launch checks below.
            string entry=Path.Combine(root,OriginalClientPin.EntryFile);
            Require(File.Exists(entry),"Conquer.exe is missing from the selected New Generation installation.");
            Ordinary(entry);
            VerifyOriginalExecutableTrust(entry,OriginalClientPin.EntryFile);
            throw new InvalidDataException("An approved New Generation executable, dependency and endpoint manifest is required.");
        }
#endif
        var manifest=ReadOriginalManifest();
        CheckOriginalTree(root,manifest,new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        executable=Path.Combine(root,OriginalClientPin.EntryFile);
        return OriginalClientPin.Version+"-original";
    }

    // Windows Authenticode policy, including certificate revocation. Fail closed
    // on any nonzero result; never change the Windows trust store or policy.
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct OriginalTrustFile {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string Path;
        public IntPtr FileHandle, KnownSubject;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct OriginalTrustData {
        public uint Size;
        public IntPtr PolicyData, SipData;
        public uint UIChoice, RevocationChecks, UnionChoice;
        public IntPtr FileInfo;
        public uint StateAction;
        public IntPtr StateData, UrlReference;
        public uint ProviderFlags, UIContext;
        public IntPtr SignatureSettings;
    }
    [DllImport("wintrust.dll", ExactSpelling=true)]
    static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref OriginalTrustData data);

    static bool ApprovedLegacyUnsignedOfficialFile(string path,string relative)
{
  string expected=null;
  if(String.Equals(relative,"DataThread.dll",StringComparison.OrdinalIgnoreCase)) expected="AF2A283415B3279B677C71581DD75E297D240B5384AEF0805F15EDCA0A33DCC2";
  if(String.Equals(relative,"C3_CORE_DLL.dll",StringComparison.OrdinalIgnoreCase)) expected="9730E9F0F526FD606B81CD440799A21F36A297A1019AF7539F0BC3CFE7F98CBB";
  if(String.Equals(relative,"graphic.dll",StringComparison.OrdinalIgnoreCase)) expected="2216C852550998CF0F899F9EEFC009D63D18A939EB23F8BF91E237EBF512E579";
  if(String.Equals(relative,"GraphicData.dll",StringComparison.OrdinalIgnoreCase)) expected="4CAFD5D8C959AD520933FF9FC36ECF7745779BC3A94226450D0C8919BCB0FD58";
  if(String.Equals(relative,"Role3D.dll",StringComparison.OrdinalIgnoreCase)) expected="6ACD3E5C1FC87D0BE4A843DDD726EF62CF067F2D07C2344652434572B8CB235C";
  if(String.Equals(relative,"TqPackage.dll",StringComparison.OrdinalIgnoreCase)) expected="BEA784D2B7F697D180F63847F9B7CD91B19493A6BC36056E5B7E51D922369EA1";
  if(String.Equals(relative,"TqPackageWdf.dll",StringComparison.OrdinalIgnoreCase)) expected="51312489C69CE51205CF2B84768A2BC875468E1177B092FED0ACA0B1EE14C571";
  return expected!=null && Matches(path,expected);
}

static bool ApprovedLegacyExpiredCertificateFile(string path,string relative)
{
  string expected=null;
  if(String.Equals(relative,"Conquer.exe",StringComparison.OrdinalIgnoreCase)) expected=OriginalClientPin.BootstrapHash;
  if(String.Equals(relative,"NdSafeDll.dll",StringComparison.OrdinalIgnoreCase)) expected="0D3E94337C1802B380CE598971397AE225BAA435F03E23F4BF158777F49378F8";
  // Byte-identical to original patch 5986, same NetDragon certificate as Conquer.exe (docs/inventory/gate2-patch-chain-20261222.md).
  if(String.Equals(relative,"Chat.dll",StringComparison.OrdinalIgnoreCase)) expected="ED9444535165D421FF8FBD036408ED58C4931FC7DDA5D0CBE969553F842BDD91";
  if(String.Equals(relative,"GameData.dll",StringComparison.OrdinalIgnoreCase)) expected="CB105401D6D3DFEEE28733962E523E54D7846D5CC3518DB98A432FC6FC6402A8";
  if(String.Equals(relative,"RoleView.dll",StringComparison.OrdinalIgnoreCase)) expected="CEE518B8A74FCF05868BC504A16A1A80F0D6A5700732BE13A88D19AA0B7BC84F";
  return expected!=null && Matches(path,expected);
}

// Owner-approved sandbox-only legacy packed Assist DLL. Never a host exception.
static bool IsApprovedWindowsSandboxGuest()
{
  try {
    var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
    if(identity==null || !identity.IsAuthenticated || identity.User==null) return false;
    return identity.Name.EndsWith(@"\WDAGUtilityAccount",StringComparison.OrdinalIgnoreCase)
      && identity.User.Value.EndsWith("-504",StringComparison.Ordinal)
      && Directory.Exists(@"C:\Users\WDAGUtilityAccount");
  } catch { return false; }
}
static bool ApprovedSandboxPackedAssist(string path,string relative)
{
  return String.Equals(relative,"Assist.dll",StringComparison.OrdinalIgnoreCase)
    && IsApprovedWindowsSandboxGuest()
    && Matches(path,"11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568");
}

static void VerifyOriginalExecutableTrust(string path,string relative)
    {
        var info=new OriginalTrustFile{Size=(uint)Marshal.SizeOf(typeof(OriginalTrustFile)),Path=path};
        IntPtr ptr=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(OriginalTrustFile)));
        try {
            Marshal.StructureToPtr(info,ptr,false);
            try {
                var action=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                var data=new OriginalTrustData{
                    Size=(uint)Marshal.SizeOf(typeof(OriginalTrustData)),
                    UIChoice=2, RevocationChecks=1, UnionChoice=1, FileInfo=ptr,
                    StateAction=1, ProviderFlags=0x80
                };
                int result;
                try { result=WinVerifyTrust(new IntPtr(-1),ref action,ref data); }
                finally {
                    data.StateAction=2;
                    WinVerifyTrust(new IntPtr(-1),ref action,ref data);
                }
                Require(result==0 || (unchecked((uint)result)==0x800B0101u && ApprovedLegacyExpiredCertificateFile(path,relative)) || (unchecked((uint)result)==0x800B0100u && ApprovedLegacyUnsignedOfficialFile(path,relative)) || (unchecked((uint)result)==0x800B0100u && ApprovedSandboxPackedAssist(path,relative)),"Original executable trust check failed: "+relative+
                    " (0x"+unchecked((uint)result).ToString("X8")+").");
            } finally { Marshal.DestroyStructure(ptr,typeof(OriginalTrustFile)); }
        } finally { Marshal.FreeHGlobal(ptr); }
    }

    // Diagnostic endpoints only: selecting a realm here never rewrites
    // the approved game's launch contract, Server.dat or authentication.
    sealed class OriginalPreferences
    {
        internal bool KeepOpen, AutoStatus;
        internal string Realm="local";
    }
    static string OriginalPreferencesPath { get { return Path.Combine(Root,"launcher-preferences.txt"); } }
    static OriginalPreferences ReadOriginalPreferences(out bool recovered)
    {
        recovered=false;
        try{
            Ordinary(Root);
            string path=OriginalPreferencesPath;
            if(!File.Exists(path)&&!Directory.Exists(path))return new OriginalPreferences();
            Ordinary(path);
            Require(new FileInfo(path).Length<=256,"Invalid preferences size.");
            string[] lines=File.ReadAllLines(path);
            Require(lines.Length==4&&lines[0]=="format=1"&&
                (lines[1]=="keepOpen=0"||lines[1]=="keepOpen=1")&&
                (lines[2]=="realm=local"||lines[2]=="realm=private")&&
                (lines[3]=="autoStatus=0"||lines[3]=="autoStatus=1"),"Invalid launcher preferences.");
            return new OriginalPreferences{KeepOpen=lines[1]=="keepOpen=1",
                Realm=lines[2].Substring(6),AutoStatus=lines[3]=="autoStatus=1"};
        }catch(IOException){recovered=true;return new OriginalPreferences();}
        catch(UnauthorizedAccessException){recovered=true;return new OriginalPreferences();}
        catch(InvalidDataException){recovered=true;return new OriginalPreferences();}
    }
    static void SaveOriginalPreferences(OriginalPreferences prefs)
    {
        Ordinary(Root);
        Require(prefs.Realm=="local"||prefs.Realm=="private","Invalid diagnostic realm.");
        string path=OriginalPreferencesPath;
        string temp=Path.Combine(Root,".preferences-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                using(var writer=new StreamWriter(stream)){
                    writer.WriteLine("format=1");
                    writer.WriteLine("keepOpen="+(prefs.KeepOpen?"1":"0"));
                    writer.WriteLine("realm="+prefs.Realm);
                    writer.WriteLine("autoStatus="+(prefs.AutoStatus?"1":"0"));
                    writer.Flush();stream.Flush(true);
                }
            }
            if(File.Exists(path)){Ordinary(path);File.Replace(temp,path,null);}
            else{Require(!Directory.Exists(path),"Invalid preferences path.");File.Move(temp,path);}
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }

    static string OriginalRealmAddress(string mode)
    {
        if(mode=="local")return "127.0.0.1";
        if(mode=="private")
#if ORIGINAL_NEW_GENERATION
            return NewGenerationPrivateAddress().ToString();
#else
            return "169.254.68.168";
#endif
        throw new InvalidDataException("Unsupported diagnostic realm.");
    }
    static bool OriginalPortReachable(string address,int port)
    {
        try{
            using(var client=new TcpClient(AddressFamily.InterNetwork)){
                var result=client.BeginConnect(IPAddress.Parse(address),port,null,null);
                using(var wait=result.AsyncWaitHandle){
                    if(!wait.WaitOne(1200))return false;
                    client.EndConnect(result);
                    return client.Connected;
                }
            }
        }catch(SocketException){return false;}
        catch(TimeoutException){return false;}
    }
    static string OriginalRealmStatus(string mode,out bool ready)
    {
        string address=OriginalRealmAddress(mode);
#if ORIGINAL_NEW_GENERATION
        int[] ports=NewGenerationPorts();
#else
        int[] ports={9959,9960,5816};
#endif
        var tasks=new Task<bool>[ports.Length];
        for(int i=0;i<ports.Length;i++){
            int port=ports[i];
            tasks[i]=Task.Factory.StartNew(()=>OriginalPortReachable(address,port),
                System.Threading.CancellationToken.None,TaskCreationOptions.None,TaskScheduler.Default);
        }
        Task.WaitAll(tasks);
        ready=true;
        var parts=new List<string>();
        for(int i=0;i<ports.Length;i++){
            bool up=tasks[i].Result;ready&=up;
            parts.Add(ports[i]+": "+(up?"Reachable":"Unavailable"));
        }
        return address+" | "+String.Join(" | ",parts)+"\nTCP only; login and gameplay not verified.";
    }
    static int OriginalRealmCommand(string mode)
    {
        bool ready;string status=OriginalRealmStatus(mode,out ready);
        Log("REALM_STATUS "+status.Replace("\n"," "));
        return ready?0:1;
    }
    static void OpenOriginalLocation(bool log)
    {
        Ordinary(Root);
        string path=log?Path.Combine(Root,"launcher-result.log"):OriginalClientDirectory();
        Ordinary(path);
        if(log)Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+path+"\""){UseShellExecute=false});
        else Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+path+"\""){UseShellExecute=false});
    }
    static void CloseTrackedOriginal()
    {
        string marker=Path.Combine(Root,"client-process.txt");
        if(!File.Exists(marker))throw new InvalidOperationException("No client started by this launcher.");
        Ordinary(marker);var lines=File.ReadAllLines(marker);
        int pid;long ticks;
        Require(lines.Length==2&&Int32.TryParse(lines[0],out pid)&&Int64.TryParse(lines[1],out ticks),"Invalid client process record.");
        using(var child=Process.GetProcessById(Int32.Parse(lines[0]))){
            Require(!child.HasExited&&child.StartTime.ToUniversalTime().Ticks==Int64.Parse(lines[1]),"Tracked client is no longer running.");
            string expected=Path.Combine(OriginalClientDirectory(),OriginalClientPin.EntryFile);
            Require(String.Equals(child.MainModule.FileName,expected,StringComparison.OrdinalIgnoreCase),"Tracked process is not the approved client.");
            Require(child.CloseMainWindow(),"Client has no closable window.");
            Require(child.WaitForExit(5000),"Client did not close normally. Close it from the game window.");
            Log("CLIENT_CLOSE PASS pid="+child.Id);
        }
    }
#if ORIGINAL_NEW_GENERATION
    static void RequireNewGenerationRealmReady()
    {
        RequireLocalEndpoint(OriginalClientPin.EndpointAddress,new[]{9959,9960});
        bool ready;
        string status=OriginalRealmStatus("private",out ready);
        Require(ready,"All configured Albetros Login and Game listeners must be reachable before Play. "+status);
    }
#endif
    static ProcessStartInfo OriginalStartInfo(string executable)
    {
        // Never inject a DLL, patch an executable, rewrite authentication, or
        // redirect a connection. Entry and arguments are fixed at build time.
#if ORIGINAL_NEW_GENERATION
        RequireNewGenerationRealmReady();
#endif
        return new ProcessStartInfo(executable,OriginalClientPin.Arguments){
            WorkingDirectory=Path.GetDirectoryName(executable),
            UseShellExecute=false,
            CreateNoWindow=false
        };
    }
}
#endif
