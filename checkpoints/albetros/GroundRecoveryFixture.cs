using System;
using System.Linq;
using System.Data;
using System.Data.SqlClient;
using System.Collections.Generic;
using Albetros.Core.Space;
namespace Albetros.Core { public class Unused {} }
namespace Albetros.Core.Enum { public enum Effect1 {Dead} }
namespace Albetros.Core.Util { public class ThreadSafeList<T>:List<T> {public new bool Remove(T t){return base.Remove(t);} } public interface IUniqueObject {uint UID{get;set;}} }
namespace Albetros.Core.Space {
 public struct Point{public int X,Y;public Point(int x,int y){X=x;Y=y;}}
 public struct Rectangle{Point p;int w,h;public Rectangle(Point p,int w,int h){this.p=p;this.w=w;this.h=h;}public bool AreaContains(Point q){return q.X>=p.X&&q.X<p.X+w&&q.Y>=p.Y&&q.Y<p.Y+h;}}
 public interface ILocatableObject{uint UID{get;set;}Point Location{get;set;}IMap Map{get;set;}}
 public interface IMap{
 uint ID{get;}uint DynamicID{get;} Albetros.Core.Util.ThreadSafeList<ILocatableObject> Objects{get;}
 IEnumerable<ILocatableObject> QueryArea(Rectangle a);IEnumerable<ILocatableObject> QueryScreen(ILocatableObject a);
 bool ValidLocation(Point p);bool ValidTranslation(Point a,Point b);bool Insert(ILocatableObject o);bool Remove(ILocatableObject o,bool local);
 bool Translate(ILocatableObject o,Point p);ILocatableObject Search(uint uid);T Search<T>(uint id) where T:ILocatableObject;
 }
}
namespace Albetros.Game.Packet {
 public static class SpawnNpc{public static object Create(Npc r){return r;}}
 public static class SpawnPlayerPacket{public static object Create(Monster r){return r;}}
 public static class SpawnSob{public static object Create(SOB r){return r;}}
 public static class GroundItem{public static object Create(Albetros.Game.GroundItem r,ushort t){return r;}}
}
namespace MySqlHandler{public static class Connections{public static object Argument="fixture";}}
namespace MySql.Data.MySqlClient {
 public class MySqlConnectionStringBuilder{public MySqlConnectionStringBuilder(string s){}public uint ConnectionTimeout;public string ConnectionString="fixture";}
 public class MySqlConnection:Albetros.Game.FakeConnection{public MySqlConnection(string s):base(Albetros.Game.Fixture.Store){}}
}
namespace Albetros.Game{
 public class Obj:ILocatableObject{public uint UID{get;set;}public Point Location{get;set;}public IMap Map{get;set;}}
 public class Npc:Obj{}
 public class SOB:Obj{}
 public class AI:Obj{public void SendMySpawn(Player p){}}
 public class Monster:Obj{public bool ContainsFlag1(Albetros.Core.Enum.Effect1 f){return false;}}
 public class Player:Obj{
 public bool UsesNative5987Game,FinishedLogin;public ushort X,Y;
 public void SendSpawn(Player p){}public void Send(object p){}public void AddtoScreenItemList(uint u,bool x){}public void AddToScreenAIList(uint u,bool x){}
 public void RemoveFromScreenEntityList(uint u){}public void RemoveFromScreenMobList(uint u){}public void RemoveFromScreenNpcList(uint u){}public void RemoveFromScreenSobList(uint u){}public void RemoveFromScreenItemList(uint u){}
 }
 public static class Structures{
 public struct Itemtype{public ushort StackLimit;}
 public class ItemInfo{
 public uint UniqueID,StaticID,Composition,SocketProgress;public ushort Location,Amount,CurrentDura,MaximumDura;
 public byte Plus,Bless,Enchant,Gem1,Gem2,Color;public bool Free,Locked,Suspicious;
 public Itemtype? ItemtypeData;
 public ItemInfo(){}public ItemInfo(uint uid,uint type){UniqueID=uid;StaticID=type;}
 public bool ChangeAddition(byte level){return level!=8;}
 }}
 public static class Kernel{
 public static bool ExclusiveItemWorldBoundaryHeld=true;
 public static Dictionary<uint,Map> Maps=new Dictionary<uint,Map>();public static Dictionary<uint,object> CQMAP=new Dictionary<uint,object>();
 public static Dictionary<uint,Structures.Itemtype> Itemtypes=new Dictionary<uint,Structures.Itemtype>();
 public static Dmaps DmapHandler=new Dmaps();public class Dmaps{public Dictionary<int,Dmap> Maps=new Dictionary<int,Dmap>();}
 public class Dmap{public bool Check(int x,int y){return x>=0&&y>=0&&x<1000&&y<1000;}}
 }
 public static class Calculations{public static class Movement{public static bool ItemCheck(IMap m,Point p){return m.ValidLocation(p)&&!m.Objects.OfType<GroundItem>().Any(g=>g.X==p.X&&g.Y==p.Y);}}}
 public static class Database{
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
            internal bool CanBePublished(long now) { return Valid && now >= Created && now < Expires; }
            internal bool CanExpire(long now) { return Valid && now >= Expires; }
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

