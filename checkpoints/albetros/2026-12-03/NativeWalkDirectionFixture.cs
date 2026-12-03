using System;
using System.Linq;
using System.Reflection;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
class NativeWalkDirectionFixture {
 static int n;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;Console.WriteLine("PASS "+label);}
 static MethodInfo walk=typeof(WalkPacket).GetMethod("TryDecodeNativeWalk",BindingFlags.Static|BindingFlags.NonPublic);
 static MethodInfo ping=typeof(ItemPacket).GetMethod("TryCreateNativePingReply",BindingFlags.Static|BindingFlags.NonPublic);
 static bool Walk(byte[] b,uint uid,out WalkPacket result){object[] args={b,uid,new WalkPacket()};bool ok=(bool)walk.Invoke(null,args);result=(WalkPacket)args[2];return ok;}
 static bool Ping(byte[] b,uint uid,out byte[] result){object[] args={b,uid,null};bool ok=(bool)ping.Invoke(null,args);result=(byte[])args[2];return ok;}
 static void Main(){
 const uint uid=10000041;WalkPacket w;
 for(byte mode=0;mode<=1;mode++)for(int direction=0;direction<256;direction++){
 byte[] f=(byte[])WalkPacket.Create(uid,(uint)direction,(MoveMode)mode);
 Check(Walk(f,uid,out w)&&w.Id==uid&&w.Direction==(uint)(direction & 7)&&w.Mode==(MoveMode)mode,"walk "+mode+"/"+direction);
 }
 byte[] valid=WalkPacket.Create(uid,3,MoveMode.Run);
 Check(!Walk(valid,uid+1,out w),"walk wrong identity");
 Check(!Walk(valid,0,out w),"walk unauthenticated");
 Check(!Walk(valid.Take(31).ToArray(),uid,out w),"walk truncated");
 var bad=(byte[])valid.Clone();bad[4]=8;Check(Walk(bad,uid,out w)&&w.Direction==0,"walk direction normalization");
 bad=(byte[])valid.Clone();bad[12]=9;Check(!Walk(bad,uid,out w),"walk unsupported mode");
 bad=(byte[])valid.Clone();bad[0]=23;Check(!Walk(bad,uid,out w),"walk invalid length");
 byte[] p=new byte[100],reply;Array.Copy(BitConverter.GetBytes((ushort)92),0,p,0,2);Array.Copy(BitConverter.GetBytes((ushort)1009),0,p,2,2);Array.Copy(BitConverter.GetBytes(uid),0,p,8,4);p[16]=27;p[4]=78;p[20]=12;p[35]=99;
 Check(Ping(p,uid,out reply)&&reply.Length==100&&reply.Take(24).SequenceEqual(p.Take(24))&&reply.Skip(24).All(x=>x==0),"ping sanitized fixed reply");
 Check(!Ping(p,uid+1,out reply),"ping wrong identity");
 Check(!Ping(p,0,out reply),"ping unauthenticated");
 Check(!Ping(p.Take(99).ToArray(),uid,out reply),"ping truncated");
 bad=(byte[])p.Clone();bad[12]=1;Check(!Ping(bad,uid,out reply),"ping invalid command");
 bad=(byte[])p.Clone();bad[16]=1;Check(!Ping(bad,uid,out reply),"item mutation not accepted as ping");
 bad=(byte[])p.Clone();bad[0]=91;Check(!Ping(bad,uid,out reply),"ping bad length");
 Console.WriteLine("NATIVE_WALK_DIRECTION_PASS "+n);
 }
}
