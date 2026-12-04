using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Data.SqlClient;
using Albetros.Core;
namespace Albetros.Core{static class Common{public const int MAX_USERMONEY=1000000000;}}
static class Database{
 internal enum ItemMoveResult{Rejected,Committed,Indeterminate}
 public static int Queued;
 public static void ModifyCharacter(object v,string c,uint uid){Queued++;}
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
                    c.CommandText = "SELECT Money,CP FROM Characters WHERE UID=@owner FOR UPDATE";
                    using (var r = c.ExecuteReader())
                    {
                        if (!r.Read() || Convert.ToUInt32(r.GetValue(0)) != oldMoney ||
                            Convert.ToUInt32(r.GetValue(1)) != oldCp || r.Read())
                            throw new InvalidOperationException("Currency snapshot mismatch");
                    }
                    if (!owns()) throw new InvalidOperationException("Currency owner changed");
                    BindItemParameter(c, "@oldMoney", oldMoney);
                    BindItemParameter(c, "@oldCp", oldCp);
                    BindItemParameter(c, "@money", money);
                    BindItemParameter(c, "@cp", cp);
                    if (money != oldMoney || cp != oldCp)
                    {
                        c.CommandText = "UPDATE Characters SET Money=@money,CP=@cp WHERE UID=@owner AND Money=@oldMoney AND CP=@oldCp";
                        if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Currency write conflict");
                    }
                    c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money=@money AND CP=@cp";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Currency readback mismatch");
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



}
namespace MySqlHandler{static class Connections{public static object Argument="fixture";}}
namespace MySql.Data.MySqlClient{
 class MySqlConnectionStringBuilder{public MySqlConnectionStringBuilder(string s){}public uint ConnectionTimeout;public string ConnectionString="fixture";}
 class MySqlConnection:FakeConnection{
 public static FakeConnection Next;
 public MySqlConnection(string s){Balances=Next.Balances;Engine=Next.Engine;FailCommit=Next.FailCommit;FailRollback=Next.FailRollback;FailAt=Next.FailAt;FailReadback=Next.FailReadback;}
 public override void Dispose(){Next.Balances=Balances;Next.Updates=Updates;Next.Commits=Commits;Next.Rollbacks=Rollbacks;Next.Opens+=Opens;base.Dispose();}
 }
}
static class Kernel{public static bool ShutdownRequested;}
enum UpdateType{Money,CP}
static class Packet{public static class UpdatePacket{public static uint Create(uint uid,UpdateType t,uint v){return v;}}}
class Player{
 public uint UID=1;
 public bool UsesNative5987Game=true,FinishedLogin,Owner;
 readonly object persistenceGate=new object();
 private uint _money,_cp;
 private int itemPositionUncertain;
 public bool Uncertain{get{return itemPositionUncertain!=0;}}
 bool OwnsSession(){return Owner;}
 bool CanAcceptSessionInput(){return !Uncertain;}
 public int Sends;
 public void Send(uint p){Sends++;}
         private bool nativeCurrencyLoaded;

