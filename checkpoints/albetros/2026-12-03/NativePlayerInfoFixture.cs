using System;
using System.Linq;
using System.Reflection;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
class NativePlayerInfoFixture {
 static int n;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);n++;}
 static int Main(){try{
 var p=new PlayerInfoPacket{Id=1234567,Lookface=1002003,Hair=321,Money=12345,EMoney=789,Experience=1234567890123,Strength=11,Agility=22,Vitality=33,Spirit=44,AdditionalPoint=55,Mana=345,Pk=6,Level=100,Profession=15,Metempsychosis=2,NamesDisplayed=1,StringPacker=new NetStringPacker()};
 p.StringPacker.AddString("Fixture");p.StringPacker.AddString("");p.StringPacker.AddString("Mate");
 var m=typeof(PlayerInfoPacket).GetMethod("EncodeNative",BindingFlags.Static|BindingFlags.NonPublic);
 var b=(byte[])m.Invoke(null,new object[]{p,70001u});
 Check(BitConverter.ToUInt16(b,0)==b.Length-8&&BitConverter.ToUInt16(b,2)==1006,"header");
 Check(BitConverter.ToUInt32(b,8)==p.Id&&BitConverter.ToUInt32(b,14)==p.Lookface&&BitConverter.ToUInt16(b,18)==p.Hair,"identity and appearance");
 Check(BitConverter.ToUInt32(b,20)==p.Money&&BitConverter.ToUInt32(b,24)==p.EMoney&&BitConverter.ToUInt64(b,28)==p.Experience,"currency and experience");
 Check(BitConverter.ToUInt16(b,56)==11&&BitConverter.ToUInt16(b,58)==22&&BitConverter.ToUInt16(b,60)==33&&BitConverter.ToUInt16(b,62)==44&&BitConverter.ToUInt16(b,64)==55,"stats");
 Check(BitConverter.ToUInt32(b,66)==70001&&BitConverter.ToUInt16(b,70)==345&&BitConverter.ToInt16(b,72)==6,"health mana PK");
 Check(b[74]==100&&b[75]==15&&b[79]==2&&b[80]==1,"level profession rebirth flags");
 Check(b.Skip(122).Take(b.Length-130).SequenceEqual(p.StringPacker.ToArray()),"string boundary");
 Check(b.Skip(b.Length-8).All(x=>x==0),"footer reserved");
 byte[] old=p;Check(BitConverter.ToUInt32(old,4)==p.Id&&BitConverter.ToUInt32(old,10)==p.Lookface,"legacy unchanged");
 var d=typeof(DataPacket).GetMethod("TryDecodeNativeLogin",BindingFlags.Static|BindingFlags.NonPublic);
 var e=typeof(DataPacket).GetMethod("EncodeNativeFixedAction",BindingFlags.Static|BindingFlags.NonPublic);
 for(uint mode=0;mode<=4;mode++){byte[] f=(byte[])e.Invoke(null,new object[]{(byte[])new DataPacket(DataAction.SetPkMode){Data1=mode}});object[] a={f,123u,new DataPacket()};bool ok=(bool)d.Invoke(null,a);Check(ok==(mode<=3),"PK mode "+mode);}
 Console.WriteLine("PLAYER_INFO_FIXTURE_PASS "+n);return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}}
}
