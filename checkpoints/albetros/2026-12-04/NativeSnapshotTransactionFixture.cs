using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
class Player {
 public uint UID=1, MapID=1002, Money=101, CP=3;
 public ushort X=430,Y=380,Health=50,Mana=20,Strength=5,Agility=6,Spirit=7,Vitality=8,StatPoint=9,Body=1003,Face=1,Hair=2;
 public byte Profession=10,Level=12,Title=1;
 public ulong Experience=123;
 public string Name="Synthetic";
}
static class MySqlHandler { public static class Connections { public static object Argument="synthetic"; } }
namespace MySql.Data.MySqlClient {
 public class MySqlConnectionStringBuilder { public MySqlConnectionStringBuilder(string value){ConnectionString=value;} public string ConnectionString; public uint ConnectionTimeout; }
 public class MySqlConnection : IDisposable {
  public MySqlConnection(string cs){}
  public void Open(){Fixture.Events.Add("open");}
  public MySqlCommand CreateCommand(){return new MySqlCommand();}
  public MySqlTransaction BeginTransaction(){Fixture.Events.Add("begin");return new MySqlTransaction();}
  public void Dispose(){}
 }
 public class MySqlTransaction : IDisposable {
  public void Commit(){Fixture.Events.Add("commit");if(Fixture.FailCommit)throw new InvalidOperationException("commit");}
  public void Rollback(){Fixture.Events.Add("rollback");}
  public void Dispose(){}
 }
 public class MySqlCommand : IDisposable {
  public int CommandTimeout; public string CommandText; public MySqlTransaction Transaction;
  public readonly Param Parameters=new Param();
  public int ExecuteNonQuery(){
   if(Transaction==null)throw new Exception("missing transaction");
   Fixture.Events.Add("update");Fixture.Update=CommandText;Fixture.Values=new Dictionary<string,object>(Parameters.Values);
   if(Fixture.FailUpdate)throw new InvalidOperationException("update");
   return Fixture.Affected;
  }
  public object ExecuteScalar(){
   if(CommandText.Contains("information_schema")){Fixture.Events.Add("engine");return Fixture.Engine;}
   if(Transaction==null)throw new Exception("missing transaction");
   Fixture.Events.Add("verify");Fixture.Verify=CommandText;
   foreach(var p in Fixture.Values) if(!Object.Equals(p.Value,Parameters.Values[p.Key]))throw new Exception("parameter drift");
   if(Fixture.FailVerify)throw new InvalidOperationException("verify");
   return Fixture.Count;
  }
  public void Dispose(){}
 }
 public class Param { public Dictionary<string,object> Values=new Dictionary<string,object>(); public void AddWithValue(string key,object value){Values.Add(key,value);} }
}
static class Database {
        internal static void SaveNativeSnapshot(Player player)
        {
            var map = player.MapID;
            var x = player.X;
            var y = player.Y;
            var args = MySqlHandler.Connections.Argument;
            var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder((string)args);
            cs.ConnectionTimeout = 5;
            using (var connection = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
            {
                connection.Open();
                // The historical schema uses InnoDB; verify the actual engine before
                // relying on rollback. Never write a non-transactional character table.
                using (var engine = connection.CreateCommand())
                {
                    engine.CommandTimeout = 5;
                    engine.CommandText = "SELECT ENGINE FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='characters'";
                    if (!string.Equals(Convert.ToString(engine.ExecuteScalar()), "InnoDB", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Character storage is not verified transactional");
                }
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = transaction;
                            command.CommandTimeout = 5;
                            command.CommandText = "UPDATE Characters SET X=@x,Y=@y,Map=@map,Profession1=@profession,Level=@level,Health=@health,Mana=@mana,Strength=@strength,StatPoints=@points,Agility=@agility,Spirit=@spirit,Vitality=@vitality,Mesh=@mesh,Avatar=@avatar,Hair=@hair,Name=@name,Money=@money,Experience=@exp,Cp=@cp,Title=@title WHERE UID=@uid";
                            command.Parameters.AddWithValue("@x", x);
                            command.Parameters.AddWithValue("@y", y);
                            command.Parameters.AddWithValue("@map", map);
                            command.Parameters.AddWithValue("@profession", player.Profession);
                            command.Parameters.AddWithValue("@level", player.Level);
                            command.Parameters.AddWithValue("@health", player.Health);
                            command.Parameters.AddWithValue("@mana", player.Mana);
                            command.Parameters.AddWithValue("@strength", player.Strength);
                            command.Parameters.AddWithValue("@points", player.StatPoint);
                            command.Parameters.AddWithValue("@agility", player.Agility);
                            command.Parameters.AddWithValue("@spirit", player.Spirit);
                            command.Parameters.AddWithValue("@vitality", player.Vitality);
                            command.Parameters.AddWithValue("@mesh", player.Body);
                            command.Parameters.AddWithValue("@avatar", player.Face);
                            command.Parameters.AddWithValue("@hair", player.Hair);
                            command.Parameters.AddWithValue("@name", player.Name);
                            command.Parameters.AddWithValue("@money", player.Money);
                            command.Parameters.AddWithValue("@exp", player.Experience);
                            command.Parameters.AddWithValue("@cp", player.CP);
                            command.Parameters.AddWithValue("@title", (byte)player.Title);
                            command.Parameters.AddWithValue("@uid", player.UID);
                            command.ExecuteNonQuery();
                            // Reuse exactly the parameters bound before UPDATE. A no-op
                            // update is valid; a missing row or any mismatched field is not.
                            command.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@uid AND X=@x AND Y=@y AND Map=@map AND Profession1=@profession AND Level=@level AND Health=@health AND Mana=@mana AND Strength=@strength AND StatPoints=@points AND Agility=@agility AND Spirit=@spirit AND Vitality=@vitality AND Mesh=@mesh AND Avatar=@avatar AND Hair=@hair AND BINARY CONVERT(Name USING utf8mb4)=BINARY CONVERT(@name USING utf8mb4) AND Money=@money AND Experience=@exp AND Cp=@cp AND Title=@title";
                            if (!SnapshotReadbackMatches(command.ExecuteScalar()))
                                throw new InvalidOperationException("Character snapshot readback mismatch");
                        }
                        transaction.Commit();
                    }
                    catch
                    {
                        try { transaction.Rollback(); }
                        catch (Exception error) { Console.WriteLine("NATIVE_SNAPSHOT_ROLLBACK_FAIL " + error.GetType().Name); }
                        throw;
                    }
                }
            }
            Console.WriteLine("NATIVE_POSITION_SAVE uid={0} map={1} x={2} y={3}", player.UID, map, x, y);
        }

