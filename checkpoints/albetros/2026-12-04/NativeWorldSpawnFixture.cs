using System;
using System.Reflection;
using System.Linq;
using Albetros.Game;
using Albetros.Game.Packet;
using Albetros.Core;
using Albetros.Core.Space;
class NativeWorldSpawnFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("PASS "+s);}
 static byte[] Encode(byte[] b){return (byte[])typeof(SpawnPlayerPacket).GetMethod("EncodeNativeMonster",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{b});}
 static byte[] Make(uint uid=400123,bool boss=false){
 var s=new SpawnPlayerPacket{Id=uid,Lookface=1234,Life=4321,MobLevel=23,PositionX=295,PositionY=266,Effect1=0x1020304,Effect2=0x5060708,Boss=boss,Strings=new NetStringPacker()};
 s.Strings.AddString("Pheasant");s.Strings.AddString("");s.Strings.AddString("");return (byte[])s;
 }
 static void Main(){
 var old=Make();var clone=(byte[])old.Clone();var f=Encode(old);
 Check(f!=null && BitConverter.ToUInt16(f,0)==f.Length-8 && BitConverter.ToUInt16(f,2)==10014,"header");
 Check(BitConverter.ToUInt32(f,8)==1234 && BitConverter.ToUInt32(f,12)==400123,"mesh/uid");
 Check(BitConverter.ToUInt32(f,94)==4321 && BitConverter.ToUInt16(f,100)==23,"life/level");
 Check(BitConverter.ToUInt16(f,102)==295 && BitConverter.ToUInt16(f,104)==266,"tile");
 Check(f.Skip(26).Take(16).SequenceEqual(old.Skip(22).Take(16)) && f.Skip(42).Take(8).All(x=>x==0),"status field");
 Check(f[257]==3 && f[258]==8 && System.Text.Encoding.ASCII.GetString(f,259,8)=="Pheasant","string list");
 Check(f.Skip(f.Length-8).All(x=>x==0) && old.SequenceEqual(clone),"footer and immutable input");
 Check(Encode(Make(10000041))==null,"not a monster");
 Check(Encode(Make(500001,true))==null,"unqualified boss");
 Check(Encode(null)==null && Encode(old.Take(228).ToArray())==null,"invalid length");
 var bad=(byte[])old.Clone();bad[218]=4;Check(Encode(bad)==null,"invalid count");
 bad=(byte[])old.Clone();bad[219]=255;Check(Encode(bad)==null,"invalid string");
 bad=(byte[])old.Clone();Array.Clear(bad,80,2);Check(Encode(bad)==null,"dead/zero life");
 var map=new Albetros.Game.Map(1002,1002);
 var center=new Npc(){UID=1,Location=new Point(300,300)};
 var near=new Npc(){UID=2,Location=new Point(301,300)};
 var far=new Npc(){UID=3,Location=new Point(400,400)};
 map.Objects.Add(near);map.Objects.Add(far);
 var snapshot=map.QueryScreen(center);
 map.Objects.Remove(near);
 Check(snapshot.Any(x=>x.UID==2) && !snapshot.Any(x=>x.UID==3),"screen snapshot bounded/stable");
 Check(!map.QueryScreen(center).Any(),"fresh screen no removed entity");
 Console.WriteLine("NATIVE_WORLD_SPAWN_PASS "+n);
 }
}
