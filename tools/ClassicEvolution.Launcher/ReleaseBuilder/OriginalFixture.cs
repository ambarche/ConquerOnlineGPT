using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

// Private test package only. Never bundles or launches a vendor executable.
internal static partial class Program
{
    private const string FixtureEntryHash = "9FB50C5BFD8EA1DE1C66151B25E60B7D4F4F56873618DA98ABB54090FB21AA75";
    private static void OriginalFixture(string[] args)
    {
        Require(args.Length == 5, "Usage: --original-fixture repo-root reviewed-csc local-signed-fixture new-output");
        string repo = Path.GetFullPath(args[1]), csc = Path.GetFullPath(args[2]),
            entry = Path.GetFullPath(args[3]), output = Path.GetFullPath(args[4]);
        Require(!File.Exists(output) && !Directory.Exists(output), "Output already exists.");
        Require(Hash(entry) == FixtureEntryHash, "Previously reviewed fixture hash mismatch.");
        Ordinary(repo); Ordinary(csc);
        Require(!System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(p=>p.Port==18765), "Patch port already occupied.");
        string src=Sub(repo,"tools","ClassicEvolution.Launcher");
        string build=Sub(output,"Build"), pkg=Sub(output,"PortableLauncher"), release=Sub(output,"PatchRelease");
        string client=Sub(pkg,"OriginalClient"), data=Sub(client,"data"), cache=Sub(pkg,"PatchCache");
        foreach(string dir in new[]{build,release,data,cache}) Directory.CreateDirectory(dir);
        Write(Sub(client,"version.dat"),"fixture-5517\n");
        Write(Sub(data,"first.txt"),"Classic Evolution test asset one\n");
        Write(Sub(data,"second.txt"),"Classic Evolution test asset two\n");
        string manifest=Sub(pkg,"original-client-manifest.txt");
        Write(manifest,FixtureEntryHash+"|Conquer.exe\n"+Hash(Sub(client,"version.dat"))+"|version.dat\n"+
            Hash(Sub(data,"first.txt"))+"|data\\first.txt\n"+Hash(Sub(data,"second.txt"))+"|data\\second.txt\n");
        foreach(string file in new[]{"first.txt","second.txt"}){
            string from=Sub(data,file), name="original-"+Hash(from)+".bin";
            Copy(from,Sub(cache,name)); Copy(from,Sub(release,name));
        }
        Write(Sub(release,"original-repair-objects.txt"),string.Join("\n",Directory.EnumerateFiles(cache).Select(Path.GetFileName))+"\n");
        string pins=Sub(build,"FixturePins.cs");
        Write(pins,"internal static class OriginalClientPin { public const string ManifestHash=\""+Hash(manifest)+
            "\", EntryFile=\"Conquer.exe\", Version=\"fixture-5517\", Arguments=\"\"; }\n"+
            "internal static class OriginalRepairPin { public static readonly string[] Files={@\"data\\first.txt\",@\"data\\second.txt\"}; }\n"+
            "internal static class ReleasePin { public const string ManifestHash=\""+new string('0',64)+
            "\", RuntimeHash=\""+new string('0',64)+"\", PatchOrigin=\""+Origin+"\"; }\n");
        using var rsa=RSA.Create(2048);
        var pub=rsa.ExportParameters(false);
        string key=Sub(build,"ReleasePublicKey.cs");
        Write(key,"internal static class ReleasePublicKey { public const string Modulus=\""+Convert.ToBase64String(pub.Modulus!)+
            "\", Exponent=\""+Convert.ToBase64String(pub.Exponent!)+"\"; }\n");
        void BuildLauncher(string exe,int seq){
            string version=Sub(build,"Version"+seq+".cs");
            Write(version,"[assembly:System.Reflection.AssemblyVersion(\"1.0."+seq+".0\")]\n");
            Run(csc,repo,60,"/nologo","/target:winexe","/platform:x86",
                "/define:ORIGINAL_CLIENT_BASELINE,ORIGINAL_CLIENT_REPAIR,ORIGINAL_FIXTURE_ONLY",
                "/r:System.Windows.Forms.dll","/r:System.Drawing.dll","/out:"+exe,
                Sub(src,"Launcher.cs"),Sub(src,"OriginalBaseline.cs"),Sub(src,"OriginalRepair.cs"),pins,version);
        }
        void Sign(string exe,int seq,string desc){
            byte[] payload=Encoding.ASCII.GetBytes("CCE-private-original-launcher-v1\nsequence="+seq+
                "\nlength="+new FileInfo(exe).Length+"\nsha256="+Hash(exe));
            Write(desc,Convert.ToBase64String(payload)+"\n"+
                Convert.ToBase64String(rsa.SignData(payload,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))+"\n");
        }
        string launcher=Sub(pkg,LauncherExe), boot=Sub(pkg,BootstrapExe);
        BuildLauncher(launcher,1);
        Sign(launcher,1,Sub(pkg,"launcher-installed.signed"));
        BuildLauncher(Sub(release,"launcher-next.exe"),2);
        Sign(Sub(release,"launcher-next.exe"),2,Sub(release,"launcher-release.signed"));
        Run(csc,repo,60,"/nologo","/target:winexe","/platform:x86","/define:ORIGINAL_CLIENT_BASELINE",
            "/r:System.Windows.Forms.dll","/out:"+boot,Sub(src,"Bootstrap.cs"),key);
        Compile(csc,repo,Sub(output,"PatchHost.exe"),false,Sub(src,"PatchHost.cs"));
        Write(Sub(pkg,"README.txt"),"Classic Evolution integrated launcher TEST FIXTURE ONLY.\n"+
            "Game launch is disabled at compile time. No game or third-party executable is bundled.\n"+
            "Start Classic Evolution.exe opens the signed launcher; settings and TCP diagnostics are available.\n"+
            "Repair verification requires the separately provisioned reviewed local signed fixture, never a game executable.\n"+
            "The disposable test signing key is not a production identity. Private loopback updates only.\n");
        string zip=Sub(output,"CCE-Integrated-Launcher-Fixture.zip");
        ZipFile.CreateFromDirectory(pkg,zip,CompressionLevel.Fastest,false);
        string install=Sub(output,"ArchiveAcceptance");
        ZipFile.ExtractToDirectory(zip,install);
        Require(!File.Exists(Sub(install,"OriginalClient","Conquer.exe")),"Vendor executable in archive.");
        // Local acceptance only: supply reviewed signed fixture; never run it.
        Copy(entry,Sub(install,"OriginalClient","Conquer.exe"));
        string installedBoot=Sub(install,BootstrapExe);
        Run(installedBoot,install,30,"--check");
        VerifyLog(Sub(install,"bootstrap.log"),"OFFLINE VERIFIED sequence=1");
        File.Delete(Sub(install,"OriginalClient","data","first.txt"));
        Run(installedBoot,install,30,"--patch");
        VerifyLog(Sub(install,"launcher-result.log"),"files_changed=1 downloaded=0");
        Require(Hash(Sub(install,"OriginalClient","data","first.txt"))==Hash(Sub(data,"first.txt")),"Offline repair mismatch.");
        Console.WriteLine("ARCHIVE EXTRACT + OFFLINE REPAIR PASS");
        using var http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(2)};
        using(var host=Begin(Sub(output,"PatchHost.exe"),output,release,"--original-repair")){
            try{
                bool ready=false;
                for(int i=0;i<30&&!host.HasExited;i++){
                    try{using var resp=http.GetAsync(Origin+"launcher-release.signed").GetAwaiter().GetResult();if(resp.IsSuccessStatusCode){ready=true;break;}}
                    catch(HttpRequestException){}catch(TaskCanceledException){}
                    Thread.Sleep(150);
                }
                Require(ready,"Patch host did not become ready.");
                File.AppendAllText(Sub(install,"OriginalClient","data","second.txt"),"CORRUPT");
                File.Delete(Sub(install,"PatchCache","original-"+Hash(Sub(data,"second.txt"))+".bin"));
                Run(installedBoot,install,30,"--patch");
                VerifyLog(Sub(install,"bootstrap.log"),"SIGNED LAUNCHER PASS sequence=2 changed=1");
                VerifyLog(Sub(install,"launcher-result.log"),"files_changed=1 downloaded=1");
                Require(Hash(Sub(install,LauncherExe))==Hash(Sub(release,"launcher-next.exe")),"Updated launcher mismatch.");
                Require(Hash(Sub(install,"OriginalClient","data","second.txt"))==Hash(Sub(data,"second.txt")),"Network repair mismatch.");
                Console.WriteLine("SIGNED UPDATE + NETWORK REPAIR PASS");
            }finally{if(!host.HasExited){host.Kill();host.WaitForExit();}}
        }
        Run(installedBoot,install,30,"--check");
        VerifyLog(Sub(install,"bootstrap.log"),"OFFLINE VERIFIED sequence=2");
        Run(installedBoot,install,30,"--patch");
        VerifyLog(Sub(install,"launcher-result.log"),"files_changed=0 downloaded=0");
        // Direct and bootstrap-driven startup are deliberately rejected.
        using(var p=Begin(installedBoot,install,"--startup-test")){
            Require(p.WaitForExit(30000)&&p.ExitCode==1,"Fixture unexpectedly allowed game launch.");
        }
        Require(!File.Exists(Sub(install,"client-process.txt")),"Unexpected client process marker.");
        string proof="INTEGRATED_FIXTURE PASS\narchive_sha256="+Hash(zip)+"\narchive_bytes="+new FileInfo(zip).Length+
            "\narchive_extract=pass\noffline_repair=pass\nsigned_update=pass\nnetwork_repair=pass\nupdated_offline=pass\ngame_launch_disabled=pass\n";
        Write(Sub(output,"RELEASE-READY.txt"),proof);Console.WriteLine(proof);
    }
}
