using System;
using System.Text;
using System.Collections.Generic;
enum DialogAction:byte {Text=1,Link,Edit,Pic,ListLine,Popup,Create=100,Answer,TaskId,PatchNotes=112}
static class RequestNpc {
         internal static bool TryDecodeNativeOpen(byte[] frame, out uint uid)
        {
            uid = 0;
            if (frame == null || frame.Length != 28 ||
                BitConverter.ToUInt16(frame, 0) != 20 || BitConverter.ToUInt16(frame, 2) != 2031 ||
                BitConverter.ToUInt32(frame, 12) != 0 || BitConverter.ToUInt16(frame, 16) != 0 ||
                BitConverter.ToUInt16(frame, 18) != 0) return false;
            uid = BitConverter.ToUInt32(frame, 8);
            return uid != 0;
        }



}
static class NpcReply {
         private static bool TryReadDialogStrings(byte[] frame, int offset, out int stringsEnd)
        {
            stringsEnd = 0;
            if (frame == null || frame.Length < offset + 12 || frame.Length > 1024 ||
                BitConverter.ToUInt16(frame, 0) != frame.Length - 8 ||
                BitConverter.ToUInt16(frame, 2) != 2032 || frame[offset] > 1) return false;
            int end = frame.Length - 8, pos = offset + 1;
            if (frame[offset] == 1)
            {
                if (pos >= end) return false;
                int length = frame[pos++];
                if (length > end - pos) return false;
                for (int i = 0; i < length; i++) if (frame[pos + i] == 0) return false;
                pos += length;
            }
            if (end - pos != 3 || frame[pos] != 0 || frame[pos+1] != 0 || frame[pos+2] != 0)
                return false;
            stringsEnd = pos;
            return true;
        }

        internal static bool TryDecodeNativeAnswer(byte[] frame, out byte option, out string input)
        {
            option = 255;
            input = string.Empty;
            int end;
            if (!TryReadDialogStrings(frame, 16, out end) || frame[15] != (byte)DialogAction.Answer)
                return false;
            option = frame[14];
            if (frame[16] == 1) input = Encoding.Default.GetString(frame, 18, frame[17]);
            return true;
        }

        internal static byte[] EncodeNativeDialog(byte[] legacy, uint tick)
        {
            int end;
            if (!TryReadDialogStrings(legacy, 12, out end) || legacy.Length > 1020) return null;
            var action = (DialogAction)legacy[11];
            if (action != DialogAction.Text && action != DialogAction.Link && action != DialogAction.Edit &&
                action != DialogAction.Pic && action != DialogAction.ListLine && action != DialogAction.Popup &&
                action != DialogAction.Create && action != DialogAction.PatchNotes) return null;
            var frame = new byte[legacy.Length + 4];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)(frame.Length - 8)), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(tick), 0, frame, 4, 4);
            Buffer.BlockCopy(legacy, 4, frame, 8, end - 4);
            return frame;
        }



}
class MapStub {
 public Npc Value;
 public object Search(uint id){return Value!=null&&Value.UID==id?Value:null;}
}
class Npc {public uint UID=8;public int X=100,Y=100;public MapStub Map;}
class Player {public int X=100,Y=100;public bool FinishedLogin=true,Alive=true,Owner=true;public MapStub Map;public uint LastNPC;public string NpcInputBox;public PacketHandler Receiver;public bool CanAcceptSessionInput(){return Owner;}}
static class Handler {
 public static int Calls;public static byte LastOption;public static bool Finish=true;
 public static void Npc(Player u,uint uid,byte option){
  Calls++;LastOption=option;u.LastNPC=uid;
  if(option==0){
   u.Receiver.RecordNativeDialogOutput(NpcReply.EncodeNativeDialog(Fixture.Dialog(12,DialogAction.Link,1,"Option"),1));
   if(Finish)u.Receiver.RecordNativeDialogOutput(NpcReply.EncodeNativeDialog(Fixture.Dialog(12,DialogAction.Create,255,null),1));
  }
 }
}
class PacketHandler {
 readonly Player user;public PacketHandler(Player p){user=p;p.Receiver=this;}
 bool NativeRegistered(){return user.Owner;}
 public void Open(byte[] f){HandleNativeNpcOpen(f);}
 public void Answer(byte[] f){HandleNativeNpcAnswer(f);}
         private readonly object nativeNpcGate = new object();
        private readonly HashSet<byte> nativeNpcOptions = new HashSet<byte>();
        private Npc nativeDialogNpc;
        private bool nativeNpcReady;
        private int nativeNpcDispatchThread;

