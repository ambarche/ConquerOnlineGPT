using System;
using Albetros.Core.Database.Repositories;
internal static class RecoveryDbScopeFixture
{
    static int count;
    static void Check(bool ok) { if(!ok) throw new Exception("assert " + (count+1)); count++; }
    static void Reject(string host, string db, string user, uint port, bool tls, string supplied, string expected)
    {
        try { RecoveryDbScope.Require(host,db,user,port,tls,supplied,expected); }
        catch(InvalidOperationException e) { Check(e.Message=="Unqualified recovery ORM database scope."); return; }
        throw new Exception("Expected rejection");
    }
    static int Main()
    {
        const string h=RecoveryDbScope.Host,d=RecoveryDbScope.Schema,u=RecoveryDbScope.User,s="synthetic-only-secret";
        RecoveryDbScope.Require(h,d,u,3306,true,s,s); Check(true);
        Reject("localhost",d,u,3306,true,s,s);
        Reject("127.0.0.1,example.invalid",d,u,3306,true,s,s);
        Reject(h,"albetros_validation_20261127",u,3306,true,s,s);
        Reject(h,d,"root",3306,true,s,s);
        Reject(h,d,u,3307,true,s,s);
        Reject(h,d,u,3306,false,s,s);
        Reject(h,d,u,3306,true,s,"different");
        Reject(h,d,u,3306,true,"","");
        Reject(h,d,u,3306,true,null,null);
        Console.WriteLine("PASS_COUNT="+count);return 0;
    }
}