        private static volatile bool groundRecoveryReady;
        internal static bool GroundRecoveryReady { get { return groundRecoveryReady; } }
        private const string GroundPlainItem = "Owner=0 AND Position=0 AND Free=0 AND Locked=0 AND Suspicious=0" +
            " AND RefineryType=0 AND RefineryLevel=0 AND RefineryEffects=0 AND RefineryExpires=0" +
            " AND NOT EXISTS (SELECT 1 FROM itemrefine f WHERE f.item_id=Items.UID)";
        private static bool GroundRecoverySchema(System.Data.IDbConnection connection)
        {
            if (connection.State != System.Data.ConnectionState.Open) connection.Open();
            using (var c = connection.CreateCommand())
            {
                c.CommandTimeout = 5;
                c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()" +
                    " AND LOWER(TABLE_NAME) IN ('items','grounditemescrow','itemrefine') AND ENGINE='InnoDB'";
                return Convert.ToInt64(c.ExecuteScalar()) == 3;
            }
        }

        internal static ItemMoveResult ExecuteGroundExpiry(System.Data.IDbConnection connection, GroundEscrow receipt, Func<long> clock)
        {
            if (connection == null || receipt == null || clock == null || !receipt.CanExpire(clock())) return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (!GroundRecoverySchema(connection)) return ItemMoveResult.Rejected;
                tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                using (var c = connection.CreateCommand())
                {
                    c.Transaction = tx;
                    c.CommandTimeout = 5;
                    BindGroundReceipt(c, receipt);
                    c.CommandText = "SELECT ItemUID FROM GroundItemEscrow WHERE " + GroundReceiptPredicate + " FOR UPDATE";
                    var uid = c.ExecuteScalar();
                    if (uid == null || uid == DBNull.Value || Convert.ToUInt32(uid) != receipt.Uid || !receipt.CanExpire(clock()))
                        throw new InvalidOperationException("Ground expiry receipt mismatch");
                    c.Parameters.Clear();
                    BindItemParameter(c, "@uid", receipt.Uid);
                    c.CommandText = "SELECT UID FROM Items WHERE UID=@uid AND " + GroundPlainItem + " FOR UPDATE";
                    uid = c.ExecuteScalar();
                    if (uid == null || uid == DBNull.Value || Convert.ToUInt32(uid) != receipt.Uid)
                        throw new InvalidOperationException("Ground expiry item mismatch or unsupported effect");
                    // Delete the FK child first, then the exact unowned parent; rollback restores both.
                    c.Parameters.Clear();
                    BindGroundReceipt(c, receipt);
                    c.CommandText = "DELETE FROM GroundItemEscrow WHERE " + GroundReceiptPredicate;
                    if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground expiry receipt write");
                    c.Parameters.Clear();
                    BindItemParameter(c, "@uid", receipt.Uid);
                    c.CommandText = "DELETE FROM Items WHERE UID=@uid AND " + GroundPlainItem;
                    if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground expiry item write");
                    c.CommandText = "SELECT COUNT(*) FROM Items WHERE UID=@uid";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Ground expiry item readback");
                    c.CommandText = "SELECT COUNT(*) FROM GroundItemEscrow WHERE ItemUID=@uid";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Ground expiry receipt readback");
                }
                if (!receipt.CanExpire(clock())) throw new InvalidOperationException("Ground expiry clock changed");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("GROUND_EXPIRY_FAIL " + error.GetType().Name);
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); } catch { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally { if (tx != null) try { tx.Dispose(); } catch { } }
        }

