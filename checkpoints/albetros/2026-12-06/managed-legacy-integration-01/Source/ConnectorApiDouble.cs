// Test-only API double. No MySql.Data reference or network implementation.
using System;
using System.Data;
using System.Data.Common;
namespace MySql.Data.MySqlClient
{
    public enum MySqlSslMode { Required }
    public sealed class MySqlConnectionStringBuilder
    {
        public string Server {get;set;} public string Database {get;set;}
        public string UserID {get;set;} public string Password {get;set;}
        public uint Port {get;set;} public MySqlSslMode SslMode {get;set;}
        public uint ConnectionTimeout {get;set;} public uint DefaultCommandTimeout {get;set;}
        public string ConnectionString
        {
            get {
                var b=new DbConnectionStringBuilder();
                b["Server"]=Server; b["Database"]=Database; b["User ID"]=UserID;
                b["Password"]=Password; b["Port"]=Port; b["SSL Mode"]=SslMode.ToString();
                b["Connection Timeout"]=ConnectionTimeout; b["Default Command Timeout"]=DefaultCommandTimeout;
                return b.ConnectionString;
            }
        }
    }
    public sealed class MySqlConnection : IDisposable
    {
        public static int Attempts;
        public MySqlConnection(string ignored) { Attempts++; throw new InvalidOperationException("Fixture cannot connect."); }
        public void Open(){throw new NotSupportedException();}
        public MySqlCommand CreateCommand(){throw new NotSupportedException();}
        public void Dispose(){}
    }
    public sealed class MySqlParameterCollection
    {
        public void AddWithValue(string k, object v){throw new NotSupportedException();}
    }
    public sealed class MySqlCommand : IDisposable
    {
        public string CommandText {get;set;}
        public MySqlParameterCollection Parameters {get{return new MySqlParameterCollection();}}
        public int ExecuteNonQuery(){throw new NotSupportedException();}
        public IDataReader ExecuteReader(){throw new NotSupportedException();}
        public void Dispose(){}
    }
}
