using System;
using System.Linq;
using System.Collections.Generic;
using Core.Space;
using Packet;
// Synthetic token bytes only; no real encoder, transport or map geometry qualification.
namespace Core.Enum { internal enum Effect1 { Dead } }
namespace Core.Space {
    internal struct Point { internal int X,Y; internal Point(int x,int y){ X=x; Y=y; } }
    internal interface ILocatableObject { uint UID {get;set;} Point Location {get;set;} ClassicEvolution.Review.Mob07.Map Map {get;set;} }
}
namespace Packet {
    using ClassicEvolution.Review.Mob07;
    internal enum DataAction { RemoveEntity }
    internal sealed class Token {
        internal readonly string Kind; internal readonly uint Uid;
        internal Token(string kind,uint uid){Kind=kind;Uid=uid;}
        internal static byte[] Make(byte kind,uint uid){var b=new byte[5];b[0]=kind;Array.Copy(BitConverter.GetBytes(uid),0,b,1,4);return b;}
        internal static Token Read(byte[] b){return new Token(b[0]==1?"remove":b[0]==2?"spawn":"followup",BitConverter.ToUInt32(b,1));}
    }
    internal static class DataPacket {
        internal static byte[] Create(uint id,DataAction action,int a,int b,int c,int d,int e,int f){return Token.Make(1,id);}
        internal static byte[] GeneralDataA(uint id,int a,int b,int c,int d,int e,ushort x,ushort y){return Token.Make(3,id);}
    }
    internal static class SpawnPlayerPacket {
        internal static bool Reject;internal static Action OnEncode;
        internal static byte[] Create(Monster m){return Token.Make(2,m.UID);}
        internal static byte[] EncodeNativeMonster(byte[] b){if(OnEncode!=null)OnEncode();return Reject?null:b;}
    }
    internal static class SpawnNpc {internal static byte[] Create(Npc n){throw new InvalidOperationException();}}
    internal static class GroundItem {internal static byte[] Create(ClassicEvolution.Review.Mob07.GroundItem n,int a){throw new InvalidOperationException();}}
    internal static class SpawnSob {internal static byte[] Create(SOB n){throw new InvalidOperationException();}}
}
namespace ClassicEvolution.Review.Mob07 {
    internal sealed class SnapshotList<T> {
        private readonly List<T> list=new List<T>();
        internal T[] Values {get{return list.ToArray();}}
        internal int Count {get{return list.Count;}}
        internal void Add(T item){list.Add(item);}
        internal bool Contains(T item){return list.Contains(item);}
        internal void Remove(T item){list.Remove(item);}
        internal void Clear(){list.Clear();}
    }
    internal class Locatable:ILocatableObject {
        public uint UID {get;set;} public Point Location {get;set;} public Map Map {get;set;}
        internal int X {get{return Location.X;}set{Location=new Point(value,Y);}}
        internal int Y {get{return Location.Y;}set{Location=new Point(X,value);}}
        public virtual void SendToScreen(byte[] data,bool self){throw new InvalidOperationException();}
    }
    internal sealed class Npc:Locatable {}
    internal sealed class GroundItem:Locatable {}
    internal sealed class SOB:Locatable {}
    internal sealed class AI:Locatable {internal void SendMySpawn(Player p){throw new InvalidOperationException();}}
    internal partial class Map {
        internal uint ID=1002;internal bool RemoveAccepted=true;
        internal readonly SnapshotList<ILocatableObject> Objects=new SnapshotList<ILocatableObject>();
        internal object Search(uint id){return Objects.Values.FirstOrDefault(x=>x.UID==id);}
        internal IEnumerable<ILocatableObject> QueryScreen(ILocatableObject center){return Objects.Values.Where(x=>Math.Abs(x.Location.X-center.Location.X)<=18 && Math.Abs(x.Location.Y-center.Location.Y)<=18).ToArray();}
        internal bool Remove(ILocatableObject obj,bool update){if(!RemoveAccepted)return false;Objects.Remove(obj);return true;}
    }
    internal sealed class ClientDouble {internal bool Connected=true;}
    internal static class CombatDiagnostic {internal static void Wire(Player p,byte[] b,string label){}}
    internal static class CloneDouble {internal static byte[] UnsafeClone(this byte[] b){return (byte[])b.Clone();}}
    internal sealed class DMapDouble
    {
        internal int Checks;
        internal Func<int,int,bool> Valid=delegate(int x,int y){return true;};
        internal bool Check(int x,int y) { Checks++; return Valid(x,y); }
    }
    internal sealed class DMapHandlerDouble
    {
        internal readonly Dictionary<int,DMapDouble> Maps=new Dictionary<int,DMapDouble>();
    }
    internal sealed class RandomDouble
    {
        internal int Calls;
        internal int Next(int min,int max) { Calls++; if(min>max) throw new ArgumentException(); return min; }
    }
    internal static class Kernel
    {
        internal static readonly SnapshotList<Monster> ActiveMonsters=new SnapshotList<Monster>();
        internal static readonly DMapHandlerDouble DmapHandler=new DMapHandlerDouble();
        internal static readonly RandomDouble RND=new RandomDouble();
        internal static int Logs;
        internal static void WriteLine(object s) { Logs++; }
    }
    internal sealed class MonsterInfoDouble { internal int Mesh=100; }
    internal sealed class Publication
    {
        internal Token Token;
        internal uint Health;
        internal bool Killed,Removed;
        internal Point Location;
    }

