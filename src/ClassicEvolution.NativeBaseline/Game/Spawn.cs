using System;
using System.Collections.Generic;
using System.Linq;
using Albetros.Core;
using System.Text;
using Albetros.Core.Enum;

namespace Albetros.Game
{
    public class Spawn
    {
        public List<Monster> Members;        
      
        Random random;
        public Structures.MonsterInfo type;
        public Map map;
        public uint SpawnRate;

        ushort x, y, spread, amount;

        private uint NextUID()
        {
            return map.MobCounter;
        }
        private uint NextBossUID()
        {
            return map.BossCounter;
        }
        public Core.Space.Point PullCoord()
        {
            Core.Space.Point attempt = new Core.Space.Point(Kernel.RandomNext(x - spread, x + spread),
                                                            Kernel.RandomNext(y - spread, y + spread));
            try
            {
                int tries = 10;
                while (tries > 0 && !Kernel.DmapHandler.Maps[(int) map.ID].Check(attempt.X, attempt.Y))
                {
                    attempt = new Core.Space.Point(Kernel.RandomNext(x - spread, x + spread),
                                                   Kernel.RandomNext(y - spread, y + spread));
                    tries--;
                }
            }
            catch
            {
                Kernel.WriteLine("issue is with Map ID: " + map.ID + " X: " + x + " y: " + y);
            }

            return attempt;
        }

        public Spawn(Structures.MonsterInfo _monster, ushort _count, ushort _spread, ushort _x, ushort _y, uint _map)
        {
            random = new System.Random();
            if (!Kernel.Maps.ContainsKey(_map))
                Kernel.Maps.Add(_map, new Map(_map, _map));
            map = Kernel.Maps[_map];
            type = _monster;
            amount = _count;
            x = _x;
            y = _y;
            spread = _spread;            
            Members = new List<Monster>();
            Generate(true);
        }
        /// <summary>
        /// Generates members for spawn. Call to control respawn or init spawn of members for this spawn object.
        /// </summary>
        /// <param name="full"> full controls either a respawn of mobs or initial generation of the spawn.</param>
        public void Generate(bool full)
        {
            if (full)
            {
                for (int i = 0; i < amount; i++)
                {
                    Monster M = new Monster(type, this);
                    M.StatusEffect1 = 0;
                    M.StatusEffect2 = 0;
                    Core.Space.Point location = PullCoord();
                    if (!Kernel.DmapHandler.Maps.ContainsKey((int)map.ID))
                        Kernel.WriteLine("NO MAP FOR ID: " + map.ID);
                    if (!Kernel.DmapHandler.Maps[(int)map.ID].Check(location.X, location.Y))
                        continue;
                    M.Location = location;
                    M.Direction = (byte)Kernel.RandomNext(0, 8);
                    M.UID = type.Boss ? NextBossUID() : NextUID();
                    Members.Add(M);
                    map.Insert(M);
                }
            }
            else//respawn based on existing stuff... If it pulls bad coords we simply do not respawn!
            {
                    foreach (Monster m in Members)
                        if (m.Health < 1 && DateTime.Now > m.KilledAt.AddSeconds(SpawnRate))
                            m.Revive();
            }
        }
        public int DeadCount()
        {
            int count = 0;
            foreach (Monster m in Members)
                if (!m.Alive)
                    count++;

            return count;
        }
        public List<Monster> DeadMembers()
        {
            List<Monster> dead = new List<Monster>();

            foreach (Monster m in Members)
                if (!m.Alive)
                    dead.Add(m);
            return dead;
        }
        public List<Monster> AliveMembers()
        {
            List<Monster> alive = new List<Monster>();
            foreach (Monster m in Members)
                if (m.Alive)
                    alive.Add(m);
            return alive;
        }


    }
}
