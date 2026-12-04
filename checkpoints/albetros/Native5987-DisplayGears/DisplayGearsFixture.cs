using System;
using Albetros.Game.Packet; using Packet = Albetros.Game.Packet;
using Albetros.Core.Enum;
namespace Albetros.Core { public struct SystemTime { public uint Value; public static implicit operator uint(SystemTime t){return t.Value;} } }
namespace Albetros.Game.Packet { public static unsafe class PacketBuilder { public static void AppendHeader(byte* p,int size,ushort type){*((ushort*)p)=(ushort)(size-8);*((ushort*)(p+2))=type;} } }
class Item { public uint UniqueID; }
class Player { public uint UID=123; public bool UsesNative5987Game; public Item _disguiseGarment; public ItemPacket Last; public void Send(ItemPacket p){Last=p;} }
class Equipment {
 public Player Owner=new Player();
 public Item Headgear,Necklace,Armor,WeaponR,WeaponL,Ring,Bottle,Boots,Garment,AccessoryR,AccessoryL,SteedArmor,Crop;
public void DisplayGears()
            {
                Packet.ItemPacket msg;
                if (Packet.ItemPacket.Create(Owner.UID, ItemAction.DisplayGears, out msg))
                {
                    if (Headgear != null) msg.Gear1 = Headgear.UniqueID;
                    if (Necklace != null) msg.Gear2 = Necklace.UniqueID;
                    if (Armor != null) msg.Gear3 = Armor.UniqueID;
                    if (WeaponR != null) msg.Gear4 = WeaponR.UniqueID;
                    if (WeaponL != null) msg.Gear5 = WeaponL.UniqueID;
                    if (Ring != null) msg.Gear6 = Ring.UniqueID;
                    if (Bottle != null) msg.Gear7 = Bottle.UniqueID;
                    if (Boots != null) msg.Gear8 = Boots.UniqueID;
                    if (Owner._disguiseGarment != null)
                        msg.Gear9 = Owner._disguiseGarment.UniqueID;
                    else if (Garment != null) msg.Gear9 = Garment.UniqueID;
                    //if (Fan != null) msg.Gear10 = Fan.UniqueID;
                   // if (Tower != null) msg.Gear13 = Tower.UniqueID;
                    //if (Steed != null) msg.Gear14 = Steed.UniqueID;
                    if (AccessoryR != null) msg.Gear15 = AccessoryR.UniqueID;
                    if (AccessoryL != null) msg.Gear16 = AccessoryL.UniqueID;
                    if (Owner.UsesNative5987Game)
                    {
                        // Server swap transactions move active items into main slots.
                        msg.Data1 = 0;
                        if (SteedArmor != null) msg.Gear17 = SteedArmor.UniqueID;
                        if (Crop != null) msg.Gear18 = Crop.UniqueID;
                    }
                    else if (Crop != null) msg.Gear17 = Crop.UniqueID;

                    Owner.Send(msg);
                }
            }
}
class Fixture {
 static int n;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;Console.WriteLine("PASS "+label);}
 static Item I(uint x){return new Item{UniqueID=x};}
 static uint U(byte[] b,int o){return BitConverter.ToUInt32(b,o);}
 static void Main(){
 var e=new Equipment{Headgear=I(101),Necklace=I(102),Armor=I(103),WeaponR=I(104),WeaponL=I(105),Ring=I(106),Bottle=I(107),Boots=I(108),Garment=I(109),AccessoryR=I(115),AccessoryL=I(116),SteedArmor=I(117),Crop=I(118)};
 e.Owner.UsesNative5987Game=true;e.DisplayGears();
 var p=e.Owner.Last;var b=ItemPacket.EncodeNativeItemReply((byte[])p,987);
 Check(b!=null&&b.Length==100&&BitConverter.ToUInt16(b,0)==92&&BitConverter.ToUInt16(b,2)==1009,"envelope");
 Check(U(b,4)==987&&U(b,8)==123&&U(b,12)==0&&U(b,16)==46,"header and active selector");
 for(int j=0;j<9;j++)Check(U(b,36+j*4)==101+j,"main slot "+(j+1));
 for(int j=0;j<4;j++)Check(U(b,72+j*4)==115+j,"extended slot "+(j+15));
 bool zero=true;for(int j=18;j<36;j++)zero&=b[j]==0;for(int j=88;j<100;j++)zero&=b[j]==0;Check(zero,"reserved bytes");
 p.Data1=1;Check(U(ItemPacket.EncodeNativeItemReply((byte[])p,0),12)==1,"selector one");
 p.Data1=255;Check(ItemPacket.EncodeNativeItemReply((byte[])p,0)==null,"invalid selector");
 p.Data1=0;p.Id=0;Check(ItemPacket.EncodeNativeItemReply((byte[])p,0)==null,"zero owner");
 e.Owner._disguiseGarment=I(999);e.Crop=null;e.DisplayGears();b=ItemPacket.EncodeNativeItemReply((byte[])e.Owner.Last,0);
 Check(U(b,68)==999&&U(b,84)==0,"disguise and empty slot");
 e.Owner.UsesNative5987Game=false;e.Crop=I(118);e.DisplayGears();p=e.Owner.Last;
 Check(p.Data1==255&&p.Gear17==118&&p.Gear18==0,"legacy producer unchanged");
 Console.WriteLine("PASS TOTAL "+n);
 }
}
