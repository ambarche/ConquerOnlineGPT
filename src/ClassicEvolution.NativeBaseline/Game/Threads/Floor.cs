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
        private DateTime lastMonthlyNotice;
        private readonly bool nativeGroundMaintenance = String.Equals(
            Environment.GetEnvironmentVariable("ALBETROS_GAME_NATIVE5987"), "1", StringComparison.Ordinal);
        public void Run()
        {
            while (true)
            {
                if (!Kernel.TryEnterWorldActivity()) break;
                try
                {
                    GuildWar.Tick(DateTime.Now);
                    NpcServices.TickMonthly(DateTime.Now);
                    DateTime eliteNow = DateTime.Now;
                    NpcServices.TickElite(eliteNow);
                    if (Kernel.Clients.Count > 0)
                    {
                        foreach (var entry in Kernel.Clients)
                        {
                            Player player = entry.Value;
                            NpcServices.CheckMonthlyRoom(player, DateTime.Now);
                            uint room = player.EliteWaitingRoom;
                            if (room == 0 || player.Map is NpcServices.EliteFinal) continue;
                            if (player.MapID != room || (!NpcServices.StillWaitingElite(player, eliteNow)
                                && player.ChangeMap(player.EliteReturnX, player.EliteReturnY, 1002)))
                                player.EliteWaitingRoom = 0;
                        }
                        // An event a GM has just opened keeps the waiting room; the one of the hour is left out then.
                        DateTime matchTime = DateTime.Now;
                        if (nativeGroundMaintenance && matchTime.Day == 1 && matchTime.Hour == 20)
                        {
                            DateTime minute = matchTime.Date.AddHours(20).AddMinutes(matchTime.Minute);
                            if (minute > lastMonthlyNotice)
                            {
                                lastMonthlyNotice = minute;
                                string notice = NpcServices.MonthlyPkNotice(minute);
                                if (notice != null) Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, notice));
                            }
                        }
                        string scheduledMatch = Handler.MatchAt(matchTime);
                        if (scheduledMatch != null && matchTime.Second == 0 && !Kernel.EventInProgress)
                        {
                            var flags = Kernel.CaptureTheFlag;
                            if (scheduledMatch == "ctf" && flags != null && Handler.FlagsTimedOut(flags.Opened, matchTime))
                            {
                                if (flags.Destroy())
                                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "Capture the flag is ending due to timeout"));
                            }
                            else Handler.StartScheduledEvent("/" + scheduledMatch);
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
