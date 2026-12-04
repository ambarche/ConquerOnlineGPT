using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Data.SqlClient;
enum ItemLocation:ushort {Inventory=0, Head=1, Armor=3, WeaponR=4, WeaponL=5, Garment=9, ALTHead=21}
enum ProfessionSort{Trojan,Warrior,Monk,Ninja}
enum ItemAction{Equip,Unequip,Remove}
static class Database{
        internal enum ItemMoveResult { Rejected, Committed, Indeterminate }

        internal struct ItemPositionMove
        {
            internal readonly uint Uid;
            internal readonly ushort From, To;
            internal readonly ushort? Durability;
            internal readonly bool Delete;
            internal readonly uint Type;
            internal readonly ushort Amount;
            internal ItemPositionMove(uint uid, ushort from, ushort to, ushort? durability = null)
            { Uid = uid; From = from; To = to; Durability = durability; Delete = false; Type = 0; Amount = 0; }
            // Only server-owned removal, never a decoded position or sentinel from the wire.
            internal ItemPositionMove(Structures.ItemInfo item)
            { Uid = item.UniqueID; From = item.Location; To = 0; Durability = item.CurrentDura;
              Delete = true; Type = item.StaticID; Amount = item.Amount; }
        }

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

        // One inventory/storage move, or a two-row inventory/equipment swap.
        // All inputs must originate from the authoritative owner, not wire data.
        internal static bool ValidItemPositionPlan(IDictionary<uint, ushort> rows, ItemPositionMove[] moves)
        {
            if (rows == null || moves == null || moves.Length < 1 || moves.Length > 24 ||
                rows.Count > 488) return false;
            var final = new Dictionary<uint, ushort>(rows);
            var seen = new HashSet<uint>();
            bool gearSwap = moves.Any(m => !m.Delete && m.From != 0 && m.To != 0);
            int deletes = moves.Count(m => m.Delete);
            if (gearSwap && deletes != 0) return false;
            foreach (var move in moves)
            {
                ushort old;
                if (move.Uid == 0 || !seen.Add(move.Uid) ||
                    !final.TryGetValue(move.Uid, out old) || old != move.From ||
                    !IsItemStoragePosition(move.From)) return false;
                if (move.Delete)
                {
                    if ((move.From != 0 && !IsItemEquipmentPosition(move.From)) ||
                        move.Type == 0 || !move.Durability.HasValue || move.To != 0) return false;
                    final.Remove(move.Uid);
                    continue;
                }
                if (move.From == move.To || !IsItemStoragePosition(move.To)) return false;
                if (gearSwap)
                {
                    ushort main = Math.Min(move.From, move.To), alt = Math.Max(move.From, move.To);
                    if (main < 1 || main > 12 || alt != main + 20) return false;
                }
                else if (move.From != 0 && move.To != 0) return false;
                final[move.Uid] = move.To;
            }
            if (!gearSwap)
            {
                if (moves.Length > 2 || deletes > 1) return false;
                if (moves.Length == 2)
                {
                    if (deletes == 1)
                    {
                        var removed = moves.Single(m => m.Delete);
                        var incoming = moves.Single(m => !m.Delete);
                        // Empty left-hand arrow replacement, not a general delete+transfer.
                        if (removed.From != 5 || removed.Durability != 0 ||
                            !Calculations.Items.IsArrow(removed.Type) || incoming.From != 0 || incoming.To != 5)
                            return false;
                    }
                    else if (!IsItemEquipmentPosition(moves[0].From == 0 ? moves[0].To : moves[0].From) ||
                        moves[0].From != moves[1].To || moves[0].To != moves[1].From) return false;
                }
            }
            var counts = new Dictionary<ushort, int>();
            foreach (var row in final)
            {
                if (row.Key == 0 || !IsItemStoragePosition(row.Value)) return false;
                int count;
                counts.TryGetValue(row.Value, out count);
                count++;
                int limit = row.Value == 0 ? 40 : IsItemEquipmentPosition(row.Value) ? 1 : 60;
                if (count > limit) return false;
                counts[row.Value] = count;
            }
            return true;
        }

