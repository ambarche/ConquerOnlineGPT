using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Data.SqlClient;
namespace Albetros.Core {public static class Common{public const uint MAX_USERMONEY=1000000000;}}
static class Database{
 internal enum ItemMoveResult{Rejected,Committed,Indeterminate}
         private static void BindItemParameter(System.Data.IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }


         internal sealed class TradeSide
        {
            internal readonly uint Uid, Money, Cp, GiveMoney, GiveCp;
            internal readonly Dictionary<uint, ushort> Inventory;
            internal readonly uint[] GiveItems;
            internal TradeSide(uint uid, uint money, uint cp, uint giveMoney, uint giveCp,
                IDictionary<uint, ushort> inventory, uint[] giveItems)
            {
                Uid = uid; Money = money; Cp = cp; GiveMoney = giveMoney; GiveCp = giveCp;
                Inventory = new Dictionary<uint, ushort>(inventory);
                GiveItems = (uint[])giveItems.Clone();
            }
        }

        internal static bool TryTradeBalances(TradeSide a, TradeSide b, out uint am, out uint ac, out uint bm, out uint bc)
        {
            am = ac = bm = bc = 0;
            if (a == null || b == null || a.Uid == 0 || b.Uid == 0 || a.Uid == b.Uid ||
                a.GiveMoney > a.Money || b.GiveMoney > b.Money ||
                a.GiveCp > a.Cp || b.GiveCp > b.Cp) return false;
            ulong m1 = (ulong)a.Money - a.GiveMoney + b.GiveMoney;
            ulong m2 = (ulong)b.Money - b.GiveMoney + a.GiveMoney;
            ulong c1 = (ulong)a.Cp - a.GiveCp + b.GiveCp;
            ulong c2 = (ulong)b.Cp - b.GiveCp + a.GiveCp;
            // Historical Characters.Money/CP are signed INT; retain the game money cap.
            ulong cap = Math.Min((ulong)Albetros.Core.Common.MAX_USERMONEY, (ulong)int.MaxValue);
            if (a.Money > cap || b.Money > cap || a.Cp > int.MaxValue || b.Cp > int.MaxValue ||
                m1 > cap || m2 > cap || c1 > int.MaxValue || c2 > int.MaxValue) return false;
            am = (uint)m1; ac = (uint)c1; bm = (uint)m2; bc = (uint)c2;
            return true;
        }

        internal static bool ValidTradeItems(TradeSide a, TradeSide b)
        {
            if (a == null || b == null || a.Inventory.Count > 40 || b.Inventory.Count > 40 ||
                a.GiveItems.Length > 40 || b.GiveItems.Length > 40) return false;
            if (a.Inventory.Keys.Any(k => k == 0 || b.Inventory.ContainsKey(k)) ||
                b.Inventory.Keys.Any(k => k == 0)) return false;
            if (a.GiveItems.Distinct().Count() != a.GiveItems.Length ||
                b.GiveItems.Distinct().Count() != b.GiveItems.Length ||
                a.GiveItems.Any(k => !a.Inventory.ContainsKey(k)) ||
                b.GiveItems.Any(k => !b.Inventory.ContainsKey(k))) return false;
            return a.Inventory.Count - a.GiveItems.Length + b.GiveItems.Length <= 40 &&
                b.Inventory.Count - b.GiveItems.Length + a.GiveItems.Length <= 40;
        }

        private static void LockTradeSide(System.Data.IDbCommand c, TradeSide side)
        {
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", side.Uid);
            c.CommandText = "SELECT Money,CP FROM Characters WHERE UID=@owner FOR UPDATE";
            using (var r = c.ExecuteReader())
            {
                if (!r.Read() || Convert.ToUInt32(r.GetValue(0)) != side.Money ||
                    Convert.ToUInt32(r.GetValue(1)) != side.Cp || r.Read())
                    throw new InvalidOperationException("Trade balance snapshot mismatch");
            }
            c.CommandText = "SELECT UID,Amount,Free,Locked,Suspicious FROM Items WHERE Owner=@owner AND Position=0 ORDER BY UID FOR UPDATE";
            var rows = new Dictionary<uint, ushort>();
            var offered = new HashSet<uint>(side.GiveItems);
            using (var r = c.ExecuteReader())
            {
                while (r.Read())
                {
                    if (rows.Count >= 40) throw new InvalidOperationException("Trade capacity");
                    uint uid = Convert.ToUInt32(r.GetValue(0));
                    rows.Add(uid, Convert.ToUInt16(r.GetValue(1)));
                    if (offered.Contains(uid) &&
                        (Convert.ToInt32(r.GetValue(2)) != 0 || Convert.ToInt32(r.GetValue(3)) != 0 ||
                        Convert.ToInt32(r.GetValue(4)) != 0))
                        throw new InvalidOperationException("Trade item restricted");
                }
            }
            if (rows.Count != side.Inventory.Count ||
                rows.Any(r => !side.Inventory.ContainsKey(r.Key) || side.Inventory[r.Key] != r.Value))
                throw new InvalidOperationException("Trade inventory snapshot mismatch");
        }

