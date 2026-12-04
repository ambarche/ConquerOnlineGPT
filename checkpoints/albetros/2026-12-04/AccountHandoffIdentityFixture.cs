using System;
using System.Data;
using System.Collections.Generic;
using Albetros.Core.Database.Domain;
using Albetros.Core.Database.Repositories;
using Albetros.Core.Enum;
namespace Albetros.Core.Enum { public enum PlayerPermission { Error=0,Player=1,GM=4,Banned=5 } }
namespace Albetros.Core { public static class Common { public static uint UnixTimestamp=1000; } }
namespace Albetros.Core.Database.Domain {
 public class DbAccount { public uint UID,Hash,Timestamp; public string Username,Password; public PlayerPermission Permission; }
}
namespace Albetros.Core.Database.Repositories {
 public class Repository<K,V> {}
 public static class NHibernateHelper {
  public static NHibernate.ISession Current;
  public static NHibernate.ISession OpenSession(){return Current;}
 }
}
namespace NHibernate.Criterion { public static class Restrictions { public static object Eq(string n,object v){return new object();} } }
namespace NHibernate {
 public class LockMode { public static readonly LockMode Upgrade=new LockMode(); }
 public static class NHibernateUtil { public static readonly object Int32=new object(); }
 public class ISession:IDisposable {
  public List<int> Rows=new List<int>{9}; public DbAccount Account;
  public int Queries,Materializations,Flushes,Commits,Disposes;
  public bool Serializable,Active; public bool QueryVerified=true;
  public Tx BeginTransaction(IsolationLevel l){Serializable=l==IsolationLevel.Serializable;Active=true;return new Tx(this);}
  public Sql CreateSQLQuery(string q){Queries++;QueryVerified &= Active&&Serializable&&q=="SELECT UID FROM accounts WHERE UID=:uid LIMIT 2 FOR UPDATE";return new Sql(this);}
  public T Get<T>(object uid,LockMode mode){Materializations++;QueryVerified &= Queries==1&&mode==LockMode.Upgrade&&(uint)uid==9;return (T)(object)Account;}
  public Criteria CreateCriteria<T>(){return new Criteria();}
  public void Flush(){Flushes++;QueryVerified &= Active;}
  public void Dispose(){}
 }
 public class Tx:IDisposable { ISession s;public Tx(ISession s){this.s=s;}public void Commit(){s.Commits++;}public void Dispose(){s.Disposes++;s.Active=false;} }
 public class Sql {
  ISession s;public Sql(ISession s){this.s=s;}
  public Sql AddScalar(string n,object type){s.QueryVerified &= n=="UID"&&type==NHibernateUtil.Int32;return this;}
  public Sql SetInt32(string n,int v){s.QueryVerified &= n=="uid"&&v==9;return this;}
  public IList<T> List<T>(){return (IList<T>)(object)s.Rows;}
 }
 public class Criteria {public Criteria Add(object v){return this;}public Criteria SetMaxResults(int n){return this;}public IList<T> List<T>(){return new List<T>();}}
}
static class AccountHandoffIdentityFixture {
 static int passed;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}
 static NHibernate.ISession New(params int[] rows){
  var s=new NHibernate.ISession{Rows=new List<int>(rows),Account=new DbAccount{UID=9,Username="fixture",Permission=PlayerPermission.Player,Hash=42,Timestamp=1000}};
  NHibernateHelper.Current=s;return s;
 }
 static bool Clean(NHibernate.ISession s){return s.QueryVerified&&s.Serializable&&s.Materializations==0&&s.Flushes==0&&s.Commits==0&&s.Disposes==1;}
 static void Main(){
  var repo=new AccountRepository();uint token;PlayerPermission permission;
  var s=New(9,9);Check(!repo.TryIssueHandoff(s.Account,out token)&&token==0&&Clean(s),"duplicate UID rejected before issue entity materialization");
  s=New(9,9);Check(!repo.TryConsumeHandoff(9,42,out permission)&&permission==PlayerPermission.Error&&Clean(s),"duplicate UID rejected before consume entity materialization");
  s=New();Check(!repo.TryIssueHandoff(s.Account,out token)&&Clean(s),"missing UID rejected on issue");
  s=New();Check(!repo.TryConsumeHandoff(9,42,out permission)&&Clean(s),"missing UID rejected on consume");
  s=New(10);Check(!repo.TryConsumeHandoff(9,42,out permission)&&Clean(s),"wrong scalar UID rejected");
  s=New(9);s.Account.UID=uint.MaxValue;Check(!repo.TryIssueHandoff(s.Account,out token)&&s.Queries==0&&s.Commits==0,"out-of-signed-range UID rejected before query");
  s=New(9);Check(repo.TryIssueHandoff(s.Account,out token)&&token!=0&&s.QueryVerified&&s.Serializable&&s.Materializations==1&&s.Flushes==1&&s.Commits==1,"single locked UID permits existing issue contract");
  s=New(9);Check(repo.TryConsumeHandoff(9,42,out permission)&&permission==PlayerPermission.Player&&s.QueryVerified&&s.Serializable&&s.Materializations==1&&s.Flushes==1&&s.Commits==1,"single locked UID permits existing consume contract");
  Console.WriteLine("TOTAL="+passed);
 }
}