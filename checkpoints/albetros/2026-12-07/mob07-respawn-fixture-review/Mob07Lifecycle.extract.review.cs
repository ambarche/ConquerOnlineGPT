using System;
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
               SendToScreen(DataPacket.Create(UID, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0), false);
               StatusEffect1 = 0;
               _stateff2 = 0;
               Location = newLoc;
               // A revived monster must not be processed by its previous death timers.
               Killed = false;
               Removed = false;
               Health = MaxHealth;
               this.NextAttack = DateTime.Now.AddSeconds(2);
               this.NextMove = DateTime.Now.AddSeconds(2);
               SendToScreen(SpawnPlayerPacket.Create(this), false);
               SendToScreen(Packet.DataPacket.GeneralDataA(UID, 0, 0, 0, 134, 1, (ushort) Location.X, (ushort) this.Location.Y), false);
           }
           catch
           {
           }
       }
    }
    internal partial class Player
    {
        public void RemoveFromScreenMobList(uint entityId)
        {
            var msg = DataPacket.Create(entityId, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0);
            Send(msg);

            if (UsesNative5987Game)
            {
                _screenMonster.Remove(entityId);
                var mob = Map == null ? null : Map.Search(entityId) as Monster;
                if (mob != null)
                {
                    mob.Targets.Remove(UID);
                    if (mob.Targets.Count == 0)
                    {
                        mob.ActiveTarget = 0;
                        // The monster worker owns pending corpse cleanup and respawn.
                        if (mob.Alive) Kernel.ActiveMonsters.Remove(mob);
                    }
                }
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
