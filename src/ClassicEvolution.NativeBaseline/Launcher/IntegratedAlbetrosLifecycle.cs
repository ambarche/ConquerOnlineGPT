#if INTEGRATED_ALBETROS && (!ORIGINAL_CLIENT_BASELINE || !ORIGINAL_NEW_GENERATION || ORIGINAL_FIXTURE_ONLY)
#error INTEGRATED_ALBETROS requires the non-fixture original New Generation profile.
#endif
#if INTEGRATED_ALBETROS && ORIGINAL_NEW_GENERATION && !ORIGINAL_FIXTURE_ONLY
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Compile with the reviewed FinalLauncherIntegrationQualification-20261206
// Program.Native5987.cs, BoundPort.cs and PrivateEndpoint.cs (not the older
// LocalStartup owner). Only in the server program; its entry point is ServerWindow. No runtime pins
// are replaced here. This source is not a runtime authorization.
partial class Program
{
    sealed class ServerPair
    {
        internal readonly Process Game, Login;
        internal ServerPair(Process game, Process login) { Game=game; Login=login; }
    }

    static ServerPair integratedPair;
    internal static bool HasIntegratedChildren { get { return Children.Count != 0; } }

    internal static bool IntegratedReady()
    {
        var pair=integratedPair;
        return pair!=null && !pair.Game.HasExited && !pair.Login.HasExited &&
            OwnedPorts(pair.Game,5816) && OwnedPorts(pair.Login,9959,9960);
    }

    // Only for the window, and only while no worker starts or stops the servers.
    internal static string ServerState(string role)
    {
        var pair=integratedPair;
        if(pair==null) return HasIntegratedChildren?"not stopped yet, see the log":"stopped";
        var server=role=="Game"?pair.Game:pair.Login;
        if(server.HasExited) return "stopped by itself, see the log";
        return (role=="Game"?OwnedPorts(server,5816):OwnedPorts(server,9959,9960))?"running":"does not answer";
    }

    const string RealmAddress="169.254.68.168"; // Game.IP of the two servers

    // bots: only from RunBots (Bot\BotStart.cs), both servers only on 127.0.0.1; with client only on the address in the Server.dat of the real game.
    internal static void StartServerPair(string password, string realm, string challenge, bool bots=false, bool client=false)
    {
        if(HasIntegratedChildren) throw new InvalidOperationException("Stop the existing owned processes first.");
        if(String.IsNullOrEmpty(password) || String.IsNullOrEmpty(realm) || realm.Length>16 ||
           realm.Any(c=>c<33||c>126) || (challenge!="520" && challenge!="653"))
            throw new ArgumentException("Invalid explicit native test settings.");
        if(client && (!bots || !PrivateEndpoint.IsAddressOfThisPc(OriginalClientPin.EndpointAddress)))
            throw new InvalidOperationException("The address for the game is not set on this PC.");
        BotTest=bots;
        BindAddress=client?OriginalClientPin.EndpointAddress:bots?"127.0.0.1":PrivateEndpoint.Resolve(RealmAddress);
        Realm=realm; ChallengeSize=challenge;
        Interlocked.Exchange(ref GameStopConfirmed,0); Interlocked.Exchange(ref WorldReady,0); GameFailure=null;
        VerifyFiles(); FreePorts();
        try
        {
            VerifyDatabase(password); VerifyFiles(); FreePorts();
            if(!bots) LockBotAccounts(password);
            Log("RUNTIME_DATABASE_PASS");
            var game=Launch("Game",password); AwaitPorts(game,5816);
            var login=Launch("Login",password); AwaitPorts(login,9959,9960);
            if(game.HasExited||login.HasExited) throw new InvalidOperationException("Owned server exited during startup.");
            integratedPair=new ServerPair(game,login);
            Log("STARTUP_PASS Game 5816; Login 9959/9960. Gameplay not verified.");
        }
        catch
        {
            // Retain any still-running Game child for a later graceful stop.
            try { StopServerPair(); } catch { /* Caller reports startup failure. */ }
            throw;
        }
    }

