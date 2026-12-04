using System;
using System.Collections.Generic;
using System.Threading;
using System.Linq;
enum ItemLocation:ushort {Head=1,ALTGarment=29,ALTFan=30,ALTTower=31,ALTSteed=32}
static class Kernel{
 static readonly ReaderWriterLockSlim worldGate=new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion);
 public static bool ShutdownRequested;
 public static bool ExclusiveItemWorldBoundaryHeld{get{return worldGate.IsWriteLockHeld&&!ShutdownRequested;}}
 public static void Read(Action a){worldGate.EnterReadLock();try{a();}finally{worldGate.ExitReadLock();}}
 public static bool UpgradeHeld{get{return worldGate.IsUpgradeableReadLockHeld;}}
         internal static void RunNativeReceive(Action action)
        {
            if (ShutdownRequested) return;
            worldGate.EnterUpgradeableReadLock();
            try { if (!ShutdownRequested) action(); }
            finally { worldGate.ExitUpgradeableReadLock(); }
        }

        internal static bool TryRunExclusiveItemMutation(Action action)
        {
            if (action == null || ShutdownRequested || !worldGate.IsUpgradeableReadLockHeld ||
                worldGate.IsReadLockHeld || worldGate.IsWriteLockHeld) return false;
            if (!worldGate.TryEnterWriteLock(1000)) return false;
            try
            {
                if (ShutdownRequested) return false;
                action();
                return true;
            }
            finally { worldGate.ExitWriteLock(); }
        }



}
static class Database{
 internal enum ItemMoveResult{Rejected,Committed,Indeterminate}
 internal struct ItemPositionMove{public uint Uid;public ushort From,To;public ItemPositionMove(uint u,ushort f,ushort t){Uid=u;From=f;To=t;}}
         internal static bool IsItemEquipmentPosition(ushort position)
        {
            return (position >= 1 && position <= 12) ||
                (position >= 15 && position <= 18) ||
                (position >= 21 && position <= 32);
        }

        private static bool IsItemStoragePosition(ushort position)
        {
            return position == 0 || IsItemEquipmentPosition(position) ||
                (position >= 5000 && position <= 5006);
        }


         internal static bool ValidLoadedItemPositions(IDictionary<uint, ushort> positions)
        {
            if (positions == null || positions.Count > 488) return false;
            var counts = new Dictionary<ushort, int>();
            foreach (var row in positions)
            {
                if (row.Key == 0 || !IsItemStoragePosition(row.Value)) return false;
                int count;
                counts.TryGetValue(row.Value, out count);
                int limit = row.Value == 0 ? 40 : IsItemEquipmentPosition(row.Value) ? 1 : 60;
                if (++count > limit) return false;
                counts[row.Value] = count;
            }
            return true;
        }

        // Called only after the complete native load has been validated.
        private static void PublishLoadedNativeItem(Player entity, Structures.ItemInfo item)
        {
            if (item.Location == 0) entity.Inventory.Add(item.UniqueID, item);
            else if (IsItemEquipmentPosition(item.Location))
                entity.Equipment.SetSlot(item, (ItemLocation)item.Location);
            else
                entity.Warehouses.LoadItem(item, Structures.Warehouse.PosToWH(item.Location));
        }



