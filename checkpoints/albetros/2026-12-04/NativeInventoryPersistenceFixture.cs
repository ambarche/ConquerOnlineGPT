using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Collections.Generic;
static class Structures {
 public struct Itemtype{public ushort StackLimit;}
 public class ItemInfo{
 public uint UniqueID,StaticID,SocketProgress,Composition;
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


         internal sealed class InventoryWrite
        {
            internal readonly Structures.ItemInfo Item;
            internal readonly ushort Expected;
            internal readonly ushort? Next;
            internal readonly bool Insert;
            internal InventoryWrite(Structures.ItemInfo item, ushort expected, ushort? next, bool insert = false)
            { Item = item; Expected = expected; Next = next; Insert = insert; }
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
                    if (write.Expected != 0 || !write.Next.HasValue || rows.ContainsKey(write.Item.UniqueID)) return false;
                    count++;
                }
                else
                {
                    if (!rows.TryGetValue(write.Item.UniqueID, out amount) || amount != write.Expected ||
                        write.Item.Amount != write.Expected) return false;
                    if (!write.Next.HasValue) count--;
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
            uint owner, IDictionary<uint, ushort> expectedRows, InventoryWrite[] writes, Func<bool> owns)
        {
            if (connection == null || owner == 0 || writes == null || writes.Length == 0 ||
                writes.Length > 41 || owns == null || !owns()) return ItemMoveResult.Rejected;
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
                            const string where = " WHERE Owner=@owner AND UID=@uid AND ID=@id AND Position=0 AND Amount=@expected";
                            if (w.Next.HasValue)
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
                        }
                        if (Convert.ToInt64(c.ExecuteScalar()) != (w.Next.HasValue ? 1 : 0))
                            throw new InvalidOperationException("Inventory readback conflict");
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
  public MySqlConnection(string s){Rows=Next.Rows;Engine=Next.Engine;OwnerExists=Next.OwnerExists;FailCommit=Next.FailCommit;FailRollback=Next.FailRollback;FailWriteAt=Next.FailWriteAt;ReadbackFail=Next.ReadbackFail;}
  public override void Dispose(){Next.Rows=Rows;Next.Updates=Updates;Next.Commits=Commits;Next.Rollbacks=Rollbacks;Next.OwnerFilters=OwnerFilters;base.Dispose();}
 }
}
static class Kernel{public static bool ShutdownRequested;}
enum ItemAction {Remove}
class ItemPacket {public ItemAction Action;public uint Id;}
static class ItemInfoPacket{public static object Create(Structures.ItemInfo item,ushort mode){return item;}}
class Player{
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
         private bool CommitNativeInventoryWrites(Func<Database.InventoryWrite[]> plan)
        {
            lock (persistenceGate)
            {
                Func<bool> owns = () => UsesNative5987Game && FinishedLogin &&
                    OwnsSession() && CanAcceptSessionInput() && !Kernel.ShutdownRequested;
                if (!owns()) return false;
                var writes = plan();
                if (writes == null || writes.Length == 0) return false;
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
                        result = Database.ExecuteInventoryTransaction(c, UID, rows, writes, owns);
                }
                catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                if (result == Database.ItemMoveResult.Rejected) return false;
                if (result == Database.ItemMoveResult.Committed)
                {
                    try
                    {
                        if (!owns() || Inventory.Count != rows.Count ||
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
                                current.Location != 0)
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
                                if (w.Insert) Inventory.Add(w.Item.UniqueID, w.Item);
                            }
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
                foreach (var w in writes)
                {
                    if (!w.Next.HasValue)
                        Send(new ItemPacket { Action = ItemAction.Remove, Id = w.Item.UniqueID });
                    else Send(ItemInfoPacket.Create(w.Item, (ushort)(w.Insert ? 1 : 3)));
                }
                return true;
            }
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
 public Dictionary<uint,ushort> Work;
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
 public IDbTransaction BeginTransaction(IsolationLevel level){Serializable=level==IsolationLevel.Serializable;Work=new Dictionary<uint,ushort>(Rows);return new Tx(this);}
 class Tx:IDbTransaction{
  FakeConnection c;public Tx(FakeConnection c){this.c=c;}
  public IDbConnection Connection{get{return c;}} public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
  public void Commit(){c.Commits++;if(c.FailCommit)throw new Exception("fixture commit");c.Rows=new Dictionary<uint,ushort>(c.Work);}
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
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Items")){
  if(c.ReadbackFail)return -1;
  ushort p;bool exists=c.Work.TryGetValue(U("@uid"),out p);
  return exists&&(!Parameters.Contains("@next")||p==U("@next"))?1:0;
 }
 throw new Exception("unexpected scalar");
}
public int ExecuteNonQuery(){
 c.Updates++;if(c.FailWriteAt==c.Updates)return 0;
 if(CommandText.StartsWith("INSERT INTO Items")){
  c.OwnerFilters &= U("@p1")==c.ExpectedOwner&&U("@p3")==0&&Transaction!=null&&CommandTimeout==5;
  if(c.Work.ContainsKey(U("@p0")))return 0;
  c.Work.Add(U("@p0"),(ushort)U("@p12"));return 1;
 }
 CheckOwner();c.OwnerFilters &= CommandText.Contains("WHERE Owner=@owner AND UID=@uid AND ID=@id AND Position=0 AND Amount=@expected");
 ushort p;if(!c.Work.TryGetValue(U("@uid"),out p)||p!=U("@expected"))return 0;
 if(CommandText.StartsWith("DELETE"))c.Work.Remove(U("@uid"));
 else c.Work[U("@uid")]=(ushort)U("@next");return 1;
}
public IDataReader ExecuteReader(){CheckOwner();var t=new DataTable();t.Columns.Add("UID",typeof(uint));t.Columns.Add("Amount",typeof(ushort));foreach(var row in c.Work)t.Rows.Add(row.Key,row.Value);return t.CreateDataReader();}
  public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}
  public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}

