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
            private readonly bool allowExactBalance;
            private PaidNpcService(uint map, ushort x, ushort y, uint previous, uint cost, bool exact)
            { Map=map; X=x; Y=y; PreviousMap=previous; Cost=cost; allowExactBalance=exact; }
            private PaidNpcService(ushort skill, uint cost) { Skill=skill; Cost=cost; }
            internal bool CanAfford(uint money) { return allowExactBalance ? money >= Cost : money > Cost; }
            // Instances originate only from the audited server-owned recipe below, never raw wire fields.
            internal bool Valid { get { return Skill != 0 ? Map == 0 && Cost != 0 : Map != 0; } }
            internal PaidNpcService WithPreviousMap(uint previous)
            { return Skill == 0 ? new PaidNpcService(Map,X,Y,previous,Cost,allowExactBalance) : this; }
            internal static PaidNpcService For(uint npc, uint option, short pkPoints)
            {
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
 public uint UID=9,LastNPC,PreviousMap=1002;public ushort X=50,Y=60;public short PkPoints=101;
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
            // PK=101 recognizes NPC42 option3 even when the actual player's PK makes it ineligible.
            return Database.PaidNpcService.For(npc, option, 101) != null;
        }
        internal bool TryNativePaidNpcService(uint npc, uint option)
        {
            if (!IsNativePaidNpcOption(npc, option)) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock (persistenceGate)
                {
                    if (!nativeCurrencyLoaded || !OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    var service = Database.PaidNpcService.For(npc, option, PkPoints);
                    if (service == null || !service.CanAfford(_money)) return false;
                    if (service.Skill != 0)
                    {
                        if (Skills.ContainsKey(service.Skill) || !SpellTable.SpellInformations.ContainsKey(service.Skill) ||
                            !SpellTable.SpellInformations[service.Skill].ContainsKey(0)) return false;
                    }
                    else
                    {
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
                    }
                    return CommitNativeCurrency(_money - service.Cost, _cp, service) == Database.ItemMoveResult.Committed;
                }
            });
        }

}
static class ScriptGuard {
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
 foreach(uint map in new uint[]{1000,1002,1005,1011,1015,1020,1036,1037,1038,1039,1214,6000}){Kernel.CQMAP.Add(map,new Kernel.MapInfo());Kernel.DmapHandler.Maps.Add((int)map,new Kernel.Dmap());}
 SpellTable.SpellInformations.Clear();for(ushort s=7001;s<=7003;s++)SpellTable.SpellInformations.Add(s,new Dictionary<byte,int>{{0,1}});return p;
 }
 static void Main(){
 uint[][] routes={
 new uint[]{1000,1,1039,217,215,1000},
 new uint[]{1002,1,1039,217,215,1000},
 new uint[]{1003,1,1039,217,215,1000},
 new uint[]{10021,1,1005,51,71,50},
 new uint[]{10050,1,1002,958,555,100},
 new uint[]{10050,2,1002,69,473,100},
 new uint[]{10050,3,1002,555,957,100},
 new uint[]{10050,4,1002,232,190,100},
 new uint[]{10050,5,1002,53,399,100},
 new uint[]{10050,6,1036,211,196,100},
 new uint[]{10051,1,1000,971,666,100},
 new uint[]{10051,2,1000,85,323,100},
 new uint[]{10051,3,1036,211,196,100},
 new uint[]{10052,1,1011,11,376,100},
 new uint[]{10052,2,1036,211,196,100},
 new uint[]{10053,1,1020,381,17,100},
 new uint[]{10053,2,1036,211,196,100},
 new uint[]{10056,1,1015,1010,710,100},
 new uint[]{10056,2,1036,211,196,100},
 new uint[]{101607,1,1039,217,215,1000},
 new uint[]{101611,1,1214,643,441,1000},
 new uint[]{101613,1,1020,571,585,1000},
 new uint[]{101615,1,1000,492,669,1000},
 new uint[]{101617,1,1015,744,630,1000},
 new uint[]{101619,1,1039,217,215,1000},
 new uint[]{101621,1,1039,217,215,1000},
 new uint[]{101623,1,1039,217,215,1000},
 new uint[]{101625,1,1039,217,215,1000},
 new uint[]{102063,1,1038,350,339,500},
 new uint[]{102091,1,1038,350,339,500},
 new uint[]{102093,1,1038,350,339,500},
 new uint[]{102097,1,1038,350,339,500},
 new uint[]{102105,1,1038,350,339,500},
 new uint[]{102109,1,1038,350,339,500},
 new uint[]{102113,1,1038,350,339,500},
 new uint[]{42,3,1002,518,356,500000},
 new uint[]{43,2,6000,29,72,1000}
 };
 foreach(var a in routes){
 var p=P(a[0]);var route=Database.PaidNpcService.For(a[0],a[1],101);
 Check(route!=null&&route.Map==a[2]&&route.X==a[3]&&route.Y==a[4]&&route.Cost==a[5]&&route.Valid,"exact route "+a[0]+"/"+a[1]);
 Check(p.TryNativePaidNpcService(a[0],a[1])&&Store.Money==1000001-a[5]&&Store.Position.SequenceEqual(new uint[]{a[2],a[2],a[3],a[4]})&&Store.Commits==1&&p.Publishes==1,"one durable travel commit "+a[0]+"/"+a[1]);
 }
 var q=P(42,0);q.PkPoints=99;Check(q.TryNativePaidNpcService(42,3)&&Store.Money==0&&Store.Position[0]==1002&&Store.Position[2]==518&&Store.Updates==1,"free jail release at PK99 with zero silver");
 q=P(42);q.PkPoints=100;Check(!q.TryNativePaidNpcService(42,3)&&Store.Opens==0,"original PK100 gap preserved");
 q=P(42,500000);q.PkPoints=101;Check(!q.TryNativePaidNpcService(42,3)&&Store.Opens==0,"strict paid jail threshold");
 q=P(43,1000);Check(q.TryNativePaidNpcService(43,2)&&q.Money==0&&Store.Money==0&&Store.Position[0]==6000,"exact balance for jail visitor");
 q=P(43,999);Check(!q.TryNativePaidNpcService(43,2)&&Store.Opens==0,"jail visitor insufficient balance");
 q=P(10050);Kernel.DmapHandler.Maps[1002].Valid=false;Check(!q.TryNativePaidNpcService(10050,1)&&Store.Updates==0,"invalid original coordinate no debit");
 q=P(10050);q.Map.DynamicID=99;Check(!q.TryNativePaidNpcService(10050,1)&&Store.Opens==0,"dynamic map denied");
 q=P(1000);Check(!q.TryNativePaidNpcService(1000,255)&&!q.TryNativePaidNpcService(1000,2)&&Store.Opens==0,"cancel or unexpected option no debit");
 q=P(101611);Check(!q.TryNativePaidNpcService(101611,2)&&Store.Opens==0,"guild purchase menu only");
 q=P(10053);Check(Database.PaidNpcService.For(10053,1,101).Y==17,"Python2 octal literal 021");
 q=P(10050);Store.FailAt=2;Check(!q.TryNativePaidNpcService(10050,1)&&Store.Money==1000001&&q.Publishes==0&&Store.Rollbacks==1,"new route rollback");
 q=P(42,0);q.PkPoints=99;Store.FailServiceReadback=true;Check(!q.TryNativePaidNpcService(42,3)&&q.Publishes==0&&Store.Rollbacks==1,"free route persistence failure");
 string root=@"D:\CQ GPT\Albetros1.1 source\Albetros.Game\bin\Debug\NPCs";
 foreach(uint id in routes.Select(x=>x[0]).Distinct()){var bytes=System.IO.File.ReadAllBytes(System.IO.Path.Combine(root,id+".npc"));Check(ScriptGuard.NativeRecipeScriptMatches(id,bytes),"verified script "+id);bytes[0]^=1;Check(!ScriptGuard.NativeRecipeScriptMatches(id,bytes),"changed script rejected "+id);}
 Console.WriteLine("NPC_TRAVEL_PASS "+n);
 }
}
