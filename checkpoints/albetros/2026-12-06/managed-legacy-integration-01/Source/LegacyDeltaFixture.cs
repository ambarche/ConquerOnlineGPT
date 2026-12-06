using System;
using System.Data;
using System.Data.Common;
using MySqlHandler;
internal static class LegacyDeltaFixture
{
    static int passed;
    static void Check(bool ok,string label)
    {if(!ok)throw new Exception(label);passed++;Console.WriteLine("PASS "+label);}
    static bool Reject(Action a)
    {try{a();return false;}catch(InvalidOperationException){return true;}}
    static MySqlArgument Valid()
    {return new MySqlArgument{Host="127.0.0.1",Database="albetros_recovery_task02_20261129",User="albetros_recovery_local",Password="synthetic;quote'fixture"};}
    static void Settings()
    {
        Check(Reject(()=>{var ignored=Connections.ConnectionString;}),"unconfigured settings unavailable");
        var a=Valid();a.Host="example.invalid";Check(Reject(()=>Connections.Open(a)),"reject out-of-scope host");
        a=Valid();a.Database="fixture_other";Check(Reject(()=>Connections.Open(a)),"reject out-of-scope DB");
        a=Valid();a.User="fixture_other";Check(Reject(()=>Connections.Open(a)),"reject out-of-scope user");
        a=Valid();a.Password="";Check(Reject(()=>Connections.Open(a)),"reject empty password");
        Check(Reject(()=>{var ignored=Connections.ConnectionString;}),"failed opens do not publish settings");
        a=Valid();Connections.Open(a);
        var original=Connections.ConnectionString;
        var b=new DbConnectionStringBuilder{ConnectionString=original};
        Check((string)b["Server"]==a.Host && (string)b["Database"]==a.Database && (string)b["User ID"]==a.User,"shared validated scope");
        Check((string)b["Password"]==a.Password,"synthetic password roundtrip via double");
        Check((string)b["Port"]=="3306" && (string)b["SSL Mode"]=="Required","required TLS and port forwarded");
        Check((string)b["Connection Timeout"]=="10" && (string)b["Default Command Timeout"]=="30","timeouts forwarded");
        a.Password="different-synthetic";Check(Reject(()=>Connections.Open(a)) && Connections.ConnectionString==original,"duplicate Open preserves published settings");
        Check(MySql.Data.MySqlClient.MySqlConnection.Attempts==0,"zero connection construction attempts");
    }
    sealed class Fake : IProvider
    {
        internal bool Fail; internal int Success;
        internal readonly InvalidOperationException Fault=new InvalidOperationException("synthetic write fault");
        public int Write(Query q){if(Fail)throw Fault;Success++;return 1;}
        public DataTable Read(Query q){throw new NotSupportedException();}
    }
    static void Failure()
    {
        var f=new Fake();Connections.Install(f);
        Check(Reject(()=>{var ignored=Connections.ConnectionString;}),"fake provider cannot publish real DB settings");
        Check(Reject(()=>Connections.Open(Valid())),"Open cannot replace installed fake provider");
        f.Fail=true;try{Connections.Write(new MySqlCommand(MySqlCommandType.UPDATE).Update("fixture").Set("x",1).Where("id",1).Build());}catch(InvalidOperationException){}
        f.Fail=false;Connections.Write(new MySqlCommand(MySqlCommandType.UPDATE).Update("fixture").Set("x",2).Where("id",1).Build());
        Check(f.Success==1,"subsequent successful write does not erase prior fault");
        Exception observed=null;try{Connections.RequireWritesSucceeded();}catch(InvalidOperationException e){observed=e.InnerException;}
        Check(Object.ReferenceEquals(observed,f.Fault),"shutdown barrier preserves original failure after success");
        Check(Reject(()=>Connections.RequireWritesSucceeded()),"repeated shutdown attempt still fails closed");
        Check(MySql.Data.MySqlClient.MySqlConnection.Attempts==0,"fake path zero connection attempts");
    }
    static int Main(string[] args)
    {
        if(args.Length!=1)throw new ArgumentException("mode");
        if(args[0]=="settings")Settings();else if(args[0]=="failure")Failure();else throw new ArgumentException("mode");
        Console.WriteLine("LEGACY_DELTA_"+args[0].ToUpperInvariant()+"_PASS="+passed);return 0;
    }
}
