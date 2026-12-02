using System;
using System.Data;
using MySql.Data.MySqlClient;
namespace MySqlHandler
{
    // Retain the existing MySql.Data connector, never the legacy handler.
    internal sealed class ConnectorProvider : IProvider
    {
        readonly string connectionString;
        internal ConnectorProvider(MySqlArgument a)
        {
            if(a.Host!="127.0.0.1"||a.Database!="albetros_recovery_task02_20261129"||a.User!="albetros_recovery_local"||string.IsNullOrEmpty(a.Password))
                throw new InvalidOperationException("Unqualified recovery DB scope.");
            var b=new MySqlConnectionStringBuilder{Server=a.Host,Database=a.Database,UserID=a.User,Password=a.Password,Port=3306,SslMode=MySqlSslMode.Required,ConnectionTimeout=10,DefaultCommandTimeout=30};
            connectionString=b.ConnectionString;
        }
        MySql.Data.MySqlClient.MySqlCommand Command(MySqlConnection c,Query q)
        {
            var cmd=c.CreateCommand();cmd.CommandText=q.Text;
            foreach(var p in q.Parameters)cmd.Parameters.AddWithValue(p.Key,p.Value);
            return cmd;
        }
        public int Write(Query q){using(var c=new MySqlConnection(connectionString)){c.Open();using(var cmd=Command(c,q))return cmd.ExecuteNonQuery();}}
        public DataTable Read(Query q){using(var c=new MySqlConnection(connectionString)){c.Open();using(var cmd=Command(c,q))using(var r=cmd.ExecuteReader()){var t=new DataTable();t.Load(r);return t;}}}
    }
}
