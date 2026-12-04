using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Collections.Generic;
static class Structures {
 public struct Itemtype{public uint StackLimit,Price;public ushort Amount,AmountLimit;public Requirement Requirements; public struct Requirement{public byte Level;}}
 public class ItemInfo{
 public uint UniqueID,StaticID,SocketProgress,Composition,LockedTime; public ushort RebornEffect; public ItemInfo(){} public ItemInfo(uint type){UniqueID=++Kernel.Next;StaticID=type;ItemtypeData=Kernel.Itemtypes[type];Amount=(ushort)Math.Min(1u,ItemtypeData.Value.StackLimit);Color=3;CurrentDura=ItemtypeData.Value.Amount;MaximumDura=ItemtypeData.Value.AmountLimit;}
 public ushort Amount,Location,CurrentDura,MaximumDura;
 public byte Plus,Bless,Gem1,Gem2,Enchant,Color;
 public bool Free,Locked,Suspicious;
 public Itemtype? ItemtypeData; public DbItemAddition AdditionData;
 }
}
static class Database {
internal sealed class PaidNpcService
        {
            internal readonly uint Map, PreviousMap, Cost, TokenType, GrantType;
            internal readonly ushort X, Y, Skill;
            private readonly bool allowExactBalance;
            private PaidNpcService(uint map, ushort x, ushort y, uint previous, uint cost, bool exact, uint tokenType = 0, uint grantType = 0)
            { Map=map; X=x; Y=y; PreviousMap=previous; Cost=cost; allowExactBalance=exact; TokenType=tokenType; GrantType=grantType; }
            private PaidNpcService(ushort skill, uint cost) { Skill=skill; Cost=cost; }
            internal bool CanAfford(uint money) { return TokenType == 0 && GrantType == 0 && (allowExactBalance ? money >= Cost : money > Cost); }
            // Instances originate only from the audited server-owned recipe below, never raw wire fields.
            internal bool Valid { get { return Skill != 0 ? Map == 0 && Cost != 0 : Map != 0; } }
            internal PaidNpcService WithPreviousMap(uint previous)
            { return Skill == 0 ? new PaidNpcService(Map,X,Y,previous,Cost,allowExactBalance,TokenType,GrantType) : this; }
            internal static PaidNpcService NovicePackFor(uint npc, uint option)
            {
                return npc == 10010 && option == 1 ? new PaidNpcService(1002,402,391,0,0,false,0,727026) : null;
            }
            internal static PaidNpcService TokenTravelFor(uint npc, uint option)
            {
                if (option != 1) return null;
                if (npc == 1339) return new PaidNpcService(1352,27,230,0,0,false,721537);
                if (npc == 1340) return new PaidNpcService(1353,27,269,0,0,false,721538);
                if (npc == 1341) return new PaidNpcService(1354,6,290,0,0,false,721539);
                return null;
            }
            internal static PaidNpcService For(uint npc, uint option, short pkPoints)
            {
                if (npc >= 1339 && npc <= 1341 && option == 2)
                    return new PaidNpcService(1002,430,378,0,0,true);
                if (npc == 5600 && option >= 1 && option <= 3)
                    return new PaidNpcService((ushort)(7000 + option),option == 1 ? 50000u : option == 2 ? 100000u : 1000000u);
                if (npc == 1010 && option == 1) return new PaidNpcService(1037,330,339,0,100,false);
                if (npc == 1010 && option == 2) return new PaidNpcService(1005,51,71,0,100,false);
                if (npc == 5322 && option == 5) return new PaidNpcService(1039,217,215,0,15000,false);
                if (npc == 1000 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 1002 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 1003 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 10021 && option == 1) return new PaidNpcService(1005,51,71,0,50,false);
                if (npc == 10050 && option == 1) return new PaidNpcService(1002,958,555,0,100,false);
                if (npc == 10050 && option == 2) return new PaidNpcService(1002,69,473,0,100,false);
                if (npc == 10050 && option == 3) return new PaidNpcService(1002,555,957,0,100,false);
                if (npc == 10050 && option == 4) return new PaidNpcService(1002,232,190,0,100,false);
                if (npc == 10050 && option == 5) return new PaidNpcService(1002,53,399,0,100,false);
                if (npc == 10050 && option == 6) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10051 && option == 1) return new PaidNpcService(1000,971,666,0,100,false);
                if (npc == 10051 && option == 2) return new PaidNpcService(1000,85,323,0,100,false);
                if (npc == 10051 && option == 3) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10052 && option == 1) return new PaidNpcService(1011,11,376,0,100,false);
                if (npc == 10052 && option == 2) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10053 && option == 1) return new PaidNpcService(1020,381,17,0,100,false);
                if (npc == 10053 && option == 2) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10056 && option == 1) return new PaidNpcService(1015,1010,710,0,100,false);
                if (npc == 10056 && option == 2) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 101607 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101611 && option == 1) return new PaidNpcService(1214,643,441,0,1000,false);
                if (npc == 101613 && option == 1) return new PaidNpcService(1020,571,585,0,1000,false);
                if (npc == 101615 && option == 1) return new PaidNpcService(1000,492,669,0,1000,false);
                if (npc == 101617 && option == 1) return new PaidNpcService(1015,744,630,0,1000,false);
                if (npc == 101619 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101621 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101623 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101625 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 102063 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102091 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102093 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102097 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102105 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102109 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102113 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 42 && option == 3) return pkPoints == 100 ? null : new PaidNpcService(1002,518,356,0,pkPoints < 100 ? 0u : 500000u,pkPoints < 100);
                if (npc == 43 && option == 2) return new PaidNpcService(6000,29,72,0,1000,true);
                return null;
            }
        }
internal static bool ValidTokenTravel(PaidNpcService service, InventoryWrite[] writes)
        {
            if (service == null || !service.Valid || service.TokenType == 0 || service.GrantType != 0 || service.Skill != 0 ||
                service.Cost != 0 || writes == null || writes.Length != 1) return false;
            var w = writes[0];
            return w != null && w.Item != null && !w.Insert && w.Attributes == null &&
                w.Position == 0 && w.RequireUnrestricted && w.Item.StaticID == service.TokenType &&
                w.Next == (w.Expected > 1 ? (ushort?)(w.Expected - 1) : null);
        }
internal static bool ValidNovicePackTravel(PaidNpcService service, InventoryWrite[] writes)
        {
            if (service == null || !service.Valid || service.GrantType != 727026 || service.TokenType != 0 ||
                service.Skill != 0 || service.Cost != 0 || service.Map != 1002 || service.X != 402 || service.Y != 391 ||
                writes == null || writes.Length != 1) return false;
            var w = writes[0];
            return w != null && w.Item != null && w.Insert && w.Position == 0 && w.Expected == 0 &&
                w.Next == 0 && w.Item.Amount == 0 && w.Item.StaticID == service.GrantType &&
                w.Item.Free && !w.Item.Locked && !w.Item.Suspicious && w.Item.LockedTime == 0 &&
                w.Item.Plus == 0 && w.Item.Bless == 0 && w.Item.Enchant == 0 &&
                w.Item.Gem1 == 0 && w.Item.Gem2 == 0 && w.Item.RebornEffect == 0 &&
                w.Attributes == null;
        }
private static void LockNovicePackClaim(System.Data.IDbCommand c)
        {
            c.CommandText = "SELECT NovicePackClaimed FROM Characters WHERE UID=@owner FOR UPDATE";
            var state = c.ExecuteScalar();
            if (state == null || state == DBNull.Value || Convert.ToInt32(state) != 0)
                throw new InvalidOperationException("Novice pack eligibility not established");
            c.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND ID=727026";
            if (Convert.ToInt64(c.ExecuteScalar()) != 0)
                throw new InvalidOperationException("Novice pack already present");
        }
private static void WritePaidNpcService(System.Data.IDbCommand c, uint owner, PaidNpcService service)
        {
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", owner);
            if (service.Skill != 0)
            {
                BindItemParameter(c, "@skill", service.Skill);
                c.CommandText = "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Skill already persisted");
                c.CommandText = "INSERT INTO Skills (Owner,ID,Level,Exp) VALUES (@owner,@skill,0,0)";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Skill insert failed");
                c.CommandText = "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill AND Level=0 AND Exp=0";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Skill readback failed");
                c.CommandText = "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Duplicate skill");
            }
            else
            {
                BindItemParameter(c, "@map", service.Map);
                BindItemParameter(c, "@previous", service.PreviousMap);
                BindItemParameter(c, "@x", service.X);
                BindItemParameter(c, "@y", service.Y);
                bool novice = service.GrantType == 727026;
                c.CommandText = novice ?
                    "UPDATE Characters SET Map=@map,PreviousMap=@previous,X=@x,Y=@y,NovicePackClaimed=1 WHERE UID=@owner AND NovicePackClaimed=0" :
                    "UPDATE Characters SET Map=@map,PreviousMap=@previous,X=@x,Y=@y WHERE UID=@owner";
                int affected = c.ExecuteNonQuery();
                if (novice && affected != 1) throw new InvalidOperationException("Novice pack claim conflict");
                c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Map=@map AND PreviousMap=@previous AND X=@x AND Y=@y" +
                    (novice ? " AND NovicePackClaimed=1" : "");
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Paid destination readback failed");
            }
        }
