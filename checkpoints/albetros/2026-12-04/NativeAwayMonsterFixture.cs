using System;
using System.Linq;
using System.Collections.Generic;
using Albetros.Core.Enum;
namespace Albetros.Core.Enum { public enum Effect1 { Dead } }
enum ConquerAction { None=0, Sit=250, Dance=1 }
interface ILocatableObject {}
class SocketStub { public bool Connected=true; }
class MapStub {
 public Monster Mob; public ILocatableObject[] Observers=new ILocatableObject[0];
 public object Search(uint id){return Mob!=null&&Mob.UID==id?Mob:null;}
 public IEnumerable<ILocatableObject> QueryScreen(Monster m){return Observers;}
}
static class Kernel { public static List<Monster> ActiveMonsters=new List<Monster>(); }
static class SpawnPlayerPacket {
 public static bool Reject;
 public static byte[] Create(Monster m){return new byte[]{1};}
 public static byte[] EncodeNativeMonster(byte[] b){return Reject?null:b;}
}
namespace Packet { static class SpawnPlayerPacket { public static byte[] Create(Monster m){return new byte[]{1};} } }
static class Extensions { public static byte[] UnsafeClone(this byte[] b){return (byte[])b.Clone();} }
abstract class Entity : ILocatableObject { public abstract void SendToScreen(byte[] data,bool self); }
class Monster : Entity {
 public uint UID=400001; public int X=100,Y=100;public bool Alive=true,DeadFlag;
 public MapStub Map;public List<uint> Targets=new List<uint>();
 public bool ContainsFlag1(Effect1 f){return DeadFlag;}
         public override void SendToScreen(byte[] data, bool self)
        {
            try
            {
                if (Map == null)
                    return;
                var toSend = from I in Map.QueryScreen(this)
                             where I is Player && (I as Player).FinishedLogin
                             select I;

                // Snapshot once; disconnected observers must not abort the broadcast.
                foreach (ILocatableObject i in toSend.ToArray())
                {
                    Player role = i as Player;
                    if (role != null )
                    {
                        if (role.Client == null || !role.Client.Connected) continue;
                        if (!role.FinishedLogin) continue;
                        // A relative step assumes a prior spawn. A newly observed
                        // monster spawns at its current position instead of moving twice.
                        if (role.UsesNative5987Game && data != null && data.Length == 32 &&
                            BitConverter.ToUInt16(data, 0) == 24 && BitConverter.ToUInt16(data, 2) == 10005 &&
                            BitConverter.ToUInt32(data, 8) == UID && !role.HasNativeMonsterSpawn(this))
                        {
                            role.AddToScreenMobList(UID, true);
                            continue;
                        }
                        role.Send(data.UnsafeClone());
                    }
                }
            }
            catch (Exception P) { Console.WriteLine(P); }
        }       
       
}
class Player : ILocatableObject {
 public uint UID;public int X=100,Y=100;public bool FinishedLogin=true,UsesNative5987Game=true,Owner=true,WireOk=true;
 public MapStub Map;public SocketStub Client=new SocketStub();
 public int Spawns,Updates;
 public List<uint> _screenMonster=new List<uint>();
 public bool CanAcceptSessionInput(){return Owner;}
 public bool SendWire(byte[] b){Spawns++;return WireOk;}
 public void Send(byte[] b){Updates++;}
 public void TraceNativeEntity(string phase,int opcode,int size){}
         internal bool HasNativeMonsterSpawn(Monster mob)
        {
            return mob != null && mob.Alive && FinishedLogin && CanAcceptSessionInput() &&
                Client != null && Client.Connected && Map != null &&
                object.ReferenceEquals(Map, mob.Map) &&
                Math.Abs((long)mob.X - X) <= 18 && Math.Abs((long)mob.Y - Y) <= 18 &&
                _screenMonster.Contains(mob.UID);
        }

        private void RegisterMonsterTarget(Monster mob)
        {
            if (!mob.Targets.Contains(UID)) mob.Targets.Add(UID);
            if (!Kernel.ActiveMonsters.Contains(mob)) Kernel.ActiveMonsters.Add(mob);
        }

