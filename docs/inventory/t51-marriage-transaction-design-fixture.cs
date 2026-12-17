using System;
using System.Collections.Generic;
class FakeDb {
 internal Dictionary<uint,uint> Spouses=new Dictionary<uint,uint>{{1,0},{2,0},{3,9}};
 internal bool FailSecond;
 internal int Writes,Commits,Rollbacks;
 internal bool Pair(uint a,uint b) {
  if(a==0 || b==0 || a==b)return false;
  var snapshot=new Dictionary<uint,uint>(Spouses);
  try {
   if(!snapshot.ContainsKey(a)||!snapshot.ContainsKey(b)||snapshot[a]!=0||snapshot[b]!=0)return false;
   snapshot[a]=b;Writes++;
   if(FailSecond)throw new InvalidOperationException("second-write failure");
   snapshot[b]=a;Writes++;
   Spouses=snapshot;Commits++;return true;
  }catch{Rollbacks++;return false;}
 }
}
class Test {
 static int n;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;}
 static int Main(){try{
  var f=new FakeDb {FailSecond=true};
  Check(!f.Pair(1,2),"fault rejection");
  Check(f.Spouses[1]==0 && f.Spouses[2]==0,"rollback both");
  Check(f.Commits==0 && f.Rollbacks==1,"no commit");
  f.FailSecond=false;
  Check(f.Pair(1,2),"pair committed");
  Check(f.Spouses[1]==2 && f.Spouses[2]==1,"reciprocal");
  Check(f.Commits==1,"one commit");
  Check(!f.Pair(1,2),"no repeat");
  Check(!f.Pair(1,1),"no self pair");
  Check(!f.Pair(1,3),"already married");
  Check(!f.Pair(0,2),"no zero id");
  Console.WriteLine("T51_TRANSACTION_DESIGN_FIXTURE_PASS "+n);return 0;
 }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}}
}