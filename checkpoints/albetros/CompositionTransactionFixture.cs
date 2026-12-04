using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Collections.Generic;
static class Structures {
 public struct Itemtype{public uint StackLimit,Price;}
 public class ItemInfo{
 public uint UniqueID,StaticID,SocketProgress,Composition,LockedTime; public ushort RebornEffect; public ItemInfo(){} public ItemInfo(uint type){UniqueID=++Kernel.Next;StaticID=type;ItemtypeData=Kernel.Itemtypes[type];Amount=(ushort)Math.Min(1u,ItemtypeData.Value.StackLimit);Color=3;CurrentDura=MaximumDura=100;}
 public ushort Amount,Location,CurrentDura,MaximumDura;
 public byte Plus,Bless,Gem1,Gem2,Enchant,Color;
 public bool Free,Locked,Suspicious;
 public Itemtype? ItemtypeData;
 }
}
static class Database {
 internal enum ItemMoveResult {Rejected,Committed,Indeterminate}
         private static void BindItemParameter(System.Data.IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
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


        // Attribute change travels with its target and consumed materials in InventoryWrite.
        internal sealed class CompositionChange
        {
            internal readonly byte OldPlus, Plus;
            internal readonly uint OldProgress, OldSocketProgress, Progress, SocketProgress;
            internal CompositionChange(Structures.ItemInfo item, byte plus, uint progress, uint socketProgress)
            {
                OldPlus = item.Plus; OldProgress = item.Composition; OldSocketProgress = item.SocketProgress;
                Plus = plus; Progress = progress; SocketProgress = socketProgress;
            }
            internal bool Matches(Structures.ItemInfo item)
            {
                return item.Plus == OldPlus && item.Composition == OldProgress &&
                    item.SocketProgress == OldSocketProgress;
            }
            internal bool Valid(Structures.ItemInfo item)
            {
                return Matches(item) && Plus >= OldPlus && Plus <= 9 &&
                    (Plus != OldPlus || Progress != OldProgress || SocketProgress != OldSocketProgress);
            }
        }

        internal sealed class InventoryWrite
        {
            internal readonly Structures.ItemInfo Item;
            internal readonly ushort Expected;
            internal readonly ushort? Next;
            internal readonly bool Insert;
            internal readonly CompositionChange Composition;
            internal InventoryWrite(Structures.ItemInfo item, ushort expected, ushort? next, bool insert = false,
                CompositionChange composition = null)
            { Item = item; Expected = expected; Next = next; Insert = insert; Composition = composition; }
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
                        write.Composition != null) return false;
                    count++;
                }
                else
                {
                    if (!rows.TryGetValue(write.Item.UniqueID, out amount) || amount != write.Expected ||
                        write.Item.Amount != write.Expected) return false;
                    if (write.Composition != null)
                    {
                        if (write.Next != write.Expected || !write.Composition.Valid(write.Item)) return false;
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
            CurrencyWrite currency = null)
        {
            if (connection == null || owner == 0 || writes == null || writes.Length == 0 ||
                writes.Length > 41 || owns == null || !owns() || (currency != null && !currency.Valid))
                return ItemMoveResult.Rejected;
            writes = (InventoryWrite[])writes.Clone();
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
                    bool compareAttributes = currency != null || writes.Any(w => w.Composition != null);
                    foreach (var w in writes.OrderBy(w => w.Item.UniqueID))
                    {
                        c.Parameters.Clear();
                        if (w.Insert) BindInventoryInsert(c, owner, w);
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
                            if (w.Composition != null)
                            {
                                BindItemParameter(c, "@newPlus", w.Composition.Plus);
                                BindItemParameter(c, "@newProgress", w.Composition.Progress);
                                BindItemParameter(c, "@newSocketProgress", w.Composition.SocketProgress);
                                c.CommandText = "UPDATE Items SET Plus=@newPlus,Progress=@newProgress,SocketProgress=@newSocketProgress" + where;
                            }
                            else if (w.Next.HasValue)
                            {
                                BindItemParameter(c, "@next", w.Next.Value);
                                c.CommandText = "UPDATE Items SET Amount=@next" + where;
                            }
                            else c.CommandText = "DELETE FROM Items" + where;
                        }
                        if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Inventory write conflict");
                        c.Parameters.Clear();
                        BindItemParameter(c, "@owner", owner);
                        BindItemParameter(c, "@uid", w.Item.UniqueID);
                        c.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid";
                        if (w.Next.HasValue)
                        {
                            BindItemParameter(c, "@id", w.Item.StaticID);
                            BindItemParameter(c, "@next", w.Next.Value);
                            c.CommandText += " AND ID=@id AND Position=0 AND Amount=@next";
                            if (w.Composition != null)
                            {
                                BindItemParameter(c, "@newPlus", w.Composition.Plus);
                                BindItemParameter(c, "@newProgress", w.Composition.Progress);
                                BindItemParameter(c, "@newSocketProgress", w.Composition.SocketProgress);
                                c.CommandText += " AND Plus=@newPlus AND Progress=@newProgress AND SocketProgress=@newSocketProgress";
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
namespace MySqlHandler{static class Connections{public static object Argument="fixture";}}
namespace MySql.Data.MySqlClient{
 class MySqlConnectionStringBuilder{public MySqlConnectionStringBuilder(string s){} public uint ConnectionTimeout;public string ConnectionString="fixture";}
 class MySqlConnection:FakeConnection{
  public static FakeConnection Next;
  public MySqlConnection(string s){Rows=Next.Rows;Attrs=Next.Attrs;AttrReadbackFail=Next.AttrReadbackFail;Money=Next.Money;Cp=Next.Cp;CurrencyReadbackFail=Next.CurrencyReadbackFail;Engine=Next.Engine;OwnerExists=Next.OwnerExists;FailCommit=Next.FailCommit;FailRollback=Next.FailRollback;FailWriteAt=Next.FailWriteAt;ReadbackFail=Next.ReadbackFail;}
  public override void Dispose(){Next.Rows=Rows;Next.Attrs=Attrs;Next.Money=Money;Next.Cp=Cp;Next.Updates=Updates;Next.Commits=Commits;Next.Rollbacks=Rollbacks;Next.OwnerFilters=OwnerFilters;base.Dispose();}
 }
}
static class Kernel{public static bool ShutdownRequested; public static uint Next=100; public static Dictionary<uint,Structures.Itemtype> Itemtypes=new Dictionary<uint,Structures.Itemtype>{{100,new Structures.Itemtype{StackLimit=10,Price=30}},{200,new Structures.Itemtype{StackLimit=0,Price=30}}};} static class Common{public const int MAX_USERMONEY=1000000000;} namespace Albetros.Core{static class Common{public const int MAX_USERMONEY=1000000000;}} enum UpdateType{Money,CP} static class Packet{public static class UpdatePacket{public static object Create(uint id,UpdateType t,uint v){return v;}}}
enum ItemAction {Remove}
class ItemPacket {public ItemAction Action;public uint Id;}
static class ItemInfoPacket{public static object Create(Structures.ItemInfo item,ushort mode){return item;}}
static class Handler{
        internal static bool TryPlanNativeComposition(Structures.ItemInfo main, Structures.ItemInfo minor,
            byte mode, out Database.CompositionChange change)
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
            change = new Database.CompositionChange(main, plus, (uint)progress, socket);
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
enum ItemLocation{None,Garment,Head,Necklace,Armor,Ring,Boots,Fan,Tower,Steed,WeaponR,WeaponL,Bottle,AccessoryL} static class Calculations{public static class Items{        public static ushort TypeOfItem(uint item)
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
class Player{ public bool Alive=true,nativeCurrencyLoaded=true; uint _money=100,_cp=20; public uint Money{get{return _money;}} public uint CP{get{return _cp;}}
 readonly object persistenceGate=new object();
 public bool UsesNative5987Game=true,FinishedLogin=true,Owner=true;
 public uint UID=9;
 int itemPositionUncertain;
 public Dictionary<uint,Structures.ItemInfo> Inventory=new Dictionary<uint,Structures.ItemInfo>();
 public int Sends;
 bool OwnsSession(){return Owner;}
 bool CanAcceptSessionInput(){return itemPositionUncertain==0;}
 public bool Quarantined{get{return itemPositionUncertain!=0;}}
 public void Send(object p){Sends++;}
 public bool Add(Structures.ItemInfo i){return AddNativeInventoryItem(i);}
 public bool Remove(uint type,int count,Structures.ItemInfo exact=null){return RemoveNativeInventoryItems(type,count,exact);}
                         private bool CommitNativeInventoryWrites(Func<Database.InventoryWrite[]> plan, Func<Database.CurrencyWrite> currencyPlan = null)
        {
            lock (persistenceGate)
            {
                Func<bool> owns = () => UsesNative5987Game && FinishedLogin &&
                    OwnsSession() && CanAcceptSessionInput() && !Kernel.ShutdownRequested;
                if (!owns()) return false;
                var writes = plan();
                if (writes == null || writes.Length == 0) return false;
                var currency = currencyPlan == null ? null : currencyPlan();
                if (currencyPlan != null && (!nativeCurrencyLoaded || currency == null || !currency.Valid ||
                    currency.OldMoney != _money || currency.OldCp != _cp)) return false;
                var rows = Inventory.Values.ToDictionary(i => i.UniqueID, i => i.Amount);
                if (!Database.ValidInventoryWrites(rows, writes)) return false;
                foreach (var w in writes)
                {
                    Structures.ItemInfo current;
                    if (!w.Insert && (!Inventory.TryGetValue(w.Item.UniqueID, out current) ||
                        !object.ReferenceEquals(current, w.Item))) return false;
                }
                Database.ItemMoveResult result;
                try
                {
                    var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder((string)MySqlHandler.Connections.Argument);
                    cs.ConnectionTimeout = 5;
                    using (var c = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                        result = Database.ExecuteInventoryTransaction(c, UID, rows, writes, owns, currency);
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
                            else if (!Inventory.TryGetValue(w.Item.UniqueID, out current) ||
                                !object.ReferenceEquals(current, w.Item) || current.Amount != w.Expected ||
                                current.Location != 0 || (w.Composition != null && !w.Composition.Matches(current)))
                                throw new InvalidOperationException("Inventory changed before publication");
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
                                if (w.Composition != null)
                                {
                                    w.Item.Plus = w.Composition.Plus;
                                    w.Item.Composition = w.Composition.Progress;
                                    w.Item.SocketProgress = w.Composition.SocketProgress;
                                }
                                if (w.Insert) Inventory.Add(w.Item.UniqueID, w.Item);
                            }
                        }
                        if (currency != null)
                        {
                            _money = currency.Money;
                            _cp = currency.Cp;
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
                return true;
            }
        }

        // Only equivalent stackable items may share a purchased stack.
        private static bool SameNativeShopStack(Structures.ItemInfo a, Structures.ItemInfo b)
        {
            return a.StaticID == b.StaticID && a.Location == 0 && a.Amount > 0 &&
                !a.Free && !a.Locked && !a.Suspicious && a.LockedTime == 0 &&
                a.Plus == b.Plus && a.Bless == b.Bless && a.Enchant == b.Enchant &&
                a.Gem1 == b.Gem1 && a.Gem2 == b.Gem2 && a.Color == b.Color &&
                a.SocketProgress == b.SocketProgress && a.Composition == b.Composition &&
                a.CurrentDura == b.CurrentDura && a.MaximumDura == b.MaximumDura &&
                a.RebornEffect == b.RebornEffect;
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
                Database.CompositionChange change;
                if (!Handler.TryPlanNativeComposition(main, minor, mode, out change)) return null;
                return new[] {
                    new Database.InventoryWrite(main, main.Amount, main.Amount, false, change),
                    new Database.InventoryWrite(minor, minor.Amount,
                        minor.Amount > 1 ? (ushort?)(minor.Amount - 1) : null)
                };
            });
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
 public Dictionary<uint,ushort> Rows=new Dictionary<uint,ushort>();
 public Dictionary<uint,ushort> Work; public Dictionary<uint,uint[]> Attrs=new Dictionary<uint,uint[]>(), WorkAttrs; public bool AttrReadbackFail; public uint Money=100,Cp=20,WorkMoney,WorkCp; public bool CurrencyReadbackFail;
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
 public IDbTransaction BeginTransaction(IsolationLevel level){Serializable=level==IsolationLevel.Serializable;Work=new Dictionary<uint,ushort>(Rows);WorkAttrs=Attrs.ToDictionary(x=>x.Key,x=>(uint[])x.Value.Clone());WorkMoney=Money;WorkCp=Cp;return new Tx(this);}
 class Tx:IDbTransaction{
  FakeConnection c;public Tx(FakeConnection c){this.c=c;}
  public IDbConnection Connection{get{return c;}} public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
  public void Commit(){c.Commits++;if(c.FailCommit)throw new Exception("fixture commit");c.Rows=new Dictionary<uint,ushort>(c.Work);c.Attrs=c.WorkAttrs;c.Money=c.WorkMoney;c.Cp=c.WorkCp;}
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
 if(CommandText.Contains("information_schema"))return c.Engine?2:1;
 CheckOwner();
 if(CommandText.StartsWith("SELECT UID FROM Characters"))return c.OwnerExists?(object)c.ExpectedOwner:null;
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters"))return !c.CurrencyReadbackFail&&c.WorkMoney==U("@money")&&c.WorkCp==U("@cp")?1:0; if(CommandText.StartsWith("SELECT COUNT(*) FROM Items")){
  if(c.ReadbackFail)return -1;
  ushort p;bool exists=c.Work.TryGetValue(U("@uid"),out p);
  if(Parameters.Contains("@newPlus")){uint[] a;return !c.AttrReadbackFail&&exists&&p==U("@next")&&c.WorkAttrs.TryGetValue(U("@uid"),out a)&&a[0]==U("@newPlus")&&a[1]==U("@newProgress")&&a[2]==U("@newSocketProgress")?1:0;}return exists&&(!Parameters.Contains("@next")||p==U("@next"))?1:0;
 }
 throw new Exception("unexpected scalar");
}
public int ExecuteNonQuery(){
 c.Updates++;if(c.FailWriteAt==c.Updates)return 0;
 if(CommandText.StartsWith("UPDATE Characters")){CheckOwner();if(c.WorkMoney!=U("@oldMoney")||c.WorkCp!=U("@oldCp"))return 0;c.WorkMoney=U("@money");c.WorkCp=U("@cp");return 1;} if(CommandText.StartsWith("INSERT INTO Items")){
  c.OwnerFilters &= U("@p1")==c.ExpectedOwner&&U("@p3")==0&&Transaction!=null&&CommandTimeout==5;
  if(c.Work.ContainsKey(U("@p0")))return 0;
  c.Work.Add(U("@p0"),(ushort)U("@p12"));return 1;
 }
 CheckOwner();c.OwnerFilters &= CommandText.Contains("WHERE Owner=@owner AND UID=@uid AND ID=@id AND Position=0 AND Amount=@expected");
 ushort p;if(!c.Work.TryGetValue(U("@uid"),out p)||p!=U("@expected"))return 0;
  if(Parameters.Contains("@plus")){
  uint[] a;if(!c.WorkAttrs.TryGetValue(U("@uid"),out a)||a[0]!=U("@plus")||a[1]!=U("@progress")||a[2]!=U("@socketProgress"))return 0;
 }
 if(CommandText.StartsWith("UPDATE Items SET Plus=")){c.WorkAttrs[U("@uid")]=new[]{U("@newPlus"),U("@newProgress"),U("@newSocketProgress")};return 1;}
 if(CommandText.StartsWith("DELETE")){c.Work.Remove(U("@uid"));c.WorkAttrs.Remove(U("@uid"));}
 else c.Work[U("@uid")]=(ushort)U("@next");return 1;
}
public IDataReader ExecuteReader(){CheckOwner();var t=new DataTable();if(CommandText.StartsWith("SELECT Money,CP")){t.Columns.Add("Money",typeof(uint));t.Columns.Add("CP",typeof(uint));if(c.OwnerExists)t.Rows.Add(c.WorkMoney,c.WorkCp);return t.CreateDataReader();}t.Columns.Add("UID",typeof(uint));t.Columns.Add("Amount",typeof(ushort));foreach(var row in c.Work)t.Rows.Add(row.Key,row.Value);return t.CreateDataReader();}
  public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}
  public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}

class Fixture{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Structures.ItemInfo I(uint type,byte plus,uint progress=0,ushort amount=0,uint socket=0){
  Kernel.Itemtypes[type]=new Structures.Itemtype{StackLimit=0,Price=30};return new Structures.ItemInfo(type){Plus=plus,Composition=progress,Amount=amount,SocketProgress=socket};
 }
 static Player P(out FakeConnection f,Structures.ItemInfo a,Structures.ItemInfo b){f=new FakeConnection();var p=new Player();foreach(var i in new[]{a,b}){p.Inventory.Add(i.UniqueID,i);f.Rows.Add(i.UniqueID,i.Amount);f.Attrs.Add(i.UniqueID,new uint[]{i.Plus,i.Composition,i.SocketProgress});}MySql.Data.MySqlClient.MySqlConnection.Next=f;return p;}
 static void Main(){
 FakeConnection f;var a=I(410003,0,10);var b=I(410013,1);var p=P(out f,a,b);
 Check(p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&a.Plus==1&&a.Composition==0&&!p.Inventory.ContainsKey(b.UniqueID)&&f.Attrs[a.UniqueID][0]==1&&!f.Rows.ContainsKey(b.UniqueID)&&f.Commits==1&&p.Sends==2,"atomic composition level and consume");
 a=I(410003,0);b=I(730001,1,0,3);p=P(out f,a,b);
 Check(p.TryNativeComposition(a.UniqueID,b.UniqueID,2)&&a.Composition==10&&b.Amount==2&&f.Rows[b.UniqueID]==2&&f.Attrs[a.UniqueID][1]==10,"stone stack consumption");
 a=I(410003,8,58319);b=I(410013,9);p=P(out f,a,b);
 Check(p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&a.Plus==9&&a.Composition==87479,"active cap");
 a=I(410003,9);b=I(410013,1);p=P(out f,a,b);Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&f.Updates==0,"cap rejection");
 a=I(410003,1);b=I(420003,1);p=P(out f,a,b);Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&f.Updates==0,"different weapon type");
 Check(!p.TryNativeComposition(a.UniqueID,a.UniqueID,0)&&f.Updates==0,"same UID");
 a=I(410003,1);b=I(730002,1);p=P(out f,a,b);Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&f.Updates==0,"stone mismatch");
 a=I(410003,1,uint.MaxValue);b=I(410013,1);p=P(out f,a,b);Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&f.Updates==0,"progress overflow");
 a=I(410003,0);b=I(410013,1);b.Locked=true;p=P(out f,a,b);Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&f.Updates==0,"locked material");
 b.Locked=false;a.Free=true;Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&f.Updates==0,"bound target");
 a=I(300000,0,0,0,0x646464);b=I(300000,1,0,0,0xC8C8C8);p=P(out f,a,b);
 Check(p.TryNativeComposition(a.UniqueID,b.UniqueID,3)&&a.SocketProgress==0x6E6E6E&&f.Attrs[a.UniqueID][2]==0x6E6E6E,"steed RGB");
 a=I(410003,0);b=I(410013,1);p=P(out f,a,b);Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,3)&&!p.TryNativeComposition(a.UniqueID,b.UniqueID,99),"mode rejection");
 a=I(410003,0);b=I(410013,1);p=P(out f,a,b);f.Attrs[b.UniqueID][0]=2;Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&a.Composition==0&&p.Inventory.ContainsKey(b.UniqueID)&&f.Attrs[a.UniqueID][1]==0&&f.Rollbacks==1&&p.Sends==0,"stale material rollback");
 a=I(410003,0);b=I(410013,1);p=P(out f,a,b);f.FailWriteAt=2;Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&a.Composition==0&&f.Attrs[a.UniqueID][1]==0&&f.Rows.ContainsKey(b.UniqueID)&&p.Sends==0,"second write rollback");
 a=I(410003,0);b=I(410013,1);p=P(out f,a,b);f.AttrReadbackFail=true;Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&a.Composition==0&&f.Rows.ContainsKey(b.UniqueID)&&p.Sends==0,"attribute readback rollback");
 a=I(410003,0);b=I(410013,1);p=P(out f,a,b);f.FailCommit=true;Check(!p.TryNativeComposition(a.UniqueID,b.UniqueID,0)&&p.Quarantined&&a.Composition==0&&p.Inventory.ContainsKey(b.UniqueID)&&p.Sends==0,"commit uncertainty");
 Console.WriteLine("NATIVE_COMPOSITION_TRANSACTION_PASS "+n);
 }
}
