using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Albetros.Core;
using Albetros.Core.Space;
using System.Diagnostics;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
using Albetros.Game.Calculations;

namespace Albetros.Game
{
    public static class MonsterThreadingNew
    {
        public static Thread GuardThread;
        public static Thread MonsterThread;
        #region Start Threading
        public static void StartMonsterThread()
        {
            ThreadPool.QueueUserWorkItem(ProcessGuards);
            ThreadPool.QueueUserWorkItem(ProcessMonsters);
        }
        /*    new Thread(Watcher).Start();
        }
        private static void Watcher()
        {
            try
            {
                ThreadPool.QueueUserWorkItem(ProcessGuards);
                ThreadPool.QueueUserWorkItem(ProcessMonsters);
            }
            catch (Exception P) { Console.WriteLine(P); }
        }*/
        #endregion
        #region Process Guards
        public static void ProcessGuards(object objectstate)
        {
            while (true)
            {
                if (!Kernel.TryEnterCombatActivity()) break;
                try
                {
                    if (Kernel.ActiveMonsters.Count > 0)
                        foreach (Monster m in Kernel.ActiveMonsters)
                        {
                            try
                            {
                                if (m.BaseMonster.Mesh != 900)
                                    continue;
                                if (m.Killed && DateTime.Now > m.Died.AddSeconds(6)) { m.StatusEffect1 = 0x820; m.Killed = false; }
                                if (m.Removed && DateTime.Now > m.ReadyToBeRemoved.AddSeconds(10)) { m.Removed = false; m.SendToScreen(DataPacket.Create(m.UID, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0), false); }
                                if (!m.Alive && DateTime.Now > m.ReadytoBeRevived) { m.Revive(); }
                                if (!m.Alive)
                                    continue;
                                if (m.ActiveTarget == 0)
                                {
                                    var dist = m.BaseMonster.ViewRange + 1;
                                    if (m.Targets.Count > 0)
                                        foreach (uint t in m.Targets)
                                        {
                                            var o = m.Map.Search(t);
                                            if (o is Entity && o != null)
                                            {
                                                var d2 = Calculations.Movement.Distance(m, o);
                                                if (d2 <= m.BaseMonster.ViewRange)
                                                {
                                                    var role = o as Entity;
                                                    if (role is Player && !role.ContainsFlag1(Effect1.BlueName) && !role.ContainsFlag1(Effect1.BlackName))
                                                        continue;
                                                    m.ActiveTarget = o.UID;
                                                    dist = d2;
                                                    if (d2 <= m.BaseMonster.AttackRange)
                                                        break;
                                                }
                                                else
                                                    m.Targets.Remove(t);
                                            }
                                            else
                                                m.Targets.Remove(t);
                                        }
                                }
                                if (m.Targets.Count == 0)
                                { Kernel.ActiveMonsters.Remove(m); continue; }
                                if (m.ActiveTarget > 0)
                                {
                                    //We have a target, do something!
                                    var o = m.Map.Search(m.ActiveTarget) as Entity;
                                    if (o == null)
                                    { m.Targets.Remove(m.ActiveTarget); m.ActiveTarget = 0; continue; }
                                    if (!o.Alive)
                                    { m.Targets.Remove(m.ActiveTarget); m.ActiveTarget = 0; continue; }
                                    if (!o.ContainsFlag1(Effect1.BlueName) && !o.ContainsFlag1(Effect1.BlackName))
                                    { m.Targets.Remove(m.ActiveTarget); m.ActiveTarget = 0; continue; }
                                    var nativeTarget = o as Player;
                                    if (nativeTarget != null && nativeTarget.UsesNative5987Game &&
                                        !nativeTarget.HasNativeMonsterSpawn(m))
                                    { m.Targets.Remove(m.ActiveTarget); m.ActiveTarget = 0; continue; }
                                    var dist = Calculations.Movement.Distance(m, o);
                                    if (dist <= m.BaseMonster.AttackRange)
                                    {
                                        if (DateTime.Now < m.NextAttack)
                                            continue;

                                        m.NextAttack = DateTime.Now.AddSeconds(1);
                                        m.SendToScreen(new Packet.InteractPacket { TargetId = o.UID, Action = InteractAction.MagicAttack, MagicType = 1001, PositionX = o.X, PositionY = o.Y, SenderId = m.UID, Damage = (ushort)o.MaxHealth }, true);//Packet.InteractPacket.Create(InteractAction.MagicAttack, m.UID, o.UID, o.X, o.Y, o.MaxHealth), true);
                                        m.SendToScreen(new Packet.InteractPacket{TargetId = o.UID, Action = InteractAction.Kill, PositionX = o.X, PositionY = o.Y, SenderId = m.UID}, true); o.Health = 0;
                                        o.Kill(m);
                                    }
                                    else if (dist <= m.BaseMonster.ViewRange)
                                    {
                                        //In view range but not atk range... Ignore it

                                        /*if (m.Targets.Contains(m.ActiveTarget))
                                            m.Targets.Remove(m.ActiveTarget);
                                        m.ActiveTarget = 0;*/
                                    }
                                    else//Out of range, remove target!
                                    {
                                        if (m.Targets.Contains(m.ActiveTarget))
                                            m.Targets.Remove(m.ActiveTarget);
                                        m.ActiveTarget = 0;
                                    }
                                }

                            }
                            catch (Exception P) { Console.WriteLine(P); }
                        }
                }
                catch (Exception P) { Console.WriteLine(P); }
                finally { Kernel.ExitCombatActivity(); }
                Thread.Sleep(400);
            }
        }
        #endregion
        #region Process Monsters
        public static void ProcessMonsters(object objectstate)
        {
            while (true)
            {
                if (!Kernel.TryEnterCombatActivity()) break;
                try
                {
                    if(Kernel.ActiveMonsters.Count > 0)
                    foreach (Monster m in Kernel.ActiveMonsters)
                    {
                        try
                        {
                            if (m.BaseMonster.Mesh == 900)
                                continue;
                            if (m.Killed && DateTime.Now > m.Died.AddSeconds(6)) { m.StatusEffect1 = 0x820; m.Killed = false; }
                            if (m.Removed && DateTime.Now > m.ReadyToBeRemoved.AddSeconds(10)) { m.Removed = false; m.SendToScreen(DataPacket.Create(m.UID, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0), false); }
                            if (!m.Alive && DateTime.Now > m.ReadytoBeRevived) { m.Revive(); }
                            if (!m.Alive)
                                continue;
                            if (m.ActiveTarget == 0)
                            {
                                var dist = m.BaseMonster.ViewRange + 1;
                                if (m.Targets.Count > 0)
                                    foreach (uint t in m.Targets)
                                    {
                                        var o = m.Map.Search(t);
                                        if (o is Player && o != null)
                                        {
                                            var d2 = Calculations.Movement.Distance(m, o);
                                            if (d2 <= m.BaseMonster.ViewRange)
                                            {
                                                if ((o as Player).ContainsFlag1(Effect1.Fly))
                                                    continue;
                                                m.ActiveTarget = o.UID;
                                                dist = d2;
                                                if (d2 <= m.BaseMonster.AttackRange)
                                                    break;
                                            }
                                            else
                                                m.Targets.Remove(t);
                                        }
                                        else
                                            m.Targets.Remove(t);
                                    }
                            }
                            if (m.Targets.Count == 0)
                            { Kernel.ActiveMonsters.Remove(m); continue; }
                            if (m.ActiveTarget > 0)
                            {
                                //We have a target, do something!
                                var o = m.Map.Search(m.ActiveTarget) as Player;
                                if (o == null)
                                { m.Targets.Remove(m.ActiveTarget); m.ActiveTarget = 0; continue; }
                                if (!o.Alive)
                                { m.Targets.Remove(m.ActiveTarget); m.ActiveTarget = 0; continue; }
                                if (o.UsesNative5987Game && !o.HasNativeMonsterSpawn(m))
                                { m.Targets.Remove(m.ActiveTarget); m.ActiveTarget = 0; continue; }
                                var dist = Calculations.Movement.Distance(m, o);
                                if (dist <= m.BaseMonster.AttackRange)
                                {
                                    if (DateTime.Now < m.NextAttack)
                                        continue;
                                    if (m.Skills.Count > 1 && DateTime.Now > m.NextSkill)
                                    {
                                        var pct = m.Health * 100 / m.MaxHealth;
                                        if (pct < 10)
                                            m.NextSkill = DateTime.Now.AddMilliseconds(Kernel.RND.Next(500, 2000));
                                        else
                                            m.NextSkill = DateTime.Now.AddMilliseconds(Kernel.RND.Next(1000, 12000));

                                        ushort skill = m.BaseMonster.Skills[Kernel.RND.Next(0, m.BaseMonster.Skills.Count)];
                                        var pack = new InteractPacket
                                        {
                                            TargetId = m.ActiveTarget,
                                            SenderId = m.UID,
                                            Action = InteractAction.MagicAttack,
                                            MagicType = skill,
                                            PositionX = m.X,
                                            PositionY = m.Y,
                                        };
                                        AttackProcessor.ProcessMagicAttack(pack, m);
                                        var tosend = new Packet.InteractPacket { SenderId = m.UID, TargetId = o.UID, PositionX = o.X, PositionY = o.Y, Action = (InteractAction)52, MagicType = skill };
                                        m.SendToScreen(tosend, true);
                                    }
                                    else if (DateTime.Now > m.NextAttack)
                                    {
                                        m.NextAttack = DateTime.Now.AddMilliseconds(Kernel.RND.Next(700, 1300));
                                        if (m.BaseMonster.MagicType > 0)
                                        {
                                            var pack = new InteractPacket
                                            {
                                                TargetId = m.ActiveTarget,
                                                SenderId = m.UID,
                                                Action = InteractAction.MagicAttack,
                                                MagicType = (ushort)m.BaseMonster.MagicType,
                                                PositionX = m.X,
                                                PositionY = m.Y,
                                            };
                                            AttackProcessor.ProcessMagicAttack(pack, m);
                                        }
                                        else
                                            AttackProcessor.ProcessMeleeAttack(new InteractPacket { TargetId = o.UID, Action = InteractAction.Attack, PositionX = o.X, PositionY = o.Y, SenderId = m.UID }, m);

                                    }

                                }
                                else if (dist <= m.BaseMonster.ViewRange && !m.Boss)
                                {
                                    if (m.NextMove > DateTime.Now)
                                        continue;
                                    byte dir = (byte)Calculations.Movement.GetFacing(Calculations.Movement.GetAngle(m.X, m.Y, (ushort)o.X, (ushort)o.Y));
                                    var ToWalk = m.WalkPoint(dir);
                                    for (int times = 0; times < 5 && (!Kernel.DmapHandler.Maps[(int)m.Map.ID].Check(ToWalk.X, ToWalk.Y) || !Calculations.Movement.MonsterCheck(m.Map, ToWalk)); times++)
                                    {
                                        /// <summary>
                                        /// the monster direction could be done in a better/different way but this should be faster 
                                        /// </summary>
                                        dir = (byte)Kernel.RND.Next(0, 8);
                                        ToWalk = m.WalkPoint(dir);
                                    }

                                    if (Kernel.DmapHandler.Maps[(int)m.Map.ID].Check(ToWalk.X, ToWalk.Y) && Calculations.Movement.MonsterCheck(m.Map, ToWalk))
                                    {
                                        m.Location = ToWalk;
                                        m.Direction = dir;
                                        m.SendToScreen(WalkPacket.Create(m.UID, dir, MoveMode.Run), false);
                                        m.NextMove = DateTime.Now.AddMilliseconds(Kernel.RandomNext(700, 850));
                                    }
                                    //Walk to... OR random
                                }
                                else if(!m.Boss)//Dunno where it is, random move!
                                {
                                    if (m.Targets.Contains(m.ActiveTarget))
                                        m.Targets.Remove(m.ActiveTarget);
                                    m.ActiveTarget = 0;
                                    if (m.NextMove > DateTime.Now)
                                        continue;
                                    if (Kernel.RandomNext(101) > 90)//10 pct chance
                                    {
                                        byte dir = (byte)Kernel.RandomNext(0, 8);
                                        var ToWalk = m.WalkPoint(dir);
                                        if (Kernel.DmapHandler.Maps[(int)m.Map.ID].Check(ToWalk.X, ToWalk.Y) && Calculations.Movement.MonsterCheck(m.Map, ToWalk))
                                        {
                                            m.Location = ToWalk;
                                            m.Direction = dir;
                                            m.SendToScreen(WalkPacket.Create(m.UID, dir, MoveMode.Run), false);
                                            m.NextMove = DateTime.Now.AddMilliseconds(Kernel.RND.Next(700, 850));
                                        }
                                    }
                                }
                            }
                            
                        }
                        catch (Exception P) { Console.WriteLine(P); }
                    }
                }
                catch (Exception P) { Console.WriteLine(P); }
                finally { Kernel.ExitCombatActivity(); }
                Thread.Sleep(150);
            }
        } 
        #endregion
    }
}
