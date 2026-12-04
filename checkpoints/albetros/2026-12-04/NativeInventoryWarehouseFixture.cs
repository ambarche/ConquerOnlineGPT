using System;
using System.Linq;
using System.Collections.Generic;
enum ItemAction:uint { Buy=1,Sell=2,Remove=3,Use=4,Equip=5,Unequip=6,QueryMoneySaved=9,Durability=17,Ping=27,DisplayGears=46 }
static class Packet {
 public class ItemInfoPacket {
  public static byte[] Create(Structures.ItemInfo i,ushort mode){return i.Bytes;}
          internal static byte[] EncodeNativeItem(byte[] legacy)
        {
            if (legacy == null || legacy.Length != 76 ||
                BitConverter.ToUInt16(legacy, 0) != 68 ||
                BitConverter.ToUInt16(legacy, 2) != 1008 ||
                BitConverter.ToUInt32(legacy, 4) == 0 ||
                BitConverter.ToUInt32(legacy, 8) == 0 ||
                BitConverter.ToUInt16(legacy, 16) < 1 ||
                BitConverter.ToUInt16(legacy, 16) > 3 ||
                BitConverter.ToUInt16(legacy, 18) > byte.MaxValue) return null;
            var frame = new byte[80];
            Buffer.BlockCopy(legacy, 0, frame, 0, 64);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)72), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, 64, frame, 68, 2);
            return frame;
        }



 }
 public static class Items {
  public static class Warehouse {
   public const byte DisplayWH=0;
           internal static bool TryDecodeNativeView(byte[] frame, out uint npc)
        {
            npc = 0;
            if (frame == null || frame.Length != 88 ||
                BitConverter.ToUInt16(frame, 0) != 80 ||
                BitConverter.ToUInt16(frame, 2) != 1102 ||
                frame[8] != DisplayWH || frame[9] != 10 ||
                BitConverter.ToUInt32(frame, 16) != 0) return false;
            npc = BitConverter.ToUInt32(frame, 4);
            return npc != 0;
        }

        // Client display receiver 0x7BD8E9 uses ushort count at +20,
        // records at +24, stride 56. Shared item setters match MsgItemInfo.
        // Use the existing ItemInfo serializer as the source of domain values.
        internal static byte[] EncodeNativeList(uint npc, IList<byte[]> items)
        {
            if (npc == 0 || items == null || items.Count > 10) return null;
            int body = 24 + Math.Max(1, items.Count) * 56;
            var frame = new byte[body + 8];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)body), 0, frame, 0, 2);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)1102), 0, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(npc), 0, frame, 4, 4);
            frame[9] = 10;
            Buffer.BlockCopy(BitConverter.GetBytes(60u), 0, frame, 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)items.Count), 0, frame, 20, 2);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || item.Length != 76 ||
                    BitConverter.ToUInt16(item, 0) != 68 || BitConverter.ToUInt16(item, 2) != 1008 ||
                    BitConverter.ToUInt32(item, 4) == 0 || BitConverter.ToUInt32(item, 8) == 0 ||
                    BitConverter.ToUInt32(item, 40) > ushort.MaxValue) return null;
                int pos = 24 + i * 56;
                Buffer.BlockCopy(item, 4, frame, pos, 8);
                Buffer.BlockCopy(item, 17, frame, pos + 8, 1);
                Buffer.BlockCopy(item, 24, frame, pos + 9, 2);
                Buffer.BlockCopy(item, 28, frame, pos + 12, 4);
                Buffer.BlockCopy(item, 33, frame, pos + 17, 4);
                Buffer.BlockCopy(item, 40, frame, pos + 22, 2);
                Buffer.BlockCopy(item, 44, frame, pos + 24, 3);
                frame[pos + 27] = item[48];
                Buffer.BlockCopy(item, 20, frame, pos + 28, 4);
                Buffer.BlockCopy(item, 52, frame, pos + 32, 12);
                Buffer.BlockCopy(item, 64, frame, pos + 48, 2);
                Buffer.BlockCopy(item, 12, frame, pos + 50, 4);
            }
            return frame;
        }



  }
 }
}
struct ItemPacket {
 public uint Id,Data1;public ItemAction Action;
         internal static byte[] EncodeNativeItemReply(byte[] legacy, uint tick)
        {
            if (legacy == null || legacy.Length != 92 ||
                BitConverter.ToUInt16(legacy, 0) != 84 ||
                BitConverter.ToUInt16(legacy, 2) != 1009) return null;
            uint action = BitConverter.ToUInt32(legacy, 12);
            if (action != (uint)ItemAction.Remove && action != (uint)ItemAction.Equip &&
                action != (uint)ItemAction.Unequip && action != (uint)ItemAction.QueryMoneySaved &&
                action != (uint)ItemAction.Durability) return null;
            var frame = new byte[100];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)92), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(tick), 0, frame, 4, 4);
            Buffer.BlockCopy(legacy, 4, frame, 8, 8);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)action), 0, frame, 16, 2);
            return frame;
        }

        internal static bool TryDecodeNativeWarehouseMoneyQuery(byte[] frame, out uint npc)
        {
            npc = 0;
            if (frame == null || frame.Length != 100 ||
                BitConverter.ToUInt16(frame, 0) != 92 || BitConverter.ToUInt16(frame, 2) != 1009 ||
                BitConverter.ToUInt32(frame, 12) != 0 ||
                BitConverter.ToUInt32(frame, 16) != (uint)ItemAction.QueryMoneySaved) return false;
            npc = BitConverter.ToUInt32(frame, 8);
            return npc != 0;
        }



}
class Npc {public uint UID=8;}
class Player {
 public uint LastNPC=8,WarehouseMoney=555;
 public bool Owner=true;public List<byte[]> Sent=new List<byte[]>();
 public List<ItemPacket> Actions=new List<ItemPacket>();
 public Structures.Warehouse Warehouses;
 public bool CanAcceptSessionInput(){return Owner;}
 public void Send(byte[] b){Sent.Add(b);}
 public void Send(ItemPacket p){Actions.Add(p);}
}
static class Extensions {
 public static Dictionary<uint,Structures.ItemInfo> ThreadSafeDictionary(this Dictionary<uint,Structures.ItemInfo> d){return new Dictionary<uint,Structures.ItemInfo>(d);}
}
static class Structures {
 public class ItemInfo {public ushort Location=5000;public byte[] Bytes;}
 public class Warehouse {
  public const byte MaxSize=60;
  public Player Owner;
  Dictionary<uint,Dictionary<uint,ItemInfo>> mItems=new Dictionary<uint,Dictionary<uint,ItemInfo>>();
  public static ushort WhToPos(uint n){return (ushort)(n==8?5000:0);}
  public Warehouse(Player p){Owner=p;p.Warehouses=this;}
  public void Set(uint id,ItemInfo i){if(!mItems.ContainsKey(8))mItems[8]=new Dictionary<uint,ItemInfo>();mItems[8][id]=i;}
              internal void ShowNative(uint npc)
            {
                if (WhToPos(npc) == 0 || !Owner.CanAcceptSessionInput()) return;
                Dictionary<uint, Structures.ItemInfo> stored;
                var items = mItems.TryGetValue(npc, out stored)
                    ? stored.ThreadSafeDictionary().Values.ToList()
                    : new List<Structures.ItemInfo>();
                if (items.Count > MaxSize) return;
                var frames = new List<byte[]>();
                for (int first = 0; first < Math.Max(1, items.Count); first += 10)
                {
                    var records = new List<byte[]>();
                    foreach (var item in items.Skip(first).Take(10))
                    {
                        if (item == null || item.Location != WhToPos(npc)) return;
                        records.Add((byte[])Packet.ItemInfoPacket.Create(item, 1));
                    }
                    var frame = Packet.Items.Warehouse.EncodeNativeList(npc, records);
                    if (frame == null) return;
                    frames.Add(frame);
                }
                foreach (var frame in frames) Owner.Send(frame);
            }



 }
}
class Handler {
 readonly Player user;readonly object nativeNpcGate=new object();Npc nativeDialogNpc=new Npc();
 public bool Nearby=true;
 public Handler(Player p){user=p;}
 bool NativeNpcNearby(Npc n){return n!=null&&Nearby&&user.Owner;}
 public void View(byte[] b){HandleNativeWarehouseView(b);}
 public void Money(byte[] b){HandleNativeWarehouseMoneyQuery(b);}
         private bool NativeWarehouseAuthorized(uint npc)
        {
            return Structures.Warehouse.WhToPos(npc) != 0 &&
                nativeDialogNpc != null && nativeDialogNpc.UID == npc &&
                user.LastNPC == npc && NativeNpcNearby(nativeDialogNpc);
        }

