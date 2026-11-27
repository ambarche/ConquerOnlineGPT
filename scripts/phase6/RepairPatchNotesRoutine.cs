using System;
using System.IO;
using System.Text;
using MySql.Data.MySqlClient;

internal static class RepairPatchNotesRoutine
{
    const string Schema = "albetros_validation_20261127";
    const string Name = "GetLatestPatchNotesVersion";
    const string Query = "SELECT * FROM patch_notes ORDER BY version DESC, `order` ASC, id ASC LIMIT 1";
    const string Create = "CREATE PROCEDURE GetLatestPatchNotesVersion() SQL SECURITY INVOKER " + Query;
    static readonly string Dir = AppDomain.CurrentDomain.BaseDirectory;
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static object Scalar(MySqlConnection c,string sql){using(var cmd=new MySqlCommand(sql,c)){cmd.CommandTimeout=10;return cmd.ExecuteScalar();}}
    static void Exec(MySqlConnection c,string sql){using(var cmd=new MySqlCommand(sql,c)){cmd.CommandTimeout=10;cmd.ExecuteNonQuery();}}
    static string Secret(){
        var b=new StringBuilder();
        while(true){var k=Console.ReadKey(true);if(k.Key==ConsoleKey.Enter){Console.WriteLine();return b.ToString();}
        if(k.Key==ConsoleKey.Escape)throw new OperationCanceledException();
        if(k.Key==ConsoleKey.Backspace){if(b.Length>0)b.Length--;}else if(!char.IsControl(k.KeyChar))b.Append(k.KeyChar);}
    }
    static string Normalize(string s){return System.Text.RegularExpressions.Regex.Replace(s.Replace("`","").Trim(),@"\s+"," ").TrimEnd(';').ToLowerInvariant();}
    static uint ReadId(MySqlConnection c,string sql){
        using(var cmd=new MySqlCommand(sql,c))using(var rd=cmd.ExecuteReader()){
            Check(rd.Read(),"No patch note row");
            uint id=Convert.ToUInt32(rd["id"]);Check(!rd.Read(),"Multiple rows returned");return id;
        }
    }
    static void Log(string s){Console.WriteLine(s);File.AppendAllText(Path.Combine(Dir,"patch-notes-repair-result.log"),DateTime.UtcNow.ToString("o")+" "+s+Environment.NewLine);}
    static int Main(){
        int exit=1;string stage="CONNECT";
        try{
            Console.Title="Albetros - Verify Character and Repair Patch Notes";
            Console.Write("MySQL root password (hidden): ");string secret=Secret();
            var cs=new MySqlConnectionStringBuilder{Server="127.0.0.1",Port=3306,UserID="root",Password=secret,Database=Schema,SslMode=MySqlSslMode.Required,Pooling=false,ConnectionTimeout=5};
            using(var c=new MySqlConnection(cs.ConnectionString)){
                c.Open();secret=null;cs.Password="";
                stage="VERIFY";
                Check(Convert.ToString(Scalar(c,"SELECT DATABASE()"))==Schema,"Unexpected schema");
                Check(Convert.ToInt32(Scalar(c,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE()"))==42,"Unexpected schema table count");
                Check(Convert.ToInt32(Scalar(c,"SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema=DATABASE()"))==19,"Unexpected routine count");
                string mode=Convert.ToString(Scalar(c,"SELECT @@SESSION.sql_mode"));
                Check(mode.Split(',').ContainsValue("ONLY_FULL_GROUP_BY"),"Strict SQL mode missing");
                using(var cmd=new MySqlCommand("SELECT UID,Name,Profession1,Reborns,Map,X,Y FROM Characters WHERE UID=@uid",c)){
                    cmd.Parameters.AddWithValue("@uid",10000042u);
                    using(var rd=cmd.ExecuteReader()){
                        Check(rd.Read(),"Test character not found");
                        Check(Convert.ToUInt32(rd["UID"])==10000042&&Convert.ToString(rd["Name"])=="test1"&&Convert.ToInt32(rd["Profession1"])==10&&Convert.ToInt32(rd["Reborns"])==0,"Test character mismatch");
                        Log("CHARACTER_DB_READBACK PASS; UID=10000042 name=test1 profession=10 reborns=0 map="+rd["Map"]+" x="+rd["X"]+" y="+rd["Y"]);
                        Check(!rd.Read(),"Duplicate character rows");
                    }
                }
                uint expected=ReadId(c,Query);string old,oldMode,definition,security;
                using(var cmd=new MySqlCommand("SHOW CREATE PROCEDURE GetLatestPatchNotesVersion",c))using(var rd=cmd.ExecuteReader()){
                    Check(rd.Read(),"Routine not found");old=Convert.ToString(rd["Create Procedure"]);oldMode=Convert.ToString(rd["sql_mode"]);
                }
                using(var cmd=new MySqlCommand("SELECT ROUTINE_DEFINITION, SECURITY_TYPE FROM information_schema.routines WHERE routine_schema=DATABASE() AND routine_name=@name AND routine_type='PROCEDURE'",c)){
                    cmd.Parameters.AddWithValue("@name",Name);
                    using(var rd=cmd.ExecuteReader()){Check(rd.Read(),"Missing routine metadata");definition=Convert.ToString(rd[0]);security=Convert.ToString(rd[1]);}
                }
                Check(security=="INVOKER","Unexpected security type");
                Check(oldMode.Split(',').ContainsValue("ONLY_FULL_GROUP_BY"),"Original routine strict mode not present");
                if(Normalize(definition)==Normalize(Query)){
                    Check(ReadId(c,"CALL GetLatestPatchNotesVersion()")==expected,"Routine readback mismatch");Log("PATCH_ROUTINE PASS; already repaired");return 0;
                }
                Check(Normalize(definition)=="begin select * from patch_notes group by version order by version desc, order asc limit 1; end","Unexpected routine definition");
                Check(old.Length>0,"Cannot preserve original definition");
                Console.WriteLine("Replace only the patch note procedure in the local validation database? Type YES:");
                Check(String.Equals(Console.ReadLine(),"YES",StringComparison.OrdinalIgnoreCase),"Cancelled");
                stage="BACKUP";
                string backup=Path.Combine(Dir,"patch-notes-routine-original.sql");
                Check(!File.Exists(backup),"Backup already exists; review before retry");
                File.WriteAllText(backup,"-- Original sql_mode: "+oldMode+Environment.NewLine+old+Environment.NewLine,new UTF8Encoding(false));
                Check(File.ReadAllText(backup).Contains(old),"Backup verification failed");
                stage="REPLACE";
                Exec(c,"DROP PROCEDURE GetLatestPatchNotesVersion");
                try{
                    Exec(c,Create);
                    stage="READBACK";
                    Check(ReadId(c,"CALL GetLatestPatchNotesVersion()")==expected,"Routine readback mismatch");
                    Check(Convert.ToString(Scalar(c,"SELECT @@SESSION.sql_mode"))==mode,"SQL mode changed");
                    Check(Convert.ToInt32(Scalar(c,"SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema=DATABASE()"))==19,"Routine count changed");
                    Check(Convert.ToString(Scalar(c,"SELECT SECURITY_TYPE FROM information_schema.routines WHERE routine_schema=DATABASE() AND routine_name='GetLatestPatchNotesVersion'"))=="INVOKER","Security type changed");
                    Log("PATCH_ROUTINE PASS; strict SQL mode retained; routine count=19");exit=0;
                }catch{
                    try{
                        Exec(c,"DROP PROCEDURE IF EXISTS GetLatestPatchNotesVersion");
                        using(var cmd=new MySqlCommand("SET SESSION sql_mode=@mode",c)){cmd.Parameters.AddWithValue("@mode",oldMode);cmd.ExecuteNonQuery();}
                        Exec(c,old);
                        using(var cmd=new MySqlCommand("SET SESSION sql_mode=@mode",c)){cmd.Parameters.AddWithValue("@mode",mode);cmd.ExecuteNonQuery();}
                        Log("ROLLBACK RESTORED ORIGINAL ROUTINE");
                    }catch{Log("ROLLBACK FAILED; original DDL saved locally");}
                    throw;
                }
            }
        }catch(Exception e){Log("REPAIR_STOPPED stage="+stage+" type="+e.GetType().Name);}
        finally{Console.WriteLine("Press Enter to close.");Console.ReadLine();}
        return exit;
    }
    static bool ContainsValue(this string[] values,string target){foreach(string value in values)if(value==target)return true;return false;}
}