        // Keyset pages use the existing receipt UID, not a second durable index/queue.
        private sealed class GroundRecoveryRow
        {
            internal GroundEscrow Receipt;
            internal Structures.ItemInfo Item;
        }
        private static List<GroundRecoveryRow> ReadGroundPage(System.Data.IDbConnection connection, uint after, bool expiryOnly, long now)
        {
            var rows = new List<GroundRecoveryRow>();
            using (var c = connection.CreateCommand())
            {
                c.CommandTimeout = 5;
                c.CommandText = "SELECT e.ItemUID,e.SourceUID,e.MapID,e.X,e.Y,e.LootOwner,e.CreatedTicks,e.ExpiresTicks," +
                    "i.ID,i.Amount,i.Dura,i.MaxDura,i.Plus,i.Minus,i.Enchant,i.Soc1,i.Soc2,i.Color,i.Progress,i.SocketProgress " +
                    "FROM GroundItemEscrow e LEFT JOIN Items i ON i.UID=e.ItemUID AND i.Owner=0 AND i.Position=0" +
                    " AND i.Free=0 AND i.Locked=0 AND i.Suspicious=0 AND i.RefineryType=0 AND i.RefineryLevel=0" +
                    " AND i.RefineryEffects=0 AND i.RefineryExpires=0 AND NOT EXISTS (SELECT 1 FROM itemrefine f WHERE f.item_id=e.ItemUID)" +
                    " WHERE e.ItemUID>@after" + (expiryOnly ? " AND e.ExpiresTicks<=@now" : "") +
                    " ORDER BY e.ItemUID LIMIT " + (expiryOnly ? "1" : "128");
                BindItemParameter(c, "@after", after);
                if (expiryOnly) BindItemParameter(c, "@now", now);
                using (var r = c.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var e = new GroundEscrow(Convert.ToUInt32(r.GetValue(0)), Convert.ToUInt32(r.GetValue(1)),
                            Convert.ToUInt32(r.GetValue(2)), Convert.ToUInt16(r.GetValue(3)), Convert.ToUInt16(r.GetValue(4)),
                            Convert.ToUInt32(r.GetValue(5)), Convert.ToInt64(r.GetValue(6)), Convert.ToInt64(r.GetValue(7)));
                        var row = new GroundRecoveryRow { Receipt = e };
                        rows.Add(row);
                        if (expiryOnly || !e.CanBePublished(now) || r.IsDBNull(8)) continue;
                        row.Item = new Structures.ItemInfo {
                            UniqueID = e.Uid, StaticID = Convert.ToUInt32(r.GetValue(8)), Location = 0,
                            Amount = Convert.ToUInt16(r.GetValue(9)), CurrentDura = Convert.ToUInt16(r.GetValue(10)),
                            MaximumDura = Convert.ToUInt16(r.GetValue(11)), Plus = Convert.ToByte(r.GetValue(12)),
                            Bless = Convert.ToByte(r.GetValue(13)), Enchant = Convert.ToByte(r.GetValue(14)),
                            Gem1 = Convert.ToByte(r.GetValue(15)), Gem2 = Convert.ToByte(r.GetValue(16)),
                            Color = Convert.ToByte(r.GetValue(17)), Composition = Convert.ToUInt32(r.GetValue(18)),
                            SocketProgress = Convert.ToUInt32(r.GetValue(19)) };
                    }
                }
            }
            return rows;
        }

        private static MySql.Data.MySqlClient.MySqlConnection OpenGroundConnection()
        {
            var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder((string)MySqlHandler.Connections.Argument);
            cs.ConnectionTimeout = 5;
            return new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString);
        }

        // Only called before world threads/listener start; dynamic maps are not reconstructed.
        internal static void RecoverGroundEscrow()
        {
            groundRecoveryReady = false;
            try
            {
                using (var c = OpenGroundConnection())
                {
                    if (!GroundRecoverySchema(c)) { Console.WriteLine("GROUND_RECOVERY_SCHEMA_NOT_READY"); return; }
                    uint after = 0;
                    while (true)
                    {
                        var rows = ReadGroundPage(c, after, false, DateTime.UtcNow.Ticks);
                        if (rows.Count == 0) break;
                        foreach (var row in rows)
                        {
                            after = row.Receipt.Uid;
                            if (!row.Receipt.CanBePublished(DateTime.UtcNow.Ticks)) continue;
                            try
                            {
                                var item = row.Item;
                                Structures.Itemtype type;
                                if (item == null || item.Plus > 9 || !Kernel.Itemtypes.TryGetValue(item.StaticID, out type) ||
                                    item.CurrentDura > item.MaximumDura || item.Amount > type.StackLimit)
                                    throw new InvalidOperationException("Ground recovery item invalid");
                                item.ItemtypeData = type;
                                if (!item.ChangeAddition(item.Plus)) throw new InvalidOperationException("Ground recovery addition missing");
                                Map map;
                                uint id = row.Receipt.MapId;
                                if (!Kernel.Maps.TryGetValue(id, out map))
                                {
                                    if (id > int.MaxValue || !Kernel.CQMAP.ContainsKey(id) || !Kernel.DmapHandler.Maps.ContainsKey((int)id))
                                        throw new InvalidOperationException("Ground recovery map unavailable");
                                    map = new Map(id, id);
                                    if (!map.ValidLocation(new Albetros.Core.Space.Point(row.Receipt.X, row.Receipt.Y)))
                                        throw new InvalidOperationException("Ground recovery location invalid");
                                    Kernel.Maps.Add(id, map);
                                }
                                new GroundItem(item, row.Receipt.X, row.Receipt.Y, map, row.Receipt.LootOwner, row.Receipt);
                            }
                            catch (Exception error)
                            {
                                // Preserve the receipt for expiry/reconciliation, never duplicate or relocate it.
                                Console.WriteLine("GROUND_RECOVERY_RETAINED item={0} reason={1}", row.Receipt.Uid, error.GetType().Name);
                            }
                        }
                    }
                    groundRecoveryReady = true;
                }
            }
            catch (Exception error) { Console.WriteLine("GROUND_RECOVERY_FAIL " + error.GetType().Name); }
        }

        // Floor owner uses the existing world write boundary. One receipt per pass limits lock duration.
        internal static uint SettleNextExpiredGround(uint after)
        {
            if (!GroundRecoveryReady || !Kernel.ExclusiveItemWorldBoundaryHeld) return after;
            try
            {
                using (var c = OpenGroundConnection())
                {
                    if (!GroundRecoverySchema(c)) { groundRecoveryReady = false; return after; }
                    var rows = ReadGroundPage(c, after, true, DateTime.UtcNow.Ticks);
                    if (rows.Count == 0) return 0;
                    var e = rows[0].Receipt;
                    var result = ExecuteGroundExpiry(c, e, () => DateTime.UtcNow.Ticks);
                    if (result != ItemMoveResult.Committed)
                        Console.WriteLine("GROUND_EXPIRY_RETAINED item={0} result={1}", e.Uid, result);
                    return e.Uid;
                }
            }
            catch (Exception error) { Console.WriteLine("GROUND_EXPIRY_SCAN_FAIL " + error.GetType().Name); return after; }
        }

        private static void BindItemParameter(System.Data.IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

}
 public class FakeConnection:IDbConnection{
 public class Row{public uint Owner;public ushort Position;public bool Effect;public Structures.ItemInfo Item;public Row Clone(){return (Row)MemberwiseClone();}}
 public class Data{
 public Dictionary<uint,Row> Items=new Dictionary<uint,Row>();public Dictionary<uint,long[]> Receipts=new Dictionary<uint,long[]>();
 public bool Schema=true,FailCommit,FailRollback,FailReadback;public int FailWriteAt,Updates,Commits,Rollbacks;
 }
 public Data D;Dictionary<uint,Row> work;Dictionary<uint,long[]> receipts;
 public FakeConnection(Data d){D=d;}public string ConnectionString{get;set;}public int ConnectionTimeout{get{return 0;}}public string Database{get{return "fixture";}}public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;}public void Close(){State=ConnectionState.Closed;}public void Dispose(){Close();}public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Serializable);}
 public IDbTransaction BeginTransaction(IsolationLevel level){if(level!=IsolationLevel.Serializable)throw new Exception("isolation");work=D.Items.ToDictionary(x=>x.Key,x=>x.Value.Clone());receipts=D.Receipts.ToDictionary(x=>x.Key,x=>(long[])x.Value.Clone());return new Tx(this);}
 class Tx:IDbTransaction{
 FakeConnection c;public Tx(FakeConnection c){this.c=c;}public IDbConnection Connection{get{return c;}}public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
 public void Commit(){c.D.Commits++;if(c.D.FailCommit)throw new Exception("commit");c.D.Items=c.work;c.D.Receipts=c.receipts;}
 public void Rollback(){c.D.Rollbacks++;if(c.D.FailRollback)throw new Exception("rollback");c.work=null;c.receipts=null;}public void Dispose(){}
 }
 static bool Plain(Row r){return r!=null&&r.Owner==0&&r.Position==0&&!r.Effect&&!r.Item.Free&&!r.Item.Locked&&!r.Item.Suspicious;}
 class Cmd:IDbCommand{
 FakeConnection c;SqlCommand inner=new SqlCommand();public Cmd(FakeConnection c){this.c=c;}
 public string CommandText{get;set;}public int CommandTimeout{get;set;}public CommandType CommandType{get;set;}public IDbConnection Connection{get;set;}public IDbTransaction Transaction{get;set;}public UpdateRowSource UpdatedRowSource{get;set;}
 public IDataParameterCollection Parameters{get{return inner.Parameters;}}public IDbDataParameter CreateParameter(){return new SqlParameter();}
 long L(string k){return Convert.ToInt64(((IDataParameter)Parameters[k]).Value);}uint U(string k){return checked((uint)L(k));}
 void TxCheck(){if(Transaction==null||CommandTimeout!=5)throw new Exception("transaction missing");}
 long[] Receipt(){return new[]{"@source","@map","@x","@y","@loot","@created","@expires"}.Select(L).ToArray();}
 bool Match(){long[] a;return c.receipts.TryGetValue(U("@uid"),out a)&&a.SequenceEqual(Receipt());}
 public object ExecuteScalar(){
 if(CommandText.Contains("information_schema"))return c.D.Schema&&CommandText.Contains("itemrefine")?3:2;
 TxCheck();uint uid=U("@uid");
 if(CommandText.StartsWith("SELECT ItemUID FROM GroundItemEscrow"))return Match()?(object)uid:null;
 if(CommandText.StartsWith("SELECT UID FROM Items")){Row r;c.work.TryGetValue(uid,out r);if(!CommandText.Contains("itemrefine")||!CommandText.Contains("FOR UPDATE"))throw new Exception("predicate");return Plain(r)?(object)uid:null;}
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Items"))return c.D.FailReadback?-1:c.work.ContainsKey(uid)?1:0;
 if(CommandText.StartsWith("SELECT COUNT(*) FROM GroundItemEscrow"))return c.receipts.ContainsKey(uid)?1:0;
 throw new Exception(CommandText);
 }
 public int ExecuteNonQuery(){
 TxCheck();c.D.Updates++;if(c.D.FailWriteAt==c.D.Updates)return 0;uint uid=U("@uid");
 if(CommandText.StartsWith("DELETE FROM GroundItemEscrow")){if(!Match())return 0;c.receipts.Remove(uid);return 1;}
 if(CommandText.StartsWith("DELETE FROM Items")){Row r;c.work.TryGetValue(uid,out r);if(!Plain(r)||!CommandText.Contains("itemrefine")||c.receipts.ContainsKey(uid))return 0;c.work.Remove(uid);return 1;}
 throw new Exception(CommandText);
 }
 public IDataReader ExecuteReader(){
 if(!CommandText.StartsWith("SELECT e.ItemUID")||!CommandText.Contains("itemrefine")||CommandTimeout!=5)throw new Exception(CommandText);
 bool expiry=Parameters.Contains("@now");var t=new DataTable();for(int i=0;i<20;i++)t.Columns.Add("c"+i,typeof(object));
 foreach(var r in c.D.Receipts.Where(x=>x.Key>U("@after")&&(!expiry||x.Value[6]<=L("@now"))).OrderBy(x=>x.Key).Take(expiry?1:128)){
 object[] v=new object[20];v[0]=r.Key;for(int i=0;i<7;i++)v[i+1]=r.Value[i];Row it;
 if(c.D.Items.TryGetValue(r.Key,out it)&&Plain(it)){
 var a=it.Item;object[] fields={a.StaticID,a.Amount,a.CurrentDura,a.MaximumDura,a.Plus,a.Bless,a.Enchant,a.Gem1,a.Gem2,a.Color,a.Composition,a.SocketProgress};Array.Copy(fields,0,v,8,12);
 }
 t.Rows.Add(v);
 }
 return t.CreateDataReader();
 }
 public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
 }
 public static class Fixture{
 public static FakeConnection.Data Store;
 static int n;static long Now{get{return DateTime.UtcNow.Ticks;}}
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("PASS "+s);}
 static Database.GroundEscrow E(uint id,long start,uint map=1002,ushort x=50,ushort y=60){return new Database.GroundEscrow(id,9,map,x,y,10,start,start+TimeSpan.FromSeconds(50).Ticks);}
 static void Seed(FakeConnection.Data d,Database.GroundEscrow e,uint owner=0,bool effect=false,byte plus=3){
 d.Receipts.Add(e.Uid,new long[]{e.Source,e.MapId,e.X,e.Y,e.LootOwner,e.Created,e.Expires});d.Items.Add(e.Uid,new FakeConnection.Row{Owner=owner,Effect=effect,Item=new Structures.ItemInfo{UniqueID=e.Uid,StaticID=410009,Amount=0,CurrentDura=87,MaximumDura=100,Plus=plus,Gem1=13,Color=4}});
 }
 static FakeConnection.Data Make(Database.GroundEscrow e){var d=new FakeConnection.Data();Seed(d,e);return d;}
 static Database.ItemMoveResult Exp(FakeConnection.Data d,Database.GroundEscrow e,Func<long> clock=null){using(var c=new FakeConnection(d))return Database.ExecuteGroundExpiry(c,e,clock??(()=>Now));}
 static bool Retained(FakeConnection.Data d,Database.GroundEscrow e){return d.Items.ContainsKey(e.Uid)&&d.Receipts.ContainsKey(e.Uid);}
 static void Main(){
 var e=E(7,Now-TimeSpan.FromSeconds(60).Ticks);var active=E(8,Now-TimeSpan.FromSeconds(5).Ticks);
 Check(e.CanExpire(e.Expires)&&!e.CanExpire(e.Expires-1)&&!e.CanBePublished(e.Expires)&&active.CanBePublished(Now),"UTC expiry boundary");
 var d=Make(e);Check(Exp(d,e)==Database.ItemMoveResult.Committed&&!d.Items.ContainsKey(7)&&!d.Receipts.ContainsKey(7)&&d.Commits==1,"atomic FK child and unowned parent expiry");
 Check(Exp(d,e)==Database.ItemMoveResult.Rejected&&d.Commits==1,"expiry replay");
 d=Make(active);Check(Exp(d,active)==Database.ItemMoveResult.Rejected&&Retained(d,active)&&d.Updates==0,"unexpired not deleted");
 d=Make(e);Check(Exp(d,E(7,e.Created,1003))==Database.ItemMoveResult.Rejected&&Retained(d,e),"stale receipt");
 d=Make(e);d.Items[7].Owner=10;Check(Exp(d,e)==Database.ItemMoveResult.Rejected&&Retained(d,e),"claimed owner preserved");
 d=Make(e);d.Items[7].Effect=true;Check(Exp(d,e)==Database.ItemMoveResult.Rejected&&Retained(d,e),"refinery/artifact retained");
 d=Make(e);d.Items[7].Item.Locked=true;Check(Exp(d,e)==Database.ItemMoveResult.Rejected&&Retained(d,e),"restricted item retained");
 d=Make(e);d.Schema=false;Check(Exp(d,e)==Database.ItemMoveResult.Rejected&&Retained(d,e)&&d.Updates==0,"unqualified schema");
 d=Make(e);d.FailWriteAt=2;Check(Exp(d,e)==Database.ItemMoveResult.Rejected&&Retained(d,e)&&d.Rollbacks==1,"parent write rollback restores receipt");
 d=Make(e);d.FailReadback=true;Check(Exp(d,e)==Database.ItemMoveResult.Rejected&&Retained(d,e),"readback rollback");
 d=Make(e);d.FailCommit=true;Check(Exp(d,e)==Database.ItemMoveResult.Indeterminate&&Retained(d,e),"unknown expiry commit");
 d=Make(e);d.FailWriteAt=2;d.FailRollback=true;Check(Exp(d,e)==Database.ItemMoveResult.Indeterminate,"unknown rollback");
 d=Make(e);int calls=0;Check(Exp(d,e,()=>++calls<3?e.Expires:e.Expires-1)==Database.ItemMoveResult.Rejected&&Retained(d,e),"clock reversal before commit");
 Kernel.Itemtypes.Add(410009,new Structures.Itemtype{StackLimit=0});Kernel.DmapHandler.Maps.Add(1002,new Kernel.Dmap());
 var map=new Map(1002,1002);Kernel.Maps.Add(1002,map);map.Insert(new Npc{UID=100000,Location=new Point(40,40)});
 Store=new FakeConnection.Data();Seed(Store,active);Seed(Store,e);Seed(Store,E(9,active.Created,1002,51,60),effect:true);Seed(Store,E(10,active.Created,9999,52,60));Seed(Store,E(11,active.Created,1002,53,60),plus:8);
 Database.RecoverGroundEscrow();var objects=map.Objects.OfType<GroundItem>().ToArray();
 Check(Database.GroundRecoveryReady&&objects.Length==1&&objects[0].Information.UniqueID==8&&objects[0].Information.Plus==3&&objects[0].Information.Gem1==13&&objects[0].Information.CurrentDura==87&&objects[0].Information.ItemtypeData.HasValue,"startup rehydrates exact plain item on empty map");
 Check(objects[0].UID==100001&&object.ReferenceEquals(map.Search(100001),objects[0]),"map UID collision skipped");
 Check(Store.Items.Count==5&&Store.Receipts.Count==5,"startup retains expired and unsupported receipts");
 Database.RecoverGroundEscrow();Check(map.Objects.OfType<GroundItem>().Count()==1,"recovery cannot duplicate");
 Kernel.ExclusiveItemWorldBoundaryHeld=false;Check(Database.SettleNextExpiredGround(0)==0&&Retained(Store,e),"floor exclusive boundary");
 Kernel.ExclusiveItemWorldBoundaryHeld=true;Check(Database.SettleNextExpiredGround(0)==7&&!Retained(Store,e)&&Store.Items.ContainsKey(8),"floor settles expired persisted row absent from map");
 Check(Database.SettleNextExpiredGround(7)==0,"cursor wraps without expiring active items");
 Store.Schema=false;Database.RecoverGroundEscrow();Check(!Database.GroundRecoveryReady,"missing schema disables recovery admission");
 Console.WriteLine("GROUND_RECOVERY_PASS "+n);
 }
 }
}
