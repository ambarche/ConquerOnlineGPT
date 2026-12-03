using System;
using System.Data;
using System.IO;
using System.Text;
using MySql.Data.MySqlClient;
using NHibernate;
using Albetros.Core.Database.Domain;
using Albetros.Core.Database.Repositories;

internal static class OrmReadOnlyCheck
{
    private static string stage = "initial";
    private static string ReadSecret()
    {
        var b = new StringBuilder();
        while (true)
        {
            var k = Console.ReadKey(true);
            if (k.Key == ConsoleKey.Enter) { Console.WriteLine(); return b.ToString(); }
            if (k.Key == ConsoleKey.Backspace) { if (b.Length > 0) b.Length--; continue; }
            if (!char.IsControl(k.KeyChar)) b.Append(k.KeyChar);
        }
    }

    public static int Main(string[] args)
    {
        if (args.Length != 1 || args[0] != "--orm-check") return 1;
        ISessionFactory factory = null;
        int count = 0;
        try
        {
            Console.WriteLine("Read-only ORM check; no Game/Login startup or data writes.");
            Console.Write("Use existing dedicated recovery account? Type YES: ");
            if (Console.ReadLine() != "YES") return 1;
            stage = "credentials";
            string password = ReadSecretPrompt();
            if (String.IsNullOrEmpty(password)) throw new InvalidOperationException();
            var connection = new MySqlConnectionStringBuilder
            {
                Server = "127.0.0.1", Port = 3306, Database = "albetros_recovery_task02_20261129",
                UserID = "albetros_recovery_local", Password = password,
                SslMode = MySqlSslMode.Required, Pooling = false, ConnectionTimeout = 5
            };
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            stage = "configuration";
            var config = new System.Xml.XmlDocument { XmlResolver = null };
            config.Load(Environment.MachineName + ".cfg.xml");
            var settings = config.SelectNodes("//*[local-name()='property']");
            if (settings.Count != 4) throw new InvalidOperationException();
            var expected = new System.Collections.Generic.Dictionary<string,string> {
                {"connection.driver_class","NHibernate.Driver.MySqlDataDriver"},
                {"dialect","NHibernate.Dialect.MySQLDialect"},
                {"proxyfactory.factory_class","NHibernate.ByteCode.LinFu.ProxyFactoryFactory, NHibernate.ByteCode.LinFu"},
                {"connection.release_mode","on_close"}
            };
            foreach (System.Xml.XmlElement item in settings)
            {
                string value;
                var key = item.GetAttribute("name");
                if (!expected.TryGetValue(key, out value) || value != item.InnerText) throw new InvalidOperationException();
                expected.Remove(key);
            }
            if (expected.Count != 0) throw new InvalidOperationException();
            Environment.SetEnvironmentVariable("ALBETROS_LOCAL_DB_PASSWORD", password);
            Environment.SetEnvironmentVariable("ALBETROS_LOCAL_DB_CONNECTION", connection.ConnectionString);
            stage = "factory";
            if (!NHibernateHelper.BuildSessionFactory()) throw new InvalidOperationException();
            stage = "session";
            using (var session = NHibernateHelper.OpenSession())
            {
                factory = session.SessionFactory;
                session.FlushMode = FlushMode.Never;
                stage = "connection";
                var db = session.Connection;
                if (!(db is MySqlConnection) || db.GetType().Assembly.GetName().Version.ToString() != "26.10.0.0")
                    throw new InvalidOperationException();
                using (var cmd = db.CreateCommand())
                {
                    cmd.CommandText = "SET SESSION TRANSACTION READ ONLY";
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = "SELECT @@session.transaction_read_only";
                    if (Convert.ToInt32(cmd.ExecuteScalar()) != 1) throw new InvalidOperationException();
                }
                stage = "patch_notes.read";
                using (var tx = session.BeginTransaction())
                {
                    var rows = session.CreateSQLQuery("SELECT id, `timestamp`, version, `order`, notes FROM patch_notes LIMIT 32")
                        .AddEntity(typeof(DbPatchInfo)).List<DbPatchInfo>();
                    if (rows.Count < 1 || rows.Count > 32) throw new InvalidOperationException();
                    foreach (var row in rows)
                        if (row == null || row.Id == 0 || row.Text == null) throw new InvalidOperationException();
                    tx.Rollback();
                    count = rows.Count;
                }
            }
            stage = "factory.dispose";
            factory.Dispose();
            factory = null;
            Console.WriteLine("NHIBERNATE_CHECK_PASS patch_notes_rows=" + count + " (read-only; no server startup)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("NHIBERNATE_CHECK_FAIL stage=" + stage + " type=" + ex.GetType().Name);
            for (Exception e = ex; e != null; e = e.InnerException)
            {
                var mysql = e as MySqlException;
                if (mysql != null) { Console.Error.WriteLine("mysql_number=" + mysql.Number); break; }
            }
            return 1;
        }
        finally
        {
            Environment.SetEnvironmentVariable("ALBETROS_LOCAL_DB_PASSWORD", null);
            Environment.SetEnvironmentVariable("ALBETROS_LOCAL_DB_CONNECTION", null);
            if (factory != null) { try { factory.Dispose(); } catch { /* preserve original failure */ } }
        }
    }
    private static string ReadSecretPrompt()
    {
        Console.Write("Enter existing recovery password locally: ");
        return ReadSecret();
    }
}