// Isolated CP03 Native5987 test account provisioner. Never used on the active realm.
using System;
using System.Data;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using MySql.Data.MySqlClient;

internal static class Cp03TestAccount
{
    const string Schema = "ce_cp03_native5987_test", User = "ce_cp03_local", Name = "cp03test";
    static bool Valid(string s) { return s != null && Regex.IsMatch(s, @"\A[A-Za-z0-9]{12,16}\z"); }
    static void Need(bool ok, string code) { if (!ok) throw new InvalidOperationException(code); }
    static string Secret(string label)
    {
        Console.Write(label + ": ");
        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace) { if (value.Length > 0) value.Length--; }
            else if (!Char.IsControl(key.KeyChar) && value.Length < 128) value.Append(key.KeyChar);
        }
        Console.WriteLine();
        return value.ToString();
    }
    static object Scalar(MySqlConnection c, MySqlTransaction t, string sql, string password = null)
    {
        using (var q = new MySqlCommand(sql, c, t))
        {
            q.CommandTimeout = 10;
            if (sql.Contains("@name")) q.Parameters.Add("@name", MySqlDbType.VarChar,16).Value = Name;
            if (sql.Contains("@password")) q.Parameters.Add("@password", MySqlDbType.VarChar,16).Value = password;
            return q.ExecuteScalar();
        }
    }
    static long Count(MySqlConnection c, MySqlTransaction t, string sql, string password = null)
    { return Convert.ToInt64(Scalar(c,t,sql,password)); }
    static void PortsFree()
    {
        foreach (var e in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
            Need(e.Port != 5816 && e.Port != 9959 && e.Port != 9960,"PORT_IN_USE");
    }
    static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--self-test")
        {
            Need(Valid("TestOnly1234") && Valid("TestOnly12345678"),"FIXTURE_FAILED");
            Need(!Valid("short") && !Valid("TestOnly123456789") && !Valid("Test Only1234") && !Valid("TestOnly1234\n"),"FIXTURE_FAILED");
            Console.WriteLine("ACCOUNT_POLICY_FIXTURE_PASS:6"); return 0;
        }
        if (args.Length != 1 || args[0] != "--provision" || Console.IsInputRedirected)
        { Console.WriteLine("INTERACTIVE_PROVISION_REQUIRED"); return 2; }
        string dbPassword = null, password = null;
        try
        {
            PortsFree();
            dbPassword = Secret("Existing isolated ce_cp03_local password");
            password = Secret("Disposable game password (12-16 letters/digits)");
            Need(Valid(password),"GAME_PASSWORD_FORMAT_REJECTED");
            Need(!String.Equals(dbPassword,password,StringComparison.Ordinal),"PASSWORD_REUSE_REJECTED");
            Need(String.Equals(password,Secret("Confirm disposable game password"),StringComparison.Ordinal),"PASSWORD_CONFIRMATION_MISMATCH");
            using (var c = new MySqlConnection(new MySqlConnectionStringBuilder {
                Server="127.0.0.1",Port=3306,Database=Schema,UserID=User,Password=dbPassword,
                SslMode=MySqlSslMode.Required,Pooling=false,ConnectionTimeout=5
            }.ConnectionString))
            {
                c.Open(); dbPassword = null;
                Need(Convert.ToString(Scalar(c,null,"SELECT CONCAT(CURRENT_USER(),'|',DATABASE(),'|',CURRENT_ROLE())")) == User+"@127.0.0.1|"+Schema+"|NONE","DB_IDENTITY_MISMATCH");
                using(var q=new MySqlCommand("SHOW SESSION STATUS LIKE 'Ssl_cipher'",c))
                using(var rd=q.ExecuteReader()) Need(rd.Read() && !String.IsNullOrEmpty(rd.GetString(1)),"TLS_REQUIRED");
                Need(Count(c,null,"SELECT @@global.general_log + @@global.slow_query_log") == 0,"SQL_TEXT_LOGGING_ENABLED");
                Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.plugins WHERE PLUGIN_TYPE='AUDIT' AND PLUGIN_STATUS='ACTIVE'") == 0,"SQL_AUDIT_LOGGING_UNVERIFIED");
                Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND TABLE_TYPE='BASE TABLE'") == 42,"SCHEMA_TABLE_COUNT_MISMATCH");
                Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema=DATABASE() AND ROUTINE_TYPE='PROCEDURE'") == 19,"SCHEMA_ROUTINE_COUNT_MISMATCH");
                Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='characters' AND ((column_name='Language' AND data_type='varchar' AND character_maximum_length=8 AND is_nullable='NO' AND column_default='xxx') OR (column_name='Donation' AND column_type='bigint' AND is_nullable='NO' AND column_default='0'))") == 2,"CHARACTER_SCHEMA_MISMATCH");
                Need(Count(c,null,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name='accounts' AND engine='InnoDB'") == 1,"ACCOUNT_ENGINE_MISMATCH");
                PortsFree();
                using (var tx=c.BeginTransaction(IsolationLevel.Serializable))
                {
                    Need(Count(c,tx,"SELECT COUNT(*) FROM accounts WHERE username<>@name")==0,"NONEMPTY_TEST_REALM_REVIEW_REQUIRED");
                    long existing=Count(c,tx,"SELECT COUNT(*) FROM accounts WHERE username=@name");
                    Need(existing<=1,"DUPLICATE_TEST_ACCOUNT");
                    if(existing==0)
                    {
                        Need(Count(c,tx,"SELECT COUNT(*) FROM characters")==0,"ORPHAN_CHARACTER_REVIEW_REQUIRED");
                        using(var q=new MySqlCommand("INSERT INTO accounts (username,password,Permission,Timestamp) VALUES (@name,@password,1,0)",c,tx))
                        {
                            q.Parameters.Add("@name",MySqlDbType.VarChar,16).Value=Name;
                            q.Parameters.Add("@password",MySqlDbType.VarChar,16).Value=password;
                            Need(q.ExecuteNonQuery()==1,"ACCOUNT_INSERT_FAILED");
                        }
                    }
                    Need(Count(c,tx,"SELECT COUNT(*) FROM accounts WHERE BINARY username=BINARY @name AND BINARY password=BINARY @password AND Permission=1 AND UID>0",password)==1,"ACCOUNT_IDENTITY_OR_PASSWORD_MISMATCH");
                    Need(Count(c,tx,"SELECT COUNT(*) FROM accounts WHERE UID=(SELECT UID FROM accounts WHERE username=@name LIMIT 1)")==1,"ACCOUNT_UID_NOT_UNIQUE");
                    tx.Commit();
                    Console.WriteLine(existing==0?"ACCOUNT_PROVISION_PASS:CREATED:cp03test":"ACCOUNT_PROVISION_PASS:EXISTS:cp03test");
                }
            }
            return 0;
        }
        catch(MySqlException e){Console.WriteLine("MYSQL_ERROR_"+e.Number);return 1;}
        catch(InvalidOperationException e){Console.WriteLine(Regex.IsMatch(e.Message??"",@"\A[A-Z][A-Z0-9_]+\z")?e.Message:"ACCOUNT_PROVISION_FAILED");return 1;}
        catch(Exception){Console.WriteLine("ACCOUNT_PROVISION_FAILED");return 1;}
        finally{dbPassword=null;password=null;}
    }
}
