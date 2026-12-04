using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
static class Fixture {
 public static string Fail; public static List<string> Events=new List<string>(); static int checks;
 public static void Step(string name){Events.Add(name);if(Fail==name)throw new InvalidOperationException(name);}
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
 static Player New(bool registered=true){Fail=null;Events.Clear();Kernel.Clients.Clear();UserManager.Users.Clear();var p=new Player();p.Map.Objects.Add(p);if(registered){Kernel.Clients[1]=p;UserManager.Users[1]=p;}return p;}
 public static void Main(){
  var p=New();Check(p.CanAcceptSessionInput(),"active");
  Check(p.TryDisconnectWithCleanupReceipt(true),"success");Check(!p.CanAcceptSessionInput(),"closed ingress");
  Check(!Kernel.Clients.ContainsKey(1)&&!p.Map.Objects.Contains(p)&&!p.Client.Connected,"removed");
  Check(Events.IndexOf("save")<Events.IndexOf("offline")&&Events.IndexOf("offline")<Events.IndexOf("close"),"ordering");
  int count=Events.Count;Check(!p.TryDisconnectWithCleanupReceipt(true)&&Events.Count==count,"repeat");
  foreach(var stage in new[]{"save","offline","gameplay","friends","map","online_count","close"}){
   p=New();p.Shop=new ShopStub();Fail=stage;Check(!p.TryDisconnectWithCleanupReceipt(true),"failure "+stage);
   Check(Events.Contains("close")&&!p.CanAcceptSessionInput(),"best effort close "+stage);
  }
  p=New(false);Check(!p.CanAcceptSessionInput(),"stale ready");p.FinishedLogin=false;Check(p.CanAcceptSessionInput(),"creation/login allowed");
  Check(!p.TryDisconnectWithCleanupReceipt(true)&&!Events.Contains("save")&&!Events.Contains("offline"),"unregistered no writes");
  p=New();var replacement=new Player();Kernel.Clients[1]=replacement;UserManager.Users[1]=replacement;Check(!p.CanAcceptSessionInput(),"replaced owner");
  Check(!p.TryDisconnectWithCleanupReceipt(true)&&Object.ReferenceEquals(Kernel.Clients[1],replacement)&&!Events.Contains("offline"),"replacement protected");
  p=New();p.JustCreated=true;Check(!p.TryDisconnectWithCleanupReceipt(true)&&!Events.Contains("save"),"skipped save not receipt");
  p=New();Check(p.TryDisconnectWithCleanupReceipt(false)&&!Events.Contains("save"),"cleanup-only receipt");
  p=New();p.Client.Sticky=true;Check(!p.TryDisconnectWithCleanupReceipt(true),"socket still open");
  p=New();p.Map.Sticky=true;Check(!p.TryDisconnectWithCleanupReceipt(true),"map still occupied");
  p=New();UserManager.Sticky=true;Check(!p.TryDisconnectWithCleanupReceipt(true),"friends still registered");UserManager.Sticky=false;
  Console.WriteLine("NATIVE_CLEANUP_RECEIPT_FIXTURE_PASS "+checks);
 }
}
class SocketStub { public bool Connected=true,Sticky; public void Close(){Fixture.Step("close");if(!Sticky)Connected=false;} }
class ObjectSet { public List<Player> Items=new List<Player>();public bool Sticky;public void Add(Player p){Items.Add(p);}public bool Contains(Player p){return Items.Contains(p);}public bool Remove(Player p){return !Sticky&&Items.Remove(p);} }
class MapStub {public ObjectSet Objects=new ObjectSet();public bool Sticky{set{Objects.Sticky=value;}}public bool Remove(Player p,bool b){Fixture.Step("map");return Objects.Remove(p);} }
class ShopStub {public bool Vending=true;public void StopVending(){Fixture.Step("gameplay");}}
class TeamStub {public List<Player> Members=new List<Player>();}
class MatchStub {public Player Player1,Player2;public void Destroy(Player p){}}
class EventStub {public void WinConditions(TeamStub t){}}
class EquipStub {public ItemStub WeaponL;}
class ItemStub {public uint CurrentDura,UniqueID;}
class FlagStub {public void ReturnFlag(){}}
class CtfStub {public FlagStub Blue,Red,White,Black;}
class Capture_The_Flag {public enum TeamType{Blue,Red,White,Black}}
enum Effect2 {CaryingFlag}
static class ArenaQualifier {public static List<Player> PlayersInWaiting=new List<Player>();}
static class Kernel {public static ConcurrentDictionary<uint,Player> Clients=new ConcurrentDictionary<uint,Player>();public static CtfStub CaptureTheFlag;}
static class UserManager {public static bool Sticky;public static ConcurrentDictionary<uint,Player> Users=new ConcurrentDictionary<uint,Player>();public static void LogoutUser(Player p){Fixture.Step("friends");if(!Sticky)Player.RemoveOwnedSession(Users,p.UID,p);}public static Player GetUser(uint uid){Player p;return Users.TryGetValue(uid,out p)?p:null;}}
static class Database {public static void ModifyCharacter(int v,string field,uint uid){Fixture.Step("offline");}public static void ModifyItem(uint v,string field,uint uid){}public static void UpdateOnline(){Fixture.Step("online_count");}}
class Player {
 public uint UID=1,MapID=1002; public bool FinishedLogin=true,JustCreated;
 public SocketStub Client=new SocketStub();public MapStub Map=new MapStub();
 public ShopStub Shop;public TeamStub EventTeam,Team;public MatchStub QualifierMatch;
 public EventStub Event=new EventStub();public object Duelist,DelayedActions;public EquipStub Equipment=new EquipStub();
 public Capture_The_Flag.TeamType CaptureFlagOwner;public bool ContainsFlag2(Effect2 f){return false;}
 readonly object persistenceGate=new object();int disconnectStarted;
 void SaveCore(){Fixture.Step("save");}
         internal static bool TryBeginDisconnect(ref int state)
        { return System.Threading.Interlocked.CompareExchange(ref state, 1, 0) == 0; }
        internal static bool RemoveOwnedSession(System.Collections.Concurrent.ConcurrentDictionary<uint, Player> sessions, uint uid, Player owner)
        { return ((ICollection<KeyValuePair<uint, Player>>)sessions).Remove(new KeyValuePair<uint, Player>(uid, owner)); }
        private bool OwnsSession()
        { Player registered; return UID != 0 && Kernel.Clients.TryGetValue(UID, out registered) && object.ReferenceEquals(this, registered); }