        internal void LoadNativeCurrency(uint money, uint cp)
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || FinishedLogin || OwnsSession() || nativeCurrencyLoaded ||
                    !Database.ValidNativeCurrency(money, cp))
                    throw new InvalidOperationException("Invalid native currency load");
                _money = money;
                _cp = cp;
                nativeCurrencyLoaded = true;
            }
        }

        // persistenceGate protects calculation, commit and publication.
        private Database.ItemMoveResult CommitNativeCurrency(uint money, uint cp)
        {
            Func<bool> owns = () => UsesNative5987Game && nativeCurrencyLoaded && FinishedLogin &&
                OwnsSession() && CanAcceptSessionInput() && !Kernel.ShutdownRequested;
            if (!owns() || !Database.ValidNativeCurrency(money, cp)) return Database.ItemMoveResult.Rejected;
            uint oldMoney = _money, oldCp = _cp;
            Database.ItemMoveResult result;
            try
            {
                var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder((string)MySqlHandler.Connections.Argument);
                cs.ConnectionTimeout = 5;
                using (var c = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                    result = Database.ExecuteCurrencyTransaction(c, UID, oldMoney, oldCp, money, cp, owns);
            }
            catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
            if (result == Database.ItemMoveResult.Committed)
            {
                if (!owns() || _money != oldMoney || _cp != oldCp)
                    result = Database.ItemMoveResult.Indeterminate;
                else
                {
                    _money = money;
                    _cp = cp;
                }
            }
            if (result == Database.ItemMoveResult.Indeterminate)
            {
                System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                Console.WriteLine("NATIVE_CURRENCY_RECONCILIATION_REQUIRED");
                return result;
            }
            if (result == Database.ItemMoveResult.Committed)
            {
                if (oldMoney != money) Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, money));
                if (oldCp != cp) Send(Packet.UpdatePacket.Create(UID, UpdateType.CP, cp));
            }
            return result;
        }

        internal bool TryCreditNativeCurrency(uint money, uint cp)
        {
            lock (persistenceGate)
            {
                ulong nextMoney = (ulong)_money + money;
                ulong nextCp = (ulong)_cp + cp;
                if (nextMoney > (uint)Common.MAX_USERMONEY || nextCp > int.MaxValue) return false;
                return CommitNativeCurrency((uint)nextMoney, (uint)nextCp) == Database.ItemMoveResult.Committed;
            }
        }


        public uint Money
        {
            get { return _money; }
            set
            {
                if (UsesNative5987Game)
                {
                    lock (persistenceGate)
                        if (CommitNativeCurrency(value, _cp) != Database.ItemMoveResult.Committed)
                            throw new InvalidOperationException("Native Silver mutation not committed");
                    return;
                }
                if (value < 0)
                    value = 0;
                value = Math.Min(Common.MAX_USERMONEY, value);
                _money = value;
                Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, _money));
                //Database.ModifyCharacter(value, "Money", UID);
            }
        }
        public uint CP
        {
            get { return _cp; }
            set {
                if (UsesNative5987Game)
                {
                    lock (persistenceGate)
                        if (CommitNativeCurrency(_money, value) != Database.ItemMoveResult.Committed)
                            throw new InvalidOperationException("Native CP mutation not committed");
                    return;
                }
                if(value < 0)
                value = 0; _cp = value;

            Send(Packet.UpdatePacket.Create(UID, UpdateType.CP, _cp)); 
                Database.ModifyCharacter(value, "CP", UID);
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
 public virtual void Dispose(){Close();}public void ChangeDatabase(string s){throw new NotSupportedException();}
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
   if(CommandText.Contains("information_schema"))return c.Engine?1:0;Bound();if(c.FailReadback)return 0;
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
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Database.ItemMoveResult Run(FakeConnection f,uint m=80,uint cp=23,Func<bool> owns=null){return Database.ExecuteCurrencyTransaction(f,1,100,20,m,cp,owns??(()=>true));}
 static bool Throws(Action a){try{a();return false;}catch(InvalidOperationException){return true;}}
 static Player P(out FakeConnection f){f=new FakeConnection();MySql.Data.MySqlClient.MySqlConnection.Next=f;var p=new Player();p.LoadNativeCurrency(100,20);p.Owner=p.FinishedLogin=true;return p;}
 static void Main(){
 var f=new FakeConnection();Check(Run(f)==Database.ItemMoveResult.Committed&&f.Balances[1][0]==80&&f.Balances[1][1]==23&&f.Balances[2][0]==200&&f.Serial&&f.Updates==1,"commit");
 f=new FakeConnection();Check(Run(f,100,20)==Database.ItemMoveResult.Committed&&f.Updates==0,"no-op verified");
 f=new FakeConnection{Engine=false};Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"engine");
 f=new FakeConnection();f.Balances.Remove(1);Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"missing owner");
 f=new FakeConnection();f.Balances[1][0]=101;Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"stale money");
 f=new FakeConnection();f.Balances[1][1]=21;Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"stale CP");
 f=new FakeConnection();Check(Run(f,uint.MaxValue)==Database.ItemMoveResult.Rejected&&f.Opens==0,"silver overflow");
 f=new FakeConnection();Check(Run(f,80,uint.MaxValue)==Database.ItemMoveResult.Rejected&&f.Opens==0,"CP overflow");
 f=new FakeConnection{FailAt=1};Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Balances[1][0]==100&&f.Rollbacks==1,"write rollback");
 f=new FakeConnection{FailReadback=true};Check(Run(f)==Database.ItemMoveResult.Rejected&&f.Balances[1][1]==20,"readback rollback");
 f=new FakeConnection{FailCommit=true};Check(Run(f)==Database.ItemMoveResult.Indeterminate,"unknown commit");
 f=new FakeConnection{FailAt=1,FailRollback=true};Check(Run(f)==Database.ItemMoveResult.Indeterminate,"unknown rollback");
 f=new FakeConnection();Check(Run(f,owns:()=>false)==Database.ItemMoveResult.Rejected&&f.Opens==0,"stale owner");
 f=new FakeConnection();int calls=0;Check(Run(f,owns:()=>++calls<3)==Database.ItemMoveResult.Rejected&&f.Balances[1][0]==100&&f.Rollbacks==1,"ownership before commit");
 var p=P(out f);Check(p.Money==100&&p.CP==20&&p.Sends==0&&f.Opens==0&&Database.Queued==0,"read-only hydration");
 Check(Throws(()=>p.LoadNativeCurrency(1,1)),"no reload");
 p.Money=80;Check(p.Money==80&&p.CP==20&&f.Balances[1][0]==80&&p.Sends==1,"silver setter commit");
 p.CP=23;Check(p.CP==23&&f.Balances[1][1]==23&&Database.Queued==0&&p.Sends==2,"CP no queue");
 Check(p.TryCreditNativeCurrency(3,2)&&p.Money==83&&p.CP==25&&f.Balances[1][0]==83,"delta");
 Check(!p.TryCreditNativeCurrency(uint.MaxValue,0)&&p.Money==83,"delta overflow");
 p=P(out f);f.FailAt=1;Check(Throws(()=>p.CP=22)&&p.CP==20&&p.Sends==0&&!p.Uncertain,"no publication on rollback");
 p=P(out f);f.FailCommit=true;Check(Throws(()=>p.Money=90)&&p.Uncertain&&p.Money==100&&p.Sends==0,"unknown quarantine");Check(!p.TryCreditNativeCurrency(1,1),"no retry");
 p=P(out f);p.Owner=false;Check(Throws(()=>p.CP=22)&&f.Opens==0,"stale player");
 p=P(out f);Kernel.ShutdownRequested=true;Check(!p.TryCreditNativeCurrency(1,1)&&f.Opens==0,"shutdown");Kernel.ShutdownRequested=false;
 p=new Player();Check(Throws(()=>p.CP=10),"no pre-load mutation");Check(Throws(()=>p.LoadNativeCurrency(uint.MaxValue,0)),"bad persisted value");
 p=new Player{UsesNative5987Game=false};p.CP=10;Check(p.CP==10&&Database.Queued==1,"legacy queue unchanged");
 Console.WriteLine("NATIVE_CURRENCY_PERSISTENCE_PASS "+n);
 }
}