internal static ItemMoveResult ExecuteCurrencyTransaction(System.Data.IDbConnection connection,
            uint owner, uint oldMoney, uint oldCp, uint money, uint cp, Func<bool> owns, PaidNpcService service = null)
        {
            if (connection == null || owner == 0 || owns == null || !owns() ||
                !ValidNativeCurrency(oldMoney, oldCp) || !ValidNativeCurrency(money, cp) ||
                (service != null && (!service.Valid || !service.CanAfford(oldMoney) ||
                 money != oldMoney - service.Cost || cp != oldCp)))
                return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    bool skill = service != null && service.Skill != 0;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) " +
                        (skill ? "IN ('characters','skills')" : "='characters'") + " AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != (skill ? 2 : 1)) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    BindItemParameter(c, "@owner", owner);
                    var change = new CurrencyWrite(oldMoney, oldCp, money, cp);
                    LockCurrencySnapshot(c, change);
                    if (!owns()) throw new InvalidOperationException("Currency owner changed");
                    WriteCurrencySnapshot(c, change);
                    if (service != null) WritePaidNpcService(c, owner, service);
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
                " AND Progress=@progress AND SocketProgress=@socketProgress" +
                " AND RefineryType=0 AND RefineryLevel=0 AND RefineryEffects=0 AND RefineryExpires=0" +
                " AND NOT EXISTS (SELECT 1 FROM itemrefine f WHERE f.item_id=Items.UID)";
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

        internal sealed class NovicePackOpening
        {
            internal sealed class Reward
            {
                internal readonly uint Type;
                internal readonly ushort Count;
                internal readonly bool Bound;
                internal readonly byte Plus;
                internal readonly uint SocketProgress;
                internal Reward(uint type,ushort count,bool bound,byte plus=0,uint socketProgress=0)
                {Type=type;Count=count;Bound=bound;Plus=plus;SocketProgress=socketProgress;}
            }
            internal readonly uint PackUid,Type,Silver;
            internal readonly byte Profession,Level;
            private readonly Reward[] rewards;
            internal Reward[] Rewards { get { return (Reward[])rewards.Clone(); } }
            private NovicePackOpening(uint uid,uint type,byte profession,byte level,uint silver,Reward[] items)
            {PackUid=uid;Type=type;Profession=profession;Level=level;Silver=silver;rewards=items;}
            internal static bool IsPack(uint type){return type>=727026 && type<=727050;}
            internal static bool ConflictsWithD071(uint type)
            {return type==727031 || type==727033 || type==727041 || type==727048;}
            private static int MaximumSlots(uint type)
            {
                if(type<=727034)return 21;
                switch(type)
                {
                    case 727035:return 26;
                    case 727036:case 727040:case 727042:case 727044:case 727045:return 36;
                    case 727037:case 727039:case 727047:return 35;
                    case 727038:return 23;
                    case 727043:case 727046:return 33;
                    case 727049:return 37;
                    case 727050:return 39;
                    default:return 0;
                }
            }
            private static int ClassRewardIndex(byte job)
            {
                if(job>=10 && job<=15)return 0;
                if(job>=20 && job<=25)return 1;
                if(job>=40 && job<=45)return 2;
                if(job>=50 && job<=55)return 3;
                if(job>=60 && job<=65)return 4;
                if(job>=100 && job<=145)return 5;
                return -1;
            }
            internal static NovicePackOpening For(uint uid,uint type,byte profession,byte level,int slots)
            {
                if(uid==0 || !IsPack(type) || ConflictsWithD071(type) || slots<1 || slots>MaximumSlots(type) ||
                    level<(type==727026?1:(type-727026)*5)) return null;
                var items=new List<Reward>();
                uint silver=0;
                if(type==727026)
                {
                    switch(profession/10)
                    {
                        case 1: case 2: items.Add(new Reward(410005,1,true));break;
                        case 4: items.Add(new Reward(1050000,5,false));items.Add(new Reward(410901,1,true));break;
                        case 5: items.Add(new Reward(601005,1,true));break;
                        case 6: items.Add(new Reward(610005,1,true));break;
                        case 10: case 13: case 14:
                            items.Add(new Reward(1001010,5,false));items.Add(new Reward(421005,1,true));break;
                        default: return null;
                    }
                    silver=5000;
                    items.Add(new Reward(1000010,5,false));
                    items.Add(new Reward(1060020,1,false));
                    items.Add(new Reward(1060022,1,false));
                    items.Add(new Reward(1060023,1,false));
                    items.Add(new Reward(721624,2,true));
                }
                else if(type<=727030)
                {
                    if(type==727027) silver=500;
                    bool high=type>=727029;
                    items.Add(new Reward(high?1000030u:1000020u,5,false));
                    items.Add(new Reward(high?1001030u:1001020u,5,false));
                    items.Add(new Reward(721624,1,true));
                    items.Add(new Reward(721623,1,true));
                }
                else
                {
                    switch(type)
                    {
                        case 727032:
                            items.Add(new Reward(1088001,1,false));items.Add(new Reward(1000030,5,false));
                            items.Add(new Reward(1001030,5,false));items.Add(new Reward(721624,2,true));items.Add(new Reward(721623,2,true));break;
                        case 727034:
                            items.Add(new Reward(1200000,1,false));items.Add(new Reward(1002000,5,false));
                            items.Add(new Reward(1001040,5,false));items.Add(new Reward(721624,1,true));items.Add(new Reward(721623,1,true));break;
                        case 727035:
                            items.Add(new Reward(profession<100?1002000u:1001030u,10,false));items.Add(new Reward(723017,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727036:
                            items.Add(new Reward(300000,1,false,0,0xFB7C00u));items.Add(new Reward(721624,2,true));break;
                        case 727037:
                            silver=20000;items.Add(new Reward(1200000,1,true));items.Add(new Reward(1088001,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727038:
                            items.Add(new Reward(profession<100?1002010u:1001040u,10,false));items.Add(new Reward(1060020,1,false));
                            items.Add(new Reward(1060022,2,false));items.Add(new Reward(723017,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727039:
                            items.Add(new Reward(723700,1,true));items.Add(new Reward(1088001,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727040:
                            int skill=ClassRewardIndex(profession);if(skill<0)return null;
                            items.Add(new Reward(new uint[]{721936,721939,721937,722089,720946,721938}[skill],1,true));items.Add(new Reward(721624,2,true));break;
                        case 727042:
                            silver=50000;items.Add(new Reward(723017,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727043:
                            items.Add(new Reward(1060020,1,false));items.Add(new Reward(1060024,2,false));
                            items.Add(new Reward(1088001,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727044:
                            items.Add(new Reward(723700,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727045:
                            items.Add(new Reward(profession<100?120188u:121188u,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727046:
                            items.Add(new Reward(1088001,5,true));break;
                        case 727047:
                            items.Add(new Reward(1060020,1,false));items.Add(new Reward(1060021,2,false));items.Add(new Reward(723017,1,true));break;
                        case 727049:
                            items.Add(new Reward(723700,1,true));items.Add(new Reward(1088001,1,true));break;
                        case 727050:
                            int armor=ClassRewardIndex(profession);if(armor<0)return null;
                            items.Add(new Reward(new uint[]{130109,131109,133109,135109,136109,134109}[armor],1,true,2));break;
                        default:return null;
                    }
                }
                if(type!=727050)items.Add(new Reward(type+1,1,true));
                return new NovicePackOpening(uid,type,profession,level,silver,items.ToArray());
            }
            internal static bool Clean(Structures.ItemInfo item,byte plus=0,uint socketProgress=0)
            {
                return item!=null && item.Location==0 && item.ItemtypeData.HasValue && !item.Locked &&
                    !item.Suspicious && item.LockedTime==0 && item.Plus==plus && item.Bless==0 &&
                    item.Enchant==0 && item.Gem1==0 && item.Gem2==0 && item.RebornEffect==0 &&
                    item.SocketProgress==socketProgress && item.Composition==0;
            }
            internal bool IsInput(InventoryWrite write)
            {
                return write!=null && Clean(write.Item) && write.Item.UniqueID==PackUid &&
                    write.Item.StaticID==Type && write.Item.Free && write.Item.Amount==0 &&
                    write.Item.ItemtypeData.Value.StackLimit==0 && write.Expected==0 &&
                    !write.Insert && !write.Next.HasValue && write.Attributes==null && write.Position==0;
            }
            internal bool Matches(InventoryWrite[] writes,int slots)
            {
                if(slots<1 || slots>MaximumSlots(Type) || writes==null ||
                    writes.Count(w=>w!=null && w.Item!=null && w.Item.UniqueID==PackUid)!=1) return false;
                var amounts=rewards.ToDictionary(r=>r.Type,r=>0u);
                foreach(var w in writes)
                {
                    if(w==null || w.Item==null) return false;
                    if(w.Item.UniqueID==PackUid){if(!IsInput(w))return false;continue;}
                    var reward=rewards.FirstOrDefault(r=>r.Type==w.Item.StaticID);
                    if(reward==null || !Clean(w.Item,reward.Plus,reward.SocketProgress) || w.Item.Free!=reward.Bound ||
                        w.Attributes!=null || w.Position!=0 || !w.Next.HasValue) return false;
                    uint limit=Math.Min((uint)ushort.MaxValue,w.Item.ItemtypeData.Value.StackLimit);
                    if((reward.Plus!=0 || reward.SocketProgress!=0) && (limit!=0 || !w.Insert))return false;
                    if(limit==0)
                    {
                        if(!w.Insert || w.Expected!=0 || w.Item.Amount!=0 || w.Next.Value!=0)return false;
                        amounts[reward.Type]++;
                    }
                    else
                    {
                        if(w.Next.Value==0 || w.Next.Value>limit || w.Next.Value<=w.Expected ||
                            (w.Insert?w.Expected!=0:w.Item.Amount!=w.Expected || w.Expected==0))return false;
                        amounts[reward.Type]+=(uint)(w.Next.Value-w.Expected);
                    }
                }
                return rewards.All(r=>amounts[r.Type]==r.Count);
            }
        }

        internal sealed class CurrencyWrite
        {
            internal readonly uint OldMoney, OldCp, Money, Cp;
            internal readonly NovicePackOpening PackOpening;
            internal CurrencyWrite(uint oldMoney, uint oldCp, uint money, uint cp, NovicePackOpening packOpening = null)
            { OldMoney = oldMoney; OldCp = oldCp; Money = money; Cp = cp; PackOpening=packOpening; }
            internal bool Valid { get { return ValidNativeCurrency(OldMoney, OldCp) && ValidNativeCurrency(Money, Cp) &&
                (PackOpening==null || ((ulong)OldMoney+PackOpening.Silver==Money && OldCp==Cp &&
                (PackOpening.Type!=727037 || OldMoney<=999980000u) && (PackOpening.Type!=727042 || OldMoney<=999950000u))); } }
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
            internal readonly ushort Position;
            internal readonly bool RequireUnrestricted;
            internal InventoryWrite(Structures.ItemInfo item, ushort expected, ushort? next, bool insert = false,
                ItemAttributeChange attributes = null, ushort position = 0, bool requireUnrestricted = false)
            { Item = item; Expected = expected; Next = next; Insert = insert; Attributes = attributes;
              Position = position; RequireUnrestricted = requireUnrestricted; }
        }

        private const int MaxInventoryWrites = 50;
        internal static bool ValidInventoryWrites(IDictionary<uint, ushort> rows, InventoryWrite[] writes)
        {
            if (rows == null || rows.Count > 40 || writes == null || writes.Length == 0 || writes.Length > MaxInventoryWrites)
                return false;
            var seen = new HashSet<uint>();
            int count = rows.Count;
            foreach (var write in writes)
            {
                if (write == null || write.Item == null || write.Item.UniqueID == 0 ||
                    write.Item.StaticID == 0 || write.Item.Location != write.Position ||
                    !seen.Add(write.Item.UniqueID)) return false;
                if (write.RequireUnrestricted && (write.Insert || write.Item.Free || write.Item.Locked ||
                    write.Item.Suspicious)) return false;
                if (write.Position != 0)
                {
                    // Equipped targets can only change attributes, not inventory capacity/amount.
                    if (!IsItemEquipmentPosition(write.Position) || write.Insert || write.Attributes == null ||
                        rows.ContainsKey(write.Item.UniqueID) || write.Expected != write.Item.Amount ||
                        write.Next != write.Expected || !write.Attributes.Valid(write.Item)) return false;
                    continue;
                }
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
            CurrencyWrite currency = null, GroundEscrow ground = null, PaidNpcService destination = null)
        {
            if (connection == null || owner == 0 || writes == null || writes.Length == 0 ||
                writes.Length > MaxInventoryWrites || owns == null || !owns() || (currency != null && !currency.Valid))
                return ItemMoveResult.Rejected;
            writes = (InventoryWrite[])writes.Clone();
            var opening=currency==null?null:currency.PackOpening;
            if(opening!=null && (ground!=null || destination!=null || expectedRows==null ||
                !opening.Matches(writes,expectedRows.Count))) return ItemMoveResult.Rejected;
            if (destination != null && (currency != null || ground != null || (!ValidTokenTravel(destination, writes) && !ValidNovicePackTravel(destination, writes))))
                return ItemMoveResult.Rejected;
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
                        (ground == null ? "('items','characters')" : "('items','characters','grounditemescrow','itemrefine')") + " AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != (ground == null ? 2 : 4)) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    c.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
                    BindItemParameter(c, "@owner", owner);
                    var id = c.ExecuteScalar();
                    if (id == null || id == DBNull.Value || Convert.ToUInt32(id) != owner)
                        throw new InvalidOperationException("Missing inventory owner");
                    if (currency != null) LockCurrencySnapshot(c, currency);
                    if(opening!=null)
                    {
                        BindItemParameter(c,"@job",opening.Profession);
                        BindItemParameter(c,"@level",opening.Level);
                        c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Profession1=@job AND Level=@level AND NovicePackClaimed=1";
                        if(Convert.ToInt64(c.ExecuteScalar())!=1)throw new InvalidOperationException("Novice opening eligibility mismatch");
                        c.CommandText="SELECT COUNT(*) FROM Items WHERE Owner=@owner AND ID BETWEEN 727026 AND 727050";
                        if(Convert.ToInt64(c.ExecuteScalar())!=1)throw new InvalidOperationException("Novice chain ownership mismatch");
                    }
                    bool novice = destination != null && destination.GrantType == 727026;
                    if (novice) LockNovicePackClaim(c);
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
                            string where = " WHERE Owner=@owner AND UID=@uid AND ID=@id AND Position=" +
                                (w.Position == 0 ? "0" : "@position") + " AND Amount=@expected";
                            if (w.Position != 0) BindItemParameter(c, "@position", w.Position);
                            if (compareAttributes || w.RequireUnrestricted)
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
                                // Bound items are allowed only for an exact validated novice opening plan.
                                where += " AND Locked=0 AND Suspicious=0 AND Free=" +
                                    (opening!=null && w.Item.Free?"1":"0") + " AND Dura=@dura AND MaxDura=@maxDura" +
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
                            if (w.Position != 0) BindItemParameter(c, "@position", w.Position);
                            c.CommandText += " AND ID=@id AND Position=" + (w.Position == 0 ? "0" : "@position") + " AND Amount=@next";
                            if (novice) c.CommandText += " AND Free=1 AND Locked=0 AND Suspicious=0";
                            if(opening!=null)
                            {
                                BindItemParameter(c,"@dura",w.Item.CurrentDura);
                                BindItemParameter(c,"@maxDura",w.Item.MaximumDura);
                                BindItemParameter(c,"@color",w.Item.Color);
                                BindItemParameter(c,"@rewardPlus",w.Item.Plus);
                                BindItemParameter(c,"@rewardSocket",w.Item.SocketProgress);
                                c.CommandText+=" AND Free="+(w.Item.Free?"1":"0")+
                                    " AND Locked=0 AND Suspicious=0 AND Plus=@rewardPlus AND Minus=0 AND Enchant=0 AND Soc1=0 AND Soc2=0"+
                                    " AND SocketProgress=@rewardSocket AND Progress=0 AND Dura=@dura AND MaxDura=@maxDura AND Color=@color";
                            }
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
                    if (destination != null) WritePaidNpcService(c, owner, destination);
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
namespace MySqlHandler{static class Connections{public static object Argument="fixture";}}
namespace MySql.Data.MySqlClient{
 class MySqlConnectionStringBuilder{public MySqlConnectionStringBuilder(string s){} public uint ConnectionTimeout;public string ConnectionString="fixture";}
 class MySqlConnection:FakeConnection{
  public static FakeConnection Next;
  public MySqlConnection(string s){Rows=Next.Rows;Attrs=Next.Attrs;Positions=Next.Positions;Restricted=Next.Restricted;AttrReadbackFail=Next.AttrReadbackFail;Money=Next.Money;Cp=Next.Cp;CurrencyReadbackFail=Next.CurrencyReadbackFail;Engine=Next.Engine;OwnerExists=Next.OwnerExists;FailCommit=Next.FailCommit;FailRollback=Next.FailRollback;FailWriteAt=Next.FailWriteAt;ReadbackFail=Next.ReadbackFail;Position=Next.Position;DestinationReadbackFail=Next.DestinationReadbackFail;Job=Next.Job;Level=Next.Level;Claim=Next.Claim;ClaimColumn=Next.ClaimColumn;Bound=Next.Bound;BoundReadbackFail=Next.BoundReadbackFail;ClaimReadbackFail=Next.ClaimReadbackFail;ClaimConflict=Next.ClaimConflict;ExistingPack=Next.ExistingPack;}
  public override void Dispose(){Next.Rows=Rows;Next.Attrs=Attrs;Next.Positions=Positions;Next.Money=Money;Next.Cp=Cp;Next.Updates=Updates;Next.Commits=Commits;Next.Rollbacks=Rollbacks;Next.OwnerFilters=OwnerFilters;Next.Position=Position;Next.Opens=Opens;Next.Serializable=Serializable;Next.Claim=Claim;Next.Bound=Bound;base.Dispose();}
 }
}
static class Kernel{public static MapRegistry DmapHandler=new MapRegistry();public static Dictionary<uint,MapFlag> CQMAP=new Dictionary<uint,MapFlag>();public static bool ShutdownRequested,ExclusiveItemWorldBoundaryHeld,Allow=true;public static bool TryRunExclusiveItemMutation(Action a){if(!Allow)return false;ExclusiveItemWorldBoundaryHeld=true;try{a();return true;}finally{ExclusiveItemWorldBoundaryHeld=false;}} public static uint Next=100; public static Dictionary<uint,Structures.Itemtype> Itemtypes=new Dictionary<uint,Structures.Itemtype>{{100,new Structures.Itemtype{StackLimit=10,Price=30}},{200,new Structures.Itemtype{StackLimit=0,Price=30}}};} static class Common{public const int MAX_USERMONEY=1000000000;} namespace Albetros.Core{static class Common{public const int MAX_USERMONEY=1000000000;}} enum UpdateType{Money,CP} static class Packet{public static class UpdatePacket{public static object Create(uint id,UpdateType t,uint v){return v;}}}
enum ItemAction {Remove}
class ItemPacket {public ItemAction Action;public uint Id;}
static class ItemInfoPacket{public static object Create(Structures.ItemInfo item,ushort mode){return item;}}
static class Handler{
        internal static bool TryPlanNativeComposition(Structures.ItemInfo main, Structures.ItemInfo minor,
            byte mode, out Database.ItemAttributeChange change)
        {
            change = null;
            if (main == null || minor == null || main.UniqueID == minor.UniqueID ||
                main.Location != 0 || minor.Location != 0 || !main.ItemtypeData.HasValue || !minor.ItemtypeData.HasValue ||
                main.Free || main.Locked || main.Suspicious || minor.Free || minor.Locked || minor.Suspicious ||
                main.Plus >= 9 || minor.Plus == 0 || minor.Plus > 9) return false;
            bool stone = minor.StaticID >= 730001 && minor.StaticID <= 730009 &&
                minor.Plus == minor.StaticID % 10;
            if (mode == 3)
            {
                if (main.StaticID != 300000 || minor.StaticID != 300000) return false;
            }
            else if (mode == 0 || mode == 2)
            {
                if (Calculations.Items.ItemPosition(main.StaticID) == 0 || main.StaticID == 300000 ||
                    (!stone && (Calculations.Items.TypeOfItem(main.StaticID) != Calculations.Items.TypeOfItem(minor.StaticID) ||
                    Calculations.Items.ItemPosition(main.StaticID) != Calculations.Items.ItemPosition(minor.StaticID)))) return false;
            }
            else return false;
            ulong progress = (ulong)main.Composition + CompositionPoints(minor.Plus);
            if (progress > uint.MaxValue) return false;
            byte plus = main.Plus;
            while (plus < 9 && progress >= PlusRequirements(plus))
            {
                progress -= PlusRequirements(plus);
                plus++;
            }
            uint socket = main.SocketProgress;
            if (mode == 3)
            {
                uint c1 = main.SocketProgress, c2 = minor.SocketProgress;
                int b = (int)Math.Floor(0.9 * (c1 & 255)) + (int)Math.Floor(0.1 * (c2 & 255));
                int g = (int)Math.Floor(0.9 * ((c1 >> 8) & 255)) + (int)Math.Floor(0.1 * ((c2 >> 8) & 255));
                int r = (int)Math.Floor(0.9 * ((c1 >> 16) & 255)) + (int)Math.Floor(0.1 * ((c2 >> 16) & 255));
                socket = (uint)(b | (g << 8) | (r << 16));
            }
            change = new Database.ItemAttributeChange(main, plus, (uint)progress, socket);
            return change.Valid(main);
        }

        public static uint PlusRequirements(byte plus)
                    {
                switch (plus)
                {
                    case 0:
                        {
                            return 20;
                        }
                    case 1:
                        {
                            return 20;
                        }
                    case 2:
                        {
                            return 80;
                        }
                    case 3:
                        {
                            return 240;
                        }
                    case 4:
                        {
                            return 720;
                        }
                    case 5:
                        {
                            return 2160;
                        }
                    case 6:
                        {
                            return 6480;
                        }
                    case 7:
                        {
                            return 19440;
                        }
                    case 8:
                        {
                            return 58320;
                        }
                    case 9:
                        {
                            return 116640;
                        }
                    case 10:
                        {
                            return 233280;
                        }
                    case 11:
                        {
                            return 466560;
                        }
                    default:
                        {
                            return 0;
                        }
                }
            }
        
        public static uint CompositionPoints(byte plus)
        {
            uint pts = 0;
            switch (plus)
            {
                case 1:
                    pts = 10;
                    break;
                case 2:
                    pts = 40;
                    break;
                case 3:
                    pts = 120;
                    break;
                case 4:
                    pts = 360;
                    break;
                case 5:
                    pts = 1080;
                    break;
                case 6:
                    pts = 3240;
                    break;
                case 7:
                    pts = 9720;
                    break;
                case 8:
                    pts = 29160;
                    break;
                case 9:
                    pts = 87480;
                    break;
                case 10:
                    pts = 262440;
                    break;
                case 11:
                    pts = 787320;
                    break;                
            }
            return pts;
        }
        internal static bool TryShopCost(uint unitPrice, uint amount, int inventoryCount, out uint cost)
        {
            cost = 0;
            if (inventoryCount < 0 || inventoryCount > 40 || amount == 0 ||
                amount > (uint)(40 - inventoryCount)) return false;
            ulong total = (ulong)unitPrice * amount;
            if (total > uint.MaxValue) return false;
            cost = (uint)total;
            return true;
        }

        internal static bool TryShopSale(uint balance, uint maxBalance, uint unitPrice,
            ushort currentDura, ushort maxDura, out uint proceeds)
        {
            proceeds = 0;
            ulong price = unitPrice / 3u;
            if (currentDura == 0) price = 0;
            else if (maxDura != 0 && currentDura <= maxDura)
                price = price * currentDura / maxDura;
            else return false;
            if (balance > maxBalance || price > maxBalance - balance) return false;
            proceeds = (uint)price;
            return true;
        }


}
enum ItemLocation{None=0,Head=1,Necklace=2,Armor=3,WeaponR=4,WeaponL=5,Ring=6,Bottle=7,Boots=8,Garment=9,Fan=10,Tower=11,Steed=12,AccessoryL=15} class DbItemAddition{public uint Type;public byte Plus;}
static class ServerDatabase{public static ContextType Context=new ContextType();public class ContextType{public Repository ItemAdditions=new Repository();}public class Repository{public bool Missing;public int Calls;public DbItemAddition GetByTypeAndLevel(uint t,byte p){Calls++;return Missing?null:new DbItemAddition{Type=t,Plus=p};}}}
static class Calculations{public static class Movement{public static int Distance(ushort x,ushort y,ushort a,ushort b){return Math.Max(Math.Abs(x-a),Math.Abs(y-b));}}public static class Damage{public static Queue<bool> Results=new Queue<bool>();public static bool PercentSuccess(double chance){return Results.Count>0&&Results.Dequeue();}}public static class Items{
public static bool IsArrow(uint id){return id>=1050000&&id<=1051000;}
public static ushort LevelOfItem(uint item){return (ushort)(item/10%1000);}
public static int QualityChance(uint item){return 50;} public static int DBCost(uint item){return 1+100/QualityChance(item);} public static int MetCost(uint item){return 1+100/Chance(item);} public static bool CanEquip(Player p,Structures.ItemInfo i){return p.Allowed;}
public static int Chance(uint item){return 50;}        public static ushort TypeOfItem(uint item)
        {
            return (ushort)(item / 1000);
        }
        public static ItemLocation ItemPosition(uint ID)
        {
            if (ID == 134155 || ID == 131155 || ID == 133155 || ID == 130155)
                return ItemLocation.Garment;
            if ((ID >= 111003 && ID <= 118309) || (ID >= 123000 && ID <= 123109) || (ID >= 141003 && ID <= 143309))
                return ItemLocation.Head;
            else if (ID >= 120003 && ID <= 121249)
                return ItemLocation.Necklace;
            else if (ID >= 130003 && ID <= 137073)
                return ItemLocation.Armor;
            else if (ID >= 150000 && ID <= 159259)
                return ItemLocation.Ring;
            else if (ID >= 160013 && ID <= 160249)
                return ItemLocation.Boots;
            else if (ID >= 181305 && ID <= 194300)
                return ItemLocation.Garment;
            else if (ID >= 201003 && ID <= 201009)
                return ItemLocation.Fan;
            else if (ID >= 202003 && ID <= 202009)
                return ItemLocation.Tower;
            else if (ID == 300000)
                return ItemLocation.Steed;
            else if (ID >= 410003 && ID <= 610439)
                return ItemLocation.WeaponR;
            else if (TypeOfItem(ID) == 900 || TypeOfItem(ID) == 105)
                return ItemLocation.WeaponL;
            else if (ID >= 2100025 && ID <= 2100095)
                return ItemLocation.Bottle;
            else if (ID >= 350001 && ID <= 380015)
                return ItemLocation.AccessoryL;
            return 0;
        }}}
enum MapTypeFlags {RecordDisable}
class MapFlag{public bool Disabled;public bool ContainsFlag(MapTypeFlags f){return Disabled;}}
class MapCell{public bool Valid=true;public bool Check(ushort x,ushort y){return Valid;}}
class MapRegistry{public Dictionary<int,MapCell> Maps=new Dictionary<int,MapCell>();}
class Npc{public MapType Map;public ushort X=50,Y=60;}
class MapType{public uint ID=1002,DynamicID=1002;public Player Resident;public Dictionary<uint,Npc> Npcs=new Dictionary<uint,Npc>();public object Search(uint u){if(Resident!=null&&Resident.UID==u)return Resident;Npc n;Npcs.TryGetValue(u,out n);return n;}}
class EquipmentType{public Dictionary<ItemLocation,Structures.ItemInfo> Slots=new Dictionary<ItemLocation,Structures.ItemInfo>();public int Refresh;public Structures.ItemInfo GetItemBySlot(ItemLocation s){Structures.ItemInfo i;Slots.TryGetValue(s,out i);return i;}public void ShowOthersGear(ItemLocation s){Refresh++;}public void DisplayGears(){Refresh++;}}
class Player{ public bool Alive=true,nativeCurrencyLoaded=true,Allowed=true,Disconnected;
 public uint LastNPC=10062;public byte Level=120,Reborn,Profession=20;public ushort X=50,Y=60;
 public MapType Map=new MapType();public uint PreviousMap=1002;public uint MapID{get{return Map.ID;}}
 public int Publishes;public bool FailPublish;
 bool ChangeMapCore(ushort x,ushort y,uint map,bool committed){
 var f=MySql.Data.MySqlClient.MySqlConnection.Next;
 if(!committed||f.Commits!=1||!f.Position.SequenceEqual(new uint[]{map,PreviousMap,x,y}))throw new Exception("publication before commit");
 Publishes++;if(FailPublish)return false;
 X=x;Y=y;Map=new MapType{ID=map,DynamicID=map,Resident=this};return true;
 }
 public object Trade;public class ShopType{public bool Vending;} public ShopType Shop;
 public EquipmentType Equipment=new EquipmentType();public Structures.ItemInfo _disguiseGarment;
 public int Recalcs;public void Recalculate(){Recalcs++;}public void Disconnect(bool save){Disconnected=true;} uint _money=100,_cp=20; public uint Money{get{return _money;}} public uint CP{get{return _cp;}}
 readonly object persistenceGate=new object();
 public bool UsesNative5987Game=true,FinishedLogin=true,Owner=true;
 public uint UID=9;
 int itemPositionUncertain;
 public Dictionary<uint,Structures.ItemInfo> Inventory=new Dictionary<uint,Structures.ItemInfo>();
 public int Sends;
 bool OwnsSession(){return Owner;}
 bool CanAcceptSessionInput(){return itemPositionUncertain==0;}
 public bool Quarantined{get{return itemPositionUncertain!=0;}} public void SetFixtureCp(uint cp){_cp=cp;} public void SetFixtureMoney(uint money){_money=money;}
 public void Send(object p){Sends++;}
 public bool Add(Structures.ItemInfo i){return AddNativeInventoryItem(i);}
 public bool Remove(uint type,int count,Structures.ItemInfo exact=null){return RemoveNativeInventoryItems(type,count,exact);}
                                 private bool CommitNativeInventoryWrites(Func<Database.InventoryWrite[]> plan, Func<Database.CurrencyWrite> currencyPlan = null,
            Database.GroundEscrow ground = null, Database.PaidNpcService destination = null)
        {
            lock (persistenceGate)
            {
                bool equipped = false, packOpening = false;
                Func<bool> owns = () => UsesNative5987Game && FinishedLogin &&
                    OwnsSession() && CanAcceptSessionInput() && !Kernel.ShutdownRequested &&
                    (!(equipped || packOpening || destination != null) || (Kernel.ExclusiveItemWorldBoundaryHeld && Alive && Trade == null &&
                    (Shop == null || !Shop.Vending)));
                if (!owns()) return false;
                var writes = plan();
                if (writes == null || writes.Length == 0) return false;
                equipped = writes.Any(w => w != null && w.Position != 0);
                if (!owns()) return false;
                var currency = currencyPlan == null ? null : currencyPlan();
                if (currencyPlan != null && (!nativeCurrencyLoaded || currency == null || !currency.Valid ||
                    currency.OldMoney != _money || currency.OldCp != _cp)) return false;
                packOpening=currency!=null && currency.PackOpening!=null;
                if(!owns()) return false;
                var rows = Inventory.Values.ToDictionary(i => i.UniqueID, i => i.Amount);
                if (!Database.ValidInventoryWrites(rows, writes)) return false;
                foreach (var w in writes)
                {
                    Structures.ItemInfo current;
                    if (w.Position != 0)
                    {
                        if (!object.ReferenceEquals(Equipment.GetItemBySlot((ItemLocation)w.Position), w.Item)) return false;
                    }
                    else if (!w.Insert && (!Inventory.TryGetValue(w.Item.UniqueID, out current) ||
                        !object.ReferenceEquals(current, w.Item))) return false;
                }
                // Resolve derived data before any durable write; never call ChangeItemtype/Save on publication.
                var itemTypes = new Dictionary<uint, Structures.Itemtype>();
                var additions = new Dictionary<uint, DbItemAddition>();
                try
                {
                    foreach (var w in writes.Where(w => w.Attributes != null))
                    {
                        Structures.Itemtype type;
                        if (!Kernel.Itemtypes.TryGetValue(w.Attributes.Type, out type)) return false;
                        itemTypes.Add(w.Item.UniqueID, type);
                        if (w.Attributes.Type != w.Attributes.OldType || w.Attributes.Plus != w.Attributes.OldPlus)
                        {
                            var addition = w.Attributes.Plus == 0 ? null :
                                ServerDatabase.Context.ItemAdditions.GetByTypeAndLevel(w.Attributes.Type, w.Attributes.Plus);
                            if (w.Attributes.Plus != 0 && addition == null) return false;
                            additions.Add(w.Item.UniqueID, addition);
                        }
                    }
                }
                catch (Exception) { return false; }
                Database.ItemMoveResult result;
                try
                {
                    var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder((string)MySqlHandler.Connections.Argument);
                    cs.ConnectionTimeout = 5;
                    using (var c = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                        result = Database.ExecuteInventoryTransaction(c, UID, rows, writes, owns, currency, ground, destination);
                }
                catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                if (result == Database.ItemMoveResult.Rejected) return false;
                if (result == Database.ItemMoveResult.Committed)
                {
                    try
                    {
                        if (!owns() || (currency != null && (_money != currency.OldMoney || _cp != currency.OldCp)) ||
                            Inventory.Count != rows.Count ||
                            Inventory.Values.Any(i => i.Location != 0 || !rows.ContainsKey(i.UniqueID) || rows[i.UniqueID] != i.Amount))
                            throw new InvalidOperationException("Inventory publication state changed");
                        foreach (var w in writes)
                        {
                            Structures.ItemInfo current;
                            if (w.Insert)
                            {
                                if (Inventory.ContainsKey(w.Item.UniqueID)) throw new InvalidOperationException("Inventory UID conflict");
                            }
                            else
                            {
                                if (w.Position != 0) current = Equipment.GetItemBySlot((ItemLocation)w.Position);
                                else Inventory.TryGetValue(w.Item.UniqueID, out current);
                                if (!object.ReferenceEquals(current, w.Item) || current.Amount != w.Expected ||
                                    current.Location != w.Position || (w.Attributes != null && !w.Attributes.Matches(current)))
                                    throw new InvalidOperationException("Item changed before publication");
                            }
                        }
                        foreach (var w in writes)
                        {
                            if (!w.Next.HasValue)
                            {
                                if (!Inventory.Remove(w.Item.UniqueID)) throw new InvalidOperationException("Inventory removal conflict");
                            }
                            else
                            {
                                w.Item.Amount = w.Next.Value;
                                if (w.Attributes != null)
                                {
                                    w.Item.Plus = w.Attributes.Plus;
                                    w.Item.Composition = w.Attributes.Progress;
                                    w.Item.SocketProgress = w.Attributes.SocketProgress;
                                    w.Item.StaticID = w.Attributes.Type;
                                    w.Item.ItemtypeData = itemTypes[w.Item.UniqueID];
                                    w.Item.Gem1 = w.Attributes.Gem1;
                                    w.Item.Gem2 = w.Attributes.Gem2;
                                    w.Item.CurrentDura = w.Attributes.Dura;
                                    w.Item.MaximumDura = w.Attributes.MaxDura;
                                    DbItemAddition addition;
                                    if (additions.TryGetValue(w.Item.UniqueID, out addition))
                                        w.Item.AdditionData = addition;
                                }
                                if (w.Insert) Inventory.Add(w.Item.UniqueID, w.Item);
                            }
                        }
                        if (currency != null)
                        {
                            _money = currency.Money;
                            _cp = currency.Cp;
                        }
                        if (destination != null)
                        {
                            PreviousMap = destination.PreviousMap;
                            if (!ChangeMapCore(destination.X, destination.Y, destination.Map, true) ||
                                Map == null || Map.ID != destination.Map || X != destination.X || Y != destination.Y ||
                                !object.ReferenceEquals(Map.Search(UID), this))
                                throw new InvalidOperationException("Token travel publication failed");
                        }
                    }
                    catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                }
                if (result == Database.ItemMoveResult.Indeterminate)
                {
                    System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                    Console.WriteLine("NATIVE_INVENTORY_QUARANTINED");
                    return false;
                }
                if (currency != null)
                {
                    if (currency.OldMoney != currency.Money) Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, currency.Money));
                    if (currency.OldCp != currency.Cp) Send(Packet.UpdatePacket.Create(UID, UpdateType.CP, currency.Cp));
                }
                foreach (var w in writes)
                {
                    if (!w.Next.HasValue)
                        Send(new ItemPacket { Action = ItemAction.Remove, Id = w.Item.UniqueID });
                    else Send(ItemInfoPacket.Create(w.Item, (ushort)(w.Insert ? 1 : 3)));
                }
                if (equipped)
                {
                    Recalculate();
                    foreach (var w in writes.Where(w => w.Position != 0))
                        Equipment.ShowOthersGear((ItemLocation)w.Position);
                    Equipment.DisplayGears();
                }
                return true;
            }
        }

        // Only equivalent stackable items may share a purchased stack.
        private static bool SameNativeShopStack(Structures.ItemInfo a, Structures.ItemInfo b, bool allowBound = false)
        {
            return a.StaticID == b.StaticID && a.Location == 0 && a.Amount > 0 &&
                a.Free == b.Free && (allowBound || !a.Free) && !a.Locked && !a.Suspicious && a.LockedTime == 0 &&
                a.Plus == b.Plus && a.Bless == b.Bless && a.Enchant == b.Enchant &&
                a.Gem1 == b.Gem1 && a.Gem2 == b.Gem2 && a.Color == b.Color &&
                a.SocketProgress == b.SocketProgress && a.Composition == b.Composition &&
                a.CurrentDura == b.CurrentDura && a.MaximumDura == b.MaximumDura &&
                a.RebornEffect == b.RebornEffect;
        }
internal bool TryNativeNovicePackOpen(uint uid)
        {
            bool done=false;
            Action execute=() =>
            {
                Database.CurrencyWrite currency=null;
                done=CommitNativeInventoryWrites(() =>
                {
                    Structures.ItemInfo pack;
                    if(!Kernel.ExclusiveItemWorldBoundaryHeld || !Alive || !nativeCurrencyLoaded ||
                        Trade!=null || (Shop!=null && Shop.Vending) || Map==null ||
                        !Inventory.TryGetValue(uid,out pack) || !Database.NovicePackOpening.Clean(pack) ||
                        !pack.Free || pack.Amount!=0 || pack.ItemtypeData.Value.StackLimit!=0 ||
                        Inventory.Values.Count(i=>Database.NovicePackOpening.IsPack(i.StaticID))!=1) return null;
                    var opening=Database.NovicePackOpening.For(uid,pack.StaticID,Profession,Level,Inventory.Count);
                    if(opening==null || (ulong)_money+opening.Silver>uint.MaxValue ||
                        !Database.ValidNativeCurrency(_money+opening.Silver,_cp)) return null;
                    currency=new Database.CurrencyWrite(_money,_cp,_money+opening.Silver,_cp,opening);
                    var writes=new List<Database.InventoryWrite>{new Database.InventoryWrite(pack,0,null)};
                    foreach(var reward in opening.Rewards)
                    {
                        Structures.Itemtype type;
                        if(!Kernel.Itemtypes.TryGetValue(reward.Type,out type)) return null;
                        var sample=new Structures.ItemInfo(reward.Type);
                        sample.Plus=reward.Plus;sample.SocketProgress=reward.SocketProgress;sample.Bless=sample.Enchant=sample.Gem1=sample.Gem2=0;
                        sample.Free=reward.Bound;sample.AdditionData=null;
                        if(!Database.NovicePackOpening.Clean(sample,reward.Plus,reward.SocketProgress))return null;
                        uint remaining=reward.Count,limit=Math.Min((uint)ushort.MaxValue,type.StackLimit);
                        if(limit>1)
                        {
                            foreach(var existing in Inventory.Values.Where(i=>Database.NovicePackOpening.Clean(i) &&
                                SameNativeShopStack(i,sample,true) && i.ItemtypeData.Value.StackLimit==type.StackLimit)
                                .OrderBy(i=>i.Amount).ThenBy(i=>i.UniqueID))
                            {
                                uint take=Math.Min(remaining,(uint)Math.Max(0,(int)limit-existing.Amount));
                                if(take==0)continue;
                                writes.Add(new Database.InventoryWrite(existing,existing.Amount,(ushort)(existing.Amount+take)));
                                remaining-=take;if(remaining==0)break;
                            }
                        }
                        while(remaining>0)
                        {
                            var item=new Structures.ItemInfo(reward.Type);
                            item.Plus=reward.Plus;item.SocketProgress=reward.SocketProgress;item.Bless=item.Enchant=item.Gem1=item.Gem2=0;
                            item.Free=reward.Bound;item.AdditionData=null;
                                                        if(!Database.NovicePackOpening.Clean(item,reward.Plus,reward.SocketProgress))return null;
                            if(reward.Plus!=0)
                            {
                                item.AdditionData=ServerDatabase.Context.ItemAdditions.GetByTypeAndLevel(reward.Type,reward.Plus);
                                if(item.AdditionData==null)return null;
                            }
                            uint take=limit==0?1:Math.Min(remaining,limit);
                            writes.Add(new Database.InventoryWrite(item,0,limit==0?(ushort)0:(ushort)take,true));
                            remaining-=take;
                        }
                    }
                    return writes.ToArray();
                },()=>currency);
            };
            if(Kernel.ExclusiveItemWorldBoundaryHeld)execute();
            else if(!Kernel.TryRunExclusiveItemMutation(execute))return false;
            if(!CanAcceptSessionInput())Disconnect(false);
            return done;
        }

        // Native shops reuse the same inventory publication and currency transaction.
        internal bool TryNativeShopBuy(uint type, uint quantity, bool cp, uint unitPrice, byte plus)
        {
            Database.CurrencyWrite currency = null;
            return CommitNativeInventoryWrites(() =>
            {
                uint cost;
                if (!Alive || !nativeCurrencyLoaded || !Kernel.Itemtypes.ContainsKey(type) ||
                    !Handler.TryShopCost(unitPrice, quantity, Inventory.Count, out cost) ||
                    (cp ? _cp : _money) < cost) return null;
                currency = new Database.CurrencyWrite(_money, _cp,
                    cp ? _money : _money - cost, cp ? _cp - cost : _cp);
                var writes = new List<Database.InventoryWrite>();
                var sample = new Structures.ItemInfo(type);
                sample.Plus = plus; sample.Bless = 0; sample.Enchant = 0;
                sample.Gem1 = 0; sample.Gem2 = 0; sample.Free = false;
                if (!sample.ItemtypeData.HasValue) return null;
                uint remaining = quantity;
                ushort limit = (ushort)Math.Min((uint)ushort.MaxValue, sample.ItemtypeData.Value.StackLimit);
                if (sample.Amount == 1 && limit > 1)
                {
                    foreach (var existing in Inventory.Values.Where(i => SameNativeShopStack(i, sample))
                        .OrderBy(i => i.Amount).ThenBy(i => i.UniqueID))
                    {
                        uint take = Math.Min(remaining, (uint)Math.Max(0, limit - existing.Amount));
                        if (take == 0) continue;
                        writes.Add(new Database.InventoryWrite(existing, existing.Amount,
                            checked((ushort)(existing.Amount + take))));
                        remaining -= take;
                        if (remaining == 0) break;
                    }
                }
                while (remaining > 0)
                {
                    var item = writes.Any(w => w.Insert) ? new Structures.ItemInfo(type) : sample;
                    item.Plus = plus; item.Bless = 0; item.Enchant = 0;
                    item.Gem1 = 0; item.Gem2 = 0; item.Free = false;
                    uint take = sample.Amount == 1 && limit > 1 ? Math.Min(remaining, (uint)limit) : 1;
                    writes.Add(new Database.InventoryWrite(item, 0,
                        sample.Amount == 0 ? (ushort)0 : checked((ushort)take), true));
                    remaining -= take;
                }
                return writes.ToArray();
            }, () => currency);
        }

        internal bool TryNativeShopSell(uint uid)
        {
            Database.CurrencyWrite currency = null;
            return CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item;
                Structures.Itemtype type;
                uint proceeds;
                if (!Alive || !nativeCurrencyLoaded || !Inventory.TryGetValue(uid, out item) ||
                    !item.ItemtypeData.HasValue || item.Location != 0 || item.Locked || item.Suspicious || item.Free ||
                    !Kernel.Itemtypes.TryGetValue(item.StaticID, out type) ||
                    !Handler.TryShopSale(_money, (uint)Common.MAX_USERMONEY, type.Price,
                        item.CurrentDura, item.MaximumDura, out proceeds)) return null;
                currency = new Database.CurrencyWrite(_money, _cp, _money + proceeds, _cp);
                return new[] { new Database.InventoryWrite(item, item.Amount,
                    item.Amount > 1 ? (ushort?)(item.Amount - 1) : null) };
            }, () => currency);
        }

        // Candidate domain writer only. Native2036 wire admission remains disabled.
        internal bool TryNativeComposition(uint mainUid, uint minorUid, byte mode)
        {
            return CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo main, minor;
                if (!Alive || mainUid == minorUid || !Inventory.TryGetValue(mainUid, out main) ||
                    !Inventory.TryGetValue(minorUid, out minor)) return null;
                Database.ItemAttributeChange change;
                if (!Handler.TryPlanNativeComposition(main, minor, mode, out change)) return null;
                return new[] {
                    new Database.InventoryWrite(main, main.Amount, main.Amount, false, change),
                    new Database.InventoryWrite(minor, minor.Amount,
                        minor.Amount > 1 ? (ushort?)(minor.Amount - 1) : null)
                };
            });
        }

        private static bool NativeAttributeEligible(Structures.ItemInfo item)
        {
            return item != null && item.Location == 0 && item.ItemtypeData.HasValue &&
                !item.Free && !item.Locked && !item.Suspicious;
        }

        private static Database.InventoryWrite AttributeWrite(Structures.ItemInfo item, Database.ItemAttributeChange change)
        {
            return new Database.InventoryWrite(item, item.Amount, item.Amount, false, change);
        }

        private bool AppendNativeMaterials(List<Database.InventoryWrite> writes, uint type, int count, uint exclude)
        {
            foreach (var item in Inventory.Values.Where(i => i.StaticID == type && i.UniqueID != exclude &&
                NativeAttributeEligible(i)).OrderBy(i => i.UniqueID))
            {
                int have = Math.Max(1, (int)item.Amount), take = Math.Min(have, count);
                writes.Add(new Database.InventoryWrite(item, item.Amount,
                    take == have ? (ushort?)null : (ushort)(have - take), requireUnrestricted: true));
                count -= take;
                if (count == 0) return true;
            }
            return false;
        }

        // Reuse the authorized native NPC dialog owner; no raw material/price/type from the client.
        private bool RunNativeNpcItemMutation(uint npc, Func<bool> action)
        {
            bool done = false;
            Action execute = () =>
            {
                if (!UsesNative5987Game || !FinishedLogin || !Alive || !CanAcceptSessionInput() ||
                    Trade != null || (Shop != null && Shop.Vending) || LastNPC != npc || Map == null) return;
                var role = Map.Search(npc) as Npc;
                if (role == null || !object.ReferenceEquals(Map, role.Map) ||
                    Calculations.Movement.Distance(X, Y, role.X, role.Y) > 18) return;
                done = action();
            };
            if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
            else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
            if (!CanAcceptSessionInput()) Disconnect(false);
            return done;
        }

        internal static bool IsNativeNovicePackOption(uint npc, uint option)
        {
            return Database.PaidNpcService.NovicePackFor(npc, option) != null;
        }
internal bool TryNativeNovicePackTravel(uint npc, uint option)
        {
            if (!IsNativeNovicePackOption(npc, option)) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock (persistenceGate)
                {
                    if (!OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    var service = Database.PaidNpcService.NovicePackFor(npc, option);
                    uint map = service.Map;
                    // Original NPC placement is the starter map, not a level-based eligibility guess.
                    if (Map == null || Map.ID != 1010 || Map.DynamicID != Map.ID ||
                        !Kernel.DmapHandler.Maps.ContainsKey((int)map) ||
                        !Kernel.DmapHandler.Maps[(int)map].Check(service.X,service.Y) || !Kernel.CQMAP.ContainsKey(map))
                        return false;
                    uint previous = PreviousMap;
                    if (!Kernel.CQMAP[map].ContainsFlag(MapTypeFlags.RecordDisable)) previous = map;
                    else if (Kernel.CQMAP.ContainsKey(MapID) && !Kernel.CQMAP[MapID].ContainsFlag(MapTypeFlags.RecordDisable))
                        previous = MapID;
                    service = service.WithPreviousMap(previous);
                    return CommitNativeInventoryWrites(() =>
                    {
                        if (Inventory.Count >= 40 || Inventory.Values.Any(i => i.StaticID == service.GrantType) ||
                            !Kernel.Itemtypes.ContainsKey(service.GrantType)) return null;
                        var item = new Structures.ItemInfo(service.GrantType);
                        item.Plus = item.Bless = item.Enchant = item.Gem1 = item.Gem2 = 0;
                        item.Free = true; item.AdditionData = null;
                        // The inspected original L1 pack is nonstackable (Amount=0).
                        if (!item.ItemtypeData.HasValue || item.ItemtypeData.Value.StackLimit != 0 ||
                            item.Amount != 0 || item.Location != 0) return null;
                        return new[] { new Database.InventoryWrite(item, 0, item.Amount, true) };
                    }, destination: service);
                }
            });
        }
internal static bool IsNativeTokenTravelOption(uint npc, uint option)
        {
            return Database.PaidNpcService.TokenTravelFor(npc, option) != null;
        }
internal bool TryNativeTokenTravel(uint npc, uint option)
        {
            if (!IsNativeTokenTravelOption(npc, option)) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock (persistenceGate)
                {
                    if (!OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    var service = Database.PaidNpcService.TokenTravelFor(npc, option);
                    uint map = service.Map;
                    if (Map == null || Map.DynamicID != Map.ID ||
                        !Kernel.DmapHandler.Maps.ContainsKey((int)map) ||
                        !Kernel.DmapHandler.Maps[(int)map].Check(service.X,service.Y) || !Kernel.CQMAP.ContainsKey(map))
                        return false;
                    uint previous = PreviousMap;
                    if (!Kernel.CQMAP[map].ContainsFlag(MapTypeFlags.RecordDisable)) previous = map;
                    else if (Kernel.CQMAP.ContainsKey(MapID) && !Kernel.CQMAP[MapID].ContainsFlag(MapTypeFlags.RecordDisable))
                        previous = MapID;
                    service = service.WithPreviousMap(previous);
                    return CommitNativeInventoryWrites(() =>
                    {
                        var writes = new List<Database.InventoryWrite>();
                        return AppendNativeMaterials(writes, service.TokenType, 1, 0) ? writes.ToArray() : null;
                    }, destination: service);
                }
            });
        }
internal static bool IsNativeNpcRecipeOption(uint npc, uint option)
        {
            return ((npc == 2065 || npc == 2071) && (option == 1 || option == 2)) ||
                (npc == 5004 && option >= 2 && option <= 5);
        }

        // Server-derived recipe output, with the existing compatible stack predicate.
        private bool AppendNativeNpcReward(List<Database.InventoryWrite> writes, uint type)
        {
            if (!Kernel.Itemtypes.ContainsKey(type)) return false;
            var reward = new Structures.ItemInfo(type);
            reward.Plus = reward.Bless = reward.Enchant = reward.Gem1 = reward.Gem2 = 0;
            reward.Free = false; reward.AdditionData = null;
            if (!reward.ItemtypeData.HasValue || reward.Location != 0 || reward.Amount > 1) return false;
            if (reward.Amount == 1 && reward.ItemtypeData.Value.StackLimit > 1)
            {
                var stack = Inventory.Values.Where(i => i.ItemtypeData.HasValue &&
                    SameNativeShopStack(i, reward) && i.Amount < reward.ItemtypeData.Value.StackLimit &&
                    i.Amount < ushort.MaxValue && !writes.Any(w => w.Item.UniqueID == i.UniqueID))
                    .OrderBy(i => i.Amount).ThenBy(i => i.UniqueID).FirstOrDefault();
                if (stack != null)
                {
                    writes.Add(new Database.InventoryWrite(stack, stack.Amount, checked((ushort)(stack.Amount + 1)),
                        requireUnrestricted: true));
                    return true;
                }
            }
            writes.Add(new Database.InventoryWrite(reward, 0, reward.Amount, true));
            return true;
        }

        // Exact original NPC2065/2071/5004 scripts; no arbitrary material/price/output from the wire.
        internal bool TryNativeNpcRecipe(uint npc, uint option)
        {
            if (!IsNativeNpcRecipeOption(npc, option)) return false;
            Database.CurrencyWrite currency = null;
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                if (npc == 2071)
                {
                    uint material = option == 1 ? 1088000u : 720028u;
                    uint credit = option == 1 ? 215u : 2150u;
                    if (!nativeCurrencyLoaded || (ulong)_cp + credit > int.MaxValue ||
                        !AppendNativeMaterials(writes, material, 1, 0)) return null;
                    currency = new Database.CurrencyWrite(_money, _cp, _money, _cp + credit);
                }
                else if (npc == 2065)
                {
                    // Original elif order: choose the first of the eight qualifying gem families.
                    for (uint id = 700000 + option; id <= 700070 + option; id += 10)
                    {
                        if (!HasItem(id, 10)) continue;
                        if (!AppendNativeMaterials(writes, id, 10, 0) ||
                            !AppendNativeNpcReward(writes, id + 1)) return null;
                        break;
                    }
                }
                else if (option < 5)
                {
                    uint material = option == 2 ? 1088001u : option == 3 ? 1088000u : 730001u;
                    uint reward = option == 2 ? 720027u : option == 3 ? 720028u : 723712u;
                    if (!AppendNativeMaterials(writes, material, option == 4 ? 5 : 10, 0) ||
                        !AppendNativeNpcReward(writes, reward)) return null;
                }
                else
                {
                    // Original independent if branches: pack every eligible family once, in one commit.
                    uint[] materials = {700001,700011,700021,700031,700041,700051,700061,700071,700101,700121};
                    uint[] rewards = {727066,727065,727064,727063,727062,727067,727068,727069,727061,727060};
                    for (int n = 0; n < materials.Length; n++)
                    {
                        if (!HasItem(materials[n], 5)) continue;
                        if (!AppendNativeMaterials(writes, materials[n], 5, 0) ||
                            !AppendNativeNpcReward(writes, rewards[n])) return null;
                    }
                }
                return writes.Count == 0 ? null : writes.ToArray();
            }, npc == 2071 ? (Func<Database.CurrencyWrite>)(() => currency) : null));
        }

        public bool HasItem(uint ID, int amount = 1)
        {
            var Items = from I in this.Inventory.Values where I.StaticID == ID select I;
            int count = 0;
            foreach (Structures.ItemInfo i in Items)
                count += Math.Max(1,(int)i.Amount);
            return count >= amount;
        }
        internal bool TryNativeCelestialStone()
        {
            return RunNativeNpcItemMutation(300500, () => CommitNativeInventoryWrites(() =>
            {
                if (Level < 120 || Reborn > 0 || !Kernel.Itemtypes.ContainsKey(721259)) return null;
                var writes = new List<Database.InventoryWrite>();
                for (uint id = 700002; id <= 700072; id += 10)
                    if (!AppendNativeMaterials(writes, id, 1, 0)) return null;
                var reward = new Structures.ItemInfo(721259);
                reward.Plus = reward.Bless = reward.Enchant = reward.Gem1 = reward.Gem2 = 0;
                reward.Free = false; reward.AdditionData = null;
                if (!reward.ItemtypeData.HasValue) return null;
                writes.Add(new Database.InventoryWrite(reward, 0, reward.Amount, true));
                return writes.ToArray();
            }));
        }

        internal bool TryNativeNpcUpgrade(uint npc, uint option)
        {
            uint slot, material;
            bool quality = false;
            if (npc == 7050 && option >= 21 && option <= 28)
            { slot = option - 20; material = 1088000; }
            else if (npc == 10062 && option >= 41 && option <= 48)
            { slot = option - 40; material = 1088000; quality = true; }
            else if (npc == 10062 && option >= 11 && option <= 18)
            { slot = option - 10; material = 1088001; }
            else return false;
            if (slot < 1 || slot > 8 || slot == 7) return false;
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var item = Equipment.GetItemBySlot((ItemLocation)slot);
                if (item == null || item.Location != slot || !item.ItemtypeData.HasValue ||
                    item.Free || item.Locked || item.Suspicious || item.Plus > 9 ||
                    object.ReferenceEquals(item, _disguiseGarment)) return null;
                uint next = item.StaticID;
                int cost;
                if (quality)
                {
                    if (next % 10 == 9) return null;
                    cost = Calculations.Items.DBCost(next);
                    if (next % 10 < 5) next += 5 - next % 10;
                    next++;
                }
                else
                {
                    cost = npc == 7050 ? 1 : Calculations.Items.MetCost(next);
                    if (next > uint.MaxValue - 110) return null;
                    next += 10;
                    for (int n = 0; n < 10 && !Kernel.Itemtypes.ContainsKey(next); n++)
                    {
                        next += 10;
                        if (Calculations.Items.TypeOfItem(next) != Calculations.Items.TypeOfItem(item.StaticID)) return null;
                    }
                }
                Structures.Itemtype type;
                if (cost <= 0 || !Kernel.Itemtypes.TryGetValue(next, out type) ||
                    type.Requirements.Level > Level || (!quality && npc == 10062 && type.Requirements.Level > 120) ||
                    Calculations.Items.TypeOfItem(next) != Calculations.Items.TypeOfItem(item.StaticID) ||
                    Calculations.Items.ItemPosition(next) != Calculations.Items.ItemPosition(item.StaticID) ||
                    (quality && Calculations.Items.LevelOfItem(next) != Calculations.Items.LevelOfItem(item.StaticID))) return null;
                var candidate = new Structures.ItemInfo { StaticID = next, ItemtypeData = type };
                if (!Calculations.Items.CanEquip(this, candidate)) return null;
                var writes = new List<Database.InventoryWrite>();
                if (!AppendNativeMaterials(writes, material, cost, item.UniqueID)) return null;
                var change = new Database.ItemAttributeChange(item, item.Plus, item.Composition, item.SocketProgress,
                    type: next, dura: type.Amount, maxDura: type.AmountLimit);
                writes.Add(new Database.InventoryWrite(item, item.Amount, item.Amount, false, change, (ushort)slot));
                return writes.ToArray();
            }));
        }

        // Domain candidates: no native packet decoder/route is enabled here.
        internal bool TryNativeSocketGem(uint uid, uint gemUid, byte socket, bool remove)
        {
            return CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item, gem;
                if (!Alive || (socket != 1 && socket != 2) ||
                    !Inventory.TryGetValue(uid, out item) || !NativeAttributeEligible(item) ||
                    Calculations.Items.ItemPosition(item.StaticID) == 0) return null;
                byte old = socket == 1 ? item.Gem1 : item.Gem2;
                byte next = 255;
                var writes = new List<Database.InventoryWrite>();
                if (remove)
                {
                    if (old == 0 || old == 255) return null;
                }
                else
                {
                    if (old != 255 || uid == gemUid || !Inventory.TryGetValue(gemUid, out gem) ||
                        !NativeAttributeEligible(gem) || gem.StaticID < 700001 || gem.StaticID > 700073 ||
                        gem.StaticID % 10 < 1 || gem.StaticID % 10 > 3) return null;
                    next = (byte)(gem.StaticID % 1000);
                    writes.Add(new Database.InventoryWrite(gem, gem.Amount,
                        gem.Amount > 1 ? (ushort?)(gem.Amount - 1) : null));
                }
                writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus,
                    item.Composition, item.SocketProgress, gem1: socket == 1 ? next : item.Gem1,
                    gem2: socket == 2 ? next : item.Gem2)));
                return writes.ToArray();
            });
        }

        internal bool TryNativeOpenSocket(uint uid)
        {
            return CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item;
                if (!Alive || !Inventory.TryGetValue(uid, out item) || !NativeAttributeEligible(item) ||
                    item.StaticID < 410003 || item.StaticID > 610439 || item.Gem2 != 0) return null;
                bool first = item.Gem1 == 0;
                var writes = new List<Database.InventoryWrite>();
                if (!AppendNativeMaterials(writes, 1088000, first ? 1 : 5, uid)) return null;
                writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus,
                    item.Composition, item.SocketProgress, gem1: first ? (byte)255 : item.Gem1,
                    gem2: first ? (byte)0 : (byte)255)));
                return writes.ToArray();
            });
        }

        internal bool TryNativeUpgrade(uint uid, uint materialUid, bool quality)
        {
            return CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item, material;
                if (!Alive || uid == materialUid || !Inventory.TryGetValue(uid, out item) ||
                    !Inventory.TryGetValue(materialUid, out material) || !NativeAttributeEligible(item) ||
                    !NativeAttributeEligible(material) || item.CurrentDura == 0 ||
                    Calculations.Items.ItemPosition(item.StaticID) == 0) return null;
                if (quality ? material.StaticID != 1088000 :
                    (material.StaticID != 1088001 && material.StaticID != 1088002)) return null;
                uint next = item.StaticID;
                if (quality)
                {
                    if (next % 10 == 9) return null;
                    if (next % 10 < 5) next += 5 - next % 10;
                    next++;
                }
                else
                {
                    if (item.ItemtypeData.Value.Requirements.Level >= 120 || next > uint.MaxValue - 50) return null;
                    next += 10;
                    for (int n = 0; n < 4 && !Kernel.Itemtypes.ContainsKey(next); n++) next += 10;
                }
                Structures.Itemtype newType;
                if (!Kernel.Itemtypes.TryGetValue(next, out newType) ||
                    Calculations.Items.TypeOfItem(next) != Calculations.Items.TypeOfItem(item.StaticID) ||
                    Calculations.Items.ItemPosition(next) != Calculations.Items.ItemPosition(item.StaticID) ||
                    (quality && Calculations.Items.LevelOfItem(next) != Calculations.Items.LevelOfItem(item.StaticID)) ||
                    (!quality && newType.Requirements.Level > 120)) return null;
                bool success = Calculations.Damage.PercentSuccess(quality ? Calculations.Items.QualityChance(item.StaticID) :
                    Calculations.Items.Chance(item.StaticID));
                byte g1 = item.Gem1, g2 = item.Gem2;
                if (success)
                {
                    if (g1 == 0 && g2 == 0 && Calculations.Damage.PercentSuccess(quality ? 1.5 : .5)) g1 = 255;
                    else if (g1 != 0 && g2 == 0 && Calculations.Damage.PercentSuccess(quality ? .9 : .3)) g2 = 255;
                }
                var change = new Database.ItemAttributeChange(item, item.Plus, item.Composition, item.SocketProgress,
                    type: success ? next : item.StaticID, gem1: g1, gem2: g2,
                    dura: success ? (quality ? item.CurrentDura : newType.Amount) : (ushort)(item.CurrentDura / 2),
                    maxDura: success && !quality ? newType.AmountLimit : item.MaximumDura);
                return new[] { AttributeWrite(item, change), new Database.InventoryWrite(material, material.Amount,
                    material.Amount > 1 ? (ushort?)(material.Amount - 1) : null) };
            });
        }

        internal bool TryNativeRepair(uint uid)
        {
            Database.CurrencyWrite currency = null;
            // Broken items use the original five-meteor material path, no Silver debit.
            return CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item;
                if (!Alive || !nativeCurrencyLoaded || !Inventory.TryGetValue(uid, out item) ||
                    !NativeAttributeEligible(item) || Calculations.Items.IsArrow(item.StaticID) ||
                    Calculations.Items.ItemPosition(item.StaticID) == 0 || item.MaximumDura == 0 ||
                    item.CurrentDura >= item.MaximumDura) return null;
                var writes = new List<Database.InventoryWrite>();
                uint cost = 0;
                if (item.CurrentDura == 0)
                {
                    if (!AppendNativeMaterials(writes, 1088001, 5, uid)) return null;
                }
                else
                {
                    uint price = item.ItemtypeData.Value.Price;
                    cost = price - (uint)((ulong)item.CurrentDura * price / item.MaximumDura);
                    if (_money < cost) return null;
                }
                currency = new Database.CurrencyWrite(_money, _cp, _money - cost, _cp);
                writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus,
                    item.Composition, item.SocketProgress, dura: item.MaximumDura)));
                return writes.ToArray();
            }, () => currency);
        }

        internal bool InsertNativeInventoryItem(Structures.ItemInfo item)
        {
            return CommitNativeInventoryWrites(() =>
                item == null || !item.ItemtypeData.HasValue ? null :
                new[] { new Database.InventoryWrite(item, 0, item.Amount, true) });
        }

        private bool AddNativeInventoryItem(Structures.ItemInfo item)
        {
            return CommitNativeInventoryWrites(() =>
            {
                if (item == null || !item.ItemtypeData.HasValue || item.Location != 0 ||
                    Inventory.ContainsKey(item.UniqueID)) return null;
                var writes = new List<Database.InventoryWrite>();
                ushort remaining = item.Amount;
                if (remaining > 0 && remaining < item.ItemtypeData.Value.StackLimit)
                {
                    foreach (var existing in Inventory.Values.Where(i => i.StaticID == item.StaticID)
                        .OrderBy(i => i.Amount).ToArray())
                    {
                        if (remaining == 0) break;
                        if (!existing.ItemtypeData.HasValue || existing.Location != 0) return null;
                        int space = Math.Max(0, (int)existing.ItemtypeData.Value.StackLimit - existing.Amount);
                        int take = Math.Min(space, (int)remaining);
                        if (take == 0) continue;
                        writes.Add(new Database.InventoryWrite(existing, existing.Amount,
                            checked((ushort)(existing.Amount + take))));
                        remaining = (ushort)(remaining - take);
                    }
                }
                if (remaining > 0 || item.Amount == 0)
                    writes.Add(new Database.InventoryWrite(item, 0, remaining, true));
                return writes.ToArray();
            });
        }

        private bool RemoveNativeInventoryItems(uint type, int amount, Structures.ItemInfo exact)
        {
            if (amount <= 0) return false;
            return CommitNativeInventoryWrites(() =>
            {
                var items = exact == null ? Inventory.Values.Where(i => i.StaticID == type).ToArray() : new[] { exact };
                var writes = new List<Database.InventoryWrite>();
                int remaining = amount;
                foreach (var item in items)
                {
                    if (remaining == 0) break;
                    int have = Math.Max(1, (int)item.Amount);
                    int take = Math.Min(have, remaining);
                    ushort? next = take == have ? (ushort?)null : (ushort)(have - take);
                    writes.Add(new Database.InventoryWrite(item, item.Amount, next));
                    remaining -= take;
                }
                if (remaining != 0 && exact == null) return null;
                return writes.ToArray();
            });
        }


}
class FakeConnection : IDbConnection {
 public Dictionary<uint,ushort> Rows=new Dictionary<uint,ushort>();public Dictionary<uint,ushort> Positions=new Dictionary<uint,ushort>(),WorkPositions;public HashSet<uint> Restricted=new HashSet<uint>();
 public Dictionary<uint,ushort> Work; public Dictionary<uint,uint[]> Attrs=new Dictionary<uint,uint[]>(), WorkAttrs; public bool AttrReadbackFail; public uint Money=100,Cp=20,WorkMoney,WorkCp; public bool CurrencyReadbackFail;
 public uint[] Position={1002,1002,50,60},WorkPosition;public bool DestinationReadbackFail;
 public byte Job=20,Level=120; public int? Claim=0,WorkClaim; public bool ClaimColumn=true,BoundReadbackFail,ClaimReadbackFail,ClaimConflict,ExistingPack;public HashSet<uint> Bound=new HashSet<uint>(),WorkBound;
 public bool Engine=true,OwnerExists=true,FailCommit,FailRollback,ReadbackFail;
 public int FailWriteAt,Updates,Commits,Rollbacks,Opens;
 public uint ExpectedOwner=9;
 public bool OwnerFilters=true,Serializable;
 public string ConnectionString{get;set;} public int ConnectionTimeout{get{return 0;}}
 public string Database{get{return "fixture";}} public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;Opens++;}
 public void Close(){State=ConnectionState.Closed;}
 public virtual void Dispose(){Close();}
 public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Unspecified);}
 public IDbTransaction BeginTransaction(IsolationLevel level){Serializable=level==IsolationLevel.Serializable;Work=new Dictionary<uint,ushort>(Rows);WorkPositions=new Dictionary<uint,ushort>(Positions);WorkAttrs=Attrs.ToDictionary(x=>x.Key,x=>(uint[])x.Value.Clone());WorkMoney=Money;WorkCp=Cp;WorkPosition=(uint[])Position.Clone();WorkClaim=Claim;WorkBound=new HashSet<uint>(Bound);return new Tx(this);}
 class Tx:IDbTransaction{
  FakeConnection c;public Tx(FakeConnection c){this.c=c;}
  public IDbConnection Connection{get{return c;}} public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
  public void Commit(){c.Commits++;if(c.FailCommit)throw new Exception("fixture commit");c.Rows=new Dictionary<uint,ushort>(c.Work);c.Positions=c.WorkPositions;c.Attrs=c.WorkAttrs;c.Money=c.WorkMoney;c.Cp=c.WorkCp;c.Position=c.WorkPosition;c.Claim=c.WorkClaim;c.Bound=c.WorkBound;}
  public void Rollback(){c.Rollbacks++;if(c.FailRollback)throw new Exception("fixture rollback");c.Work=null;}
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
 if(CommandText.Contains("information_schema"))return CommandText.Contains("='characters'")?(c.Engine?1:0):(c.Engine?2:1);
 CheckOwner();
 if(CommandText.StartsWith("SELECT UID FROM Characters"))return c.OwnerExists?(object)c.ExpectedOwner:null;
 if(CommandText.StartsWith("SELECT NovicePackClaimed")){if(!c.ClaimColumn)throw new Exception("missing column");return c.WorkClaim.HasValue?(object)c.WorkClaim.Value:DBNull.Value;}
 if(CommandText=="SELECT COUNT(*) FROM Items WHERE Owner=@owner AND ID=727026")return c.ExistingPack?1:c.WorkAttrs.Count(a=>a.Value[3]==727026);
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters")&&Parameters.Contains("@map"))return (!CommandText.Contains("NovicePackClaimed=1")||(!c.ClaimReadbackFail&&c.WorkClaim==1))&&!c.DestinationReadbackFail&&c.WorkPosition.SequenceEqual(new uint[]{U("@map"),U("@previous"),U("@x"),U("@y")})?1:0;
 if(CommandText.Contains("NovicePackClaimed=1")&&Parameters.Contains("@job"))return c.ClaimColumn&&c.WorkClaim==1&&c.Job==U("@job")&&c.Level==U("@level")?1:0; if(CommandText=="SELECT COUNT(*) FROM Items WHERE Owner=@owner AND ID BETWEEN 727026 AND 727050")return c.WorkAttrs.Count(a=>a.Value[3]>=727026&&a.Value[3]<=727050); if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters"))return !c.CurrencyReadbackFail&&c.WorkMoney==U("@money")&&c.WorkCp==U("@cp")?1:0; if(CommandText.StartsWith("SELECT COUNT(*) FROM Items")){
  if(c.ReadbackFail)return -1;
  if(CommandText.Contains("Free=1")&&(c.BoundReadbackFail||!c.WorkBound.Contains(U("@uid"))))return 0; if(CommandText.Contains("Free=0")&&c.WorkBound.Contains(U("@uid")))return 0; if(CommandText.Contains("Locked=0")&&c.Restricted.Contains(U("@uid")))return 0; if(Parameters.Contains("@rewardPlus")&&CommandText.Contains("Plus=@rewardPlus")){uint[] a;if(!c.WorkAttrs.TryGetValue(U("@uid"),out a)||a[0]!=U("@rewardPlus")||a[1]!=0||a[2]!=U("@rewardSocket")||a[3]!=U("@id")||a[4]!=0||a[5]!=0||a[6]!=U("@dura")||a[7]!=U("@maxDura"))return 0;}
  ushort p;bool exists=c.Work.TryGetValue(U("@uid"),out p);if(exists&&Parameters.Contains("@next")&&c.WorkPositions[U("@uid")]!=(Parameters.Contains("@position")?U("@position"):0))return 0;
  if(Parameters.Contains("@newPlus")){uint[] a;return !c.AttrReadbackFail&&exists&&p==U("@next")&&c.WorkAttrs.TryGetValue(U("@uid"),out a)&&a[0]==U("@newPlus")&&a[1]==U("@newProgress")&&a[2]==U("@newSocketProgress")&&a[3]==U("@newType")&&a[4]==U("@newGem1")&&a[5]==U("@newGem2")&&a[6]==U("@newDura")&&a[7]==U("@newMaxDura")&&a[3]==U("@id")?1:0;}return exists&&(!Parameters.Contains("@next")||p==U("@next"))?1:0;
 }
 throw new Exception("unexpected scalar");
}
public int ExecuteNonQuery(){
 c.Updates++;if(c.FailWriteAt==c.Updates)return 0;
 if(CommandText.StartsWith("UPDATE Characters SET Map=")){CheckOwner();if(CommandText.Contains("NovicePackClaimed=1")){if(c.ClaimConflict||!CommandText.Contains("AND NovicePackClaimed=0")||c.WorkClaim!=0)return 0;c.WorkClaim=1;}c.WorkPosition=new uint[]{U("@map"),U("@previous"),U("@x"),U("@y")};return 1;}
 if(CommandText.StartsWith("UPDATE Characters")){CheckOwner();if(c.WorkMoney!=U("@oldMoney")||c.WorkCp!=U("@oldCp"))return 0;c.WorkMoney=U("@money");c.WorkCp=U("@cp");return 1;} if(CommandText.StartsWith("INSERT INTO Items")){
  c.OwnerFilters &= U("@p1")==c.ExpectedOwner&&U("@p3")==0&&Transaction!=null&&CommandTimeout==5;
  if(c.Work.ContainsKey(U("@p0")))return 0;
  c.Work.Add(U("@p0"),(ushort)U("@p12"));c.WorkPositions.Add(U("@p0"),0);c.WorkAttrs.Add(U("@p0"),new[]{U("@p4"),U("@p6"),U("@p5"),U("@p2"),U("@p8"),U("@p9"),U("@p14"),U("@p15")});if(U("@p11")==1)c.WorkBound.Add(U("@p0"));return 1;
 }
 CheckOwner();c.OwnerFilters &= CommandText.Contains("WHERE Owner=@owner AND UID=@uid AND ID=@id AND Position="+(Parameters.Contains("@position")?"@position":"0")+" AND Amount=@expected");
 ushort p;if(!c.Work.TryGetValue(U("@uid"),out p)||p!=U("@expected")||c.WorkPositions[U("@uid")]!=(Parameters.Contains("@position")?U("@position"):0))return 0;
  if(CommandText.Contains("Free=1")&&!c.WorkBound.Contains(U("@uid")))return 0; if(CommandText.Contains("Free=0")&&c.WorkBound.Contains(U("@uid")))return 0; if(Parameters.Contains("@plus")){
  uint[] a;if(c.Restricted.Contains(U("@uid"))||!c.WorkAttrs.TryGetValue(U("@uid"),out a)||a[0]!=U("@plus")||a[1]!=U("@progress")||a[2]!=U("@socketProgress")||a[3]!=U("@id")||a[4]!=U("@soc1")||a[5]!=U("@soc2")||a[6]!=U("@dura")||a[7]!=U("@maxDura"))return 0;
 }
 if(CommandText.StartsWith("UPDATE Items SET Plus=")){c.WorkAttrs[U("@uid")]=new[]{U("@newPlus"),U("@newProgress"),U("@newSocketProgress"),U("@newType"),U("@newGem1"),U("@newGem2"),U("@newDura"),U("@newMaxDura")};return 1;}
 if(CommandText.StartsWith("DELETE")){c.WorkBound.Remove(U("@uid"));c.Work.Remove(U("@uid"));c.WorkAttrs.Remove(U("@uid"));c.WorkPositions.Remove(U("@uid"));}
 else c.Work[U("@uid")]=(ushort)U("@next");return 1;
}
public IDataReader ExecuteReader(){CheckOwner();var t=new DataTable();if(CommandText.StartsWith("SELECT Money,CP")){t.Columns.Add("Money",typeof(uint));t.Columns.Add("CP",typeof(uint));if(c.OwnerExists)t.Rows.Add(c.WorkMoney,c.WorkCp);return t.CreateDataReader();}t.Columns.Add("UID",typeof(uint));t.Columns.Add("Amount",typeof(ushort));foreach(var row in c.Work.Where(x=>c.WorkPositions[x.Key]==0))t.Rows.Add(row.Key,row.Value);return t.CreateDataReader();}
  public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}
  public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}

