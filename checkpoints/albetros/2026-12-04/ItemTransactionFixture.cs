using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Collections.Generic;
class Database {
        internal enum ItemMoveResult { Rejected, Committed, Indeterminate }

        internal struct ItemPositionMove
        {
            internal readonly uint Uid;
            internal readonly ushort From, To;
            internal ItemPositionMove(uint uid, ushort from, ushort to)
            { Uid = uid; From = from; To = to; }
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
            if (rows == null || moves == null || moves.Length < 1 || moves.Length > 2 ||
                rows.Count > 488) return false;
            var final = new Dictionary<uint, ushort>(rows);
            var seen = new HashSet<uint>();
            foreach (var move in moves)
            {
                ushort old;
                if (move.Uid == 0 || !seen.Add(move.Uid) ||
                    !final.TryGetValue(move.Uid, out old) || old != move.From ||
                    move.From == move.To || !IsItemStoragePosition(move.From) ||
                    !IsItemStoragePosition(move.To) ||
                    (move.From != 0 && move.To != 0)) return false;
                final[move.Uid] = move.To;
            }
            if (moves.Length == 2 &&
                (!IsItemEquipmentPosition(moves[0].From == 0 ? moves[0].To : moves[0].From) ||
                 moves[0].From != moves[1].To || moves[0].To != moves[1].From)) return false;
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
                moves.Length < 1 || moves.Length > 2 || ownsSession == null || !ownsSession())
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
                        command.CommandText = "UPDATE Items SET Position=@to WHERE Owner=@owner AND UID=@uid AND Position=@from";
                        if (command.ExecuteNonQuery() != 1)
                            throw new InvalidOperationException("Item position write conflict");
                        command.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid AND Position=@to";
                        if (Convert.ToInt64(command.ExecuteScalar()) != 1L)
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



}
class Handler {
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
 public void Dispose(){Close();}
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
    ushort p;return !c.ReadbackFail&&c.Work.TryGetValue(U("@uid"),out p)&&p==U("@to")?1:0;
   }
   throw new Exception("unexpected scalar");
  }
  public int ExecuteNonQuery(){
   CheckOwner();c.OwnerFilters &= CommandText=="UPDATE Items SET Position=@to WHERE Owner=@owner AND UID=@uid AND Position=@from";
   c.Updates++;if(c.FailWriteAt==c.Updates)return 0;
   ushort p;if(!c.Work.TryGetValue(U("@uid"),out p)||p!=U("@from"))return 0;
   c.Work[U("@uid")]=(ushort)U("@to");return 1;
  }
  public IDataReader ExecuteReader(){CheckOwner();var t=new DataTable();t.Columns.Add("UID",typeof(uint));t.Columns.Add("Position",typeof(ushort));foreach(var row in c.Work)t.Rows.Add(row.Key,row.Value);return t.CreateDataReader();}
  public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}
  public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}
class Fixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Database.ItemPositionMove M(uint id,ushort from,ushort to){return new Database.ItemPositionMove(id,from,to);}
 static FakeConnection F(){var f=new FakeConnection();f.Rows[1]=0;f.Rows[2]=4;return f;}
 static Database.ItemMoveResult Run(FakeConnection f,params Database.ItemPositionMove[] m){return Database.ExecuteItemPositionTransaction(f,9,m,()=>true);}
 static void Main(){
  var f=F();var swap=new[]{M(1,0,4),M(2,4,0)};
  Check(Run(f,swap)==Database.ItemMoveResult.Committed&&f.Rows[1]==4&&f.Rows[2]==0&&f.Commits==1&&f.OwnerFilters&&f.Serializable,"atomic swap");
  f=F();Check(Run(f,M(1,0,5000))==Database.ItemMoveResult.Committed&&f.Rows[1]==5000,"deposit");
  Check(Run(f,M(1,5000,0))==Database.ItemMoveResult.Committed&&f.Rows[1]==0,"withdraw");
  f=F();Check(Run(f,M(99,0,5000))==Database.ItemMoveResult.Rejected&&f.Updates==0&&f.Rollbacks==1,"foreign/missing uid");
  f=F();Check(Run(f,M(1,4,0))==Database.ItemMoveResult.Rejected&&f.Updates==0,"wrong from");
  f=F();Check(Run(f,M(1,0,4))==Database.ItemMoveResult.Rejected&&f.Updates==0,"occupied slot");
  f=F();Check(Run(f,M(1,0,13))==Database.ItemMoveResult.Rejected,"invalid slot");
  f=F();Check(Run(f,M(1,0,5007))==Database.ItemMoveResult.Rejected,"unknown warehouse");
  f=F();Check(Run(f,M(1,0,0))==Database.ItemMoveResult.Rejected,"no-op");
  f=F();Check(Run(f,M(1,0,4),M(1,4,0))==Database.ItemMoveResult.Rejected,"duplicate UID");
  f=F();Check(Run(f,M(1,0,5000),M(2,4,0))==Database.ItemMoveResult.Rejected,"unrelated changes");
  f=F();for(uint i=3;i<=41;i++)f.Rows[i]=0;
  Check(Run(f,M(2,4,0))==Database.ItemMoveResult.Rejected,"inventory full");
  Check(Run(f,swap)==Database.ItemMoveResult.Committed,"full inventory swap");
  f=F();for(uint i=3;i<=62;i++)f.Rows[i]=5000;
  Check(Run(f,M(1,0,5000))==Database.ItemMoveResult.Rejected,"warehouse full");
  f=F();f.Engine=false;Check(Run(f,swap)==Database.ItemMoveResult.Rejected&&f.Updates==0,"engine reject");
  f=F();f.OwnerExists=false;Check(Run(f,swap)==Database.ItemMoveResult.Rejected&&f.Updates==0,"missing character");
  f=F();f.FailWriteAt=2;Check(Run(f,swap)==Database.ItemMoveResult.Rejected&&f.Rows[1]==0&&f.Rows[2]==4&&f.Rollbacks==1&&f.Commits==0,"second write rollback");
  f=F();f.ReadbackFail=true;Check(Run(f,swap)==Database.ItemMoveResult.Rejected&&f.Rows[1]==0&&f.Rollbacks==1,"readback rollback");
  f=F();f.FailCommit=true;Check(Run(f,swap)==Database.ItemMoveResult.Indeterminate&&f.Rollbacks==1,"uncertain commit");
  f=F();f.FailWriteAt=1;f.FailRollback=true;Check(Run(f,swap)==Database.ItemMoveResult.Indeterminate,"uncertain rollback");
  f=F();Check(Database.ExecuteItemPositionTransaction(f,9,swap,()=>false)==Database.ItemMoveResult.Rejected&&f.Opens==0,"stale before open");
  f=F();int checks=0;Check(Database.ExecuteItemPositionTransaction(f,9,swap,()=>++checks<3)==Database.ItemMoveResult.Rejected&&f.Rows[1]==0&&f.Rollbacks==1,"ownership lost before commit");
  uint price;
  Check(Handler.TryShopCost(100,2,38,out price)&&price==200,"valid buy");
  Check(!Handler.TryShopCost(100,0,0,out price),"zero amount");
  Check(!Handler.TryShopCost(100,2,39,out price),"full inventory");
  Check(!Handler.TryShopCost(uint.MaxValue,2,0,out price),"price overflow");
  Check(!Handler.TryShopCost(1,uint.MaxValue,0,out price),"count overflow");
  Check(!Handler.TryShopCost(1,1,-1,out price),"bad count");
  Check(Handler.TryShopCost(uint.MaxValue,1,0,out price)&&price==uint.MaxValue,"max price");
  Check(Handler.TryShopSale(0,uint.MaxValue,uint.MaxValue,65535,65535,out price)&&price==uint.MaxValue/3,"sale multiplication wide");
  Check(!Handler.TryShopSale(999,1000,9,1,1,out price),"balance cap");
  Check(Handler.TryShopSale(100,1000,300,5,10,out price)&&price==50,"sale scaled");
  Check(Handler.TryShopSale(100,1000,300,0,0,out price)&&price==0,"broken item");
  Check(!Handler.TryShopSale(100,1000,300,1,0,out price),"invalid durability");
  Console.WriteLine("ITEM_TRANSACTION_FIXTURE_PASS "+n);
 }
}
