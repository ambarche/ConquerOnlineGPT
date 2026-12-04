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

namespace MySqlHandler {static class Connections{public static object Argument="fixture";}}
namespace MySql.Data.MySqlClient {
 class MySqlConnectionStringBuilder {public MySqlConnectionStringBuilder(string s){}public uint ConnectionTimeout;public string ConnectionString="fixture";}
 class MySqlConnection:FakeConnection {
  public static FakeConnection Next;
  public MySqlConnection(string s){Owners=Next.Owners;Amounts=Next.Amounts;Balances=Next.Balances;Engine=Next.Engine;FailCommit=Next.FailCommit;FailAt=Next.FailAt;FailRollback=Next.FailRollback;}
  public override void Dispose(){Next.Owners=Owners;Next.Balances=Balances;Next.Commits=Commits;Next.Updates=Updates;Next.Rollbacks=Rollbacks;base.Dispose();}
 }
}
static class Kernel {
 public static bool ExclusiveItemWorldBoundaryHeld,Allow=true;
 public static bool TryRunExclusiveItemMutation(Action a){if(!Allow)return false;ExclusiveItemWorldBoundaryHeld=true;try{a();return true;}finally{ExclusiveItemWorldBoundaryHeld=false;}}
}
static class Structures{public class ItemInfo{public uint UniqueID;public ushort Location,Amount;public int? ItemtypeData=1;public bool Free,Locked,Suspicious;}}
class Player {
 public bool UsesNative5987Game=true,FinishedLogin=true,Alive=true,Owner=true,Disconnected;
 public uint UID,X,Y;uint _money,_cp;public uint Money{get{return _money;}}public uint CP{get{return _cp;}}
 public Player(uint uid,uint money,uint cp){UID=uid;_money=money;_cp=cp;}
 public object Map;public class Socket{public bool Connected=true;}public Socket Client=new Socket();
 public class ShopType{public bool Vending;}public ShopType Shop;
 public Handler.TradeSequence Trade;
 readonly object persistenceGate=new object();int itemPositionUncertain;
 public bool Uncertain{get{return itemPositionUncertain!=0;}}
 bool OwnsSession(){return Owner;}public bool CanAcceptSessionInput(){return !Uncertain;}
 public Dictionary<uint,Structures.ItemInfo> Inventory=new Dictionary<uint,Structures.ItemInfo>();
 public void Disconnect(bool save){if(save)throw new Exception("stale save");Disconnected=true;}
         internal static Database.ItemMoveResult CommitNativeTrade(Handler.TradeSequence trade,
            Player a, Player b, Structures.ItemInfo[] giveA, Structures.ItemInfo[] giveB,
            uint moneyA, uint cpA, uint moneyB, uint cpB)
        {
            if (!Kernel.ExclusiveItemWorldBoundaryHeld || trade == null || a == null || b == null ||
                a.UID == 0 || b.UID == 0 || a.UID == b.UID || giveA == null || giveB == null)
                return Database.ItemMoveResult.Rejected;
            var first = a.UID < b.UID ? a : b;
            var second = a.UID < b.UID ? b : a;
            lock (first.persistenceGate)
            lock (second.persistenceGate)
            {
                Func<Player, bool> eligible = p => p.UsesNative5987Game && p.FinishedLogin &&
                    p.Alive && p.OwnsSession() && p.CanAcceptSessionInput() &&
                    p.Client != null && p.Client.Connected && object.ReferenceEquals(p.Trade, trade) &&
                    (p.Shop == null || !p.Shop.Vending);
                Func<bool> owns = () => Kernel.ExclusiveItemWorldBoundaryHeld && eligible(a) && eligible(b) &&
                    a.Map != null && object.ReferenceEquals(a.Map, b.Map) &&
                    Math.Abs((long)a.X - b.X) <= 18 && Math.Abs((long)a.Y - b.Y) <= 18;
                Func<Player, Structures.ItemInfo[], bool> offered = (p, items) =>
                    items.Length <= 40 && items.All(i =>
                    {
                        Structures.ItemInfo current;
                        return i != null && i.Location == 0 && i.ItemtypeData.HasValue &&
                            !i.Free && !i.Locked && !i.Suspicious &&
                            p.Inventory.TryGetValue(i.UniqueID, out current) && object.ReferenceEquals(i, current);
                    });
                if (!owns() || !offered(a, giveA) || !offered(b, giveB)) return Database.ItemMoveResult.Rejected;
                var sa = new Database.TradeSide(a.UID, a.Money, a.CP, moneyA, cpA,
                    a.Inventory.Values.ToDictionary(i => i.UniqueID, i => i.Amount), giveA.Select(i => i.UniqueID).ToArray());
                var sb = new Database.TradeSide(b.UID, b.Money, b.CP, moneyB, cpB,
                    b.Inventory.Values.ToDictionary(i => i.UniqueID, i => i.Amount), giveB.Select(i => i.UniqueID).ToArray());
                uint am, ac, bm, bc;
                if (!Database.TryTradeBalances(sa, sb, out am, out ac, out bm, out bc) ||
                    !Database.ValidTradeItems(sa, sb)) return Database.ItemMoveResult.Rejected;
                Func<Player, Database.TradeSide, bool> same = (p, s) =>
                    p.Money == s.Money && p.CP == s.Cp && p.Inventory.Count == s.Inventory.Count &&
                    p.Inventory.Values.All(i => i.Location == 0 && s.Inventory.ContainsKey(i.UniqueID) &&
                        s.Inventory[i.UniqueID] == i.Amount);
                Database.ItemMoveResult result;
                try
                {
                    var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder((string)MySqlHandler.Connections.Argument);
                    cs.ConnectionTimeout = 5;
                    using (var connection = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                        result = Database.ExecuteTradeSettlement(connection, sa, sb, owns);
                }
                catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                if (result == Database.ItemMoveResult.Committed)
                {
                    try
                    {
                        if (!owns() || !same(a, sa) || !same(b, sb) ||
                            !offered(a, giveA) || !offered(b, giveB))
                            throw new InvalidOperationException("Trade publication state changed");
                        foreach (var item in giveA)
                            if (!a.Inventory.Remove(item.UniqueID)) throw new InvalidOperationException("Trade removal conflict");
                        foreach (var item in giveB)
                            if (!b.Inventory.Remove(item.UniqueID)) throw new InvalidOperationException("Trade removal conflict");
                        foreach (var item in giveA) b.Inventory.Add(item.UniqueID, item);
                        foreach (var item in giveB) a.Inventory.Add(item.UniqueID, item);
                        // Do not invoke the legacy CP setter; SQL has already committed.
                        a._money = am; a._cp = ac; b._money = bm; b._cp = bc;
                    }
                    catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                }
                if (result == Database.ItemMoveResult.Indeterminate)
                {
                    System.Threading.Interlocked.Exchange(ref a.itemPositionUncertain, 1);
                    System.Threading.Interlocked.Exchange(ref b.itemPositionUncertain, 1);
                    Console.WriteLine("NATIVE_TRADE_RECONCILIATION_REQUIRED");
                }
                return result;
            }
        }



}
class Handler {
 public class TradeSequence {
 public Player Owner,Target;
 public bool OwnerConfirmed,TargetConfirmed,Accepted;
 public uint OwnerMoney=30,OwnerCP=4,TargetMoney=10,TargetCP=7;
 public List<Structures.ItemInfo> OwnerItems=new List<Structures.ItemInfo>(),TargetItems=new List<Structures.ItemInfo>();
             internal Database.ItemMoveResult SettleNativeTrade()
            {
                if (!OwnerConfirmed || !TargetConfirmed || Owner == null || Target == null ||
                    !object.ReferenceEquals(Owner.Trade, this) || !object.ReferenceEquals(Target.Trade, this))
                    return Database.ItemMoveResult.Rejected;
                var result = Database.ItemMoveResult.Rejected;
                Action settle = () =>
                {
                    if (!OwnerConfirmed || !TargetConfirmed) return;
                    OwnerConfirmed = TargetConfirmed = Accepted = false;
                    result = Player.CommitNativeTrade(this, Owner, Target, OwnerItems.ToArray(),
                        TargetItems.ToArray(), OwnerMoney, OwnerCP, TargetMoney, TargetCP);
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) settle();
                else if (!Kernel.TryRunExclusiveItemMutation(settle)) return Database.ItemMoveResult.Rejected;
                if (result == Database.ItemMoveResult.Indeterminate)
                {
                    Owner.Disconnect(false);
                    Target.Disconnect(false);
                }
                // No native wire acknowledgment until a compatible adapter is qualified.
                return result;
            }



 }
}
class Fixture{
 static int n;static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Handler.TradeSequence T(out FakeConnection f){
 f=new FakeConnection();MySql.Data.MySqlClient.MySqlConnection.Next=f;
 var a=new Player(1,100,20);var b=new Player(2,200,40);a.Map=b.Map=new object();
 var x=new Structures.ItemInfo{UniqueID=11,Amount=5};var y=new Structures.ItemInfo{UniqueID=22,Amount=7};a.Inventory.Add(11,x);b.Inventory.Add(22,y);
 var t=new Handler.TradeSequence{Owner=a,Target=b,OwnerConfirmed=true,TargetConfirmed=true};a.Trade=b.Trade=t;t.OwnerItems.Add(x);t.TargetItems.Add(y);return t;
 }
 static void Main(){
 FakeConnection f;var t=T(out f);
 t.TargetConfirmed=false;Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected&&f.Updates==0,"two confirmations");
 t.TargetConfirmed=true;Kernel.Allow=false;Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected&&f.Updates==0,"exclusive boundary");Kernel.Allow=true;
 Check(t.SettleNativeTrade()==Database.ItemMoveResult.Committed&&f.Commits==1&&t.Owner.Inventory.ContainsKey(22)&&t.Target.Inventory.ContainsKey(11)&&t.Owner.Money==80&&t.Target.Money==220&&t.Owner.CP==23&&t.Target.CP==37,"publication");
 Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected&&f.Commits==1,"no repeated confirmation");
 t=T(out f);t.Target.Owner=false;Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected&&f.Updates==0,"stale participant");
 t=T(out f);t.Target.Trade=null;Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected,"trade identity");
 t=T(out f);t.Target.X=19;Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected&&f.Updates==0,"distance");
 t=T(out f);t.Target.Map=new object();Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected&&f.Updates==0,"map");
 t=T(out f);t.OwnerItems[0]=new Structures.ItemInfo{UniqueID=11,Amount=5};Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected&&f.Updates==0,"wrong object");
 t=T(out f);t.OwnerItems[0].Locked=true;Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected&&f.Updates==0,"locked");
 t=T(out f);f.FailAt=4;Check(t.SettleNativeTrade()==Database.ItemMoveResult.Rejected&&t.Owner.Inventory.ContainsKey(11)&&t.Target.Inventory.ContainsKey(22)&&t.Owner.Money==100&&t.Target.CP==40&&!t.Owner.Uncertain,"rollback no publication");
 t=T(out f);f.FailCommit=true;Check(t.SettleNativeTrade()==Database.ItemMoveResult.Indeterminate&&t.Owner.Uncertain&&t.Target.Uncertain&&t.Owner.Disconnected&&t.Target.Disconnected&&t.Owner.Inventory.ContainsKey(11),"both quarantined");
 Console.WriteLine("NATIVE_TRADE_OWNER_PASS "+n);
 }
}
