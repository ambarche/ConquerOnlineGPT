using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace Albetros.Game.Threads
{
    public class EffectsThread
    {
        public void Run()
        {
            while (true)
            {
                if (!Kernel.TryEnterWorldActivity()) break;
                try
                {
                    Entity.ExpireMonsterEffects(DateTime.Now);
                    if (Kernel.Clients.Count > 0)
                    {
                        foreach (Player role in Kernel.Clients.Values)
                        {
                            role.TickBless();
                            role.TickFocus();
                            role.TickBladeFlurry();
                            role.EndRefineries();
                            if (Core.Native.timeGetTime() > role.CycloneStarted + role.CycloneDuration && role.ContainsFlag1(Core.Enum.Effect1.Cyclone))
                            {
                                role.ActiveXpSkill = 0;
                                role.CycloneDuration = 0;
                                role.RemoveFlag1(Core.Enum.Effect1.Cyclone);
                                role.CycloneEnded = Core.Native.timeGetTime();
                            }
                            else if (Core.Native.timeGetTime() > role.SupermanStarted + role.SupermanDuration && role.ContainsFlag1(Core.Enum.Effect1.Superman))
                            {
                                role.ActiveXpSkill = 0;
                                role.SupermanDuration = 0;
                                role.RemoveFlag1(Core.Enum.Effect1.Superman);
                            }
                            var possibleRemoves1 =
                        from I in role.ActiveStat1.Values
                        where (I.Remove && DateTime.Now > I.RemoveAt)
                        select I;
                            if (possibleRemoves1.Count() > 0)
                                foreach (Stat1 toRem in possibleRemoves1)
                                {
                                    if (toRem.flag == Player.SpiritFocus) role.ExpireFocus();
                                    else role.RemoveFlag1(toRem.flag);
                                    if (toRem.flag == Core.Enum.Effect1.StartXp)
                                        role.XP = 0;
                                }
                            var possibleRemoves2 =
                        from I in role.ActiveStat2.Values
                        where (I.Remove && DateTime.Now > I.RemoveAt)
                        select I;
                            if (possibleRemoves2.Count() > 0)
                                foreach (Stat2 toRem in possibleRemoves2)
                                {
                                    if (toRem.flag == Core.Enum.Effect2.Oblivion) role.OblivionEnd();
                                    if (toRem.flag == Core.Enum.Effect2.AzureShield) role.ExpireAzure(toRem);
                                    else role.RemoveFlag2(toRem.flag);
                                }
                        }
                    }
                }
                catch { }
                finally { Kernel.ExitWorldActivity(); }
                Thread.Sleep(100);
            }

        }
    }
}
