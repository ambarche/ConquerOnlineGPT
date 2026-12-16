// CP03 account creation: SQL stores only a noncredential marker; the actual game
// password is DPAPI CurrentUser protected outside the database and repository.
using System;
using System.IO;
using System.Data;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using MySql.Data.MySqlClient;

internal static class Cp03TestAccount
{
    const string Schema=Cp03LocalGameCredential.Schema, User=Cp03LocalGameCredential.DbUser, Name=Cp03LocalGameCredential.Account;
    const string InsertSql="INSERT INTO accounts (username,password,Permission,Timestamp) VALUES (@name,"+Cp03LocalGameCredential.MarkerSql+",1,0)";
    static void Need(bool ok,string code){if(!ok)throw new InvalidOperationException(code);}
    static string Secret(string label)
    {
        Console.Write(label+": ");var value=new StringBuilder();
        while(true){
            var key=Console.ReadKey(true);if(key.Key==ConsoleKey.Enter)break;
            if(key.Key==ConsoleKey.Backspace){if(value.Length>0){value.Length--;Console.Write("\b \b");}}
            else if(!Char.IsControl(key.KeyChar)&&value.Length<128){value.Append(key.KeyChar);Console.Write("*");}
        }
        Console.WriteLine();return value.ToString();
    }
    static string NewGamePassword()
    {
        for(int i=0;i<3;i++){
            string value=Secret("New cp03test game password (12-16 English letters/digits)");
            if(!Cp03LocalGameCredential.Valid(value)){Console.WriteLine("GAME_PASSWORD_FORMAT_REJECTED; try again");continue;}
            if(!String.Equals(value,Secret("Confirm new game password"),StringComparison.Ordinal)){Console.WriteLine("PASSWORD_CONFIRMATION_MISMATCH; try again");continue;}
            return value;
        }
        throw new InvalidOperationException("GAME_PASSWORD_FORMAT_OR_CONFIRMATION_REJECTED");
    }
    static object Scalar(MySqlConnection c,MySqlTransaction t,string sql)
    {
        using(var q=new MySqlCommand(sql,c,t)){
            q.CommandTimeout=10;if(sql.Contains("@name"))q.Parameters.Add("@name",MySqlDbType.VarChar,16).Value=Name;
            return q.ExecuteScalar();
        }
    }
    static long Count(MySqlConnection c,MySqlTransaction t,string sql){return Convert.ToInt64(Scalar(c,t,sql));}
    static void PortsFree()
    {
        foreach(var e in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
            Need(e.Port!=5816&&e.Port!=9959&&e.Port!=9960,"PORT_IN_USE");
    }
    static void Validate(MySqlConnection c)
    {
        Need(Convert.ToString(Scalar(c,null,"SELECT CONCAT(CURRENT_USER(),'|',DATABASE(),'|',CURRENT_ROLE())"))==User+"@127.0.0.1|"+Schema+"|NONE","DB_IDENTITY_MISMATCH");
        using(var q=new MySqlCommand("SHOW SESSION STATUS LIKE 'Ssl_cipher'",c))
        using(var rd=q.ExecuteReader())Need(rd.Read()&&!String.IsNullOrEmpty(rd.GetString(1)),"TLS_REQUIRED");
        Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_type='BASE TABLE'")==42,"SCHEMA_TABLE_COUNT_MISMATCH");
        Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema=DATABASE() AND routine_type='PROCEDURE'")==19,"SCHEMA_ROUTINE_COUNT_MISMATCH");
        Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='characters' AND ((column_name='Language' AND data_type='varchar' AND character_maximum_length=8 AND is_nullable='NO' AND column_default='xxx') OR (column_name='Donation' AND column_type='bigint' AND is_nullable='NO' AND column_default='0'))")==2,"CHARACTER_SCHEMA_MISMATCH");
        Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name='accounts' AND engine='InnoDB'")==1,"ACCOUNT_ENGINE_MISMATCH");
        // No logging settings are read, changed or bypassed. SQL sees a fixed
        // noncredential marker; even row/statement audit logs cannot contain the game secret.
    }
    static long Existing(MySqlConnection c,MySqlTransaction t)
    {
        Need(Count(c,t,"SELECT COUNT(*) FROM accounts WHERE BINARY username<>BINARY @name")==0,"NONEMPTY_TEST_REALM_REVIEW_REQUIRED");
        long existing=Count(c,t,"SELECT COUNT(*) FROM accounts WHERE BINARY username=BINARY @name");
        Need(existing<=1,"DUPLICATE_TEST_ACCOUNT");return existing;
    }
    static uint ReadIdentity(MySqlConnection c,MySqlTransaction t)
    {
        Need(Count(c,t,"SELECT COUNT(*) FROM accounts WHERE BINARY username=BINARY @name AND Permission=1 AND UID>0")==1,"ACCOUNT_IDENTITY_MISMATCH");
        Need(Count(c,t,"SELECT COUNT(*) FROM accounts WHERE BINARY username=BINARY @name AND BINARY password=BINARY "+Cp03LocalGameCredential.MarkerSql)==1,"ACCOUNT_MARKER_MISMATCH");
        uint uid=Convert.ToUInt32(Scalar(c,t,"SELECT UID FROM accounts WHERE BINARY username=BINARY @name"));
        Need(Count(c,t,"SELECT COUNT(*) FROM accounts WHERE UID=(SELECT UID FROM accounts WHERE BINARY username=BINARY @name LIMIT 1)")==1,"ACCOUNT_UID_NOT_UNIQUE");
        return uid;
    }
    static int SelfTest()
    {
        string dir=Path.Combine(Path.GetTempPath(),"CE-CP03-Fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,Cp03LocalGameCredential.FileName);
        const string sample="FixtureOnly1234";
        const string conn="Server=127.0.0.1;Port=3306;Database=ce_cp03_native5987_test;User ID=ce_cp03_local;Password=FixtureOnly;SslMode=Required";
        try{
            Need(Cp03LocalGameCredential.Valid(sample)&&!Cp03LocalGameCredential.Valid("short"),"FIXTURE_FAILED");
            Need(!Cp03LocalGameCredential.Valid("Fixture Only1234")&&!Cp03LocalGameCredential.Valid("FixtureOnly12345xx"),"FIXTURE_FAILED");
            Need(InsertSql.Contains(Cp03LocalGameCredential.MarkerSql)&&!InsertSql.Contains("@password")&&!InsertSql.Contains(sample),"FIXTURE_FAILED");
            Need(Cp03LocalGameCredential.Marker[0]>127,"FIXTURE_FAILED");
            File.WriteAllLines(Path.Combine(dir,"cp03-db-scope.cfg"),new[]{"schema="+Schema,"user="+User,"deny=5310,albetros_recovery_task02_20261129"});
            Need(Cp03LocalGameCredential.Read(path,17)==null,"FIXTURE_FAILED");
            Cp03LocalGameCredential.WriteNew(path,17,sample);
            Need(Cp03LocalGameCredential.Read(path,17)==sample,"FIXTURE_FAILED");
            Need(Cp03LocalGameCredential.Read(path,18)==null,"FIXTURE_FAILED");
            Need(Cp03LocalGameCredential.ResolveNative(Name,Cp03LocalGameCredential.Marker,17,1,dir,conn)==sample,"FIXTURE_FAILED");
            Need(Cp03LocalGameCredential.ResolveNative(Name,Cp03LocalGameCredential.Marker,17,2,dir,conn)==null,"FIXTURE_FAILED");
            Need(Cp03LocalGameCredential.ResolveNative(Name,"not-marker",17,1,dir,conn)==null,"FIXTURE_FAILED");
            Need(Cp03LocalGameCredential.ResolveNative(Name,Cp03LocalGameCredential.Marker,17,1,dir,conn.Replace(Schema,"5310"))==null,"FIXTURE_FAILED");
            Need(Cp03LocalGameCredential.ResolveNative("other",Cp03LocalGameCredential.Marker,17,1,dir,conn)==null,"FIXTURE_FAILED");
            Need(Cp03LocalGameCredential.ResolveNative("other","ordinary",17,1,dir,conn)=="ordinary","FIXTURE_FAILED");
            File.Delete(Path.Combine(dir,"cp03-db-scope.cfg"));
            Need(Cp03LocalGameCredential.ResolveNative(Name,Cp03LocalGameCredential.Marker,17,1,dir,conn)==null,"FIXTURE_FAILED");
            Console.WriteLine("ACCOUNT_POLICY_FIXTURE_PASS:14");return 0;
        }finally{
            if(File.Exists(path))File.Delete(path);
            string cfg=Path.Combine(dir,"cp03-db-scope.cfg");if(File.Exists(cfg))File.Delete(cfg);
            Directory.Delete(dir);
        }
    }
    static int Main(string[] args)
    {
        string secret=null,password=null;
        try{
            if(args.Length==1&&args[0]=="--self-test")return SelfTest();
            if(args.Length!=2||args[0]!="--provision"||Console.IsInputRedirected||Console.IsOutputRedirected){Console.WriteLine("INTERACTIVE_PROVISION_REQUIRED");return 2;}
            string directory=Path.GetFullPath(args[1]);
            Need(Cp03LocalGameCredential.ScopeFileMatches(directory),"LOCAL_SCOPE_CONFIG_MISMATCH");
            string path=Path.Combine(directory,Cp03LocalGameCredential.FileName);
            PortsFree();secret=Secret("Existing isolated ce_cp03_local password");
            Need(!String.IsNullOrEmpty(secret),"DB_CREDENTIAL_REQUIRED");
            using(var c=new MySqlConnection(new MySqlConnectionStringBuilder{
                Server="127.0.0.1",Port=3306,Database=Schema,UserID=User,Password=secret,
                SslMode=MySqlSslMode.Required,Pooling=false,ConnectionTimeout=5}.ConnectionString)){
                c.Open();Validate(c);
                bool created=false;
                using(var tx=c.BeginTransaction(IsolationLevel.Serializable)){
                    created=Existing(c,tx)==0;
                    if(created){
                        Need(!File.Exists(path),"ORPHAN_LOCAL_CREDENTIAL_REVIEW_REQUIRED");
                        Need(Count(c,tx,"SELECT COUNT(*) FROM characters")==0,"ORPHAN_CHARACTER_REVIEW_REQUIRED");
                        password=NewGamePassword();
                        Need(!String.Equals(secret,password,StringComparison.Ordinal),"PASSWORD_REUSE_REJECTED");
                        PortsFree();
                        using(var q=new MySqlCommand(InsertSql,c,tx)){
                            q.Parameters.Add("@name",MySqlDbType.VarChar,16).Value=Name;
                            Need(q.ExecuteNonQuery()==1,"ACCOUNT_INSERT_FAILED");
                        }
                        uint uid=ReadIdentity(c,tx);
                        Cp03LocalGameCredential.WriteNew(path,uid,password);
                        Need(String.Equals(Cp03LocalGameCredential.Read(path,uid),password,StringComparison.Ordinal),"LOCAL_CREDENTIAL_READBACK_FAILED");
                    }else{
                        uint uid=ReadIdentity(c,tx);
                        password=Cp03LocalGameCredential.Read(path,uid);
                        Need(password!=null,"LOCAL_CREDENTIAL_MISSING_OR_WRONG_WINDOWS_USER");
                        Need(String.Equals(password,Secret("Existing cp03test game password"),StringComparison.Ordinal),"GAME_PASSWORD_CONFIRMATION_MISMATCH");
                    }
                    tx.Commit();
                }
                Console.WriteLine(created?"ACCOUNT_PROVISION_PASS:CREATED:cp03test":"ACCOUNT_PROVISION_PASS:EXISTS:cp03test");
            }
            return 0;
        }catch(MySqlException e){Console.WriteLine("MYSQL_ERROR_"+e.Number);return 1;}
        catch(InvalidOperationException e){Console.WriteLine(Regex.IsMatch(e.Message??"",@"\A[A-Z][A-Z0-9_]+\z")?e.Message:"ACCOUNT_PROVISION_FAILED");return 1;}
        catch(Exception){Console.WriteLine("ACCOUNT_PROVISION_FAILED");return 1;}
        finally{secret=null;password=null;}
    }
}
