using System;
using System.Collections.Concurrent;
using System.Threading;
class Fixture {
 static int n;
 static void Check(bool b,string name){if(!b)throw new Exception(name);n++;}
 static void Main(){
  var r=new ConcurrentDictionary<uint,object>();var g=new SessionLifecycleFence<object>(r,2);
  var a=new object();var b=new object();var c=new object();object removed;
  Check(!g.TryBeginAdmission(0,a)&&!g.TryBeginAdmission(1,null),"invalid");
  Check(!g.TryPublish(1,a),"unreserved publication denied");
  Check(g.TryBeginAdmission(1,a),"reserve");Check(!g.TryBeginAdmission(1,b),"same UID serialized");
  Check(!g.TryPublish(1,b),"wrong owner denied");g.EndAdmission(1,b);Check(g.TryPublish(1,a),"wrong release harmless");
  g.EndAdmission(1,a);Check(!g.TryBeginAdmission(1,b),"existing owner");
  Check(!g.TryBeginCleanup(1,b),"wrong cleanup owner");
  Check(g.TryBeginCleanup(1,a),"cleanup reserve");Check(!g.TryBeginCleanup(1,a),"duplicate cleanup");
  Check(r.TryRemove(1,out removed)&&Object.ReferenceEquals(removed,a),"simulate removal");
  Check(!g.TryBeginAdmission(1,b),"cleanup blocks after removal");
  Check(!g.FinishCleanup(1,b,true),"wrong finish");
  Check(!g.TryBeginAdmission(1,b),"wrong finish did not release");
  Check(g.FinishCleanup(1,a,true),"successful cleanup");
  Check(g.TryBeginAdmission(1,b)&&g.TryPublish(1,b),"relogin");g.EndAdmission(1,b);
  Check(g.TryBeginCleanup(1,b),"second cleanup");Check(r.TryRemove(1,out removed),"remove second");
  Check(!g.FinishCleanup(1,b,false),"failure result");Check(!g.TryBeginAdmission(1,c),"quarantined");
  Check(!g.FinishCleanup(1,b,true),"cannot clear failed marker");
  Check(g.TryBeginAdmission(2,a)&&g.TryPublish(2,a),"other UID available");g.EndAdmission(2,a);
  Check(g.TryBeginCleanup(2,a),"second marker");Check(!g.FinishCleanup(2,a,true),"registry still present -> quarantine");
  Check(r.TryRemove(2,out removed)&&!g.TryBeginAdmission(2,b),"quarantine persists");
  Check(g.TryBeginAdmission(3,c)&&g.TryPublish(3,c),"third admission");g.EndAdmission(3,c);
  Check(!g.TryBeginCleanup(3,c),"capacity exhausted");Check(!g.TryBeginAdmission(4,a),"global fail closed");
  var r2=new ConcurrentDictionary<uint,object>();var g2=new SessionLifecycleFence<object>(r2,4);
  int wins=0;var threads=new Thread[16];for(int i=0;i<threads.Length;i++){threads[i]=new Thread(()=>{if(g2.TryBeginAdmission(9,new object()))Interlocked.Increment(ref wins);});threads[i].Start();}
  foreach(var thread in threads)thread.Join();Check(wins==1,"concurrent reservation");
  Check(g2.TryBeginAdmission(10,a)&&g2.TryBeginAdmission(11,b)&&g2.TryBeginAdmission(12,c),"different UID capacity");
  Check(!g2.TryBeginAdmission(13,a),"bounded admissions");
  g2.EndAdmission(10,a);Check(g2.TryBeginAdmission(13,a),"released capacity");
  var primary=new ConcurrentDictionary<uint,object>();
  var secondary=new ConcurrentDictionary<uint,object>();
  var fence=new SessionLifecycleFence<object>(primary,4);
  var first=new object();var next=new object();bool added;
  Check(!fence.TryRegisterPublished(7,first,secondary,out added)&&!added,"unpublished");
  Check(fence.TryBeginAdmission(7,first)&&fence.TryPublish(7,first),"publish");
  fence.EndAdmission(7,first);
  Check(!fence.TryRegisterPublished(7,next,secondary,out added)&&!added,"foreign owner");
  Check(!fence.TryRegisterPublished(7,first,primary,out added)&&!added,"alias rejected");
  Check(fence.TryRegisterPublished(7,first,secondary,out added)&&added,"first registration");
  Check(fence.TryRegisterPublished(7,first,secondary,out added)&&!added,"idempotent");
  Check(fence.TryBeginCleanup(7,first),"cleanup begin");
  Check(!fence.TryRegisterPublished(7,first,secondary,out added)&&!added,"cleanup registration denied");
  Check(secondary.TryRemove(7,out removed)&&Object.ReferenceEquals(first,removed),"secondary removal");
  Check(primary.TryRemove(7,out removed)&&Object.ReferenceEquals(first,removed),"primary removal");
  Check(!fence.TryBeginAdmission(7,next),"reconnect before cleanup completion");
  Check(fence.FinishCleanup(7,first,true),"cleanup complete");
  Check(fence.TryBeginAdmission(7,next)&&fence.TryPublish(7,next),"reconnect publish");
  fence.EndAdmission(7,next);
  Check(fence.TryRegisterPublished(7,next,secondary,out added)&&added,"reconnect register");
  Check(!fence.TryBeginCleanup(7,first)&&!fence.FinishCleanup(7,first,true),"stale cleanup");
  Check(!fence.TryRegisterPublished(7,first,secondary,out added)&&Object.ReferenceEquals(secondary[7],next),"new owner preserved");
  Console.WriteLine("SESSION_LIFECYCLE_FENCE_FIXTURE_PASS "+n);
 }
}