        private bool NativeNpcNearby(Npc npc)
        {
            return npc != null && NativeRegistered() && user.CanAcceptSessionInput() &&
                user.FinishedLogin && user.Alive && user.Map != null &&
                object.ReferenceEquals(npc.Map, user.Map) &&
                object.ReferenceEquals(user.Map.Search(npc.UID), npc) &&
                Math.Abs((long)npc.X - user.X) <= 18 && Math.Abs((long)npc.Y - user.Y) <= 18;
        }

        // Only options emitted successfully by this synchronous NPC invocation
        // are accepted. Other UI task replies retain a separate unqualified path.
        internal void RecordNativeDialogOutput(byte[] frame)
        {
            if (System.Threading.Volatile.Read(ref nativeNpcDispatchThread) !=
                System.Threading.Thread.CurrentThread.ManagedThreadId || nativeDialogNpc == null ||
                frame == null || frame.Length < 28) return;
            var action = (DialogAction)frame[15];
            if ((action == DialogAction.Link || action == DialogAction.Edit) && frame[14] != 255)
                nativeNpcOptions.Add(frame[14]);
            if (action == DialogAction.Create) nativeNpcReady = true;
        }

        private void DispatchNativeNpc(Npc npc, byte option, string input)
        {
            nativeNpcOptions.Clear();
            nativeNpcReady = false;
            nativeDialogNpc = npc;
            user.NpcInputBox = input;
            System.Threading.Volatile.Write(ref nativeNpcDispatchThread,
                System.Threading.Thread.CurrentThread.ManagedThreadId);
            try { Handler.Npc(user, npc.UID, option); }
            finally { System.Threading.Volatile.Write(ref nativeNpcDispatchThread, 0); }
        }

        private void HandleNativeNpcOpen(byte[] frame)
        {
            lock (nativeNpcGate)
            {
                nativeNpcOptions.Clear();
                nativeNpcReady = false;
                nativeDialogNpc = null;
                uint uid;
                if (user.Map == null || !RequestNpc.TryDecodeNativeOpen(frame, out uid)) return;
                var npc = user.Map.Search(uid) as Npc;
                if (!NativeNpcNearby(npc)) return;
                DispatchNativeNpc(npc, 0, string.Empty);
            }
        }