        private void HandleNativeWarehouseView(byte[] frame)
        {
            lock (nativeNpcGate)
            {
                uint npc;
                if (Packet.Items.Warehouse.TryDecodeNativeView(frame, out npc) &&
                    NativeWarehouseAuthorized(npc))
                    user.Warehouses.ShowNative(npc);
            }
        }

        private void HandleNativeWarehouseMoneyQuery(byte[] frame)
        {
            lock (nativeNpcGate)
            {
                uint npc;
                if (!ItemPacket.TryDecodeNativeWarehouseMoneyQuery(frame, out npc) ||
                    !NativeWarehouseAuthorized(npc)) return;
                user.Send(new ItemPacket { Id = npc, Action = ItemAction.QueryMoneySaved,
                    Data1 = user.WarehouseMoney });
            }
        }



}
class Fixture {
 static int n;
 static void Check(bool b,string label){if(!b)throw new Exception(label);n++;}
 static void U16(byte[] b,int p,ushort v){Buffer.BlockCopy(BitConverter.GetBytes(v),0,b,p,2);}
 static void U32(byte[] b,int p,uint v){Buffer.BlockCopy(BitConverter.GetBytes(v),0,b,p,4);}
 static byte[] Item(uint uid=123,ushort mode=1){
  var b=new byte[76];U16(b,0,68);U16(b,2,1008);U32(b,4,uid);U32(b,8,410009);U16(b,12,21);U16(b,14,42);U16(b,16,mode);U16(b,18,4);U32(b,20,12345);b[24]=11;b[25]=12;U16(b,28,7);b[33]=5;b[34]=3;b[35]=1;b[36]=10;U32(b,40,44);U16(b,44,1);b[46]=1;b[48]=6;U32(b,52,99);U32(b,56,1);U32(b,60,123456);U16(b,64,257);return b;
 }
 static byte[] Act(uint id,uint data,ItemAction action,int size=92){
  var b=new byte[size];U16(b,0,(ushort)(size-8));U16(b,2,1009);
  if(size==92){U32(b,4,id);U32(b,8,data);U32(b,12,(uint)action);}
  else {U32(b,8,id);U32(b,12,data);U32(b,16,(uint)action);}
  return b;
 }
 static byte[] View(uint id=8,byte action=0,byte type=10){var b=new byte[88];U16(b,0,80);U16(b,2,1102);U32(b,4,id);b[8]=action;b[9]=type;return b;}
 static void Main(){
  foreach(ushort mode in new ushort[]{1,2,3}){
   var old=Item(123,mode);var original=(byte[])old.Clone();var b=Packet.ItemInfoPacket.EncodeNativeItem(old);
   Check(b.Length==80&&BitConverter.ToUInt16(b,0)==72&&BitConverter.ToUInt16(b,2)==1008,"1008 header");
   Check(b.Skip(2).Take(62).SequenceEqual(old.Skip(2).Take(62)),"prefix retained");
   Check(BitConverter.ToUInt16(b,68)==257&&b.Skip(64).Take(4).All(x=>x==0)&&b.Skip(70).All(x=>x==0),"quantity / neutral extension");
   Check(old.SequenceEqual(original),"legacy unchanged");
  }
  Check(Packet.ItemInfoPacket.EncodeNativeItem(Item(0))==null,"zero UID");
  Check(Packet.ItemInfoPacket.EncodeNativeItem(Item(1,4))==null,"unsupported mode");
  Check(Packet.ItemInfoPacket.EncodeNativeItem(new byte[75])==null,"short item");
  var stored=Item();U16(stored,18,5000);Check(Packet.ItemInfoPacket.EncodeNativeItem(stored)==null,"warehouse not inventory");
  foreach(var a in new[]{ItemAction.Remove,ItemAction.Equip,ItemAction.Unequip,ItemAction.QueryMoneySaved,ItemAction.Durability}){
   var f=ItemPacket.EncodeNativeItemReply(Act(8,123,a),55);
   Check(f.Length==100&&BitConverter.ToUInt16(f,0)==92&&BitConverter.ToUInt32(f,4)==55&&BitConverter.ToUInt32(f,8)==8&&BitConverter.ToUInt32(f,12)==123&&BitConverter.ToUInt16(f,16)==(ushort)a&&f.Skip(18).All(x=>x==0),"action "+a);
  }
  Check(ItemPacket.EncodeNativeItemReply(Act(8,1,ItemAction.DisplayGears),55)==null,"unqualified gear action");
  Check(ItemPacket.EncodeNativeItemReply(Act(8,1,ItemAction.Ping,100),55)==null,"already native");
  uint npc;
  Check(ItemPacket.TryDecodeNativeWarehouseMoneyQuery(Act(8,0,ItemAction.QueryMoneySaved,100),out npc)&&npc==8,"money query");
  Check(!ItemPacket.TryDecodeNativeWarehouseMoneyQuery(Act(8,1,ItemAction.QueryMoneySaved,100),out npc),"money query extra value");
  Check(!ItemPacket.TryDecodeNativeWarehouseMoneyQuery(Act(8,0,ItemAction.Buy,100),out npc),"buy rejected");
  Check(Packet.Items.Warehouse.TryDecodeNativeView(View(),out npc)&&npc==8,"view");
  Check(!Packet.Items.Warehouse.TryDecodeNativeView(View(8,1),out npc),"deposit rejected");
  Check(!Packet.Items.Warehouse.TryDecodeNativeView(View(8,2),out npc),"withdraw rejected");
  Check(!Packet.Items.Warehouse.TryDecodeNativeView(View(8,0,11),out npc),"other type rejected");
  Check(!Packet.Items.Warehouse.TryDecodeNativeView(new byte[40],out npc),"short view");
  var empty=Packet.Items.Warehouse.EncodeNativeList(8,new byte[0][]);
  Check(empty.Length==88&&BitConverter.ToUInt16(empty,20)==0,"empty view");
  var list=Packet.Items.Warehouse.EncodeNativeList(8,new[]{Item(),Item(124)});
  Check(list.Length==144&&BitConverter.ToUInt16(list,0)==136&&BitConverter.ToUInt16(list,20)==2,"list header");
  Check(BitConverter.ToUInt32(list,24)==123&&BitConverter.ToUInt32(list,80)==124,"56 stride");
  Check(list[33]==11&&list[34]==12&&list[41]==5&&list[42]==3&&list[43]==1&&list[44]==10,"gems plus bless free enchant");
  Check(BitConverter.ToUInt16(list,46)==44&&BitConverter.ToUInt16(list,48)==1&&list[50]==1&&list[51]==6,"green text suspicious lock color");
  Check(BitConverter.ToUInt32(list,52)==12345&&BitConverter.ToUInt32(list,56)==99&&BitConverter.ToUInt32(list,60)==1&&BitConverter.ToUInt32(list,64)==123456,"socket composition ins and retained timer");
  Check(BitConverter.ToUInt32(list,68)==0&&BitConverter.ToUInt16(list,72)==257&&BitConverter.ToUInt16(list,74)==21&&BitConverter.ToUInt16(list,76)==42,"quantity and durability");
  Check(list.Skip(list.Length-8).All(x=>x==0),"footer reserved");
  Check(Packet.Items.Warehouse.EncodeNativeList(8,Enumerable.Repeat(Item(),11).ToList())==null,"bounded chunk");
  var bad=Item();U32(bad,40,65536);Check(Packet.Items.Warehouse.EncodeNativeList(8,new[]{bad})==null,"no narrowing overflow");
  var p=new Player();var wh=new Structures.Warehouse(p);var h=new Handler(p);
  h.View(View(9));Check(p.Sent.Count==0,"unknown storage");
  h.Nearby=false;h.View(View());Check(p.Sent.Count==0,"distance");
  h.Nearby=true;p.Owner=false;h.View(View());Check(p.Sent.Count==0,"stale owner");
  p.Owner=true;h.View(View());Check(p.Sent.Count==1&&BitConverter.ToUInt16(p.Sent[0],20)==0,"empty storage response");
  for(uint i=1;i<=11;i++)wh.Set(i,new Structures.ItemInfo{Bytes=Item(i)});
  h.View(View());Check(p.Sent.Count==3&&BitConverter.ToUInt16(p.Sent[1],20)==10&&BitConverter.ToUInt16(p.Sent[2],20)==1,"chunks");
  wh.Set(12,new Structures.ItemInfo{Bytes=Item(12),Location=0});h.View(View());Check(p.Sent.Count==3,"bad location rejects entire list");
  h.Money(Act(8,0,ItemAction.QueryMoneySaved,100));Check(p.Actions.Count==1&&p.Actions[0].Id==8&&p.Actions[0].Data1==555,"authorized read money");
  p.LastNPC=4;h.Money(Act(8,0,ItemAction.QueryMoneySaved,100));Check(p.Actions.Count==1,"wrong current NPC");
  Console.WriteLine("NATIVE_INVENTORY_WAREHOUSE_FIXTURE_PASS "+n);
 }
}
