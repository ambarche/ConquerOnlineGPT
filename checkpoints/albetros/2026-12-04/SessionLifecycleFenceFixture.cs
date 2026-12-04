using System.Collections.Concurrent;
using System.Threading;
using System;
using System.Collections.Generic;
    internal sealed class SessionLifecycleFence<T> where T : class
    {
        private readonly object sync = new object();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<uint, T> registry;
        private readonly Dictionary<uint, T> admissions = new Dictionary<uint, T>();
        private readonly Dictionary<uint, T> cleanups = new Dictionary<uint, T>();
        private readonly int capacity;
        private bool saturated;

        internal SessionLifecycleFence(System.Collections.Concurrent.ConcurrentDictionary<uint, T> registry, int capacity)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            if (capacity <= 0) throw new ArgumentOutOfRangeException("capacity");
            this.registry = registry;
            this.capacity = capacity;
        }

        internal bool TryBeginAdmission(uint uid, T owner)
        {
            if (uid == 0 || owner == null) return false;
            lock (sync)
            {
                if (saturated || admissions.Count >= capacity || admissions.ContainsKey(uid) ||
                    cleanups.ContainsKey(uid) || registry.ContainsKey(uid)) return false;
                admissions.Add(uid, owner);
                return true;
            }
        }

        internal bool TryPublish(uint uid, T owner)
        {
            lock (sync)
            {
                T reserved;
                return !saturated && owner != null && admissions.TryGetValue(uid, out reserved) &&
                    object.ReferenceEquals(reserved, owner) && !cleanups.ContainsKey(uid) &&
                    registry.TryAdd(uid, owner);
            }
        }

        internal void EndAdmission(uint uid, T owner)
        {
            lock (sync)
            {
                T reserved;
                if (admissions.TryGetValue(uid, out reserved) && object.ReferenceEquals(reserved, owner))
                    admissions.Remove(uid);
            }
        }

        internal bool TryBeginCleanup(uint uid, T owner)
        {
            lock (sync)
            {
                T registered;
                if (uid == 0 || owner == null || !registry.TryGetValue(uid, out registered) ||
                    !object.ReferenceEquals(registered, owner) || cleanups.ContainsKey(uid)) return false;
                if (cleanups.Count >= capacity)
                {
                    // Never evict failed cleanup markers. Fail closed on exhaustion.
                    saturated = true;
                    return false;
                }
                cleanups.Add(uid, owner);
                return true;
            }
        }

        internal bool FinishCleanup(uint uid, T owner, bool success)
        {
            lock (sync)
            {
                T current;
                if (owner == null || !cleanups.TryGetValue(uid, out current) ||
                    !object.ReferenceEquals(current, owner)) return false;
                if (success && !registry.ContainsKey(uid))
                {
                    cleanups.Remove(uid);
                    return true;
                }
                cleanups[uid] = null; // failed: retain UID, not Player reference
                return false;
            }
        }
    }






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
  Console.WriteLine("SESSION_LIFECYCLE_FENCE_FIXTURE_PASS "+n);
 }
}
