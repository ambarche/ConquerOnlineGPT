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
                try
                {
                    AttackProcessor.ProcessToxicFogs();
                    AttackProcessor.ProcessDaggerStorms();
                    if (Kernel.Clients.Count > 0)
                    {
                        var players =
                    from I in Kernel.Clients.Values
                    where (DateTime.Now > I.NextAttack && I.AttackPacket.HasValue && I.Client.Connected)
                    select I;
                        if (players.Count() > 0)
                            foreach (Player role in players)
                                if (DateTime.Now > role.NextAttack && role.AttackPacket.HasValue)
                                    AttackProcessor.ProcessAttackPacket(role.AttackPacket.Value, role);
                    }
                }
                catch { }
                finally { Kernel.ExitCombatActivity(); }
                Thread.Sleep(150);
            }
        }
    }
}