    // The client connects only to the address in its Server.dat. The script gives that address
    // to this PC until the next restart; Windows asks the owner for administrator rights.
    internal static void GiveClientAddress(string address,CancellationToken stop)
    {
        string script=System.IO.Path.Combine(Runtime,"Client-Address.ps1");
        // This program is 32-bit; Sysnative is the 64-bit system folder.
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string system=System.IO.Path.Combine(windows,System.IO.Directory.Exists(System.IO.Path.Combine(windows,"Sysnative"))?"Sysnative":"System32");
        string request="ClassicEvolutionAddress"+Guid.NewGuid().ToString("N");
        using(var active=new EventWaitHandle(true,EventResetMode.ManualReset,request))
        using(stop.Register(()=>active.Reset()))
        {
            stop.ThrowIfCancellationRequested();
            var info=new ProcessStartInfo(System.IO.Path.Combine(system,@"WindowsPowerShell\v1.0\powershell.exe"),
                AddressArguments(script,RuntimePins.ClientAddressps1,request)) {
                    UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=system };
            try {
                if(!AskWindows(info,script,RuntimePins.ClientAddressps1,()=>PrivateEndpoint.IsAddressOfThisPc(address),130000,stop))
                    throw new InvalidOperationException("Windows did not give "+address+" to this PC. Press Start Server again and answer Yes.");
            }
            finally { active.Reset(); }
        }
        Log("CLIENT_ADDRESS_ON");
    }

    // Consent can outlive this program. Check the live request after verifying the pin.
    static string AddressArguments(string script,string hash,string request)
    {
        string path=Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        return "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \""+
            "$ErrorActionPreference='Stop';$p=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('"+path+"'));"+
            "$pin=[IO.File]::OpenRead($p);try {"+
            "$sha=[Security.Cryptography.SHA256]::Create();"+
            "if([BitConverter]::ToString($sha.ComputeHash($pin)).Replace('-','') -ne '"+hash+"'){exit 1};"+
            "try {$active=[Threading.EventWaitHandle]::OpenExisting('"+request+"')} catch {exit 5};"+
            "try {if(!$active.WaitOne(0)){exit 5};& $p on -NoPrompt -Silent;exit $LASTEXITCODE }"+
            " finally {$active.Dispose()} } finally {$pin.Dispose()}\"";
    }

    // Runs the checked script and goes on as soon as there() is true, also while the script is still open.
    static bool AskWindows(ProcessStartInfo info,string script,string hash,Func<bool> there,int limit,CancellationToken stop)
    {
        // Held open: nobody can replace the checked script before Windows runs it as administrator.
        var held=new System.IO.FileStream(script,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.Read);
        try { RequireHash(script,hash); }
        catch { held.Dispose(); throw; }
        var ended=new TaskCompletionSource<bool>();
        // Own the elevated process directly. The caller can leave during consent or execution.
        var worker=new Thread(()=>
        {
            try
            {
                using(var process=Process.Start(info))
                {
                    if(process==null) { ended.TrySetResult(false); return; }
                    if(!process.WaitForExit(limit) && !process.WaitForExit(5000))
                    {
                        ended.TrySetResult(false);
                        try { process.Kill(); }
                        catch(System.ComponentModel.Win32Exception) { /* elevation can deny termination */ }
                        catch(InvalidOperationException) { /* already exited */ }
                        // Only this background observer waits after the cleanup deadline.
                        // Keep the parent's read lock until exit is confirmed.
                        while(!process.WaitForExit(5000)) { }
                        return;
                    }
                    ended.TrySetResult(process.ExitCode==0);
                }
            }
            catch(Exception) { ended.TrySetResult(false); }
            finally { held.Dispose(); }
        }) { IsBackground=true };
        try { worker.Start(); }
        catch { held.Dispose(); throw; }
        return Passage.AwaitAddresses(there,ended.Task,limit,stop);
    }

