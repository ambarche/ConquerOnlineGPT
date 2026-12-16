// Isolated CP03 account provisioning. Never sends game passwords in SQL text.
using System;
using System.Data;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using MySql.Data.MySqlClient;

internal static class Cp03TestAccount
{
    const string Schema="ce_cp03_native5987_test", User="ce_cp03_local", Name="cp03test";
    const string InsertSql="INSERT INTO accounts (username,password,Permission,Timestamp) VALUES (@name,LOWER(HEX(RANDOM_BYTES(8))),1,0)";
    static bool Valid(string s){return s!=null && Regex.IsMatch(s,@"\A[a-f0-9]{16}\z");}
    static void Need(bool ok,string code){if(!ok)throw new InvalidOperationException(code);}
    static string Secret(string label)
    {
        Console.Write(label+": ");var value=new StringBuilder();
        while(true){var key=Console.ReadKey(true);if(key.Key==ConsoleKey.Enter)break;
            if(key.Key==ConsoleKey.Backspace){if(value.Length>0)value.Length--;}
            else if(!Char.IsControl(key.KeyChar)&&value.Length<128)value.Append(key.KeyChar);}
        Console.WriteLine();return value.ToString();
    }
    static object Scalar(MySqlConnection c,MySqlTransaction t,string sql)
    {
        using(var q=new MySqlCommand(sql,c,t)){
            q.CommandTimeout=10;if(sql.Contains("@name"))q.Parameters.Add("@name",MySqlDbType.VarChar,16).Value=Name;
            return q.ExecuteScalar();}
    }
    static long Count(MySqlConnection c,MySqlTransaction t,string sql){return Convert.ToInt64(Scalar(c,t,sql));}
    static void PortsFree()
    {
        foreach(var e in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
            Need(e.Port!=5816&&e.Port!=9959&&e.Port!=9960,"PORT_IN_USE");
    }
    static MySqlConnection Connect(string identity,string secret)
    {
        Need(identity==User||identity=="root","DB_USER_REJECTED");
        Need(!String.IsNullOrEmpty(secret),"CREDENTIAL_REQUIRED");
        var c=new MySqlConnection(new MySqlConnectionStringBuilder{
            Server="127.0.0.1",Port=3306,Database=Schema,UserID=identity,Password=secret,
            SslMode=MySqlSslMode.Required,Pooling=false,ConnectionTimeout=5}.ConnectionString);
        try{c.Open();return c;}catch{c.Dispose();throw;}
    }
    static void Validate(MySqlConnection c,bool admin)
    {
        string identity=Convert.ToString(Scalar(c,null,"SELECT CURRENT_USER()"));
        Need(admin?Regex.IsMatch(identity,@"\Aroot@(?:localhost|127\.0\.0\.1)\z"):identity==User+"@127.0.0.1","DB_IDENTITY_MISMATCH");
        Need(Convert.ToString(Scalar(c,null,"SELECT CONCAT(DATABASE(),'|',CURRENT_ROLE())"))==Schema+"|NONE","DB_SCOPE_MISMATCH");
        using(var q=new MySqlCommand("SHOW SESSION STATUS LIKE 'Ssl_cipher'",c))
        using(var rd=q.ExecuteReader())Need(rd.Read()&&!String.IsNullOrEmpty(rd.GetString(1)),"TLS_REQUIRED");
        // Do not change or bypass audit policy; general/slow log SQL contains no game secret.
        Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.plugins WHERE PLUGIN_TYPE='AUDIT' AND PLUGIN_STATUS='ACTIVE'")==0,"SQL_AUDIT_LOGGING_UNVERIFIED");
        Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_type='BASE TABLE'")==42,"SCHEMA_TABLE_COUNT_MISMATCH");
        Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema=DATABASE() AND routine_type='PROCEDURE'")==19,"SCHEMA_ROUTINE_COUNT_MISMATCH");
        Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='characters' AND ((column_name='Language' AND data_type='varchar' AND character_maximum_length=8 AND is_nullable='NO' AND column_default='xxx') OR (column_name='Donation' AND column_type='bigint' AND is_nullable='NO' AND column_default='0'))")==2,"CHARACTER_SCHEMA_MISMATCH");
        Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name='accounts' AND engine='InnoDB'")==1,"ACCOUNT_ENGINE_MISMATCH");
        if(admin)Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.triggers WHERE trigger_schema=DATABASE() AND event_object_table='accounts'")==0,"ACCOUNT_TRIGGER_REVIEW_REQUIRED");
    }
    static long Existing(MySqlConnection c,MySqlTransaction t)
    {
        Need(Count(c,t,"SELECT COUNT(*) FROM accounts WHERE BINARY username<>BINARY @name")==0,"NONEMPTY_TEST_REALM_REVIEW_REQUIRED");
        long existing=Count(c,t,"SELECT COUNT(*) FROM accounts WHERE BINARY username=BINARY @name");
        Need(existing<=1,"DUPLICATE_TEST_ACCOUNT");return existing;
    }
    static bool Create(MySqlConnection c)
    {
        PortsFree();
        // Binary logs can contain the complete legacy account row. Only a
        // dedicated provisioning session with binlogging already off may write.
        Need(Count(c,null,"SELECT @@global.log_bin * @@session.sql_log_bin")==0,"BINARY_LOG_SESSION_NOT_ISOLATED");
        using(var tx=c.BeginTransaction(IsolationLevel.Serializable)){
            bool created=Existing(c,tx)==0;
            if(created){
                Need(Count(c,tx,"SELECT COUNT(*) FROM characters")==0,"ORPHAN_CHARACTER_REVIEW_REQUIRED");
                using(var q=new MySqlCommand(InsertSql,c,tx)){
                    q.Parameters.Add("@name",MySqlDbType.VarChar,16).Value=Name;
                    Need(q.ExecuteNonQuery()==1,"ACCOUNT_INSERT_FAILED");}
            }
            Need(Count(c,tx,"SELECT COUNT(*) FROM accounts WHERE BINARY username=BINARY @name AND Permission=1 AND UID>0 AND CHAR_LENGTH(password)=16 AND REGEXP_LIKE(password,'^[a-f0-9]{16}$','c')")==1,"ACCOUNT_IDENTITY_OR_FORMAT_MISMATCH");
            Need(Count(c,tx,"SELECT COUNT(*) FROM accounts WHERE UID=(SELECT UID FROM accounts WHERE BINARY username=BINARY @name LIMIT 1)")==1,"ACCOUNT_UID_NOT_UNIQUE");
            tx.Commit();return created;
        }
    }
    static int Main(string[] args)
    {
        if(args.Length==1&&args[0]=="--self-test"){
            Need(Valid("0123456789abcdef")&&Valid("ffffffffffffffff"),"FIXTURE_FAILED");
            Need(!Valid("short")&&!Valid("0123456789abcdeg")&&!Valid("0123456789ABCDEF")&&!Valid("0123456789abcdef\n"),"FIXTURE_FAILED");
            Need(InsertSql.Contains("RANDOM_BYTES(8)")&&!InsertSql.Contains("@password"),"FIXTURE_FAILED");
            Console.WriteLine("ACCOUNT_POLICY_FIXTURE_PASS:7");return 0;}
        if(args.Length!=1||args[0]!="--provision"||Console.IsInputRedirected||Console.IsOutputRedirected){Console.WriteLine("INTERACTIVE_PROVISION_REQUIRED");return 2;}
        string secret=null,gamePassword=null;
        try{
            PortsFree();secret=Secret("Existing isolated ce_cp03_local password");
            using(var c=Connect(User,secret)){
                secret=null;Validate(c,false);
                bool created=false;
                if(Existing(c,null)==0){
                    if(Count(c,null,"SELECT @@global.log_bin * @@session.sql_log_bin")!=0){
                        Console.WriteLine("Binary logging is active. One-time local admin session required for isolated account creation; global settings unchanged.");
                        secret=Secret("MySQL root password (local only)");
                        using(var admin=Connect("root",secret)){
                            secret=null;Validate(admin,true);
                            Need(Convert.ToString(Scalar(admin,null,"SELECT @@server_uuid"))==Convert.ToString(Scalar(c,null,"SELECT @@server_uuid")),"DB_SERVER_MISMATCH");
                            // Scope only this disposable account insertion. Do not
                            // change server-wide logging, grants or other sessions.
                            using(var q=new MySqlCommand("SET SESSION sql_log_bin=0",admin))q.ExecuteNonQuery();
                            created=Create(admin);
                        }
                    }else created=Create(c);
                }
                using(var tx=c.BeginTransaction(IsolationLevel.Serializable)){
                    Need(Existing(c,tx)==1,"ACCOUNT_READBACK_MISSING");
                    Need(Count(c,tx,"SELECT COUNT(*) FROM accounts WHERE BINARY username=BINARY @name AND Permission=1 AND UID>0")==1,"ACCOUNT_IDENTITY_MISMATCH");
                    gamePassword=Convert.ToString(Scalar(c,tx,"SELECT password FROM accounts WHERE BINARY username=BINARY @name"));
                    Need(Valid(gamePassword),"EXISTING_ACCOUNT_FORMAT_REVIEW_REQUIRED");
                    Need(Count(c,tx,"SELECT COUNT(*) FROM accounts WHERE UID=(SELECT UID FROM accounts WHERE BINARY username=BINARY @name LIMIT 1)")==1,"ACCOUNT_UID_NOT_UNIQUE");
                    tx.Commit();
                }
                Console.WriteLine("Username: "+Name);
                Console.WriteLine("Disposable game password (local console only): "+gamePassword);
                Console.WriteLine("Save privately; do not paste the password or screenshot into chat.");
                Console.WriteLine(created?"ACCOUNT_PROVISION_PASS:CREATED:cp03test":"ACCOUNT_PROVISION_PASS:EXISTS:cp03test");
            }
            return 0;
        }catch(MySqlException e){Console.WriteLine("MYSQL_ERROR_"+e.Number);return 1;}
        catch(InvalidOperationException e){Console.WriteLine(Regex.IsMatch(e.Message??"",@"\A[A-Z][A-Z0-9_]+\z")?e.Message:"ACCOUNT_PROVISION_FAILED");return 1;}
        catch(Exception){Console.WriteLine("ACCOUNT_PROVISION_FAILED");return 1;}
        finally{secret=null;gamePassword=null;}
    }
}
