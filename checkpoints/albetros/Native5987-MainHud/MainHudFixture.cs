using System;
using System.Linq;
using Albetros.Core.Enum;
using Albetros.Game.Packet;
namespace Albetros.Game.Packet { public static unsafe class PacketBuilder {public static void AppendHeader(byte* p,int size,ushort t){*((ushort*)p)=(ushort)(size-8);*((ushort*)(p+2))=t;}}}
class Player {
 public uint UID=123456, MaxHealth=100000, Health=99999, MaxMana=80000, Mana=70000, Money=123456789, CP=987654321;
 public ulong Experience=0x123456789ul;
 public byte Stamina=99,Level=120,Profession=15;
 public ushort Strength=101,Agility=102,Vitality=103,Spirit=104,StatPoint=105;
 public byte[] Frame;
 public void Send(UpdatePacket p){Frame=(byte[])p;}
}
class Fixture {
 static int n;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;Console.WriteLine("PASS "+name);}
 static void Produce(Player user){var hud = UpdatePacket.Create(user.UID);
                                                hud.AddUpdate(UpdateType.MaxHitpoints, (ulong)user.MaxHealth);
                                                hud.AddUpdate(UpdateType.HP, (ulong)user.Health);
                                                hud.AddUpdate(UpdateType.MaxMana, (ulong)user.MaxMana);
                                                hud.AddUpdate(UpdateType.Mana, (ulong)user.Mana);
                                                hud.AddUpdate(UpdateType.Experience, user.Experience);
                                                hud.AddUpdate(UpdateType.Stamina, (ulong)user.Stamina);
                                                // Existing receiver cases use one 32-bit value (EXP remains 64-bit).
                                                // Re-publish the server snapshot after equipment/stat recalculation.
                                                hud.AddUpdate(UpdateType.Money, (ulong)user.Money);
                                                hud.AddUpdate(UpdateType.CP, (ulong)user.CP);
                                                hud.AddUpdate(UpdateType.Level, (ulong)user.Level);
                                                hud.AddUpdate(UpdateType.Job, (ulong)user.Profession);
                                                hud.AddUpdate(UpdateType.Strength, (ulong)user.Strength);
                                                hud.AddUpdate(UpdateType.Agility, (ulong)user.Agility);
                                                hud.AddUpdate(UpdateType.Vitality, (ulong)user.Vitality);
                                                hud.AddUpdate(UpdateType.Spirit, (ulong)user.Spirit);
                                                hud.AddUpdate(UpdateType.Stats, (ulong)user.StatPoint);
                                                user.Send(hud);}
 static void Main(){
 var p=new Player();Produce(p);var f=UpdatePacket.EncodeNativeUpdates(p.Frame);
 Check(f.Length==1&&f[0].Length==444&&BitConverter.ToUInt16(f[0],0)==436&&BitConverter.ToUInt16(f[0],2)==10017,"complete HUD envelope");
 var b=f[0];Check(BitConverter.ToUInt32(b,8)==p.UID&&BitConverter.ToUInt32(b,12)==15,"owner and count");
 uint[] ids={1,0,3,2,5,8,4,29,12,7,15,16,14,13,10};
 ulong[] vals={p.MaxHealth,p.Health,p.MaxMana,p.Mana,p.Experience,p.Stamina,p.Money,p.CP,p.Level,p.Profession,p.Strength,p.Agility,p.Vitality,p.Spirit,p.StatPoint};
 for(int i=0;i<ids.Length;i++){int at=16+i*28;Check(BitConverter.ToUInt32(b,at)==ids[i]&&BitConverter.ToUInt64(b,at+4)==vals[i]&&b.Skip(at+12).Take(16).All(x=>x==0),"snapshot type "+ids[i]);}
 Check(b.Skip(b.Length-8).All(x=>x==0),"footer reserved before transport");
 p.Money=p.CP=0;p.StatPoint=0;Produce(p);b=UpdatePacket.EncodeNativeUpdates(p.Frame)[0];Check(BitConverter.ToUInt64(b,20+6*28)==0&&BitConverter.ToUInt64(b,20+7*28)==0&&BitConverter.ToUInt64(b,20+14*28)==0,"zero balance and unassigned clear");
 Console.WriteLine("MAIN_HUD_SNAPSHOT_PASS "+n);
 }
}
