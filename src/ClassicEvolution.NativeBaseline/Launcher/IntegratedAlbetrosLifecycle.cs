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
// LocalStartup owner). The launcher entry point is Launcher. No runtime pins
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

    internal static void RequireIntegratedReady()
    {
        if(!IntegratedReady()) throw new InvalidOperationException("Start the owned Albetros server pair before Play.");
    }

    internal static void StartServerPair(string password, string realm, string challenge)
    {
        if(HasIntegratedChildren) throw new InvalidOperationException("Stop the existing owned processes first.");
        if(String.IsNullOrEmpty(password) || String.IsNullOrEmpty(realm) || realm.Length>16 ||
           realm.Any(c=>c<33||c>126) || (challenge!="520" && challenge!="653"))
            throw new ArgumentException("Invalid explicit native test settings.");
        BindAddress=PrivateEndpoint.Resolve("169.254.68.168");
        Realm=realm; ChallengeSize=challenge;
        Interlocked.Exchange(ref GameStopConfirmed,0); Interlocked.Exchange(ref WorldReady,0); GameFailure=null;
        VerifyFiles(); FreePorts();
        try
        {
            VerifyDatabase(password); VerifyFiles(); FreePorts();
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
    internal static void GiveClientAddress(string address)
    {
        string script=System.IO.Path.Combine(Runtime,"Client-Address.ps1");
        // This launcher is 32-bit; Sysnative is the 64-bit system folder.
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string system=System.IO.Path.Combine(windows,System.IO.Directory.Exists(System.IO.Path.Combine(windows,"Sysnative"))?"Sysnative":"System32");
        var info=new ProcessStartInfo(System.IO.Path.Combine(system,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -ExecutionPolicy Bypass -File \""+script+"\" on -NoPrompt") { UseShellExecute=false,CreateNoWindow=true };
        // Held open: nobody can replace the checked script before Windows runs it as administrator.
        using(new System.IO.FileStream(script,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.Read))
        {
            RequireHash(script,RuntimePins.ClientAddressps1);
            using(var process=Process.Start(info))
            {
                // No own limit: the lock must last as long as the question. Windows closes it itself after 2 minutes.
                process.WaitForExit();
                if(process.ExitCode!=0)
                    throw new InvalidOperationException("Windows did not give "+address+" to this PC. Press Start Server again and answer Yes.");
            }
        }
        for(int i=0;i<20 && !PrivateEndpoint.IsAddressOfThisPc(address);i++) Thread.Sleep(250);
        if(!PrivateEndpoint.IsAddressOfThisPc(address))
            throw new InvalidOperationException("Windows did not give "+address+" to this PC. Press Start Server again and answer Yes.");
        Log("CLIENT_ADDRESS_ON");
    }

    internal static bool StopServerPair()
    {
        integratedPair=null;
        bool saved=GameChild==null || GracefulStop(GameChild);
        if(GameChild!=null && !GameChild.HasExited) return false;
        // Preserve the existing owner's cleanup ordering. Only the owned
        // Login process can be terminated; Game is never force-killed.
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

#if !SERVER_PROGRAM
internal static partial class Launcher
{
    // All lifecycle operations are serialized by the GUI. During a worker
    // operation the UI and timer never access the mutable process collection.
    static void InstallIntegratedServerControls(Form form, Label status, Button verify,
                                                 Button play, Action check)
    {
        form.ClientSize=new Size(600,558);
        var start=new Button { Text="Start Server", Location=new Point(24,501), Size=new Size(160,34) };
        var stop=new Button { Text="Stop Server", Location=new Point(195,501), Size=new Size(160,34), Enabled=false };
        var second=new Button { Text="Play second game", Location=new Point(366,501), Size=new Size(160,34), Enabled=false };
        form.Controls.AddRange(new Control[]{start,stop,second});
        bool busy=false, storedPasswordRefused=false;
        string program=Application.ExecutablePath;
        DateTime built=System.IO.File.GetLastWriteTimeUtc(program);
        Func<bool> renewed=()=>System.IO.File.GetLastWriteTimeUtc(program)!=built;
        Action refreshControls=delegate
        {
            if(busy) return;
            start.Enabled=!Program.HasIntegratedChildren && !renewed();
            stop.Enabled=Program.HasIntegratedChildren;
            if(!Program.IntegratedReady()) play.Enabled=false;
        };
        var timer=new System.Windows.Forms.Timer { Interval=1000 };
        timer.Tick+=delegate
        {
            refreshControls();
            if(!busy && !Program.HasIntegratedChildren && renewed())
            {
                // This window belongs to the version before: its servers are no longer the ones in the folder.
                start.Enabled=false; play.Enabled=false;
                status.Text=System.IO.File.Exists(program)?
                    "A new version is ready. Close this window and open the launcher again.":
                    "A new version is being built. Wait a minute, then close this window and open the launcher again.";
                return;
            }
            if(busy || !form.Enabled) return;
            bool running;
            try { using(var client=TrackedClient(System.IO.Path.Combine(Root,"client-process.txt"))) running=client!=null; }
            catch(Exception) { return; /* the record is being written; look again in a second */ }
            if(running) ClientStarted=true;
            try { second.Enabled=running && Program.IntegratedReady() && !SecondClientRunning(); } catch(Exception) { second.Enabled=false; }
            if(running) return;
            if(ClientStarted && verify.Enabled)
            {
                // The owner closed the game: Play comes back by itself.
                ClientStarted=false;
                if(!play.Enabled) check();
            }
        };
        form.FormClosed+=delegate { timer.Stop(); timer.Dispose(); };
        form.FormClosing+=delegate(object sender,FormClosingEventArgs e)
        {
            if(busy||Program.HasIntegratedChildren)
            {
                e.Cancel=true;
                status.Text="Stop the owned servers before closing the launcher.";
            }
        };
        start.Click+=async delegate
        {
            if(busy||Program.HasIntegratedChildren||renewed()) return;
            string password,realm,challenge;
            if(!Program.ReadSettings(form,storedPasswordRefused,out password,out realm,out challenge)) return;
            string address=OriginalClientPin.EndpointAddress;
            bool giveAddress=Program.AskForClientAddress(form,address);
            busy=true; form.Enabled=false; play.Enabled=false;
            status.Text="Checking the private realm and starting servers...";
            try
            {
                // First, because Login has to listen on it.
                if(giveAddress) await Task.Run(()=>Program.GiveClientAddress(address));
                await Task.Run(()=>Program.StartServerPair(password,realm,challenge));
                status.Text="Owned server listeners ready. Verifying client...";
                check();
            }
            catch(Exception error)
            {
                play.Enabled=false;
                string reason=Program.FailureReason(error,password,out storedPasswordRefused);
                status.Text="Server start failed: "+reason;
                try { Log("INTEGRATED_START_FAIL "+reason); } catch { }
            }
            finally
            {
                password=null;
                busy=false; form.Enabled=true; refreshControls();
            }
        };
        second.Click+=async delegate
        {
            if(busy) return;
            busy=true; second.Enabled=false; status.Text="Starting the second game...";
            try { await Task.Run(()=>StartSecondClient()); if(!form.IsDisposed) status.Text="The second game is starting. Log in there with another account."; }
            catch(Exception error)
            {
                if(!form.IsDisposed) status.Text=error.Message;
                try { Log("SECOND_CLIENT_FAIL "+error.GetType().Name); } catch { }
            }
            finally { busy=false; if(!form.IsDisposed) refreshControls(); }
        };
        stop.Click+=async delegate
        {
            if(busy||!Program.HasIntegratedChildren) return;
            busy=true; form.Enabled=false; play.Enabled=false;
            status.Text="Waiting for confirmed Game save and shutdown...";
            try
            {
                bool saved=await Task.Run(()=>Program.StopServerPair());
                status.Text=saved?"Servers stopped; Game save confirmed.":"Save or stop not confirmed. Inspect local server log.";
            }
            catch(Exception error)
            {
                status.Text="Stop failed ("+error.GetType().Name+"). Retry only after inspecting local log.";
                try { Log("INTEGRATED_STOP_FAIL "+error.GetType().Name); } catch { }
            }
            finally
            {
                busy=false; form.Enabled=true; refreshControls();
            }
        };
        timer.Start();
        refreshControls();
    }
}
#endif

// What both windows ask and say around a start.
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
            try { Log("STORED_CREDENTIAL_UNAVAILABLE "+error.GetType().Name); } catch { }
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