    internal static bool StopServerPair(bool force=false)
    {
        integratedPair=null;
        if(force && GameChild!=null && !GameChild.HasExited)
        {
            Log("OWNER_CONFIRMED_FORCE_STOP");
            GameChild.Kill();
            if(!GameChild.WaitForExit(5000)) return false;
        }
        bool saved=force || GameChild==null || GracefulStop(GameChild);
        if(GameChild!=null && !GameChild.HasExited) return false;
        // Preserve the existing owner's cleanup ordering. Only the owned
        // Login process remains after Game exits.
        foreach(var child in Children.ToArray().Reverse())
        {
            if(!child.HasExited)
            {
                if(Object.ReferenceEquals(child,GameChild)) return false;
                child.Kill();
                if(!child.WaitForExit(5000)) return false;
            }
            if(Object.ReferenceEquals(child,GameChild)) GameChild=null;
            Children.Remove(child);
            child.Dispose();
        }
        return saved;
    }
}

// What the server window asks and says around a start.
partial class Program
{
    // The stored password, or the question for it when there is none or MySQL refused it.
    internal static bool ReadSettings(IWin32Window owner,bool storedPasswordRefused,out string password,out string realm,out string challenge)
    {
        // The client's server list holds this test server as Champions_EU (group 10, first entry).
        realm="Champions_EU"; challenge="520";
        try
        {
            if(storedPasswordRefused) throw new InvalidOperationException();
            password=ReadCp03Credential();
            return true;
        }
        catch(Exception error)
        {
            try { Log("STORED_CREDENTIAL_UNAVAILABLE "+Program.StopDiagnostic(error)); } catch { }
            return ReadIntegratedSettings(owner,out password,out realm,out challenge);
        }
    }

