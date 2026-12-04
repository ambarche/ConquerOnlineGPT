using Core.Enum;
using System;
using System.Collections.Generic;
namespace Core.Enum{enum ItemAction{Remove,Unequip}}
enum ItemLocation:ushort{Head=1}
namespace Packet {
 class ItemPacket {public Core.Enum.ItemAction Action;public uint Id;public ushort Data1Low;}
 static class ItemInfoPacket{public static object Create(Structures.ItemInfo i,int t){return i;}}
}
static class Database {public static int Writes;public static void ModifyItem(object v,string f,uint uid){Writes++;}}
static class Ext {public static void ThreadSafeAdd<K,V>(this Dictionary<K,V> d,K k,V v){d.Add(k,v);}}
class Player {public Dictionary<uint,Structures.ItemInfo> Inventory=new Dictionary<uint,Structures.ItemInfo>();public bool Owner=true;public bool CanAcceptSessionInput(){return Owner;}public int Sends;public void Send(object p){Sends++;}public void Recalculate(){}}
static class Structures{
 public class ItemInfo {public uint UniqueID;public ushort Location;}
 public class Warehouse {
  public Player Owner;public const byte MaxSize=60;
  Dictionary<uint,Dictionary<uint,ItemInfo>> mItems=new Dictionary<uint,Dictionary<uint,ItemInfo>>();
  public Warehouse(Player p){Owner=p;}
  public static ushort WhToPos(uint id){return (ushort)(id==8?5000:0);}
  public void Show(uint id){}
  public void Fill(int n){var d=new Dictionary<uint,ItemInfo>();for(uint i=100;i<100+n;i++)d[i]=new ItemInfo{UniqueID=i,Location=5000};mItems[8]=d;}
  public bool Contains(uint uid){return mItems.ContainsKey(8)&&mItems[8].ContainsKey(uid);}
  public void Corrupt(uint uid){mItems[8][uid].Location=0;}
              public void Add(Structures.ItemInfo i, UInt32 npc)
            {
                Structures.ItemInfo owned;
                if (i == null || WhToPos(npc) == 0 || !Owner.CanAcceptSessionInput() ||
                    i.Location != 0 || !Owner.Inventory.TryGetValue(i.UniqueID, out owned) ||
                    !object.ReferenceEquals(i, owned)) return;
                if (!mItems.ContainsKey(npc))
                    mItems.ThreadSafeAdd(npc, new Dictionary<uint, Structures.ItemInfo>());
                if (mItems[npc].Count >= MaxSize || mItems[npc].ContainsKey(i.UniqueID)) return;
                mItems[npc].Add(i.UniqueID, i);
                Owner.Send(new Packet.ItemPacket { Action= Core.Enum.ItemAction.Remove, Id = i.UniqueID});
                i.Location= WhToPos(npc);
                Database.ModifyItem(i.Location,"Position", i.UniqueID);
                Owner.Inventory.Remove(i.UniqueID);
                Show(npc);
            }
            public void Remove(UInt32 uid, UInt32 npc)
            {
                if (WhToPos(npc) == 0 || !Owner.CanAcceptSessionInput() || Owner.Inventory.Count >= 40) return;
                if (mItems.ContainsKey(npc))
                {
                    if (mItems[npc].ContainsKey(uid) && !Owner.Inventory.ContainsKey(uid))
                    {
                        ItemInfo i = this.mItems[npc][uid];
                        if (i == null || i.Location != WhToPos(npc)) return;
                        this.mItems[npc].Remove(uid);
                        i.Location = 0;
                        Database.ModifyItem(i.Location, "Position", i.UniqueID);
                        Owner.Send(Packet.ItemInfoPacket.Create(i, 1));
                        Owner.Inventory.Add(i.UniqueID, i);
                        Show(npc);
                        /*if (Owner.LastNPC == npc || Owner.LastNPC == 12)
                            Owner.Send(new Game_WarehouseAction().Remove(uid, Owner.Hero));
                        if (!fromDB)
                            Owner.Hero.UpdateItem(uid, "Warehouse", 0);
                        else
                            Owner.SqlCmdQueue.Enqueue(new MysqlCommand(CommandType.DELETE).Delete("heroitems", "identifier", uid));*/
                    }
                }
            }

 }
 public class Equipment {
  public Player Owner;public ItemInfo Equipped;
  public ItemInfo GetItemBySlot(ItemLocation l){return Equipped;}
  public void SetSlot(ItemInfo i,ItemLocation l){Equipped=i;}
  public void ShowOthersGear(ItemLocation l){}public void DisplayGears(){}
              public void UnequipItem(ItemLocation loc)
            {
                if (Owner.Inventory.Count >= 40 || !Owner.CanAcceptSessionInput()) return;
                var itm = GetItemBySlot(loc);
                if (itm != null)
                {
                    if (Owner.Inventory.ContainsKey(itm.UniqueID))
                        return;
                    Owner.Send(new Packet.ItemPacket { Id = itm.UniqueID, Action = ItemAction.Unequip, Data1Low = itm.Location});
                    itm.Location = 0;
                    Database.ModifyItem(itm.Location, "Position", itm.UniqueID);
                    SetSlot(null, loc);
                    Owner.Inventory.Add(itm.UniqueID, itm);
                    Owner.Recalculate();
                    ShowOthersGear(loc);
                    DisplayGears();
                }
            }

 }
}
class Fixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Structures.ItemInfo I(uint id,ushort pos=0){return new Structures.ItemInfo{UniqueID=id,Location=pos};}
 static void Main(){
  var p=new Player();var w=new Structures.Warehouse(p);var i=I(1);p.Inventory.Add(1,i);
  w.Add(i,999);Check(Database.Writes==0&&p.Inventory.ContainsKey(1),"unknown warehouse");
  w.Add(I(1),8);Check(Database.Writes==0,"wrong object");
  p.Owner=false;w.Add(i,8);Check(Database.Writes==0,"stale deposit");p.Owner=true;
  w.Fill(60);w.Add(i,8);Check(Database.Writes==0,"full warehouse");
  w.Fill(0);w.Add(i,8);Check(Database.Writes==1&&w.Contains(1)&&!p.Inventory.ContainsKey(1),"existing deposit path");
  for(uint j=2;j<=41;j++)p.Inventory.Add(j,I(j));w.Remove(1,8);Check(Database.Writes==1&&w.Contains(1),"full inventory");
  p.Inventory.Clear();p.Owner=false;w.Remove(1,8);Check(Database.Writes==1,"stale withdraw");p.Owner=true;
  w.Remove(1,8);Check(Database.Writes==2&&p.Inventory.ContainsKey(1)&&!w.Contains(1),"existing withdraw");
  w.Fill(1);w.Corrupt(100);w.Remove(100,8);Check(Database.Writes==2,"bad stored location");
  var e=new Structures.Equipment{Owner=p,Equipped=I(999,1)};p.Inventory.Clear();for(uint j=1;j<=40;j++)p.Inventory.Add(j,I(j));
  e.UnequipItem(ItemLocation.Head);Check(Database.Writes==2&&e.Equipped!=null,"full inventory unequip");
  p.Inventory.Clear();p.Owner=false;e.UnequipItem(ItemLocation.Head);Check(Database.Writes==2,"stale unequip");p.Owner=true;
  e.UnequipItem(ItemLocation.Head);Check(Database.Writes==3&&e.Equipped==null&&p.Inventory.ContainsKey(999),"existing unequip");
  Console.WriteLine("ITEM_CAPACITY_FIXTURE_PASS "+n);
 }
}
