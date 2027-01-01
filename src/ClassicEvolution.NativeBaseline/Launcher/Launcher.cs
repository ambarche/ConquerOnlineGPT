using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

// Independently authored local preview launcher for the existing WindowsLogin client.
// Downloaded patch content is authenticated by a manifest hash pinned into this build.
// Private loopback distribution only; not a remotely signed release channel.
internal static partial class Launcher {
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Client=Path.Combine(Root,"WindowsClient");
    static readonly string Cache=Path.Combine(Root,"PatchCache");
    static readonly string Installed=Path.Combine(Root,"client-manifest.txt");
    static Action<string,int> Progress=delegate{};
    static int Downloaded;
    static volatile int SeenClients; // so many games ran when the window looked last
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
    static string ReadDisplay(){
#if LOCAL_ALBETROS_EVALUATION || ORIGINAL_CLIENT_BASELINE
        return "windowed";
#else
        string path=Path.Combine(Root,"display.txt");
        if(!File.Exists(path))return "windowed";
        Ordinary(path);string mode=File.ReadAllText(path).Trim();
        Require(mode=="windowed"||mode=="maximized","Invalid display setting.");return mode;
#endif
    }
    static readonly string[] Required={"ClassicEvolution.WindowsLogin.deps.json","ClassicEvolution.WindowsLogin.dll","ClassicEvolution.WindowsLogin.exe","ClassicEvolution.WindowsLogin.runtimeconfig.json"};
    // Also a file that a running game holds open is read: the files are checked before every further game too.
    static string Hash(string path) { using(var sha=SHA256.Create())using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-",""); }
    static void Require(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    static bool IsHash(string value){if(value==null||value.Length!=64)return false;foreach(char c in value)if(!Uri.IsHexDigit(c))return false;return true;}
    static void Ordinary(string path){Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"Unexpected link: "+Path.GetFileName(path));}
    static void Log(string text){
        string path=Path.Combine(Root,"launcher-result.log");
#if ORIGINAL_NEW_GENERATION_PORTABLE
        NewGenerationInstallation.GameDirectory(Root);
        if(File.Exists(path))Ordinary(path);
#endif
        File.AppendAllText(path,DateTime.UtcNow.ToString("o")+" "+text+Environment.NewLine);
    }
    static Dictionary<string,string> ReadManifest(string path,out string version){
        Ordinary(path);
        string[] lines=File.ReadAllLines(path);
        Require(lines.Length==Required.Length+1&&lines[0].StartsWith("version="),"Invalid client manifest.");
        version=lines[0].Substring(8);
        Require(version.Length==7,"Invalid snapshot version.");
        foreach(char c in version)Require(Uri.IsHexDigit(c),"Invalid snapshot version.");
        var expected=new HashSet<string>(Required,StringComparer.Ordinal);
        var files=new Dictionary<string,string>(StringComparer.Ordinal);
        for(int i=1;i<lines.Length;i++){
            string[] fields=lines[i].Split(new[]{' '},2);
            Require(fields.Length==2&&IsHash(fields[0])&&expected.Remove(fields[1]),"Invalid manifest entry.");
            files.Add(fields[1],fields[0]);
        }
        Require(expected.Count==0,"Incomplete client manifest.");
        return files;
    }
    static bool Matches(string path,string hash){
        if(!File.Exists(path))return false;
        Ordinary(path);
        return String.Equals(Hash(path),hash,StringComparison.OrdinalIgnoreCase);
    }
    static string Runtime(){
        string cfg=Path.Combine(Root,"runtime-local.txt");Ordinary(cfg);
        string[] lines=File.ReadAllLines(cfg);
        Require(lines.Length==2&&String.Equals(lines[1],ReleasePin.RuntimeHash,StringComparison.OrdinalIgnoreCase),"Invalid local runtime configuration.");
        string runtime=Path.GetFullPath(Path.IsPathRooted(lines[0])?lines[0]:Path.Combine(Root,lines[0]));
        Require(Path.GetFileName(runtime).Equals("dotnet.exe",StringComparison.OrdinalIgnoreCase),"Expected .NET host.");
        Require(Matches(runtime,ReleasePin.RuntimeHash),"Runtime host integrity check failed.");
        return runtime;
    }
    static void CheckClientDirectory(){
        Ordinary(Root);Ordinary(Client);
        var allowed=new HashSet<string>(Required,StringComparer.OrdinalIgnoreCase);
        foreach(string path in Directory.GetFileSystemEntries(Client)){
            Ordinary(path);Require(File.Exists(path)&&allowed.Remove(Path.GetFileName(path)),"Unexpected client file or directory.");
        }
    }
    static string Verify(out string runtime){
#if ORIGINAL_CLIENT_BASELINE
        return VerifyOriginal(out runtime);
#elif LOCAL_ALBETROS_EVALUATION
        return VerifyLocal(out runtime);
#else
        CheckClientDirectory();
        Require(Matches(Installed,ReleasePin.ManifestHash),"Installed version needs an update.");
        string version;var files=ReadManifest(Installed,out version);
        foreach(var f in files)Require(Matches(Path.Combine(Client,f.Key),f.Value),"Integrity check failed: "+f.Key);
        runtime=Runtime();return version;
#endif
    }
#if ORIGINAL_NEW_GENERATION
    const int MostClients=10; // at one time (docs/DECISION.md)
#else
    const int MostClients=1;
#endif
    // The games that this launcher started, the oldest first: one line each, process id and start time. Before 2026-12-24 there was
    // one game, with the two numbers on two lines, and the test build kept its second one in a file of its own. Both are still read.
    const string ClientRecord="client-process.txt",OldSecondRecord="client-process-2.txt";
    static readonly object ClientList=new object();
    // Of these games the ones that this run of the program started itself, also when their window never became ready.
    static readonly List<KeyValuePair<int,long>> StartedHere=new List<KeyValuePair<int,long>>();
    static List<KeyValuePair<int,long>> RunningClients(string folder){
        var running=new List<KeyValuePair<int,long>>();
        lock(ClientList)foreach(string name in new[]{ClientRecord,OldSecondRecord}){
            string path=Path.Combine(folder,name);
            if(!File.Exists(path))continue;
            Ordinary(path);
            string[] lines=File.ReadAllLines(path);
            if(lines.Length==2&&lines[0].IndexOf(' ')<0)lines=new[]{lines[0]+" "+lines[1]};
            foreach(string line in lines){
                string[] fields=line.Split(' ');int pid=0;long ticks=0;
                Require(fields.Length==2&&int.TryParse(fields[0],out pid)&&long.TryParse(fields[1],out ticks),"Invalid client process record.");
                var client=new KeyValuePair<int,long>(pid,ticks);
                using(var process=OpenClient(client))if(process!=null)running.Add(client);
            }
        }
        return running;
    }
    // The process of that game, or null when it is not running any more. A reused number is not the game.
    static Process OpenClient(KeyValuePair<int,long> client){
        Process process;
        try{process=Process.GetProcessById(client.Key);}catch(ArgumentException){return null;}
        bool same=false;
        try{same=!process.HasExited&&process.StartTime.ToUniversalTime().Ticks==client.Value;}
        catch(InvalidOperationException){/* closed just now */}
        catch(System.ComponentModel.Win32Exception){/* the number now belongs to a process of Windows */}
        finally{if(!same)process.Dispose();}
        return same?process:null;
    }
    static void WriteClients(string folder,List<KeyValuePair<int,long>> clients){
        // The new list takes the place of the old one in one step, so nobody reads half of it.
        string path=Path.Combine(folder,ClientRecord),temp=Path.Combine(folder,".patch-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            File.WriteAllLines(temp,clients.ConvertAll(x=>x.Key+" "+x.Value).ToArray());
            if(File.Exists(path)){Ordinary(path);File.Replace(temp,path,null);}else File.Move(temp,path);
            File.Delete(Path.Combine(folder,OldSecondRecord));
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static void CheckRoomForClient(string folder){
        Require(RunningClients(folder).Count<MostClients,"No more than "+MostClients+" at one time. Close a game first.");
    }
    // The only way a game starts, the first one and every further one.
    static Process StartRecorded(string folder,ProcessStartInfo info){
        lock(ClientList){
            CheckRoomForClient(folder);
            var running=RunningClients(folder);
            var p=Process.Start(info);Require(p!=null,"Client could not be started.");
            try{
                running.Add(new KeyValuePair<int,long>(p.Id,p.StartTime.ToUniversalTime().Ticks));
                WriteClients(folder,running);
                StartedHere.Add(running[running.Count-1]);
                return p;
            }catch{
                // A game that is not in the list would not be seen later, so it does not stay.
                try{p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                p.Dispose();throw;
            }
        }
    }
    static string ClientsText(int running){
        if(running==0)return "Ready to play.";
        return (running==1?"1 game runs. ":running+" games run. ")+
            (running<MostClients?"Play starts one more. Each game needs its own account.":"More are not possible at one time.");
    }
    static void CheckNotRunning(){
        Require(RunningClients(Root).Count==0,"The game is still running. Close it first.");
    }
    static void AtomicCopy(string source,string destination,string expected,string backup=null){
        // Stage beside destination, verify, then replace. A failed or interrupted
        // multi-file update never permits launch before the full manifest verifies.
        string temp=Path.Combine(Root,".patch-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            File.Copy(source,temp,false);Require(Matches(temp,expected),"Staged patch hash mismatch.");
            if(File.Exists(destination)){Ordinary(destination);File.Replace(temp,destination,backup);}
            else File.Move(temp,destination);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    // Without an expected hash only for the signed list, which UpdateList.Read checks.
    static void Fetch(Uri origin,string name,string destination,string expected,long limit,string label){
        // Fixed origin, no redirects, no proxy, bounded transfer.
        if(File.Exists(destination))Ordinary(destination);
        string temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        Exception last=null;
        for(int attempt=1;attempt<=2;attempt++){
            try{
                var request=(HttpWebRequest)WebRequest.Create(new Uri(origin,name));
                request.AllowAutoRedirect=false;request.Proxy=null;request.Timeout=4000;request.ReadWriteTimeout=4000;
                using(var response=(HttpWebResponse)request.GetResponse()){
                    Require(response.StatusCode==HttpStatusCode.OK,"Patch server returned an error.");
                    long size=response.ContentLength;
                    Require(size>0&&size<=limit,"Invalid patch length.");
                    using(var input=response.GetResponseStream())
                    using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        var buffer=new byte[32768];long done=0;var clock=Stopwatch.StartNew();
                        while(done<size){
                            Require(clock.ElapsedMilliseconds<20000+size/20,"Patch download timed out."); // at least 20 KB a second
                            int n=input.Read(buffer,0,(int)Math.Min(buffer.Length,size-done));
                            Require(n>0,"Patch download incomplete.");
                            output.Write(buffer,0,n);done+=n;
                            Progress("Downloading "+label+" ("+done+" / "+size+" bytes)",(int)(done*100/size));
                        }
                        Require(input.ReadByte()==-1,"Patch length mismatch.");output.Flush(true);
                    }
                }
                Require(expected==null||Matches(temp,expected),"Downloaded patch hash mismatch.");
                if(File.Exists(destination))File.Replace(temp,destination,null);else File.Move(temp,destination);
                Downloaded++;Note("DOWNLOAD PASS "+label);return;
            }catch(Exception e){last=e;Note("DOWNLOAD RETRY "+label+" attempt="+attempt+" "+e.GetType().Name);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        throw new IOException("Download failed: "+label+". Press Verify files to try again.",last);
    }
    static void EnsureCached(string name,string expected,long limit){
        string path=Path.Combine(Cache,name);
        if(Matches(path,expected))return;
        Fetch(new Uri(ReleasePin.PatchOrigin),name,path,expected,limit,name);
    }
    static string ApplyPatch(){
#if ORIGINAL_CLIENT_REPAIR
        return ApplyOriginalRepair();
#elif LOCAL_ALBETROS_EVALUATION || ORIGINAL_CLIENT_BASELINE
#if ORIGINAL_NEW_GENERATION
        LookForUpdates(); // not while a game runs; the check itself changes nothing
#else
        CheckNotRunning();
#endif
        string host;string localVersion=Verify(out host);
        Progress("Local client files verified.",100);
        Log("LOCAL VERIFY PASS version="+localVersion);
        return localVersion;
#else
        Downloaded=0;Progress("Checking files...",0);
        Ordinary(Root);CheckNotRunning();Runtime();
        if(!Directory.Exists(Client))Directory.CreateDirectory(Client);
        if(!Directory.Exists(Cache))Directory.CreateDirectory(Cache);
        CheckClientDirectory();Ordinary(Cache);
        string manifest=Path.Combine(Cache,"client-manifest.txt");
        EnsureCached("client-manifest.txt",ReleasePin.ManifestHash,65536);
        Require(Matches(manifest,ReleasePin.ManifestHash),"Patch manifest is not approved for this launcher.");
        string version;var files=ReadManifest(manifest,out version);
        // Validate every needed source before altering the installation.
        var changes=new List<KeyValuePair<string,string>>();
        foreach(var f in files){
            if(!Matches(Path.Combine(Client,f.Key),f.Value)){
                EnsureCached(f.Key,f.Value,16777216);
                Require(Matches(Path.Combine(Cache,f.Key),f.Value),"Patch source failed verification: "+f.Key);
                changes.Add(f);
            }
        }
        int applied=0;
        foreach(var f in changes){Progress("Installing "+f.Key,(int)(applied*100/changes.Count));AtomicCopy(Path.Combine(Cache,f.Key),Path.Combine(Client,f.Key),f.Value);applied++;}
        if(!Matches(Installed,ReleasePin.ManifestHash))AtomicCopy(manifest,Installed,ReleasePin.ManifestHash);
        string runtime;string actual=Verify(out runtime);
        Progress("Files verified.",100);
        Log("PATCH PASS version="+actual+" files_changed="+changes.Count+" downloaded="+Downloaded);
        return actual;
#endif
    }
    static Process StartClient(string display){
#if ORIGINAL_FIXTURE_ONLY
        throw new InvalidOperationException("Fixture package: game launch disabled.");
#else
        Require(display=="windowed"||display=="maximized","Invalid display mode.");
#if ORIGINAL_NEW_GENERATION
        // The lock of the updates, until the game runs or did not start: no other launcher changes its files meanwhile.
        using(LockGame(NewGenerationDirectory()))
#endif
        {
        CheckRoomForClient(Root);
        string runtime;string version=Verify(out runtime);
 #if ORIGINAL_CLIENT_BASELINE
        Require(display=="windowed","Original baseline supports windowed mode only.");
        var info=OriginalStartInfo(runtime);
#elif LOCAL_ALBETROS_EVALUATION
        Require(display=="windowed","Local evaluation supports windowed mode only.");
        var info=LocalStartInfo(runtime);
#else
        string dll=Path.Combine(Client,"ClassicEvolution.WindowsLogin.dll");
        var info=new ProcessStartInfo(runtime,"\""+dll+"\" --port 18080 --display "+display){
            WorkingDirectory=Client,UseShellExecute=false,CreateNoWindow=true};
#endif
        var p=StartRecorded(Root,info);
        try{
            var timer=Stopwatch.StartNew();
            // The original client has to load its data first; the old launcher had no limit at all.
            while(timer.ElapsedMilliseconds<90000){
                p.Refresh();
                if(p.HasExited)throw new InvalidOperationException("Client exited during startup (0x"+unchecked((uint)p.ExitCode).ToString("X8")+").");
#if ORIGINAL_NEW_GENERATION
                const bool sized=true; // this client chooses window or full screen itself, from GameSetup.ini
#else
                bool sized=IsZoomed(p.MainWindowHandle)==(display=="maximized");
#endif
                if(p.MainWindowHandle!=IntPtr.Zero&&p.Responding&&sized){
                    Log("CLIENT_WINDOW PASS version="+version+" display="+display+" pid="+p.Id);
                    return p;
                }
                Thread.Sleep(150);
            }
            throw new InvalidOperationException("Client window did not become ready within 90 seconds.");
        }catch{
            // On failure, close only the child process started by this launcher.
            try{if(!p.HasExited&&p.CloseMainWindow())p.WaitForExit(2000);}catch{}
            p.Dispose();throw;
        }
        }
 #endif
    }
    [STAThread] static int Main(string[] args){
#if ORIGINAL_NEW_GENERATION
        // The requesting launcher still owns launcher.lock during consent.
        if(args.Length==3 && args[0]=="--play-loopback")
            return PlayLoopback(args[1],args[2]);
#endif
        try{
#if ORIGINAL_NEW_GENERATION_PORTABLE
            NewGenerationInstallation.VerifyStateDirectory(Root);
#endif
            FileStream guard;
            try{guard=new FileStream(Path.Combine(Root,"launcher.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException){
                if(args.Length==0)MessageBox.Show("The launcher is already open.","Classic Evolution Launcher",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return 1;
            }
            using(guard){
#if ORIGINAL_CLIENT_BASELINE
            if(args.Length==2&&args[0]=="--realm-status")return OriginalRealmCommand(args[1]);
#endif
            if(args.Length==1&&args[0]=="--patch"){ApplyPatch();return 0;}
            if(args.Length==1&&args[0]=="--check"){
                string runtime;Log("INTEGRITY PASS version="+Verify(out runtime));return 0;
            }
            if(args.Length==1&&(args[0]=="--startup-test"||args[0]=="--startup-test-maximized")){
                ApplyPatch();
                using(var p=StartClient(args[0]=="--startup-test-maximized"?"maximized":"windowed")){
                    Require(p.CloseMainWindow()&&p.WaitForExit(5000),"Test client did not close normally.");
                    Log("STARTUP_TEST PASS normal close exit="+p.ExitCode);
                    return p.ExitCode==0?0:1;
                }
            }
            Require(args.Length==0,"Unsupported arguments.");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var form=CreateWindow())Application.Run(form);
            return 0;
            }
        }catch(Exception ex){try{Log("FAIL "+ex.GetType().Name+" "+ex.Message);}catch{}return 1;}
    }
    // The window, not shown yet.
#if ORIGINAL_NEW_GENERATION
    sealed class PasscodeBox : TextBox {
        protected override CreateParams CreateParams {
            get {
                var parameters=base.CreateParams;
                parameters.Style|=0x0020; // WinUser.h ES_PASSWORD masks the native edit control.
                return parameters;
            }
        }
    }
    static int SubmitChange(string[] fields){
        var road=FindRoad();
        using(var passage=road==null?null:road.Listen(IPAddress.Loopback,0,UpdateList.Port))
        using(var client=Passage.Connect(passage==null?NewGenerationPrivateAddress():IPAddress.Loopback,
            passage==null?18767:passage.Port,5000).GetAwaiter().GetResult())
        using(var limit=new System.Threading.Timer(_=>client.Close(),null,15000,Timeout.Infinite))
        using(var signer=new RSACryptoServiceProvider()){
            signer.PersistKeyInCsp=false;
            signer.ImportCspBlob(Convert.FromBase64String(UpdatePin.PublicKey));
            var wire=client.GetStream();
            if(passage!=null){
                var request=System.Text.Encoding.ASCII.GetBytes("GET /account/change HTTP/1.0\r\n\r\n");
                wire.Write(request,0,request.Length);
            }
            byte[] signature=new byte[signer.KeySize/8];
            if(!Passage.Fill(client,signature,5000).GetAwaiter().GetResult())throw new IOException();
            using(var tls=new System.Net.Security.SslStream(wire,false,(sender,cert,chain,errors)=>
                cert!=null && signer.VerifyData(System.Text.Encoding.ASCII.GetBytes("CE-account-change-v1:"+
                    Convert.ToBase64String(cert.GetRawCertData())),"SHA256",signature))){
                tls.AuthenticateAsClient("ClassicEvolution",null,System.Security.Authentication.SslProtocols.Tls12,false);
                byte[] data=new byte[68];
                try{
                    int n=0;
                    foreach(string field in fields){
                        data[n++]=(byte)field.Length;
                        foreach(char c in field)data[n++]=(byte)c;
                    }
                    tls.Write(data,0,n);
                }finally{Array.Clear(data,0,data.Length);}
                int reply=tls.ReadByte();
                if(reply<0)throw new IOException();
                return reply;
            }
        }
    }

    static void ChangeDialog(Form owner){
        using(var dialog=new Form{Text="Change passcode",ClientSize=new Size(410,285),
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false}){
            string[] labels={"Account","Current passcode","New passcode","Repeat new passcode"};
            var boxes=new TextBox[4];
            for(int i=0;i<4;i++){
                dialog.Controls.Add(new Label{Text=labels[i],AutoSize=true,Location=new Point(16,20+i*35)});
                boxes[i]=i==0?new TextBox():new PasscodeBox();
                boxes[i].Location=new Point(182,16+i*35);
                boxes[i].Width=210;
                dialog.Controls.Add(boxes[i]);
            }
            var note=new Label{Location=new Point(16,160),Size=new Size(376,68),
                Text="Use 1 to 16 printable ASCII characters. Changing your passcode signs out all games on this account."};
            var submit=new Button{Text="Change passcode",Location=new Point(228,237),Size=new Size(164,32)};
            dialog.Controls.AddRange(new Control[]{note,submit});
            dialog.AcceptButton=submit;
            dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(!submit.Enabled)e.Cancel=true;};
            submit.Click+=async delegate{
                var fields=Array.ConvertAll(boxes,b=>b.Text);
                if(Array.Exists(fields,s=>s.Length<1||s.Length>16||System.Text.RegularExpressions.Regex.IsMatch(s,@"[^ -~]"))||
                   fields[2].Trim().Length==0){note.Text="Enter 1 to 16 printable ASCII characters in each field.";return;}
                if(fields[2]!=fields[3]){note.Text="The new passcodes do not match.";return;}
                if(fields[1]==fields[2]){note.Text="Choose a different passcode.";return;}
                submit.Enabled=false;
                foreach(var box in boxes)box.Enabled=false;
                note.Text="Contacting Login...";
                try{
                    int result=await System.Threading.Tasks.Task.Run(()=>SubmitChange(fields));
                    if(result==1){
                        MessageBox.Show(dialog,"Passcode changed. Sign in again with the new passcode.",dialog.Text);
                        submit.Enabled=true;
                        dialog.Close();
                    }else note.Text=result==2?"Too many attempts. Wait five minutes before trying again.":"Check your account and current passcode.";
                }catch(Exception){note.Text="Could not confirm the change. Check the server connection. Remote changes need the update service online.";}
                finally{
                    Array.Clear(fields,0,fields.Length);
                    if(!dialog.IsDisposed){
                        submit.Enabled=true;
                        foreach(var box in boxes){box.Enabled=true;if(box is PasscodeBox)box.Clear();}
                    }
                }
            };
            dialog.ShowDialog(owner);
        }
    }
#endif
    static Form CreateWindow(){
                var form=new Form{Text="Classic Evolution | Launcher Preview",ClientSize=new Size(490,300),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,StartPosition=FormStartPosition.CenterScreen};
                var heading=new Label{Text="CONQUER CLASSIC EVOLUTION",Font=new Font("Segoe UI",15,FontStyle.Bold),AutoSize=true,Location=new Point(22,22)};
                var note=new Label{Text="Local client",AutoSize=true,Location=new Point(24,58)};
                var status=new Label{Text="Checking installed files...",AutoSize=false,Size=new Size(440,62),Location=new Point(24,86)};
                var progress=new ProgressBar{Location=new Point(24,145),Size=new Size(440,16)};
                Progress=delegate(string message,int percent){if(form.IsDisposed)return;if(form.InvokeRequired){try{form.BeginInvoke(new Action(delegate{Progress(message,percent);}));}catch(InvalidOperationException){/* window just closed */}return;}status.Text=message;progress.Value=Math.Max(0,Math.Min(100,percent));status.Refresh();progress.Refresh();};
                var displayLabel=new Label{Text="Display mode",AutoSize=true,Location=new Point(24,181)};
                var displayBox=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(135,177),Width=160};
                displayBox.Items.AddRange(new object[]{"Windowed","Maximized"});
                displayBox.SelectedIndex=ReadDisplay()=="maximized"?1:0;
                displayBox.SelectedIndexChanged+=delegate{
                    File.WriteAllText(Path.Combine(Root,"display.txt"),displayBox.SelectedIndex==1?"maximized":"windowed");
                };
                var verify=new Button{Text="Repair / Update",Size=new Size(140,38),Location=new Point(24,235)};
                var play=new Button{Text="Play",Size=new Size(140,38),Location=new Point(324,235),Enabled=false};
                bool keepOpen=false;
                // 51,542 files: in the background, so that the window stays alive.
                // One check at a time: an older result must never switch Play on.
                bool checking=false;
                string lastStart="";
                Action check=async delegate{if(checking)return;checking=true;verify.Enabled=false;
#if ORIGINAL_NEW_GENERATION && !ORIGINAL_FIXTURE_ONLY
                    WaitingForServer=false;
#endif
                    try{play.Enabled=false;status.Text="Checking the client files...";string version=await System.Threading.Tasks.Task.Run(()=>ApplyPatch());if(form.IsDisposed)return;
#if ORIGINAL_NEW_GENERATION && !ORIGINAL_FIXTURE_ONLY
                    string refusal=await System.Threading.Tasks.Task.Run(()=>ServerRefusal());
                    if(form.IsDisposed)return;
                    if(refusal!=null){status.Text="Files verified.\n"+refusal+UpdateNotice+lastStart;WaitingForServer=true;return;}
                    SeenClients=RunningClients(Root).Count;
                    status.Text="Version "+version+" | Files verified.\n"+ClientsText(SeenClients)+UpdateNotice+lastStart;play.Enabled=true;
#else
                    status.Text="Version "+version+" | Files verified.\nReady to play."+lastStart;play.Enabled=true;
#endif
#if ORIGINAL_FIXTURE_ONLY
                    play.Enabled=false;status.Text="Fixture files verified. Game launch disabled.";
#endif
                }catch(Exception ex){if(!form.IsDisposed){status.Text=ex.Message;play.Enabled=false;}try{Log("INTEGRITY FAIL "+ex.GetType().Name);}catch{}}finally{checking=false;if(!form.IsDisposed)verify.Enabled=true;}};
                verify.Click+=delegate{check();};
                // Every click starts one game. While it starts the window takes no other click, so a double click does not start two.
                bool starting=false;
                play.Click+=async delegate{
                    if(starting)return;
                    int before=0;
                    try{before=RunningClients(Root).Count;}catch(Exception){/* StartClient says why */}
                    if(before>=MostClients){status.Text=ClientsText(before);return;}
                    starting=true;
                    play.Enabled=false;verify.Enabled=false;form.Enabled=false;lastStart="";status.Text=before==0?"Starting the game...":"Starting one more game...";status.Refresh();
                    string mode=displayBox.SelectedIndex==1?"maximized":"windowed";
                    try{
                        using(var p=await System.Threading.Tasks.Task.Run(()=>StartClient(mode))){}
                        if(form.IsDisposed)return;
                        bool needed=false;
#if ORIGINAL_NEW_GENERATION
                        needed=RoadIsOpen; // the game talks through this program
#endif
                        if(!keepOpen&&!needed)form.Close();else{SeenClients=RunningClients(Root).Count;status.Text=ClientsText(SeenClients);verify.Enabled=true;play.Enabled=true;}
                    }catch(Exception ex){
                        try{Log("STARTUP FAIL "+ex.GetType().Name);}catch{}
                        // The reason stays visible beside the result of the new check.
                        if(!form.IsDisposed){lastStart="\nLast start: "+ex.Message;check();}
                    }
                    finally{starting=false;if(!form.IsDisposed)form.Enabled=true;}
                };
#if ORIGINAL_CLIENT_BASELINE
#if ORIGINAL_NEW_GENERATION
                form.Text="Classic Evolution Launcher";
                note.Text="Game version 5987";
#else
                form.Text="Classic Evolution | Original Client Baseline";
                note.Text="Original client | Verified local installation";
#endif
#if ORIGINAL_FIXTURE_ONLY
                note.Text="Test fixture only | Game launch disabled";
#endif
#if ORIGINAL_CLIENT_REPAIR
                verify.Text="Repair / Update";
#else
                verify.Text="Verify files";
#endif
                displayBox.Enabled=false;
                form.ClientSize=new Size(600,495);
#if ORIGINAL_NEW_GENERATION
                displayBox.Visible=false;
                var screenBox=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=displayBox.Location,Width=270,MaxDropDownItems=16};
                var screens=ScreenChoices();
                screenBox.Items.AddRange(screens.ToArray());
                // Without the file the client starts with its own default, so this is no reason to stop.
                int savedMode=-1;
                try{savedMode=ReadScreenChoice(ScreenModeFile(),screens);}catch(Exception ex){screenBox.Enabled=false;try{Log("SCREEN_MODE "+ex.Message);}catch{}}
                screenBox.SelectedIndex=savedMode;
                screenBox.SelectedIndexChanged+=delegate{
                    if(screenBox.SelectedIndex==savedMode)return;
                    try{
                        var screen=screens[screenBox.SelectedIndex];
                        SaveScreenChoice(ScreenModeFile(),screen);savedMode=screenBox.SelectedIndex;
                        status.Text="Screen mode saved. It is used at the next Play"+(RunningClients(Root).Count==0?".":"; games that run keep theirs.")+
                            (screen.Mode==OwnSizeMode&&!screen.Full?"\nThe login window stays small; the window grows when you enter the game.":"");
                    }
                    catch(Exception ex){screenBox.SelectedIndex=savedMode;status.Text=ex.Message;}
                };
                form.Controls.Add(screenBox);
#endif
                status.Size=new Size(550,62);progress.Width=550;
                play.Location=new Point(436,235);
#if ORIGINAL_NEW_GENERATION && !ORIGINAL_CLIENT_REPAIR
                var repair=new Button{Text="Repair",Size=new Size(120,38),Location=new Point(310,235)};
                form.Controls.Add(repair);
                repair.Click+=async delegate{
                    if(checking||starting)return;
                    using(var picker=new OpenFileDialog{Filter="Original 5987 client (*.rar)|*.rar",RestoreDirectory=true}){
                        if(picker.ShowDialog(form)!=DialogResult.OK||checking||starting)return;
                        string archive=picker.FileName;
                        checking=true;form.Enabled=false;play.Enabled=false;
                        try{await System.Threading.Tasks.Task.Run(()=>RepairArchive(archive));}
                        catch(Exception error){if(!form.IsDisposed)status.Text=error.Message;return;}
                        finally{checking=false;if(!form.IsDisposed)form.Enabled=true;}
                        if(!form.IsDisposed)check();
                    }
                };
#endif
                bool recovered;
                var prefs=ReadOriginalPreferences(out recovered);
                var keep=new CheckBox{Text="Keep launcher open after Play",AutoSize=true,Location=new Point(24,211),Checked=prefs.KeepOpen};
                keepOpen=prefs.KeepOpen;
                var closeClient=new Button{Text="Close client",Size=new Size(124,38),Location=new Point(180,235)};
                closeClient.Click+=async delegate{
                    closeClient.Enabled=false;status.Text="Closing the game...";
                    try{
                        var running=RunningClients(Root);
                        Require(running.Count!=0,"The game is not running.");
                        // The newest one. The question below is about this same game, also when another one starts or ends meanwhile.
                        var newest=running[running.Count-1];
                        string program=Path.Combine(OriginalClientDirectory(),OriginalClientPin.EntryFile);
                        bool closed=await System.Threading.Tasks.Task.Run(()=>CloseClient(newest,program,false));
                        if(!closed&&!form.IsDisposed&&MessageBox.Show(form,(running.Count==1?"The game":"The game that was started last")+" does not close by itself.\n\nEnd it now?",form.Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)
                            closed=await System.Threading.Tasks.Task.Run(()=>CloseClient(newest,program,true));
                        if(form.IsDisposed)return;
                        status.Text=closed?"The game was closed.":"The game is still running.";
                        if(closed&&!play.Enabled)check();
                    }catch(Exception ex){if(!form.IsDisposed){status.Text=ex.Message;if(!play.Enabled)check();}}
                    finally{if(!form.IsDisposed)closeClient.Enabled=true;}
                };
                var refresh=new Button{Text="Check server status",Location=new Point(24,291),Size=new Size(160,27)};
#if ORIGINAL_NEW_GENERATION
                var change=new Button{Text="Change passcode",Location=new Point(195,291),Size=new Size(160,27)};
                change.Click+=delegate{ChangeDialog(form);};
                form.Controls.Add(change);
#endif
                var result=new Label{Text="Shows whether the server answers.",Location=new Point(24,325),Size=new Size(552,48)};
                refresh.Click+=async delegate{
                    refresh.Enabled=false;result.Text="Asking the server...";
                    try{
#if ORIGINAL_NEW_GENERATION
                        string answer=await System.Threading.Tasks.Task.Run(()=>ServerRefusal())??"The server is running.";
#else
                        string answer=await System.Threading.Tasks.Task.Run(()=>{bool ready;return OriginalRealmStatus("local",out ready);});
#endif
                        if(form.IsDisposed)return;
                        result.Text=answer;Log("REALM_STATUS "+answer.Replace("\n"," "));
                    }catch(Exception ex){if(!form.IsDisposed)result.Text=ex.Message;}
                    finally{if(!form.IsDisposed)refresh.Enabled=true;}
                };
                var autoStatus=new CheckBox{Text="Check server status on startup",AutoSize=true,Location=new Point(24,376),Checked=prefs.AutoStatus};
                var settingsStatus=new Label{Text=recovered?"The saved settings could not be read. The normal ones are used.":"These settings are saved on this PC.",Location=new Point(24,405),Size=new Size(552,25)};
                bool restoring=false;
                Action savePrefs=delegate{
                    if(restoring)return;
                    try{
                        var next=new OriginalPreferences{KeepOpen=keep.Checked,Realm=prefs.Realm,AutoStatus=autoStatus.Checked};
                        SaveOriginalPreferences(next);
                        prefs=next;keepOpen=next.KeepOpen;
                        settingsStatus.Text="Preferences saved.";
                    }catch(Exception ex){
                        restoring=true;
                        try{keep.Checked=prefs.KeepOpen;autoStatus.Checked=prefs.AutoStatus;keepOpen=prefs.KeepOpen;}
                        finally{restoring=false;}
                        settingsStatus.Text="Preferences not saved: "+ex.GetType().Name;
                    }
                };
                keep.CheckedChanged+=delegate{savePrefs();};
                autoStatus.CheckedChanged+=delegate{savePrefs();};
                var reset=new Button{Text="Reset preferences",Location=new Point(366,442),Size=new Size(160,32)};
                reset.Click+=delegate{
                    restoring=true;
                    try{keep.Checked=true;autoStatus.Checked=false;}
                    finally{restoring=false;}
                    savePrefs();
                };
                form.Shown+=delegate{if(prefs.AutoStatus)refresh.PerformClick();};
                var folder=new Button{Text="Open client folder",Location=new Point(24,442),Size=new Size(160,32)};
                var log=new Button{Text="Open launcher log",Location=new Point(195,442),Size=new Size(160,32)};
                folder.Click+=delegate{try{OpenOriginalLocation(false);}catch(Exception ex){status.Text=ex.Message;}};
                log.Click+=delegate{try{OpenOriginalLocation(true);}catch(Exception ex){status.Text=ex.Message;}};
                form.Controls.AddRange(new Control[]{keep,closeClient,refresh,result,autoStatus,settingsStatus,reset,folder,log});
#elif LOCAL_ALBETROS_EVALUATION
                form.Text="Classic Evolution | Albetros Local Evaluation";
                note.Text="Existing 5517 evaluation client | Local Albetros";
                verify.Text="Verify files";
                displayBox.Enabled=false;
#endif
                form.Controls.AddRange(new Control[]{heading,note,status,progress,displayLabel,displayBox,verify,play});
#if ORIGINAL_NEW_GENERATION && !ORIGINAL_FIXTURE_ONLY
                InstallPlayControls(form,status,verify,play,check);
#endif
                form.Shown+=delegate{check();};
                return form;
    }
}
