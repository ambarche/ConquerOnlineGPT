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
        Cp03ChildFailure=null; System.Threading.Interlocked.Exchange(ref Cp03WorldReady,0); Cp03Phase("PREFLIGHT"); BindAddress=PrivateEndpoint.Resolve(String.IsNullOrEmpty(Environment.GetEnvironmentVariable("CE_CP03_BIND_IP")) ? "169.254.68.168" : Environment.GetEnvironmentVariable("CE_CP03_BIND_IP"));
        Realm=realm; ChallengeSize=challenge;
        Interlocked.Exchange(ref GameStopConfirmed,0);
        VerifyFiles(); FreePorts();
        try
        {
            Cp03Phase("DATABASE"); VerifyDatabase(password); VerifyFiles(); FreePorts();
            Log("RUNTIME_DATABASE_PASS");
            Cp03Phase("GAME_START"); var game=Launch("Game",password); AwaitPorts(game,5816);
            Cp03Phase("LOGIN_START"); var login=Launch("Login",password); AwaitPorts(login,9959,9960);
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

internal static partial class Launcher
{
    // All lifecycle operations are serialized by the GUI. During a worker
    // operation the UI and timer never access the mutable process collection.
    static void InstallIntegratedServerControls(Form form, Label status, Button verify,
                                                 Button play, Action check, bool autoStartStored)
    {
        form.ClientSize=new Size(600,558);
        var start=new Button { Text="Start Server", Location=new Point(24,501), Size=new Size(160,34) };
        var stop=new Button { Text="Stop Server", Location=new Point(195,501), Size=new Size(160,34), Enabled=false };
        var recover=new Button { Text="Validate credential", Location=new Point(366,501), Size=new Size(190,34) };
        form.Controls.AddRange(new Control[]{start,stop,recover});
        recover.Click+=delegate {
            if(Program.HasIntegratedChildren) return;
            using(var d=new Form {Text="Validate existing isolated account",ClientSize=new Size(420,130),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog}) {
                var secret=new TextBox {Location=new Point(20,20),Width=380,UseSystemPasswordChar=true};
                var ok=new Button {Text="Validate and save",Location=new Point(220,65),Width=180,DialogResult=DialogResult.OK};
                d.Controls.AddRange(new Control[]{secret,ok}); d.AcceptButton=ok;
                if(d.ShowDialog(form)!=DialogResult.OK) return;
                string candidate=secret.Text; secret.Clear();
                try { Program.ValidateRecoveryCredential(candidate); SaveRecoveryCredential(candidate); status.Text="Credential validated and saved. Start Server to continue."; }
                catch(Exception e) {status.Text="Credential recovery failed: "+Program.Cp03StartupDiagnostic(e);}
                finally {candidate=null;}
            }
        };
        bool busy=false;
        Action refreshControls=delegate
        {
            if(busy) return;
            start.Enabled=!Program.HasIntegratedChildren;
            stop.Enabled=Program.HasIntegratedChildren;
            if(!Program.IntegratedReady()) play.Enabled=false;
        };
        var timer=new System.Windows.Forms.Timer { Interval=1000 };
        timer.Tick+=delegate { refreshControls(); };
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
            if(busy||Program.HasIntegratedChildren) return;
            string password,realm,challenge;
            password=null; realm="Champions_EU"; challenge="520";
            if(!autoStartStored && MessageBox.Show(form,"Start isolated CP03 server test (Champions_EU / 520)? Native client authentication is unverified.","Private server startup",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK) return;
            try { password=ReadCp03Credential(); }
            catch(Exception) { status.Text="Stored CP03 credential unavailable or invalid. No servers started."; return; }
            busy=true; form.Enabled=false; play.Enabled=false;
            status.Text="Checking the private realm and starting servers...";
            try
            {
                await Task.Run(()=>Program.StartServerPair(password,realm,challenge));
                status.Text="Owned server listeners ready. Verifying client...";
                check();
            }
            catch(Exception error)
            {
                play.Enabled=false;
                string reason=Program.Cp03StartupDiagnostic(error); status.Text="Server start failed: "+reason;
                try { Log("INTEGRATED_START_FAIL "+reason); } catch { }
            }
            finally
            {
                password=null;
                busy=false; form.Enabled=true; refreshControls();
            }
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
        if(autoStartStored) form.Shown+=delegate {form.BeginInvoke(new Action(delegate {start.PerformClick();}));};
        timer.Start();
        refreshControls();
    }

    static void SaveRecoveryCredential(string password) {
        string dir=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"ClassicEvolution\CP03");
        string file=System.IO.Path.Combine(dir,"ce_cp03_native5987_test.dpapi");
        var info=new System.IO.FileInfo(file);
        if(!info.Exists) throw new InvalidOperationException("Existing credential required");
        for(var d=info.Directory;d!=null;d=d.Parent) if((d.Attributes & System.IO.FileAttributes.ReparsePoint)!=0) throw new InvalidOperationException("Credential path invalid");
        if((info.Attributes & System.IO.FileAttributes.ReparsePoint)!=0) throw new InvalidOperationException("Credential path invalid");
        var sid=System.Security.Principal.WindowsIdentity.GetCurrent().User;
        var acl=new System.Security.AccessControl.FileSecurity(); acl.SetOwner(sid); acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(sid,System.Security.AccessControl.FileSystemRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));
        string tmp=System.IO.Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
        byte[] clear=System.Text.Encoding.Unicode.GetBytes(password); byte[] cipher=null;
        try {
            cipher=System.Security.Cryptography.ProtectedData.Protect(clear,null,System.Security.Cryptography.DataProtectionScope.CurrentUser);
            using(var stream=new System.IO.FileStream(tmp,System.IO.FileMode.CreateNew,System.Security.AccessControl.FileSystemRights.Write,System.IO.FileShare.None,4096,System.IO.FileOptions.None,acl))
            using(var writer=new System.IO.StreamWriter(stream)) writer.Write(BitConverter.ToString(cipher).Replace("-", ""));
            System.IO.File.Replace(tmp,file,null,false);
        } finally {Array.Clear(clear,0,clear.Length);if(cipher!=null)Array.Clear(cipher,0,cipher.Length);if(System.IO.File.Exists(tmp))System.IO.File.Delete(tmp);}
    }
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