class Fixture{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Structures.ItemInfo I(uint id,ushort amt,ushort limit=10){return new Structures.ItemInfo{UniqueID=id,StaticID=100,Amount=amt,ItemtypeData=new Structures.Itemtype{StackLimit=limit}};}
 static Database.InventoryWrite W(uint id,ushort old,ushort? next,bool insert=false){return new Database.InventoryWrite(I(id,old),old,next,insert);}
 static FakeConnection F(){var f=new FakeConnection();f.Rows[1]=4;f.Rows[2]=7;return f;}
 static Database.ItemMoveResult Run(FakeConnection f,params Database.InventoryWrite[] w){return Database.ExecuteInventoryTransaction(f,9,new Dictionary<uint,ushort>(f.Rows),w,()=>true);}
 static Player P(FakeConnection f){var p=new Player();foreach(var row in f.Rows)p.Inventory.Add(row.Key,I(row.Key,row.Value));MySql.Data.MySqlClient.MySqlConnection.Next=f;return p;}
 static void Main(){
  var f=F();Check(Run(f,W(1,4,2),W(2,7,null),W(3,0,5,true))==Database.ItemMoveResult.Committed&&f.Rows.Count==2&&f.Rows[1]==2&&f.Rows[3]==5&&f.OwnerFilters&&f.Serializable,"mixed commit");
  f=F();Check(Run(f,W(1,3,2))==Database.ItemMoveResult.Rejected&&f.Updates==0,"stale amount");
  f=F();Check(Run(f,W(99,4,null))==Database.ItemMoveResult.Rejected&&f.Updates==0,"foreign uid");
  f=F();Check(Run(f,W(1,4,2),W(1,4,null))==Database.ItemMoveResult.Rejected,"duplicate UID");
  f=F();Check(Run(f,W(1,4,4))==Database.ItemMoveResult.Rejected,"no-op");
  f=F();Check(Run(f,W(1,4,0))==Database.ItemMoveResult.Rejected,"zero update");
  f=F();Check(Run(f,W(1,0,1,true))==Database.ItemMoveResult.Rejected,"duplicate insert");
  f=F();f.Engine=false;Check(Run(f,W(1,4,2))==Database.ItemMoveResult.Rejected&&f.Updates==0,"engine");
  f=F();f.OwnerExists=false;Check(Run(f,W(1,4,2))==Database.ItemMoveResult.Rejected&&f.Updates==0,"owner");
  f=F();Check(Database.ExecuteInventoryTransaction(f,9,new Dictionary<uint,ushort>{{1,4}},new[]{W(1,4,2)},()=>true)==Database.ItemMoveResult.Rejected&&f.Updates==0,"snapshot mismatch");
  f=F();f.FailWriteAt=2;Check(Run(f,W(1,4,2),W(2,7,null))==Database.ItemMoveResult.Rejected&&f.Rows[1]==4&&f.Rows[2]==7&&f.Rollbacks==1,"rollback");
  f=F();f.ReadbackFail=true;Check(Run(f,W(1,4,2))==Database.ItemMoveResult.Rejected&&f.Rows[1]==4,"readback");
  f=F();f.FailCommit=true;Check(Run(f,W(1,4,2))==Database.ItemMoveResult.Indeterminate,"commit uncertainty");
  f=F();f.FailWriteAt=1;f.FailRollback=true;Check(Run(f,W(1,4,2))==Database.ItemMoveResult.Indeterminate,"rollback uncertainty");
  f=F();Check(Database.ExecuteInventoryTransaction(f,9,f.Rows,new[]{W(1,4,2)},()=>false)==Database.ItemMoveResult.Rejected&&f.Opens==0,"stale owner");
  f=F();int calls=0;Check(Database.ExecuteInventoryTransaction(f,9,f.Rows,new[]{W(1,4,2)},()=>++calls<3)==Database.ItemMoveResult.Rejected&&f.Rows[1]==4,"ownership before commit");
  f=F();for(uint j=3;j<=40;j++)f.Rows[j]=1;Check(Run(f,W(41,0,1,true))==Database.ItemMoveResult.Rejected,"full inventory");
  Check(Run(f,W(1,4,null),W(41,0,1,true))==Database.ItemMoveResult.Committed&&f.Rows.Count==40,"atomic replacement");
  f=F();var p=P(f);Check(p.Remove(100,2)&&p.Inventory[1].Amount==2&&p.Sends==1,"partial quantity");
  Check(p.Remove(100,5)&&!p.Inventory.ContainsKey(1)&&p.Inventory[2].Amount==4,"multi stack removal");
  Check(!p.Remove(100,5)&&p.Inventory[2].Amount==4,"insufficient");
  Check(!p.Remove(100,0),"zero removal");
  Check(!p.Remove(100,1,I(2,4)),"foreign object");
  Check(p.Add(I(3,3))&&p.Inventory[2].Amount==7&&!p.Inventory.ContainsKey(3),"merged stack");
  Check(p.Add(I(4,5))&&p.Inventory[2].Amount==10&&p.Inventory[4].Amount==2,"merge plus insert");
  Check(p.InsertNativeInventoryItem(I(5,1))&&p.Inventory[5].Amount==1,"GM insert separate");
  f=F();p=P(f);f.FailWriteAt=2;Check(!p.Remove(100,5)&&p.Inventory[1].Amount==4&&p.Inventory[2].Amount==7&&p.Sends==0,"no memory on rollback");
  f=F();p=P(f);f.FailCommit=true;Check(!p.Remove(100,1)&&p.Quarantined&&p.Inventory[1].Amount==4&&p.Sends==0,"quarantine");
  Check(!p.Add(I(3,1)),"no retry");
  f=F();p=P(f);p.Owner=false;Check(!p.Add(I(3,1))&&p.Sends==0,"stale player");
  Console.WriteLine("NATIVE_INVENTORY_PERSISTENCE_PASS "+n);
 }
}