        private static void BindItemParameter(System.Data.IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

        // This method does not publish changes to the in-memory owner. The caller
        // must hold the exclusive item/world mutation boundary and session ownership
        // through DB commit AND publication, and quarantine on Indeterminate.
        internal static ItemMoveResult ExecuteItemPositionTransaction(System.Data.IDbConnection connection,
            uint owner, ItemPositionMove[] moves, Func<bool> ownsSession)
        {
            if (connection == null || owner == 0 || moves == null ||
                moves.Length < 1 || moves.Length > 24 || ownsSession == null || !ownsSession())
                return ItemMoveResult.Rejected;
            moves = (ItemPositionMove[])moves.Clone();
            System.Data.IDbTransaction transaction = null;
            bool commitAttempted = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var engine = connection.CreateCommand())
                {
                    engine.CommandTimeout = 5;
                    engine.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('items','characters') AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(engine.ExecuteScalar()) != 2L) return ItemMoveResult.Rejected;
                }
                transaction = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandTimeout = 5;
                    command.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
                    BindItemParameter(command, "@owner", owner);
                    var existing = command.ExecuteScalar();
                    if (existing == null || existing == DBNull.Value || Convert.ToUInt32(existing) != owner)
                        throw new InvalidOperationException("Missing item owner");
                    command.CommandText = "SELECT UID,Position FROM Items WHERE Owner=@owner ORDER BY UID FOR UPDATE";
                    var rows = new Dictionary<uint, ushort>();
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            if (rows.Count >= 488) throw new InvalidOperationException("Item owner capacity exceeded");
                            rows.Add(Convert.ToUInt32(reader.GetValue(0)), Convert.ToUInt16(reader.GetValue(1)));
                        }
                    }
                    if (!ownsSession() || !ValidItemPositionPlan(rows, moves))
                        throw new InvalidOperationException("Item position precondition failed");
                    foreach (var move in moves.OrderBy(m => m.Uid))
                    {
                        command.Parameters.Clear();
                        BindItemParameter(command, "@owner", owner);
                        BindItemParameter(command, "@uid", move.Uid);
                        BindItemParameter(command, "@from", move.From);
                        BindItemParameter(command, "@to", move.To);
                        if (move.Durability.HasValue)
                            BindItemParameter(command, "@dura", move.Durability.Value);
                        if (move.Delete)
                        {
                            BindItemParameter(command, "@type", move.Type);
                            BindItemParameter(command, "@amount", move.Amount);
                            command.CommandText = "DELETE FROM Items WHERE Owner=@owner AND UID=@uid AND Position=@from" +
                                " AND ID=@type AND Amount=@amount AND Dura=@dura AND Free=0 AND Locked=0 AND Suspicious=0";
                        }
                        else command.CommandText = move.Durability.HasValue
                            ? "UPDATE Items SET Position=@to WHERE Owner=@owner AND UID=@uid AND Position=@from AND Dura=@dura"
                            : "UPDATE Items SET Position=@to WHERE Owner=@owner AND UID=@uid AND Position=@from";
                        if (command.ExecuteNonQuery() != 1)
                            throw new InvalidOperationException("Item position write conflict");
                        command.CommandText = move.Delete ? "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid" :
                            "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid AND Position=@to" +
                            (move.Durability.HasValue ? " AND Dura=@dura" : "");
                        if (Convert.ToInt64(command.ExecuteScalar()) != (move.Delete ? 0L : 1L))
                            throw new InvalidOperationException("Item position readback conflict");
                    }
                }
                if (!ownsSession()) throw new InvalidOperationException("Item session changed");
                commitAttempted = true;
                transaction.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("ITEM_POSITION_TRANSACTION_FAIL " + error.GetType().Name);
                if (transaction == null) return ItemMoveResult.Rejected;
                try { transaction.Rollback(); }
                catch (Exception rollback)
                {
                    Console.WriteLine("ITEM_POSITION_ROLLBACK_FAIL " + rollback.GetType().Name);
                    return ItemMoveResult.Indeterminate;
                }
                return commitAttempted ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (transaction != null)
                    try { transaction.Dispose(); }
                    catch (Exception error) { Console.WriteLine("ITEM_POSITION_DISPOSE_FAIL " + error.GetType().Name); }
            }
        }


        internal static ItemMoveResult ExecuteOwnedDurabilityWrite(System.Data.IDbConnection connection,
            uint owner, uint uid, ushort position, ushort durability, Func<bool> owns, ushort? expected = null)
        {
            if (connection == null || owner == 0 || uid == 0 || !IsItemEquipmentPosition(position) ||
                owns == null || !owns()) return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('items','characters') AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 2) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    c.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
                    BindItemParameter(c, "@owner", owner);
                    var row = c.ExecuteScalar();
                    if (row == null || row == DBNull.Value || Convert.ToUInt32(row) != owner || !owns())
                        throw new InvalidOperationException("Missing durability owner");
                    BindItemParameter(c, "@uid", uid);
                    BindItemParameter(c, "@position", position);
                    const string predicate = " WHERE Owner=@owner AND UID=@uid AND Position=@position";
                    c.CommandText = "SELECT Dura FROM Items" + predicate + " FOR UPDATE";
                    row = c.ExecuteScalar();
                    if (row == null || row == DBNull.Value ||
                        (expected.HasValue && Convert.ToUInt16(row) != expected.Value))
                        throw new InvalidOperationException("Missing or stale equipped item");
                    if (Convert.ToUInt16(row) != durability)
                    {
                        BindItemParameter(c, "@dura", durability);
                        c.CommandText = "UPDATE Items SET Dura=@dura" + predicate;
                        if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Durability write conflict");
                        c.CommandText = "SELECT COUNT(*) FROM Items" + predicate + " AND Dura=@dura";
                        if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Durability readback conflict");
                    }
                }
                if (!owns()) throw new InvalidOperationException("Durability owner changed");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("ITEM_DURA_WRITE_FAIL " + error.GetType().Name);
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("ITEM_DURA_DISPOSE_FAIL " + error.GetType().Name); }
            }
        }


}
static class Kernel{
 public static bool ExclusiveItemWorldBoundaryHeld,Allow=true;
 public static bool TryRunExclusiveItemMutation(Action a){if(!Allow)return false;ExclusiveItemWorldBoundaryHeld=true;try{a();return true;}finally{ExclusiveItemWorldBoundaryHeld=false;}}
}
static class Calculations{
 public static class Items{
 public static bool CanEquip(Player p,Structures.ItemInfo i){return p.Allowed;}
 public static ItemLocation ItemPosition(uint id){return id==1?ItemLocation.Head:id==2||id==3?ItemLocation.WeaponR:id==4?ItemLocation.WeaponL:ItemLocation.Inventory;}
 public static bool IsArrow(uint id){return id>=1050000&&id<=1051000;} public static bool IsOneHand(uint id){return id==2;}
 public static bool IsTwoHand(uint id){return id==3;}
 }
}
class Player{
 public bool UsesNative5987Game=true,Allowed=true,Owner=true,Disconnected;
 public int ProfessionLevel=2;
 public ProfessionSort ProfessionSort=ProfessionSort.Trojan;
 public class MapType{public uint ID=1002;}
 public MapType Map=new MapType();
 public Structures.ItemInfo _disguiseGarment;
 public Dictionary<uint,Structures.ItemInfo> Inventory=new Dictionary<uint,Structures.ItemInfo>();
 public int Sends,Recalcs,Calls;
 public FakeConnection Conn=new FakeConnection();
 public void Send(object p){if(Conn.Commits==0)throw new Exception("premature send");Sends++;}
 public void Recalculate(){Recalcs++;}
 public void Disconnect(bool save){if(save)throw new Exception("stale save");Disconnected=true;}
 public Database.ItemMoveResult CommitNativeItemPositionPlan(Func<Database.ItemPositionMove[]> plan,Action publish){
  if(!Owner||!Kernel.ExclusiveItemWorldBoundaryHeld)return Database.ItemMoveResult.Rejected;
  var m=plan();if(m==null)return Database.ItemMoveResult.Rejected;
  Calls++;
  var result=Database.ExecuteItemPositionTransaction(Conn,9,m,()=>Owner);
  if(result==Database.ItemMoveResult.Committed)publish();
  return result;
 }
}
static class Packet{
 public class ItemPacket{public uint Id;public ItemAction Action;public ushort Data1Low;}
 public static class ItemInfoPacket{public static object Create(Structures.ItemInfo i,ushort m){return i;}}
}
static class Structures{
 public class ItemInfo{public uint UniqueID,StaticID;public ushort Location,CurrentDura,Amount; public bool Free,Locked,Suspicious;public int? ItemtypeData=1;}
 public class Equipment{
 public Player Owner; public ItemInfo WeaponL{get{return GetItemBySlot(ItemLocation.WeaponL);}} public ItemInfo WeaponR{get{return GetItemBySlot(ItemLocation.WeaponR);}}
 public Dictionary<ItemLocation,ItemInfo> Slots=new Dictionary<ItemLocation,ItemInfo>();
 public Equipment(Player p){Owner=p;}
 public ItemInfo GetItemBySlot(ItemLocation l){ItemInfo i;Slots.TryGetValue(l,out i);return i;}
 public void SetSlot(ItemInfo i,ItemLocation l){Slots[l]=i;}
 public int Refresh;
 public void ShowOthersGear(ItemLocation l){Refresh++;}
 public void DisplayGears(){Refresh++;}
             internal bool TryMoveNativeEquipment(ItemInfo item, ItemLocation loc, bool equip, bool update = true)
            {
                if (item == null || Owner == null || !Owner.UsesNative5987Game ||
                    !Database.IsItemEquipmentPosition((ushort)loc)) return false;
                var result = Database.ItemMoveResult.Rejected;
                Action execute = () =>
                {
                    ItemInfo previous = null;
                    result = Owner.CommitNativeItemPositionPlan(() =>
                    {
                        if (item.UniqueID == 0 || !item.ItemtypeData.HasValue ||
                            object.ReferenceEquals(item, Owner._disguiseGarment)) return null;
                        previous = GetItemBySlot(loc);
                        if (equip)
                        {
                            ItemInfo owned;
                            if (item.Location != 0 ||
                                !Owner.Inventory.TryGetValue(item.UniqueID, out owned) ||
                                !object.ReferenceEquals(item, owned) ||
                                !NativeEquipSlotAllowed(item, loc)) return null;
                            if (previous != null && (previous.Location != (ushort)loc ||
                                previous.UniqueID == 0 || previous.UniqueID == item.UniqueID ||
                                Owner.Inventory.ContainsKey(previous.UniqueID) ||
                                object.ReferenceEquals(previous, Owner._disguiseGarment))) return null;
                            var move = new Database.ItemPositionMove(item.UniqueID, 0, (ushort)loc, item.CurrentDura);
                            return previous == null ? new[] { move } :
                                new[] { move, new Database.ItemPositionMove(previous.UniqueID, (ushort)loc, 0, previous.CurrentDura) };
                        }
                        if (!object.ReferenceEquals(previous, item) || item.Location != (ushort)loc ||
                            Owner.Inventory.Count >= 40 || Owner.Inventory.ContainsKey(item.UniqueID)) return null;
                        return new[] { new Database.ItemPositionMove(item.UniqueID, (ushort)loc, 0, item.CurrentDura) };
                    }, () =>
                    {
                        if (!object.ReferenceEquals(GetItemBySlot(loc), previous))
                            throw new InvalidOperationException("Equipment changed before publication");
                        if (equip)
                        {
                            ItemInfo owned;
                            if (!Owner.Inventory.TryGetValue(item.UniqueID, out owned) ||
                                !object.ReferenceEquals(owned, item) || item.Location != 0 ||
                                !Owner.Inventory.Remove(item.UniqueID))
                                throw new InvalidOperationException("Inventory changed before publication");
                            if (previous != null)
                            {
                                previous.Location = 0;
                                Owner.Inventory.Add(previous.UniqueID, previous);
                            }
                            item.Location = (ushort)loc;
                            SetSlot(item, loc);
                        }
                        else
                        {
                            SetSlot(null, loc);
                            item.Location = 0;
                            Owner.Inventory.Add(item.UniqueID, item);
                        }
                    });
                    if (result != Database.ItemMoveResult.Committed) return;
                    // Domain state is already committed. Never acknowledge a rejected move.
                    var removed = equip ? previous : item;
                    if (removed != null)
                    {
                        Owner.Send(new Packet.ItemPacket { Id = removed.UniqueID, Action = ItemAction.Unequip, Data1Low = (ushort)loc });
                        Owner.Send(Packet.ItemInfoPacket.Create(removed, 1));
                    }
                    if (equip)
                        Owner.Send(new Packet.ItemPacket { Id = item.UniqueID, Action = ItemAction.Equip, Data1Low = (ushort)loc });
                    Owner.Recalculate();
                    if (update)
                    {
                        ShowOthersGear(loc);
                        DisplayGears();
                    }
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
                else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
                if (result == Database.ItemMoveResult.Indeterminate) Owner.Disconnect(false);
                return result == Database.ItemMoveResult.Committed;
            }

            // Server-originated reload: replace an empty quiver without an intermediate inventory row.
            internal bool TryReloadNativeArrows()
            {
                if (Owner == null || !Owner.UsesNative5987Game) return false;
                var result = Database.ItemMoveResult.Rejected;
                Action execute = () =>
                {
                    ItemInfo old = null, next = null;
                    bool deleteOld = false;
                    result = Owner.CommitNativeItemPositionPlan(() =>
                    {
                        old = WeaponL;
                        if (old != null && (!Calculations.Items.IsArrow(old.StaticID) ||
                            old.Location != (ushort)ItemLocation.WeaponL || Owner.Inventory.ContainsKey(old.UniqueID))) return null;
                        next = Owner.Inventory.Values.Where(i => i.Location == 0 && i.CurrentDura > 0 &&
                            (i.StaticID == 1050000 || i.StaticID == 1050001 || i.StaticID == 1050002) &&
                            i.ItemtypeData.HasValue && NativeEquipSlotAllowed(i, ItemLocation.WeaponL))
                            .OrderByDescending(i => i.StaticID).ThenByDescending(i => i.CurrentDura)
                            .ThenBy(i => i.UniqueID).FirstOrDefault();
                        deleteOld = old != null && old.CurrentDura == 0 && !old.Free && !old.Locked && !old.Suspicious;
                        if (next == null && !deleteOld) return null;
                        var moves = new System.Collections.Generic.List<Database.ItemPositionMove>();
                        if (old != null)
                            moves.Add(deleteOld ? new Database.ItemPositionMove(old) :
                                new Database.ItemPositionMove(old.UniqueID, 5, 0, old.CurrentDura));
                        if (next != null) moves.Add(new Database.ItemPositionMove(next.UniqueID, 0, 5, next.CurrentDura));
                        return moves.ToArray();
                    }, () =>
                    {
                        if (!object.ReferenceEquals(WeaponL, old)) throw new InvalidOperationException("Arrow slot changed");
                        if (next != null && !Owner.Inventory.Remove(next.UniqueID)) throw new InvalidOperationException("Arrow inventory changed");
                        if (old != null)
                        {
                            old.Location = 0;
                            if (!deleteOld) Owner.Inventory.Add(old.UniqueID, old);
                        }
                        if (next != null) next.Location = 5;
                        SetSlot(next, ItemLocation.WeaponL);
                    });
                    if (result != Database.ItemMoveResult.Committed) return;
                    if (old != null)
                    {
                        Owner.Send(new Packet.ItemPacket { Id = old.UniqueID, Action = ItemAction.Unequip, Data1Low = 5 });
                        if (deleteOld) Owner.Send(new Packet.ItemPacket { Id = old.UniqueID, Action = ItemAction.Remove });
                        else Owner.Send(Packet.ItemInfoPacket.Create(old, 1));
                    }
                    if (next != null) Owner.Send(new Packet.ItemPacket { Id = next.UniqueID, Action = ItemAction.Equip, Data1Low = 5 });
                    Owner.Recalculate();
                    ShowOthersGear(ItemLocation.WeaponL);
                    DisplayGears();
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
                else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
                if (result == Database.ItemMoveResult.Indeterminate) Owner.Disconnect(false);
                return result == Database.ItemMoveResult.Committed;
            }

            private bool NativeEquipSlotAllowed(ItemInfo item, ItemLocation loc)
            {
                if (Owner.Map == null || Owner.Map.ID == 2060 || Owner.Map.ID == 700 ||
                    !Calculations.Items.CanEquip(Owner, item)) return false;
                // Alternate slots share the corresponding main slot's item category.
                var baseSlot = (ushort)loc >= 21 ? (ItemLocation)((ushort)loc - 20) : loc;
                // Existing IsArrow range uses seven-digit IDs, unlike TypeOfItem's classifier.
                if (Calculations.Items.IsArrow(item.StaticID)) return baseSlot == ItemLocation.WeaponL;
                var expected = Calculations.Items.ItemPosition(item.StaticID);
                if (expected == ItemLocation.Inventory) return false;
                if (baseSlot == ItemLocation.WeaponL)
                {
                    if (Calculations.Items.IsTwoHand(item.StaticID)) return false;
                    if (Calculations.Items.IsOneHand(item.StaticID))
                        return (Owner.ProfessionSort == ProfessionSort.Trojan ||
                            Owner.ProfessionSort == ProfessionSort.Monk ||
                            Owner.ProfessionSort == ProfessionSort.Ninja) && Owner.ProfessionLevel >= 2;
                }
                return expected == baseSlot;
            }


            internal bool TrySwapNativeGear()
            {
                var result = Database.ItemMoveResult.Rejected;
                Action execute = () =>
                {
                    var slots = new System.Collections.Generic.Dictionary<ushort, ItemInfo>();
                    result = Owner.CommitNativeItemPositionPlan(() =>
                    {
                        if (Owner._disguiseGarment != null) return null;
                        var moves = new System.Collections.Generic.List<Database.ItemPositionMove>();
                        for (ushort main = 1; main <= 12; main++)
                        {
                            ushort alt = (ushort)(main + 20);
                            var a = GetItemBySlot((ItemLocation)main);
                            var b = GetItemBySlot((ItemLocation)alt);
                            if (b == null) continue; // original swap selects populated alternate slots
                            if (b.Location != alt || !b.ItemtypeData.HasValue || !NativeEquipSlotAllowed(b, (ItemLocation)main) ||
                                Owner.Inventory.ContainsKey(b.UniqueID)) return null;
                            if (a != null && (a.Location != main || !a.ItemtypeData.HasValue ||
                                !NativeEquipSlotAllowed(a, (ItemLocation)alt) || Owner.Inventory.ContainsKey(a.UniqueID))) return null;
                            slots.Add(main, a); slots.Add(alt, b);
                            moves.Add(new Database.ItemPositionMove(b.UniqueID, alt, main, b.CurrentDura));
                            if (a != null) moves.Add(new Database.ItemPositionMove(a.UniqueID, main, alt, a.CurrentDura));
                        }
                        if (moves.Count == 0) return null;
                        // Cross-slot two-hand/offhand and skill eligibility require separate native qualification.
                        var right = slots.ContainsKey(24) ? slots[24] : WeaponR;
                        var left = slots.ContainsKey(25) ? slots[25] : WeaponL;
                        if (right != null && left != null && Calculations.Items.IsTwoHand(right.StaticID) &&
                            !Calculations.Items.IsArrow(left.StaticID)) return null;
                        return moves.ToArray();
                    }, () =>
                    {
                        foreach (var s in slots)
                            if (!object.ReferenceEquals(GetItemBySlot((ItemLocation)s.Key), s.Value))
                                throw new InvalidOperationException("Swap state changed");
                        foreach (var s in slots)
                        {
                            ushort dst = (ushort)(s.Key > 20 ? s.Key - 20 : s.Key + 20);
                            if (s.Value != null) s.Value.Location = dst;
                            SetSlot(s.Value, (ItemLocation)dst);
                        }
                    });
                    if (result != Database.ItemMoveResult.Committed) return;
                    foreach (var s in slots)
                        if (s.Value != null) Owner.Send(new Packet.ItemPacket { Id = s.Value.UniqueID, Action = ItemAction.Equip, Data1Low = s.Value.Location });
                    Owner.Recalculate();
                    ShowOthersGear(ItemLocation.Head);
                    DisplayGears();
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
                else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
                if (result == Database.ItemMoveResult.Indeterminate) Owner.Disconnect(false);
                return result == Database.ItemMoveResult.Committed;
            }

}
}
class FakeConnection : IDbConnection {
 public Dictionary<uint,ushort> Rows=new Dictionary<uint,ushort>();
 public Dictionary<uint,ushort> Work; public Dictionary<uint,ushort> Dura=new Dictionary<uint,ushort>(), WorkDura; public Dictionary<uint,uint> Types=new Dictionary<uint,uint>();public Dictionary<uint,ushort> Amounts=new Dictionary<uint,ushort>();public HashSet<uint> Restricted=new HashSet<uint>();
 public bool Engine=true,OwnerExists=true,FailCommit,FailRollback,ReadbackFail;
 public int FailWriteAt,Updates,Commits,Rollbacks,Opens;
 public uint ExpectedOwner=9;
 public bool OwnerFilters=true,Serializable;
 public string ConnectionString{get;set;} public int ConnectionTimeout{get{return 0;}}
 public string Database{get{return "fixture";}} public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;Opens++;}
 public void Close(){State=ConnectionState.Closed;}
 public void Dispose(){Close();}
 public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Unspecified);}
 public IDbTransaction BeginTransaction(IsolationLevel level){Serializable=level==IsolationLevel.Serializable;Work=new Dictionary<uint,ushort>(Rows);WorkDura=new Dictionary<uint,ushort>(Dura);return new Tx(this);}
 class Tx:IDbTransaction{
  FakeConnection c;public Tx(FakeConnection c){this.c=c;}
  public IDbConnection Connection{get{return c;}} public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
  public void Commit(){c.Commits++;if(c.FailCommit)throw new Exception("fixture commit");c.Rows=new Dictionary<uint,ushort>(c.Work);c.Dura=new Dictionary<uint,ushort>(c.WorkDura);}
  public void Rollback(){c.Rollbacks++;if(c.FailRollback)throw new Exception("fixture rollback");c.Work=null;c.WorkDura=null;}
  public void Dispose(){}
 }
 class Cmd:IDbCommand{
  FakeConnection c;SqlCommand inner=new SqlCommand();
  public Cmd(FakeConnection c){this.c=c;}
  public string CommandText{get;set;} public int CommandTimeout{get;set;}
  public CommandType CommandType{get;set;} public IDbConnection Connection{get;set;}
  public IDbTransaction Transaction{get;set;} public UpdateRowSource UpdatedRowSource{get;set;}
  public IDataParameterCollection Parameters{get{return inner.Parameters;}}
  public IDbDataParameter CreateParameter(){return new SqlParameter();}
  uint U(string k){return Convert.ToUInt32(((IDataParameter)Parameters[k]).Value);}
  void CheckOwner(){c.OwnerFilters &= U("@owner")==c.ExpectedOwner && Transaction!=null && CommandTimeout==5;}
  public object ExecuteScalar(){
   if(CommandText.Contains("information_schema"))return c.Engine?2:1;
   CheckOwner();
   if(CommandText.StartsWith("SELECT UID FROM Characters"))return c.OwnerExists?(object)c.ExpectedOwner:null;
   if(CommandText.StartsWith("SELECT Dura FROM Items")){
    ushort p;return c.Work.TryGetValue(U("@uid"),out p)&&p==U("@position")?(object)c.WorkDura[U("@uid")]:null;
   }
   if(CommandText.StartsWith("SELECT COUNT(*) FROM Items")){
    ushort p;
    if(c.ReadbackFail)return -1;
    if(!CommandText.Contains("Position="))return c.Work.ContainsKey(U("@uid"))?1:0;
    uint pos=Parameters.Contains("@position")?U("@position"):U("@to");
    return c.Work.TryGetValue(U("@uid"),out p)&&p==pos&&(!Parameters.Contains("@dura")||c.WorkDura[U("@uid")]==U("@dura"))?1:0;
   }
   throw new Exception("unexpected scalar");
  }
  public int ExecuteNonQuery(){
   CheckOwner();c.OwnerFilters &= CommandText.Contains("WHERE Owner=@owner AND UID=@uid AND Position=");
   c.Updates++;if(c.FailWriteAt==c.Updates)return 0;
   uint id=U("@uid");ushort p;
   if(!c.Work.TryGetValue(id,out p))return 0;
   if(CommandText.StartsWith("UPDATE Items SET Dura=")){
    if(p!=U("@position"))return 0;
    c.WorkDura[id]=(ushort)U("@dura");return 1;
   }
   if(p!=U("@from")||(Parameters.Contains("@dura")&&c.WorkDura[id]!=U("@dura")))return 0;
   if(CommandText.StartsWith("DELETE")){
    if(c.Restricted.Contains(id)||c.Types[id]!=U("@type")||c.Amounts[id]!=U("@amount")||
       !CommandText.Contains("Free=0 AND Locked=0 AND Suspicious=0"))return 0;
    c.Work.Remove(id);c.WorkDura.Remove(id);return 1;
   }
   if(!CommandText.StartsWith("UPDATE Items SET Position=@to"))throw new Exception("unexpected write");
   c.Work[id]=(ushort)U("@to");return 1;
  }  public IDataReader ExecuteReader(){CheckOwner();var t=new DataTable();t.Columns.Add("UID",typeof(uint));t.Columns.Add("Position",typeof(ushort));foreach(var row in c.Work)t.Rows.Add(row.Key,row.Value);return t.CreateDataReader();}
  public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}
  public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}


