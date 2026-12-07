using System;
using System.Linq;
using System.Collections.Generic;
using Core.Space;
using Packet;
namespace ClassicEvolution.Review.Mob07
{
    internal partial class Monster
    {
       public void Revive()
       {
           try
           {
               if (Alive || Map == null) return;
               if (!Kernel.DmapHandler.Maps.ContainsKey((int)Map.ID))
               {
                   Kernel.WriteLine("NO MAP FOR ID: " + Map.ID);
                   return;
               }
               Point newLoc = new Core.Space.Point(Kernel.RND.Next(centerSpawn.X - spread, centerSpawn.X + spread), Kernel.RND.Next(centerSpawn.Y - spread, centerSpawn.Y + spread));
               for (int tries = 0; tries < 10 && !Kernel.DmapHandler.Maps[(int)Map.ID].Check(newLoc.X, newLoc.Y); tries++)
               {
                   newLoc = new Core.Space.Point(Kernel.RND.Next(centerSpawn.X - spread, centerSpawn.X + spread), Kernel.RND.Next(centerSpawn.Y - spread, centerSpawn.Y + spread));
               } 
               if (!Kernel.DmapHandler.Maps[(int)Map.ID].Check(newLoc.X, newLoc.Y)) newLoc = Location;
               if (!Kernel.DmapHandler.Maps[(int) Map.ID].Check(newLoc.X, newLoc.Y)) return;
               BroadcastToScreen(DataPacket.Create(UID, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0), RespawnPublication.Remove);
               StatusEffect1 = 0;
               _stateff2 = 0;
               Location = newLoc;
               // A revived monster must not be processed by its previous death timers.
               Killed = false;
               Removed = false;
               Health = MaxHealth;
               this.NextAttack = DateTime.Now.AddSeconds(2);
               this.NextMove = DateTime.Now.AddSeconds(2);
               BroadcastToScreen(SpawnPlayerPacket.Create(this), RespawnPublication.Spawn);
               BroadcastToScreen(Packet.DataPacket.GeneralDataA(UID, 0, 0, 0, 134, 1, (ushort) Location.X, (ushort) this.Location.Y), RespawnPublication.Followup);
           }
           catch
           {
           }
       }
        private enum RespawnPublication { None, Remove, Spawn, Followup }
        public override void SendToScreen(byte[] data, bool self)
        {
            BroadcastToScreen(data, RespawnPublication.None);
        }
        private void BroadcastToScreen(byte[] data, RespawnPublication publication)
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
                        if (role.UsesNative5987Game && publication != RespawnPublication.None)
                        {
                            if (!object.ReferenceEquals(role.Map, Map)) continue;
                            if (publication == RespawnPublication.Remove)
                            {
                                role.RemoveFromScreenMobList(UID);
                                continue;
                            }
                            if (publication == RespawnPublication.Spawn)
                            {
                                role.AddToScreenMobList(UID, true);
                                continue;
                            }
                            if (!role.HasNativeMonsterSpawn(this)) continue;
                        }
                        // A relative step assumes a prior spawn. A newly observed
                        // monster spawns at its current position instead of moving twice.
                        if (role.UsesNative5987Game && data != null && data.Length == 32 &&
                            BitConverter.ToUInt16(data, 0) == 24 && BitConverter.ToUInt16(data, 2) == 10005 &&
                            BitConverter.ToUInt32(data, 8) == UID && !role.HasNativeMonsterSpawn(this))
                        {
                            role.AddToScreenMobList(UID, true);
                            continue;
                        }
                        CombatDiagnostic.Wire(role, data, "monster_observer_eligible");
                        role.Send(data.UnsafeClone());
                    }
                }
            }
            catch (Exception P) { Console.WriteLine(P); }
        }       
    }
    internal partial class Player
    {
        private bool NativeMonsterSpawnEligible(Monster mob)
        {
            return UsesNative5987Game && !Exchanging && mob != null && mob.Alive &&
                !mob.ContainsFlag1(Core.Enum.Effect1.Dead) && FinishedLogin && CanAcceptSessionInput() &&
                Client != null && Client.Connected && Map != null &&
                object.ReferenceEquals(Map, mob.Map) &&
                Math.Abs((long)mob.X - X) <= 18 && Math.Abs((long)mob.Y - Y) <= 18;
        }
        internal bool HasNativeMonsterSpawn(Monster mob)
        {
            return NativeMonsterSpawnEligible(mob) && _screenMonster.Contains(mob.UID);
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
                if (!NativeMonsterSpawnEligible(mob)) return;
                var frame = SpawnPlayerPacket.EncodeNativeMonster(SpawnPlayerPacket.Create(mob));
                if (frame == null) { TraceNativeEntity("encode_rejected", 10014, 0); return; }
                if (!NativeMonsterSpawnEligible(mob) || _screenMonster.Contains(id)) return;
                if (SendWire(frame) && NativeMonsterSpawnEligible(mob))
                {
                    if (!_screenMonster.Contains(id)) _screenMonster.Add(id);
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
                if (client == null || client.ContainsFlag1(Core.Enum.Effect1.Dead) || !client.Alive)
                    return;
                Send(Packet.SpawnPlayerPacket.Create(client));
            }
        }
        private void DetachNativeMonsterTracking()
        {
            if (!UsesNative5987Game) return;
            foreach (var id in _screenMonster.Values)
                DetachNativeMonsterTarget(id);
        }
        private void DetachNativeMonsterTarget(uint entityId)
        {
            _screenMonster.Remove(entityId);
            var mob = Map == null ? null : Map.Search(entityId) as Monster;
            if (mob == null) return;
            mob.Targets.Remove(UID);
            if (mob.Targets.Count == 0)
            {
                mob.ActiveTarget = 0;
                // The monster worker owns pending corpse cleanup and respawn.
                if (mob.Alive) Kernel.ActiveMonsters.Remove(mob);
            }
        }
        public void RemoveFromScreenMobList(uint entityId)
        {
            var msg = DataPacket.Create(entityId, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0);
            Send(msg);

            if (UsesNative5987Game)
            {
                DetachNativeMonsterTarget(entityId);
                return;
            }
            foreach (var id in _screenMonster.Values)
            {
                if (entityId == id)
                {
                    var obj = Map.Search(id);
                    if (obj == null) return;
                    var client = obj as Monster;
                    if (client.Targets.Contains(this.UID))
                        client.Targets.Remove(this.UID);
                    if (client.Targets.Count == 0)
                    {
                        client.ActiveTarget = 0;
                        // Losing the last observer must not cancel a pending respawn.
                        if (client.Alive && Kernel.ActiveMonsters.Contains(client))
                            Kernel.ActiveMonsters.Remove(client);
                    }
                    _screenMonster.Remove(id);
                    break;
                }
            }
        }
        public bool UpdateBroadcastSet(bool clearSet = false)
        {
            if (!FinishedLogin)
                return false;
            if (Map == null) return false;
            var newEntityList = new List<Player>();
            var newNpcList = new List<Npc>();
            var newMobList = new List<Monster>();
            var newItemList = new List<GroundItem>();
            var newSobList = new List<SOB>();
            var newAIList = new List<AI>();
            if (clearSet)
            {
                _screenEntity.Clear();
                _screenNpc.Clear();
                // An explicit refresh still republishes monsters, but first retires tracked entries.
                if (UsesNative5987Game)
                    foreach (var id in _screenMonster.Values) RemoveFromScreenMobList(id);
                else _screenMonster.Clear();
                _screenItems.Clear();
                _screenAI.Clear();
            }
            Player roleplayer;
            Npc rolenpc;
            Monster rolemonster;
            GroundItem roleitem;
            SOB roleSob;
            AI roleAI;            
            foreach (var target in (Map as Map).QueryScreen(this))
            {                
                if (target != null)
                {
                    if (Math.Abs(target.Location.X - Location.X) <= 18 && Math.Abs(target.Location.Y - Location.Y) <= 18)
                    {
                        if (target is Player)
                        {
                            roleplayer = target as Player;
                            if (roleplayer.UID != UID)                            
                                newEntityList.Add(roleplayer);                            
                        }
                        else if (target is Npc)
                        {
                            rolenpc = target as Npc;
                            if (rolenpc != null)
                                if (rolenpc.UID != UID)
                                    newNpcList.Add(rolenpc);
                        }
                        else if (target is Monster)
                        {
                            rolemonster = target as Monster;
                            if (rolemonster != null && rolemonster.UID != UID && (!UsesNative5987Game || (rolemonster.Alive && !rolemonster.ContainsFlag1(Core.Enum.Effect1.Dead))))
                            {
                                newMobList.Add(rolemonster);
                                if (!UsesNative5987Game || HasNativeMonsterSpawn(rolemonster))
                                    RegisterMonsterTarget(rolemonster);
                            }
                        }
                        else if (target is GroundItem)
                        {
                            roleitem = target as GroundItem;
                            if (roleitem != null && roleitem.UID != UID)
                                newItemList.Add(roleitem);
                        }
                        else if (target is SOB)
                        {
                            roleSob = target as SOB;
                            if (roleSob != null && roleSob.UID != UID)
                                newSobList.Add(roleSob);
                        }
                        else if (target is AI)
                        {
                            roleAI = target as AI;
                            if (roleAI != null && roleAI.UID != UID)
                                newAIList.Add(roleAI);
                        }
                    }
                }
            }

            try
            {
                foreach (var id in _screenEntity.Values)
                {
                    var match = false;
                    foreach (var newRole in newEntityList)
                    {
                        if (newRole != null && newRole.UID == id)
                        {
                            match = true;
                            newEntityList.Remove(newRole);
                            break;
                        }
                    }

                    if (!match)
                    {
                        _screenEntity.Remove(id);
                        RemoveFromScreenEntityList(id);

                        var obj = Map.Search(id);
                        if (obj == null) continue;

                        var client = obj as Player;
                        if (client == null) continue;

                        client.RemoveFromScreenEntityList(UID);
                    }
                }
                foreach (var id in _screenAI.Values)
                {
                    var match = false;
                    foreach(var newRole in newAIList)
                    {
                        if(newRole.UID == id)
                        {   match = true;
                            newAIList.Remove(newRole);
                            break;
                        }
                    }
                    if(!match)
                    {
                        _screenAI.Remove(id);
                        RemoveFromScreenAIList(id);
                    }
                }
                foreach (var id in _screenNpc.Values)
                {
                    var match = false;
                    foreach (var newRole in newNpcList)
                    {
                        if (newRole.UID == id)
                        {
                            match = true;
                            newNpcList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                    {
                        _screenNpc.Remove(id);
                        RemoveFromScreenNpcList(id);
                        //npc does not need us removed from its locals!
                    }
                } 
                foreach (var id in _screenMonster.Values)
                {
                    var match = false;
                    foreach (var newRole in newMobList)
                    {
                        if (newRole.UID == id)
                        {
                            match = true;
                            newMobList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                    {
                        if (!UsesNative5987Game) _screenMonster.Remove(id);
                        RemoveFromScreenMobList(id);
                    }
                }
                foreach (var id in _screenItems.Values)
                {
                    var match = false;
                    foreach (var newRole in newItemList)
                    {
                        if (newRole.UID == id)
                        {
                            match = true;
                            newItemList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                    {
                        _screenItems.Remove(id);
                        RemoveFromScreenItemList(id);
                    }
                }
                foreach (var id in _screenSob.Values)
                {
                    var match = false;
                    foreach (var newRole in newSobList)
                    {
                        if (newRole.UID == id)
                        {
                            match = true;
                            newSobList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                    {
                        _screenSob.Remove(id);
                        RemoveFromScreenSobList(id);
                    }
                }
            }
            catch (Exception ex)
            {
                Kernel.WriteLine(ex);
            }

            if (UsesNative5987Game && System.Threading.Interlocked.Increment(ref nativeScreenTraceCount) <= 32)
                Console.WriteLine("NATIVE_SCREEN map={0} x={1} y={2} newNpc={3} newMob={4} trackedNpc={5} trackedMob={6}",
                    MapID, X, Y, newNpcList.Count, newMobList.Count, _screenNpc.Count, _screenMonster.Count);
            if (newEntityList.Count > 0)
            {
                foreach (var newRole in newEntityList)
                {
                    if (newRole != null)
                    {
                        AddToScreenEntityList(newRole.UID, true);

                        Player other = newRole;
                        if (other != null)
                        {
                            other.AddToScreenEntityList(UID, true);
                        }
                    }
                }
            }
            if (newAIList.Count > 0)            
                foreach (var newrole in newAIList)
                    AddToScreenAIList(newrole.UID, true);
            
            if (newNpcList.Count > 0)
            {
                foreach (var newRole in newNpcList)
                {
                    AddToScreenNpcList(newRole.UID, true);                   
                }
            }
            if (newMobList.Count > 0)
            {
                foreach (var newRole in newMobList)
                {
                    AddToScreenMobList(newRole.UID, true);
                }
            }
            if (newItemList.Count > 0)
            {
                foreach (var newRole in newItemList)
                {
                    AddtoScreenItemList(newRole.UID, true);
                }
            }
            if (newSobList.Count > 0)
                foreach (var newRole in newSobList)
                    AddtoScreenSobList(newRole.UID, true);
            return true;
        }     
        // Exact detach/coordinate spans only; other transfer work excluded.
        internal bool DynamicTransferProjection(Map destination, uint map, ushort x, ushort y)
        {
                    Map.Remove(this, true);
                    DetachNativeMonsterTracking();
                    MapID = map;
                    X = x;
                    Y = y;
            Map = destination; return true;
        }
        internal bool CoreTransferProjection(Map destination, uint map, ushort x, ushort y, bool positionCommitted)
        {
                    if (!Map.Remove(this, true) && positionCommitted) return false;
                    DetachNativeMonsterTracking();
                    MapID = map;
                    X = x;
                    Y = y;
            Map = destination; return true;
        }
    }
    internal partial class Map
    {
        public bool Insert(ILocatableObject obj)
        {
            try
            {
                if (Objects.Contains(obj))
                    return false;

                obj.Map = this;
                if (obj is Player)
                {
                    var sender = obj as Player;
                    foreach (var target in QueryScreen(obj))
                    {
                        if (target != null)
                        {
                            if (target is Player)
                            {
                                var role = target as Player;
                                sender.SendSpawn(role);
                                role.SendSpawn(sender);
                            }
                            else if (target is Npc)
                            {
                                var role = target as Npc;
                                if (role != null && (!sender.UsesNative5987Game || sender.FinishedLogin))
                                { sender.Send(Packet.SpawnNpc.Create(role)); }
                            }
                            else if (target is Monster)
                            {
                                var role = target as Monster;
                                // Native monsters are published after map insertion through tracked spawn.
                                if (!sender.UsesNative5987Game && !role.ContainsFlag1(Core.Enum.Effect1.Dead))
                                    sender.Send(Packet.SpawnPlayerPacket.Create(role));
                            }
                            else if (target is GroundItem)
                            {
                                var role = target as GroundItem;
                                sender.Send(Packet.GroundItem.Create(role, 1));
                            }
                            else if (target is SOB)
                            {
                                var role = target as SOB;
                                sender.Send(Packet.SpawnSob.Create(role));
                            }
                            else if (target is AI)
                            {
                                var role = target as AI;
                                role.SendMySpawn(sender);
                            }
                        }
                    }
                }
                if (obj is Npc)//insert near other players makes npc spawn to locals!
                {
                    var sender = obj as Npc;
                    if (sender != null)
                    {
                        foreach (var target in QueryScreen(obj))
                        {
                            if (target != null)
                                if (target is Player)
                                {
                                    var role = target as Player;
                                    role.Send(Packet.SpawnNpc.Create(sender));
                                }
                        }
                    }
                }
                if (obj is Monster)
                {
                    try
                    {
                        var sender = obj as Monster;
                        if (!sender.ContainsFlag1(Core.Enum.Effect1.Dead))
                        {
                            foreach (var target in QueryScreen(obj))
                            {
                                if (target != null && target is Player)
                                {
                                    var role = target as Player;
                                    if (!role.UsesNative5987Game)
                                        role.Send(Packet.SpawnPlayerPacket.Create(sender));

                                }
                            }
                        }
                    }
                    catch { }
                }
                if (obj is GroundItem)
                {
                    try
                    {
                        var role = obj as GroundItem;
                        {
                            var players = from I in QueryScreen(role) where I is Player select I;
                            // Ground objects must exist even when the map has no nearby players.
                            foreach (Player user in players)
                            {
                                if (user == null)
                                    continue;
                                user.AddtoScreenItemList(role.UID, true);
                            }
                        }
                    }
                    catch { }
                }
                if (obj is AI)
                {
                    var role = obj as AI;
                    {
                        var players = from I in QueryScreen(role) where I is Player select I;
                        if (players.Count() < 1)
                            return true;
                        foreach (Player user in players)
                        {
                            if (user == null)
                                continue;
                            user.AddToScreenAIList(role.UID, true);
                        }
                    }

                }
                Objects.Add(obj);
                // Search must resolve the inserted object before native spawn tracking.
                try
                {
                    var player = obj as Player;
                    var monster = obj as Monster;
                    if (player != null && player.UsesNative5987Game && player.FinishedLogin)
                    {
                        foreach (var nearby in QueryScreen(player))
                        {
                            var mob = nearby as Monster;
                            if (mob != null) player.AddToScreenMobList(mob.UID, true);
                        }
                    }
                    else if (monster != null && monster.Alive && !monster.ContainsFlag1(Core.Enum.Effect1.Dead))
                    {
                        foreach (var nearby in QueryScreen(monster))
                        {
                            var observer = nearby as Player;
                            if (observer != null && observer.UsesNative5987Game)
                                observer.AddToScreenMobList(monster.UID, true);
                        }
                    }
                }
                catch (Exception error) { Kernel.WriteLine(error); }
                return true;
            }
            catch { return false; }
        }
    }
    // Targetless-only projection: exact worker fragments; no target search or AI.
    internal static class SchedulerProjection
    {
        internal static void GuardTick()
        {
            foreach (Monster m in Kernel.ActiveMonsters.Values)
            {
                if (m.Targets.Count != 0 || m.ActiveTarget != 0) throw new InvalidOperationException("Targetless projection only");
                                if (m.BaseMonster.Mesh != 900)
                                    continue;
                                if (m.Killed && DateTime.Now > m.Died.AddSeconds(6)) { m.StatusEffect1 = 0x820; m.Killed = false; }
                                if (m.Removed && DateTime.Now > m.ReadyToBeRemoved.AddSeconds(10)) { m.Removed = false; m.SendToScreen(DataPacket.Create(m.UID, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0), false); }
                                if (!m.Alive && DateTime.Now > m.ReadytoBeRevived.AddSeconds(Math.Max(Kernel.RND.Next(23, 30), m.RespawnRate))) { m.Revive(); }
                                if (!m.Alive)
                                    continue;
                                if (m.Targets.Count == 0)
                                { Kernel.ActiveMonsters.Remove(m); continue; }
            }
        }
        internal static void NormalTick()
        {
            foreach (Monster m in Kernel.ActiveMonsters.Values)
            {
                if (m.Targets.Count != 0 || m.ActiveTarget != 0) throw new InvalidOperationException("Targetless projection only");
                            if (m.BaseMonster.Mesh == 900)
                                continue;
                            if (m.Killed && DateTime.Now > m.Died.AddSeconds(6)) { m.StatusEffect1 = 0x820; m.Killed = false; }
                            if (m.Removed && DateTime.Now > m.ReadyToBeRemoved.AddSeconds(10)) { m.Removed = false; m.SendToScreen(DataPacket.Create(m.UID, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0), false); }
                            if (!m.Alive && DateTime.Now > m.ReadytoBeRevived) { m.Revive(); }
                            if (!m.Alive)
                                continue;
                            if (m.Targets.Count == 0)
                            { Kernel.ActiveMonsters.Remove(m); continue; }
            }
        }
    }
}