        internal static bool SnapshotReadbackMatches(object count)
        {
            return count != null && count != DBNull.Value && Convert.ToInt64(count) == 1L;
        }


}
class Fixture {
 public static List<string> Events=new List<string>();
 public static object Engine,Count;
 public static int Affected;
 public static bool FailUpdate,FailVerify,FailCommit;
 public static string Update,Verify;
 public static Dictionary<string,object> Values;
 static int checks;
 static void Check(bool yes,string name){if(!yes)throw new Exception(name);checks++;}
 static void Reset(){Events.Clear();Engine="InnoDB";Count=1L;Affected=1;FailUpdate=FailVerify=FailCommit=false;Update=Verify=null;Values=null;}
 static bool Rejected(){try{Database.SaveNativeSnapshot(new Player());return false;}catch(InvalidOperationException){return true;}}
 static string Order(){return string.Join(",",Events);}
 static void Main(){
  Reset();Database.SaveNativeSnapshot(new Player());
  Check(Order()=="open,engine,begin,update,verify,commit","transaction order");
  Check(Values.Count==21,"21 parameters");
  foreach(Match m in Regex.Matches(Update,@"\b([A-Za-z0-9]+)=(@[a-z]+)")){
   string col=m.Groups[1].Value,p=m.Groups[2].Value;
   Check(Values.ContainsKey(p)&&(col=="Name"?Verify.Contains("BINARY CONVERT(Name USING utf8mb4)=BINARY CONVERT(@name USING utf8mb4)"):Verify.Contains(col+"="+p)),"readback "+col);
  }
  Reset();Affected=0;Database.SaveNativeSnapshot(new Player());Check(Events.Contains("commit"),"unchanged row accepted");
  Reset();Count=0L;Check(Rejected()&&Order()=="open,engine,begin,update,verify,rollback","missing or mismatched row");
  Reset();Count=2L;Check(Rejected()&&Events.Contains("rollback")&&!Events.Contains("commit"),"ambiguous row");
  Reset();Count=DBNull.Value;Check(Rejected()&&Events.Contains("rollback"),"null readback");
  Reset();Engine="MyISAM";Check(Rejected()&&Order()=="open,engine","nontransactional rejected before write");
  Reset();Engine=null;Check(Rejected()&&Order()=="open,engine","missing engine");
  Reset();FailUpdate=true;Check(Rejected()&&Order()=="open,engine,begin,update,rollback","update failure");
  Reset();FailVerify=true;Check(Rejected()&&Order()=="open,engine,begin,update,verify,rollback","readback failure");
  Reset();FailCommit=true;Check(Rejected()&&Order()=="open,engine,begin,update,verify,commit,rollback","commit failure surfaced");
  Console.WriteLine("NATIVE_SNAPSHOT_TRANSACTION_FIXTURE_PASS "+checks);
 }
}