         internal bool CanAcceptSessionInput()
        {
            return System.Threading.Volatile.Read(ref disconnectStarted) == 0 &&
                (!FinishedLogin || OwnsSession());
        }

        internal static bool TryCleanupStep(string stage, Action action)
        {
            try { action(); return true; }
            catch (Exception e)
            {
                Console.WriteLine("SESSION_CLEANUP_FAIL " + stage + " " + e.GetType().Name);
                return false;
            }
        }

        internal static void CleanupStep(string stage, Action action)
        { TryCleanupStep(stage, action); }

        public void Disconnect(bool save)
        {
            TryDisconnectWithCleanupReceipt(save);
        }

        // Receipt describes observed cleanup steps, not full durable inventory
        // persistence or permission to replace a session. Future takeover must
        // hold an exclusive world mutation boundary.
        internal bool TryDisconnectWithCleanupReceipt(bool save)
        {
            if (!TryBeginDisconnect(ref disconnectStarted)) return false;
            if (!OwnsSession()) { CleanupStep("socket", () => Client.Close()); return false; }
            bool complete = true;
            try
            {
                lock (persistenceGate)
                {
                    if (!OwnsSession()) complete = false;
                    else
                    {
                        if (save)
                        {
                            if (JustCreated || !FinishedLogin) complete = false;
                            else complete &= TryCleanupStep("final_save", SaveCore);
                        }
                        complete &= TryCleanupStep("offline", () => Database.ModifyCharacter(0, "online", UID));
                    }
                }
                #warning HANDLE TEAM EXIT/DISMISS ON LOGOUT!
                if (Shop != null && Shop.Vending)
                    Shop.StopVending();
                if (EventTeam != null)
                {
                    EventTeam.Members.Remove(this);
                    Event.WinConditions(EventTeam);
                }
                if (QualifierMatch != null)
                {
                    if (QualifierMatch.Player1 == this)
                        QualifierMatch.Destroy(QualifierMatch.Player1);
                    else
                        QualifierMatch.Destroy(QualifierMatch.Player2);
                }
                if (ArenaQualifier.PlayersInWaiting.Contains(this))
                    ArenaQualifier.PlayersInWaiting.Remove(this);
                if (Duelist != null)
                    Duelist = null;
                if (Team != null)
                    if (Team.Members.Contains(this))
                        Team.Members.Remove(this);
                if(Equipment.WeaponL != null)
                    Database.ModifyItem(Equipment.WeaponL.CurrentDura, "Durability", Equipment.WeaponL.UniqueID);
                if (MapID == 2060 && ContainsFlag2(Effect2.CaryingFlag) && Kernel.CaptureTheFlag != null)
                {
                    switch (CaptureFlagOwner)
                    {
                        case Capture_The_Flag.TeamType.Blue:
                            Kernel.CaptureTheFlag.Blue.ReturnFlag();
                            break;
                        case Capture_The_Flag.TeamType.Red:
                            Kernel.CaptureTheFlag.Red.ReturnFlag();
                            break;
                        case Capture_The_Flag.TeamType.White:
                            Kernel.CaptureTheFlag.White.ReturnFlag();
                            break;
                        case Capture_The_Flag.TeamType.Black:
                            Kernel.CaptureTheFlag.Black.ReturnFlag();
                            break;
                    }
                }
            }
            catch (Exception error) { complete = false; Console.WriteLine("SESSION_CLEANUP_FAIL gameplay " + error.GetType().Name); }
            finally
            {
                complete &= TryCleanupStep("friends", () => {
                    UserManager.LogoutUser(this);
                    if (object.ReferenceEquals(UserManager.GetUser(UID), this))
                        throw new InvalidOperationException("Session still in user registry");
                });
                DelayedActions = null;
                complete &= TryCleanupStep("map", () => {
                    if (Map != null && Map.Objects != null && Map.Objects.Contains(this))
                    {
                        if (!Map.Remove(this, true)) Map.Objects.Remove(this);
                    }
                    if (Map != null && Map.Objects != null && Map.Objects.Contains(this))
                        throw new InvalidOperationException("Session still on map");
                });
                complete &= TryCleanupStep("registry", () => {
                    if (!RemoveOwnedSession(Kernel.Clients, UID, this))
                        throw new InvalidOperationException("Session registry ownership changed");
                });
                complete &= TryCleanupStep("online_count", Database.UpdateOnline);
                complete &= TryCleanupStep("socket", () => {
                    Client.Close();
                    if (Client.Connected) throw new InvalidOperationException("Session socket still connected");
                });
            }
            Console.WriteLine(complete ? "SESSION_CLEANUP_STEPS_PASS" : "SESSION_CLEANUP_STEPS_FAIL");
            return complete;
        }

}
