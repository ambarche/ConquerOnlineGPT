using System;
using System.Linq;
using System.Reflection;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
class NativeActionCodecFixture {
 static int n;
 static void Check(bool v,string name){if(!v)throw new Exception(name);n++;Console.WriteLine("PASS "+name);}
 static MethodInfo decode=typeof(DataPacket).GetMethod("TryDecodeNativeLogin",BindingFlags.Static|BindingFlags.NonPublic);
 static MethodInfo encode=typeof(DataPacket).GetMethod("EncodeNativeFixedAction",BindingFlags.Static|BindingFlags.NonPublic);
 static bool Decode(byte[] b,uint uid,out DataPacket p){object[] args={b,uid,new DataPacket()};bool ok=(bool)decode.Invoke(null,args);p=(DataPacket)args[2];return ok;}
 static byte[] Encode(byte[] b){return (byte[])encode.Invoke(null,new object[]{b});}
 static int Main(){try{
 for(ushort a=74;a<=78;a++){
  var legacy=new DataPacket((DataAction)a){Id=123,Data1=567,Data2=0x12345678,Timestamp=0xabcdef01,Direction=3,Data3=0x00100020,Data4=1002,Data5=0x98765432,Data6=1};
  byte[] b=legacy;var f=Encode(b);DataPacket p;
  Check(f.Length==50&&BitConverter.ToUInt16(f,0)==42&&BitConverter.ToUInt16(f,2)==10010&&BitConverter.ToUInt16(f,24)==a&&f[41]==0,"native wire "+a);
  Check(Decode(f,999,out p)&&p.Id==999&&p.Action==legacy.Action&&p.Data1==legacy.Data1&&p.Data2==legacy.Data2&&p.Timestamp==legacy.Timestamp&&p.Direction==legacy.Direction&&p.Data3==legacy.Data3&&p.Data4==legacy.Data4&&p.Data5==legacy.Data5&&p.Data6==legacy.Data6,"login mapping and server identity "+a);
  Check(BitConverter.ToUInt16(b,0)==37&&b.Length==45&&BitConverter.ToUInt16(b,20)==a,"legacy unchanged "+a);
 }
 var good=Encode((byte[])new DataPacket(DataAction.EnterMap));DataPacket dummy;
 Check(!Decode(good,0,out dummy),"unauthenticated rejected");
 Check(!Decode(good.Take(49).ToArray(),123,out dummy),"truncated rejected");
 var bad=(byte[])good.Clone();bad[0]=41;Check(!Decode(bad,123,out dummy),"bad length rejected");
 bad=(byte[])good.Clone();bad[2]=0;Check(!Decode(bad,123,out dummy),"wrong opcode rejected");
 bad=(byte[])good.Clone();bad[24]=95;Check(!Decode(bad,123,out dummy),"nonlogin action rejected");
 bad=(byte[])good.Clone();bad[41]=1;Check(!Decode(bad,123,out dummy),"unsupported strings rejected");
 var unrelated=new byte[36];Check(object.ReferenceEquals(unrelated,Encode(unrelated)),"other packets unchanged");
 Console.WriteLine("ACTION_CODEC_PASS "+n);return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}}
}
