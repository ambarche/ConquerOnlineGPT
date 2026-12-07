using System;
using System.Collections.Generic;
using System.IO;

namespace ClassicEvolution.Review.Chat06
{
    // All dependencies below are deliberately synthetic. Frames are routing tokens,
    // not wire-valid packets. No game assemblies, network, DB or real encoder.
    internal enum ChatType : uint { Talk=2000, Whisper=2001, System=2005, Ghost=2013, Entrance=2101 }
    internal static class Kernel { internal static readonly Dictionary<uint,Player> Clients = new Dictionary<uint,Player>(); }
    internal sealed class ClientDouble { internal bool Connected = true; }
    internal abstract class SendBase { public abstract void Send(byte[] packet); }
    internal static class Native { internal static uint timeGetTime() { return 1; } }
    internal partial struct TalkPacket
    {
        internal string Speaker, Hearer, Words, Emotion;
        internal uint Color;
        internal ChatType Type;
        internal static int Encodes;
        internal static bool Reject;
        internal static Action DuringEncode;
        internal static TalkPacket LastSerialized;
        internal static byte[] EncodedToken;
        internal TalkPacket(string speaker,string hearer,string words,string emotion,uint color,ChatType type)
        { Speaker=speaker; Hearer=hearer; Words=words; Emotion=emotion; Color=color; Type=type; }
        public static implicit operator byte[](TalkPacket reply)
        { LastSerialized=reply; return Fixture.Frame(reply.Type); }
        internal static byte[] EncodeNativeGameplayChat(byte[] input,uint tick,uint clock)
        {
            Encodes++;
            if (DuringEncode != null) DuringEncode();
            if (Reject) return null;
            EncodedToken = new byte[] { 42 };
            return EncodedToken;
        }
        internal static void Reset()
        { Encodes=0; Reject=false; DuringEncode=null; LastSerialized=default(TalkPacket); EncodedToken=null; }
    }
    internal partial class Player : SendBase
    {
        internal uint UID=1;
        internal string Name="Synthetic";
        internal bool UsesNative5987Game=true, Exchanging, FinishedLogin=true, WireResult=true;
        internal ClientDouble Client=new ClientDouble();
        internal PacketHandler Handler;
        private int disconnectStarted, itemPositionUncertain;
        internal int DisconnectStarted { set { disconnectStarted=value; } }
        internal int ItemPositionUncertain { set { itemPositionUncertain=value; } }
        internal int Wires;
        internal byte[] LastWire;
        private bool SendWire(byte[] frame) { Wires++; LastWire=frame; return WireResult; }
        private void TraceNativeEntity(string reason,int opcode,int uid) { throw new InvalidOperationException("Unexpected non-chat path"); }
    }
    internal partial class PacketHandler
    {
        private readonly Player user;
        private int nativeWhisperReplyTraceCount;
        internal PacketHandler(Player player) { user=player; }
        internal void InvokeReply(string message) { SendNativeWhisperReply(message); }
        internal void RecordNativeDialogOutput(byte[] frame) { throw new InvalidOperationException("Unexpected dialog route"); }
    }
    // Unrelated Send branches are compiled against fail-loud doubles, never qualified here.
    internal static class ItemInfoPacket { internal static byte[] EncodeNativeItem(byte[] p) { throw new InvalidOperationException(); } }
    internal static class ItemPacket { internal static byte[] EncodeNativeItemReply(byte[] p,uint t) { throw new InvalidOperationException(); } }
    internal static class UpdatePacket { internal static byte[][] EncodeNativeUpdates(byte[] p) { throw new InvalidOperationException(); } }
    internal static class SpawnPlayerPacket
    {
        internal static bool IsNativeMonsterUid(uint u) { throw new InvalidOperationException(); }
        internal static byte[] EncodeNativeMonster(byte[] p) { throw new InvalidOperationException(); }
    }
    internal static class NpcReply { internal static byte[] EncodeNativeDialog(byte[] p,uint t) { throw new InvalidOperationException(); } }
    internal static class SpawnNpc { internal static byte[] EncodeNative(byte[] p) { throw new InvalidOperationException(); } }
    internal static class DateTimePacket { internal static byte[] EncodeNativeTime(byte[] p) { throw new InvalidOperationException(); } }

