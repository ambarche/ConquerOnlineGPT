using System;
using System.Reflection;
using System.Linq;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
class NativeMovementSyncFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);Console.WriteLine("PASS "+s);n++;}
 static BindingFlags F=BindingFlags.Static|BindingFlags.NonPublic;
 static byte[] Encode(DataPacket d){return (byte[])typeof(DataPacket).GetMethod("EncodeNativeFixedAction",F).Invoke(null,new object[]{(byte[])d});}
 static bool Away(byte[] b,uint uid,out bool away){object[] args={b,uid,false};bool ok=(bool)typeof(DataPacket).GetMethod("TryDecodeNativeAway",F).Invoke(null,args);away=(bool)args[2];return ok;}
 static void Main(){
 var c=(DataPacket)typeof(DataPacket).GetMethod("CreateNativePositionCorrection",F).Invoke(null,new object[]{123u,1002u,(ushort)399,(ushort)388,(ushort)3});
 var f=Encode(c);
 Check(f.Length==50&&BitConverter.ToUInt16(f,0)==42&&BitConverter.ToUInt16(f,2)==10010,"correction frame");
 Check(BitConverter.ToUInt16(f,24)==108&&BitConverter.ToUInt32(f,8)==123,"correction action/UID");
 Check(BitConverter.ToUInt16(f,28)==399&&BitConverter.ToUInt16(f,30)==388,"correction authoritative coordinates");
 Check(BitConverter.ToUInt32(f,32)==1002&&BitConverter.ToUInt16(f,26)==3,"correction map and direction");
 bool away;
 for(uint state=0;state<=2;state++){
 var a=Encode(new DataPacket(DataAction.AwayFromKeyboard){Id=123,Data1=state});
 Check(Away(a,123,out away)==(state<=1)&&away==(state==1),"away state "+state);
 }
 var valid=Encode(new DataPacket(DataAction.AwayFromKeyboard){Id=123,Data1=1});
 Check(!Away(valid,124,out away),"wrong identity");
 Check(!Away(valid,0,out away),"unauthenticated");
 Check(!Away(valid.Take(49).ToArray(),123,out away),"truncated");
 valid[41]=1;Check(!Away(valid,123,out away),"invalid strings");
 valid[41]=0;valid[24]=74;Check(!Away(valid,123,out away),"wrong action");
 Console.WriteLine("MOVEMENT_SYNC_FIXTURE_PASS "+n);
 }
}
