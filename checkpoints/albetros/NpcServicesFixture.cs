using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Collections.Generic;
namespace Albetros.Core {public static class Common{public const uint MAX_USERMONEY=1000000000;}}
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

        // Existing currency transaction also owns paid NPC skill/location persistence.
        internal sealed class PaidNpcService
        {
            internal readonly uint Map, PreviousMap, Cost;
            internal readonly ushort X, Y, Skill;
            internal PaidNpcService(uint map, ushort x, ushort y, uint previous, uint cost)
            { Map=map; X=x; Y=y; PreviousMap=previous; Cost=cost; }
            internal PaidNpcService(ushort skill, uint cost) { Skill=skill; Cost=cost; }
            internal bool Valid
            {
                get
                {
                    if (Skill != 0) return Map == 0 && PreviousMap == 0 && X == 0 && Y == 0 &&
                        ((Skill == 7001 && Cost == 50000) || (Skill == 7002 && Cost == 100000) ||
                         (Skill == 7003 && Cost == 1000000));
                    return (Map == 1037 && X == 330 && Y == 339 && Cost == 100) ||
                        (Map == 1005 && X == 51 && Y == 71 && Cost == 100) ||
                        (Map == 1039 && X == 217 && Y == 215 && Cost == 15000);
                }
            }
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
                c.CommandText = "UPDATE Characters SET Map=@map,PreviousMap=@previous,X=@x,Y=@y WHERE UID=@owner";
                c.ExecuteNonQuery();
                c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Map=@map AND PreviousMap=@previous AND X=@x AND Y=@y";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Paid destination readback failed");
            }
        }

        internal static ItemMoveResult ExecuteCurrencyTransaction(System.Data.IDbConnection connection,
            uint owner, uint oldMoney, uint oldCp, uint money, uint cp, Func<bool> owns, PaidNpcService service = null)
        {
            if (connection == null || owner == 0 || owns == null || !owns() ||
                !ValidNativeCurrency(oldMoney, oldCp) || !ValidNativeCurrency(money, cp) ||
                (service != null && (!service.Valid || oldMoney <= service.Cost ||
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


}
namespace MySqlHandler {public static class Connections{public static object Argument="fixture";}}
namespace MySql.Data.MySqlClient {
 public class MySqlConnectionStringBuilder{public MySqlConnectionStringBuilder(string s){}public uint ConnectionTimeout;public string ConnectionString="fixture";}
 internal class MySqlConnection:FakeConnection{public MySqlConnection(string s):base(Fixture.Store){}}
}
static class Structures {public struct ProficiencySpellStructure {public ushort ID,Level;public uint Exp;public ProficiencySpellStructure(ushort id,ushort l,uint e){ID=id;Level=l;Exp=e;}}}
enum UpdateType{Money,CP}
enum MapTypeFlags{RecordDisable}
static class Packet {
 public static class UpdatePacket{public static object Create(uint uid,UpdateType t,uint v){return v;}}
 public static class SendSpell{public static object Create(Structures.ProficiencySpellStructure s){return s;}}
}
class Npc {public Map Map;public ushort X=50,Y=60;}
class Map {public uint ID,DynamicID;public Dictionary<uint,object> Objects=new Dictionary<uint,object>();public Map(uint i){ID=DynamicID=i;}public object Search(uint u){object o;return Objects.TryGetValue(u,out o)?o:null;}}
static class Calculations{public static class Movement{public static int Distance(int x,int y,int a,int b){return Math.Max(Math.Abs(x-a),Math.Abs(y-b));}}}
static class Kernel{
 public static bool ShutdownRequested,ExclusiveItemWorldBoundaryHeld,Allow=true;
 public static bool TryRunExclusiveItemMutation(Action a){if(!Allow)return false;ExclusiveItemWorldBoundaryHeld=true;try{a();return true;}finally{ExclusiveItemWorldBoundaryHeld=false;}}
 public static Dictionary<uint,MapInfo> CQMAP=new Dictionary<uint,MapInfo>();
 public class MapInfo {public bool Disabled;public bool ContainsFlag(MapTypeFlags f){return Disabled;}}
 public static Dmaps DmapHandler=new Dmaps();
 public class Dmaps{public Dictionary<int,Dmap> Maps=new Dictionary<int,Dmap>();}
 public class Dmap{public bool Valid=true;public bool Check(ushort x,ushort y){return Valid;}}
}
static class SpellTable{public static Dictionary<ushort,Dictionary<byte,int>> SpellInformations=new Dictionary<ushort,Dictionary<byte,int>>();}
class Player {
 public uint UID=9,LastNPC,PreviousMap=1002;public ushort X=50,Y=60;
 public bool UsesNative5987Game=true,FinishedLogin=true,Alive=true,Owner=true,nativeCurrencyLoaded=true,Disconnected,FailPublish;
 public object Trade;public class ShopType{public bool Vending;}public ShopType Shop;
 public Dictionary<ushort,Structures.ProficiencySpellStructure> Skills=new Dictionary<ushort,Structures.ProficiencySpellStructure>();
 public Map Map=new Map(1002);public uint MapID{get{return Map.ID;}}
 readonly object persistenceGate=new object();int itemPositionUncertain;
 uint _money,_cp=20;public uint Money{get{return _money;}}public uint CP{get{return _cp;}}
 public int Sends,Publishes; public bool Uncertain{get{return itemPositionUncertain!=0;}}
 public Player(uint m){_money=m;Map.Objects.Add(UID,this);}
 bool OwnsSession(){return Owner;}bool CanAcceptSessionInput(){return !Uncertain;}void Disconnect(bool save){Disconnected=true;}
 public void Send(object o){Sends++;}
 // Publication double: verifies ordering, not the real ChangeMap implementation.
 bool ChangeMapCore(ushort x,ushort y,uint map,bool committed){
 Publishes++;if(!committed||Fixture.Store.Commits!=1||Fixture.Store.Position[0]!=map||Fixture.Store.Money!=_money)throw new Exception("published before durable commit");
 if(FailPublish)return false;Map=new Map(map);Map.Objects.Add(UID,this);X=x;Y=y;return true;
 }
        private Database.ItemMoveResult CommitNativeCurrency(uint money, uint cp, Database.PaidNpcService service = null)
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
                    result = Database.ExecuteCurrencyTransaction(c, UID, oldMoney, oldCp, money, cp, owns, service);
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
                    if (service != null)
                    {
                        try
                        {
                            if (service.Skill != 0)
                            {
                                var skill = new Structures.ProficiencySpellStructure(service.Skill, 0, 0);
                                Skills.Add(skill.ID, skill);
                                Send(Packet.SendSpell.Create(skill));
                            }
                            else
                            {
                                PreviousMap = service.PreviousMap;
                                if (!ChangeMapCore(service.X, service.Y, service.Map, true) ||
                                    Map == null || Map.ID != service.Map || X != service.X || Y != service.Y ||
                                    !object.ReferenceEquals(Map.Search(UID), this))
                                    result = Database.ItemMoveResult.Indeterminate;
                            }
                        }
                        catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                    }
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

        internal static bool IsNativePaidNpcOption(uint npc, uint option)
        {
            return (npc == 1010 && (option == 1 || option == 2)) ||
                (npc == 5322 && option == 5) || (npc == 5600 && option >= 1 && option <= 3);
        }
        internal bool TryNativePaidNpcService(uint npc, uint option)
        {
            if (!IsNativePaidNpcOption(npc, option)) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock (persistenceGate)
                {
                    if (!nativeCurrencyLoaded || !OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    Database.PaidNpcService service;
                    if (npc == 5600)
                    {
                        ushort id = (ushort)(7000 + option);
                        uint cost = option == 1 ? 50000u : option == 2 ? 100000u : 1000000u;
                        if (Skills.ContainsKey(id) || !SpellTable.SpellInformations.ContainsKey(id) ||
                            !SpellTable.SpellInformations[id].ContainsKey(0)) return false;
                        service = new Database.PaidNpcService(id, cost);
                    }
                    else
                    {
                        uint map = npc == 5322 ? 1039u : option == 1 ? 1037u : 1005u;
                        ushort x = (ushort)(npc == 5322 ? 217 : option == 1 ? 330 : 51);
                        ushort y = (ushort)(npc == 5322 ? 215 : option == 1 ? 339 : 71);
                        if (Map == null || Map.DynamicID != Map.ID ||
                            !Kernel.DmapHandler.Maps.ContainsKey((int)map) ||
                            !Kernel.DmapHandler.Maps[(int)map].Check(x,y) || !Kernel.CQMAP.ContainsKey(map))
                            return false;
                        uint previous = PreviousMap;
                        if (!Kernel.CQMAP[map].ContainsFlag(MapTypeFlags.RecordDisable)) previous = map;
                        else if (Kernel.CQMAP.ContainsKey(MapID) && !Kernel.CQMAP[MapID].ContainsFlag(MapTypeFlags.RecordDisable))
                            previous = MapID;
                        service = new Database.PaidNpcService(map,x,y,previous,npc == 5322 ? 15000u : 100u);
                    }
                    return _money > service.Cost &&
                        CommitNativeCurrency(_money - service.Cost, _cp, service) == Database.ItemMoveResult.Committed;
                }
            });
        }

}
static class ScriptGuard {
        internal static string NativeRecipeScriptHash(uint npc)
        {
            switch (npc)
            {
                case 1010: return "A10551B493AC00C00C030CD2230C621D1CB876AC05C09CB72D6FAF1A161AC79F";
                case 5322: return "0D9DAF97D8DA809C1A7AB98D0AEEC64525B893637FA0FF3D31E095155043887A";
                case 5600: return "443894F7297AE4555DADD3FDC18201CE08F357311A00E6AE6618B7A917D2239B";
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
class FakeConnection:IDbConnection {
 public class Data{public uint Money=1000001,Cp=20;public uint[] Position={1002,1002,50,60};public HashSet<uint> Skills=new HashSet<uint>();
 public bool Engine=true,SkillEngine=true,FailCommit,FailRollback,FailServiceReadback;public int FailAt,Updates,Commits,Rollbacks,Opens;}
 Data d;uint money,cp;uint[] pos;HashSet<uint> skills;
 public FakeConnection(Data data){d=data;}
 public string ConnectionString{get;set;}public int ConnectionTimeout{get{return 0;}}public string Database{get{return "fixture";}}public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;d.Opens++;}public void Close(){State=ConnectionState.Closed;}public void Dispose(){Close();}public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){throw new Exception("isolation required");}
 public IDbTransaction BeginTransaction(IsolationLevel l){if(l!=IsolationLevel.Serializable)throw new Exception("isolation");money=d.Money;cp=d.Cp;pos=(uint[])d.Position.Clone();skills=new HashSet<uint>(d.Skills);return new Tx(this);}
 class Tx:IDbTransaction{FakeConnection c;public Tx(FakeConnection f){c=f;}public IDbConnection Connection{get{return c;}}public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
 public void Commit(){if(c.d.FailCommit)throw new Exception("commit");c.d.Commits++;c.d.Money=c.money;c.d.Cp=c.cp;c.d.Position=c.pos;c.d.Skills=c.skills;}
 public void Rollback(){c.d.Rollbacks++;if(c.d.FailRollback)throw new Exception("rollback");}public void Dispose(){}}
 class Cmd:IDbCommand{
 FakeConnection c;SqlCommand inner=new SqlCommand();public Cmd(FakeConnection f){c=f;}
 public string CommandText{get;set;}public int CommandTimeout{get;set;}public CommandType CommandType{get;set;}public IDbConnection Connection{get;set;}public IDbTransaction Transaction{get;set;}public UpdateRowSource UpdatedRowSource{get;set;}
 public IDataParameterCollection Parameters{get{return inner.Parameters;}}public IDbDataParameter CreateParameter(){return new SqlParameter();}
 uint U(string s){return Convert.ToUInt32(((IDataParameter)Parameters[s]).Value);}
 void Bound(){if(Transaction==null||CommandTimeout!=5||U("@owner")!=9)throw new Exception("unbound");}
 public object ExecuteScalar(){
 if(CommandText.Contains("information_schema"))return !c.d.Engine?0:CommandText.Contains("'skills'")&&c.d.SkillEngine?2:1;
 Bound();if(CommandText.StartsWith("SELECT COUNT(*) FROM Skills"))return c.skills.Contains(U("@skill"))?(c.d.FailServiceReadback&&CommandText.Contains("Level=0")?0:1):0;
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Map="))return !c.d.FailServiceReadback&&c.pos.SequenceEqual(new[]{U("@map"),U("@previous"),U("@x"),U("@y")})?1:0;
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money="))return c.money==U("@money")&&c.cp==U("@cp")?1:0;
 throw new Exception(CommandText);
 }
 public int ExecuteNonQuery(){
 Bound();c.d.Updates++;if(c.d.Updates==c.d.FailAt)return 0;
 if(CommandText.StartsWith("UPDATE Characters SET Money=")){if(c.money!=U("@oldMoney")||c.cp!=U("@oldCp"))return 0;c.money=U("@money");c.cp=U("@cp");return 1;}
 if(CommandText.StartsWith("INSERT INTO Skills"))return c.skills.Add(U("@skill"))?1:0;
 if(CommandText.StartsWith("UPDATE Characters SET Map=")){c.pos=new[]{U("@map"),U("@previous"),U("@x"),U("@y")};return 1;}
 throw new Exception(CommandText);
 }
 public IDataReader ExecuteReader(){Bound();if(!CommandText.StartsWith("SELECT Money,CP")||!CommandText.EndsWith("FOR UPDATE"))throw new Exception(CommandText);var t=new DataTable();t.Columns.Add("Money",typeof(uint));t.Columns.Add("CP",typeof(uint));t.Rows.Add(c.money,c.cp);return t.CreateDataReader();}
 public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}
static class Fixture {
 public static FakeConnection.Data Store;static int n;
 static void Check(bool v,string label){if(!v)throw new Exception(label);n++;Console.WriteLine("PASS "+label);}
 static Player P(uint npc,uint money=1000001){
 Store=new FakeConnection.Data{Money=money};var p=new Player(money){LastNPC=npc};p.Map.Objects.Add(npc,new Npc{Map=p.Map});Kernel.Allow=true;Kernel.CQMAP.Clear();Kernel.DmapHandler.Maps.Clear();
 foreach(uint map in new uint[]{1002,1037,1005,1039}){Kernel.CQMAP.Add(map,new Kernel.MapInfo());Kernel.DmapHandler.Maps.Add((int)map,new Kernel.Dmap());}
 SpellTable.SpellInformations.Clear();for(ushort s=7001;s<=7003;s++)SpellTable.SpellInformations.Add(s,new Dictionary<byte,int>{{0,1}});return p;
 }
 static void Main(){
 var p=P(1010);Check(p.TryNativePaidNpcService(1010,1)&&Store.Money==999901&&p.Money==Store.Money&&Store.Position.SequenceEqual(new uint[]{1037,1037,330,339})&&p.MapID==1037&&p.Publishes==1,"paid arena durable then publish");
 p=P(1010);Kernel.CQMAP[1005].Disabled=true;Check(p.TryNativePaidNpcService(1010,2)&&p.PreviousMap==1002&&Store.Position.SequenceEqual(new uint[]{1005,1002,51,71}),"record-disable previous map");
 p=P(5322);Check(p.TryNativePaidNpcService(5322,5)&&Store.Money==985001&&Store.Position.SequenceEqual(new uint[]{1039,1039,217,215}),"carpenter exact fee and destination");
 p=P(1010,100);Check(!p.TryNativePaidNpcService(1010,1)&&Store.Opens==0,"strict original balance threshold");
 p=P(1010);Kernel.DmapHandler.Maps[1037].Valid=false;Check(!p.TryNativePaidNpcService(1010,1)&&Store.Updates==0,"invalid cell no charge");
 p=P(1010);Check(!p.TryNativePaidNpcService(1010,3)&&Store.Opens==0,"unadvertised option closed");
 p=P(1010);Store.FailAt=2;Check(!p.TryNativePaidNpcService(1010,1)&&Store.Money==1000001&&Store.Position[0]==1002&&p.Publishes==0&&Store.Rollbacks==1,"location update rollback");
 p=P(5322);Store.FailServiceReadback=true;Check(!p.TryNativePaidNpcService(5322,5)&&Store.Money==1000001&&p.Sends==0&&p.Publishes==0,"location readback rollback");
 p=P(1010);p.FailPublish=true;Check(!p.TryNativePaidNpcService(1010,1)&&p.Uncertain&&p.Disconnected&&Store.Position[0]==1037&&Store.Money==999901,"postcommit publication quarantine");
 for(uint o=1;o<=3;o++){p=P(5600);uint cost=o==1?50000u:o==2?100000u:1000000u;ushort id=(ushort)(7000+o);Check(p.TryNativePaidNpcService(5600,o)&&Store.Skills.Contains(id)&&p.Skills.ContainsKey(id)&&p.Skills[id].Level==0&&Store.Money==1000001-cost&&Store.Cp==20&&Store.Commits==1,"atomic skill "+id);Check(!p.TryNativePaidNpcService(5600,o)&&Store.Commits==1,"skill replay "+id);}
 p=P(5600);Store.Skills.Add(7001);Check(!p.TryNativePaidNpcService(5600,1)&&Store.Money==1000001&&p.Sends==0,"stale DB duplicate");
 p=P(5600);Store.SkillEngine=false;Check(!p.TryNativePaidNpcService(5600,1)&&Store.Updates==0,"skill engine gate");
 p=P(5600);Store.FailAt=2;Check(!p.TryNativePaidNpcService(5600,1)&&Store.Money==1000001&&Store.Skills.Count==0&&p.Skills.Count==0,"skill insert rollback");
 p=P(5600);Store.FailServiceReadback=true;Check(!p.TryNativePaidNpcService(5600,1)&&Store.Money==1000001&&Store.Skills.Count==0,"skill readback rollback");
 p=P(5600);SpellTable.SpellInformations.Remove(7001);Check(!p.TryNativePaidNpcService(5600,1)&&Store.Opens==0,"missing level zero spell definition");
 p=P(5600);Store.FailCommit=true;Check(!p.TryNativePaidNpcService(5600,1)&&p.Uncertain&&p.Disconnected&&p.Skills.Count==0&&p.Sends==0,"uncertain commit quarantine");
 p=P(5600);Kernel.Allow=false;Check(!p.TryNativePaidNpcService(5600,1)&&Store.Opens==0,"exclusive owner required");
 p=P(5600);((Npc)p.Map.Search(5600)).X=200;Check(!p.TryNativePaidNpcService(5600,1)&&Store.Opens==0,"NPC distance");
 p=P(5600);using(var c=new FakeConnection(Store))Check(Database.ExecuteCurrencyTransaction(c,9,1000001,20,1000000,20,()=>true,new Database.PaidNpcService(7001,50000))==Database.ItemMoveResult.Rejected&&Store.Opens==0,"wrong service debit rejected");
 string root=@"D:\CQ GPT\Albetros1.1 source\Albetros.Game\bin\Debug\NPCs";foreach(uint id in new uint[]{1010,5322,5600}){var s=System.IO.File.ReadAllBytes(System.IO.Path.Combine(root,id+".npc"));Check(ScriptGuard.NativeRecipeScriptMatches(id,s),"exact script "+id);s[0]^=1;Check(!ScriptGuard.NativeRecipeScriptMatches(id,s),"changed script "+id);}
 Console.WriteLine("NPC_PAID_SERVICES_PASS "+n);
 }
}
