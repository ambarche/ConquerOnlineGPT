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
using MySql.Data.MySqlClient;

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
    internal static void StartServerPair(string password, string realm, string challenge, bool bots=false, bool client=false, Form owner=null)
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
            if(!bots && owner!=null) CheckAccountNames(password,owner);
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
        string request="ClassicEvolutionAddress"+Guid.NewGuid().ToString("N");
        using(var active=new EventWaitHandle(true,EventResetMode.ManualReset,request))
        using(stop.Register(()=>active.Reset()))
        {
            stop.ThrowIfCancellationRequested();
            var info=AddressCommand(script,request);
            try {
                string failure;
                if(!AskWindows(info,script,RuntimePins.ClientAddressps1,()=>PrivateEndpoint.IsAddressOfThisPc(address),130000,stop,out failure))
                    throw new InvalidOperationException(failure ?? ("Windows did not give "+address+" to this PC. Press Start Server again and answer Yes."));
            }
            finally { active.Reset(); }
        }
        Log("CLIENT_ADDRESS_ON");
    }

    static ProcessStartInfo AddressCommand(string script,string request)
    {
        // Both paths must also resolve in the Windows elevation service.
        string system=Environment.SystemDirectory;
        return new ProcessStartInfo(System.IO.Path.Combine(system,@"WindowsPowerShell\v1.0\powershell.exe"),
            AddressArguments(script,RuntimePins.ClientAddressps1,request)) {
                UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=system };
    }

    static string AddressFailure(Exception error)
    {
        var native=error as System.ComponentModel.Win32Exception;
        if(native==null) return error.GetType().Name+": Windows could not run the address helper.";
        // Use the system message alone. Process exceptions can include the command or path.
        int code=native.NativeErrorCode;
        return (code==1223?"You cancelled the Windows permission request. ":"")+
            error.GetType().Name+" "+code+": "+new System.ComponentModel.Win32Exception(code).Message;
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
    static bool AskWindows(ProcessStartInfo info,string script,string hash,Func<bool> there,int limit,CancellationToken stop,out string failure)
    {
        // Held open: nobody can replace the checked script before Windows runs it as administrator.
        var held=new System.IO.FileStream(script,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.Read);
        try { RequireHash(script,hash); }
        catch { held.Dispose(); throw; }
        var ended=new TaskCompletionSource<bool>();
        string reason=null;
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
            catch(Exception error) { reason=AddressFailure(error); ended.TrySetResult(false); }
            finally { held.Dispose(); }
        }) { IsBackground=true };
        try { worker.Start(); }
        catch { held.Dispose(); throw; }
        bool ready=Passage.AwaitAddresses(there,ended.Task,limit,stop);
        failure=ready?null:reason;
        return ready;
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
    // DB1. Runtime grants deliberately exclude DDL. Only the owner's interactive
    // start can authorize this, and the admin connection never reaches a child.
    static string AskAccountMigration(Form owner)
    {
        using(var dialog=new Form { Text="Unique account names", ClientSize=new Size(455,180),
            StartPosition=FormStartPosition.CenterParent, FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false, MaximizeBox=false })
        {
            var secret=new TextBox { Left=15, Top=98, Width=420, UseSystemPasswordChar=true };
            var apply=new Button { Left=185, Top=137, Width=120, Text="Back up and apply", DialogResult=DialogResult.OK };
            var skip=new Button { Left=315, Top=137, Width=120, Text="Skip this start", DialogResult=DialogResult.Cancel };
            dialog.Controls.Add(new Label { Left=15, Top=10, Width=425, Height=86,
                Text="Back up test accounts and enforce unique usernames ignoring case.\r\nFor duplicates keep the oldest account with a character, otherwise the oldest account. Other accounts stay in backup. No character is deleted.\r\nLocal MySQL root password for this change only" });
            dialog.Controls.AddRange(new Control[] {secret,apply,skip});
            dialog.CancelButton=skip;
            return dialog.ShowDialog(owner)==DialogResult.OK ? secret.Text : null;
        }
    }

    static bool UniqueName(MySqlConnection c,string table,string column)
    {
        return Count(c,@"SELECT COUNT(*) FROM (SELECT INDEX_NAME FROM information_schema.statistics
            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+table+@"' AND NON_UNIQUE=0
            GROUP BY INDEX_NAME HAVING COUNT(*)=1 AND MAX(COLUMN_NAME)='"+column+@"'
            AND COUNT(SUB_PART)=0) AS complete_keys")>0;
    }

    static void CheckAccountNames(string password,Form owner)
    {
        try
        {
            using(var c=new MySqlConnection(Conn(User,password)))
            {
                c.Open(); Tls(c);
                Log("DB1 character name unique key="+UniqueName(c,"characters","Name"));
                if(Count(c,@"SELECT COUNT(*) FROM information_schema.columns WHERE TABLE_SCHEMA=DATABASE()
                    AND TABLE_NAME='accounts' AND COLUMN_NAME='username' AND IS_NULLABLE='NO'
                    AND RIGHT(COLLATION_NAME,3)='_ci'")!=1)
                { Log("DB1 skipped, expected case-insensitive Albetros username"); return; }
                if(UniqueName(c,"accounts","username")) { Log("DB1 username key ready"); return; }
            }
            var admin=(string)owner.Invoke(new Func<string>(()=>AskAccountMigration(owner)));
            if(String.IsNullOrEmpty(admin)) { Log("DB1 skipped by owner"); return; }
            using(var c=new MySqlConnection(Conn("root",admin)))
            {
                c.Open(); Tls(c);
                if(Convert.ToString(Query(c,"SELECT DATABASE()"))!=Db || !KnownTables(c) ||
                    UniqueName(c,"accounts","username")) return;
                MigrateAccountNames(c);
            }
        }
        catch(Exception error)
        {
            var sql=error as MySqlException;
            Log("DB1 migration not confirmed, continuing startup. "+(sql==null?error.GetType().Name:"MySQL "+sql.Number));
        }
    }

    static string AccountDefinition(MySqlConnection c)
    {
        using(var q=new MySqlCommand("SHOW CREATE TABLE accounts",c))
        using(var r=q.ExecuteReader()) { if(!r.Read()) throw new InvalidOperationException(); return r.GetString(1); }
    }

    static void MigrateAccountNames(MySqlConnection c)
    {
        Query(c,"SET SESSION lock_wait_timeout=5");
        Query(c,"SET SESSION information_schema_stats_expiry=0");
        if(Count(c,@"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE()
            AND table_name IN ('accounts','characters') AND engine='InnoDB'")!=2 ||
           Count(c,@"SELECT COUNT(*) FROM information_schema.key_column_usage WHERE
            (referenced_table_schema=DATABASE() AND referenced_table_name='accounts') OR
            (table_schema=DATABASE() AND table_name='accounts' AND referenced_table_name IS NOT NULL)")!=0 ||
           Count(c,@"SELECT COUNT(*) FROM information_schema.triggers WHERE event_object_schema=DATABASE()
            AND event_object_table='accounts'")!=0) throw new InvalidOperationException();

        // Keep the original and the snapshot outside the runtime user's schema.
        // Never publish a partly cleaned table, even if the unique key is refused.
        string archive="ce_db1_"+Guid.NewGuid().ToString("N");
        string snapshot=archive+".snapshot_accounts", stage=archive+".new_accounts";
        string before=AccountDefinition(c);
        long next=Convert.ToInt64(Query(c,@"SELECT AUTO_INCREMENT FROM information_schema.tables
            WHERE table_schema=DATABASE() AND table_name='accounts'"));
        if(next<1) throw new InvalidOperationException();
        Query(c,"CREATE DATABASE "+archive);
        Log("DB1 backup schema "+archive);
        Query(c,"CREATE TABLE "+snapshot+" LIKE accounts");
        Query(c,"CREATE TABLE "+stage+" LIKE accounts");
        // Only prepare the empty replacement here. Keep DDL out of the
        // locked copy interval until the final atomic rename.
        Query(c,"ALTER TABLE "+stage+" ADD UNIQUE KEY ce_username (username), AUTO_INCREMENT="+next);
        Query(c,"LOCK TABLES accounts WRITE, characters READ, "+snapshot+" WRITE, "+stage+" WRITE");
        // Closing this non-pooled connection releases all locks on failure.
        if(before!=AccountDefinition(c)) throw new InvalidOperationException();
        Query(c,"INSERT INTO "+snapshot+" SELECT * FROM accounts");
        if(Count(c,"SELECT COUNT(*) FROM "+snapshot)!=Count(c,"SELECT COUNT(*) FROM accounts") ||
           Count(c,"SELECT COUNT(*)-COUNT(DISTINCT UID) FROM accounts")!=0) throw new InvalidOperationException();
        Query(c,"INSERT INTO "+stage+" SELECT accounts.* FROM accounts JOIN "+
            "(SELECT COALESCE(MIN(characters.UID),MIN("+snapshot+".UID)) AS winner FROM "+snapshot+
            " LEFT JOIN characters ON characters.UID="+snapshot+".UID GROUP BY "+snapshot+".username) AS keepers"+
            " ON accounts.UID=keepers.winner");
        if(Count(c,"SELECT COUNT(*) FROM "+stage)!=Count(c,"SELECT COUNT(DISTINCT username) FROM accounts"))
            throw new InvalidOperationException();
        using(var q=new MySqlCommand("SELECT accounts.UID FROM accounts LEFT JOIN "+stage+
            " ON accounts.UID="+stage+".UID WHERE "+stage+".UID IS NULL",c))
        using(var rows=q.ExecuteReader())
            while(rows.Read()) Log("DB1 duplicate UID in backup "+rows.GetInt64(0));
        Query(c,"RENAME TABLE accounts TO "+archive+".original_accounts, "+stage+" TO "+Db+".accounts");
        Log("DB1 username key installed, rollback table "+archive+".original_accounts");
    }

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