        public void AddToScreenMobList(uint id, bool sendMsg)
        {

            if (UsesNative5987Game && sendMsg)
            {
                if (!FinishedLogin || !CanAcceptSessionInput() || Client == null ||
                    !Client.Connected || Map == null || _screenMonster.Contains(id)) return;
                var mob = Map.Search(id) as Monster;
                if (mob == null || !mob.Alive || mob.ContainsFlag1(Albetros.Core.Enum.Effect1.Dead) ||
                    !object.ReferenceEquals(Map, mob.Map) ||
                    Math.Abs((long)mob.X - X) > 18 || Math.Abs((long)mob.Y - Y) > 18) return;
                var frame = SpawnPlayerPacket.EncodeNativeMonster(SpawnPlayerPacket.Create(mob));
                if (frame == null) { TraceNativeEntity("encode_rejected", 10014, 0); return; }
                if (SendWire(frame))
                {
                    _screenMonster.Add(id);
                    if (HasNativeMonsterSpawn(mob)) RegisterMonsterTarget(mob);
                }
                return;
            }
            if (_screenMonster.Contains(id)) return;
            _screenMonster.Add(id);
            if (sendMsg)
            {
                var obj = Map.Search(id);
                if (obj == null) return;

                var client = obj as Monster;
                if (client == null || client.ContainsFlag1(Albetros.Core.Enum.Effect1.Dead) || !client.Alive)
                    return;
                Send(Packet.SpawnPlayerPacket.Create(client));
            }
        }

}
static class Handler {
         internal static ConquerAction NativeAwayPosture(bool alive, bool wasAway, bool away, ConquerAction current)
        {
            if (!alive) return current;
            if (away) return ConquerAction.Sit;
            return wasAway && current == ConquerAction.Sit ? ConquerAction.None : current;
        }


}
class Fixture {
 static int n;
 static void Check(bool b,string label){if(!b)throw new Exception(label);n++;}
 static Player New(MapStub map,uint uid){return new Player{Map=map,UID=uid};}
 static void Main(){
  Check(Handler.NativeAwayPosture(true,false,true,ConquerAction.None)==ConquerAction.Sit,"away sit");
  Check(Handler.NativeAwayPosture(true,true,false,ConquerAction.Sit)==ConquerAction.None,"away stand");
  Check(Handler.NativeAwayPosture(true,false,false,ConquerAction.Sit)==ConquerAction.Sit,"manual sit preserved");
  Check(Handler.NativeAwayPosture(true,true,false,ConquerAction.Dance)==ConquerAction.Dance,"other action preserved");
  Check(Handler.NativeAwayPosture(false,false,true,ConquerAction.None)==ConquerAction.None,"dead not sit");
  var map=new MapStub();var mob=new Monster{Map=map};map.Mob=mob;
  var a=New(map,1);a.WireOk=false;
  a.AddToScreenMobList(mob.UID,true);
  Check(a.Spawns==1&&!a.HasNativeMonsterSpawn(mob)&&!mob.Targets.Contains(a.UID),"failed spawn no target");
  a.WireOk=true;a.AddToScreenMobList(mob.UID,true);
  Check(a.HasNativeMonsterSpawn(mob)&&mob.Targets.Contains(a.UID)&&Kernel.ActiveMonsters.Contains(mob),"successful spawn tracks target");
  a.AddToScreenMobList(mob.UID,true);Check(a.Spawns==2&&mob.Targets.Count==1,"no repeat spawn");
  var b=New(map,2);var c=New(map,3);c.Client.Connected=false;
  var legacy=New(map,4);legacy.UsesNative5987Game=false;
  map.Observers=new ILocatableObject[]{c,a,b,legacy};
  var step=new byte[32];Buffer.BlockCopy(BitConverter.GetBytes((ushort)24),0,step,0,2);Buffer.BlockCopy(BitConverter.GetBytes((ushort)10005),0,step,2,2);Buffer.BlockCopy(BitConverter.GetBytes(mob.UID),0,step,8,4);
  mob.SendToScreen(step,false);
  Check(a.Updates==1,"tracked receives movement");Check(b.Spawns==1&&b.Updates==0&&b.HasNativeMonsterSpawn(mob),"new observer receives spawn not relative step");Check(c.Spawns==0&&c.Updates==0,"disconnected ignored");Check(legacy.Updates==1&&legacy.Spawns==0,"legacy unchanged");
  mob.SendToScreen(step,false);Check(b.Updates==1&&b.Spawns==1,"later relative step");
  a.X=119;Check(!a.HasNativeMonsterSpawn(mob),"outside screen");a.X=118;Check(a.HasNativeMonsterSpawn(mob),"boundary");
  a.Map=new MapStub();Check(!a.HasNativeMonsterSpawn(mob),"wrong map");a.Map=map;a.Owner=false;Check(!a.HasNativeMonsterSpawn(mob),"stale owner");a.Owner=true;
  mob.Alive=false;Check(!a.HasNativeMonsterSpawn(mob),"dead monster");mob.Alive=true;
  var far=New(map,5);far.X=119;far.AddToScreenMobList(mob.UID,true);Check(far.Spawns==0&&!mob.Targets.Contains(far.UID),"no far spawn");
  var fail=New(map,6);SpawnPlayerPacket.Reject=true;fail.AddToScreenMobList(mob.UID,true);Check(fail.Spawns==0&&!mob.Targets.Contains(fail.UID),"encoder failure");SpawnPlayerPacket.Reject=false;
  Console.WriteLine("NATIVE_AWAY_MONSTER_FIXTURE_PASS "+n);
 }
}
