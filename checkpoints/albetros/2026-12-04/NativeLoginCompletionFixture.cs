using System;
using System.Reflection;
using System.Linq;
using Albetros.Game;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
class NativeLoginCompletionFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
 static byte[] Frame(ushort action,uint uid){
 return (byte[])typeof(DataPacket).GetMethod("EncodeNativeFixedAction",flags).Invoke(null,new object[]{(byte[])new DataPacket((DataAction)action){Id=uid}});}
 static bool Decode(byte[] f,uint uid,ushort expected){
 object[] a={f,uid,(ushort)0};bool ok=(bool)typeof(DataPacket).GetMethod("TryDecodeNativeCompletion",flags).Invoke(null,a);
 return ok&&(ushort)a[2]==expected;}
 static bool Advance(ref int stage,ushort action){object[] a={stage,action};bool ok=(bool)typeof(PacketHandler).GetMethod("AdvanceNativeCompletion",flags).Invoke(null,a);stage=(int)a[0];return ok;}
 static void Main(){
 foreach(ushort a in new ushort[]{97,251,132}){
 Check(Decode(Frame(a,123),123,a),"valid "+a);
 Check(!Decode(Frame(a,999),123,a),"wrong UID "+a);
 Check(!Decode(Frame(a,123),0,a),"unauthenticated "+a);
 Check(Decode(Frame(a,0),123,a)==(a==251),"zero UID "+a);
 }
 var f=Frame(97,123);Check(!Decode(f.Take(49).ToArray(),123,97),"truncated");f[41]=1;Check(!Decode(f,123,97),"strings");
 Check(!Decode(Frame(95,123),123,95),"wrong action");
 int stage=0;Check(!Advance(ref stage,97)&&stage==0,"before magic");
 stage=1;Check(!Advance(ref stage,251)&&stage==1,"out of order");
 Check(Advance(ref stage,97)&&stage==2,"guild phase");Check(!Advance(ref stage,97),"duplicate");
 Check(Advance(ref stage,251)&&stage==3,"complete phase");Check(!Advance(ref stage,251),"duplicate complete");
 Check(Advance(ref stage,132)&&stage==4,"final observation");Check(!Advance(ref stage,132),"duplicate final");
 Console.WriteLine("NATIVE_LOGIN_COMPLETION_PASS "+n);
 }
}