        private static void WriteTradeSide(System.Data.IDbCommand c, TradeSide side, uint receiver, uint money, uint cp)
        {
            foreach (uint uid in side.GiveItems.OrderBy(x => x))
            {
                c.Parameters.Clear();
                BindItemParameter(c, "@owner", side.Uid);
                BindItemParameter(c, "@receiver", receiver);
                BindItemParameter(c, "@uid", uid);
                BindItemParameter(c, "@amount", side.Inventory[uid]);
                c.CommandText = "UPDATE Items SET Owner=@receiver WHERE Owner=@owner AND UID=@uid AND Position=0 AND Amount=@amount AND Free=0 AND Locked=0 AND Suspicious=0";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Trade item write conflict");
                c.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@receiver AND UID=@uid AND Position=0 AND Amount=@amount";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Trade item readback");
            }
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", side.Uid);
            BindItemParameter(c, "@oldMoney", side.Money);
            BindItemParameter(c, "@oldCp", side.Cp);
            BindItemParameter(c, "@money", money);
            BindItemParameter(c, "@cp", cp);
            if (money != side.Money || cp != side.Cp)
            {
                c.CommandText = "UPDATE Characters SET Money=@money,CP=@cp WHERE UID=@owner AND Money=@oldMoney AND CP=@oldCp";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Trade balance write conflict");
            }
            c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money=@money AND CP=@cp";
            if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Trade balance readback");
        }

        internal static ItemMoveResult ExecuteTradeSettlement(System.Data.IDbConnection connection,
            TradeSide a, TradeSide b, Func<bool> owns)
        {
            uint am, ac, bm, bc;
            if (connection == null || owns == null || !owns() ||
                !TryTradeBalances(a, b, out am, out ac, out bm, out bc) || !ValidTradeItems(a, b))
                return ItemMoveResult.Rejected;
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
                    var first = a.Uid < b.Uid ? a : b;
                    var second = a.Uid < b.Uid ? b : a;
                    LockTradeSide(c, first);
                    LockTradeSide(c, second);
                    if (!owns()) throw new InvalidOperationException("Trade owner changed");
                    if (first == a)
                    { WriteTradeSide(c, a, b.Uid, am, ac); WriteTradeSide(c, b, a.Uid, bm, bc); }
                    else
                    { WriteTradeSide(c, b, a.Uid, bm, bc); WriteTradeSide(c, a, b.Uid, am, ac); }
                }
                if (!owns()) throw new InvalidOperationException("Trade owner changed before commit");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("TRADE_SETTLEMENT_FAIL " + error.GetType().Name);
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("TRADE_SETTLEMENT_DISPOSE_FAIL " + error.GetType().Name); }
            }
        }



}
class FakeConnection:IDbConnection{
 public Dictionary<uint,uint> Owners=new Dictionary<uint,uint>{{11,1},{22,2}};
 public Dictionary<uint,ushort> Amounts=new Dictionary<uint,ushort>{{11,5},{22,7}};
 public Dictionary<uint,uint[]> Balances=new Dictionary<uint,uint[]>{{1,new uint[]{100,20}},{2,new uint[]{200,40}}};
 public Dictionary<uint,uint> WO;
 public Dictionary<uint,uint[]> WB;
 public HashSet<uint> Restricted=new HashSet<uint>();
 public List<uint> LockOrder=new List<uint>();
 public bool Engine=true,FailCommit,FailRollback,FailReadback;
 public int Updates,FailAt,Commits,Rollbacks,Opens;
 public bool Serial;
 public string ConnectionString{get;set;} public int ConnectionTimeout{get{return 0;}}
 public string Database{get{return "fixture";}}public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;Opens++;}public void Close(){State=ConnectionState.Closed;}
 public void Dispose(){Close();}public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Unspecified);}
 public IDbTransaction BeginTransaction(IsolationLevel i){Serial=i==IsolationLevel.Serializable;WO=new Dictionary<uint,uint>(Owners);WB=Balances.ToDictionary(x=>x.Key,x=>(uint[])x.Value.Clone());return new Tx(this);}
 class Tx:IDbTransaction{
  FakeConnection c;public Tx(FakeConnection x){c=x;}public IDbConnection Connection{get{return c;}}public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
  public void Commit(){c.Commits++;if(c.FailCommit)throw new Exception();c.Owners=c.WO;c.Balances=c.WB;}
  public void Rollback(){c.Rollbacks++;if(c.FailRollback)throw new Exception();c.WO=null;c.WB=null;}public void Dispose(){}
 }
 class Cmd:IDbCommand{
  FakeConnection c;SqlCommand inner=new SqlCommand();public Cmd(FakeConnection x){c=x;}
  public string CommandText{get;set;}public int CommandTimeout{get;set;}public CommandType CommandType{get;set;}public IDbConnection Connection{get;set;}public IDbTransaction Transaction{get;set;}public UpdateRowSource UpdatedRowSource{get;set;}
  public IDataParameterCollection Parameters{get{return inner.Parameters;}}public IDbDataParameter CreateParameter(){return new SqlParameter();}
  uint U(string s){return Convert.ToUInt32(((IDataParameter)Parameters[s]).Value);}
  void Bound(){if(Transaction==null||CommandTimeout!=5)throw new Exception("unbound");}
  public object ExecuteScalar(){
   if(CommandText.Contains("information_schema"))return c.Engine?2:1;Bound();if(c.FailReadback)return 0;
   if(CommandText.StartsWith("SELECT COUNT(*) FROM Items"))return c.WO[U("@uid")]==U("@receiver")&&c.Amounts[U("@uid")]==U("@amount")?1:0;
   if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters"))return c.WB[U("@owner")][0]==U("@money")&&c.WB[U("@owner")][1]==U("@cp")?1:0;
   throw new Exception("unexpected scalar");
  }
  public int ExecuteNonQuery(){
   Bound();c.Updates++;if(c.Updates==c.FailAt)return 0;
   if(CommandText=="UPDATE Items SET Owner=@receiver WHERE Owner=@owner AND UID=@uid AND Position=0 AND Amount=@amount AND Free=0 AND Locked=0 AND Suspicious=0"){
    uint uid=U("@uid");if(c.WO[uid]!=U("@owner")||c.Amounts[uid]!=U("@amount")||c.Restricted.Contains(uid))return 0;c.WO[uid]=U("@receiver");return 1;}
   if(CommandText=="UPDATE Characters SET Money=@money,CP=@cp WHERE UID=@owner AND Money=@oldMoney AND CP=@oldCp"){
    var b=c.WB[U("@owner")];if(b[0]!=U("@oldMoney")||b[1]!=U("@oldCp"))return 0;b[0]=U("@money");b[1]=U("@cp");return 1;}
   throw new Exception("unexpected update");
  }
  public IDataReader ExecuteReader(){
   Bound();uint owner=U("@owner");var t=new DataTable();
   if(CommandText.StartsWith("SELECT Money,CP")){c.LockOrder.Add(owner);t.Columns.Add("Money",typeof(uint));t.Columns.Add("CP",typeof(uint));if(c.WB.ContainsKey(owner))t.Rows.Add(c.WB[owner][0],c.WB[owner][1]);}
   else if(CommandText.StartsWith("SELECT UID,Amount,Free,Locked,Suspicious")){
    t.Columns.Add("UID",typeof(uint));t.Columns.Add("Amount",typeof(ushort));t.Columns.Add("Free",typeof(int));t.Columns.Add("Locked",typeof(int));t.Columns.Add("Suspicious",typeof(int));
    foreach(var i in c.WO.Where(x=>x.Value==owner))t.Rows.Add(i.Key,c.Amounts[i.Key],c.Restricted.Contains(i.Key)?1:0,0,0);
   }else throw new Exception("unexpected reader");return t.CreateDataReader();
  }
  public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}
  public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}
