using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Collections.Generic;
namespace Albetros.Core{static class Common{public const uint MAX_USERMONEY=1000000000;}}
static class Calculations{public static class Items{public static bool IsArrow(uint id){return id>=1050000&&id<=1051000;}}}
static class Structures{
 public class ItemInfo{
 public uint UniqueID,StaticID,SocketProgress,Composition;
 public ushort Amount,Location,CurrentDura,MaximumDura;
 public byte Plus,Bless,Gem1,Gem2,Enchant,Color;
 public bool Free,Locked,Suspicious;
 }
}
static class Database{
        internal enum ItemMoveResult { Rejected, Committed, Indeterminate }

        // Metadata only; the original Items UID and every persisted attribute remain authoritative.
        // Owner=0 is never a character inventory. No escrow row is created without its item row.
        internal sealed class GroundEscrow
        {
            internal readonly uint Uid, Source, MapId, LootOwner;
            internal readonly ushort X, Y;
            internal readonly long Created, Expires;
            internal GroundEscrow(uint uid, uint source, uint mapId, ushort x, ushort y,
                uint lootOwner, long created, long expires)
            { Uid = uid; Source = source; MapId = mapId; X = x; Y = y; LootOwner = lootOwner;
              Created = created; Expires = expires; }
            internal bool Valid
            {
                get { return Uid != 0 && Source != 0 && MapId != 0 &&
                    Created > 0 && Created <= DateTime.MaxValue.Ticks - TimeSpan.FromSeconds(50).Ticks &&
                    Expires == Created + TimeSpan.FromSeconds(50).Ticks; }
            }
            internal bool CanClaim(uint owner, long now)
            {
                return Valid && owner != 0 && now >= Created && now < Expires &&
                    (LootOwner == 0 || owner == LootOwner || now > Created + TimeSpan.FromSeconds(20).Ticks);
            }
        }

