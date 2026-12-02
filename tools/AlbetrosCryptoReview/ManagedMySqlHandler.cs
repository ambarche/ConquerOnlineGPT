using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace MySqlHandler
{
    public enum MySqlCommandType { DELETE=0, INSERT=1, SELECT=2, UPDATE=3, COUNT=4, COMMAND=5 }
    public struct MySqlArgument { public string Host{get;set;} public string User{get;set;} public string Password{get;set;} public string Database{get;set;} }
    internal sealed class Query
    {
        internal readonly string Text;
        internal readonly KeyValuePair<string,object>[] Parameters;
        internal Query(string text,List<KeyValuePair<string,object>> p){Text=text;Parameters=p.ToArray();}
    }
    internal interface IProvider { int Write(Query q); DataTable Read(Query q); }
    public static class Connections
    {
        private static readonly object Gate=new object();
        private static IProvider provider;
        private static Exception failure;
        public static void Open(MySqlArgument arg){Install(new ConnectorProvider(arg));}
        internal static void Install(IProvider p){lock(Gate){if(provider!=null)throw new InvalidOperationException("Already configured.");provider=p;}}
        private static IProvider Current(){if(provider==null)throw new InvalidOperationException("Database provider missing.");return provider;}
        internal static int Write(Query q){lock(Gate){try{return Current().Write(q);}catch(Exception e){failure=e;throw;}}}
        internal static DataTable Read(Query q){lock(Gate){return Current().Read(q);}}
        public static void RequireWritesSucceeded(){lock(Gate){if(failure!=null)throw new InvalidOperationException("A database write failed; persistence not confirmed.",failure);}}
    }
    public static class MySqlCommandHandler { public static void TurnOn(){} }
    public sealed class MySqlCommand
    {
        readonly MySqlCommandType type;
        string table,order,special;
        readonly List<KeyValuePair<string,object>> values=new List<KeyValuePair<string,object>>();
        readonly List<KeyValuePair<string,object>> filters=new List<KeyValuePair<string,object>>();
        bool timestamp;
        public MySqlCommand(MySqlCommandType t){type=t;}
        static string Id(string s){if(s==null||!Regex.IsMatch(s,@"\A[A-Za-z_][A-Za-z0-9_]*\z"))throw new ArgumentException("Invalid SQL identifier.");return "`"+s+"`";}
        MySqlCommand Table(string t){Id(t);if(table!=null)throw new InvalidOperationException("Table already set.");table=t;return this;}
        public MySqlCommand Select(string t){return Table(t);}
        public MySqlCommand Update(string t){return Table(t);}
        public MySqlCommand Insert(string t){return Table(t);}
        public MySqlCommand Delete(string t,string k,object v){return Table(t).Where(k,v);}
        static void Add(List<KeyValuePair<string,object>> list,string k,object v){Id(k);if(v!=null&&v.GetType().IsEnum)v=Convert.ChangeType(v,Enum.GetUnderlyingType(v.GetType()),CultureInfo.InvariantCulture);list.Add(new KeyValuePair<string,object>(k,v??DBNull.Value));}
        public MySqlCommand Set(string k,object v){Add(values,k,v);return this;}
        public MySqlCommand Insert(string k,object v){return Set(k,v);}
        public MySqlCommand Where(string k,object v){if(filters.Count!=0)throw new InvalidOperationException("Use And.");Add(filters,k,v);return this;}
        public MySqlCommand And(string k,object v){if(filters.Count==0)throw new InvalidOperationException("Where required.");Add(filters,k,v);return this;}
        public MySqlCommand Order(string s){var parts=s.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);if(parts.Length<1||parts.Length>2)throw new ArgumentException("Invalid order.");order=Id(parts[0]);if(parts.Length==2){string d=parts[1].ToUpperInvariant();if(d!="ASC"&&d!="DESC")throw new ArgumentException("Invalid order.");order+=" "+d;}return this;}
        public static MySqlCommand ExpireTitles(uint owner){return new MySqlCommand(MySqlCommandType.DELETE).Delete("title","owner_id",owner).WithExpiry();}
        MySqlCommand WithExpiry(){special=" AND (`end_time`<>0 AND UNIX_TIMESTAMP() > `end_time`)";return this;}
        public static MySqlCommand LastInsertId(string tableName){return new MySqlCommand(MySqlCommandType.SELECT).Table(tableName).WithLastId();}
        MySqlCommand WithLastId(){special="lastid";return this;}
        public MySqlCommand InsertTitleExpiry(uint seconds){timestamp=seconds!=0;return Insert("end_time",seconds);}
        internal Query Build()
        {
            var p=new List<KeyValuePair<string,object>>();
            Func<object,string> param=v=>{string k="@p"+p.Count;p.Add(new KeyValuePair<string,object>(k,v));return k;};
            string t=Id(table),sql;
            switch(type){
                case MySqlCommandType.SELECT: sql="SELECT * FROM "+t;break;
                case MySqlCommandType.UPDATE: if(values.Count==0)throw new InvalidOperationException("No values.");sql="UPDATE "+t+" SET "+string.Join(",",values.Select(v=>Id(v.Key)+"="+param(v.Value)));break;
                case MySqlCommandType.INSERT: if(values.Count==0||filters.Count!=0)throw new InvalidOperationException("Invalid insert.");sql="INSERT INTO "+t+" ("+string.Join(",",values.Select(v=>Id(v.Key)))+") VALUES ("+string.Join(",",values.Select(v=>(timestamp&&v.Key=="end_time"?"UNIX_TIMESTAMP()+":"")+param(v.Value)))+")";break;
                case MySqlCommandType.DELETE:if(filters.Count==0)throw new InvalidOperationException("Unbounded delete.");sql="DELETE FROM "+t;break;
                default:throw new NotSupportedException("Unsupported SQL operation.");
            }
            if(filters.Count!=0)sql+=" WHERE "+string.Join(" AND ",filters.Select(v=>Id(v.Key)+"="+param(v.Value)));
            if(special=="lastid")throw new NotSupportedException("LAST_INSERT_ID is connection scoped; unused legacy helper not qualified.");
            if(special!=null)sql+=special;
            if(order!=null){if(type!=MySqlCommandType.SELECT)throw new InvalidOperationException("Order requires SELECT.");sql+=" ORDER BY "+order;}
            return new Query(sql,p);
        }
        public void Execute(){if(type==MySqlCommandType.SELECT)throw new InvalidOperationException("Use reader.");Connections.Write(Build());}
        internal DataTable Read(){if(type!=MySqlCommandType.SELECT)throw new InvalidOperationException("SELECT required.");return Connections.Read(Build());}
    }
    public sealed class MySqlReader
    {
        readonly DataTable rows;int i=-1;
        public MySqlReader(MySqlCommand c){rows=c.Read();}
        public bool Read(){if(i<rows.Rows.Count)i++;return i<rows.Rows.Count;}
        string Value(string key){return rows.Rows[i][key].ToString();}
        public string ReadString(string k){return Value(k);}
        public byte ReadByte(string k){return byte.Parse(Value(k),CultureInfo.InvariantCulture);}
        public short ReadInt16(string k){return short.Parse(Value(k),CultureInfo.InvariantCulture);}
        public ushort ReadUInt16(string k){return ushort.Parse(Value(k),CultureInfo.InvariantCulture);}
        public int ReadInt32(string k){return int.Parse(Value(k),CultureInfo.InvariantCulture);}
        public uint ReadUInt32(string k){return uint.Parse(Value(k),CultureInfo.InvariantCulture);}
        public long ReadInt64(string k){return long.Parse(Value(k),CultureInfo.InvariantCulture);}
        public ulong ReadUInt64(string k){return ulong.Parse(Value(k),CultureInfo.InvariantCulture);}
        public bool ReadBoolean(string k){byte b;return byte.TryParse(Value(k),out b)?b!=0:bool.Parse(Value(k));}
    }
}
