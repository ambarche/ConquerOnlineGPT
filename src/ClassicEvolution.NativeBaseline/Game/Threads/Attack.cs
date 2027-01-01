using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace Albetros.Game.Threads
{
    public static class AttackThread
    {
        public static void ProcessAutoAttack(object objectState)
        {
        DateTime seedReset = DateTime.Now;
            while (true)
            {
                if (!Kernel.TryEnterCombatActivity()) break;
                int sleep = 150;
                try
                {
                    AttackProcessor.ProcessToxicFogs();
                    AttackProcessor.ProcessDaggerStorms();
                    if (Kernel.Clients.Count > 0)
                    {
                        foreach (Player role in Kernel.Clients.Values)
                        {
                            var attack = role.AttackPacket;
                            if (!attack.HasValue || !role.Client.Connected) continue;
                            if (DateTime.Now >= role.NextAttack)
                                AttackProcessor.ProcessAttackPacket(attack.Value, role);
                            // Avoid rounding every 500 ms shape swing up to four 150 ms ticks.
                            if (role.Shaped && role.AttackPacket.HasValue)
                            {
                                double remaining = (role.NextAttack - DateTime.Now).TotalMilliseconds;
                                if (remaining > 0 && remaining < sleep) sleep = (int)Math.Ceiling(remaining);
                            }
                        }
                    }
                }
                catch { }
                finally { Kernel.ExitCombatActivity(); }
                Thread.Sleep(sleep);
            }
        }
    }
}