    internal static class Fixture
    {
        private static int count, failures;
        private static StringWriter trace;
        internal static byte[] Frame(ChatType type)
        {
            // Minimal synthetic selection token: existing Send reads opcode at 2 and type at 8.
            var b=new byte[12];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)1004),0,b,2,2);
            Buffer.BlockCopy(BitConverter.GetBytes((uint)type),0,b,8,4);
            return b;
        }
        private static TalkPacket Reply(ChatType type) { return new TalkPacket("SYSTEM","Synthetic","synthetic",String.Empty,0x00ff0000u,type); }
        private static void Require(bool ok) { if (!ok) throw new InvalidOperationException("Assertion failed"); }
        private static void Route(Player p,int encodes,int wires,bool encoded)
        {
            Require(TalkPacket.Encodes==encodes && p.Wires==wires);
            if (encoded) Require(TalkPacket.EncodedToken!=null && Object.ReferenceEquals(TalkPacket.EncodedToken,p.LastWire));
        }
        private static int TraceCount()
        {
            string[] lines=trace.ToString().Split(new[] { '\r','\n' },StringSplitOptions.RemoveEmptyEntries);
            return lines.Length;
        }
        private static bool TraceHas(string result) { return trace.ToString().Contains("NATIVE_WHISPER_REPLY result="+result); }
        private static void Case(string id,Action<Player,PacketHandler> body)
        {
            count++;
            TalkPacket.Reset();
            Kernel.Clients.Clear();
            var p=new Player(); var h=new PacketHandler(p); p.Handler=h; Kernel.Clients.Add(p.UID,p);
            TextWriter previous=Console.Out;
            trace=new StringWriter();
            try { Console.SetOut(trace); body(p,h); }
            catch (Exception ex) { failures++; Console.Error.WriteLine("FAIL "+id+" "+ex.GetType().Name); }
            finally { Console.SetOut(previous); trace.Dispose(); Kernel.Clients.Clear(); }
        }
        public static int Main()
        {
            if (!BitConverter.IsLittleEndian) return 2;
            Case("reply-missing", delegate(Player p,PacketHandler h) { Require(PacketHandler.NativeWhisperReply(false,false,false) == "This character does not exist."); });
            Case("reply-offline", delegate(Player p,PacketHandler h) { Require(PacketHandler.NativeWhisperReply(false,false,true) == "This player is offline."); });
            Case("reply-unavailable", delegate(Player p,PacketHandler h) { Require(PacketHandler.NativeWhisperReply(false,false,null) == "Player status is temporarily unavailable."); });
            Case("reply-away", delegate(Player p,PacketHandler h) { Require(PacketHandler.NativeWhisperReply(true,true,true) == "This player is currently away."); });
            Case("reply-delivered", delegate(Player p,PacketHandler h) { Require(PacketHandler.NativeWhisperReply(true,false,true) == null); });
            Case("explicit-system-success", delegate(Player p,PacketHandler h) { Require(p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,1,1,true); });
            Case("explicit-non-system", delegate(Player p,PacketHandler h) { Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.Talk))); Route(p,0,0,false); });
            Case("explicit-non-native", delegate(Player p,PacketHandler h) { p.UsesNative5987Game = false; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-exchange", delegate(Player p,PacketHandler h) { p.Exchanging = true; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-unfinished", delegate(Player p,PacketHandler h) { p.FinishedLogin = false; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-null-client", delegate(Player p,PacketHandler h) { p.Client = null; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-disconnected", delegate(Player p,PacketHandler h) { p.Client.Connected = false; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-unregistered", delegate(Player p,PacketHandler h) { Kernel.Clients.Clear(); Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-replaced", delegate(Player p,PacketHandler h) { Kernel.Clients[p.UID] = new Player(); Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-zero-uid", delegate(Player p,PacketHandler h) { p.UID = 0; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-disconnect-started", delegate(Player p,PacketHandler h) { p.DisconnectStarted = 1; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-uncertain-items", delegate(Player p,PacketHandler h) { p.ItemPositionUncertain = 1; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,0,0,false); });
            Case("explicit-encoder-rejection", delegate(Player p,PacketHandler h) { TalkPacket.Reject = true; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,1,0,false); });
            Case("explicit-transport-incomplete", delegate(Player p,PacketHandler h) { p.WireResult = false; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,1,1,true); });
            Case("post-encode-ownership", delegate(Player p,PacketHandler h) { TalkPacket.DuringEncode = delegate { Kernel.Clients.Clear(); }; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,1,0,false); });
            Case("post-encode-exchange", delegate(Player p,PacketHandler h) { TalkPacket.DuringEncode = delegate { p.Exchanging = true; }; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,1,0,false); });
            Case("post-encode-disconnect", delegate(Player p,PacketHandler h) { TalkPacket.DuringEncode = delegate { p.DisconnectStarted = 1; }; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,1,0,false); });
            Case("post-encode-client", delegate(Player p,PacketHandler h) { TalkPacket.DuringEncode = delegate { p.Client = null; }; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,1,0,false); });
            Case("post-encode-login", delegate(Player p,PacketHandler h) { TalkPacket.DuringEncode = delegate { p.FinishedLogin = false; }; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,1,0,false); });
            Case("post-encode-native", delegate(Player p,PacketHandler h) { TalkPacket.DuringEncode = delegate { p.UsesNative5987Game = false; }; Require(!p.TrySendNativeWhisperSystemReply(Reply(ChatType.System))); Route(p,1,0,false); });
            Case("handler-null", delegate(Player p,PacketHandler h) { h.InvokeReply(null); Route(p,0,0,false); Require(TraceCount() == 0); });
            Case("handler-missing", delegate(Player p,PacketHandler h) { h.InvokeReply(PacketHandler.NativeWhisperReply(false,false,false)); Route(p,1,1,true); Require(TalkPacket.LastSerialized.Speaker == "SYSTEM" && TalkPacket.LastSerialized.Hearer == p.Name && TalkPacket.LastSerialized.Words == "This character does not exist." && TalkPacket.LastSerialized.Emotion == String.Empty && TalkPacket.LastSerialized.Color == 0x00ff0000u && TalkPacket.LastSerialized.Type == ChatType.System); Require(TraceCount() == 1 && TraceHas("transport_complete")); });
            Case("handler-stale", delegate(Player p,PacketHandler h) { Kernel.Clients.Clear(); h.InvokeReply("synthetic"); Route(p,0,0,false); Require(TraceCount() == 1 && TraceHas("not_completed")); });
            Case("handler-encoder-reject", delegate(Player p,PacketHandler h) { TalkPacket.Reject = true; h.InvokeReply("synthetic"); Route(p,1,0,false); Require(TraceCount() == 1 && TraceHas("not_completed")); });
            Case("handler-transport-false", delegate(Player p,PacketHandler h) { p.WireResult = false; h.InvokeReply("synthetic"); Route(p,1,1,true); Require(TraceCount() == 1 && TraceHas("not_completed")); });
            Case("handler-trace-cap", delegate(Player p,PacketHandler h) { for (int i=0;i<33;i++) h.InvokeReply("synthetic"); Route(p,33,33,true); Require(TraceCount() == 32 && TraceHas("transport_complete")); });
            Case("general-selected-talk", delegate(Player p,PacketHandler h) { p.Send(Frame(ChatType.Talk)); Route(p,1,1,true); });
            Case("general-selected-whisper", delegate(Player p,PacketHandler h) { p.Send(Frame(ChatType.Whisper)); Route(p,1,1,true); });
            Case("general-selected-system", delegate(Player p,PacketHandler h) { p.Send(Frame(ChatType.System)); Route(p,1,1,true); });
            Case("general-selected-ghost", delegate(Player p,PacketHandler h) { p.Send(Frame(ChatType.Ghost)); Route(p,1,1,true); });
            Case("general-encoder-reject", delegate(Player p,PacketHandler h) { TalkPacket.Reject=true; p.Send(Frame(ChatType.System)); Route(p,1,0,false); });
            Case("general-no-owned-session", delegate(Player p,PacketHandler h) { Kernel.Clients.Clear(); p.Send(Frame(ChatType.Talk)); Route(p,1,1,true); });
            Case("general-disconnected", delegate(Player p,PacketHandler h) { p.Client.Connected=false; p.Send(Frame(ChatType.Talk)); Route(p,0,0,false); });
            Case("general-legacy", delegate(Player p,PacketHandler h) { p.UsesNative5987Game=false; byte[] input=Frame(ChatType.System); p.Send(input); Route(p,0,1,false); Require(Object.ReferenceEquals(input,p.LastWire)); });
            Case("general-nonselected", delegate(Player p,PacketHandler h) {  byte[] input=Frame(ChatType.Entrance); p.Send(input); Route(p,0,1,false); Require(Object.ReferenceEquals(input,p.LastWire)); });
            Case("general-prelogin", delegate(Player p,PacketHandler h) { p.FinishedLogin=false; byte[] input=Frame(ChatType.System); p.Send(input); Route(p,0,1,false); Require(Object.ReferenceEquals(input,p.LastWire)); });
            Case("general-exchange", delegate(Player p,PacketHandler h) { p.Exchanging=true; byte[] input=Frame(ChatType.System); p.Send(input); Route(p,0,1,false); Require(Object.ReferenceEquals(input,p.LastWire)); });
            if (count!=42) return 2;
            Console.WriteLine("CHAT06_REPLY_FIXTURE cases="+count+" failures="+failures);
            return failures==0 ? 0 : 1;
        }
    }
}
