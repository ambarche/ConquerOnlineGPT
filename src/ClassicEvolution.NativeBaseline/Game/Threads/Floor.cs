using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Albetros.Core.Enum;

namespace Albetros.Game.Threads
{
    public class FloorThread
    {
        private uint groundExpiryCursor;
        private readonly bool nativeGroundMaintenance = String.Equals(
            Environment.GetEnvironmentVariable("ALBETROS_GAME_NATIVE5987"), "1", StringComparison.Ordinal);
        public void Run()
        {
            while (true)
            {
                if (!Kernel.TryEnterWorldActivity()) break;
                try
                {
                    if (Kernel.Clients.Count > 0)
                    {
                        if ((DateTime.Now.Minute == 0) && DateTime.Now.Second == 0)
                        {
                            if (DateTime.Now.Hour % 2 == 0)//even hour
                            {
                                if (Kernel.CaptureTheFlag != null)
                                {

                                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "Capture the flag is ending due to timeout"));
                                    Kernel.CaptureTheFlag.Destroy();
                                    Kernel.CaptureTheFlag = null;
                                    Thread.Sleep(1100);
                                    continue;
                                }
                                Kernel.CaptureTheFlag = new Capture_The_Flag.Handler();
                                Kernel.CaptureTheFlag.TriggerWaitingPeriod();
                                Thread.Sleep(1100);
                                continue;
                            }
                            else//Start TDM
                            {
                                new Handlers.Events.TDM.Handler().TriggerWaitingPeriod();
                                Thread.Sleep(1100);
                                continue;
                            }
                        }
                        if ((DateTime.Now.Minute == 20) && DateTime.Now.Second == 0)
                        {
                            new Handlers.Events.Freeze_War.Handler().TriggerWaitingPeriod();
                            Thread.Sleep(1100);
                            continue;
                        }
                        if ((DateTime.Now.Minute == 40) && DateTime.Now.Second == 0)
                        {
                            new Handlers.Events.Infection.Handler().TriggerWaitingPeriod();
                            Thread.Sleep(1100);
                            continue;
                        }
                        foreach (Map map in Kernel.Maps.Values)
                        {

                            var items =
                        from I in map.Objects
                        where (I is GroundItem && ((GroundItem)I).Escrow == null && DateTime.Now > ((GroundItem)I).RemoveAt)
                        select I;
                            if (items.Count() > 0)
                            {
                                foreach (GroundItem role in items)
                                {
                                    if (DateTime.Now > role.RemoveAt)
                                        map.Remove(role, true);
                                }
                            }
                        }
                    }
                }
                catch { }
                finally { Kernel.ExitWorldActivity(); }
                // Do not upgrade the plain read lock. Expire durable receipts even on an empty realm.
                if (nativeGroundMaintenance && Kernel.TryEnterCombatActivity())
                {
                    try
                    {
                        Kernel.TryRunExclusiveItemMutation(() =>
                        {
                            groundExpiryCursor = Database.SettleNextExpiredGround(groundExpiryCursor);
                            foreach (var map in Kernel.Maps.Values)
                                foreach (var ground in map.Objects.OfType<GroundItem>().Where(g =>
                                    g.Escrow != null && g.Escrow.CanExpire(DateTime.UtcNow.Ticks)).ToArray())
                                    map.Remove(ground, true);
                        });
                    }
                    catch (Exception error) { Console.WriteLine("GROUND_FLOOR_FAIL " + Albetros.Game.Kernel.Failure(error)); }
                    finally { Kernel.ExitCombatActivity(); }
                }
                Thread.Sleep(800);
            }

        }
    }
}