        private void HandleNativeNpcAnswer(byte[] frame)
        {
            lock (nativeNpcGate)
            {
                byte option;
                string input;
                if (!NpcReply.TryDecodeNativeAnswer(frame, out option, out input)) return;
                if (option == 255 || !NativeNpcNearby(nativeDialogNpc) ||
                    user.LastNPC != nativeDialogNpc.UID)
                {
                    nativeNpcOptions.Clear();
                    nativeNpcReady = false;
                    nativeDialogNpc = null;
                    return;
                }
                if (!nativeNpcReady || !nativeNpcOptions.Contains(option)) return;
                DispatchNativeNpc(nativeDialogNpc, option, input);
            }
        }



}
class Fixture {
 static int n;
 static void Check(bool b,string label){if(!b)throw new Exception(label);n++;}
 static void Put(byte[] b,int p,byte[] v){Buffer.BlockCopy(v,0,b,p,v.Length);}
 static byte[] Open(uint uid){var b=new byte[28];Put(b,0,BitConverter.GetBytes((ushort)20));Put(b,2,BitConverter.GetBytes((ushort)2031));Put(b,4,BitConverter.GetBytes(123u));Put(b,8,BitConverter.GetBytes(uid));return b;}
 public static byte[] Dialog(int offset,DialogAction action,byte option,string text){
  var b=new List<byte>(new byte[offset]);b.Add((byte)(text==null?0:1));
  if(text!=null){var s=Encoding.ASCII.GetBytes(text);b.Add((byte)s.Length);b.AddRange(s);}
  b.AddRange(new byte[11]);var f=b.ToArray();Put(f,0,BitConverter.GetBytes((ushort)(f.Length-8)));Put(f,2,BitConverter.GetBytes((ushort)2032));f[offset-2]=option;f[offset-1]=(byte)action;return f;
 }
 static byte[] Mut(byte[] b,int p,byte v){var f=(byte[])b.Clone();f[p]=v;return f;}
 static byte[] Answer(byte o,string s=null){return Dialog(16,DialogAction.Answer,o,s);}
 static void Main(){
  uint uid;byte option;string input;
  Check(RequestNpc.TryDecodeNativeOpen(Open(8),out uid)&&uid==8,"npc uid at +8");
  Check(!RequestNpc.TryDecodeNativeOpen(Open(0),out uid),"zero UID");
  Check(!RequestNpc.TryDecodeNativeOpen(Mut(Open(8),16,3),out uid),"other request type");
  Check(!RequestNpc.TryDecodeNativeOpen(Mut(Open(8),12,1),out uid),"ancillary nonzero");
  Check(!RequestNpc.TryDecodeNativeOpen(new byte[20],out uid),"short");
  Check(NpcReply.TryDecodeNativeAnswer(Answer(1,"abc"),out option,out input)&&option==1&&input=="abc","answer");
  Check(NpcReply.TryDecodeNativeAnswer(Answer(255),out option,out input)&&option==255&&input=="","cancel");
  Check(!NpcReply.TryDecodeNativeAnswer(Mut(Answer(1,"abc"),17,255),out option,out input),"length overflow");
  Check(!NpcReply.TryDecodeNativeAnswer(Mut(Answer(1,"abc"),16,2),out option,out input),"too many strings");
  Check(!NpcReply.TryDecodeNativeAnswer(Mut(Answer(1,"abc"),18,0),out option,out input),"embedded nul");
  Check(!NpcReply.TryDecodeNativeAnswer(Dialog(16,DialogAction.TaskId,1,"abc"),out option,out input),"unqualified task rejected");
  foreach(var a in new[]{DialogAction.Text,DialogAction.Link,DialogAction.Edit,DialogAction.Pic,DialogAction.ListLine,DialogAction.Popup,DialogAction.Create,DialogAction.PatchNotes}){
   var old=Dialog(12,a,17,"text");Put(old,4,BitConverter.GetBytes(12345u));Put(old,8,BitConverter.GetBytes((ushort)20));
   var frame=NpcReply.EncodeNativeDialog(old,55);
   Check(frame!=null&&frame.Length==old.Length+4&&BitConverter.ToUInt16(frame,0)==frame.Length-8&&BitConverter.ToUInt32(frame,4)==55&&BitConverter.ToUInt32(frame,8)==12345&&BitConverter.ToUInt16(frame,12)==20&&frame[14]==17&&frame[15]==(byte)a&&frame[16]==1&&Encoding.ASCII.GetString(frame,18,4)=="text","output "+a);
  }
  Check(NpcReply.EncodeNativeDialog(Dialog(12,DialogAction.Answer,1,"text"),1)==null,"reject wrong output action");
  var map=new MapStub();var npc=new Npc{Map=map};map.Value=npc;var player=new Player{Map=map};var h=new PacketHandler(player);
  h.Answer(Answer(1));Check(Handler.Calls==0,"no session");
  h.Open(Open(999));Check(Handler.Calls==0,"unknown NPC");
  player.X=119;h.Open(Open(8));Check(Handler.Calls==0,"distance");
  player.X=100;player.Alive=false;h.Open(Open(8));Check(Handler.Calls==0,"dead");
  player.Alive=true;player.Owner=false;h.Open(Open(8));Check(Handler.Calls==0,"stale");
  player.Owner=true;Handler.Finish=false;h.Open(Open(8));h.Answer(Answer(1));Check(Handler.Calls==1,"incomplete dialog");
  Handler.Finish=true;h.Open(Open(8));Check(Handler.Calls==2&&Handler.LastOption==0,"valid open");
  h.Answer(Answer(99));Check(Handler.Calls==2,"unoffered");
  h.Answer(Answer(1,"ok"));Check(Handler.Calls==3&&Handler.LastOption==1&&player.NpcInputBox=="ok","valid offered option");
  h.Answer(Answer(1));Check(Handler.Calls==3,"replay denied without new offer");
  h.Open(Open(8));h.Answer(Answer(255));h.Answer(Answer(1));Check(Handler.Calls==4,"cancel clears");
  h.Open(Open(8));player.Map=new MapStub();h.Answer(Answer(1));Check(Handler.Calls==5,"map transition");
  Console.WriteLine("NATIVE_NPC_DIALOG_FIXTURE_PASS "+n);
 }
}
