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
        public static Structures.Guild CurrentWinner;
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
                    // Reset the objectives without settling a winner or touching the holder.
                    StartRound();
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
            {
                if (role.Map.ID == 1038)
                    role.AttackPacket = null;
            }
            var sorted = Standings();
            if (!Kernel.AutomaticEventSettlementQualified || sorted.Length == 0)
            {
                Console.WriteLine("GUILD_WAR_SETTLEMENT_WITHHELD_UNQUALIFIED");
                QueueNextRound();
                return;
            }
            var winner = sorted.First();
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, winner.Key.Name + " has emerged victorious with a score of: " + winner.Value + " Congratulations for their valiant efforts"));
            if (CurrentWinner != null)
            {
                foreach (var member in CurrentWinner.Members())
                {
                    if (member.GuildRank == GuildRank.GuildLeader)
                        member.RemoveFlag1(Effect1.TopGuild);
                    else if (member.GuildRank == GuildRank.DeputyLeader)
                        member.RemoveFlag1(Effect1.TopDep);
                }
            }
            CurrentWinner = winner.Key;
            foreach (var member in CurrentWinner.Members())
            {
                if (member.GuildRank == GuildRank.GuildLeader)
                    member.AddFlag1(Effect1.TopGuild);
                else if (member.GuildRank == GuildRank.DeputyLeader)
                    member.AddFlag1(Effect1.TopDep);
            }
            var toUpdate = Kernel.Maps[1038].Search<SOB>(6700);//pole
            if (toUpdate != null)
            {
                toUpdate.Name = CurrentWinner.Name;
                toUpdate.SendToScreen(Packet.SpawnSob.Create(toUpdate), true);
            }
            Database.SetGwWinner(winner.Key);
            QueueNextRound();
            //Database save?           
        }
        public static void StartRound()
        {
            if (nextRound != null) { nextRound.Dispose(); nextRound = null; }
            LeftGateHp = RightGateHp = 10000000;

            var toUpdate = Kernel.Maps[1038].Search<SOB>(6700);//pole
            if (toUpdate != null)
            {
                if (CurrentWinner != null) toUpdate.Name = CurrentWinner.Name;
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