        private const string GroundReceiptPredicate = "ItemUID=@uid AND SourceUID=@source AND MapID=@map AND X=@x AND Y=@y" +
            " AND LootOwner=@loot AND CreatedTicks=@created AND ExpiresTicks=@expires";
        private static void BindGroundReceipt(System.Data.IDbCommand c, GroundEscrow e)
        {
            BindItemParameter(c, "@uid", e.Uid);
            BindItemParameter(c, "@source", e.Source);
            BindItemParameter(c, "@map", e.MapId);
            BindItemParameter(c, "@x", e.X);
            BindItemParameter(c, "@y", e.Y);
            BindItemParameter(c, "@loot", e.LootOwner);
            BindItemParameter(c, "@created", e.Created);
            BindItemParameter(c, "@expires", e.Expires);
        }
        // Caller holds the existing serializable transaction and the character row lock.
        private static void InsertGroundReceipt(System.Data.IDbCommand c, GroundEscrow e)
        {
            c.Parameters.Clear();
            BindGroundReceipt(c, e);
            c.CommandText = "INSERT INTO GroundItemEscrow (ItemUID,SourceUID,MapID,X,Y,LootOwner,CreatedTicks,ExpiresTicks)" +
                " VALUES (@uid,@source,@map,@x,@y,@loot,@created,@expires)";
            if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground receipt insert conflict");
            c.CommandText = "SELECT COUNT(*) FROM GroundItemEscrow WHERE " + GroundReceiptPredicate;
            if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Ground receipt readback conflict");
        }
        private static void ClaimGroundReceipt(System.Data.IDbCommand c, GroundEscrow e, uint owner, Structures.ItemInfo item)
        {
            if (!e.CanClaim(owner, DateTime.UtcNow.Ticks) || item.UniqueID != e.Uid)
                throw new InvalidOperationException("Ground claim expired or invalid");
            c.Parameters.Clear();
            BindGroundReceipt(c, e);
            c.CommandText = "SELECT ItemUID FROM GroundItemEscrow WHERE " + GroundReceiptPredicate + " FOR UPDATE";
            var uid = c.ExecuteScalar();
            if (uid == null || uid == DBNull.Value || Convert.ToUInt32(uid) != e.Uid)
                throw new InvalidOperationException("Ground receipt missing");
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", owner);
            BindItemParameter(c, "@uid", e.Uid);
            BindItemParameter(c, "@type", item.StaticID);
            BindItemParameter(c, "@amount", item.Amount);
            BindItemParameter(c, "@dura", item.CurrentDura);
            BindItemParameter(c, "@maxDura", item.MaximumDura);
            BindItemParameter(c, "@plus", item.Plus);
            BindItemParameter(c, "@minus", item.Bless);
            BindItemParameter(c, "@enchant", item.Enchant);
            BindItemParameter(c, "@soc1", item.Gem1);
            BindItemParameter(c, "@soc2", item.Gem2);
            BindItemParameter(c, "@color", item.Color);
            BindItemParameter(c, "@progress", item.Composition);
            BindItemParameter(c, "@socketProgress", item.SocketProgress);
            c.CommandText = "UPDATE Items SET Owner=@owner WHERE Owner=0 AND Position=0 AND UID=@uid" +
                " AND ID=@type AND Amount=@amount AND Dura=@dura AND MaxDura=@maxDura AND Free=0 AND Locked=0 AND Suspicious=0" +
                " AND Plus=@plus AND Minus=@minus AND Enchant=@enchant AND Soc1=@soc1 AND Soc2=@soc2 AND Color=@color" +
                " AND Progress=@progress AND SocketProgress=@socketProgress";
            if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground item claim conflict");
            c.Parameters.Clear();
            BindGroundReceipt(c, e);
            c.CommandText = "DELETE FROM GroundItemEscrow WHERE " + GroundReceiptPredicate;
            if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground receipt consume conflict");
            c.Parameters.Clear();
            BindItemParameter(c, "@uid", e.Uid);
            c.CommandText = "SELECT COUNT(*) FROM GroundItemEscrow WHERE ItemUID=@uid";
            if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Ground receipt consume readback");
        }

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
            uint owner, ItemPositionMove[] moves, Func<bool> ownsSession, GroundEscrow ground = null)
        {
            if (connection == null || owner == 0 || moves == null ||
                moves.Length < 1 || moves.Length > 24 || ownsSession == null || !ownsSession())
                return ItemMoveResult.Rejected;
            moves = (ItemPositionMove[])moves.Clone();
            if (ground != null && (!ground.Valid || ground.Source != owner || moves.Length != 1 ||
                !moves[0].Delete || moves[0].Uid != ground.Uid)) return ItemMoveResult.Rejected;
            System.Data.IDbTransaction transaction = null;
            bool commitAttempted = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var engine = connection.CreateCommand())
                {
                    engine.CommandTimeout = 5;
                    engine.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN " +
                        (ground == null ? "('items','characters')" : "('items','characters','grounditemescrow')") + " AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(engine.ExecuteScalar()) != (ground == null ? 2L : 3L)) return ItemMoveResult.Rejected;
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
                            command.CommandText = (ground == null ? "DELETE FROM Items" : "UPDATE Items SET Owner=0,Position=0") +
                                " WHERE Owner=@owner AND UID=@uid AND Position=@from" +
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
                        if (ground != null)
                        {
                            command.CommandText = "SELECT COUNT(*) FROM Items WHERE UID=@uid AND Owner=0 AND Position=0 AND ID=@type AND Amount=@amount AND Dura=@dura";
                            if (Convert.ToInt64(command.ExecuteScalar()) != 1) throw new InvalidOperationException("Ground item readback conflict");
                            InsertGroundReceipt(command, ground);
                        }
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


        internal static bool ValidNativeCurrency(uint money, uint cp)
        {
            return money <= (uint)Albetros.Core.Common.MAX_USERMONEY && cp <= int.MaxValue;
        }

        internal sealed class CurrencyWrite
        {
            internal readonly uint OldMoney, OldCp, Money, Cp;
            internal CurrencyWrite(uint oldMoney, uint oldCp, uint money, uint cp)
            { OldMoney = oldMoney; OldCp = oldCp; Money = money; Cp = cp; }
            internal bool Valid { get { return ValidNativeCurrency(OldMoney, OldCp) && ValidNativeCurrency(Money, Cp); } }
        }

        // Caller owns the transaction and has bound @owner. Never commits here.
        private static void LockCurrencySnapshot(System.Data.IDbCommand c, CurrencyWrite w)
        {
            c.CommandText = "SELECT Money,CP FROM Characters WHERE UID=@owner FOR UPDATE";
            using (var r = c.ExecuteReader())
                if (!r.Read() || Convert.ToUInt32(r.GetValue(0)) != w.OldMoney ||
                    Convert.ToUInt32(r.GetValue(1)) != w.OldCp || r.Read())
                    throw new InvalidOperationException("Currency snapshot mismatch");
        }

        private static void WriteCurrencySnapshot(System.Data.IDbCommand c, CurrencyWrite w)
        {
            BindItemParameter(c, "@oldMoney", w.OldMoney);
            BindItemParameter(c, "@oldCp", w.OldCp);
            BindItemParameter(c, "@money", w.Money);
            BindItemParameter(c, "@cp", w.Cp);
            if (w.Money != w.OldMoney || w.Cp != w.OldCp)
            {
                c.CommandText = "UPDATE Characters SET Money=@money,CP=@cp WHERE UID=@owner AND Money=@oldMoney AND CP=@oldCp";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Currency write conflict");
            }
            c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money=@money AND CP=@cp";
            if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Currency readback mismatch");
        }

        internal static ItemMoveResult ExecuteCurrencyTransaction(System.Data.IDbConnection connection,
            uint owner, uint oldMoney, uint oldCp, uint money, uint cp, Func<bool> owns)
        {
            if (connection == null || owner == 0 || owns == null || !owns() ||
                !ValidNativeCurrency(oldMoney, oldCp) || !ValidNativeCurrency(money, cp))
                return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='characters' AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 1) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    BindItemParameter(c, "@owner", owner);
                    var change = new CurrencyWrite(oldMoney, oldCp, money, cp);
                    LockCurrencySnapshot(c, change);
                    if (!owns()) throw new InvalidOperationException("Currency owner changed");
                    WriteCurrencySnapshot(c, change);
                }
                if (!owns()) throw new InvalidOperationException("Currency owner changed before commit");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("NATIVE_CURRENCY_FAIL " + error.GetType().Name);
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("NATIVE_CURRENCY_DISPOSE_FAIL " + error.GetType().Name); }
            }
        }


        internal sealed class ItemAttributeChange
        {
            internal readonly byte OldPlus, Plus, OldGem1, OldGem2, Gem1, Gem2;
            internal readonly uint OldProgress, OldSocketProgress, Progress, SocketProgress, OldType, Type;
            internal readonly ushort OldDura, OldMaxDura, Dura, MaxDura;
            internal ItemAttributeChange(Structures.ItemInfo item, byte plus, uint progress, uint socketProgress,
                uint? type = null, byte? gem1 = null, byte? gem2 = null, ushort? dura = null, ushort? maxDura = null)
            {
                OldPlus = item.Plus; OldProgress = item.Composition; OldSocketProgress = item.SocketProgress;
                OldType = item.StaticID; OldGem1 = item.Gem1; OldGem2 = item.Gem2;
                OldDura = item.CurrentDura; OldMaxDura = item.MaximumDura;
                Plus = plus; Progress = progress; SocketProgress = socketProgress;
                Type = type ?? OldType; Gem1 = gem1 ?? OldGem1; Gem2 = gem2 ?? OldGem2;
                Dura = dura ?? OldDura; MaxDura = maxDura ?? OldMaxDura;
            }
            internal bool Matches(Structures.ItemInfo item)
            {
                return item.Plus == OldPlus && item.Composition == OldProgress &&
                    item.SocketProgress == OldSocketProgress && item.StaticID == OldType &&
                    item.Gem1 == OldGem1 && item.Gem2 == OldGem2 &&
                    item.CurrentDura == OldDura && item.MaximumDura == OldMaxDura;
            }
            internal bool Valid(Structures.ItemInfo item)
            {
                return Matches(item) && !item.Locked && !item.Suspicious && !item.Free &&
                    Plus >= OldPlus && Plus <= 9 && Type != 0 && Dura <= MaxDura &&
                    (Plus != OldPlus || Progress != OldProgress || SocketProgress != OldSocketProgress ||
                    Type != OldType || Gem1 != OldGem1 || Gem2 != OldGem2 || Dura != OldDura || MaxDura != OldMaxDura);
            }
            internal void BindNext(System.Data.IDbCommand c)
            {
                BindItemParameter(c, "@newPlus", Plus);
                BindItemParameter(c, "@newProgress", Progress);
                BindItemParameter(c, "@newSocketProgress", SocketProgress);
                BindItemParameter(c, "@newType", Type);
                BindItemParameter(c, "@newGem1", Gem1);
                BindItemParameter(c, "@newGem2", Gem2);
                BindItemParameter(c, "@newDura", Dura);
                BindItemParameter(c, "@newMaxDura", MaxDura);
            }
        }

        internal sealed class InventoryWrite
        {
            internal readonly Structures.ItemInfo Item;
            internal readonly ushort Expected;
            internal readonly ushort? Next;
            internal readonly bool Insert;
            internal readonly ItemAttributeChange Attributes;
            internal InventoryWrite(Structures.ItemInfo item, ushort expected, ushort? next, bool insert = false,
                ItemAttributeChange attributes = null)
            { Item = item; Expected = expected; Next = next; Insert = insert; Attributes = attributes; }
        }

        internal static bool ValidInventoryWrites(IDictionary<uint, ushort> rows, InventoryWrite[] writes)
        {
            if (rows == null || rows.Count > 40 || writes == null || writes.Length == 0 || writes.Length > 41)
                return false;
            var seen = new HashSet<uint>();
            int count = rows.Count;
            foreach (var write in writes)
            {
                if (write == null || write.Item == null || write.Item.UniqueID == 0 ||
                    write.Item.StaticID == 0 || write.Item.Location != 0 ||
                    !seen.Add(write.Item.UniqueID)) return false;
                ushort amount;
                if (write.Insert)
                {
                    if (write.Expected != 0 || !write.Next.HasValue || rows.ContainsKey(write.Item.UniqueID) ||
                        write.Attributes != null) return false;
                    count++;
                }
                else
                {
                    if (!rows.TryGetValue(write.Item.UniqueID, out amount) || amount != write.Expected ||
                        write.Item.Amount != write.Expected) return false;
                    if (write.Attributes != null)
                    {
                        if (write.Next != write.Expected || !write.Attributes.Valid(write.Item)) return false;
                    }
                    else if (!write.Next.HasValue) count--;
                    else if (write.Next.Value == 0 || write.Next.Value == write.Expected) return false;
                }
            }
            return count >= 0 && count <= 40;
        }

        // Existing item columns, no generated SQL identifiers from packets.
        private static void BindInventoryInsert(System.Data.IDbCommand c, uint owner, InventoryWrite w)
        {
            var i = w.Item;
            object[] values = { i.UniqueID, owner, i.StaticID, 0, i.Plus, i.SocketProgress,
                i.Composition, i.Bless, i.Gem1, i.Gem2, i.Enchant, i.Free ? 1 : 0,
                w.Next.Value, i.Color, i.CurrentDura, i.MaximumDura, i.Locked ? 1 : 0, i.Suspicious ? 1 : 0 };
            c.CommandText = "INSERT INTO Items (UID,Owner,ID,Position,Plus,SocketProgress,Progress,Minus,Soc1,Soc2,Enchant,Free,Amount,Color,Dura,MaxDura,Locked,Suspicious) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,@p16,@p17)";
            for (int j = 0; j < values.Length; j++) BindItemParameter(c, "@p" + j, values[j]);
        }

        internal static ItemMoveResult ExecuteInventoryTransaction(System.Data.IDbConnection connection,
            uint owner, IDictionary<uint, ushort> expectedRows, InventoryWrite[] writes, Func<bool> owns,
            CurrencyWrite currency = null, GroundEscrow ground = null)
        {
            if (connection == null || owner == 0 || writes == null || writes.Length == 0 ||
                writes.Length > 41 || owns == null || !owns() || (currency != null && !currency.Valid))
                return ItemMoveResult.Rejected;
            writes = (InventoryWrite[])writes.Clone();
            if (ground != null && (currency != null || writes.Length != 1 || writes[0] == null ||
                writes[0].Item == null || !writes[0].Insert || writes[0].Item.UniqueID != ground.Uid ||
                writes[0].Next != writes[0].Item.Amount || !ground.CanClaim(owner, DateTime.UtcNow.Ticks)))
                return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN " +
                        (ground == null ? "('items','characters')" : "('items','characters','grounditemescrow')") + " AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != (ground == null ? 2 : 3)) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    c.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
                    BindItemParameter(c, "@owner", owner);
                    var id = c.ExecuteScalar();
                    if (id == null || id == DBNull.Value || Convert.ToUInt32(id) != owner)
                        throw new InvalidOperationException("Missing inventory owner");
                    if (currency != null) LockCurrencySnapshot(c, currency);
                    c.CommandText = "SELECT UID,Amount FROM Items WHERE Owner=@owner AND Position=0 ORDER BY UID FOR UPDATE";
                    var rows = new Dictionary<uint, ushort>();
                    using (var r = c.ExecuteReader())
                        while (r.Read())
                        {
                            if (rows.Count >= 40) throw new InvalidOperationException("Inventory exceeds capacity");
                            rows.Add(Convert.ToUInt32(r.GetValue(0)), Convert.ToUInt16(r.GetValue(1)));
                        }
                    if (!owns() || expectedRows == null || rows.Count != expectedRows.Count ||
                        rows.Any(r => !expectedRows.ContainsKey(r.Key) || expectedRows[r.Key] != r.Value) ||
                        !ValidInventoryWrites(rows, writes))
                        throw new InvalidOperationException("Inventory write precondition failed");
                    bool compareAttributes = currency != null || writes.Any(w => w.Attributes != null);
                    foreach (var w in writes.OrderBy(w => w.Item.UniqueID))
                    {
                        c.Parameters.Clear();
                        if (ground != null) ClaimGroundReceipt(c, ground, owner, w.Item);
                        else if (w.Insert) BindInventoryInsert(c, owner, w);
                        else
                        {
                            BindItemParameter(c, "@owner", owner);
                            BindItemParameter(c, "@uid", w.Item.UniqueID);
                            BindItemParameter(c, "@id", w.Item.StaticID);
                            BindItemParameter(c, "@expected", w.Expected);
                            string where = " WHERE Owner=@owner AND UID=@uid AND ID=@id AND Position=0 AND Amount=@expected";
                            if (compareAttributes)
                            {
                                BindItemParameter(c, "@dura", w.Item.CurrentDura);
                                BindItemParameter(c, "@maxDura", w.Item.MaximumDura);
                                BindItemParameter(c, "@plus", w.Item.Plus);
                                BindItemParameter(c, "@minus", w.Item.Bless);
                                BindItemParameter(c, "@enchant", w.Item.Enchant);
                                BindItemParameter(c, "@soc1", w.Item.Gem1);
                                BindItemParameter(c, "@soc2", w.Item.Gem2);
                                BindItemParameter(c, "@color", w.Item.Color);
                                BindItemParameter(c, "@socketProgress", w.Item.SocketProgress);
                                BindItemParameter(c, "@progress", w.Item.Composition);
                                where += " AND Locked=0 AND Suspicious=0 AND Free=0 AND Dura=@dura AND MaxDura=@maxDura" +
                                    " AND Plus=@plus AND Minus=@minus AND Enchant=@enchant AND Soc1=@soc1 AND Soc2=@soc2" +
                                    " AND Color=@color AND SocketProgress=@socketProgress AND Progress=@progress";
                            }
                            if (w.Attributes != null)
                            {
                                w.Attributes.BindNext(c);
                                c.CommandText = "UPDATE Items SET Plus=@newPlus,Progress=@newProgress,SocketProgress=@newSocketProgress," +
                                    "ID=@newType,Soc1=@newGem1,Soc2=@newGem2,Dura=@newDura,MaxDura=@newMaxDura" + where;
                            }
                            else if (w.Next.HasValue)
                            {
                                BindItemParameter(c, "@next", w.Next.Value);
                                c.CommandText = "UPDATE Items SET Amount=@next" + where;
                            }
                            else c.CommandText = "DELETE FROM Items" + where;
                        }
                        if (ground == null && c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Inventory write conflict");
                        c.Parameters.Clear();
                        BindItemParameter(c, "@owner", owner);
                        BindItemParameter(c, "@uid", w.Item.UniqueID);
                        c.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid";
                        if (w.Next.HasValue)
                        {
                            BindItemParameter(c, "@id", w.Attributes == null ? w.Item.StaticID : w.Attributes.Type);
                            BindItemParameter(c, "@next", w.Next.Value);
                            c.CommandText += " AND ID=@id AND Position=0 AND Amount=@next";
                            if (w.Attributes != null)
                            {
                                w.Attributes.BindNext(c);
                                c.CommandText += " AND Plus=@newPlus AND Progress=@newProgress AND SocketProgress=@newSocketProgress" +
                                    " AND ID=@newType AND Soc1=@newGem1 AND Soc2=@newGem2 AND Dura=@newDura AND MaxDura=@newMaxDura";
                            }
                        }
                        if (Convert.ToInt64(c.ExecuteScalar()) != (w.Next.HasValue ? 1 : 0))
                            throw new InvalidOperationException("Inventory readback conflict");
                    }
                    if (currency != null)
                    {
                        c.Parameters.Clear();
                        BindItemParameter(c, "@owner", owner);
                        WriteCurrencySnapshot(c, currency);
                    }
                }
                if (!owns()) throw new InvalidOperationException("Inventory owner changed");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("INVENTORY_TRANSACTION_FAIL " + error.GetType().Name);
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("INVENTORY_TRANSACTION_DISPOSE_FAIL " + error.GetType().Name); }
            }
        }


}
class FakeConnection:IDbConnection{
 public class Row{
  public uint Owner;public ushort Position;public Structures.ItemInfo Item;
  public Row Clone(){return (Row)MemberwiseClone();}
 }
 public Dictionary<uint,Row> Rows=new Dictionary<uint,Row>(), Work;
 public Dictionary<uint,long[]> Receipts=new Dictionary<uint,long[]>(), WorkReceipts;
 public bool Schema=true,Engine=true,FailCommit,FailRollback,FailReadback;
 public int FailWriteAt,Updates,Commits,Rollbacks;
 public string ConnectionString{get;set;}public int ConnectionTimeout{get{return 0;}}public string Database{get{return "fixture";}}public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;}public void Close(){State=ConnectionState.Closed;}public void Dispose(){Close();}public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Serializable);}
 public IDbTransaction BeginTransaction(IsolationLevel level){if(level!=IsolationLevel.Serializable)throw new Exception("not serializable");Work=Rows.ToDictionary(x=>x.Key,x=>x.Value.Clone());WorkReceipts=Receipts.ToDictionary(x=>x.Key,x=>(long[])x.Value.Clone());return new Tx(this);}
 class Tx:IDbTransaction{
  FakeConnection c;public Tx(FakeConnection c){this.c=c;}public IDbConnection Connection{get{return c;}}public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
  public void Commit(){c.Commits++;if(c.FailCommit)throw new Exception("commit");c.Rows=c.Work;c.Receipts=c.WorkReceipts;}
  public void Rollback(){c.Rollbacks++;if(c.FailRollback)throw new Exception("rollback");c.Work=null;c.WorkReceipts=null;}public void Dispose(){}
 }
 class Cmd:IDbCommand{
  FakeConnection c;SqlCommand inner=new SqlCommand();public Cmd(FakeConnection c){this.c=c;}
  public string CommandText{get;set;}public int CommandTimeout{get;set;}public CommandType CommandType{get;set;}public IDbConnection Connection{get;set;}public IDbTransaction Transaction{get;set;}public UpdateRowSource UpdatedRowSource{get;set;}
  public IDataParameterCollection Parameters{get{return inner.Parameters;}}public IDbDataParameter CreateParameter(){return new SqlParameter();}
  long L(string k){return Convert.ToInt64(((IDataParameter)Parameters[k]).Value);}uint U(string k){return checked((uint)L(k));}
  void TxCheck(){if(Transaction==null||CommandTimeout!=5)throw new Exception("transaction missing");}
  long[] Receipt(){return new[]{"@source","@map","@x","@y","@loot","@created","@expires"}.Select(L).ToArray();}
  bool ReceiptMatches(){long[] a;return c.WorkReceipts.TryGetValue(U("@uid"),out a)&&a.SequenceEqual(Receipt());}
  bool Basic(Row r){return r.Item.StaticID==U("@type")&&r.Item.Amount==U("@amount")&&r.Item.CurrentDura==U("@dura");}
  bool Attributes(Row r){var i=r.Item;return Basic(r)&&i.MaximumDura==U("@maxDura")&&i.Plus==U("@plus")&&i.Bless==U("@minus")&&i.Enchant==U("@enchant")&&i.Gem1==U("@soc1")&&i.Gem2==U("@soc2")&&i.Color==U("@color")&&i.Composition==U("@progress")&&i.SocketProgress==U("@socketProgress");}
  public object ExecuteScalar(){
   if(CommandText.Contains("information_schema"))return !c.Engine?1:CommandText.Contains("grounditemescrow")?(c.Schema?3:2):2;
   TxCheck();
   if(CommandText.StartsWith("SELECT UID FROM Characters"))return U("@owner");
   if(CommandText.StartsWith("SELECT ItemUID FROM GroundItemEscrow"))return ReceiptMatches()?(object)U("@uid"):null;
   if(CommandText.StartsWith("SELECT COUNT(*) FROM GroundItemEscrow")){if(c.FailReadback)return -1;return (Parameters.Contains("@source")?ReceiptMatches():c.WorkReceipts.ContainsKey(U("@uid")))?1:0;}
   if(CommandText.StartsWith("SELECT COUNT(*) FROM Items")){
    if(c.FailReadback)return -1;Row r;if(!c.Work.TryGetValue(U("@uid"),out r))return 0;
    if(CommandText.Contains("Owner=0"))return r.Owner==0&&r.Position==0&&Basic(r)?1:0;
    if(r.Owner!=U("@owner"))return 0;
    if(Parameters.Contains("@next"))return r.Position==0&&r.Item.Amount==U("@next")&&r.Item.StaticID==U("@id")?1:0;
    return 1;
   }
   throw new Exception("unexpected scalar "+CommandText);
  }
  public int ExecuteNonQuery(){
   TxCheck();c.Updates++;if(c.FailWriteAt==c.Updates)return 0;
   uint uid=U("@uid");
   if(CommandText.StartsWith("INSERT INTO GroundItemEscrow")){
    if(c.WorkReceipts.ContainsKey(uid)||!c.Work.ContainsKey(uid)||c.Work[uid].Owner!=0)return 0;
    c.WorkReceipts.Add(uid,Receipt());return 1;
   }
   if(CommandText.StartsWith("DELETE FROM GroundItemEscrow")){if(!ReceiptMatches())return 0;c.WorkReceipts.Remove(uid);return 1;}
   Row r;if(!c.Work.TryGetValue(uid,out r)||r.Item.Free||r.Item.Locked||r.Item.Suspicious)return 0;
   if(CommandText.StartsWith("UPDATE Items SET Owner=0,Position=0")){
    if(r.Owner!=U("@owner")||r.Position!=U("@from")||!Basic(r))return 0;
    r.Owner=0;r.Position=0;return 1;
   }
   if(CommandText.StartsWith("UPDATE Items SET Owner=@owner")){
    if(r.Owner!=0||r.Position!=0||!Attributes(r))return 0;
    r.Owner=U("@owner");return 1;
   }
   throw new Exception("unexpected write "+CommandText);
  }
  public IDataReader ExecuteReader(){
   TxCheck();var t=new DataTable();t.Columns.Add("UID",typeof(uint));bool pos=CommandText.StartsWith("SELECT UID,Position");t.Columns.Add(pos?"Position":"Amount",typeof(ushort));
   foreach(var r in c.Work.Where(x=>x.Value.Owner==U("@owner")&&(pos||x.Value.Position==0)))t.Rows.Add(r.Key,pos?r.Value.Position:r.Value.Item.Amount);return t.CreateDataReader();
  }
  public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}
  public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}
