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
    public static class GuildWar
    {
        public static Structures.Guild CurrentWinner;
        public static GenericActionList<DelayedActionType> DelayedActions = new GenericActionList<DelayedActionType>();
        public static bool Running = true;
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
        public static void RoundEnd()
        {
            foreach (var role in Kernel.Clients.Values)
            {
                if (role.Map.ID == 1038)
                    role.AttackPacket = null;
            }
            var sorted = Standings();
            if (!Kernel.AutomaticEventSettlementQualified || sorted.Length == 0)
            {
                Console.WriteLine("GUILD_WAR_SETTLEMENT_WITHHELD_UNQUALIFIED");
                DelayedActions.AddAction(DelayedActionType.GwRoundStart, StartRound, 10000);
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
            DelayedActions.AddAction(DelayedActionType.GwRoundStart, StartRound, 10000);
            //Database save?           
        }
        public static void StartRound()
        {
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
        }
        public static void UpdateScoreTable()
        {
            try
            {
                var ts = Standings();
                if (ts.Length > 0)
                {
                    int loop = 0;
                    foreach (Player role in UserManager.Select(u => u != null && u.Map.ID == 1038))
                    {
                        role.Send(new Packet.TalkPacket(ChatType.GuildWarFirst, ""));
                    }
                    foreach (KeyValuePair<Structures.Guild, ulong> score in ts)
                    {
                        loop++;
                        foreach (Player role in Kernel.Clients.Values)
                            if (role.Map.ID == 1038)
                                role.Send(new Packet.TalkPacket(ChatType.GuildWarNext, "N° " + loop + ": " + score.Key.Name + ": " + score.Value));
                    }  
                }
            }
            catch (Exception P) { Console.WriteLine(P); } 
            DelayedActions.RemoveAction(DelayedActionType.UpdateGWScores);
            DelayedActions.AddAction(DelayedActionType.UpdateGWScores, UpdateScoreTable, 10000);
            //send
        }
        public static bool ToggleLeftGate()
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
