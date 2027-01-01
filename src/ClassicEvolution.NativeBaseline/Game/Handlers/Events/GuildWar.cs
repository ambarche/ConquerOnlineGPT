using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Util;
using Albetros.Core.Enum;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Game.Managers;

namespace Albetros.Game
{
    internal sealed class EventScores
    {
        private readonly HashSet<Player> viewers = new HashSet<Player>();
        private bool closed;

        internal static byte[] Line(int index, string text)
        {
            return new Packet.TalkPacket(index == 0 ? ChatType.GuildWarFirst : ChatType.GuildWarNext, text);
        }

        internal void Show(IEnumerable<Player> players, List<string> rows)
        {
            lock (viewers)
            {
                if (closed) return;
                foreach (var player in players.Distinct())
                {
                    viewers.Add(player);
                    for (int i = 0; i < rows.Count; i++)
                        player.Send(Line(i, rows[i]));
                }
            }
        }

        // Who no longer belongs to the event loses the list.
        internal void Drop(Func<Player, bool> gone)
        {
            lock (viewers)
                foreach (var player in viewers.Where(gone).ToArray())
                {
                    viewers.Remove(player);
                    if (player.Client != null && player.Client.Connected)
                        player.Send(Line(0, ""));
                }
        }

        internal void Clear()
        {
            lock (viewers)
            {
                closed = true;
                foreach (var player in viewers)
                    if (player.Client != null && player.Client.Connected)
                        player.Send(Line(0, ""));
                viewers.Clear();
            }
        }
    }

    // "Buy Guild Teleporter" of the four conductors of 1038. Rules and texts: cq_action 150135 to 150363 and cq_dynanpc 815 to 818
    // of zf5517. The items (720021 to 720024) and the figures are in the original database of Albetros: conductor and teleporter
    // of one way have the same look (1457, 1467, 1477, 1487), the IDs of the conductors are 815 to 818.
    // The place is the row of the teleporter in Npcs, so it is the same after a restart.
    internal static class GuildTeleporter
    {
        internal const uint Price = 100000, FirstItem = 720021, BuyPage = 2, FirstBuy = 21;
        internal const string NotTheWinner = "Sorry, only the guild leader who won the guild war can buy a Guild Teleporter.";
        internal const string WrongPlace = "Sorry, you cannot place your Teleporter here.";
        // conductor, its teleporter, map, X and Y of that in the original database
        private static readonly uint[][] ways = {
            new uint[]{101617,102093,1015,743,627}, new uint[]{101615,102091,1000,492,669},
            new uint[]{101613,102097,1020,567,584}, new uint[]{101611,102063,2054,383,454} };
        private static readonly Npc[] standing = new Npc[4];
        private static readonly Point?[] destinations = new Point?[4];

        internal static bool Sells(uint npc) { return ways.Any(w => w[0] == npc); }
        internal static bool CanBuy(Structures.Guild guild, GuildRank rank)
        {
            return guild != null && guild == GuildWar.CurrentWinner && rank == GuildRank.GuildLeader;
        }
        // Number of the teleporter, 1 to 4, or 0.
        internal static int Bought(uint npc, uint option) { return Sells(npc) && option >= FirstBuy && option < FirstBuy + 4 ? (int)(option - FirstBuy) + 1 : 0; }
        internal static int Number(uint item) { return item >= FirstItem && item < FirstItem + 4 ? (int)(item - FirstItem) + 1 : 0; }
        internal static uint Figure(int number) { return ways[number - 1][1]; }

        internal static void Loaded(Npc npc, uint map, ushort x, ushort y)
        {
            int i = Array.FindIndex(ways, w => w[1] == npc.UID);
            if (i < 0) return;
            lock (ways)
            {
                standing[i] = npc;
                destinations[i] = map != ways[i][2] || x != ways[i][3] || y != ways[i][4] ? new Point(x, y) : (Point?)null;
            }
        }