    // True: the address is missing on this PC and the owner said yes.
    internal static bool AskForClientAddress(Form owner,string address)
    {
        return !PrivateEndpoint.IsAddressOfThisPc(address) && MessageBox.Show(owner,
            "The game client connects only to "+address+".\n\nGive this address to this PC until the next restart? "+
            "Windows will ask for administrator rights. Without it the servers start, but nobody can play.",
            owner.Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
    }

    // Of a database error only the number is shown.
    internal static string FailureReason(Exception error,string password,out bool passwordRefused)
    {
        int database=0;
        for(Exception inner=error;inner!=null;inner=inner.InnerException)
        {
            var mysql=inner as MySql.Data.MySqlClient.MySqlException;
            if(mysql!=null && mysql.Number!=0) database=mysql.Number;
        }
        passwordRefused=database==1045;
        return passwordRefused?"MySQL refused the password. Press Start Server and type it.":
            error is MySql.Data.MySqlClient.MySqlException?"MySQL error "+database:
            error is InvalidOperationException?error.Message.Replace(password,"[redacted]"):error.GetType().Name;
    }

    // Stored by the owner with tools\Initialize-Cp03Local.ps1; only his own Windows account can open it.
    static string ReadCp03Credential()
    {
        string dir=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"ClassicEvolution\CP03");
        string file=System.IO.Path.Combine(dir,"ce_cp03_native5987_test.dpapi");
        var info=new System.IO.FileInfo(file);
        if(!info.Exists || info.Length<2 || info.Length>65536) throw new InvalidOperationException("Credential unavailable");
        for(var d=info.Directory;d!=null;d=d.Parent) if((d.Attributes & System.IO.FileAttributes.ReparsePoint)!=0) throw new InvalidOperationException("Credential path invalid");
        if((info.Attributes & System.IO.FileAttributes.ReparsePoint)!=0) throw new InvalidOperationException("Credential file invalid");
        var sid=System.Security.Principal.WindowsIdentity.GetCurrent().User;
        var acl=info.GetAccessControl();
        if(!acl.AreAccessRulesProtected || !sid.Equals(acl.GetOwner(typeof(System.Security.Principal.SecurityIdentifier)))) throw new InvalidOperationException("Credential ACL invalid");
        foreach(System.Security.AccessControl.FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(System.Security.Principal.SecurityIdentifier)))
            if(rule.AccessControlType==System.Security.AccessControl.AccessControlType.Allow && !sid.Equals(rule.IdentityReference)) throw new InvalidOperationException("Credential ACL invalid");
        string hex=System.IO.File.ReadAllText(file).Trim();
        if(hex.Length==0 || hex.Length%2!=0 || !System.Text.RegularExpressions.Regex.IsMatch(hex,@"\A[0-9a-fA-F]+\z")) throw new InvalidOperationException("Credential format invalid");
        byte[] encrypted=new byte[hex.Length/2]; byte[] clear=null;
        try {
            for(int i=0;i<encrypted.Length;i++) encrypted[i]=Convert.ToByte(hex.Substring(i*2,2),16);
            clear=System.Security.Cryptography.ProtectedData.Unprotect(encrypted,null,System.Security.Cryptography.DataProtectionScope.CurrentUser);
            if(clear.Length==0 || clear.Length%2!=0) throw new InvalidOperationException("Credential invalid");
            return new System.Text.UnicodeEncoding(false,false,true).GetString(clear);
        } finally { Array.Clear(encrypted,0,encrypted.Length); if(clear!=null) Array.Clear(clear,0,clear.Length); }
    }

    static bool ReadIntegratedSettings(IWin32Window owner,out string password,out string realm,out string challenge)
    {
        password=null; realm=null; challenge=null;
        using(var dialog=new Form { Text="Authorized private Native5987 test", ClientSize=new Size(420,252),
            FormBorderStyle=FormBorderStyle.FixedDialog, StartPosition=FormStartPosition.CenterParent,
            MaximizeBox=false, MinimizeBox=false, ShowInTaskbar=false })
        {
            var realmBox=new TextBox { Location=new Point(155,22), Width=232, MaxLength=16 };
            var challengeBox=new ComboBox { Location=new Point(155,60), Width=232, DropDownStyle=ComboBoxStyle.DropDownList };
            challengeBox.Items.AddRange(new object[]{"520","653"});
            var passwordBox=new TextBox { Location=new Point(155,98), Width=232, UseSystemPasswordChar=true };
            var consent=new CheckBox { Location=new Point(20,137), Size=new Size(380,42),
                Text="I confirm this authorized isolated native test and its exact settings." };
            var go=new Button { Text="Start", Location=new Point(217,199), Width=80, DialogResult=DialogResult.OK, Enabled=false };
            var cancel=new Button { Text="Cancel", Location=new Point(307,199), Width=80, DialogResult=DialogResult.Cancel };
            Action validate=delegate { go.Enabled=consent.Checked && realmBox.Text.Length>0 &&
                realmBox.Text.All(c=>c>=33&&c<=126) && challengeBox.SelectedIndex>=0 && passwordBox.Text.Length>0; };
            realmBox.TextChanged+=delegate { validate(); };
            challengeBox.SelectedIndexChanged+=delegate { validate(); };
            passwordBox.TextChanged+=delegate { validate(); };
            consent.CheckedChanged+=delegate { validate(); };
            dialog.Controls.AddRange(new Control[]{
                new Label { Text="Native realm", Location=new Point(20,25), AutoSize=true },realmBox,
                new Label { Text="Challenge size", Location=new Point(20,63), AutoSize=true },challengeBox,
                new Label { Text="MySQL password", Location=new Point(20,101), AutoSize=true },passwordBox,
                consent,go,cancel });
            dialog.AcceptButton=go; dialog.CancelButton=cancel;
            if(dialog.ShowDialog(owner)!=DialogResult.OK) { passwordBox.Clear(); return false; }
            password=passwordBox.Text; realm=realmBox.Text; challenge=(string)challengeBox.SelectedItem;
            passwordBox.Clear();
            return true;
        }
    }
}
#endif
