using System;
using System.Reflection;
using System.Linq;
using Albetros.Game;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
class NativeJumpFixture {
 static int n;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;Console.WriteLine("PASS "+label);}
 static MethodInfo decode=typeof(DataPacket).GetMethod("TryDecodeNativeJump",BindingFlags.Static|BindingFlags.NonPublic);
 static MethodInfo encode=typeof(DataPacket).GetMethod("EncodeNativeFixedAction",BindingFlags.Static|BindingFlags.NonPublic);
 static MethodInfo gate=typeof(PacketHandler).GetMethod("NativeJumpAllowed",BindingFlags.Static|BindingFlags.NonPublic);
 static bool Decode(byte[] f,uint uid,out DataPacket p){object[] a={f,uid,new DataPacket()};bool ok=(bool)decode.Invoke(null,a);p=(DataPacket)a[2];return ok;}
 static bool Allowed(int ox,int oy,int tx,int ty,bool seen,uint now,uint last,uint cn,uint cl){return (bool)gate.Invoke(null,new object[]{300,280,ox,oy,tx,ty,seen,now,last,cn,cl});}
 static void Main(){
 var b=new DataPacket(DataAction.Jump){Id=123,Data1Low=305,Data1High=285,Data3Low=300,Data3High=280,Direction=3,Timestamp=123456};
 var f=(byte[])encode.Invoke(null,new object[]{(byte[])b});DataPacket p;
 Check(Decode(f,123,out p)&&p.Id==123&&p.Data1Low==305&&p.Data1High==285&&p.Data3Low==300&&p.Data3High==280&&p.Timestamp==123456&&p.Direction==3,"jump wire mapping");
 Check(!Decode(f,124,out p),"wrong identity");Check(!Decode(f,0,out p),"unauthenticated");
 Check(!Decode(f.Take(49).ToArray(),123,out p),"truncation");
 var bad=(byte[])f.Clone();bad[26]=8;Check(!Decode(bad,123,out p),"direction");
 bad=(byte[])f.Clone();bad[24]=74;Check(!Decode(bad,123,out p),"wrong action");
 bad=(byte[])f.Clone();bad[41]=1;Check(!Decode(bad,123,out p),"string count");
 Check(Allowed(300,280,305,285,false,0,0,0,0),"initial valid");
 Check(!Allowed(301,280,305,285,false,0,0,0,0),"origin mismatch");
 Check(!Allowed(300,280,318,280,false,0,0,0,0),"distance 18 rejected");
 Check(Allowed(300,280,317,280,false,0,0,0,0),"distance 17 allowed");
 Check(!Allowed(300,280,300,280,false,0,0,0,0),"zero distance rejected");
 Check(!Allowed(300,280,305,285,true,399,0,400,0),"server timing");
 Check(!Allowed(300,280,305,285,true,400,0,399,0),"client timing");
 Check(!Allowed(300,280,305,285,true,400,0,99,100),"backwards client timestamp");
 Check(Allowed(300,280,305,285,true,400,0,400,0),"valid timing");
 Check(Allowed(300,280,305,285,true,300,uint.MaxValue-100,300,uint.MaxValue-100),"wraparound timing");
 Console.WriteLine("NATIVE_JUMP_FIXTURE_PASS "+n);
 }
}