class Fixture{
 static int n;
 static void Check(bool ok,string s){if(!ok)throw new Exception(s);n++;}
 static Database.TradeSide A(uint money=100,uint cp=20,uint give=30,uint giveCp=4,uint[] items=null){return new Database.TradeSide(1,money,cp,give,giveCp,new Dictionary<uint,ushort>{{11,5}},items??new uint[]{11});}
 static Database.TradeSide B(uint money=200,uint cp=40,uint give=10,uint giveCp=7){return new Database.TradeSide(2,money,cp,give,giveCp,new Dictionary<uint,ushort>{{22,7}},new uint[]{22});}
 static Database.ItemMoveResult Run(FakeConnection f,Database.TradeSide a=null,Database.TradeSide b=null,Func<bool> owns=null){return Database.ExecuteTradeSettlement(f,a??A(),b??B(),owns??(()=>true));}
 static void Main(){
 var f=new FakeConnection();Check(Run(f)==Database.ItemMoveResult.Committed&&f.Owners[11]==2&&f.Owners[22]==1&&f.Balances[1][0]==80&&f.Balances[2][0]==220&&f.Balances[1][1]==23&&f.Balances[2][1]==37&&f.Serial&&f.Commits==1,"atomic exchange");
 f=new FakeConnection();Check(Run(f,B(),A())==Database.ItemMoveResult.Committed&&f.LockOrder.SequenceEqual(new uint[]{1,2}),"deterministic owner lock order");
 for(int i=1;i<=4;i++){f=new FakeConnection{FailAt=i};Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Owners[11]==1&&f.Owners[22]==2&&f.Balances[1][0]==100&&f.Balances[2][1]==40&&f.Rollbacks==1,"rollback step "+i);}
 f=new FakeConnection{FailCommit=true};Check(Run(f)==Database.ItemMoveResult.Indeterminate,"unknown commit");
 f=new FakeConnection{FailAt=1,FailRollback=true};Check(Run(f)==Database.ItemMoveResult.Indeterminate,"unknown rollback");
 f=new FakeConnection{FailReadback=true};Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Owners[11]==1,"readback");
 f=new FakeConnection{Engine=false};Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"engine");
 f=new FakeConnection();f.Balances[1][1]=21;Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"stale cp");
 f=new FakeConnection();f.Amounts[11]=6;Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"stale amount");
 f=new FakeConnection();f.Restricted.Add(22);Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"restricted item");
 f=new FakeConnection();f.Owners[11]=2;Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"foreign owner");
 f=new FakeConnection();Check(Run(f,A(give:101))==Database.ItemMoveResult.Rejected&&f.Opens==0,"insufficient money");
 f=new FakeConnection();Check(Run(f,A(giveCp:21))==Database.ItemMoveResult.Rejected&&f.Opens==0,"insufficient cp");
 f=new FakeConnection();Check(Run(f,A(items:new uint[]{11,11}))==Database.ItemMoveResult.Rejected&&f.Opens==0,"duplicate offer");
 f=new FakeConnection();Check(Run(f,A(items:new uint[]{22}))==Database.ItemMoveResult.Rejected&&f.Opens==0,"foreign offer");
 f=new FakeConnection();Check(Run(f,A(),A())==Database.ItemMoveResult.Rejected&&f.Opens==0,"self trade");
 f=new FakeConnection();Check(Run(f,A(money:1000000000,give:0))==Database.ItemMoveResult.Rejected&&f.Opens==0,"money cap");
 f=new FakeConnection();Check(Run(f,A(cp:int.MaxValue,giveCp:0))==Database.ItemMoveResult.Rejected&&f.Opens==0,"cp cap");
 f=new FakeConnection();Check(Run(f,owns:()=>false)==Database.ItemMoveResult.Rejected&&f.Opens==0,"stale session");
 f=new FakeConnection();int calls=0;Check(Run(f,owns:()=>++calls<3)==Database.ItemMoveResult.Rejected&&f.Owners[11]==1&&f.Rollbacks==1,"ownership lost before commit");
 var full=Enumerable.Range(100,40).ToDictionary(i=>(uint)i,i=>(ushort)1);var fullSide=new Database.TradeSide(1,100,20,0,0,full,new uint[0]);
 Check(!Database.ValidTradeItems(fullSide,B()),"full recipient");
 fullSide=new Database.TradeSide(1,100,20,0,0,full,new uint[]{100});Check(Database.ValidTradeItems(fullSide,B()),"full swap capacity");
 Console.WriteLine("ATOMIC_TRADE_SETTLEMENT_PASS "+n);
 }
}
