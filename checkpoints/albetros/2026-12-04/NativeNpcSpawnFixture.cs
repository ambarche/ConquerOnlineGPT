using System;
using System.Reflection;
using System.Linq;
using Albetros.Game;
using Albetros.Game.Packet;
class NativeNpcSpawnFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static byte[] Encode(byte[] b){return (byte[])typeof(SpawnNpc).GetMethod("EncodeNative",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{b});}
 static byte[] Make(string name){
 var npc=new Npc(){UID=123,ID=456,Mesh=540,Flag=2,Name=name,Location=new Albetros.Core.Space.Point(310,339)};
 return (byte[])SpawnNpc.Create(npc);}
 static void Main(){
 foreach(string name in new string[]{null,"","Shopkeeper"}){
 var old=Make(name);var clone=(byte[])old.Clone();var f=Encode(old);
 Check(f!=null&&f.Length==old.Length+4&&BitConverter.ToUInt16(f,0)==f.Length-8,"size");
 Check(BitConverter.ToUInt16(f,2)==2030,"opcode");
 Check(BitConverter.ToUInt32(f,8)==123&&BitConverter.ToUInt32(f,12)==456,"identity");
 Check(BitConverter.ToUInt16(f,16)==310&&BitConverter.ToUInt16(f,18)==339,"position");
 Check(BitConverter.ToUInt16(f,20)==540&&BitConverter.ToUInt16(f,22)==2&&BitConverter.ToUInt16(f,24)==0,"mesh type sort");
 int count=old[22];int size=count==0?1:2+old[23];
 Check(f.Skip(26).Take(size).SequenceEqual(old.Skip(22).Take(size)),"strings");
 Check(f.Skip(f.Length-8).All(x=>x==0),"footer");
 Check(old.SequenceEqual(clone),"legacy unchanged");
 }
 var good=Make("Shopkeeper");
 Check(Encode(null)==null,"null");
 Check(Encode(good.Take(good.Length-1).ToArray())==null,"truncated");
 var bad=(byte[])good.Clone();bad[22]=2;Check(Encode(bad)==null,"string count");
 bad=(byte[])good.Clone();bad[23]=255;Check(Encode(bad)==null,"string overrun");
 bad=(byte[])good.Clone();bad[19]=1;Check(Encode(bad)==null,"flag overflow");
 bad=(byte[])good.Clone();Array.Clear(bad,4,4);Check(Encode(bad)==null,"zero UID");
 bad=(byte[])good.Clone();bad[2]=0;Check(Encode(bad)==null,"opcode mismatch");
 Console.WriteLine("NATIVE_NPC_SPAWN_PASS "+n);
 }
}
