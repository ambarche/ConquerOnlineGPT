using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game
{
    public partial class Structures
    {
        public class Warehouse
        {
            // Keep the clicked UID for distance checks and replies. Share the script and storage only.
            internal static uint StorageNpc(uint npc) { return npc == 7762 ? 44u : npc; }

            public static ushort WhToPos(uint Where)//Warehouse ID gives Item position
            {
                ushort toRet = 0;
                switch (StorageNpc(Where))
                {
                    case 8:
                        toRet = 5000;
                        break;
                    case 10012:
                        toRet = 5001;
                        break;
                    case 10028:
                        toRet = 5002;
                        break;
                    case 10011:
                        toRet = 5003;
                        break;
                    case 10027:
                        toRet = 5004;
                        break;
                    case 4101:
                        toRet = 5005;
                        break;
                    case 44:
                        toRet = 5006;
                        break;
                }
                return toRet;
            }
            public static ushort PosToWH(uint Where)//Item location gives warehouse ID
            {
                ushort toRet = 0;
                switch (Where)
                {
                    case 5000:
                        toRet = 8;
                        break;
                    case 5001:
                        toRet = 10012;
                        break;
                    case 5002:
                        toRet = 10028;
                        break;
                    case 5003:
                        toRet = 10011;
                        break;
                    case 5004:
                        toRet = 10027;
                        break;
                    case 5005:
                        toRet = 4101;
                        break;
                    case 5006:
                        toRet = 44;
                        break;
                }
                return toRet;
            }
            public Player Owner;
            private Dictionary<UInt32, Dictionary<UInt32, Structures.ItemInfo>> mItems;
            public const byte MaxSize = 60;
            public Warehouse(Player c)
            {
                Owner = c;               
                mItems = new Dictionary<UInt32, Dictionary<UInt32, Structures.ItemInfo>>();
            }
            public List<Structures.ItemInfo> GetItemID(UInt32 itemid, UInt32 npc)
            {
                uint key = StorageNpc(npc);
                List<Structures.ItemInfo> list = new List<Structures.ItemInfo>();
                if (mItems.ContainsKey(key))
                {
                    foreach (Structures.ItemInfo i in mItems[key].ThreadSafeDictionary().Values)
                    {
                        if (i.StaticID == itemid)
                            list.Add(i);
                    }
                }
                return list;
            }
            public Structures.ItemInfo Get(UInt32 uid, UInt32 npc)
            {
                uint key = StorageNpc(npc);
                Structures.ItemInfo i = null;
                if (mItems.ContainsKey(key))
                {
                    mItems[key].TryGetValue(uid, out i);
                }
                return i;
            }
            public Boolean RoomFor(UInt32 npc, Byte count)
            {
                uint key = StorageNpc(npc);
                if (mItems.ContainsKey(key))
                {
                    return mItems[key].Count + count <= MaxSize;
                }
                return false;
            }
            internal ushort FirstFreePosition() { return FreePosition(1); }
            internal ushort FreePosition(int required)
            {
                for (ushort position = 5000; position <= 5006; position++)
                {
                    Dictionary<uint, ItemInfo> stored;
                    int used = mItems.TryGetValue(PosToWH(position), out stored) ? stored.Count : 0;
                    if (used >= MaxSize) continue;
                    required -= MaxSize - used;
                    if (required <= 0) return position;
                }
                return 0;
            }
            public void LoadItem(Structures.ItemInfo i, UInt32 npc)
            {
                uint key = StorageNpc(npc);
                if (!mItems.ContainsKey(key))
                    mItems.ThreadSafeAdd(key, new Dictionary<uint, Structures.ItemInfo>());
                mItems[key].Add(i.UniqueID, i);
            }
            internal void ShowNative(uint npc)
            {
                uint key = StorageNpc(npc);
                if (WhToPos(npc) == 0 || !Owner.CanAcceptSessionInput()) return;
                Dictionary<uint, Structures.ItemInfo> stored;
                var items = mItems.TryGetValue(key, out stored)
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
                foreach (var item in items) Owner.SendItemBonuses(item);
                Handler.PlayJournal.Write(Owner, "vip", "warehouse view npc=" + npc + " sent items=" + items.Count);
            }


            public void Show(UInt32 npc)
            {
                uint key = StorageNpc(npc);
                List<Structures.ItemInfo> items = new List<Structures.ItemInfo>();
                if (!mItems.ContainsKey(key))
                    mItems.ThreadSafeAdd(key, new Dictionary<uint, Structures.ItemInfo>());
                foreach (Structures.ItemInfo i in mItems[key].ThreadSafeDictionary().Values)
                {
                    items.Add(i);
                    if (items.Count == 10)
                    {
                        Owner.Send(Packet.Items.Warehouse.ShowItems(items, this, npc));
                        //Owner.Send(new WarehouseItem(items, Owner));
                        items = new List<Structures.ItemInfo>();
                    }
                }
                if (items.Count > 0)
                {
                    Owner.Send(Packet.Items.Warehouse.ShowItems(items, this, npc));
                    //Owner.Send(new WarehouseItem(items, Owner));
                }
            }
            // Source-integrated owner operation; caller must enter the exclusive
            // boundary and qualify all legacy queued item writers before admission.
            internal Database.ItemMoveResult MoveNative(uint npc, uint uid, bool deposit)
            {
                uint key = StorageNpc(npc);
                if (uid == 0 || WhToPos(npc) == 0) return Database.ItemMoveResult.Rejected;
                ItemInfo item = null;
                Dictionary<uint, ItemInfo> stored = null;
                ushort position = WhToPos(npc);
                byte[] ack = null;
                byte[] inventoryReply = null;
                var result = Owner.CommitNativeItemPositionPlan(() =>
                {
                    mItems.TryGetValue(key, out stored);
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
                    var legacyItem = (byte[])Packet.ItemInfoPacket.Create(item, 1);
                    ack = Packet.Items.Warehouse.EncodeNativeMutationAck(npc, uid, deposit, deposit ? legacyItem : null);
                    if (ack == null) return null;
                    if (deposit)
                        inventoryReply = (byte[])new Packet.ItemPacket { Action = Core.Enum.ItemAction.Remove, Id = uid };
                    else
                    {
                        // Only the outbound copy gets the inventory position.
                        inventoryReply = legacyItem;
                        inventoryReply[18] = inventoryReply[19] = 0;
                        if (Packet.ItemInfoPacket.EncodeNativeItem(inventoryReply) == null) return null;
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
                            mItems.Add(key, stored);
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
                if (result == Database.ItemMoveResult.Committed)
                {
                    // Exact mutation acknowledgment, not a repeated full warehouse list.
                    Owner.Send(ack);
                    Owner.Send(inventoryReply);
                    Owner.SendItemBonuses(item);
                }
                return result;
            }


            public void Add(Structures.ItemInfo i, UInt32 npc)
            {
                uint key = StorageNpc(npc);
                Structures.ItemInfo owned;
                if (i == null || WhToPos(npc) == 0 || !Owner.CanAcceptSessionInput() ||
                    i.Location != 0 || !Owner.Inventory.TryGetValue(i.UniqueID, out owned) ||
                    !object.ReferenceEquals(i, owned)) return;
                if (!mItems.ContainsKey(key))
                    mItems.ThreadSafeAdd(key, new Dictionary<uint, Structures.ItemInfo>());
                if (mItems[key].Count >= MaxSize || mItems[key].ContainsKey(i.UniqueID)) return;
                mItems[key].Add(i.UniqueID, i);
                Owner.Send(new Packet.ItemPacket { Action= Core.Enum.ItemAction.Remove, Id = i.UniqueID});
                i.Location= WhToPos(npc);
                Database.ModifyItem(i.Location,"Position", i.UniqueID);
                Owner.Inventory.Remove(i.UniqueID);
                Show(npc);
            }
            public void Remove(UInt32 uid, UInt32 npc)
            {
                uint key = StorageNpc(npc);
                if (WhToPos(npc) == 0 || !Owner.CanAcceptSessionInput() || Owner.Inventory.Count >= 40) return;
                if (mItems.ContainsKey(key))
                {
                    if (mItems[key].ContainsKey(uid) && !Owner.Inventory.ContainsKey(uid))
                    {
                        ItemInfo i = this.mItems[key][uid];
                        if (i == null || i.Location != WhToPos(npc)) return;
                        this.mItems[key].Remove(uid);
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
    }
}