static class RecipeScript{
        internal static string NativeRecipeScriptHash(uint npc)
        {
            switch (npc)
            {
                case 1000:
                case 1002:
                case 1003: return "87C4434C6D280D99BF91019CA28150BBAC6D12B7AD66691962DC0B2FD5FB88D6";
                case 10021: return "29A990FB584406D1687263F6267085EC1123E3835893CBBEA8AE0AC0E95F5336";
                case 10050: return "FCA63744B262AADFA183B213BF5ECB6C0A91D80B447215D8D127BDFEA10CB7ED";
                case 10051: return "6E28FE346B9B6743F15867F86297B4BCEA30F1EAD7D62AD1BC7D11A6FE60F075";
                case 10052: return "018EF876B91066483BF5077DC010E63F7DD873660EB24947A431D3FDD456CC17";
                case 10053: return "57BEBE117DBF6CE6ED1662DA27D24315636B9D5D74430E02DDADD7BB98C70585";
                case 10056: return "0DA71337D32721F8D424DE294ABC137266AB37E9F0EB72C9732C0775414591F5";
                case 101607:
                case 101619:
                case 101621:
                case 101623:
                case 101625: return "8B0E0E0F59C5967FAC386E5D4F944D6BA4C8D830AF8186D2DAFD51C8DA1D3765";
                case 101611: return "7A2F7FE7B5F155B824DC898DEC108826C7D97D0CB9F9BA133B1FEFA1D8F1AA27";
                case 101613: return "A0195214FCB88D8BCAC2B04EFCCCCA2A9FCAACFFC91B50B9D35588FD7A94BE1A";
                case 101615: return "BC39D4B56D23C569B9E677C593A531995A2A19E6FAE6D52CE6CA73680C94BECF";
                case 101617: return "EDD1DEA18A254606A3E5468E6A599D0A11EF8C59246BC44EE427CB63786BD30B";
                case 102063:
                case 102105:
                case 102113: return "15F12BF593C20D69DC748F0060192DFA301106E638BC153AD09A49281FCB80E4";
                case 102091:
                case 102093:
                case 102097:
                case 102109: return "490EE05B4AFD4CAEE4BA5D870DC89A6D2F9B4E51556042EDCF59471C1F0D0BE3";
                case 42: return "6ADF65399772561AC5062015F7F4D23221C84BD2690F20C4CC6F6F6643ED9C68";
                case 43: return "7AC689E32460F61A88A7AD4C880C9178DC9FC7F1066801BDEF0D89DDDF6C32F1";
                case 1010: return "A10551B493AC00C00C030CD2230C621D1CB876AC05C09CB72D6FAF1A161AC79F";
                case 5322: return "0D9DAF97D8DA809C1A7AB98D0AEEC64525B893637FA0FF3D31E095155043887A";
                case 5600: return "443894F7297AE4555DADD3FDC18201CE08F357311A00E6AE6618B7A917D2239B";
                case 10010: return "8023F592FAAC65E0F2636C21E34134F3754ECEA8F21B5226BA474B5B040AF9F2";
                case 1339: return "1DA2B01BDC01C13E713FD69E16AB931DFE3914B96D38C146702E6294F691F367";
                case 1340: return "874313CD89621A6C5F2B9CC19B5B3E9AD087D1A777DFE713C71F97236872CC68";
                case 1341: return "3842E181B0829AB75AF1C1EE2691D11B25CD4D1CEEFF0831D951CDC563ED14FD";
                case 2065: return "223FCEF9CAC96357C7678ADCE6913DEEF3475611158897E542E0DA1725AFA1B9";
                case 2071: return "F77A8B2D25F4D8EAB9130851FF1C1D14CC26C5A331C69D89448453A3006CC1AC";
                case 5004: return "D1BEB6124A3E34A103F3ACD92BAB1A11DD5D8AF4A1F3214FAD0726B5FFD63BF0";
                default: return null;
            }
        }
        internal static bool NativeRecipeScriptMatches(uint npc, byte[] script)
        {
            var expected = NativeRecipeScriptHash(npc);
            if (expected == null || script == null || script.Length == 0 || script.Length > 65536) return false;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return String.Equals(expected, BitConverter.ToString(sha.ComputeHash(script)).Replace("-", ""), StringComparison.Ordinal);
        }

}
class Fixture{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static void Type(uint id,ushort dura=100,byte level=20,uint price=60){Kernel.Itemtypes[id]=new Structures.Itemtype{StackLimit=0,Price=price,Amount=dura,AmountLimit=dura,Requirements=new Structures.Itemtype.Requirement{Level=level}};}
 static Structures.ItemInfo I(uint type,byte plus=0,ushort amount=0,ushort pos=0){Type(type);return new Structures.ItemInfo(type){Plus=plus,Amount=amount,Location=pos};}
 static Player P(out FakeConnection f,uint npc,params Structures.ItemInfo[] items){
  f=new FakeConnection();var p=new Player{LastNPC=npc};p.Map.ID=p.Map.DynamicID=p.PreviousMap=1010;f.Position=new uint[]{1010,1010,50,60};p.Map.Npcs[npc]=new Npc{Map=p.Map};foreach(var i in items){
   if(i.Location==0)p.Inventory.Add(i.UniqueID,i);else p.Equipment.Slots.Add((ItemLocation)i.Location,i);
   if(i.Free)f.Bound.Add(i.UniqueID);f.Rows.Add(i.UniqueID,i.Amount);f.Positions.Add(i.UniqueID,i.Location);f.Attrs.Add(i.UniqueID,new uint[]{i.Plus,i.Composition,i.SocketProgress,i.StaticID,i.Gem1,i.Gem2,i.CurrentDura,i.MaximumDura});
  }
  MySql.Data.MySqlClient.MySqlConnection.Next=f;ServerDatabase.Context.ItemAdditions.Missing=false;Kernel.Allow=true;Kernel.ShutdownRequested=false;Kernel.DmapHandler.Maps.Clear();Kernel.CQMAP.Clear();foreach(int m in new[]{1010,1002,1352,1353,1354}){Kernel.DmapHandler.Maps[m]=new MapCell();Kernel.CQMAP[(uint)m]=new MapFlag();}return p;
 }
 static Structures.ItemInfo Pack(uint id=727026){return new Structures.ItemInfo(id){Free=true};}
 static Player Setup(out FakeConnection f,params Structures.ItemInfo[] items){var p=P(out f,0,items);f.Claim=1;return p;}
 static int Count(Player p,uint id,bool bound){return p.Inventory.Values.Where(i=>i.StaticID==id&&i.Free==bound).Sum(i=>Math.Max(1,(int)i.Amount));}
 static void Reject(Player p,FakeConnection f,uint uid,string label){var old=f.Money;var rows=f.Rows.Count;Check(!p.TryNativeNovicePackOpen(uid)&&f.Money==old&&f.Rows.Count==rows&&p.Inventory.ContainsKey(uid),label);}
 static string Bundle(Player p){return string.Join(",",p.Inventory.Values.GroupBy(i=>new {i.StaticID,i.Free,i.Plus,i.SocketProgress}).Select(g=>g.Key.StaticID+":"+g.Sum(i=>Math.Max(1,(int)i.Amount))+":"+(g.Key.Free?1:0)+":"+g.Key.Plus+":"+g.Key.SocketProgress).OrderBy(s=>s));}
 static string Expected(string text){return string.Join(",",text.Split(' ').Where(s=>s.Length>0).Select(s=>s.Count(c=>c==':')==2?s+":0:0":s).OrderBy(s=>s));}
 static void Stage(uint id,byte job,int max,uint silver,string expected){
  FakeConnection f;var pack=Pack(id);var p=Setup(out f,pack);p.Profession=f.Job=job;p.Level=f.Level=(byte)((id-727026)*5);
  string next=id==727050?"":" "+(id+1)+":1:1";
  Check(p.TryNativeNovicePackOpen(pack.UniqueID),"stage "+id+"/"+job);
  Check(Bundle(p)==Expected(expected+next),"exact bundle "+id+"/"+job+" actual "+Bundle(p));
  Check(f.Money==100+silver&&f.Cp==20&&f.Commits==1&&!f.Rows.ContainsKey(pack.UniqueID)&&f.Rows.Count==p.Inventory.Count,"settlement "+id);
  Check(!p.TryNativeNovicePackOpen(pack.UniqueID),"replay "+id);
  Check(Database.NovicePackOpening.For(1,id,job,(byte)((id-727026)*5),max)!=null,"original capacity "+id);
  Check(Database.NovicePackOpening.For(1,id,job,(byte)((id-727026)*5),max+1)==null,"capacity rejection "+id);
  Check(Database.NovicePackOpening.For(1,id,job,(byte)((id-727026)*5-1),1)==null,"level rejection "+id);
 }
 static void Main(){
  for(uint id=727026;id<=727050;id++)Type(id,1);
  foreach(uint id in new uint[]{1088001,1200000,300000,723700,721936,721939,721937,721938,722089,720946,1060020,1060022,1060024,120188,121188,1060021,130109,131109,133109,134109,135109,136109,410005})Type(id);
  foreach(uint id in new uint[]{1000030,1001030,1002000,1001040,1002010,721623,721624,723017}){Type(id,1);var t=Kernel.Itemtypes[id];t.StackLimit=id==723017?10u:5u;Kernel.Itemtypes[id]=t;}
  Stage(727032,20,21,0,"1088001:1:0 1000030:5:0 1001030:5:0 721624:2:1 721623:2:1");
  Stage(727034,20,21,0,"1200000:1:0 1002000:5:0 1001040:5:0 721624:1:1 721623:1:1");
  Stage(727035,20,26,0,"1002000:10:0 723017:1:1 721624:2:1");
  Stage(727035,130,26,0,"1001030:10:0 723017:1:1 721624:2:1");
  Stage(727036,20,36,0,"300000:1:0:0:16481280 721624:2:1");
  Stage(727037,20,35,20000,"1200000:1:1 1088001:1:1 721624:2:1");
  Stage(727038,20,23,0,"1002010:10:0 1060020:1:0 1060022:2:0 723017:1:1 721624:2:1");
  Stage(727038,100,23,0,"1001040:10:0 1060020:1:0 1060022:2:0 723017:1:1 721624:2:1");
  Stage(727039,20,35,0,"723700:1:1 1088001:1:1 721624:2:1");
  byte[] jobs={10,20,40,50,60,100,130,140};uint[] classPacks={721936,721939,721937,722089,720946,721938,721938,721938};uint[] armors={130109,131109,133109,135109,136109,134109,134109,134109};
  for(int i=0;i<jobs.Length;i++){Stage(727040,jobs[i],36,0,classPacks[i]+":1:1 721624:2:1");Stage(727050,jobs[i],39,0,armors[i]+":1:1:2:0");}
  Stage(727042,20,36,50000,"723017:1:1 721624:2:1");
  Stage(727043,20,33,0,"1060020:1:0 1060024:2:0 1088001:1:1 721624:2:1");
  Stage(727044,20,36,0,"723700:1:1 721624:2:1");
  Stage(727045,20,36,0,"120188:1:1 721624:2:1");
  Stage(727045,140,36,0,"121188:1:1 721624:2:1");
  Stage(727046,20,33,0,"1088001:5:1");
  Stage(727047,20,35,0,"1060020:1:0 1060021:2:0 723017:1:1");
  Stage(727049,20,37,0,"723700:1:1 1088001:1:1");
  FakeConnection db;var k=Pack(727050);var player=Setup(out db,k);ServerDatabase.Context.ItemAdditions.Missing=true;Reject(player,db,k.UniqueID,"missing armor addition");
  k=Pack(727050);player=Setup(out db,k);player.Profession=db.Job=30;Reject(player,db,k.UniqueID,"unknown armor class");
  k=Pack(727040);player=Setup(out db,k);player.Profession=db.Job=30;Reject(player,db,k.UniqueID,"unknown class pack");
  foreach(uint id in new uint[]{727037,727042}){uint cap=id==727037?999980000u:999950000u; k=Pack(id);player=Setup(out db,k);player.SetFixtureMoney(cap+1);db.Money=cap+1;Reject(player,db,k.UniqueID,"money cap "+id);k=Pack(id);player=Setup(out db,k);player.SetFixtureMoney(cap);db.Money=cap;Check(player.TryNativeNovicePackOpen(k.UniqueID)&&db.Money==1000000000,"exact money cap "+id);}
  k=Pack(727036);player=Setup(out db,k);db.FailWriteAt=2;Reject(player,db,k.UniqueID,"steed rollback");Check(db.Rollbacks==1&&player.Sends==0,"no publication");
  k=Pack(727050);player=Setup(out db,k);db.BoundReadbackFail=true;Reject(player,db,k.UniqueID,"armor readback rollback");
  k=Pack(727046);player=Setup(out db,k);db.FailCommit=true;Reject(player,db,k.UniqueID,"meteor bundle uncertain");Check(player.Quarantined&&player.Disconnected,"quarantine");
  foreach(uint id in new uint[]{727031,727033,727041,727048}){Check(Database.NovicePackOpening.For(1,id,20,120,1)==null,"D071 remains denied "+id);}
  Console.WriteLine("NOVICE_HIGHER_PASS "+n);
 }
}
