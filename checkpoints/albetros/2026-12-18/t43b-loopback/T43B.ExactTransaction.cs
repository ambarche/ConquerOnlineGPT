using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Collections;

static class Structures {
    internal sealed class ItemInfo {
        internal uint UniqueID, StaticID, SocketProgress, Composition;
        internal ushort Amount, Location, CurrentDura, MaximumDura;
        internal byte Plus, Gem1, Gem2, Bless, Enchant, Color;
        internal bool Free, Locked, Suspicious;
    }
}
static class Database {
    private static void BindItemParameter(System.Data.IDbCommand command,string name,object value) {
        var p=command.CreateParameter();p.ParameterName=name;p.Value=value;command.Parameters.Add(p);
    }
    private const int MaxInventoryWrites = 50;
            internal static bool IsItemEquipmentPosition(ushort position)
        {
            return (position >= 1 && position <= 12) ||
                (position >= 15 && position <= 18) ||
                (position >= 21 && position <= 32);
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

    internal enum ItemMoveResult { Rejected, Committed, Indeterminate }
    internal sealed class Opening { internal int Profession, Level; internal bool Matches(InventoryWrite[] w,int n){return false;} }
    internal sealed class CurrencyWrite { internal bool Valid;internal Opening PackOpening; }
    internal sealed class GroundEscrow { internal uint Uid;internal bool CanClaim(uint uid,long ticks){return false;} }
    internal sealed class PaidNpcService { internal uint GrantType; }
    static bool HasUniqueAccountUid(IDbCommand c){return false;}
    static bool ValidTokenTravel(PaidNpcService s,InventoryWrite[] w){return false;}
    static bool ValidNovicePackTravel(PaidNpcService s,InventoryWrite[] w){return false;}
    static void LockCurrencySnapshot(IDbCommand c,CurrencyWrite w){}
    static void LockNoviceAccount(IDbCommand c,uint owner,int mode){}
    static void LockNovicePackClaim(IDbCommand c){}
    static void BindInventoryInsert(IDbCommand c,uint owner,InventoryWrite w){c.CommandText="INSERT INTO Items (UID) VALUES (@uid)";}
    static void ClaimGroundReceipt(IDbCommand c,GroundEscrow g,uint owner,Structures.ItemInfo i){}
    static void WriteCurrencySnapshot(IDbCommand c,CurrencyWrite w){}
    static void WritePaidNpcService(IDbCommand c,uint owner,PaidNpcService s){}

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
                    bool novice = destination != null && destination.GrantType == 727026;
                    if (novice || opening != null)
                    {
                        c.CommandText="SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='accounts' AND ENGINE='InnoDB'";
                        if(Convert.ToInt64(c.ExecuteScalar())!=1 || !HasUniqueAccountUid(c))return ItemMoveResult.Rejected;
                    }
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    if(novice || opening!=null)LockNoviceAccount(c,owner,novice?0:1);
                    else BindItemParameter(c,"@owner",owner);
                    c.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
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


sealed class FakeParams : ArrayList,IDataParameterCollection {
 public object this[string n] {get {int i=IndexOf(n);return i<0?null:this[i];}set {int i=IndexOf(n);if(i<0)Add(value);else this[i]=value;}}
 public bool Contains(string n){return IndexOf(n)>=0;}
 public int IndexOf(string n){for(int i=0;i<Count;i++)if(((IDbDataParameter)this[i]).ParameterName==n)return i;return -1;}
 public void RemoveAt(string n){int i=IndexOf(n);if(i>=0)RemoveAt(i);}
}
sealed class FakeParam : IDbDataParameter {
 public DbType DbType {get;set;}
 public ParameterDirection Direction {get;set;}
 public bool IsNullable {get{return true;}}
 public string ParameterName {get;set;}
 public string SourceColumn {get;set;}
 public DataRowVersion SourceVersion {get;set;}
 public object Value {get;set;}
 public byte Precision {get;set;}
 public byte Scale {get;set;}
 public int Size {get;set;}
}
sealed class FakeDb : IDbConnection {
 public int Engine=2,Affected=1,Readback=1,Owner=700;
 public bool MissingOwner,RollbackThrows,CommitThrows;
 public int OpenCount,Begins,Rollbacks,Commits;
 public string ConnectionString {get;set;}
 public int ConnectionTimeout {get{return 0;}}
 public string Database {get{return "MEMORY_ONLY";}}
 public ConnectionState State {get;private set;}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Serializable);}
 public IDbTransaction BeginTransaction(IsolationLevel level){Begins++;return new FakeTx(this,level);}
 public void ChangeDatabase(string name){throw new InvalidOperationException("No database change");}
 public void Close(){State=ConnectionState.Closed;}
 public IDbCommand CreateCommand(){return new FakeCmd(this);}
 public void Open(){OpenCount++;State=ConnectionState.Open;}
 public void Dispose(){Close();}
}
sealed class FakeTx : IDbTransaction {
 readonly FakeDb db;
 public FakeTx(FakeDb c,IsolationLevel l){db=c;IsolationLevel=l;}
 public IDbConnection Connection {get{return db;}}
 public IsolationLevel IsolationLevel {get;private set;}
 public void Commit(){db.Commits++;if(db.CommitThrows)throw new InvalidOperationException("Simulated commit failure");}
 public void Rollback(){db.Rollbacks++;if(db.RollbackThrows)throw new InvalidOperationException("Simulated rollback failure");}
 public void Dispose(){}
}
sealed class FakeCmd : IDbCommand {
 readonly FakeDb db;
 public FakeCmd(FakeDb c){db=c;Parameters=new FakeParams();}
 public string CommandText {get;set;}
 public int CommandTimeout {get;set;}
 public CommandType CommandType {get;set;}
 public IDbConnection Connection {get{return db;}set{}}
 public IDataParameterCollection Parameters {get;private set;}
 public IDbTransaction Transaction {get;set;}
 public UpdateRowSource UpdatedRowSource {get;set;}
 public void Cancel(){}
 public IDbDataParameter CreateParameter(){return new FakeParam();}
 public int ExecuteNonQuery(){return db.Affected;}
 public IDataReader ExecuteReader(){return new DataTable().CreateDataReader();}
 public IDataReader ExecuteReader(CommandBehavior behavior){return ExecuteReader();}
 public object ExecuteScalar(){
  string sql=CommandText??"";
  if(sql.Contains("information_schema.TABLES"))return db.Engine;
  if(sql.Contains("SELECT UID FROM Characters"))return db.MissingOwner?null:(object)(uint)db.Owner;
  if(sql.Contains("SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid"))return db.Readback;
  return 0;
 }
 public void Prepare(){}
 public void Dispose(){}
}
static class T43B {
 static int passed,failed;
 static void Assert(string n,bool ok){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+n);}}
 static Database.InventoryWrite Insert(uint id){var i=new Structures.ItemInfo{UniqueID=id,StaticID=100001,Location=0,Amount=1};return new Database.InventoryWrite(i,0,1,true);}
 static Dictionary<uint,ushort> Empty(){return new Dictionary<uint,ushort>();}
 static Database.ItemMoveResult Run(FakeDb db,Dictionary<uint,ushort> snapshot,params Database.InventoryWrite[] writes){
    return Database.ExecuteInventoryTransaction(db,700,snapshot,writes,()=>true);
 }
 static int Main(){
  var a=Insert(100);
  Assert("null_connection",Database.ExecuteInventoryTransaction(null,700,Empty(),new[]{a},()=>true)==Database.ItemMoveResult.Rejected);
  var eng=new FakeDb{Engine=1};Assert("engine_guard",Run(eng,Empty(),a)==Database.ItemMoveResult.Rejected && eng.Begins==0);
  var owner=new FakeDb{MissingOwner=true};Assert("missing_owner_rollback",Run(owner,Empty(),a)==Database.ItemMoveResult.Rejected&&owner.Rollbacks==1&&owner.Commits==0);
  var snapshot=new FakeDb();Assert("missing_snapshot_rollback",Run(snapshot,null,a)==Database.ItemMoveResult.Rejected&&snapshot.Rollbacks==1);
  var duplicate=new FakeDb();Assert("duplicate_uid_rollback",Run(duplicate,Empty(),a,Insert(100))==Database.ItemMoveResult.Rejected&&duplicate.Rollbacks==1);
  var tooMany=new Database.InventoryWrite[41];for(int i=0;i<41;i++)tooMany[i]=Insert((uint)(i+100));
  var capacity=new FakeDb();Assert("capacity_rollback",Run(capacity,Empty(),tooMany)==Database.ItemMoveResult.Rejected&&capacity.Rollbacks==1);
  var conflict=new FakeDb{Affected=0};Assert("write_conflict_rollback",Run(conflict,Empty(),a)==Database.ItemMoveResult.Rejected&&conflict.Rollbacks==1);
  var rollbackFail=new FakeDb{MissingOwner=true,RollbackThrows=true};Assert("rollback_failure_indeterminate",Run(rollbackFail,Empty(),a)==Database.ItemMoveResult.Indeterminate&&rollbackFail.Rollbacks==1);
  var okay=new FakeDb();Assert("successful_fake_commit",Run(okay,Empty(),a)==Database.ItemMoveResult.Committed&&okay.Commits==1&&okay.Rollbacks==0);
  var commitFail=new FakeDb{CommitThrows=true};Assert("commit_failure_indeterminate",Run(commitFail,Empty(),a)==Database.ItemMoveResult.Indeterminate&&commitFail.Commits==1&&commitFail.Rollbacks==1);
  Console.WriteLine("T43B_ASSERTIONS="+passed+"/"+(passed+failed));
  Console.WriteLine("FAKE_CONNECTION_ONLY_NO_SQL_NETWORK");
  return failed==0?0:1;
 }
}
