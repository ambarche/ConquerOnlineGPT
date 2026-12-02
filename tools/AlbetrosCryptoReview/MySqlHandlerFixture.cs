using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using MySqlHandler;
internal sealed class ConnectorProvider:IProvider
{
    internal ConnectorProvider(MySqlArgument a){throw new NotSupportedException("Fake fixture cannot connect.");}
    public int Write(Query q){throw new NotSupportedException();}
    public DataTable Read(Query q){throw new NotSupportedException();}
}
internal sealed class FakeProvider:IProvider
{
    internal readonly List<Query> Writes=new List<Query>();
    internal bool Fail;
    int active;
    public int Write(Query q){
        if(Interlocked.Increment(ref active)!=1)throw new Exception("Concurrent provider entry");
        try{Thread.Sleep(1);if(Fail)throw new InvalidOperationException("Synthetic failure");Writes.Add(q);return 1;}
        finally{Interlocked.Decrement(ref active);}
    }
    public DataTable Read(Query q){var t=new DataTable();t.Columns.Add("UID",typeof(uint));t.Columns.Add("Flag",typeof(byte));t.Rows.Add(42u,(byte)1);return t;}
}
internal static class Fixture
{
    static int passed;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);passed++;Console.WriteLine("PASS "+label);}
    static bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}catch(InvalidOperationException){return true;}catch(NotSupportedException){return true;}}
    static int Main(){
        var f=new FakeProvider();Connections.Install(f);
        string input="O'Reilly; --";
        var q=new MySqlCommand(MySqlCommandType.UPDATE).Update("characters").Set("Name",input).Where("UID",42u).And("online",1).Build();
        Check(q.Text=="UPDATE `characters` SET `Name`=@p0 WHERE `UID`=@p1 AND `online`=@p2"&&q.Parameters.Length==3&&(string)q.Parameters[0].Value==input&&!q.Text.Contains(input),"parameterized update");
        q=new MySqlCommand(MySqlCommandType.INSERT).Select("title").Insert("owner_id",42u).InsertTitleExpiry(60).Build();
        Check(q.Text.Contains("UNIX_TIMESTAMP()+@p1")&&(uint)q.Parameters[1].Value==60,"parameterized expiry");
        q=MySqlCommand.ExpireTitles(42).Build();
        Check(q.Parameters.Length==1&&q.Text.Contains("UNIX_TIMESTAMP()")&&q.Text.Contains("@p0"),"parameterized title cleanup");
        Check(Reject(()=>new MySqlCommand(MySqlCommandType.SELECT).Select("a; DROP TABLE b")),"reject invalid identifier");
        Check(Reject(()=>new MySqlCommand(MySqlCommandType.SELECT).Select("a").Order("UID DESC; DROP TABLE b")),"reject invalid order");
        Check(Reject(()=>MySqlCommand.LastInsertId("Items").Build()),"reject unqualified session last ID");
        var r=new MySqlReader(new MySqlCommand(MySqlCommandType.SELECT).Select("characters").Order("UID DESC"));
        Check(r.Read()&&r.ReadUInt32("UID")==42&&r.ReadBoolean("Flag")&&!r.Read(),"typed reader");
        Parallel.For(0,64,i=>new MySqlCommand(MySqlCommandType.UPDATE).Update("characters").Set("online",0).Where("UID",i).Execute());
        Check(f.Writes.Count==64,"64 writes completed synchronously and serialized");
        Connections.RequireWritesSucceeded();Check(true,"completion before failure");
        f.Fail=true;Check(Reject(()=>new MySqlCommand(MySqlCommandType.UPDATE).Update("characters").Set("online",0).Execute()),"provider error propagated");
        Check(Reject(()=>Connections.RequireWritesSucceeded()),"sticky failed-write barrier");
        Console.WriteLine("PASS_COUNT="+passed);return 0;
    }
}
