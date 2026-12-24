using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// BOT8: ClassicEvolution.BotWindow.exe, only beside the server program and never in the package for players. It is built from the
// sources of the launcher, so the real client starts through StartClient with all its checks. Only messages posted to the windows of
// that one game are used, no real mouse or keyboard, and only these windows are pictured (PrintWindow), never the desktop.
internal static class BotWindow
{
    static int Main(string[] args) { return Launcher.BotMain(args); }
}

// The launcher has the public key of the updates in its build. This program gets it from the server program, which owns the key.
internal static class UpdatePin { internal static string PublicKey; }

internal static partial class Launcher
{
    // One window or control of the game. Its text is never read, so no name and no password can come into a result.
    sealed class BotPane
    {
        public IntPtr Handle, Root;
        public string Class="";
        public int Id, Style;
        public bool Shown, Enabled;
        public Rectangle Place; // on the screen
        public bool Top { get { return Handle==Root; } }
        public bool Field { get { return Shown && Enabled && Class.Equals("Edit",StringComparison.OrdinalIgnoreCase) && (Style&0x800)==0; } } // ES_READONLY
        public bool Secret { get { return Field && (Style&0x20)!=0; } } // ES_PASSWORD
        public override string ToString()
        {
            return (Top?"window ":"  part ")+Class+" id="+Id+" style=0x"+Style.ToString("X8")+(Shown?" shown":" hidden")+(Enabled?"":" off")+
                " "+Place.X+","+Place.Y+" "+Place.Width+"x"+Place.Height;
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct BotRect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr window,WindowVisitor visit,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(IntPtr window,StringBuilder name,int size);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr window);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window,int index);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out BotRect place);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out BotRect place);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr canvas,uint flags);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr window,uint message,IntPtr a,IntPtr b,uint flags,uint wait,out IntPtr result);

    static BotPane BotLook(IntPtr window,IntPtr root)
    {
        var name=new StringBuilder(256); GetClassNameW(window,name,name.Capacity);
        BotRect r; GetWindowRect(window,out r);
        return new BotPane { Handle=window,Root=root,Class=name.ToString(),Id=window==root?0:GetDlgCtrlID(window),Style=GetWindowLongW(window,-16),
            Shown=IsWindowVisible(window),Enabled=IsWindowEnabled(window),Place=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom) };
    }
    static List<BotPane> BotPanes(Process game)
    {
        var found=new List<BotPane>();
        game.Refresh();
        Require(!game.HasExited,"The game has ended.");
        int pid=game.Id;
        EnumWindows((top,data)=>{
            int owner; GetWindowThreadProcessId(top,out owner);
            if(owner!=pid) return true;
            found.Add(BotLook(top,top));
            EnumChildWindows(top,(part,more)=>{ found.Add(BotLook(part,top)); return true; },IntPtr.Zero);
            return true;
        },IntPtr.Zero);
        return found;
    }

    // The login page: the only password field and the only other field of the same window. Null while there is none; two are never guessed.
    static BotPane[] BotLoginFields(List<BotPane> panes)
    {
        var secret=panes.Where(x=>x.Secret).ToList();
        if(secret.Count==0) return null;
        Require(secret.Count==1,"There are "+secret.Count+" password fields.");
        var name=panes.Where(x=>x.Field && !x.Secret && x.Root==secret[0].Root).ToList();
        Require(name.Count==1,"There are "+name.Count+" fields for the name beside the password.");
        return new[]{name[0],secret[0]};
    }
    // The largest window that is shown: the game itself, or what it shows in its place.
    static BotPane BotFront(List<BotPane> panes)
    {
        var front=panes.Where(x=>x.Top && x.Shown && x.Place.Width>0 && x.Place.Height>0).OrderByDescending(x=>(long)x.Place.Width*x.Place.Height).FirstOrDefault();
        Require(front!=null,"The game shows no window.");
        return front;
    }
    // Where chat is typed: the only field of that window, or the window itself when it has none of its own.
    static BotPane BotChat(List<BotPane> panes)
    {
        var front=BotFront(panes);
        var fields=panes.Where(x=>x.Field && !x.Secret && x.Root==front.Root).ToList();
        Require(fields.Count<=1,"There are "+fields.Count+" fields to type in.");
        return fields.Count==1?fields[0]:front;
    }
    static int BotPoint(int x,int y,int width,int height)
    {
        Require(x>=0 && y>=0 && x<width && y<height && x<=short.MaxValue && y<=short.MaxValue,"The point is outside the window.");
        return x|(y<<16);
    }
    // "640 360" in pixels, or "60% 50%" of the inside of the window, whatever its size is.
    static int BotClickPoint(string text,int width,int height)
    {
        var place=text.Split(' ');
        Require(place.Length==2,"A click needs two numbers.");
        Func<string,int,int> read=(one,size)=>one.EndsWith("%",StringComparison.Ordinal)?size*Int32.Parse(one.Substring(0,one.Length-1))/100:Int32.Parse(one);
        return BotPoint(read(place[0],width),read(place[1],height),width,height);
    }
    static bool BotEmptyPicture(Bitmap picture)
    {
        int first=picture.GetPixel(0,0).ToArgb();
        for(int y=0;y<picture.Height;y+=Math.Max(1,picture.Height/60))
            for(int x=0;x<picture.Width;x+=Math.Max(1,picture.Width/60))
                if(picture.GetPixel(x,y).ToArgb()!=first) return false;
        return true;
    }

    static void BotPost(BotPane pane,uint message,int a,int b)
    {
        if(!PostMessage(pane.Handle,message,new IntPtr(a),new IntPtr(b))) throw new InvalidDataException("Windows did not deliver a message to the game.");
    }
    static void BotEnter(BotPane pane) // the Enter key, scan code 0x1C
    {
        BotPost(pane,0x100,13,0x001C0001); BotPost(pane,0x101,13,unchecked((int)0xC01C0001));
    }
    static void BotType(BotPane pane,string text,string what)
    {
        if(pane.Field) BotPost(pane,0xB1,0,-1); // EM_SETSEL: what the client remembered is replaced
        foreach(char c in text) BotPost(pane,0x102,c,1); // WM_CHAR
        if(!pane.Field) return; // nothing to look at; the server has to show what came
        int seen=-1;
        for(int i=0;i<30;i++)
        {
            IntPtr length;
            // WM_GETTEXTLENGTH: only how many letters arrived.
            if(SendMessageTimeoutW(pane.Handle,0xE,IntPtr.Zero,IntPtr.Zero,2,1000,out length)!=IntPtr.Zero) seen=length.ToInt32();
            if(seen==text.Length) return;
            Thread.Sleep(100);
        }
        throw new InvalidDataException("The client did not take the "+what+": "+seen+" of "+text.Length+" letters.");
    }

    static string BotPicture(Process game,string folder,string name)
    {
        Require(name.Length!=0 && name.All(c=>c>='a'&&c<='z'||c>='0'&&c<='9'||c=='-'),"Invalid name of a picture.");
        var front=BotFront(BotPanes(game));
        BotRect r;
        Require(GetClientRect(front.Handle,out r) && r.Right>0 && r.Bottom>0,"The window has no picture.");
        using(var picture=new Bitmap(r.Right,r.Bottom,PixelFormat.Format24bppRgb))
        {
            bool good;
            using(var canvas=Graphics.FromImage(picture))
            {
                IntPtr handle=canvas.GetHdc();
                try { good=PrintWindow(front.Handle,handle,3); } // PW_CLIENTONLY and PW_RENDERFULLCONTENT
                finally { canvas.ReleaseHdc(handle); }
            }
            Require(good,"Windows gave no picture of the game.");
            Require(!BotEmptyPicture(picture),"The picture of the game is empty.");
            picture.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        }
        return "PICTURE "+name+".png "+r.Right+"x"+r.Bottom;
    }

    static BotPane[] BotLoginPage(Process game,Func<bool> stop)
    {
        BotPane[] fields=null;
        var wait=Stopwatch.StartNew();
        while(fields==null)
        {
            Require(!stop(),"Stopped.");
            Require(wait.ElapsedMilliseconds<60000,"The client shows no page with a password field.");
            fields=BotLoginFields(BotPanes(game));
            if(fields==null) Thread.Sleep(500);
        }
        return fields;
    }

    static string BotPassword(Process game,string password,Func<bool> stop)
    {
        var fields=BotLoginPage(game,stop);
        BotType(fields[1],password,"password");
        BotEnter(fields[1]);
        // The page is left when its password field stays away.
        int away=0;
        var wait=Stopwatch.StartNew();
        while(away<6)
        {
            Require(!stop(),"Stopped.");
            Require(wait.ElapsedMilliseconds<60000,"The client stays on the login page.");
            Thread.Sleep(500);
            away=BotPanes(game).Any(x=>x.Secret)?0:away+1;
        }
        return "The login page is left.";
    }

    static string BotClose()
    {
        // Only the game of this run. One that was open before is in the list of the folder too, and stays as it is.
        if(StartedHere.Count==0) return "This run started no game.";
        string program=Path.Combine(NewGenerationDirectory(),OriginalClientPin.EntryFile);
        bool asked=true;
        foreach(var client in StartedHere)
        {
            if(CloseClient(client,program,false) || CloseClient(client,program,false)) continue;
            asked=false;
            Require(CloseClient(client,program,true),"The game is still running.");
        }
        return asked?"CLOSED":"FAILED close: the game did not close by itself and was ended.";
    }

    static string BotDo(Process game,string folder,string account,string password,string line,Func<bool> stop)
    {
        var part=line.Split(new[]{' '},2);
        string rest=part.Length==2?part[1]:"";
        switch(part[0])
        {
            case "windows": return String.Join("\n",BotPanes(game).Select(x=>x.ToString()));
            case "name": BotType(BotLoginPage(game,stop)[0],account,"name"); return "TYPED the name";
            case "password": return BotPassword(game,password,stop); // the one from the standard input, never from this line
            case "picture": return BotPicture(game,folder,rest);
            case "wait":
                var clock=Stopwatch.StartNew(); int time=Int32.Parse(rest);
                while(clock.ElapsedMilliseconds<time && !stop()) Thread.Sleep(100);
                Require(!stop(),"Stopped.");
                BotPanes(game); // still there
                return "WAITED";
            case "say":
                Require(rest.Length!=0 && rest.Length<=100 && rest.All(c=>c>=32&&c<127),"Invalid words.");
                var chat=BotChat(BotPanes(game));
                BotType(chat,rest,"words"); BotEnter(chat);
                return "TYPED in "+chat;
            case "click":
                var front=BotFront(BotPanes(game));
                BotRect r; Require(GetClientRect(front.Handle,out r),"The window has no inside.");
                int point=BotClickPoint(rest,r.Right,r.Bottom);
                BotPost(front,0x200,0,point); BotPost(front,0x201,1,point); BotPost(front,0x202,0,point); // move, left button down and up
                return "CLICKED "+(point&0xFFFF)+","+(point>>16)+" in "+front;
            default: return "UNKNOWN "+part[0];
        }
    }

    // --play account folder: the first lines of the standard input are the public key of the updates and the password, then one action in
    // each line. The end of the input closes the game of this run too.
    internal static int BotMain(string[] args)
    {
        try
        {
            if(args.Length==1 && args[0]=="--check") { BotWindowCheck(); Console.WriteLine("BOT8_OFFLINE_PASS"); return 0; }
            if(args.Length!=3 || args[0]!="--play") return 2;
            string account=args[1],folder=Path.GetFullPath(args[2]);
            Require(account=="testbot1" && Directory.Exists(folder),"Only for the test player.");
            var lines=new BlockingCollection<string>();
            var reader=new Thread(()=>{ try { string x; while((x=Console.ReadLine())!=null) lines.Add(x); } finally { lines.CompleteAdding(); } }) { IsBackground=true };
            reader.Start();
            UpdatePin.PublicKey=lines.Take().TrimStart('\uFEFF').Trim();
            string password=lines.Take().Trim();
            Require(password.Length!=0,"No password.");
            Func<bool> stop=()=>lines.IsAddingCompleted;
            int code=0;
            try
            {
                // The game goes only to the servers of this test, which listen on this one address of this PC.
                Require(Passage.IsAddressOfThisPc(OriginalClientPin.EndpointAddress),"The address for the game is not set on this PC.");
                Require(FindRoad()==null,"server-address.txt leads to another PC. This test plays only on this one.");
                GameHost=OriginalClientPin.EndpointAddress;
                Require(RunningClients(Root).Count==0,"A game of the last test is still open.");
                string screen=ScreenModeFile(); ReadScreenMode(screen);
                Require(GetPrivateProfileIntW("ScreenMode","FullScrType",1,screen)!=0,"The game is set to full screen. Choose a window in the launcher for this test.");
                using(var game=StartClient("windowed"))
                {
                    Console.WriteLine("STARTED"); Console.WriteLine(".");
                    foreach(string line in lines.GetConsumingEnumerable())
                    {
                        if(line.Trim()=="close") break;
                        try { Console.WriteLine(BotDo(game,folder,account,password,line.Trim(),stop)); }
                        catch(Exception error)
                        {
                            Console.WriteLine("FAILED "+line+": "+error.Message);
                            try { Console.WriteLine(BotDo(game,folder,account,password,"windows",stop)); } catch(Exception) { /* the game has ended */ }
                        }
                        Console.WriteLine(".");
                    }
                }
            }
            catch(Exception error) { Console.WriteLine("FAILED start: "+error.Message); code=1; }
            finally
            {
                try { Console.WriteLine(BotClose()); }
                catch(Exception error) { Console.WriteLine("FAILED close: "+error.Message); code=1; }
            }
            return code;
        }
        catch(Exception error) { Console.WriteLine("FAILED "+error.GetType().Name+": "+error.Message); return 1; }
    }

    static bool BotRefuses(Action work) { try { work(); } catch(InvalidDataException) { return true; } return false; }

    // Without a game: which fields are used, where a click goes and when a picture is empty.
    static void BotWindowCheck()
    {
        Require(BotClose()=="This run started no game.","a game that this run did not start");
        IntPtr a=new IntPtr(1),b=new IntPtr(2);
        Func<int,IntPtr,string,int,bool,BotPane> make=(handle,root,kind,style,shown)=>new BotPane { Handle=new IntPtr(handle),Root=root,Class=kind,Style=style,Shown=shown,Enabled=true,
            Place=new Rectangle(0,0,handle==1?1024:300,handle==1?768:200) };
        var game=make(1,a,"Afx",0,true); var page=make(2,b,"#32770",0,true);
        var name=make(3,b,"Edit",0,true); var secret=make(4,b,"Edit",0x20,true); var chat=make(5,a,"Edit",0,true);
        var fields=BotLoginFields(new List<BotPane>{game,page,chat,name,secret});
        Require(fields!=null && fields[0]==name && fields[1]==secret,"login fields");
        Require(BotLoginFields(new List<BotPane>{game,page,name,make(4,b,"Edit",0x20,false)})==null,"a hidden password field");
        Require(BotRefuses(()=>BotLoginFields(new List<BotPane>{page,name,secret,make(6,b,"Edit",0,true)})),"two names");
        Require(BotRefuses(()=>BotLoginFields(new List<BotPane>{page,name,secret,make(6,b,"Edit",0x20,true)})),"two passwords");
        Require(BotChat(new List<BotPane>{page,name,game,chat})==chat && BotChat(new List<BotPane>{page,name,game})==game,"chat field");
        Require(BotRefuses(()=>BotChat(new List<BotPane>{game,chat,make(6,a,"Edit",0,true)})),"two chat fields");
        Require(BotPoint(1279,719,1280,720)==0x02CF04FF && BotRefuses(()=>BotPoint(1280,0,1280,720)) && BotRefuses(()=>BotPoint(0,-1,1280,720)),"a click");
        Require(BotClickPoint("60% 50%",1280,720)==BotPoint(768,360,1280,720) && BotClickPoint("5 7",1280,720)==BotPoint(5,7,1280,720) &&
            BotRefuses(()=>BotClickPoint("100% 0%",1280,720)) && BotRefuses(()=>BotClickPoint("5",1280,720)),"a click in parts of the window");
        using(var picture=new Bitmap(120,120))
        {
            Require(BotEmptyPicture(picture),"an empty picture");
            using(var canvas=Graphics.FromImage(picture)) canvas.FillRectangle(Brushes.Red,40,40,40,40);
            Require(!BotEmptyPicture(picture),"a picture");
        }
    }
}
