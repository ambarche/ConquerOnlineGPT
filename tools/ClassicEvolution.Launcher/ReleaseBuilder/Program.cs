using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

// Operator-side builder, not installed on player machines. Uses reviewed source,
// reviewed local runtime, and the existing nonexportable release signer only.
internal static partial class Program
{
    private static readonly string[] ClientNames = {
        "ClassicEvolution.WindowsLogin.deps.json", "ClassicEvolution.WindowsLogin.dll",
        "ClassicEvolution.WindowsLogin.exe", "ClassicEvolution.WindowsLogin.runtimeconfig.json"
    };
    private const string LauncherExe = "Classic Evolution Launcher.exe";
    private const string BootstrapExe = "Start Classic Evolution.exe";
    private const string Origin = "http://127.0.0.1:18765/";
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    private static void Ordinary(string path) => Require((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, "Unexpected link: " + path);
    private static string Hash(string path) { Ordinary(path); using var f = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(f)); }
    private static string Sub(string root, params string[] parts) => parts.Aggregate(root, Path.Combine);
    private static void Copy(string from, string to) { Ordinary(from); File.Copy(from, to, false); }
    private static void CopyTree(string from, string to)
    {
        Ordinary(from); Directory.CreateDirectory(to);
        foreach (var f in Directory.EnumerateFiles(from)) Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (var dir in Directory.EnumerateDirectories(from)) CopyTree(dir, Path.Combine(to, Path.GetFileName(dir)));
    }
    private static void Write(string path, string value) => File.WriteAllText(path, value, new UTF8Encoding(false));
    private static Process Begin(string exe, string cwd, params string[] args)
    {
        var info = new ProcessStartInfo(exe) { WorkingDirectory = cwd, UseShellExecute = false, CreateNoWindow = true };
        foreach (string arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new InvalidOperationException("Could not start " + Path.GetFileName(exe));
    }
    private static void Run(string exe, string cwd, int seconds, params string[] args)
    {
        using var p = Begin(exe, cwd, args);
        if (!p.WaitForExit(seconds * 1000)) { p.Kill(true); p.WaitForExit(); throw new TimeoutException(Path.GetFileName(exe) + " timed out"); }
        Require(p.ExitCode == 0, Path.GetFileName(exe) + " returned " + p.ExitCode);
    }
    private static void Compile(string csc, string cwd, string output, bool gui, params string[] sources)
    {
        var args = new List<string> { "/nologo", "/optimize+", gui ? "/target:winexe" : "/target:exe", "/out:" + output };
        if (gui) args.AddRange(new[] { "/r:System.Windows.Forms.dll", "/r:System.Drawing.dll" });
        args.AddRange(sources);
        Run(csc, cwd, 60, args.ToArray());
    }
    private static void VerifyLog(string path, string marker) => Require(File.ReadAllText(path).Contains(marker, StringComparison.Ordinal), "Expected evidence missing: " + marker);
    private static void MainBuild(string[] args)
    {
        Require(args.Length == 7, "Usage: ReleaseBuilder repo-root dotnet-host approved-host-sha256 sequence version ledger new-output-dir");
        string repo = Path.GetFullPath(args[0]), dotnet = Path.GetFullPath(args[1]), pin = args[2].ToUpperInvariant();
        int sequence = int.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture);
        string version = args[4], ledger = Path.GetFullPath(args[5]), output = Path.GetFullPath(args[6]);
        Require(sequence > 0 && version.Length == 7 && version.All(Uri.IsHexDigit), "Invalid release identifier.");
        Require(Path.GetFileName(dotnet).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase) && pin.Length == 64 && pin.All(Uri.IsHexDigit) && Hash(dotnet) == pin, "Reviewed runtime host hash mismatch.");
        Require(!Directory.Exists(output) && !File.Exists(output), "Output directory already exists.");
        Ordinary(repo); Ordinary(ledger);
        string source = Sub(repo, "tools", "ClassicEvolution.Launcher");
        string client = Sub(repo, "tools", "ClassicEvolution.WindowsLogin");
        string server = Sub(repo, "src", "ClassicEvolution.Server", "ClassicEvolution.Server.csproj");
        string signer = Sub(source, "ReleaseSigner", "ReleaseSigner.csproj");
        string acceptance = Sub(repo, "VersionAcceptance", "VersionAcceptance.csproj");
        string csc = Sub(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Microsoft.NET", "Framework64", "v4.0.30319", "csc.exe");
        // Refuse an existing patch listener rather than stop a service.
        using var http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(2) };
        Require(!System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(p => p.Port == 18765), "Patch port already in use.");
        Directory.CreateDirectory(output);
        string release = Sub(output, "PatchRelease"), build = Sub(output, "Build"), package = Sub(output, "PortableClient");
        Directory.CreateDirectory(release); Directory.CreateDirectory(build); Directory.CreateDirectory(package);
        Console.WriteLine("BUILDING SERVER, CLIENT AND EXISTING SIGNER");
        Run(dotnet, repo, 180, "build", server, "-c", "Release");
        Run(dotnet, repo, 180, "build", Sub(client, "ClassicEvolution.WindowsLogin.csproj"), "-c", "Release", "/p:ClientReleaseVersion=" + version);
        Run(dotnet, repo, 180, "build", signer, "-c", "Release");
        Run(dotnet, repo, 120, "run", "--project", acceptance, "-c", "Release", "--no-launch-profile", "--", version);
        Console.WriteLine("SERVER VERSION ACCEPTANCE PASS");
        string clientBin = Sub(client, "bin", "Release", "net10.0-windows");
        foreach (string name in ClientNames) Copy(Sub(clientBin, name), Sub(release, name));
        string manifest = Sub(release, "client-manifest.txt");
        Write(manifest, "version=" + version + "\n" + string.Join("\n", ClientNames.OrderBy(n => n, StringComparer.Ordinal).Select(n => Hash(Sub(release,n)) + " " + n)) + "\n");
        string releasePin = Sub(build, "ReleasePin.cs");
        Write(releasePin, "internal static class ReleasePin { public const string ManifestHash=\"" + Hash(manifest) + "\"; public const string RuntimeHash=\"" + pin + "\"; public const string PatchOrigin=\"" + Origin + "\"; }\n");
        Compile(csc, repo, Sub(release, "launcher-next.exe"), true, Sub(source,"Launcher.cs"), releasePin);
        Compile(csc, repo, Sub(output,"PatchHost.exe"), false, Sub(source,"PatchHost.cs"));
        // Reserve the next release sequence only after successful builds/tests.
        string publicKey = Sub(build,"ReleasePublicKey.cs");
        Run(dotnet, repo, 30, Sub(source,"ReleaseSigner","bin","Release","net10.0-windows","ReleaseSigner.dll"), release, sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), ledger, publicKey);
        Compile(csc, repo, Sub(package,BootstrapExe), true, Sub(source,"Bootstrap.cs"), publicKey);
        Copy(Sub(release,"launcher-next.exe"),Sub(package,LauncherExe));
        Copy(Sub(release,"launcher-release.signed"),Sub(package,"launcher-installed.signed"));
        string cache = Sub(package,"PatchCache"); Directory.CreateDirectory(cache);
        foreach (string name in ClientNames.Append("client-manifest.txt")) Copy(Sub(release,name),Sub(cache,name));
        string runtimeRoot=Path.GetDirectoryName(dotnet)!, runtime=Sub(package,"Runtime");
        Directory.CreateDirectory(runtime);
        foreach (string name in new[]{"dotnet.exe","LICENSE.txt","ThirdPartyNotices.txt"}) Copy(Sub(runtimeRoot,name),Sub(runtime,name));
        CopyTree(Sub(runtimeRoot,"host","fxr"),Sub(runtime,"host","fxr"));
        foreach (string name in new[]{"Microsoft.NETCore.App","Microsoft.WindowsDesktop.App"}) CopyTree(Sub(runtimeRoot,"shared",name),Sub(runtime,"shared",name));
        Require(Hash(Sub(runtime,"dotnet.exe"))==pin,"Bundled runtime host mismatch.");
        Write(Sub(package,"runtime-local.txt"), "Runtime\\dotnet.exe\n"+pin+"\n");
        Write(Sub(package,"README.txt"), "Classic Evolution private GMTest launcher\nOpen Start Classic Evolution.exe.\nThe signed bootstrap verifies or updates the launcher, which installs or repairs the approved client.\nFor login, the existing GMTest server must be running on port 18080 with matching required version "+version+".\nThis is a client-only kit, not a complete game or original Conquer client. Patch host is private loopback only.\nMicrosoft runtime license and notices are in Runtime.\n");
        // Isolated real HTTP installation. No installed launcher/client/cache at test start.
        string net=Sub(output,"NetworkAcceptance");Directory.CreateDirectory(net);
        Copy(Sub(package,BootstrapExe),Sub(net,BootstrapExe));
        Write(Sub(net,"runtime-local.txt"),dotnet+"\n"+pin+"\n");
        using (var host=Begin(Sub(output,"PatchHost.exe"),output,release,"--test-interrupt"))
        {
            try {
                bool ready=false;
                for(int i=0;i<30&&!host.HasExited;i++){
                    try{using var r=http.GetAsync(Origin+"client-manifest.txt").GetAwaiter().GetResult();if(r.StatusCode==HttpStatusCode.OK){ready=true;break;}}catch(HttpRequestException){}catch(TaskCanceledException){}
                    Thread.Sleep(150);
                }
                Require(ready,"Private patch host did not become ready.");
                Run(Sub(net,BootstrapExe),net,90,"--startup-test");
                VerifyLog(Sub(net,"bootstrap.log"),"SIGNED LAUNCHER PASS sequence="+sequence+" changed=1");
                VerifyLog(Sub(net,"launcher-result.log"),"DOWNLOAD RETRY ClassicEvolution.WindowsLogin.dll");
                VerifyLog(Sub(net,"launcher-result.log"),"PATCH PASS version="+version+" files_changed=4 downloaded=5");
                Run(Sub(net,BootstrapExe),net,60,"--startup-test-maximized");
                VerifyLog(Sub(net,"launcher-result.log"),"PATCH PASS version="+version+" files_changed=0 downloaded=0");
                VerifyLog(Sub(net,"launcher-result.log"),"display=maximized");
                // Corrupt only the isolated test copy, remove its matching cache,
                // then require the exact one-file repair from the approved release.
                string dll=ClientNames.Single(n=>n.EndsWith(".dll",StringComparison.Ordinal));
                File.AppendAllText(Sub(net,"WindowsClient",dll),"TEST_CORRUPTION");
                File.Delete(Sub(net,"PatchCache",dll));
                Run(Sub(net,BootstrapExe),net,60,"--startup-test");
                VerifyLog(Sub(net,"launcher-result.log"),"PATCH PASS version="+version+" files_changed=1 downloaded=1");
                Require(Hash(Sub(net,"WindowsClient",dll))==Hash(Sub(release,dll)),"Repaired DLL mismatch.");
                Console.WriteLine("NETWORK INSTALL, INTERRUPTED TRANSFER, REPEAT UPDATE AND REPAIR PASS");
            } finally { if(!host.HasExited){host.Kill();host.WaitForExit();} }
        }
        string zip=Sub(output,"CCE-Launcher-"+version+"-Private.zip");
        ZipFile.CreateFromDirectory(package,zip,CompressionLevel.Fastest,false);
        string extracted=Sub(output,"ArchiveAcceptance"); ZipFile.ExtractToDirectory(zip,extracted);
        Run(Sub(extracted,BootstrapExe),extracted,60,"--startup-test");
        VerifyLog(Sub(extracted,"bootstrap.log"),"OFFLINE VERIFIED sequence="+sequence);
        VerifyLog(Sub(extracted,"launcher-result.log"),"PATCH PASS version="+version+" files_changed=4 downloaded=0");
        Run(Sub(extracted,BootstrapExe),extracted,60,"--startup-test-maximized");
        VerifyLog(Sub(extracted,"launcher-result.log"),"display=maximized");
        Console.WriteLine("EXTRACTED PORTABLE PACKAGE ACCEPTANCE PASS");
        string evidence="PRIVATE_RELEASE_READY\nversion="+version+"\nsequence="+sequence+"\narchive_sha256="+Hash(zip)+"\narchive_bytes="+new FileInfo(zip).Length+"\nmanifest_sha256="+Hash(manifest)+"\nlauncher_sha256="+Hash(Sub(release,"launcher-next.exe"))+"\nbootstrap_sha256="+Hash(Sub(package,BootstrapExe))+"\npatch_host_sha256="+Hash(Sub(output,"PatchHost.exe"))+"\nserver_version_gate=loopback_synthetic_auth_pass\nnetwork_install_retry_repair=pass\narchive_install_startup=pass\nscope=private_GMTest_launcher_only\n";
        Write(Sub(output,"RELEASE-READY.txt"),evidence);Console.WriteLine(evidence);
    }
    static int Main(string[] args)
    {
        try
        {
            switch (args.FirstOrDefault())
            {
                case "--original-fixture": OriginalFixture(args); break;
                case "--stage-newgeneration-data": StageNewGenerationData(args); break;
                default: MainBuild(args); break;
            }
            return 0;
        }
        catch(Exception e) { Console.Error.WriteLine(e.GetType().Name+": "+e.Message); return 1; }
    }
}
