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

    public static class GuildWar
    {
        internal const string NoHolder = "NONE"; // SpawnSob sends no name then
        // Winner: who held the pole when the last war ended (titles). Holder: whose pole it is now (name, gates).
        public static volatile Structures.Guild CurrentWinner;
        public static volatile Structures.Guild CurrentHolder;
        internal static Action<Structures.Guild> KeepWinner = Database.SetGwWinner;
        internal static Action<string> KeepHolder = Database.SetGwHolder;
        public static GenericActionList<DelayedActionType> DelayedActions = new GenericActionList<DelayedActionType>();
        public static volatile bool Running = true;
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
                    foreach (var player in Kernel.Clients.Values)
                    {
                        var attack = player.AttackPacket;
                        if (attack.HasValue && IsObjective(player.MapID, attack.Value.TargetId))
                            player.AttackPacket = null;
                    }
                    Settle();
                    StartRound(); // whole pole and shut gates; the holder stays
                }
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
        public static uint LeftGateHp = 10000000;
        public static uint RightGateHp = 10000000;
        public static Dictionary<Structures.Guild, ulong> GuildScores = new Dictionary<Structures.Guild, ulong>();
        internal static void RecordDamage(Structures.Guild guild, uint damage, bool destroyed)
        {
            lock (GuildScores)
            {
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
            var top = Standings().FirstOrDefault();
            if (top.Key != null && top.Value > 0)
            {
                CurrentHolder = top.Key;
                ShowHolder(true);
                Keep("holder", () => KeepHolder(top.Key.Name));
                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, top.Key.Name + " now holds the pole of the Guild War."));
            }
            QueueNextRound();
        }
        // The war is over: who holds the pole at this moment is the winner.
        private static void Settle()
        {
            var winner = CurrentHolder;
            if (winner == null)
            {
                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "The Guild War has ended. Nobody holds the pole, so there is no new winner."));
                return;
            }
            CurrentWinner = winner;
            Keep("winner", () => KeepWinner(winner));
            foreach (var player in UserManager.Select(u => u != null).ToArray()) Title(player);
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "The Guild War has ended. " + winner.Name + " holds the pole and is the winner!"));
        }
        private static void Keep(string what, Action write)
        {
            try { write(); }
            catch (Exception error) { Console.WriteLine("GUILD_WAR_SAVE_FAIL " + what + " " + Kernel.Failure(error)); }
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
            var winner = CurrentWinner;
            if (winner == null) return;
            var rank = who.GuildId == winner.Id ? who.GuildRank : GuildRank.None;
            Mark(who, Effect1.TopGuild, rank == GuildRank.GuildLeader);
            Mark(who, Effect1.TopDep, rank == GuildRank.DeputyLeader);
        }
        private static void Mark(Player who, Effect1 title, bool wanted)
        {
            if (who.ContainsFlag1(title) == wanted) return;
            if (wanted) who.AddFlag1(title); else who.RemoveFlag1(title);
        }
        // The holder, the guilds under the same master and its allies do not hit pole or gates.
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
        internal static void GuildGone(Structures.Guild guild)
        {
            lock (GuildScores) GuildScores.Remove(guild);
            if (CurrentWinner == guild) { CurrentWinner = null; Keep("winner", () => KeepWinner(null)); }
            if (CurrentHolder != guild) return;
            CurrentHolder = null;
            ShowHolder(true);
            Keep("holder", () => KeepHolder(NoHolder));
        }
        public static void StartRound()
        {
            if (nextRound != null) { nextRound.Dispose(); nextRound = null; }
            LeftGateHp = RightGateHp = 10000000;

            var toUpdate = Kernel.Maps[1038].Search<SOB>(6700);//pole
            if (toUpdate != null)
            {
                ShowHolder(false);
                toUpdate.Health = 20000000;
                toUpdate.SendToScreen(Packet.SpawnSob.Create(toUpdate), true);
            }

            toUpdate = Kernel.Maps[1038].Search<SOB>(6701);//LeftGate
            if (toUpdate != null)
            {
                toUpdate.Mesh = 241;
                toUpdate.Health = 5000000;
                toUpdate.MaxHP = toUpdate.Health;
                toUpdate.SendToScreen(Packet.SpawnSob.Create(toUpdate), true);
            }

            toUpdate = Kernel.Maps[1038].Search<SOB>(6702); //RightGate
            if (toUpdate != null)
            {
                toUpdate.Mesh = 271;
                toUpdate.Health = 5000000;
                toUpdate.MaxHP = toUpdate.Health;
                toUpdate.SendToScreen(Packet.SpawnSob.Create(toUpdate), true);
            }

            lock (GuildScores) GuildScores.Clear();
            board.Clear();
            board = new EventScores();
        }
        public static void UpdateScoreTable()
        {
            try
            {
                var current = board;
                var rows = Standings().Select((score, index) =>
                    "N° " + (index + 1) + ": " + score.Key.Name + ": " + score.Value).ToList();
                if (rows.Count > 0)
                    current.Show(UserManager.Select(u => u != null && u.Map.ID == 1038), rows);
            }
            catch (Exception P) { Console.WriteLine(P); } 
            DelayedActions.RemoveAction(DelayedActionType.UpdateGWScores);
            DelayedActions.AddAction(DelayedActionType.UpdateGWScores, UpdateScoreTable, 10000);
            //send
        }
        public static bool ToggleLeftGate()
        {
            lock (RoundLock) return MoveLeftGate();
        }
        private static bool MoveLeftGate()
        {
            try
            {
                SOB leftGate = Kernel.Maps[1038].Search<SOB>(6701);
                if (leftGate.Mesh == 241)
                {
                    leftGate.MaxHP = 0;
                    LeftGateHp = leftGate.Health;
                    leftGate.Mesh = 251;
                    leftGate.Health = 0;
                    leftGate.SendToScreen(Packet.SpawnSob.Create(leftGate), true);
                }
                else
                {
                    leftGate.MaxHP = 10000000;
                    leftGate.Health = LeftGateHp;
                    leftGate.Mesh = 241;
                    leftGate.SendToScreen(Packet.SpawnSob.Create(leftGate), true);
                }
            }
            catch (Exception P) { Console.WriteLine(P); return false; }
            return true;

        }
        public static bool ToggleRightGate()
        {
            lock (RoundLock) return MoveRightGate();
        }
        private static bool MoveRightGate()
        {
            try
            {
                SOB rightgate = Kernel.Maps[1038].Search<SOB>(6702);
                if (rightgate.Mesh == 271)
                {
                    rightgate.MaxHP = 0;
                    RightGateHp = rightgate.Health;
                    rightgate.Mesh = 287;
                    rightgate.Health = 0;
                    rightgate.SendToScreen(Packet.SpawnSob.Create(rightgate), true);
                }
                else
                {
                    rightgate.MaxHP = 10000000;
                    rightgate.Health = RightGateHp;
                    rightgate.Mesh = 271;
                    rightgate.SendToScreen(Packet.SpawnSob.Create(rightgate), true);
                }
            }
            catch (Exception P) { Console.WriteLine(P); return false; }
            return true;
        }
    }
}
