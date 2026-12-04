using System;
using System.Collections.Generic;
namespace MySqlHandler {static class Connections{public static object Argument="fixture";}}
namespace MySql.Data.MySqlClient {
 class MySqlConnectionStringBuilder {public MySqlConnectionStringBuilder(string s){}public uint ConnectionTimeout;public string ConnectionString="fixture";}
 class MySqlConnection:IDisposable {public static bool FailDispose;public MySqlConnection(string s){} public void Dispose(){if(FailDispose)throw new Exception();}}
}
static class Kernel{public static bool ExclusiveItemWorldBoundaryHeld;}
static class Database{
 public enum ItemMoveResult{Rejected,Committed,Indeterminate}
 public struct ItemPositionMove{}
 public static ItemMoveResult Next;
 public static int Calls;
 public static bool LoseOwnership;
 public static Action Lose;
 public static ItemMoveResult ExecuteItemPositionTransaction(MySql.Data.MySqlClient.MySqlConnection c,uint uid,ItemPositionMove[] plan,Func<bool> owns){
  Calls++;if(!owns())throw new Exception("bad owner");
  if(LoseOwnership)Lose();
  return Next;
 }
}
class Player {
 public bool UsesNative5987Game=true,FinishedLogin=true,Alive=true,Owner=true;
 public object Map=new object(),Trade;
 public uint UID=9;
 public class ShopType{public bool Vending;}
 public ShopType Shop;
 readonly object persistenceGate=new object();
 bool OwnsSession(){return Owner;}
 public void Closing(){disconnectStarted=1;}
         private int disconnectStarted;
        private int itemPositionUncertain;

        // A future exclusive dispatch must build and publish the plan while
        // holding this boundary. The existing read-locked receive path cannot use it.
        internal Database.ItemMoveResult CommitNativeItemPositionPlan(
            Func<Database.ItemPositionMove[]> buildPlan, Action publish)
        {
            if (!Kernel.ExclusiveItemWorldBoundaryHeld || buildPlan == null || publish == null)
                return Database.ItemMoveResult.Rejected;
            lock (persistenceGate)
            {
                Func<bool> owns = () => Kernel.ExclusiveItemWorldBoundaryHeld &&
                    UsesNative5987Game && FinishedLogin && Alive && Map != null &&
                    OwnsSession() && CanAcceptSessionInput() && Trade == null &&
                    (Shop == null || !Shop.Vending);
                if (!owns()) return Database.ItemMoveResult.Rejected;
                var plan = buildPlan();
                if (plan == null) return Database.ItemMoveResult.Rejected;
                Database.ItemMoveResult result;
                try
                {
                    var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder((string)MySqlHandler.Connections.Argument);
                    cs.ConnectionTimeout = 5;
                    using (var connection = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                        result = Database.ExecuteItemPositionTransaction(connection, UID, plan, owns);
                }
                catch (Exception error)
                {
                    // Even a disposal failure after commit must not permit retry.
                    Console.WriteLine("ITEM_POSITION_CONNECTION_FAIL " + error.GetType().Name);
                    result = Database.ItemMoveResult.Indeterminate;
                }
                if (result == Database.ItemMoveResult.Committed)
                {
                    try
                    {
                        if (!owns()) throw new InvalidOperationException("Item publication lost ownership");
                        publish();
                    }
                    catch (Exception error)
                    {
                        Console.WriteLine("ITEM_POSITION_PUBLISH_FAIL " + error.GetType().Name);
                        result = Database.ItemMoveResult.Indeterminate;
                    }
                }
                if (result == Database.ItemMoveResult.Indeterminate)
                    System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                return result;
            }
        }

         internal bool CanAcceptSessionInput()
        {
            return System.Threading.Volatile.Read(ref disconnectStarted) == 0 &&
                System.Threading.Volatile.Read(ref itemPositionUncertain) == 0 &&
                (!FinishedLogin || OwnsSession());
        }


}
class Fixture{
 static int n;
 static void Check(bool b,string label){if(!b)throw new Exception(label);n++;}
 static Database.ItemPositionMove[] Plan(){return new Database.ItemPositionMove[1];}
 static void Main(){
  var p=new Player();int pub=0;Action publish=()=>pub++;
  Database.Next=Database.ItemMoveResult.Committed;
  Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Rejected&&Database.Calls==0,"no exclusive boundary");
  Kernel.ExclusiveItemWorldBoundaryHeld=true;
  p.Owner=false;Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Rejected&&Database.Calls==0,"stale owner");
  p.Owner=true;p.Alive=false;Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Rejected,"dead");
  p.Alive=true;p.Trade=new object();Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Rejected,"trading");p.Trade=null;
  p.Shop=new Player.ShopType{Vending=true};Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Rejected,"vending");p.Shop=null;
  Check(p.CommitNativeItemPositionPlan(()=>null,publish)==Database.ItemMoveResult.Rejected,"invalid plan");
  Database.Next=Database.ItemMoveResult.Rejected;Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Rejected&&pub==0&&p.CanAcceptSessionInput(),"rollback no publish");
  Database.Next=Database.ItemMoveResult.Committed;Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Committed&&pub==1,"commit before publish");
  Database.Next=Database.ItemMoveResult.Indeterminate;Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Indeterminate&&pub==1&&!p.CanAcceptSessionInput(),"uncertain rejects ingress");
  int calls=Database.Calls;Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Rejected&&Database.Calls==calls,"no retry");
  p=new Player();Database.Next=Database.ItemMoveResult.Committed;
  Check(p.CommitNativeItemPositionPlan(Plan,()=>{throw new Exception();})==Database.ItemMoveResult.Indeterminate&&!p.CanAcceptSessionInput(),"publication failure");
  p=new Player();Database.LoseOwnership=true;Database.Lose=()=>p.Owner=false;
  Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Indeterminate&&pub==1&&!p.CanAcceptSessionInput(),"ownership lost after commit");
  Database.LoseOwnership=false;p=new Player();MySql.Data.MySqlClient.MySqlConnection.FailDispose=true;
  Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Indeterminate&&pub==1&&!p.CanAcceptSessionInput(),"dispose after commit");
  MySql.Data.MySqlClient.MySqlConnection.FailDispose=false;p=new Player();p.Closing();
  Check(p.CommitNativeItemPositionPlan(Plan,publish)==Database.ItemMoveResult.Rejected,"closing");
  Console.WriteLine("ITEM_SESSION_FIXTURE_PASS "+n);
 }
}