    internal partial class Monster:Locatable {
        internal Monster(){UID=400001;Location=new Point(2,2);}
        internal uint Health,MaxHealth=100,StatusEffect1=32,_stateff2=7,ActiveTarget=1;
        internal bool Killed=true,Removed=true;
        internal bool Alive {get{return Health>0;}}
        internal bool ContainsFlag1(Core.Enum.Effect1 flag){return (StatusEffect1 & 32)!=0;}
        private Point centerSpawn=new Point(10,10);private int spread=1;
        internal DateTime NextAttack,NextMove,Died,ReadyToBeRemoved,ReadytoBeRevived;
        internal int RespawnRate=5;internal MonsterInfoDouble BaseMonster=new MonsterInfoDouble();
        internal readonly SnapshotList<uint> Targets=new SnapshotList<uint>();
        internal readonly List<Publication> Publications=new List<Publication>();
        internal Publication Observe(Token token){return new Publication{Token=token,Health=Health,Killed=Killed,Removed=Removed,Location=Location};}
    }
    internal partial class Player:Locatable {
        internal Player(){UID=1;Location=new Point(2,2);}
        internal bool UsesNative5987Game=true,FinishedLogin=true,Exchanging,SessionAccepted=true,WireAccepted=true;
        internal uint MapID;internal int WireAttempts,nativeScreenTraceCount;internal Action OnWire;
        internal ClientDouble Client=new ClientDouble();internal Monster Observed;
        private readonly SnapshotList<uint> _screenMonster=new SnapshotList<uint>(),_screenEntity=new SnapshotList<uint>(),_screenNpc=new SnapshotList<uint>(),_screenItems=new SnapshotList<uint>(),_screenAI=new SnapshotList<uint>(),_screenSob=new SnapshotList<uint>();
        internal readonly List<Token> Sent=new List<Token>();internal readonly List<Publication> NativePublications=new List<Publication>();
        internal bool CanAcceptSessionInput(){return SessionAccepted;}
        internal void Track(uint id){_screenMonster.Add(id);}
        internal bool Tracked(uint id){return _screenMonster.Contains(id);}
        internal void Send(byte[] data){var t=Token.Read(data);Sent.Add(t);if(Observed!=null){var pub=Observed.Observe(t);if(UsesNative5987Game)NativePublications.Add(pub);else Observed.Publications.Add(pub);}}
        internal bool SendWire(byte[] frame){WireAttempts++;if(!WireAccepted)return false;Send(frame);if(OnWire!=null)OnWire();return true;}
        internal void TraceNativeEntity(string phase,int opcode,int size){}
        // Other screen categories excluded; player discovery no-op.
        internal void SendSpawn(Player p){}
        internal void AddToScreenEntityList(uint id,bool send){}
        internal void RemoveFromScreenEntityList(uint id){}
        internal void AddToScreenAIList(uint id,bool send){throw new InvalidOperationException();}
        internal void RemoveFromScreenAIList(uint id){throw new InvalidOperationException();}
        internal void AddToScreenNpcList(uint id,bool send){throw new InvalidOperationException();}
        internal void RemoveFromScreenNpcList(uint id){throw new InvalidOperationException();}
        internal void AddtoScreenItemList(uint id,bool send){throw new InvalidOperationException();}
        internal void RemoveFromScreenItemList(uint id){throw new InvalidOperationException();}
        internal void AddtoScreenSobList(uint id,bool send){throw new InvalidOperationException();}
        internal void RemoveFromScreenSobList(uint id){throw new InvalidOperationException();}
    }
    internal static class Fixture
    {
        private static int count,failures;
        private static void Ready(Player p,Monster m) { p.RemoveFromScreenMobList(m.UID); p.Sent.Clear(); m.Health=m.MaxHealth; m.StatusEffect1=0; m.Killed=false; m.Removed=false; Kernel.ActiveMonsters.Remove(m); }
        private static void Require(bool b) { if(!b) throw new InvalidOperationException("Assertion failed"); }
        private static string Snapshot(Monster m)
        {
            return String.Join("|",new object[]{m.Health,m.StatusEffect1,m._stateff2,m.Killed,m.Removed,
                m.Location.X,m.Location.Y,m.NextAttack.Ticks,m.NextMove.Ticks,m.ActiveTarget,m.Targets.Count});
        }
        private static void Removed(Player p,Monster m,bool scheduled,int remaining)
        {
            Require(!p.Tracked(m.UID) && !m.Targets.Contains(p.UID) && m.Targets.Count==remaining);
            Require(Kernel.ActiveMonsters.Contains(m)==scheduled);
            Require(p.Sent.Count==1 && p.Sent[0].Kind=="remove" && p.Sent[0].Uid==m.UID);
        }
        private static void UnchangedRevive(Monster m,int randomCalls,int checks)
        {
            string before=Snapshot(m); m.Revive();
            Require(before==Snapshot(m) && m.Publications.Count==0 && Kernel.RND.Calls==randomCalls);
            DMap d; if(Kernel.DmapHandler.Maps.TryGetValue(1002,out d)) Require(d.Checks==checks);
        }
        private static void Revived(Monster m,int x,int y)
        {
            Require(m.Alive && m.Health==m.MaxHealth && !m.Killed && !m.Removed && m.StatusEffect1==0 && m._stateff2==0);
            Require(m.Location.X==x && m.Location.Y==y && m.NextAttack!=DateTime.MinValue && m.NextMove!=DateTime.MinValue);
            Require(m.Publications.Count==3);
            var a=m.Publications[0]; var b=m.Publications[1]; var c=m.Publications[2];
            Require(a.Token.Kind=="remove" && a.Health==0 && a.Killed && a.Removed && a.Location.X==2 && a.Location.Y==2);
            Require(b.Token.Kind=="spawn" && c.Token.Kind=="followup");
            Require(b.Health==m.MaxHealth && c.Health==m.MaxHealth && !b.Killed && !b.Removed && !c.Killed && !c.Removed);
            Require(b.Location.X==x && b.Location.Y==y && c.Location.X==x && c.Location.Y==y);
            Require(a.Token.Uid==m.UID && b.Token.Uid==m.UID && c.Token.Uid==m.UID);
        }
        private static void Case(string id,Action<Player,Monster,DMap> test)
        {
            count++;
            Kernel.ActiveMonsters.Clear(); Kernel.DmapHandler.Maps.Clear(); Kernel.RND.Calls=0; Kernel.Logs=0;
            var map=new Map(); var d=new DMap(); var m=new Monster(); var p=new Player();
            // Keep corpse timers safely in the future to isolate respawn selection.
            m.Died=DateTime.Now.AddDays(1); m.ReadyToBeRemoved=DateTime.Now.AddDays(1);
            m.ReadytoBeRevived=DateTime.Now.AddDays(1);
            m.Map=map; p.Map=map; map.Objects.Add(m); Kernel.DmapHandler.Maps.Add(1002,d);
            m.Targets.Add(p.UID); p.Track(m.UID); Kernel.ActiveMonsters.Add(m); SpawnPlayerPacket.Reject=false; SpawnPlayerPacket.OnEncode=null; var legacy=new Player { UID=99, UsesNative5987Game=false, Map=map, Observed=m }; map.Objects.Add(legacy);
            try { test(p,m,d); }
            catch(Exception ex) { failures++; Console.Error.WriteLine("FAIL "+id+" "+ex.GetType().Name); }
            finally { Kernel.ActiveMonsters.Clear(); Kernel.DmapHandler.Maps.Clear(); }
        }
        public static int Main()
        {
            Case("native-dead-last",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=true; p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,0); Require(m.ActiveTarget==0 && !m.Alive); });
            Case("native-living-last",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=true; m.Health=m.MaxHealth; p.RemoveFromScreenMobList(m.UID); Removed(p,m,false,0); Require(m.ActiveTarget==0 && m.Alive); });
            Case("native-dead-other",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=true; m.Targets.Add(2); p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,1); Require(m.Targets.Contains(2)); });
            Case("native-living-other",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=true; m.Health=m.MaxHealth; m.Targets.Add(2); p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,1); Require(m.Targets.Contains(2)); });
            Case("native-dead-not-registered",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=true; Kernel.ActiveMonsters.Remove(m); p.RemoveFromScreenMobList(m.UID); Removed(p,m,false,0); });
            Case("legacy-dead-last",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=false; p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,0); Require(m.ActiveTarget==0 && !m.Alive); });
            Case("legacy-living-last",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=false; m.Health=m.MaxHealth; p.RemoveFromScreenMobList(m.UID); Removed(p,m,false,0); Require(m.ActiveTarget==0 && m.Alive); });
            Case("legacy-dead-other",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=false; m.Targets.Add(2); p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,1); Require(m.Targets.Contains(2)); });
            Case("legacy-living-other",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=false; m.Health=m.MaxHealth; m.Targets.Add(2); p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,1); Require(m.Targets.Contains(2)); });
            Case("legacy-dead-not-registered",delegate(Player p,Monster m,DMap d) { p.UsesNative5987Game=false; Kernel.ActiveMonsters.Remove(m); p.RemoveFromScreenMobList(m.UID); Removed(p,m,false,0); });
            Case("native-map-null",delegate(Player p,Monster m,DMap d) { p.Map=null; p.RemoveFromScreenMobList(m.UID); Require(!p.Tracked(m.UID) && p.Sent.Count==1 && Kernel.ActiveMonsters.Contains(m) && m.Targets.Contains(p.UID)); });
            Case("revive-already-alive",delegate(Player p,Monster m,DMap d) { m.Health=m.MaxHealth; m.Killed=false; m.Removed=false; var before=Snapshot(m); m.Revive(); Require(before==Snapshot(m) && m.Publications.Count==0 && Kernel.RND.Calls==0); });
            Case("revive-map-null",delegate(Player p,Monster m,DMap d) { m.Map=null; UnchangedRevive(m,0,0); });
            Case("revive-missing-dmap",delegate(Player p,Monster m,DMap d) { Kernel.DmapHandler.Maps.Clear(); UnchangedRevive(m,0,0); Require(Kernel.Logs==1); });
            Case("revive-all-invalid",delegate(Player p,Monster m,DMap d) { d.Valid=delegate(int x,int y){return false;}; UnchangedRevive(m,22,12); });
            Case("revive-valid-new-cell",delegate(Player p,Monster m,DMap d) { m.Revive(); Revived(m,9,9); Require(Kernel.RND.Calls==2 && d.Checks==3); });
            Case("revive-valid-fallback",delegate(Player p,Monster m,DMap d) { d.Valid=delegate(int x,int y){return x==2 && y==2;}; m.Revive(); Revived(m,2,2); Require(Kernel.RND.Calls==22 && d.Checks==12); });
            Case("revive-second-call-noop",delegate(Player p,Monster m,DMap d) { m.Revive(); Revived(m,9,9); var before=Snapshot(m); int calls=Kernel.RND.Calls; m.Revive(); Require(before==Snapshot(m) && m.Publications.Count==3 && calls==Kernel.RND.Calls); });
            Case("normal-dead-not-due",delegate(Player p,Monster m,DMap d) { m.BaseMonster.Mesh=100; m.ReadytoBeRevived=DateTime.Now.AddDays(1); p.RemoveFromScreenMobList(m.UID); SchedulerProjection.NormalTick(); Require(!m.Alive && Kernel.ActiveMonsters.Contains(m) && m.Publications.Count==0); });
            Case("normal-dead-due",delegate(Player p,Monster m,DMap d) { m.BaseMonster.Mesh=100; m.ReadytoBeRevived=DateTime.Now.AddDays(-1); p.RemoveFromScreenMobList(m.UID); SchedulerProjection.NormalTick(); Revived(m,9,9); Require(!Kernel.ActiveMonsters.Contains(m)); });
            Case("normal-invalid-due",delegate(Player p,Monster m,DMap d) { m.BaseMonster.Mesh=100; m.ReadytoBeRevived=DateTime.Now.AddDays(-1); d.Valid=delegate(int x,int y){return false;}; p.RemoveFromScreenMobList(m.UID); SchedulerProjection.NormalTick(); Require(!m.Alive && Kernel.ActiveMonsters.Contains(m) && m.Killed && m.Removed && m.Publications.Count==0); });
            Case("normal-living-targetless",delegate(Player p,Monster m,DMap d) { m.BaseMonster.Mesh=100; m.Health=m.MaxHealth; m.Killed=false; m.Removed=false; m.Targets.Clear(); m.ActiveTarget=0; SchedulerProjection.NormalTick(); Require(!Kernel.ActiveMonsters.Contains(m) && m.Publications.Count==0); });
            Case("guard-dead-not-due",delegate(Player p,Monster m,DMap d) { m.BaseMonster.Mesh=900; m.ReadytoBeRevived=DateTime.Now.AddDays(1); p.RemoveFromScreenMobList(m.UID); SchedulerProjection.GuardTick(); Require(!m.Alive && Kernel.ActiveMonsters.Contains(m) && m.Publications.Count==0); });
            Case("guard-dead-due",delegate(Player p,Monster m,DMap d) { m.BaseMonster.Mesh=900; m.ReadytoBeRevived=DateTime.Now.AddDays(-1); p.RemoveFromScreenMobList(m.UID); SchedulerProjection.GuardTick(); Revived(m,9,9); Require(!Kernel.ActiveMonsters.Contains(m)); });
            Case("guard-invalid-due",delegate(Player p,Monster m,DMap d) { m.BaseMonster.Mesh=900; m.ReadytoBeRevived=DateTime.Now.AddDays(-1); d.Valid=delegate(int x,int y){return false;}; p.RemoveFromScreenMobList(m.UID); SchedulerProjection.GuardTick(); Require(!m.Alive && Kernel.ActiveMonsters.Contains(m) && m.Killed && m.Removed && m.Publications.Count==0); });
            Case("guard-living-targetless",delegate(Player p,Monster m,DMap d) { m.BaseMonster.Mesh=900; m.Health=m.MaxHealth; m.Killed=false; m.Removed=false; m.Targets.Clear(); m.ActiveTarget=0; SchedulerProjection.GuardTick(); Require(!Kernel.ActiveMonsters.Contains(m) && m.Publications.Count==0); });
            Case("insert-player-tracked",delegate(Player p,Monster m,DMapDouble d) { Ready(p,m); SpawnPlayerPacket.OnEncode=delegate { Require(p.Map.Objects.Contains(p) && object.ReferenceEquals(p.Map.Search(m.UID),m)); }; Require(p.Map.Insert(p)); Require(p.Tracked(m.UID) && m.Targets.Contains(p.UID) && p.WireAttempts==1 && p.Sent.Count==1 && p.Sent[0].Kind=="spawn"); });
            Case("insert-monster-tracked",delegate(Player p,Monster m,DMapDouble d) { Ready(p,m); var map=p.Map; map.Objects.Remove(m); map.Objects.Add(p); SpawnPlayerPacket.OnEncode=delegate { Require(object.ReferenceEquals(map.Search(m.UID),m)); }; Require(map.Insert(m)); Require(p.Tracked(m.UID) && m.Targets.Contains(p.UID) && p.WireAttempts==1 && p.Sent.Count==1 && p.Sent[0].Kind=="spawn"); Require(!map.Insert(m) && p.WireAttempts==1); });
            Case("old-map-detach-core",delegate(Player p,Monster m,DMapDouble d) { Ready(p,m); var old=p.Map; old.Objects.Add(p); p.AddToScreenMobList(m.UID,true); p.Sent.Clear(); var next=new Map(); Require(p.CoreTransferProjection(next,1003,20,20,true)); Require(!old.Objects.Contains(p) && p.Map==next && !p.Tracked(m.UID) && !m.Targets.Contains(p.UID) && !Kernel.ActiveMonsters.Contains(m) && p.Sent.Count==0); });
            Case("old-map-detach-dynamic-dead",delegate(Player p,Monster m,DMapDouble d) { p.Map.Objects.Add(p); var next=new Map(); Require(p.DynamicTransferProjection(next,1003,20,20)); Require(p.Map==next && !p.Tracked(m.UID) && !m.Targets.Contains(p.UID) && Kernel.ActiveMonsters.Contains(m) && p.Sent.Count==0); });
            Case("old-map-committed-remove-failure",delegate(Player p,Monster m,DMapDouble d) { var old=p.Map; old.RemoveAccepted=false; Require(!p.CoreTransferProjection(new Map(),1003,20,20,true)); Require(p.Map==old && p.Tracked(m.UID) && m.Targets.Contains(p.UID) && p.Sent.Count==0); });
            Case("refresh-remove-respawn",delegate(Player p,Monster m,DMapDouble d) { Ready(p,m); p.AddToScreenMobList(m.UID,true); p.Sent.Clear(); SpawnPlayerPacket.OnEncode=delegate { Require(!p.Tracked(m.UID) && !m.Targets.Contains(p.UID) && !Kernel.ActiveMonsters.Contains(m) && p.Sent.Count==1 && p.Sent[0].Kind=="remove"); }; Require(p.UpdateBroadcastSet(true)); Require(p.Sent.Count==2 && p.Sent[0].Kind=="remove" && p.Sent[1].Kind=="spawn" && p.Tracked(m.UID) && m.Targets.Contains(p.UID) && Kernel.ActiveMonsters.Contains(m)); });
            Case("respawn-native-phases",delegate(Player p,Monster m,DMapDouble d) { p.Map.Objects.Add(p); p.Observed=m; p.OnWire=delegate { Require(!p.Tracked(m.UID) && !m.Targets.Contains(p.UID)); }; m.Revive(); Require(p.Sent.Count==3 && p.Sent[0].Kind=="remove" && p.Sent[1].Kind=="spawn" && p.Sent[2].Kind=="followup" && p.Tracked(m.UID) && m.Targets.Contains(p.UID)); Require(p.NativePublications[0].Health==0 && p.NativePublications[1].Health==m.MaxHealth && p.NativePublications[2].Location.X==9); });
            Case("respawn-encoder-rejected",delegate(Player p,Monster m,DMapDouble d) { p.Map.Objects.Add(p); SpawnPlayerPacket.Reject=true; m.Revive(); Require(p.Sent.Count==1 && p.Sent[0].Kind=="remove" && p.WireAttempts==0 && !p.Tracked(m.UID) && !m.Targets.Contains(p.UID)); });
            Case("respawn-transport-rejected",delegate(Player p,Monster m,DMapDouble d) { p.Map.Objects.Add(p); p.WireAccepted=false; m.Revive(); Require(p.Sent.Count==1 && p.Sent[0].Kind=="remove" && p.WireAttempts==1 && !p.Tracked(m.UID) && !m.Targets.Contains(p.UID)); });
            Case("eligibility-lost-during-encode",delegate(Player p,Monster m,DMapDouble d) { Ready(p,m); SpawnPlayerPacket.OnEncode=delegate { p.Exchanging=true; }; p.AddToScreenMobList(m.UID,true); Require(p.WireAttempts==0 && !p.Tracked(m.UID) && !m.Targets.Contains(p.UID)); });
            Case("eligibility-lost-after-send",delegate(Player p,Monster m,DMapDouble d) { Ready(p,m); p.OnWire=delegate { p.Exchanging=true; }; p.AddToScreenMobList(m.UID,true); Require(p.WireAttempts==1 && p.Sent.Count==1 && !p.Tracked(m.UID) && !m.Targets.Contains(p.UID)); });
            Case("sequential-duplicate-suppression",delegate(Player p,Monster m,DMapDouble d) { Ready(p,m); p.AddToScreenMobList(m.UID,true); p.AddToScreenMobList(m.UID,true); Require(p.UpdateBroadcastSet()); Require(p.WireAttempts==1 && p.Sent.Count==1 && p.Tracked(m.UID) && m.Targets.Count==1 && Kernel.ActiveMonsters.Count==1); });
            if(count!=38) return 2;
            Console.WriteLine("MOB07_COMBINED_FIXTURE cases="+count+" failures="+failures);
            return failures==0 ? 0 : 1;
        }
    }
}
