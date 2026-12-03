using System;
using System.Linq;
using System.Reflection;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
class NativeHudUpdatesFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static byte[][] Encode(byte[] b){return (byte[][])typeof(UpdatePacket).GetMethod("EncodeNativeUpdates",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{b});}
 static byte[] Time(byte[] b){return (byte[])typeof(DateTimePacket).GetMethod("EncodeNativeTime",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{b});}
 static void Main(){
 var u=UpdatePacket.Create(123);
 u.AddUpdate(UpdateType.MaxHitpoints,70001ul);
 u.AddUpdate(UpdateType.HP,65537ul);
 u.AddUpdate(UpdateType.Experience,1234567890123ul);
 u.AddUpdate(UpdateType.StatusEffect,0x1122334455667788ul,0x99aabbccddeeff00ul);
 byte[] old=u;
 var f=Encode(old).Single();
 Check(f.Length==136 && BitConverter.ToUInt16(f,0)==128 && BitConverter.ToUInt16(f,2)==10017,"header");
 Check(BitConverter.ToUInt32(f,8)==123 && BitConverter.ToUInt32(f,12)==4,"uid/count");
 for(int i=0;i<4;i++){
 Check(f.Skip(16+28*i).Take(20).SequenceEqual(old.Skip(12+20*i).Take(20)),"entry "+i);
 Check(f.Skip(36+28*i).Take(8).All(x=>x==0),"extension "+i);}
 Check(f.Skip(f.Length-8).All(x=>x==0),"footer");
 Check(BitConverter.ToUInt64(f,76)==1234567890123ul,"64bit EXP");
 Check(Encode(old.Take(old.Length-1).ToArray()).Length==0,"truncation");
 var bad=(byte[])old.Clone();bad[8]=255;Check(Encode(bad).Length==0,"count mismatch");
 bad=(byte[])old.Clone();bad[2]=0;Check(Encode(bad).Length==0,"opcode");
 var large=UpdatePacket.Create(456);for(int i=0;i<71;i++)large.AddUpdate(UpdateType.HP,(ulong)i);
 var chunks=Encode((byte[])large);
 Check(chunks.Length==3 && chunks.All(x=>x.Length<=1024),"chunk bounds");
 int k=0;foreach(var chunk in chunks)for(int i=0;i<BitConverter.ToInt32(chunk,12);i++)Check(BitConverter.ToUInt64(chunk,20+i*28)==(ulong)k++,"chunk order");
 Check(k==71,"chunk total");
 var dt=new DateTime(2026,12,3,15,59,58);byte[] legacy=DateTimePacket.Create(dt);var time=Time(legacy);
 Check(time.Length==48&&BitConverter.ToUInt16(time,0)==40&&BitConverter.ToUInt16(time,2)==1033&&time[8]==0,"time header");
 Check(time.Skip(12).Take(28).SequenceEqual(legacy.Skip(8).Take(28)),"time fields");
 Check(BitConverter.ToInt32(time,12)==126&&BitConverter.ToInt32(time,16)==11&&BitConverter.ToInt32(time,24)==3,"date");
 Check(BitConverter.ToInt32(time,28)==15&&BitConverter.ToInt32(time,32)==59&&BitConverter.ToInt32(time,36)==58,"clock");
 Check(Time(legacy.Take(43).ToArray())==null,"invalid time");
 Check(BitConverter.ToUInt32(old,4)==123 && BitConverter.ToUInt16(legacy,0)==36,"legacy intact");
 Console.WriteLine("NATIVE_HUD_UPDATES_PASS "+n);
 }
}