class Fixture{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Structures.ItemInfo I(uint uid,uint type,ushort pos=0,ushort dura=17){return new Structures.ItemInfo{UniqueID=uid,StaticID=type,Location=pos,CurrentDura=dura};}
 static void Put(Player p,Structures.Equipment e,Structures.ItemInfo i){p.Conn.Rows.Add(i.UniqueID,i.Location);p.Conn.Dura.Add(i.UniqueID,i.CurrentDura);p.Conn.Types.Add(i.UniqueID,i.StaticID);p.Conn.Amounts.Add(i.UniqueID,i.Amount);if(i.Location==0)p.Inventory.Add(i.UniqueID,i);else e.SetSlot(i,(ItemLocation)i.Location);}
 static void Main(){
 var p=new Player();var e=new Structures.Equipment(p);var a=I(1,1050000,5,0);var b=I(2,1050002,0,100);Put(p,e,a);Put(p,e,b);
 Check(e.TryReloadNativeArrows()&&e.WeaponL==b&&b.Location==5&&p.Conn.Rows.Count==1&&p.Conn.Rows[2]==5&&!p.Inventory.ContainsKey(1)&&p.Conn.Commits==1&&p.Sends==3,"atomic exhausted arrow replacement");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1050000,5,0);b=I(2,1050002,0,100);Put(p,e,a);Put(p,e,b);p.Conn.FailWriteAt=2;
 Check(!e.TryReloadNativeArrows()&&e.WeaponL==a&&p.Inventory[2]==b&&p.Conn.Rows[1]==5&&p.Conn.Rows[2]==0&&p.Sends==0,"replacement rollback");
 p.Conn.FailWriteAt=0;Kernel.Allow=false;Check(!e.TryReloadNativeArrows()&&p.Conn.Commits==0,"no boundary");Kernel.Allow=true;
 p=new Player();e=new Structures.Equipment(p);a=I(1,1050000,5,2);b=I(2,1050002,0,100);Put(p,e,a);Put(p,e,b);
 Check(e.TryReloadNativeArrows()&&e.WeaponL==b&&p.Inventory[1]==a&&p.Conn.Rows[1]==0&&p.Conn.Dura[1]==2,"partial arrows preserved");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1050000,5,0);Put(p,e,a);
 Check(e.TryReloadNativeArrows()&&e.WeaponL==null&&p.Conn.Rows.Count==0,"empty arrows cleanup without replacement");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1050000,5,0);a.Locked=true;Put(p,e,a);Check(!e.TryReloadNativeArrows()&&e.WeaponL==a&&p.Conn.Rows.Count==1,"restricted empty arrows not deleted");
 p=new Player();e=new Structures.Equipment(p);b=I(2,1050001,0,100);Put(p,e,b);Check(e.TryReloadNativeArrows()&&e.WeaponL==b&&p.Conn.Rows[2]==5,"reload empty slot");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1,1);b=I(2,1,21);Put(p,e,a);Put(p,e,b);
 Check(e.TrySwapNativeGear()&&e.GetItemBySlot(ItemLocation.Head)==b&&e.GetItemBySlot(ItemLocation.ALTHead)==a&&p.Conn.Rows[1]==21&&p.Conn.Rows[2]==1&&p.Conn.Commits==1,"atomic main alternate swap");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1,21);Put(p,e,a);
 Check(e.TrySwapNativeGear()&&e.GetItemBySlot(ItemLocation.Head)==a&&e.GetItemBySlot(ItemLocation.ALTHead)==null&&p.Conn.Rows[1]==1,"alternate to empty main");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1,1);b=I(2,1,21);Put(p,e,a);Put(p,e,b);p.Conn.FailWriteAt=2;
 Check(!e.TrySwapNativeGear()&&e.GetItemBySlot(ItemLocation.Head)==a&&p.Conn.Rows[1]==1&&p.Sends==0,"swap rollback");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1050000,5,20);Put(p,e,a);
 Check(Database.ExecuteOwnedDurabilityWrite(p.Conn,9,1,5,19,()=>true,20)==Database.ItemMoveResult.Committed&&p.Conn.Dura[1]==19,"ammo CAS");
 Check(Database.ExecuteOwnedDurabilityWrite(p.Conn,9,1,5,18,()=>true,20)==Database.ItemMoveResult.Rejected&&p.Conn.Dura[1]==19,"stale ammo CAS");
 Check(Database.ExecuteOwnedDurabilityWrite(p.Conn,9,1,5,19,()=>true,19)==Database.ItemMoveResult.Committed,"save verifies unchanged ammo");
 p.Conn.FailCommit=true;Check(Database.ExecuteOwnedDurabilityWrite(p.Conn,9,1,5,18,()=>true,19)==Database.ItemMoveResult.Indeterminate&&p.Conn.Dura[1]==19,"uncertain ammo commit");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1,1,20);Put(p,e,a);
 Check(Database.ExecuteItemPositionTransaction(p.Conn,9,new[]{new Database.ItemPositionMove(a)},()=>true)==Database.ItemMoveResult.Committed&&!p.Conn.Rows.ContainsKey(1),"equipped deletion owner transaction");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1,0,20);Put(p,e,a);p.Conn.Restricted.Add(1);
 Check(Database.ExecuteItemPositionTransaction(p.Conn,9,new[]{new Database.ItemPositionMove(a)},()=>true)==Database.ItemMoveResult.Rejected&&p.Conn.Rows.ContainsKey(1),"restricted row deletion rejected");
 Check(!Database.ValidItemPositionPlan(new Dictionary<uint,ushort>{{1,1}},new[]{new Database.ItemPositionMove(1,1,22)}),"unpaired slot rejected");
 Check(!Database.ValidItemPositionPlan(new Dictionary<uint,ushort>{{1,1},{2,21}},new[]{new Database.ItemPositionMove(1,1,21)}),"occupied target rejected");
 p=new Player();e=new Structures.Equipment(p);a=I(1,1,1);b=I(2,1,21);Put(p,e,a);Put(p,e,b);p.Conn.Dura[1]=99;
 Check(!e.TrySwapNativeGear()&&p.Conn.Rows[1]==1&&p.Conn.Dura[1]==99&&p.Sends==0,"stale durability not overwritten");
 Console.WriteLine("NATIVE_SERVER_EQUIPMENT_PASS "+n);
 }
}