 public static void Publish(Player p,Structures.ItemInfo i){PublishLoadedNativeItem(p,i);}
}
class Player{
 public Dictionary<uint,Structures.ItemInfo> Inventory=new Dictionary<uint,Structures.ItemInfo>();
 public Structures.Warehouse Warehouses;
 public Structures.Equipment Equipment=new Structures.Equipment();
 public bool Owner=true,Disconnected;
 public int Calls,Published;
 public Database.ItemMoveResult Next=Database.ItemMoveResult.Committed;
 public Database.ItemPositionMove Last;
 public Player(){Warehouses=new Structures.Warehouse(this);}
 public Database.ItemMoveResult CommitNativeItemPositionPlan(Func<Database.ItemPositionMove[]> plan,Action publish){
  if(!Kernel.ExclusiveItemWorldBoundaryHeld||!Owner)return Database.ItemMoveResult.Rejected;
  var p=plan();if(p==null)return Database.ItemMoveResult.Rejected;
  Calls++;Last=p[0];
  if(Next==Database.ItemMoveResult.Committed){publish();Published++;}
  return Next;
 }
 public void Disconnect(bool save){if(save)throw new Exception("uncertain must not save");Disconnected=true;}
}
static class Structures{
 public class ItemInfo{public uint UniqueID;public ushort Location;}
 public class Equipment{public Dictionary<ItemLocation,ItemInfo> Slots=new Dictionary<ItemLocation,ItemInfo>();public void SetSlot(ItemInfo i,ItemLocation loc){Slots.Add(loc,i);}}
 public class Warehouse{
  public Player Owner;
  const int MaxSize=60;
  Dictionary<uint,Dictionary<uint,ItemInfo>> mItems=new Dictionary<uint,Dictionary<uint,ItemInfo>>();
  public Warehouse(Player p){Owner=p;}
  public static ushort WhToPos(uint id){return (ushort)(id==8?5000:0);}
  public static ushort PosToWH(uint pos){return (ushort)(pos==5000?8:0);}
  public void LoadItem(ItemInfo i,uint npc){if(!mItems.ContainsKey(npc))mItems[npc]=new Dictionary<uint,ItemInfo>();mItems[npc].Add(i.UniqueID,i);}
  public ItemInfo Get(uint uid){ItemInfo i;return mItems.ContainsKey(8)&&mItems[8].TryGetValue(uid,out i)?i:null;}
              internal Database.ItemMoveResult MoveNative(uint npc, uint uid, bool deposit)
            {
                if (uid == 0 || WhToPos(npc) == 0) return Database.ItemMoveResult.Rejected;
                ItemInfo item = null;
                Dictionary<uint, ItemInfo> stored = null;
                ushort position = WhToPos(npc);
                return Owner.CommitNativeItemPositionPlan(() =>
                {
                    mItems.TryGetValue(npc, out stored);
                    if (deposit)
                    {
                        if (!Owner.Inventory.TryGetValue(uid, out item) || item == null ||
                            item.UniqueID != uid || item.Location != 0 ||
                            (stored != null && (stored.Count >= MaxSize || stored.ContainsKey(uid))))
                            return null;
                    }
                    else
                    {
                        if (stored == null || !stored.TryGetValue(uid, out item) || item == null ||
                            item.UniqueID != uid || item.Location != position ||
                            Owner.Inventory.Count >= 40 || Owner.Inventory.ContainsKey(uid))
                            return null;
                    }
                    return new[] { new Database.ItemPositionMove(uid,
                        deposit ? (ushort)0 : position, deposit ? position : (ushort)0) };
                }, () =>
                {
                    // No network sends or queued SQL within publication.
                    if (deposit)
                    {
                        if (!Owner.Inventory.Remove(uid)) throw new InvalidOperationException("Inventory changed");
                        if (stored == null)
                        {
                            stored = new Dictionary<uint, ItemInfo>();
                            mItems.Add(npc, stored);
                        }
                        item.Location = position;
                        stored.Add(uid, item);
                    }
                    else
                    {
                        if (!stored.Remove(uid)) throw new InvalidOperationException("Warehouse changed");
                        item.Location = 0;
                        Owner.Inventory.Add(uid, item);
                    }
                });
            }



 }
}
namespace Packet.Items{
 static class Warehouse{
  const byte AddItem=1,RemoveItem=2;
          internal static bool TryDecodeNativeMove(byte[] frame, out uint npc, out uint uid, out bool deposit)
        {
            npc = uid = 0;
            deposit = false;
            if (frame == null || frame.Length != 88 ||
                BitConverter.ToUInt16(frame, 0) != 80 || BitConverter.ToUInt16(frame, 2) != 1102 ||
                (frame[8] != AddItem && frame[8] != RemoveItem) || frame[9] != 10 ||
                BitConverter.ToUInt16(frame, 10) != 0) return false;
            npc = BitConverter.ToUInt32(frame, 4);
            uid = BitConverter.ToUInt32(frame, 16);
            deposit = frame[8] == AddItem;
            return npc != 0 && uid != 0;
        }



 }
}
class Handler{
 Player user;readonly object nativeNpcGate=new object();
 public bool Authorized=true;
 public Handler(Player p){user=p;}
 bool NativeWarehouseAuthorized(uint npc){return Authorized&&npc==8&&user.Owner;}
         internal Database.ItemMoveResult DispatchNativeWarehouseMutation(byte[] frame)
        {
            uint npc, uid;
            bool deposit;
            if (!Packet.Items.Warehouse.TryDecodeNativeMove(frame, out npc, out uid, out deposit))
                return Database.ItemMoveResult.Rejected;
            var result = Database.ItemMoveResult.Rejected;
            Kernel.TryRunExclusiveItemMutation(() =>
            {
                lock (nativeNpcGate)
                {
                    if (NativeWarehouseAuthorized(npc))
                        result = user.Warehouses.MoveNative(npc, uid, deposit);
                }
            });
            if (result == Database.ItemMoveResult.Indeterminate)
                user.Disconnect(false);
            return result;
        }


}
class Fixture{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Structures.ItemInfo I(uint uid,ushort pos=0){return new Structures.ItemInfo{UniqueID=uid,Location=pos};}
 static byte[] Frame(uint npc,uint uid,byte a){var f=new byte[88];f[0]=80;f[2]=78;f[3]=4;Buffer.BlockCopy(BitConverter.GetBytes(npc),0,f,4,4);f[8]=a;f[9]=10;Buffer.BlockCopy(BitConverter.GetBytes(uid),0,f,16,4);return f;}
 static Database.ItemMoveResult Dispatch(Handler h,byte[] f){var result=Database.ItemMoveResult.Rejected;Kernel.RunNativeReceive(()=>result=h.DispatchNativeWarehouseMutation(f));return result;}
 static void Main(){
  Check(!Kernel.TryRunExclusiveItemMutation(()=>{}),"outside");
  Kernel.Read(()=>Check(!Kernel.TryRunExclusiveItemMutation(()=>{}),"ordinary read cannot upgrade"));
  Kernel.RunNativeReceive(()=>{
   Check(Kernel.UpgradeHeld&&!Kernel.ExclusiveItemWorldBoundaryHeld,"upgradeable");
   Check(Kernel.TryRunExclusiveItemMutation(()=>Check(Kernel.ExclusiveItemWorldBoundaryHeld,"exclusive")),"upgrade succeeds");
   Check(!Kernel.ExclusiveItemWorldBoundaryHeld,"downgrade");
   Kernel.Read(()=>Check(!Kernel.TryRunExclusiveItemMutation(()=>{}),"nested read denied"));
  });
  Check(!Kernel.UpgradeHeld,"released");
  try{Kernel.RunNativeReceive(()=>Kernel.TryRunExclusiveItemMutation(()=>{throw new Exception("fixture");}));}catch(Exception){}
  Check(!Kernel.UpgradeHeld&&!Kernel.ExclusiveItemWorldBoundaryHeld,"exception released");
  using(var entered=new ManualResetEvent(false))using(var release=new ManualResetEvent(false)){
   var t=new Thread(()=>Kernel.Read(()=>{entered.Set();release.WaitOne();}));t.Start();entered.WaitOne();
   Kernel.RunNativeReceive(()=>Check(!Kernel.TryRunExclusiveItemMutation(()=>{}),"read contention timeout"));
   release.Set();t.Join();
  }
  Kernel.ShutdownRequested=true;int called=0;Kernel.RunNativeReceive(()=>called++);Check(called==0,"shutdown");Kernel.ShutdownRequested=false;
  var positions=new Dictionary<uint,ushort>{{1,0},{2,29},{3,30},{4,31},{5,32},{6,5000}};
  Check(Database.ValidLoadedItemPositions(positions),"all alternate positions");
  positions[7]=29;Check(!Database.ValidLoadedItemPositions(positions),"duplicate equipment");positions.Remove(7);
  positions[7]=13;Check(!Database.ValidLoadedItemPositions(positions),"unknown slot");positions.Remove(7);
  positions[7]=5007;Check(!Database.ValidLoadedItemPositions(positions),"unknown warehouse");positions.Remove(7);
  var many=new Dictionary<uint,ushort>();for(uint j=1;j<=41;j++)many[j]=0;
  Check(!Database.ValidLoadedItemPositions(many),"inventory cap");many.Clear();for(uint j=1;j<=61;j++)many[j]=5000;Check(!Database.ValidLoadedItemPositions(many),"warehouse cap");
  var p=new Player();foreach(var row in positions)Database.Publish(p,I(row.Key,row.Value));
  Check(p.Inventory.Count==1&&p.Equipment.Slots.Count==4&&p.Warehouses.Get(6).Location==5000,"classified load");
  var h=new Handler(p);uint npc,uid;bool dep;
  Check(Packet.Items.Warehouse.TryDecodeNativeMove(Frame(8,1,1),out npc,out uid,out dep)&&npc==8&&uid==1&&dep,"deposit layout");
  Check(Packet.Items.Warehouse.TryDecodeNativeMove(Frame(8,6,2),out npc,out uid,out dep)&&!dep,"withdraw layout");
  Check(!Packet.Items.Warehouse.TryDecodeNativeMove(Frame(8,0,1),out npc,out uid,out dep),"zero uid");
  Check(!Packet.Items.Warehouse.TryDecodeNativeMove(Frame(8,1,0),out npc,out uid,out dep),"view not mutation");
  var bad=Frame(8,1,1);bad[9]=11;Check(!Packet.Items.Warehouse.TryDecodeNativeMove(bad,out npc,out uid,out dep),"wrong type");
  bad=Frame(8,1,1);bad[10]=1;Check(!Packet.Items.Warehouse.TryDecodeNativeMove(bad,out npc,out uid,out dep),"nonzero selector");
  Check(h.DispatchNativeWarehouseMutation(Frame(8,1,1))==Database.ItemMoveResult.Rejected&&p.Calls==0,"not in receive");
  h.Authorized=false;Check(Dispatch(h,Frame(8,1,1))==Database.ItemMoveResult.Rejected&&p.Calls==0,"wrong NPC context");h.Authorized=true;
  Check(Dispatch(h,Frame(8,99,1))==Database.ItemMoveResult.Rejected&&p.Calls==0,"unknown item");
  p.Next=Database.ItemMoveResult.Rejected;Check(Dispatch(h,Frame(8,1,1))==Database.ItemMoveResult.Rejected&&p.Inventory.ContainsKey(1)&&p.Warehouses.Get(1)==null,"rollback no publication");
  p.Next=Database.ItemMoveResult.Committed;Check(Dispatch(h,Frame(8,1,1))==Database.ItemMoveResult.Committed&&!p.Inventory.ContainsKey(1)&&p.Warehouses.Get(1).Location==5000&&p.Last.From==0&&p.Last.To==5000,"deposit published");
  Check(Dispatch(h,Frame(8,1,1))==Database.ItemMoveResult.Rejected,"duplicate deposit");
  Check(Dispatch(h,Frame(8,1,2))==Database.ItemMoveResult.Committed&&p.Inventory[1].Location==0&&p.Warehouses.Get(1)==null&&p.Last.From==5000&&p.Last.To==0,"withdraw published");
  for(uint j=100;j<139;j++)p.Inventory.Add(j,I(j));
  Check(Dispatch(h,Frame(8,6,2))==Database.ItemMoveResult.Rejected&&p.Warehouses.Get(6)!=null,"full inventory");
  p.Inventory.Clear();p.Inventory.Add(1,I(1));p.Next=Database.ItemMoveResult.Indeterminate;
  Check(Dispatch(h,Frame(8,1,1))==Database.ItemMoveResult.Indeterminate&&p.Disconnected&&p.Inventory.ContainsKey(1),"uncertain disconnect no save");
  Console.WriteLine("ITEM_DISPATCH_FIXTURE_PASS "+n);
 }
}
