using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Albetros.Game;
using Albetros.Game.Managers;

namespace Albetros.Core { public static class Extensions { public static byte[] UnsafeClone(this byte[] x) { return (byte[])x.Clone(); } } }
namespace Albetros.Core.Enum { public enum FriendAction { Offline } public enum ChatType { Talk } }
namespace Albetros.Game.Packet {
    public class TalkPacket { public TalkPacket(string a,string b,string c,string d,uint e,Albetros.Core.Enum.ChatType f) {} public static implicit operator byte[](TalkPacket p){return new byte[0];} }
    public static class FriendPacket { public static byte[] Create(Albetros.Core.Enum.FriendAction a,uint id,string n,bool x){return new byte[0];} }
}
namespace Albetros.Game {
    public class Friend { public uint FriendId; }
    public class Map { public uint ID; }
    public class Player {
        public uint UID; public string Name; public Map Map; public bool IsDisconnecting; public int Notes; public bool FailNotes;
        public void SendPatchNotes(){Notes++; if(FailNotes) throw new InvalidOperationException("injected failure");}
        public int GetFriendAmount(){return 0;}
        public Friend GetFriendByIndex(int i){return null;}
        public void Send(byte[] b){}
    }
    public static class Kernel {
        public static Dictionary<uint,Player> Clients=new Dictionary<uint,Player>();
        public static void SendIrcMessage(string channel,string format,params object[] args){}
    }
}
public static class SessionOwnershipProbe {
    static void Assert(bool pass,string name){if(!pass) throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
    public static int Main(){
        var a=new Player{UID=42,Name="first"};var b=new Player{UID=42,Name="second"};
        Assert(UserManager.TryReserve(a)&&UserManager.Owns(a),"initial reservation");
        Assert(UserManager.LoginUser(a)&&UserManager.LoginUser(a)&&a.Notes==1,"idempotent registration");
        Assert(!UserManager.TryReserve(b)&&!UserManager.LoginUser(b)&&!UserManager.Release(b)&&!UserManager.LogoutUser(b)&&UserManager.Owns(a),"duplicate cannot replace or release owner");
        Assert(UserManager.LogoutUser(a)&&UserManager.Release(a),"owner logout");
        Assert(UserManager.TryReserve(b)&&UserManager.LoginUser(b),"fresh reconnect");
        Assert(!UserManager.LogoutUser(a)&&!UserManager.Release(a)&&ReferenceEquals(UserManager.GetUser(42),b)&&UserManager.Owns(b),"late stale cleanup preserves new owner");
        var snapshot=UserManager.Select();Assert(UserManager.LogoutUser(b)&&UserManager.Release(b)&&snapshot.Count()==1&&!UserManager.Select().Any(),"stable registry snapshot");
        var f=new Player{UID=43,FailNotes=true};Assert(UserManager.TryReserve(f),"reserve failing session");
        bool caught=false;try{UserManager.LoginUser(f);}catch(InvalidOperationException){caught=true;}
        Assert(caught&&UserManager.LogoutUser(f)&&UserManager.Release(f)&&UserManager.GetUser(43)==null,"failed init cleanup path (simulated caller)");
        var c=new Player{UID=44};var d=new Player{UID=44};bool r1=false,r2=false;
        var gate=new ManualResetEvent(false);var t1=new Thread(()=>{gate.WaitOne();r1=UserManager.TryReserve(c);});var t2=new Thread(()=>{gate.WaitOne();r2=UserManager.TryReserve(d);});
        t1.Start();t2.Start();gate.Set();t1.Join();t2.Join();Assert(r1!=r2,"concurrent same-account reservation");
        Assert(UserManager.Release(r1?c:d),"concurrent winner releases");
        Assert(!UserManager.TryReserve(new Player{UID=45,IsDisconnecting=true}),"disconnecting session cannot reserve");
        Console.WriteLine("SESSION_OWNERSHIP_MOCK PASS");return 0;
    }
}
