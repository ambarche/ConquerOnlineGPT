using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

// The window of ClassicEvolution.Server.exe, for the owner alone. It starts, stops and restarts Login and Game with
// the code in Program. The game client and Play are not part of this program (scripts\Build-ClassicEvolutionBaseline.py).
internal static class ServerWindow
{
    [STAThread] static int Main(string[] args)
    {
        if(args.Length==1 && args[0]=="--update-key") return UpdateKey.WriteForBuild(); // asked by the build, without a window
        bool smoke=args.Length==1 && args[0]=="--cp03-start-stop"; // the start and stop test without a window
        bool bots=args.Length==1 && args[0]=="--bot-test"; // the test players without a window, result in .worker-state\bot-result.txt
        bool botWindow=args.Length==1 && args[0]=="--bot-window"; // the same with the real game, result in .worker-state\bot-window-result.txt
        bots|=botWindow;
        if(args.Length!=0 && !smoke && !bots) return 1;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        FileStream guard;
        try { guard=new FileStream(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"server.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None); }
        catch(IOException)
        {
            if(!smoke && !bots) MessageBox.Show("The server program is already open.","Classic Evolution Server",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return 1;
        }
        using(guard)
        {
            if(smoke) return Program.Cp03Smoke();
            if(bots) return Program.BotTestAlone(botWindow);
            using(var form=Create()) Application.Run(form);
        }
        return 0;
    }

    // Keep the door closed throughout. Shared login checks can coexist with updates.
    static bool updatesOn,doorOn,botsRun;

    internal static Form Create()
    {
        var form=new Form { Text="Classic Evolution Server",ClientSize=new Size(640,790),FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,StartPosition=FormStartPosition.CenterScreen };
        var heading=new Label { Text="CLASSIC EVOLUTION SERVER",Font=new Font("Segoe UI",15,FontStyle.Bold),AutoSize=true,Location=new Point(22,18) };
        var status=new Label { Text="Press Start Server.",Location=new Point(24,56),Size=new Size(592,40) };
        var game=new Label { Location=new Point(24,102),Size=new Size(592,20) };
        var login=new Label { Location=new Point(24,124),Size=new Size(592,20) };
        var address=new Label { Location=new Point(24,146),Size=new Size(592,20) };
        var start=new Button { Text="Start Server",Location=new Point(24,176),Size=new Size(140,34) };
        var stop=new Button { Text="Stop Server",Location=new Point(174,176),Size=new Size(140,34),Enabled=false };
        var restart=new Button { Text="Restart Server",Location=new Point(324,176),Size=new Size(140,34),Enabled=false };
        var open=new Button { Text="Open log",Location=new Point(474,176),Size=new Size(140,34) };
        var log=new TextBox { Location=new Point(24,224),Size=new Size(592,256),Multiline=true,ReadOnly=true,WordWrap=false,
            ScrollBars=ScrollBars.Both,Font=new Font("Consolas",8.5f) };
        form.Controls.AddRange(new Control[]{heading,status,game,login,address,start,stop,restart,open,log});
        AddUpdates(form);
        AddDoor(form);
        var bots=new Button { Text="Test with bots",Location=new Point(24,696),Size=new Size(140,34) };
        var botsText=new Label { Location=new Point(174,696),Size=new Size(442,40),
            Text="Close the door first. On a running server both bots check login and logout. For the full test close the game, launcher, updates and servers." };
        var botGame=new Button { Text="Test with the game",Location=new Point(24,740),Size=new Size(140,34) };
        var botGameText=new Label { Location=new Point(174,740),Size=new Size(442,40),
            Text="One test player logs in through the real game window, which opens and closes by itself. The game must be set to a window, not full screen." };
        form.Controls.AddRange(new Control[]{bots,botsText,botGame,botGameText});
        System.Threading.CancellationTokenSource botsStop=null;

        System.Threading.CancellationTokenSource askStop=null; // only while Windows asks for administrator rights
        bool busy=false,passwordRefused=false,leaving=false;
        long shown=-1;
        string program=Application.ExecutablePath;
        DateTime built=File.GetLastWriteTimeUtc(program);
        Func<bool> renewed=()=>File.GetLastWriteTimeUtc(program)!=built;
        Action refresh=delegate
        {
            string client=OriginalClientPin.EndpointAddress;
            address.Text="Address for the game: "+client+(PrivateEndpoint.IsAddressOfThisPc(client)?" is set on this PC":" is not set on this PC");
            open.Enabled=File.Exists(Program.LogFile);
            if(log.SelectionLength==0) ShowLog(log,ref shown);
            // While a worker starts or stops the servers, this window does not touch their list.
            start.Enabled=!busy && !Program.HasIntegratedChildren && !renewed();
            stop.Enabled=!busy && Program.HasIntegratedChildren;
            restart.Enabled=stop.Enabled && !renewed();
            bots.Text=botsRun?"Stop the test":"Test with bots";
            botGame.Enabled=start.Enabled && !updatesOn && !doorOn;
            bots.Enabled=botsRun?!botsStop.IsCancellationRequested:botGame.Enabled ||
                (!busy && !renewed() && !doorOn && Program.IntegratedReady());
            if(busy) return;
            game.Text="Game server: "+Program.ServerState("Game");
            login.Text="Login server: "+Program.ServerState("Login");
            if(renewed()) status.Text=!File.Exists(program)?"A new version is being built. Wait a minute.":
                Program.HasIntegratedChildren?"A new version is ready. Press Stop Server, then close this window and open it again.":
                "A new version is ready. Close this window and open it again.";
        };
        Func<Task<bool>> stopPair=async ()=>
        {
            status.Text="Saving the players and stopping the servers...";
            string reason;
            try
            {
                if(await Task.Run(()=>Program.StopServerPair())) { status.Text="The servers are stopped. All players are saved."; return true; }
                reason=Program.StopFailure ?? "Game did not confirm the save.";
            }
            catch(Exception error) { reason=Program.StopDiagnostic(error); }
            status.Text=reason;
            if(MessageBox.Show(form,reason+"\r\nUnsaved progress may be lost. Stop anyway?",
                "Save not confirmed",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return false;
            try
            {
                bool stopped=await Task.Run(()=>Program.StopServerPair(true));
                status.Text=stopped?"Stopped without confirming saves.":"Stop failed. Retry Stop Server.";
                return stopped;
            }
            catch(Exception error) { status.Text=Program.StopDiagnostic(error); return false; }
        };
        Func<bool,Task> run=async again=>
        {
            if(busy || renewed() || again!=Program.HasIntegratedChildren) return;
            string password,realm,challenge;
            if(!Program.ReadSettings(form,passwordRefused,out password,out realm,out challenge)) return;
            string client=OriginalClientPin.EndpointAddress;
            bool give=Program.AskForClientAddress(form,client);
            busy=true; refresh();
            game.Text="Game server: please wait"; login.Text="Login server: please wait";
            try
            {
                // Before the stop: if Windows says no, the running servers go on.
                if(give)
                {
                    status.Text="Windows asks for administrator rights. Answer Yes.";
                    using(askStop=new System.Threading.CancellationTokenSource())
                    {
                        var token=askStop.Token;
                        try { await Task.Run(()=>Program.GiveClientAddress(client,token)); token.ThrowIfCancellationRequested(); }
                        finally { askStop=null; }
                    }
                }
                if(again && !await stopPair()) return;
                status.Text="Checking the files and the database, then starting the servers...";
                await Task.Run(()=>Program.StartServerPair(password,realm,challenge,owner:form));
                passwordRefused=false;
                status.Text="The server is running.";
            }
            catch(OperationCanceledException) when(leaving) { /* the owner closed the window */ }
            catch(Exception error)
            {
                string reason=Program.FailureReason(error,password,out passwordRefused);
                status.Text="Start failed: "+reason;
                try { Program.Log("SERVER_START_FAIL "+reason); } catch(IOException) { }
            }
            finally
            {
                password=null; busy=false; refresh();
                // Again through FormClosing: after Restart Server the running servers are still saved and stopped there.
                if(leaving) { leaving=false; form.BeginInvoke(new Action(form.Close)); }
            }
        };
        Func<bool,Task> test=async withGame=>
        {
            if(busy || renewed() || doorOn) return;
            bool shared=Program.HasIntegratedChildren;
            if(shared ? withGame || !Program.IntegratedReady() : updatesOn) return;
            string password,realm,challenge;
            if(!Program.ReadSettings(form,passwordRefused,out password,out realm,out challenge)) return;
            if(doorOn || busy || renewed() || shared!=Program.HasIntegratedChildren || (!shared && updatesOn)) return;
            using(botsStop=new System.Threading.CancellationTokenSource())
            {
                busy=true; botsRun=true; refresh();
                if(!shared) { game.Text="Game server: test with bots"; login.Text="Login server: test with bots"; }
                var show=new Progress<string>(line=>{ if(botsRun && !form.IsDisposed) status.Text=line; });
                string end;
                try
                {
                    bool refused=false;
                    bool good=await Task.Run(()=>Program.RunBots(password,botsStop.Token,show,out refused,withGame,shared));
                    passwordRefused=refused;
                    end=(shared?"Shared login checks":"The test with bots")+(good?" passed.":" found something.")+@" See .worker-state\"+(withGame?"bot-window-result.txt and bot-pictures.":"bot-result.txt.");
                }
                catch(Exception error) { end="The test with bots failed: "+Program.StopDiagnostic(error); }
                finally { password=null; botsRun=false; busy=false; }
                status.Text=end; refresh();
            }
        };
        Action confirmStop=delegate
        {
            var current=botsStop;
            if(current.IsCancellationRequested || MessageBox.Show(form,"Stop the test with bots?",
                "Classic Evolution Server",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            if(!botsRun || current!=botsStop) return;
            current.Cancel(); status.Text="Stopping the test with bots..."; refresh();
        };
        bots.Click+=async delegate
        {
            if(botsRun) { confirmStop(); return; }
            await test(false);
        };
        botGame.Click+=async delegate { await test(true); };
        start.Click+=async delegate { await run(false); };
        restart.Click+=async delegate { await run(true); };
        stop.Click+=async delegate
        {
            if(busy || !Program.HasIntegratedChildren) return;
            busy=true; refresh();
            game.Text="Game server: please wait"; login.Text="Login server: please wait";
            try { await stopPair(); }
            finally { busy=false; refresh(); }
        };
        open.Click+=delegate
        {
            try
            {
                string notepad=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"notepad.exe");
                using(Process.Start(new ProcessStartInfo(notepad,"\""+Program.LogFile+"\"") { UseShellExecute=false })) { }
            }
            catch(Exception error) { status.Text="The log did not open: "+error.Message; }
        };
        form.FormClosing+=async delegate(object sender,FormClosingEventArgs e)
        {
            if(!busy && !Program.HasIntegratedChildren) return;
            e.Cancel=true;
            if(botsRun) { confirmStop(); return; }
            if(askStop!=null) { leaving=true; askStop.Cancel(); return; }
            if(busy) return;
            busy=true; refresh();
            bool stopped;
            try { stopped=await stopPair(); }
            finally { busy=false; refresh(); }
            if(stopped) form.BeginInvoke(new Action(form.Close));
        };
        var notice=new Label { Left=12,Top=form.ClientSize.Height,AutoSize=true };
        form.Controls.Add(notice);
        // BOT11: what did not work while the owner plays.
        var seen=new Label { Left=12,Top=form.ClientSize.Height+22,AutoSize=true };
        form.Controls.Add(seen);
        form.Height+=47;
        string work=Path.GetFullPath(Path.Combine(Application.StartupPath,@"..\..\.worker-state"));
        PlayWatch watch=null;
        var timer=new Timer { Interval=1000 };
        timer.Tick+=delegate {
            notice.Text=File.Exists(Path.Combine(Application.StartupPath,@"..\..\.worker-state\release.txt"))
                ?"A newer version is ready. Close this program, wait a minute and open it again.":"";
            try
            {
                if(watch==null && Directory.Exists(work)) watch=new PlayWatch(Program.LogFile,work);
                if(watch!=null)
                {
                    watch.Look();
                    seen.Text=watch.News==0?"":"Noticed while you play: "+watch.News+(watch.News==1?" new thing.":" new things.")+@" See .worker-state\play-findings.txt.";
                }
            }
            catch(IOException) { /* being written; again in a second */ }
            catch(UnauthorizedAccessException) { }
            refresh();
        };
        form.Disposed+=delegate { timer.Dispose(); };
        refresh();
        timer.Start();
        return form;
    }

    // Updates for the players. Off until the owner switches them on, and off again when this window closes. This does not
    // change the firewall; when Windows itself asks about it, the owner decides.
    static void AddUpdates(Form form)
    {
        const string help="Updates are off. Review itemtype.dat (gate stacks) and Control.Ani (shop buttons) in the update folder, then press Make update.";
        var text=new Label { Text=help,Location=new Point(24,488),Size=new Size(592,48) };
        var folder=new Button { Text="Open update folder",Location=new Point(24,542),Size=new Size(140,34) };
        var make=new Button { Text="Make update",Location=new Point(174,542),Size=new Size(140,34) };
        var give=new Button { Text="Give out updates",Location=new Point(324,542),Size=new Size(140,34) };
        form.Controls.AddRange(new Control[]{text,folder,make,give});
        UpdateServer running=null;
        bool busy=false;
        Action refresh=delegate
        {
            updatesOn=busy || running!=null;
            make.Enabled=!busy;
            give.Enabled=!busy && (running!=null || !botsRun && File.Exists(UpdateServer.ListFile(UpdateServer.Folder)));
            give.Text=running!=null?"Stop updates":"Give out updates";
        };
        Action<string,Exception> failed=(what,error)=>
        {
            text.Text=what+": "+error.Message;
            try { Program.Log("UPDATES_FAIL "+Program.StopDiagnostic(error)); } catch(IOException) { }
        };
        Action stop=delegate { if(running==null) return; running.Dispose(); running=null; Program.Log("UPDATES_OFF"); };
        Func<Task> begin=async delegate
        {
            string publicKey=await Task.Run(()=>
            {
                byte[] key=UpdateKey.Open(UpdateServer.Folder);
                try { return UpdateKey.Public(key); } finally { Array.Clear(key,0,key.Length); }
            });
            if(form.IsDisposed) return;
            // The private address, where the launcher asks for the game server too.
            running=new UpdateServer(UpdateServer.Folder,System.Net.IPAddress.Parse(PrivateEndpoint.Resolve(OriginalClientPin.PrivateAddress)),UpdateList.Port,publicKey);
            Program.Log("UPDATES_ON version="+running.Version);
        };
        folder.Click+=delegate
        {
            try
            {
                string path=UpdateServer.Source(UpdateServer.Folder);
                UpdateServer.StageCityGates(UpdateServer.Folder,AppDomain.CurrentDomain.BaseDirectory);
                string explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                using(Process.Start(new ProcessStartInfo(explorer,"\""+path+"\"") { UseShellExecute=false })) { }
            }
            catch(Exception error) { failed("The folder did not open",error); }
        };
        make.Click+=async delegate
        {
            if(busy) return;
            busy=true; refresh(); text.Text="Copying and signing the files...";
            try
            {
                long version=await Task.Run(()=>
                {
                    UpdateServer.StageCityGates(UpdateServer.Folder,AppDomain.CurrentDomain.BaseDirectory);
                    byte[] key=UpdateKey.Open(UpdateServer.Folder);
                    try { return UpdateServer.Make(UpdateServer.Folder,key); } finally { Array.Clear(key,0,key.Length); }
                });
                if(form.IsDisposed) return;
                if(version!=0 && running!=null) { stop(); await begin(); }
                if(!form.IsDisposed) text.Text=version==0?"Nothing is new in the update folder.":"Update "+version+" is ready."+(running==null?" Press Give out updates.":" Players get it now.");
            }
            catch(Exception error) { if(!form.IsDisposed) failed("No update was made",error); }
            finally { busy=false; if(!form.IsDisposed) refresh(); }
        };
        give.Click+=async delegate
        {
            if(busy || botsRun) return;
            busy=true; refresh();
            try
            {
                if(running!=null) { stop(); text.Text=help; }
                else { await begin(); if(running!=null) text.Text="Players get update "+running.Version+"."; }
            }
            catch(Exception error) { if(!form.IsDisposed) failed("Updates are not given out",error); }
            finally { busy=false; if(!form.IsDisposed) refresh(); }
        };
        var timer=new Timer { Interval=1000 };
        timer.Tick+=delegate { if(!busy && running!=null) text.Text="Players get update "+running.Version+". Files given out: "+running.Given+"."; refresh(); };
        form.Disposed+=delegate { timer.Dispose(); if(running!=null) running.Dispose(); };
        refresh();
        timer.Start();
    }

    // Players on other PCs. Closed until the owner opens it, and closed again when this window closes. It may stay open over a
    // restart of the servers: a player then hears that the game server does not answer. The firewall and the router are the owner's.
    static void AddDoor(Form form)
    {
        const string help="Players on other PCs cannot come in. Choose the address of this PC where they come in, then press Let players in.";
        var text=new Label { Text=help,Location=new Point(24,588),Size=new Size(592,48) };
        var box=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(24,648),Size=new Size(290,24) };
        var button=new Button { Text="Let players in",Location=new Point(324,642),Size=new Size(140,34) };
        form.Controls.AddRange(new Control[]{text,box,button});
        Passage door=null;
        string place=null;
        Action fill=delegate
        {
            string chosen=box.SelectedItem as string;
            box.Items.Clear();
            try { box.Items.AddRange(ServerDoor.Addresses().ToArray()); }
            catch(System.Net.NetworkInformation.NetworkInformationException error) { text.Text="Windows did not name the addresses: "+error.Message; }
            box.SelectedIndex=box.Items.Count==0?-1:Math.Max(0,chosen==null?0:box.Items.IndexOf(chosen));
        };
        Action refresh=delegate { doorOn=door!=null; box.Enabled=door==null; button.Enabled=door!=null || !botsRun && box.SelectedIndex>=0; button.Text=door!=null?"Close the door":"Let players in"; };
        Action show=delegate { text.Text="Players come in at "+place+", port "+door.Port+". Connections now: "+door.Count+
            ". From the internet only when your router and firewall let this port in; this program does not change them."; };
        box.DropDown+=delegate { fill(); refresh(); };
        button.Click+=delegate
        {
            if(botsRun) return;
            try
            {
                if(door!=null) { door.Dispose(); door=null; text.Text=help; Program.Log("DOOR_CLOSED"); }
                else
                {
                    place=((string)box.SelectedItem).Split(' ')[0];
                    // Inside, everything answers at the private address: Login, Game and the updates.
                    door=ServerDoor.Open(System.Net.IPAddress.Parse(place),Passage.DoorPort,System.Net.IPAddress.Parse(OriginalClientPin.PrivateAddress),ServerDoor.Ports);
                    show(); Program.Log("DOOR_OPEN port="+Passage.DoorPort);
                }
            }
            catch(System.Net.Sockets.SocketException error) { text.Text="Players cannot come in at this address: "+error.Message; }
            catch(IOException) { /* only the log */ }
            refresh();
        };
        var timer=new Timer { Interval=1000 };
        timer.Tick+=delegate { if(door!=null) show(); refresh(); };
        form.Disposed+=delegate { timer.Dispose(); if(door!=null) door.Dispose(); };
        fill(); refresh();
        timer.Start();
    }

    // The end of the log. The servers write it at the same time, so it is opened for sharing.
    static void ShowLog(TextBox box,ref long shown)
    {
        try
        {
            if(!File.Exists(Program.LogFile)) return;
            using(var file=new FileStream(Program.LogFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            {
                long length=file.Length;
                if(length==shown) return;
                var bytes=new byte[(int)Math.Min(length,32768)];
                file.Seek(-bytes.Length,SeekOrigin.End);
                int count=0,read;
                while(count<bytes.Length && (read=file.Read(bytes,count,bytes.Length-count))>0) count+=read;
                string text=Encoding.UTF8.GetString(bytes,0,count);
                if(length>bytes.Length) text=text.Substring(text.IndexOf('\n')+1); // the first line is cut
                box.Clear();
                box.AppendText(text);
                shown=length;
            }
        }
        catch(IOException) { /* being written; again in a second */ }
        catch(UnauthorizedAccessException) { }
    }
}

// BOT11: reads what the servers write into the log while the owner plays, and puts the same things together that did not work.
// It stands in this file because the build knows every source by name. It only reads the log and writes two files in .worker-state.
internal sealed class PlayWatch
{
    sealed class Finding { internal string What,Place; internal int Count; internal DateTime First,Last; }

    // Refusals that are right. They are not findings.
    static readonly Regex[] Right=new[]
    {
        @"^(skill_refused|item Drop) .*map=1036\b", // the Market: no fight, nothing falls
        @"skill_refused .*\b(distance=|chance\b)", // too far; luck
        @"\b(not|n't) have enough\b|\bnot enough\b|\btoo far\b", // silver, CPs, stamina, mana, way
        @"\bnot ready\b|\bready again in\b|charge interrupted",
        @"needs VIP level|\bin jail\b|\bin an event\b|^vip .*Ghosts cannot|Finish your trade|Close your booth|No eligible worn items|cannot be used on this map|invitation of your team is over",
        @"skill_refused .*(Put a .* in your|in this form|You cannot attack this target)",
        @"SocketException|ObjectDisposedException", // a closed connection
    }.Select(x=>new Regex(x,RegexOptions.CultureInvariant)).ToArray();

    static readonly Regex Line=new Regex(@"^(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)\S*Z (?:(Game|Login): )?(.*)$",RegexOptions.CultureInvariant);
    static readonly Regex Kept=new Regex(@"^(\d+) x \| ([^|]+) \| ([^|]*) \| (\S+ \S+) \| (\S+ \S+)$",RegexOptions.CultureInvariant);
    const string Time="yyyy-MM-dd HH:mm:ss";
    readonly string log,findings,units;
    readonly Dictionary<string,Finding> all=new Dictionary<string,Finding>(StringComparer.Ordinal);
    readonly List<string> waiting=new List<string>(); // not in units.txt yet
    long place;
    bool bots,changed;

    internal int News { get; private set; }

    // Starts at the end of the log: what was before is not of this evening. What play-findings.txt has already is not new again.
    internal PlayWatch(string log,string state)
    {
        this.log=log; findings=Path.Combine(state,"play-findings.txt"); units=Path.Combine(state,"units.txt");
        if(File.Exists(log)) place=new FileInfo(log).Length;
        if(!File.Exists(findings)) return;
        foreach(string line in File.ReadAllLines(findings,Encoding.UTF8))
        {
            var m=Kept.Match(line); int count; DateTime first,last;
            if(m.Success && int.TryParse(m.Groups[1].Value,out count) && When(m.Groups[4].Value,out first) && When(m.Groups[5].Value,out last))
                all[m.Groups[2].Value]=new Finding { What=m.Groups[2].Value,Place=m.Groups[3].Value,Count=count,First=first,Last=last };
        }
    }

    static bool When(string text,out DateTime time)
    { return DateTime.TryParseExact(text,Time,CultureInfo.InvariantCulture,DateTimeStyles.None,out time); }

    // Once in a second, from the window.
    internal void Look()
    {
        foreach(string line in Fresh()) Read(line);
        if(changed) { Save(); changed=false; }
        if(waiting.Count!=0) Hand();
    }

    // The new whole lines of the log; a line that is still being written waits for the next time.
    IEnumerable<string> Fresh()
    {
        if(!File.Exists(log)) return new string[0];
        using(var file=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        {
            if(file.Length<place) place=0; // a new log
            var bytes=new byte[(int)Math.Min(file.Length-place,1<<20)];
            file.Seek(place,SeekOrigin.Begin);
            int count=0,read;
            while(count<bytes.Length && (read=file.Read(bytes,count,bytes.Length-count))>0) count+=read;
            int end=count==0?-1:Array.LastIndexOf(bytes,(byte)'\n',count-1);
            if(end<0) { if(count==1<<20) place+=count; return new string[0]; }
            place+=end+1;
            return Encoding.UTF8.GetString(bytes,0,end).Split('\n').Select(x=>x.TrimEnd('\r')).ToArray();
        }
    }

    void Read(string line)
    {
        var m=Line.Match(line);
        if(!m.Success) return;
        string text=m.Groups[3].Value;
        // Servers that were started for the bots alone: all of it is theirs. On the running server their lines say player=bot.
        if(text.StartsWith("BOT_TEST",StringComparison.Ordinal)) { bots=text.StartsWith("BOT_TEST_ON",StringComparison.Ordinal); return; }
        if(bots || text.Contains(" player=bot ") || Regex.IsMatch(text,@"\bTestBot[12]\b")) return;
        string what=What(m.Groups[2].Value,text);
        if(what==null) return;
        DateTime time=DateTime.SpecifyKind(DateTime.ParseExact(m.Groups[1].Value,"yyyy-MM-ddTHH:mm:ss",CultureInfo.InvariantCulture),DateTimeKind.Utc).ToLocalTime();
        var at=Regex.Match(text,@" map=(\d+) at=(\d+,\d+)$");
        string where=at.Success?"map "+at.Groups[1].Value+" at "+at.Groups[2].Value:"";
        var kind=Regex.Match(text,@"^PLAY item action=\w+ id=\d+ type=([1-9]\d*) ");
        if(kind.Success) where="type "+kind.Groups[1].Value+", "+where;
        Finding found;
        if(!all.TryGetValue(what,out found))
        {
            all.Add(what,found=new Finding { What=what,First=time });
            waiting.Add(what); News++;
        }
        found.Count++; found.Last=time; changed=true;
        if(where!="" || found.Place==null) found.Place=where;
    }

    // The name under which the same things come together, or nothing. Numbers that differ each time are left out. The line may hold
    // what a player typed or is called, and agents read units.txt: so only short, plain words of the server go on.
    internal static string What(string server,string text)
    {
        Match m;
        if((m=Regex.Match(text,@"^LOGIN_TRACE .*phase=unhandled_frame a=(\d+) b=(\d+)")).Success)
            return "login message "+m.Groups[1].Value+" ("+m.Groups[2].Value+" bytes) without an answer";
        if((m=Regex.Match(text,@"(?:^|\] Game Server: )Unknown (interaction|broadcast|gem action) [Tt]ype: (\w+)$")).Success)
            return "unknown "+m.Groups[1].Value+" "+m.Groups[2].Value;
        if((m=Regex.Match(text,@"unknown 1009 subtype: (\w+)$")).Success) return "unknown item request "+m.Groups[1].Value;
        if((m=Regex.Match(text,@"^INVENTORY_TRANSACTION_FAIL method=(\w+) type=(\w+) at=(\w+)")).Success)
            return "refused transaction "+m.Groups[1].Value+", "+m.Groups[2].Value+" at "+m.Groups[3].Value;
        if(!text.StartsWith("PLAY ",StringComparison.Ordinal))
        {
            m=Regex.Match(text,@"\b(?:[A-Z]\w*\.)*([A-Z]\w*Exception)\b");
            return m.Success && (server=="Game" || server=="Login") && !IsRight(text)?"exception "+m.Groups[1].Value+" in "+server:null;
        }
        text=text.Substring(5);
        if((m=Regex.Match(text,@"^unknown type=(\d+) size=(\d+)")).Success) return "message "+m.Groups[1].Value+" ("+m.Groups[2].Value+" bytes) without an answer";
        if((m=Regex.Match(text,@"^sent_back (\w+)")).Success) return "sent back "+m.Groups[1].Value;
        if(!Regex.IsMatch(text,@"\bNOTHING_CHANGED\b|\brefused\b|^skill_refused\b") || IsRight(text)) return null;
        if((m=Regex.Match(text,@"^command (/[a-z]{1,20}) .*\brefused\b")).Success) return "command "+m.Groups[1].Value+" refused";
        if(text.StartsWith("command ",StringComparison.Ordinal)) return "another command refused"; // typed words stay out
        if((m=Regex.Match(text,@"^item action=(\w+) id=\d+(?: type=(\d+))?.*NOTHING_CHANGED")).Success)
            // The log does not say whether the silver was enough, so buying is one thing and not one for each item.
            return "item "+m.Groups[1].Value+(m.Groups[1].Value=="Buy" || m.Groups[2].Value.TrimStart('0')==""?"":" of types "+m.Groups[2].Value.Substring(0,Math.Max(1,m.Groups[2].Value.Length-3))+"###")+" changed nothing";
        if((m=Regex.Match(text,@"^skill_refused(?: id=(\d+))?(?: reason=(.*?))?(?: player=\w+)? map=")).Success)
            return "skill "+m.Groups[1].Value+" refused"+(m.Groups[2].Value==""?"":": "+Plain(m.Groups[2].Value));
        bool same=Regex.IsMatch(text,@"\bNOTHING_CHANGED\b");
        text=Regex.Replace(Regex.Replace(text,@"( player=\w+)? map=\d+ at=\d+,\d+$",""),@" (money|cp|bag|size|free|life|mana|item|materials|add|id|data)=\S*| frame=.*$","");
        return Plain(text.Replace("NOTHING_CHANGED",""))+(same?" changed nothing":"");
    }
    static bool IsRight(string text)
    {
        if(text.StartsWith("PLAY ",StringComparison.Ordinal)) text=text.Substring(5);
        text=Regex.Replace(text,@"^item action=(\w+)","item $1");
        return Right.Any(x=>x.IsMatch(text));
    }
    static string Plain(string text)
    {
        text=Regex.Replace(Regex.Replace(text,@"\d+","#"),@"[^A-Za-z#_=/,.:() '-]+"," ");
        text=Regex.Replace(text,@"\s+"," ").Trim();
        return text.Length>110?text.Substring(0,110):text;
    }

    void Save()
    {
        var lines=new List<string> { "What did not work while the owner played: how often | what | last place | first time | last time" };
        lines.AddRange(all.Values.OrderByDescending(x=>x.Last).Select(x=>x.Count+" x | "+x.What+" | "+x.Place+" | "+x.First.ToString(Time,CultureInfo.InvariantCulture)+" | "+x.Last.ToString(Time,CultureInfo.InvariantCulture)));
        string next=findings+".new";
        File.WriteAllLines(next,lines,new UTF8Encoding(false));
        if(File.Exists(findings)) File.Replace(next,findings,null); else File.Move(next,findings);
    }

    // One line for each new thing at the end of units.txt, never twice. Without that file there is no Relay here, and nothing is written.
    void Hand()
    {
        if(!File.Exists(units)) { waiting.Clear(); return; }
        using(var file=new FileStream(units,FileMode.Open,FileAccess.ReadWrite,FileShare.Read))
        {
            string there=new StreamReader(file,Encoding.UTF8).ReadToEnd();
            var add=new StringBuilder(there.Length==0 || there.EndsWith("\n",StringComparison.Ordinal)?"":"\r\n");
            foreach(string what in waiting)
                if(there.IndexOf("SEEN: "+what+". ",StringComparison.Ordinal)<0)
                    add.Append("SEEN: "+what+". Find out why and put it right, or name it in the list of right refusals in ServerWindow.cs (PlayWatch). How often and where: .worker-state\\play-findings.txt [seen while the owner played]\r\n");
            var bytes=new UTF8Encoding(false).GetBytes(add.ToString());
            file.Seek(0,SeekOrigin.End); file.Write(bytes,0,bytes.Length);
        }
        waiting.Clear();
    }
}