        // Npcs stores the conductor destination (cq_action 150163). Choose the separate
        // figure tile locally (150160), ignoring the figure being relocated.
        internal static Point? Beside(Map map, int number, Point goal)
        {
            var figure = standing[number - 1];
            if (figure == null) return null;
            var nearby = map.QueryArea(new Rectangle(new Point(goal.X - 1, goal.Y - 1), 3, 3)).Where(o => !ReferenceEquals(o, figure));
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    var tile = new Point(goal.X + dx, goal.Y + dy);
                    if ((dx != 0 || dy != 0) && map.ValidLocation(tile) &&
                        !nearby.Any(o => o.Location.Distance(tile) == 0)) return tile;
                }
            return null;
        }

        // All static NPCs must be present before checking occupancy.
        internal static void RestoreFigures()
        {
            lock (ways)
                for (int i = 0; i < standing.Length; i++)
                    if (destinations[i].HasValue)
                    {
                        var npc = standing[i];
                        var tile = Beside((Map)npc.Map, i + 1, destinations[i].Value);
                        if (tile.HasValue) npc.Location = tile.Value;
                    }
        }
        // Unplaced conductors retain their original service.
        internal static Database.PaidNpcService Lead(uint npc, Database.PaidNpcService service)
        {
            int i = Array.FindIndex(ways, w => w[0] == npc);
            if (i < 0) return service;
            lock (ways)
            {
                var goal = destinations[i];
                return goal.HasValue ? service.LeadTo(standing[i].MapID, (ushort)goal.Value.X, (ushort)goal.Value.Y) : service;
            }
        }
        // cq_action 150150 asks for bit 2 of the map, placing itself for TeleportDisable. A map that only lives in memory or belongs
        // to an event is no place that stays.
        internal static bool MapAllows(uint type) { return (type & 2) == 0 && (type & (uint)MapTypeFlags.TeleportDisable) == 0; }
        internal static string Refusal(Player who, int number)
        {
            uint map = who.MapID;
            if (who.Map == null || who.Map.ID != who.Map.DynamicID || who.Jailed || map == 1038 || map == 1616 || map == 2060 ||
                Kernel.EventMaps.Any(e => e.MapID == map) || !Kernel.CQMAP.ContainsKey(map) || !MapAllows(Kernel.CQMAP[map].Type) ||
                !Kernel.Maps.ContainsKey(map) || !Kernel.DmapHandler.Maps.ContainsKey((int)map) ||
                !Kernel.DmapHandler.Maps[(int)map].Check(who.X, who.Y)) return WrongPlace;
            lock (ways) return standing[number - 1] == null ? "This teleporter cannot be placed now." : null;
        }
        internal static void Move(int number, uint map, ushort x, ushort y, Point tile)
        {
            lock (ways)
            {
                var npc = standing[number - 1];
                var old = npc.Map as Map;
                if (old != null) old.Remove(npc, true);
                npc.Location = tile;
                Kernel.Maps[map].Insert(npc);
                destinations[number - 1] = new Point(x, y);
            }
        }
    }

    public static class GuildWar
    {
        internal const string NoHolder = "NONE"; // SpawnSob sends no name then
        // Winner: who held the pole when the last war ended (titles). Holder: whose pole it is now (name, gates).
        public static volatile Structures.Guild CurrentWinner;
        public static volatile Structures.Guild CurrentHolder;
        internal static Action<Structures.Guild> KeepWinner = Database.SetGwWinner;
        internal static Action<string> KeepHolder = Database.SetGwHolder;
        internal static Action KeepVacant = Database.ClearGwOwnership;
        // Dissolution can own a player lock. Never take RoundLock from this lock.
        internal static readonly object Ownership = new object();
        public static GenericActionList<DelayedActionType> DelayedActions = new GenericActionList<DelayedActionType>();
        public static volatile bool Running;
        private static bool inWeeklyWindow;

        internal static bool Scheduled(DateTime now)
        {
            return now.DayOfWeek == DayOfWeek.Saturday && now.Hour >= 12 && now.Hour < 15;
        }

        internal static void Tick(DateTime now)
        {
            lock (RoundLock)
            {
                // Apply only the edges so a manual stop lasts through this window.
                bool due = Scheduled(now);
                if (due == inWeeklyWindow) return;
                if (Running != due && !ChangeRunning(due)) return; // retry failed settlement
                inWeeklyWindow = due;
            }
        }
        internal static readonly object RoundLock = new object();

        internal static bool IsObjective(uint map, uint uid)
        {
            return map == 1038 && uid >= 6700 && uid <= 6702;
        }

        internal static bool ChangeRunning(bool start)
        {
            lock (RoundLock)
            {
                if (Running == start) return false;
                if (!start)
                {
                    if (!Settle()) return false;
                    foreach (var player in Kernel.Clients.Values)
                    {
                        var attack = player.AttackPacket;
                        if (attack.HasValue && player.MapID == 1038 && attack.Value.TargetId == 6700)
                            player.AttackPacket = null;
                    }
                }
                StartRound(); // reset damage taken between wars too
                Running = start;
                return true;
            }
        }

        private static System.Threading.Timer nextRound;
        private static void QueueNextRound()
        {
            var finished = board;
            if (nextRound != null) nextRound.Dispose();
            nextRound = new System.Threading.Timer(state =>
            {
                lock (RoundLock)
                    if (Running && board == finished) StartRound();
            }, null, 10000, System.Threading.Timeout.Infinite);
        }
        // StartRound of the original gives a shut gate 5000000 of 5000000; its toggle wrote 10000000 as the most.
        internal const uint GateLife = 5000000;
        internal static void LoadGate(uint map, SOB gate)
        {
            if (map != 1038 || !(gate.UID == 6701 && gate.Mesh == 241 || gate.UID == 6702 && gate.Mesh == 271)) return;
            gate.MaxHP = GateLife;
            gate.Health = GateLife;
        }
        internal static bool IsOpenGate(Entity target)
        {
            var gate = target as SOB;
            return gate != null && gate.Map != null && gate.Map.ID == 1038 &&
                (gate.UID == 6701 && gate.Mesh == 251 || gate.UID == 6702 && gate.Mesh == 287);
        }
        // zf5517 cq_action 5030161/5030221 leave 100 life after a breach.
        // Keep that reserve untouchable until closed, even if a sound gate also has 100 HP.
        internal static void BreakGate(SOB gate)
        {
            gate.BrokenGate = true;
            gate.Health = 100;
            SetGatePosition(gate, true);
        }

        private static void SetGatePosition(SOB gate, bool open)
        {
            gate.GateRevision = new object();
            gate.Mesh = (ushort)(gate.UID == 6701 ? (open ? 251 : 241) : (open ? 287 : 271));
            gate.MaxHP = GateLife;
            if (!open) gate.BrokenGate = false;
            gate.SendToScreen(Packet.SpawnSob.Create(gate), true);
        }

        // The life of pole or gate for all who see it, as DynamicNpc of Canyon sends it after each hit.
        internal static void ShowHealth(Entity target)
        {
            if (target is SOB && target.Map != null && IsObjective(target.Map.ID, target.UID) && target.Health > 0)
                target.SendToScreen(Packet.UpdatePacket.Create(target.UID, UpdateType.HP, target.Health), true);
        }
        // One point in the XP circle, as for one killed monster, and nothing else.
        internal static bool FillCircle(Player hitter)
        {
            if (hitter.ContainsFlag1(Effect1.StartXp) || hitter.KoSpellActive || hitter.ContainsFlag1(Effect1.Vortex) ||
                hitter.ContainsFlag1(Effect1.FatalStrike) || hitter.ContainsFlag2(Effect2.ChainBoltActive) ||
                hitter.ContainsFlag3(Effect3.BladeFlurry)) return false;
            hitter.XP = (byte)Math.Min(100, hitter.XP + 1);
            if (hitter.XP >= 100) hitter.AddEffect1(Effect1.StartXp, 20000);
            return true;
        }

        // The holder pays for a hit on its pole as in the original, but the hitter and his guild share what was
        // really taken, two parts to one as in the original.
        internal static void PayHit(Player hitter, uint damage)
        {
            var holder = CurrentHolder;
            uint due = damage / 500;
            if (holder == null || due == 0 || !MayEarn(hitter)) return;
            uint left = holder.TakeFunds(due);
            if (left == 0) return;
            try
            {
                uint donation = left / 3;
                if (hitter.GuildAttribute.BoostDonateMoney(donation)) left -= donation;
                hitter.Money += left;
            }
            catch (Exception error)
            {
                Console.WriteLine("GUILD_WAR_PAY_FAIL returned=" + holder.TryAddFunds(left, 0) + " silver=" + left + " " + Kernel.Failure(error));
            }
        }
        // D-127: silver only when a member of another guild with another public address is on the map.
        private static bool MayEarn(Player hitter)
        {
            return OtherPublicAddress(Address(hitter), UserManager.Select(p => p != null && p != hitter && p.Map != null &&
                p.Map.ID == 1038 && !p.NativeVisitor && p.GuildId != 0 && p.GuildId != hitter.GuildId).Select(Address));
        }
        internal static System.Net.IPAddress Address(Player who)
        {
            try { return who.Client == null ? System.Net.IPAddress.None : who.IPAddress; }
            catch (ObjectDisposedException) { return System.Net.IPAddress.None; }
        }
        internal static bool OtherPublicAddress(System.Net.IPAddress own, IEnumerable<System.Net.IPAddress> others)
        {
            string mine = PublicAddress(own);
            return mine != null && others.Select(PublicAddress).Any(other => other != null && other != mine);
        }
        private static string PublicAddress(System.Net.IPAddress address)
        {
            if (address == null || System.Net.IPAddress.IsLoopback(address)) return null;
            var b = address.GetAddressBytes();
            if (b.Length == 16)
            {
                bool mapped = b.Take(10).All(x => x == 0) && b[10] == 0xff && b[11] == 0xff;
                if (!mapped)
                {
                    // IANA IPv6 Special-Purpose Address Registry within 2000::/3.
                    int prefix = (b[0] << 8) | b[1];
                    int subnet = (b[2] << 8) | b[3];
                    if ((prefix & 0xe000) != 0x2000 || prefix == 0x2002 ||
                        prefix == 0x2001 && subnet == 0xdb8 || prefix == 0x3fff && subnet < 0x1000)
                        return null;
                    if (prefix == 0x2001 && subnet < 0x200) // 2001::/23 except globally reachable assignments
                    {
                        bool anycast = subnet == 1 && b[15] >= 1 && b[15] <= 3 && b.Skip(4).Take(11).All(x => x == 0);
                        bool as112 = subnet == 4 && b[4] == 1 && b[5] == 0x12;
                        if (!anycast && subnet != 3 && !as112 && !(subnet >= 0x20 && subnet <= 0x3f)) return null;
                    }
                    return address.ToString();
                }
                b = b.Skip(12).ToArray();
            }
            bool closed = b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224 || b[0] == 169 && b[1] == 254 ||
                b[0] == 172 && b[1] >= 16 && b[1] <= 31 || b[0] == 192 && b[1] == 168 || b[0] == 100 && b[1] >= 64 && b[1] <= 127 ||
                // IANA IPv4 special assignments, deprecated relay, benchmarking and documentation.
                b[0] == 192 && b[1] == 0 && (b[2] == 2 || b[2] == 0 && b[3] != 9 && b[3] != 10) ||
                b[0] == 192 && b[1] == 88 && b[2] == 99 ||
                b[0] == 198 && (b[1] == 18 || b[1] == 19 || b[1] == 51 && b[2] == 100) ||
                b[0] == 203 && b[1] == 0 && b[2] == 113;
            return closed ? null : string.Join(".", b.Select(x => x.ToString()).ToArray());
        }
        internal const string NoGuildNotice = "You are in no guild, so your hits on the pole give no points and no silver.";
        internal static bool TellGuildless(Player hitter, DateTime now)
        {
            if (hitter.Guild != null || now < hitter.GuildWarNoticeAt) return false;
            hitter.GuildWarNoticeAt = now.AddSeconds(10);
            hitter.SendSystemMsg(NoGuildNotice);
            return true;
        }
        // The conductors of the castle carry the members of the winner for nothing.
        internal static bool RidesFree(Structures.Guild guild)
        {
            return guild != null && guild == CurrentHolder;
        }
        public static Dictionary<Structures.Guild, ulong> GuildScores = new Dictionary<Structures.Guild, ulong>();
        internal static void RecordDamage(Structures.Guild guild, uint damage, bool destroyed)
        {
            lock (Ownership)
            lock (GuildScores)
            {
                if (guild.DeleteFlag) return;
                ulong prior;
                GuildScores.TryGetValue(guild, out prior);
                GuildScores[guild] = prior + (destroyed ? damage : damage / 3);
            }
        }
        internal static KeyValuePair<Structures.Guild, ulong>[] Standings()
        {
            lock (GuildScores)
                return GuildScores.OrderByDescending(score => score.Value).Take(6).ToArray();
        }
        private static volatile EventScores board = new EventScores();
        public static void RoundEnd()
        {
            board.Clear();
            foreach (var role in Kernel.Clients.Values)
                if (role.MapID == 1038)
                    role.AttackPacket = null;
            // The guild with the most points holds the pole from now on. Nobody has won yet.
            lock (Ownership)
            {
                var top = Standings().FirstOrDefault();
                if (top.Key != null && top.Value > 0 && !top.Key.DeleteFlag &&
                    GuildManager.GetGuild(top.Key.Id) == top.Key && Keep("holder", () => KeepHolder(top.Key.Name)))
                {
                    CurrentHolder = top.Key;
                    ShowHolder(true);
                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, top.Key.Name + " now holds the pole of the Guild War."));
                }
            }
            QueueNextRound();
        }
        // The war is over: who holds the pole at this moment is the winner.
        private static bool Settle()
        {
            lock (Ownership)
            {
                var winner = CurrentHolder;
                if (winner == null)
                {
                    Kernel.SendToServer("The Guild War is over. Nobody holds the pole, so there is no new winner.", null, 0xff0000, ChatType.System);
                    return true;
                }
                if (winner.DeleteFlag || !Keep("winner", () => KeepWinner(winner))) return false;
                SetWinner(winner);
                Kernel.SendToServer("The Guild War is over. Winner: " + winner.Name + "!", null, 0xff0000, ChatType.System);
                return true;
            }
        }
        private static void SetWinner(Structures.Guild winner)
        {
            CurrentWinner = winner;
            foreach (var player in UserManager.Select(u => u != null).ToArray()) Title(player);
        }
        private static bool Keep(string what, Action write)
        {
            try { write(); return true; }
            catch (Exception error) { Console.WriteLine("GUILD_WAR_SAVE_FAIL " + what + " " + Kernel.WriteFailure(error)); return false; }
        }
        private static void ShowHolder(bool send)
        {
            if (!Kernel.Maps.ContainsKey(1038)) return;
            var pole = Kernel.Maps[1038].Search<SOB>(6700);
            if (pole == null) return;
            var holder = CurrentHolder;
            pole.Name = holder == null ? NoHolder : holder.Name;
            if (send) pole.SendToScreen(Packet.SpawnSob.Create(pole), true);
        }
        // Leader and deputies of the winner carry the title, nobody else does.
        internal static void Title(Player who)
        {
            lock (Ownership)
            {
                var winner = CurrentWinner;
                var rank = winner != null && who.GuildId == winner.Id ? who.GuildRank : GuildRank.None;
                Mark(who, Effect1.TopGuild, rank == GuildRank.GuildLeader);
                Mark(who, Effect1.TopDep, rank == GuildRank.DeputyLeader);
            }
        }
        private static void Mark(Player who, Effect1 title, bool wanted)
        {
            if (who.ContainsFlag1(title) == wanted) return;
            if (wanted) who.AddFlag1(title); else who.RemoveFlag1(title);
        }
        // The holder, the guilds under the same master and its allies cannot hit the pole.
        internal static bool Barred(Entity who)
        {
            return CurrentHolder != null && who is Player && Barred(((Player)who).GuildId);
        }
        internal static bool Barred(uint guildId)
        {
            var holder = CurrentHolder;
            if (holder == null || guildId == 0) return false;
            if (holder.Id == guildId) return true;
            var own = GuildManager.GetGuild(guildId);
            // Membership without a current GuildManager entry is stale.
            return own == null || own.MasterGuildId == holder.MasterGuildId || own.IsAllied(holder.Id);
        }
        // A dissolved guild holds nothing. No RoundLock: the caller may own a gate of its player.
        internal static bool GuildGone(Structures.Guild guild)
        {
            lock (Ownership)
            {
                bool won = CurrentWinner == guild, held = CurrentHolder == guild;
                if (won && held)
                {
                    if (!Keep("ownership", KeepVacant)) return false;
                }
                else if (won && !Keep("winner", () => KeepWinner(null))) return false;
                else if (held && !Keep("holder", () => KeepHolder(NoHolder))) return false;
                lock (GuildScores) GuildScores.Remove(guild);
                if (won) SetWinner(null);
                if (held)
                {
                    CurrentHolder = null;
                    ShowHolder(true);
                }
                return true;
            }
        }
        public static void StartRound()
        {
            if (nextRound != null) { nextRound.Dispose(); nextRound = null; }

            var toUpdate = Kernel.Maps[1038].Search<SOB>(6700);//pole
            if (toUpdate != null)
            {
                lock (Ownership)
                {
                    ShowHolder(false);
                    toUpdate.Health = 20000000;
                    toUpdate.SendToScreen(Packet.SpawnSob.Create(toUpdate), true);
                }
            }

            foreach (uint uid in new uint[] { 6701, 6702 })
            {
                var gate = Kernel.Maps[1038].Search<SOB>(uid);
                if (gate == null) continue;
                gate.Health = GateLife;
                SetGatePosition(gate, false);
            }

            lock (GuildScores) GuildScores.Clear();
            board.Clear();
            board = new EventScores();
        }
        private static List<string> Rows()
        {
            return Standings().Select((score, index) =>
                "N° " + (index + 1) + ": " + score.Key.Name + ": " + score.Value).ToList();
        }
        private static bool Away(Player who) { return who.Map == null || who.Map.ID != 1038; }
        // The list comes at once for who enters 1038 and goes for who leaves it.
        internal static void MapChanged(Player who, uint from)
        {
            if (from != 1038 && Away(who)) return;
            // Not on this thread: the caller may own a gate of its player.
            System.Threading.ThreadPool.QueueUserWorkItem(state =>
            {
                try { ShowOrDrop(who); }
                catch (Exception error) { Console.WriteLine("GUILD_WAR_LIST_FAIL " + Kernel.Failure(error)); }
            });
        }
        private static void ShowOrDrop(Player who)
        {
            var current = board;
            var rows = Rows();
            if (!Away(who) && rows.Count > 0) current.Show(new[] { who }, rows);
            current.Drop(p => p == who && Away(p));
        }
        public static void UpdateScoreTable()
        {
            try
            {
                var current = board;
                var rows = Rows();
                if (rows.Count > 0)
                    current.Show(UserManager.Select(u => u != null && !Away(u)), rows);
                current.Drop(Away);
            }
            catch (Exception P) { Console.WriteLine(P); } 
            DelayedActions.RemoveAction(DelayedActionType.UpdateGWScores);
            DelayedActions.AddAction(DelayedActionType.UpdateGWScores, UpdateScoreTable, 10000);
            //send
        }
        internal static bool CanMoveGate(Player user)
        {
            var holder = CurrentHolder;
            return holder != null && !holder.DeleteFlag && user.Guild == holder &&
                (user.GuildRank == GuildRank.GuildLeader || user.GuildRank == GuildRank.DeputyLeader);
        }

        // D30-GWSTATE: a fallen gate is repaired, never just closed. zf5517 cq_action 5030130-5030157 (left) and 5030190-5030216
        // (right): a gate with data1 1 (fallen, 5030100/5030102) offers only the leader of the holder (rankshow 1000, not a deputy)
        // "Would you like to repair the damaged gate?" for 100000 silver of the guild (action 717, syndicate money); 402770/402771
        // then raise it again shut (lookface 241). Closing it as a sound gate kept its 100 life, so it fell at the next hit until
        // the next round. The life after a repair is the life of a shut gate here (GateLife); 402771 writes 10000000 [UNVERIFIED].
        internal const uint RepairPrice = 100000;
        // Codex on 6ecb03ab: a check of the fund, TakeFunds and a refund were three steps, so a concurrent debit plus a
        // failed refund could cost the guild what was left (100000 read, 25000 spent meanwhile, 75000 taken and lost).
        // Guild.SpendFunds checks, debits and saves the whole price under the lock of the fund and gives it back itself
        // when the save fails, so the repair pays the whole price once or nothing.
        internal static bool CanRepairGate(Player user)
        {
            var holder = CurrentHolder;
            return holder != null && !holder.DeleteFlag && user.Guild == holder && user.GuildRank == GuildRank.GuildLeader;
        }

        // repair: the page offered the paid repair (true) or the free toggle (false); an answer to another offer is refused.
        internal static bool AnswerGate(Player user, SOB gate, object revision, bool repair)
        {
            lock (RoundLock)
            {
                if (gate == null || gate.GateRevision != revision || gate.BrokenGate != repair || !CanMoveGate(user)) return false;
                if (repair)
                {
                    var guild = user.Guild;
                    if (!CanRepairGate(user) || guild == null || !guild.SpendFunds(RepairPrice)) return false;
                    RepairGate(gate);
                    return true;
                }
                SetGatePosition(gate, !IsOpenGate(gate));
                return true;
            }
        }
        // Codex on 60b8f64e: the free toggle and the paid repair both answered choice 2, so a choice 2 sent again after the
        // page refreshed (a delayed duplicate, or a toggle page answered after the gate fell) could pay 100000 without a new
        // consent. Now each page records one offer bound to its gate and revision: choice 2 is only the free toggle, choice 3
        // only asks for the repair and shows a page with the price, and choice 4 pays once, only from that page, for the same
        // gate and revision. Any answer clears the offer, so a repeat, a refresh or a failed save needs a new page and consent.
        internal sealed class GateOffer { internal uint Npc; internal object Revision, Confirmed; internal bool Repair; }
        internal const byte ToggleChoice = 2, RepairChoice = 3, PayChoice = 4;
        internal enum GateAnswer { Refused, Toggled, Confirm, Repaired }
        internal static string RepairOption { get { return "Repair the Gate (" + RepairPrice + " guild silver)"; } }
        internal static string RepairQuestion { get { return "Pay " + RepairPrice + " silver of the guild fund to repair the damaged gate? It is paid once, now."; } }

        // The option of the gate page, or null for no page: the leader of the holder sees the paid repair of a fallen gate,
        // a deputy only the entry (""), and a sound gate the free toggle. A new page replaces the offer of the last one.
        internal static string Offer(Player user, SOB gate, GateOffer offer)
        {
            lock (RoundLock)
            {
                offer.Revision = null; offer.Confirmed = null;
                if (gate == null || !CanMoveGate(user)) return null;
                if (gate.BrokenGate && !CanRepairGate(user)) return "";
                offer.Npc = gate.UID; offer.Revision = gate.GateRevision; offer.Repair = gate.BrokenGate;
                return offer.Repair ? RepairOption : IsOpenGate(gate) ? "Close the Gate" : "Open the Gate";
            }
        }

        internal static GateAnswer Answer(Player user, SOB gate, GateOffer offer, byte choice)
        {
            lock (RoundLock)
            {
                object revision = offer.Revision, confirmed = offer.Confirmed;
                offer.Revision = null; offer.Confirmed = null;
                if (gate == null || revision == null || offer.Npc != gate.UID || revision != gate.GateRevision) return GateAnswer.Refused;
                if (choice == ToggleChoice)
                    return !offer.Repair && AnswerGate(user, gate, revision, false) ? GateAnswer.Toggled : GateAnswer.Refused;
                if (choice == RepairChoice)
                {
                    if (!offer.Repair || !CanRepairGate(user)) return GateAnswer.Refused;
                    offer.Revision = revision; offer.Confirmed = new object();
                    return GateAnswer.Confirm;
                }
                if (choice == PayChoice)
                    return offer.Repair && confirmed != null && AnswerGate(user, gate, revision, true) ? GateAnswer.Repaired : GateAnswer.Refused;
                return GateAnswer.Refused;
            }
        }

        // What a paid repair does to the gate: shut again, with the life of a shut gate.
        internal static void RepairGate(SOB gate)
        {
            gate.Health = GateLife;
            SetGatePosition(gate, false);
        }

        public static bool ToggleLeftGate() { return ToggleGate(6701); }
        public static bool ToggleRightGate() { return ToggleGate(6702); }
        private static bool ToggleGate(uint uid)
        {
            lock (RoundLock)
            {
                var gate = Kernel.Maps[1038].Search<SOB>(uid);
                // D30-GWSTATE: scripts have no repair price; a fallen gate stays fallen until repaired or the next round.
                if (gate == null || gate.BrokenGate) return false;
                SetGatePosition(gate, !IsOpenGate(gate));
                return true;
            }
        }
    }
}