class Fixture{
 static int n;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
 static Structures.ItemInfo Item(uint uid=7,ushort pos=1){return new Structures.ItemInfo{UniqueID=uid,StaticID=410009,Location=pos,CurrentDura=87,MaximumDura=100,Plus=3,Amount=0,Gem1=13,Color=4};}
 static FakeConnection Make(Structures.ItemInfo i){var f=new FakeConnection();f.Rows.Add(i.UniqueID,new FakeConnection.Row{Owner=9,Position=i.Location,Item=i});return f;}
 static Database.GroundEscrow E(Structures.ItemInfo i,uint loot=10,long? now=null,uint source=9){long t=now??DateTime.UtcNow.Ticks;return new Database.GroundEscrow(i.UniqueID,source,1002,50,60,loot,t,t+TimeSpan.FromSeconds(50).Ticks);}
 static Database.ItemMoveResult Drop(FakeConnection f,Structures.ItemInfo i,Database.GroundEscrow e){return Database.ExecuteItemPositionTransaction(f,9,new[]{new Database.ItemPositionMove(i)},()=>true,e);}
 static Database.ItemMoveResult Claim(FakeConnection f,Structures.ItemInfo i,Database.GroundEscrow e,uint owner=10,Dictionary<uint,ushort> rows=null){i.Location=0;return Database.ExecuteInventoryTransaction(f,owner,rows??new Dictionary<uint,ushort>(),new[]{new Database.InventoryWrite(i,0,i.Amount,true)},()=>true,null,e);}
 static void Main(){
 var i=Item();var f=Make(i);var e=E(i);
 Check(e.Valid&&e.CanClaim(10,e.Created)&&!e.CanClaim(11,e.Created)&&!e.CanClaim(10,e.Expires)&&e.CanClaim(11,e.Created+TimeSpan.FromSeconds(21).Ticks),"receipt timing and loot owner");
 Check(Drop(f,i,e)==Database.ItemMoveResult.Committed&&f.Rows[7].Owner==0&&f.Rows[7].Position==0&&f.Receipts.ContainsKey(7)&&f.Rows[7].Item.Plus==3,"escrow preserves item uid and attributes");
 Check(Claim(f,i,e,11)==Database.ItemMoveResult.Rejected&&f.Rows[7].Owner==0,"exclusive loot");
 Check(Claim(f,i,e)==Database.ItemMoveResult.Committed&&f.Rows[7].Owner==10&&f.Rows[7].Item.Gem1==13&&!f.Receipts.ContainsKey(7),"claim transfers exact row and consumes receipt");
 Check(Claim(f,i,e,12)==Database.ItemMoveResult.Rejected&&f.Rows[7].Owner==10,"replay");
 i=Item();f=Make(i);e=E(i);f.Schema=false;
 Check(Drop(f,i,e)==Database.ItemMoveResult.Rejected&&f.Rows[7].Owner==9&&f.Updates==0,"missing schema fail closed");
 f.Schema=true;f.FailWriteAt=2;Check(Drop(f,i,e)==Database.ItemMoveResult.Rejected&&f.Rows[7].Owner==9&&f.Receipts.Count==0&&f.Rollbacks==1,"receipt insert failure rolls back owner");
 i=Item();f=Make(i);e=E(i);f.FailReadback=true;Check(Drop(f,i,e)==Database.ItemMoveResult.Rejected&&f.Rows[7].Owner==9,"readback rollback");
 i=Item();f=Make(i);e=E(i);f.FailCommit=true;Check(Drop(f,i,e)==Database.ItemMoveResult.Indeterminate,"unknown drop outcome");
 i=Item();f=Make(i);e=E(i,source:8);Check(Drop(f,i,e)==Database.ItemMoveResult.Rejected&&f.Updates==0,"invalid source");
 i=Item();f=Make(i);e=E(i);i.Locked=true;Check(Drop(f,i,e)==Database.ItemMoveResult.Rejected&&f.Rows[7].Owner==9,"locked item");
 i=Item();f=Make(i);e=E(i);Check(Drop(f,i,e)==Database.ItemMoveResult.Committed,"claim failure setup");
 f.FailWriteAt=f.Updates+2;Check(Claim(f,i,e)==Database.ItemMoveResult.Rejected&&f.Rows[7].Owner==0&&f.Receipts.ContainsKey(7),"receipt delete rollback");
 f.FailWriteAt=0;var stale=Item(7,0);stale.Plus=4;Check(Claim(f,stale,e)==Database.ItemMoveResult.Rejected&&f.Rows[7].Owner==0,"stale attributes");
 f.FailCommit=true;Check(Claim(f,i,e)==Database.ItemMoveResult.Indeterminate&&f.Receipts.ContainsKey(7),"unknown claim");
 i=Item();f=Make(i);e=E(i,now:DateTime.UtcNow.AddMinutes(-1).Ticks);Check(Drop(f,i,e)==Database.ItemMoveResult.Committed&&Claim(f,i,e)==Database.ItemMoveResult.Rejected&&f.Receipts.ContainsKey(7),"expired receipt retained for recovery");
 i=Item();f=Make(i);e=E(i);Check(Drop(f,i,e)==Database.ItemMoveResult.Committed,"capacity setup");var rows=new Dictionary<uint,ushort>();for(uint u=100;u<140;u++){var j=Item(u,0);f.Rows.Add(u,new FakeConnection.Row{Owner=10,Item=j});rows.Add(u,0);}
 Check(Claim(f,i,e,10,rows)==Database.ItemMoveResult.Rejected&&f.Rows[7].Owner==0&&f.Receipts.ContainsKey(7),"full capacity");
 Console.WriteLine("NATIVE_GROUND_ESCROW_PASS "+n);
 }
}
