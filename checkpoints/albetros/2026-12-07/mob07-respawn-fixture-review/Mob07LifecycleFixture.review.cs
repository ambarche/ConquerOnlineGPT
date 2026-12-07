using System;
using System.Collections.Generic;
using Core.Space;
using Packet;

// Standalone doubles. Packet tokens never contain wire bytes.
namespace Core.Space
{
    internal struct Point
    {
        internal int X, Y;
        internal Point(int x,int y) { X=x; Y=y; }
    }
}
namespace Packet
{
    internal enum DataAction { RemoveEntity }
    internal sealed class Token
    {
        internal readonly string Kind;
        internal readonly uint Uid;
        internal Token(string kind,uint uid) { Kind=kind; Uid=uid; }
    }
    internal static class DataPacket
    {
        internal static Token Create(uint id,DataAction action,int a,int b,int c,int d,int e,int f)
        { return new Token("remove",id); }
        internal static Token GeneralDataA(uint id,int a,int b,int c,int d,int e,ushort x,ushort y)
        { return new Token("followup",id); }
    }
    internal static class SpawnPlayerPacket
    {
        internal static Token Create(ClassicEvolution.Review.Mob07.Monster m)
        { return new Token("spawn",m.UID); }
    }
}
namespace ClassicEvolution.Review.Mob07
{
    internal sealed class SnapshotList<T>
    {
        private readonly List<T> list=new List<T>();
        internal T[] Values { get { return list.ToArray(); } }
        internal int Count { get { return list.Count; } }
        internal void Add(T item) { list.Add(item); }
        internal bool Contains(T item) { return list.Contains(item); }
        internal void Remove(T item) { list.Remove(item); }
        internal void Clear() { list.Clear(); }
    }
    internal sealed class MapDouble
    {
        internal uint ID=1002;
        internal readonly Dictionary<uint,Monster> Mobs=new Dictionary<uint,Monster>();
        internal object Search(uint id) { Monster m; return Mobs.TryGetValue(id,out m) ? m : null; }
    }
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
        internal static void WriteLine(string s) { Logs++; }
    }
    internal sealed class MonsterInfoDouble { internal int Mesh=100; }
    internal sealed class Publication
    {
        internal Token Token;
        internal uint Health;
        internal bool Killed,Removed;
        internal Point Location;
    }
    internal partial class Monster
    {
        internal uint UID=400001, Health, MaxHealth=100, StatusEffect1=32, _stateff2=7, ActiveTarget=1;
        internal bool Killed=true, Removed=true;
        internal bool Alive { get { return Health>0; } }
        internal MapDouble Map;
        internal Point Location=new Point(2,2);
        private Point centerSpawn=new Point(10,10);
        private int spread=1;
        internal DateTime NextAttack,NextMove,Died,ReadyToBeRemoved,ReadytoBeRevived;
        internal int RespawnRate=5;
        internal MonsterInfoDouble BaseMonster=new MonsterInfoDouble();
        internal readonly SnapshotList<uint> Targets=new SnapshotList<uint>();
        internal readonly List<Publication> Publications=new List<Publication>();
        internal void SendToScreen(Token data,bool self)
        {
            Publications.Add(new Publication { Token=data, Health=Health, Killed=Killed, Removed=Removed, Location=Location });
        }
    }
    internal partial class Player
    {
        internal uint UID=1;
        internal bool UsesNative5987Game=true;
        internal MapDouble Map;
        private readonly SnapshotList<uint> _screenMonster=new SnapshotList<uint>();
        internal readonly List<Token> Sent=new List<Token>();
        internal void Track(uint id) { _screenMonster.Add(id); }
        internal bool Tracked(uint id) { return _screenMonster.Contains(id); }
        private void Send(Token token) { Sent.Add(token); }
    }
    internal static class Fixture
    {
        private static int count,failures;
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
            DMapDouble d; if(Kernel.DmapHandler.Maps.TryGetValue(1002,out d)) Require(d.Checks==checks);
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
        private static void Case(string id,Action<Player,Monster,DMapDouble> test)
        {
            count++;
            Kernel.ActiveMonsters.Clear(); Kernel.DmapHandler.Maps.Clear(); Kernel.RND.Calls=0; Kernel.Logs=0;
            var map=new MapDouble(); var d=new DMapDouble(); var m=new Monster(); var p=new Player();
            // Keep corpse timers safely in the future to isolate respawn selection.
            m.Died=DateTime.Now.AddDays(1); m.ReadyToBeRemoved=DateTime.Now.AddDays(1);
            m.ReadytoBeRevived=DateTime.Now.AddDays(1);
            m.Map=map; p.Map=map; map.Mobs.Add(m.UID,m); Kernel.DmapHandler.Maps.Add(1002,d);
            m.Targets.Add(p.UID); p.Track(m.UID); Kernel.ActiveMonsters.Add(m);
            try { test(p,m,d); }
            catch(Exception ex) { failures++; Console.Error.WriteLine("FAIL "+id+" "+ex.GetType().Name); }
            finally { Kernel.ActiveMonsters.Clear(); Kernel.DmapHandler.Maps.Clear(); }
        }
        public static int Main()
        {
            Case("native-dead-last",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=true; p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,0); Require(m.ActiveTarget==0 && !m.Alive); });
            Case("native-living-last",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=true; m.Health=m.MaxHealth; p.RemoveFromScreenMobList(m.UID); Removed(p,m,false,0); Require(m.ActiveTarget==0 && m.Alive); });
            Case("native-dead-other",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=true; m.Targets.Add(2); p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,1); Require(m.Targets.Contains(2)); });
            Case("native-living-other",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=true; m.Health=m.MaxHealth; m.Targets.Add(2); p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,1); Require(m.Targets.Contains(2)); });
            Case("native-dead-not-registered",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=true; Kernel.ActiveMonsters.Remove(m); p.RemoveFromScreenMobList(m.UID); Removed(p,m,false,0); });
            Case("legacy-dead-last",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=false; p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,0); Require(m.ActiveTarget==0 && !m.Alive); });
            Case("legacy-living-last",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=false; m.Health=m.MaxHealth; p.RemoveFromScreenMobList(m.UID); Removed(p,m,false,0); Require(m.ActiveTarget==0 && m.Alive); });
            Case("legacy-dead-other",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=false; m.Targets.Add(2); p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,1); Require(m.Targets.Contains(2)); });
            Case("legacy-living-other",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=false; m.Health=m.MaxHealth; m.Targets.Add(2); p.RemoveFromScreenMobList(m.UID); Removed(p,m,true,1); Require(m.Targets.Contains(2)); });
            Case("legacy-dead-not-registered",delegate(Player p,Monster m,DMapDouble d) { p.UsesNative5987Game=false; Kernel.ActiveMonsters.Remove(m); p.RemoveFromScreenMobList(m.UID); Removed(p,m,false,0); });
            Case("native-map-null",delegate(Player p,Monster m,DMapDouble d) { p.Map=null; p.RemoveFromScreenMobList(m.UID); Require(!p.Tracked(m.UID) && p.Sent.Count==1 && Kernel.ActiveMonsters.Contains(m) && m.Targets.Contains(p.UID)); });
            Case("revive-already-alive",delegate(Player p,Monster m,DMapDouble d) { m.Health=m.MaxHealth; m.Killed=false; m.Removed=false; var before=Snapshot(m); m.Revive(); Require(before==Snapshot(m) && m.Publications.Count==0 && Kernel.RND.Calls==0); });
            Case("revive-map-null",delegate(Player p,Monster m,DMapDouble d) { m.Map=null; UnchangedRevive(m,0,0); });
            Case("revive-missing-dmap",delegate(Player p,Monster m,DMapDouble d) { Kernel.DmapHandler.Maps.Clear(); UnchangedRevive(m,0,0); Require(Kernel.Logs==1); });
            Case("revive-all-invalid",delegate(Player p,Monster m,DMapDouble d) { d.Valid=delegate(int x,int y){return false;}; UnchangedRevive(m,22,12); });
            Case("revive-valid-new-cell",delegate(Player p,Monster m,DMapDouble d) { m.Revive(); Revived(m,9,9); Require(Kernel.RND.Calls==2 && d.Checks==3); });
            Case("revive-valid-fallback",delegate(Player p,Monster m,DMapDouble d) { d.Valid=delegate(int x,int y){return x==2 && y==2;}; m.Revive(); Revived(m,2,2); Require(Kernel.RND.Calls==22 && d.Checks==12); });
            Case("revive-second-call-noop",delegate(Player p,Monster m,DMapDouble d) { m.Revive(); Revived(m,9,9); var before=Snapshot(m); int calls=Kernel.RND.Calls; m.Revive(); Require(before==Snapshot(m) && m.Publications.Count==3 && calls==Kernel.RND.Calls); });
            Case("normal-dead-not-due",delegate(Player p,Monster m,DMapDouble d) { m.BaseMonster.Mesh=100; m.ReadytoBeRevived=DateTime.Now.AddDays(1); p.RemoveFromScreenMobList(m.UID); SchedulerProjection.NormalTick(); Require(!m.Alive && Kernel.ActiveMonsters.Contains(m) && m.Publications.Count==0); });
            Case("normal-dead-due",delegate(Player p,Monster m,DMapDouble d) { m.BaseMonster.Mesh=100; m.ReadytoBeRevived=DateTime.Now.AddDays(-1); p.RemoveFromScreenMobList(m.UID); SchedulerProjection.NormalTick(); Revived(m,9,9); Require(!Kernel.ActiveMonsters.Contains(m)); });
            Case("normal-invalid-due",delegate(Player p,Monster m,DMapDouble d) { m.BaseMonster.Mesh=100; m.ReadytoBeRevived=DateTime.Now.AddDays(-1); d.Valid=delegate(int x,int y){return false;}; p.RemoveFromScreenMobList(m.UID); SchedulerProjection.NormalTick(); Require(!m.Alive && Kernel.ActiveMonsters.Contains(m) && m.Killed && m.Removed && m.Publications.Count==0); });
            Case("normal-living-targetless",delegate(Player p,Monster m,DMapDouble d) { m.BaseMonster.Mesh=100; m.Health=m.MaxHealth; m.Killed=false; m.Removed=false; m.Targets.Clear(); m.ActiveTarget=0; SchedulerProjection.NormalTick(); Require(!Kernel.ActiveMonsters.Contains(m) && m.Publications.Count==0); });
            Case("guard-dead-not-due",delegate(Player p,Monster m,DMapDouble d) { m.BaseMonster.Mesh=900; m.ReadytoBeRevived=DateTime.Now.AddDays(1); p.RemoveFromScreenMobList(m.UID); SchedulerProjection.GuardTick(); Require(!m.Alive && Kernel.ActiveMonsters.Contains(m) && m.Publications.Count==0); });
            Case("guard-dead-due",delegate(Player p,Monster m,DMapDouble d) { m.BaseMonster.Mesh=900; m.ReadytoBeRevived=DateTime.Now.AddDays(-1); p.RemoveFromScreenMobList(m.UID); SchedulerProjection.GuardTick(); Revived(m,9,9); Require(!Kernel.ActiveMonsters.Contains(m)); });
            Case("guard-invalid-due",delegate(Player p,Monster m,DMapDouble d) { m.BaseMonster.Mesh=900; m.ReadytoBeRevived=DateTime.Now.AddDays(-1); d.Valid=delegate(int x,int y){return false;}; p.RemoveFromScreenMobList(m.UID); SchedulerProjection.GuardTick(); Require(!m.Alive && Kernel.ActiveMonsters.Contains(m) && m.Killed && m.Removed && m.Publications.Count==0); });
            Case("guard-living-targetless",delegate(Player p,Monster m,DMapDouble d) { m.BaseMonster.Mesh=900; m.Health=m.MaxHealth; m.Killed=false; m.Removed=false; m.Targets.Clear(); m.ActiveTarget=0; SchedulerProjection.GuardTick(); Require(!Kernel.ActiveMonsters.Contains(m) && m.Publications.Count==0); });
            if(count!=26) return 2;
            Console.WriteLine("MOB07_RESPAWN_FIXTURE cases="+count+" failures="+failures);
            return failures==0 ? 0 : 1;
        }
    }
}
