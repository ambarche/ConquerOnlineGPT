using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Handoff;
using ClassicEvolution.World;

internal static class NativeWorldAcceptance
{
    private delegate bool EnumProc(IntPtr hwnd, IntPtr state);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr hwnd, EnumProc callback, IntPtr state);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="SendMessageTimeoutW")] private static extern IntPtr TextMessage(IntPtr hwnd,uint msg,IntPtr w,string text,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="SendMessageTimeoutW")] private static extern IntPtr ReadMessage(IntPtr hwnd,uint msg,IntPtr w,StringBuilder text,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll", EntryPoint="SendMessageTimeoutW")] private static extern IntPtr Message(IntPtr hwnd,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    private static void Require(bool ok,string message) { if(!ok) throw new InvalidOperationException(message); }
    private static void Pass(string message) => Console.WriteLine(message+" PASS");
    private static string Class(IntPtr h) { var s=new StringBuilder(256); GetClassName(h,s,s.Capacity); return s.ToString(); }
    private static string Label(IntPtr h) {
        // Never read EDIT controls (including the password field).
        if(Class(h).Contains(".EDIT.",StringComparison.OrdinalIgnoreCase)) return "";
        var s=new StringBuilder(512); ReadMessage(h,0x000D,(IntPtr)s.Capacity,s,2,500,out _); return s.ToString();
    }
    private static List<IntPtr> Children(Process p) {
        p.Refresh(); var handles=new List<IntPtr>();
        if(p.HasExited||p.MainWindowHandle==IntPtr.Zero) return handles;
        EnumChildWindows(p.MainWindowHandle,(h,_)=>{if(IsWindowVisible(h))handles.Add(h);return true;},IntPtr.Zero);
        return handles;
    }
    private static IntPtr Button(Process p,string name) => Children(p).FirstOrDefault(h=>Class(h).Contains(".BUTTON.",StringComparison.OrdinalIgnoreCase)&&IsWindowEnabled(h)&&Label(h)==name);
    private static async Task Wait(Func<bool> test,string label,int seconds=20){
        var timer=Stopwatch.StartNew();
        while(timer.Elapsed<TimeSpan.FromSeconds(seconds)){if(test())return;await Task.Delay(100);}
        throw new TimeoutException(label);
    }
    private static async Task Click(Process p,string name) {
        IntPtr h=IntPtr.Zero;await Wait(()=> (h=Button(p,name))!=IntPtr.Zero,"Button unavailable: "+name);
        Require(Message(h,0x00F5,IntPtr.Zero,IntPtr.Zero,2,5000,out _)!=IntPtr.Zero,"Button invocation failed: "+name);
    }
    private static async Task Status(Process p,string text) => await Wait(()=>Children(p).Any(h=>Label(h)==text),"Expected status not shown: "+text);
    private static async Task SignIn(Process p,string login,string password) {
        await Wait(()=>Button(p,"Sign in")!=IntPtr.Zero,"Sign-in window missing");
        var fields=Children(p).Where(h=>Class(h).Contains(".EDIT.",StringComparison.OrdinalIgnoreCase)&&IsWindowEnabled(h))
            .OrderBy(h=>{GetWindowRect(h,out var r);return r.Top;}).ToArray();
        Require(fields.Length>=2,"Account fields not found.");
        Require(TextMessage(fields[0],0x000C,IntPtr.Zero,login,2,3000,out _)!=IntPtr.Zero,"Account input failed.");
        Require(TextMessage(fields[1],0x000C,IntPtr.Zero,password,2,3000,out _)!=IntPtr.Zero,"Password input failed.");
        await Click(p,"Sign in");
    }
    private static Process Start(string executable,string root,params string[] args) {
        var info=new ProcessStartInfo(executable){WorkingDirectory=root,UseShellExecute=false};
        foreach(var arg in args)info.ArgumentList.Add(arg);
        return Process.Start(info)??throw new InvalidOperationException("Process start failed.");
    }
    private static async Task Close(Process p) {
        Require(!p.HasExited,"Expected client was not running.");
        // Retain a process handle before the window closes so ExitCode is available
        // even for a child discovered by PID rather than Process.Start.
        _ = p.SafeHandle;
        Require(p.CloseMainWindow(),"Expected window could not close.");
        await Wait(()=>p.HasExited,"Expected process did not exit.",10);
        Require(p.ExitCode==0,"Unexpected client exit.");
    }
    private static Process? Find(string exe) {
        foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))){
            try{if(!p.HasExited&&string.Equals(p.MainModule?.FileName,exe,StringComparison.OrdinalIgnoreCase))return p;}
            catch{ } p.Dispose();
        }
        return null;
    }
    internal static async Task RunAsync(string[] args) {
        Require(OperatingSystem.IsWindows()&&args.Length==4,"Expected --native-world version installed-release old-installed-client");
        string version=args[1], current=Path.GetFullPath(args[2]), old=Path.GetFullPath(args[3]);
        Require(version.Length==7&&version.All(Uri.IsHexDigit),"Invalid version.");
        string connection=Environment.GetEnvironmentVariable("CCE_LAUNCHER_ACCEPTANCE_DB")??throw new InvalidOperationException("Isolated PostgreSQL fixture required.");
        var db=new Npgsql.NpgsqlConnectionStringBuilder(connection);
        Require(db.Host=="127.0.0.1"&&db.Port==15435&&db.Database=="postgres"&&db.Username=="cce_launcher_fixture","Expected isolated fixture database.");
        Require(!System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(p=>p.Port==18080),"GMTest test port already in use.");
        var hasher=new Pbkdf2PasswordHasher();var audit=new QuietAudit();var handoff=new HandoffTicketStore();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        string login="launcher-"+Guid.NewGuid().ToString("N"),password=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        string id=await accounts.CreateAsync(login,hasher.Hash(password));
        var character=await characters.CreateAsync(id,"LauncherTest",PlayableClass.Trojan)??throw new InvalidOperationException("Character fixture failed.");
        var auth=new AuthenticationService(accounts,hasher,audit,handoff,hasher.Hash(Convert.ToHexString(RandomNumberGenerator.GetBytes(24))));
        var world=new WorldSessionRegistry();
        await using var host=await BrowserLoginHost.StartAsync(18080,auth,handoff,characters,worldRegistry:world,requiredClientVersion:version);
        string oldDll=Path.Combine(old,"WindowsClient","ClassicEvolution.WindowsLogin.dll");
        using(var previous=Start(Path.Combine(old,"Runtime","dotnet.exe"),Path.Combine(old,"WindowsClient"),oldDll,"--port","18080")){
            try{
                await SignIn(previous,login,password);
                await Status(previous,"Client update required. Restart the Launcher to update.");
                Require(audit.Success==0&&handoff.OutstandingCount==0,"Old client obtained authentication.");
                Pass("OLD_NATIVE_CLIENT_VERSION_REJECTED");
                await Close(previous);
            }finally{if(!previous.HasExited){previous.Kill();await previous.WaitForExitAsync();}}
        }
        string launcherExe=Path.Combine(current,"Classic Evolution Launcher.exe");
        Require(Find(launcherExe)==null,"Target launcher already open.");
        using(var bootstrap=Start(Path.Combine(current,"Start Classic Evolution.exe"),current)){
            await Wait(()=>bootstrap.HasExited,"Bootstrap did not exit.");
            Require(bootstrap.ExitCode==0,"Bootstrap exit failed.");
        }
        Process? launcher=null,client=null;
        try {
            await Wait(()=>{launcher=Find(launcherExe);return launcher is not null&&Button(launcher,"Play")!=IntPtr.Zero;},"Signed launcher Play unavailable");
            await Click(launcher!,"Play");
            string marker=Path.Combine(current,"client-process.txt"),runtime=Path.Combine(current,"Runtime","dotnet.exe");
            await Wait(()=>{
                if(!File.Exists(marker))return false;
                string[] lines=File.ReadAllLines(marker);
                if(lines.Length!=2||!int.TryParse(lines[0],out int pid)||!long.TryParse(lines[1],out long ticks))return false;
                try{
                    using var candidate=Process.GetProcessById(pid);
                    if(candidate.HasExited||candidate.StartTime.ToUniversalTime().Ticks!=ticks||candidate.MainModule?.FileName!=runtime||candidate.MainWindowHandle==IntPtr.Zero)return false;
                    client=Process.GetProcessById(pid);return true;
                }catch{return false;}
            },"Launcher did not open expected native client.");
            Pass("SIGNED_LAUNCHER_PLAY");
            await SignIn(client!,login,password);
            await Status(client!,"Connected to GMTest.");
            Require(audit.Success==1&&handoff.OutstandingCount==0,"Current native login did not consume real account handoff.");
            Pass("CURRENT_NATIVE_REAL_POSTGRES_LOGIN");
            await Click(client!,"Select Character");await Status(client!,"Character selected.");
            await Click(client!,"Enter World");await Status(client!,"Entered GMTest world.");
            Require(Children(client!).Any(h=>Label(h).Contains("GMTest Sandbox (0, 0)",StringComparison.Ordinal)),"World scene not shown.");
            Require(!world.TryEnter(character.Id,Guid.NewGuid(),out _),"World lease not held by actual client.");
            Pass("NATIVE_CHARACTER_SELECTION_AND_WORLD_ENTRY");
            await Click(client!,"Leave World");await Status(client!,"Left GMTest world.");
            await Click(client!,"Disconnect");await SignIn(client!,login,password);await Status(client!,"Connected to GMTest.");
            await Click(client!,"Select Character");await Status(client!,"Character selected.");
            await Click(client!,"Enter World");await Status(client!,"Entered GMTest world.");
            Require(audit.Success==2&&handoff.OutstandingCount==0,"Reconnect did not authenticate.");
            Require((await characters.GetForAccountAsync(id))?.Id==character.Id,"Character identity changed.");
            Pass("NATIVE_RECONNECT_SAME_POSTGRES_CHARACTER");
            await Close(client!);
            Pass("NATIVE_WINDOW_NORMAL_CLOSE");
        }finally{
            if(client is not null){if(!client.HasExited){client.Kill();await client.WaitForExitAsync();}client.Dispose();}
            if(launcher is not null){if(!launcher.HasExited){launcher.CloseMainWindow();if(!launcher.WaitForExit(3000)){launcher.Kill();launcher.WaitForExit();}}launcher.Dispose();}
        }
        Pass("REAL_NATIVE_LAUNCHER_WORLD_ACCEPTANCE");
    }
    private sealed class QuietAudit : IAuthenticationAuditSink {
        private int success;
        public int Success=>Volatile.Read(ref success);
        public ValueTask WriteAsync(AuthenticationAuditEvent e,CancellationToken cancellationToken){
            if(e.Reason==AuthenticationAuditReason.Success)Interlocked.Increment(ref success);return ValueTask.CompletedTask;
        }
    }
}
