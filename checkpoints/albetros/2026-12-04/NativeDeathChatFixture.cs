using System;
using System.Reflection;
using Albetros.Game;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
class NativeDeathChatFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static object Call(Type t,string name,params object[] args){return t.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,args);}
 static bool Walk(bool alive,MoveMode mode){return (bool)Call(typeof(Player),"NativeWalkModeAllowed",alive,mode);}
 static bool Chat(byte[] f){return (bool)Call(typeof(TalkPacket),"ValidNativeChatFrame",f);}
 static void Main(){
 ulong flags=(ulong)Call(typeof(Player),"NativeDeathFlags",0UL);
 Check((flags&(ulong)Effect1.Dead)!=0,"dead");Check((flags&(ulong)Effect1.Ghost)!=0,"ghost");
 Check((ulong)Call(typeof(Player),"NativeDeathFlags",flags)==flags,"idempotent");
 Check((bool)Call(typeof(Player),"NativeMovementStateAllowed",0u,true,true,(ushort)98),"ghost state");
 Check(Walk(false,MoveMode.Walk),"ghost walk");Check(!Walk(false,MoveMode.Run),"ghost run blocked");
 Check(!Walk(false,MoveMode.Jump),"ghost jump blocked");Check(Walk(true,MoveMode.Walk),"living walk");Check(Walk(true,MoveMode.Run),"living run");
 byte[] f=(byte[])new TalkPacket("test","offline","hello","",0xffffffu,ChatType.Whisper);
 Check(Chat(f),"normal whisper");Check(!Chat(null),"null");Check(!Chat(new byte[32]),"short");
 var bad=(byte[])f.Clone();bad[24]=3;Check(!Chat(bad),"missing words");
 bad=(byte[])f.Clone();bad[25]=255;Check(!Chat(bad),"overrun");
 bad=(byte[])f.Clone();bad[0]^=1;Check(!Chat(bad),"bad length");
 bad=(byte[])f.Clone();bad[2]^=1;Check(!Chat(bad),"bad opcode");
 Check(!Chat((byte[])new TalkPacket("test","offline","","",0xffffffu,ChatType.Whisper)),"empty words");
 Console.WriteLine("NATIVE_DEATH_CHAT_PASS "+n);
 }
}
