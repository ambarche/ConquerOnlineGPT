using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Enum;
using Albetros.Game.Packet;
using System.IO;

namespace Albetros.Game
{
    public class QualifierMatch
    {
        public GenericActionList<DelayedActionType> DelayedActions = new GenericActionList<DelayedActionType>();
        private List<Player> Watchers;
        public QualifierMatch()
        {
            StartedAt = DateTime.Now;
            DelayedActions.AddAction(DelayedActionType.ArenaMatchTimeout, Timeout, 300000);
        }
        public Player Player1;
        public int Player1Damage;
        public uint Player1Cheers;

        public Player Player2;
        public int Player2Damage;
        public uint Player2Cheers;

        public DateTime StartedAt;
        public unsafe static implicit operator byte[](QualifierMatch packet)
        {
            var buffer = new byte[56 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2210);
                *((uint*)(ptr + 4)) = packet.Player1.UID;
                Packets.WriteString(packet.Player1.Name, 8, buffer);
                *((int*)(ptr + 24)) = packet.Player1Damage;
                *((uint*)(ptr + 28)) = packet.Player2.UID;
                Packets.WriteString(packet.Player2.Name, 32, buffer);
                *((int*)(ptr + 48)) = packet.Player2Damage;
            }
            return buffer;
        }
        #region Match Timeout
        public void Timeout()
        {
            if (Player1 == null || Player2 == null)
                return;
            if (Player1Damage > Player2Damage)
                Destroy(Player1);
            else
                Destroy(Player2);
        }
        #endregion
        #region Destroy Match
        private int ended;

        private Action returnOne, returnTwo;

        private static Action RememberExit(Player p)
        {
            uint map = p.MapID;
            ushort x = (ushort)p.X, y = (ushort)p.Y;
            bool blue = p.ContainsFlag1(Effect1.BlueName);
            return () =>
            {
                if (p.MapID != 700) return;
                if (!blue) p.RemoveFlag1(Effect1.BlueName);
                Player.CleanupStep("arena_heal", p.RestoreAfterEvent);
                if (!p.ChangeMapToRecordedPlace(x, y, map)) p.LeaveEvent();
            };
        }

        internal void RememberExits()
        {
            returnOne = RememberExit(Player1);
            returnTwo = RememberExit(Player2);
        }

        internal void Cancel()
        {
            if (System.Threading.Interlocked.CompareExchange(ref ended, 1, 0) != 0) return;
            ArenaQualifier.Matches.Remove(this);
            Player.CleanupStep("arena_timer", () => DelayedActions.RemoveAction(DelayedActionType.ArenaMatchTimeout));
            CancelPlayer(Player1, returnOne);
            CancelPlayer(Player2, returnTwo);
        }

        private void CancelPlayer(Player p, Action exit)
        {
            if (p.QualifierMatch != this) return;
            p.QualifierMatch = null;
            ArenaQualifier.CancelSignup(p);
            if (exit != null) Player.CleanupStep("arena_return", exit);
        }

        public void Forfeit(Player player)
        {
            if (player == Player1) Destroy(Player2);
            else if (player == Player2) Destroy(Player1);
        }

        public void Destroy(Player winner)
        {
            try
            {
                if (Player1 == null || Player2 == null || (winner != Player1 && winner != Player2) ||
                    Player1.QualifierMatch != this || Player2.QualifierMatch != this ||
                    System.Threading.Interlocked.CompareExchange(ref ended, 1, 0) != 0) return;
                Player loser = winner == Player1 ? Player2 : Player1;
                bool settle = false;
                try { settle = Database.RecordQualifier(winner, loser); }
                catch (Exception ex) { Console.WriteLine("ARENA_RESULT_ERROR " + ex.GetType().Name); }
                Player1.QualifierMatch = Player2.QualifierMatch = null;
                Player1.ArenaStats.AcceptBox = Player2.ArenaStats.AcceptBox = false;
                Player1.ArenaStats.Opponent = Player2.ArenaStats.Opponent = null;
                Player1.ArenaStats.Status = Player2.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                lock (ArenaQualifier.Matches) ArenaQualifier.Matches.Remove(this);
                ArenaAction send = new ArenaAction();
                send.DialogID = 1;
                Player1.Send(send);
                Player2.Send(send);
                if (settle)
                {
                    send.DialogID = 10;
                    loser.Send(send);
                    send.OptionID = 1;
                    winner.Send(send);
                }
                else Console.WriteLine("ARENA_RANKED_SETTLEMENT_WITHHELD_UNQUALIFIED");
                //Match Control
                send.DialogID = 6;
                send.OptionID = uint.MaxValue;
                Player1.Send(send);
                Player2.Send(send);

                //Exit Map
                Player1.ChangeMap(441, 380, 1002);
                Player2.ChangeMap(441, 380, 1002);                

                if (settle)
                {
                    //Update Rank
                    Player1.ArenaStats.Rank = Database.ArenaRanking(Player1.UID);
                    Player2.ArenaStats.Rank = Database.ArenaRanking(Player2.UID);
    
                    //Send Msgs
                    foreach (Player role in Kernel.Clients.Values)                
                        role.SendMessage("SYSTEM", "", winner.Name + " has defeated " + loser.Name + " in the qualifier and currently ranks " + winner.ArenaStats.Rank, uint.MaxValue, ChatType.Qualifier);
                }
                Player1.Send(Player1.ArenaStats);
                Player2.Send(Player2.ArenaStats);

                //Heal players
                Player1.Health = Player1.MaxHealth;
                Player2.Health = Player2.MaxHealth;

                //Remove flashing
                Player1.RemoveFlag1(Effect1.BlueName);
                Player2.RemoveFlag1(Effect1.BlueName);

                DelayedActions.RemoveAction(DelayedActionType.ArenaMatchTimeout);
            }
            catch (Exception p) { Console.WriteLine(p.ToString()); }
        }
        #endregion       
    }
    public static class ArenaQualifier
    {
        internal static int PageStart(ushort page, int size)
        {
            return Math.Max(0, page - 1) * size;
        }

        public static byte[] BuildPacket(ushort page)
        {
            QualifierMatch[] groups;
            lock (Matches) groups = Matches.ToArray();
            int first = PageStart(page, 6);
            int rows = Math.Max(0, Math.Min(6, groups.Length - first));
            MemoryStream strm = new MemoryStream();
            BinaryWriter wtr = new BinaryWriter(strm);
            wtr.Write((ushort)0);
            wtr.Write((ushort)2206);
            wtr.Write((uint)page);
            wtr.Write((uint)0x6);
            wtr.Write(groups.Length);
            wtr.Write((uint)PlayersInWaiting.Count);
            wtr.Write((uint)0);
            wtr.Write(rows);
            for (int count = first; count < first + rows; count++)
            {
                QualifierMatch entry = groups[count];

                wtr.Write((uint)entry.Player1.UID);
                wtr.Write((uint)entry.Player1.Mesh);
                for (int i = 0; i < 16; i++)
                {
                    if (i < entry.Player1.Name.Length)
                    {
                        wtr.Write((byte)entry.Player1.Name[i]);
                    }
                    else
                        wtr.Write((byte)0);
                }

                wtr.Write((uint)entry.Player1.Level);
                wtr.Write((uint)entry.Player1.Profession);
                wtr.Write((uint)0);
                wtr.Write((uint)entry.Player1.ArenaStats.Rank);
                wtr.Write((uint)entry.Player1.ArenaStats.ArenaPoints);
                wtr.Write((uint)entry.Player1.ArenaStats.WinsToday);
                wtr.Write((uint)entry.Player1.ArenaStats.LossesToday);
                wtr.Write((uint)entry.Player1.ArenaStats.CurrentHonor);
                wtr.Write((uint)entry.Player1.ArenaStats.TotalHonor);

                wtr.Write((uint)entry.Player2.UID);
                wtr.Write((uint)entry.Player2.Mesh);
                for (int i = 0; i < 16; i++)
                {
                    if (i < entry.Player2.Name.Length)
                    {
                        wtr.Write((byte)entry.Player2.Name[i]);
                    }
                    else
                        wtr.Write((byte)0);
                }

                wtr.Write((uint)entry.Player2.Level);
                wtr.Write((uint)entry.Player2.Profession);
                wtr.Write((uint)0);
                wtr.Write((uint)entry.Player2.ArenaStats.Rank);
                wtr.Write((uint)entry.Player2.ArenaStats.ArenaPoints);
                wtr.Write((uint)entry.Player2.ArenaStats.WinsToday);
                wtr.Write((uint)entry.Player2.ArenaStats.LossesToday);
                wtr.Write((uint)entry.Player2.ArenaStats.CurrentHonor);
                wtr.Write((uint)entry.Player2.ArenaStats.TotalHonor);
            }
            int packetlength = (int)strm.Length;
            strm.Position = 0;
            wtr.Write((ushort)packetlength);
            strm.Position = strm.Length;
            wtr.Write(Encoding.ASCII.GetBytes("TQServer"));
            strm.Position = 0;
            byte[] buf = new byte[strm.Length];
            strm.Read(buf, 0, buf.Length);
            wtr.Close();
            strm.Close();
            return buf;
        }
        public static List<Player> PlayersInWaiting = new List<Player>();//Lists players waiting to be paired
        public static List<QualifierMatch> Matches = new List<QualifierMatch>();//Lists current matches

        private static bool open = true;
        private static int generation;

        internal static string Status()
        {
            lock (Matches)
                return open ? "Solo Arena open all day. Waiting: " + PlayersInWaiting.Count + ", fights: " + Matches.Count + "." :
                    "Solo Arena stopped.";
        }

        internal static bool ChangeRunning(bool start)
        {
            lock (Matches)
            {
                if (open == start) return false;
                open = start;
                if (start) return true;
                generation++;
                var waiting = PlayersInWaiting.ToArray();
                PlayersInWaiting.Clear();
                foreach (Player p in waiting)
                    if (p.QualifierMatch == null) CancelSignup(p);
                foreach (var match in Matches.ToArray()) match.Cancel();
                return true;
            }
        }

        internal static void CancelSignup(Player p)
        {
            bool paired = p.ArenaStats.Opponent != null;
            p.ArenaStats.Opponent = null;
            p.ArenaStats.AcceptBox = false;
            p.ArenaStats.Status = ArenaStatistics.NotSignedUp;
            if (p.DelayedActions != null)
                Player.CleanupStep("arena_join_timer", () => p.DelayedActions.RemoveAction(DelayedActionType.ArenaJoinTimeout));
            if (!p.FinishedLogin) return;
            if (paired)
                Player.CleanupStep("arena_close", () => p.Send(new ArenaAction { DialogID = ArenaAction.Match, OptionID = uint.MaxValue }));
            Player.CleanupStep("arena_stats", () => p.Send(p.ArenaStats));
        }

        public static void DoQuit(Player user)
        {
            lock (Matches)
            {
                if (!open) return;
                DoQuitLocked(user);
            }
        }

        private static void DoQuitLocked(Player user)
        {
            try
            {
                if (PlayersInWaiting.Contains(user))
                    PlayersInWaiting.Remove(user);

                user.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                user.Send(user.ArenaStats);

                if (user.QualifierMatch != null && user.ArenaStats.Opponent != null)
                {
                    user.QualifierMatch.Destroy(user.QualifierMatch.Player1 == user? user.QualifierMatch.Player2: user.QualifierMatch.Player1);
                    return;
                }
            }
            catch { }
            //Check if user is in a match and if so... end it for both me AND opponent
        }
        public static void DoSignup(Player user)
        {
            lock (Matches)
            {
                if (!open) { user.SendSystemMsg(Status()); return; }
                if (user.RefuseJailed()) return;
                DoSignupLocked(user);
            }
        }

        private static void DoSignupLocked(Player user)
        {
            try
            {
                if (user.QualifierMatch != null || user.ArenaStats.Opponent != null) return;
                if (user.Event != null || user.EventTeam != null)
                {
                    user.SendMessage("SYSTEM", user.Name, "You are taking part in a server event. Please wait before signing up for arena!", 0xffffff, ChatType.System);
                    return;
                }
                if (user.ArenaStats.ArenaPoints < 1)
                    return;
                if (user.Map.ID == 601)
                    return;
                if (user.Map.ID == 700)
                    return;
                if (!PlayersInWaiting.Contains(user))
                {
                    PlayersInWaiting.Add(user);
                    user.ArenaStats.Status = ArenaStatistics.WaitingForOpponent;
                    user.Send(user.ArenaStats);
                    PairUp(user);//try to find them an opponent
                    user.Send(BuildPacket(1));
                    //request group list
                }
                else
                {
                    user.ArenaStats.Status = ArenaStatistics.WaitingForOpponent;
                    user.Send(user.ArenaStats);
                    PairUp(user);
                    user.Send(BuildPacket(1));//try to find them an opponent
                    //request group list
                }
            }
            catch { }
        }
        public static void PairUp(Player user)
        {
            lock (Matches)
            {
                if (!open) return;
                PairUpLocked(user);
            }
        }

        private static void PairUpLocked(Player user)
        {
            try
            {
                var Match =
                                  from I in PlayersInWaiting
                                  where I.ArenaStats.Opponent == null && I.QualifierMatch == null && (Math.Abs(user.Level - I.Level) < 20 && user.UID != I.UID && user.ArenaStats.ArenaPoints > 0)
                                  orderby Math.Abs(user.Level - I.Level) < 20 descending
                                  select I;
                if (Match.Count() > 0)
                {
                    Player opponent = Match.First();
                    //start match for both

                    user.ArenaStats.Opponent = opponent;
                    opponent.ArenaStats.AcceptBox = false;
                    user.ArenaStats.Status = ArenaStatistics.WaitingInactive;
                    user.Send(user.ArenaStats);

                    opponent.ArenaStats.Opponent = user;
                    opponent.ArenaStats.AcceptBox = false;
                    opponent.ArenaStats.Status = ArenaStatistics.WaitingInactive;
                    opponent.Send(opponent.ArenaStats);
                    opponent.Send(BuildPacket(1));

                    ArenaAction action = new ArenaAction();
                    action.DialogID = ArenaAction.StartCountDown;
                    action.Stat = user;
                    user.Send(action);

                    action.Stat = opponent;
                    opponent.Send(action);

                    int signup = generation;
                    user.DelayedActions.AddAction(DelayedActionType.ArenaJoinTimeout, () =>
                    {
                        lock (Matches)
                            if (open && signup == generation) DoJoinTimeoutLocked(user, opponent);
                    }, 60000);
                }
            }
            catch { }
        }
        public static void DoJoinTimeout(Player one, Player two)
        {
            lock (Matches)
            {
                if (!open) return;
                DoJoinTimeoutLocked(one, two);
            }
        }

        private static void DoJoinTimeoutLocked(Player one, Player two)
        {
            try
            {
                if (one.QualifierMatch != null || two.QualifierMatch != null || one.ArenaStats.Opponent != two || two.ArenaStats.Opponent != one) return;
                if (!one.ArenaStats.AcceptBox)
                {
                    if (!two.ArenaStats.AcceptBox)
                    {
                        two.SendMessage("SYSTEM", two.Name, "You did not accept the challenge in time and were removed from the waiting list!", uint.MaxValue, ChatType.Qualifier);
                        two.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                        two.Send(two.ArenaStats);

                        one.SendMessage("SYSTEM", one.Name, "You did not accept the challenge in time and were removed from the waiting list!", uint.MaxValue, ChatType.Qualifier);
                        one.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                        one.Send(one.ArenaStats);

                        two.ArenaStats.Opponent = null;
                        two.ArenaStats.AcceptBox = false;
                        one.ArenaStats.Opponent = null;
                        one.ArenaStats.AcceptBox = false;

                        if (PlayersInWaiting.Contains(one))
                            PlayersInWaiting.Remove(one);
                        if (PlayersInWaiting.Contains(two))
                            PlayersInWaiting.Remove(two);
                    }
                    else//two wins
                    {
                        ArenaAction sign = new ArenaAction();
                        sign.DialogID = ArenaAction.OpponentGaveUp;
                        two.Send(sign);
                        two.ArenaStats.Status = ArenaStatistics.WaitingForOpponent;
                        two.Send(two.ArenaStats);

                        two.ArenaStats.Opponent = null;
                        two.ArenaStats.AcceptBox = false;

                        if (PlayersInWaiting.Contains(one))
                            PlayersInWaiting.Remove(one);

                        sign.DialogID = 10;
                        sign.OptionID = 0;
                        one.Send(sign);
                        one.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                        one.Send(one.ArenaStats);
                        one.ArenaStats.Opponent = null;
                        one.ArenaStats.AcceptBox = false;
                        one.SendMessage("SYSTEM", one.Name, "You did not accept the challenge in time and were removed from the waiting list!", uint.MaxValue, ChatType.Qualifier);
                    }
                }
                else if (!two.ArenaStats.AcceptBox)
                {
                    if (!one.ArenaStats.AcceptBox)
                    {
                        two.SendMessage("SYSTEM", two.Name, "You did not accept the challenge in time and were removed from the waiting list!", uint.MaxValue, ChatType.Qualifier);
                        two.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                        two.Send(two.ArenaStats);

                        one.SendMessage("SYSTEM", one.Name, "You did not accept the challenge in time and were removed from the waiting list!", uint.MaxValue, ChatType.Qualifier);
                        one.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                        one.Send(one.ArenaStats);

                        two.ArenaStats.Opponent = null;
                        two.ArenaStats.AcceptBox = false;
                        one.ArenaStats.Opponent = null;
                        one.ArenaStats.AcceptBox = false;

                        if (PlayersInWaiting.Contains(one))
                            PlayersInWaiting.Remove(one);
                        if (PlayersInWaiting.Contains(two))
                            PlayersInWaiting.Remove(two);
                    }
                    else
                    {
                        ArenaAction sign = new ArenaAction();
                        sign.DialogID = ArenaAction.OpponentGaveUp;
                        one.Send(sign);
                        one.ArenaStats.Status = ArenaStatistics.WaitingForOpponent;
                        one.Send(one.ArenaStats);

                        one.ArenaStats.Opponent = null;
                        one.ArenaStats.AcceptBox = false;

                        if (PlayersInWaiting.Contains(two))
                            PlayersInWaiting.Remove(two);


                        sign.DialogID = 10;
                        sign.OptionID = 0;
                        two.Send(sign);
                        two.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                        two.Send(two.ArenaStats);
                        two.ArenaStats.Opponent = null;
                        two.ArenaStats.AcceptBox = false;
                        two.SendMessage("SYSTEM", two.Name, "You did not accept the challenge in time and were removed from the waiting list!", uint.MaxValue, ChatType.Qualifier);
                    }
                }
            }
            catch { }
        }

        public static void DoGiveUp(Player user)
        {
            lock (Matches)
            {
                if (!open) return;
                DoGiveUpLocked(user);
            }
        }

        private static void DoGiveUpLocked(Player user)
        {
            try
            {
                var active = user.QualifierMatch;
                if (active != null) { active.Forfeit(user); return; }
                if (user.Map.DynamicID != 0)
                {
                    Kernel.WriteLine("Cannot DoGiveUp when on a dynamic map iD");
                    return;
                }
                user.ArenaStats.Status = ArenaStatistics.WaitingInactive;
                user.Send(user.ArenaStats);

                if (user.ArenaStats.Opponent != null)
                {
                    ArenaAction sign = new ArenaAction();
                    sign.DialogID = ArenaAction.OpponentGaveUp;
                    user.ArenaStats.Opponent.Send(sign);
                    user.ArenaStats.Opponent.SendMessage("SYSTEM", user.ArenaStats.Opponent.Name, user.Name + " gave up. You have been re-entered to the waiting list!", uint.MaxValue, ChatType.Qualifier);
                    user.ArenaStats.Opponent.ArenaStats.Status = ArenaStatistics.WaitingForOpponent;
                    user.ArenaStats.Opponent.Send(user.ArenaStats.Opponent.ArenaStats);
                    user.ArenaStats.Opponent.ArenaStats.Opponent = null;
                    user.ArenaStats.Opponent.ArenaStats.AcceptBox = false;
                }

                user.ArenaStats.Opponent = null;
                user.ArenaStats.AcceptBox = false;
                PlayersInWaiting.Remove(user);
            }
            catch { }
        }
        public static void DoAccept(Player user)
        {
            lock (Matches)
            {
                if (!open || user.RefuseJailed()) return;
                DoAcceptLocked(user);
            }
        }

        private static void DoAcceptLocked(Player user)
        {
            if (user.ArenaStats.ArenaPoints == 0)
                return;
            if (user.ArenaStats.Opponent != null)
            {
                user.ArenaStats.AcceptBox = true;
                Player opponent = user.ArenaStats.Opponent;
                if (opponent.ArenaStats.Opponent != null && opponent.ArenaStats.Opponent == user)
                {
                   
                    if (opponent.ArenaStats.AcceptBox)
                    {
                        DoStart(user, opponent);
                    }                   
                }
            }
            //We now need to check if the target exists... and do the whole accept routine            
        }
        public static void DoStart(Player one, Player two)
        {
            lock (Matches)
            {
                if (open && one.QualifierMatch == null && two.QualifierMatch == null && one.ArenaStats.Opponent == two && two.ArenaStats.Opponent == one && one.ArenaStats.AcceptBox && two.ArenaStats.AcceptBox)
                {
                    QualifierMatch match = new QualifierMatch();
                    match.Player1 = one;
                    match.Player1Damage = 0;
                    match.Player1Cheers = 0;

                    match.Player2 = two;
                    match.Player2Damage = 0;
                    match.Player2Damage = 0;

                    match.RememberExits();
                    one.QualifierMatch = match;
                    two.QualifierMatch = match;


                    Map dynaMap = new Map(one.UID, 700);
                    PlayersInWaiting.Remove(one);
                    PlayersInWaiting.Remove(two);
                    Matches.Add(match);
                    if (!one.GotoDynamicMap((ushort)Kernel.RandomNext(35, 70), (ushort)Kernel.RandomNext(35, 70), 700, dynaMap) ||
                        !two.GotoDynamicMap((ushort)Kernel.RandomNext(35, 70), (ushort)Kernel.RandomNext(35, 70), 700, dynaMap))
                    {
                        match.Cancel();
                        return;
                    }


                    ArenaAction start = new ArenaAction();
                    start.DialogID = ArenaAction.StartTheFight;
                    start.Stat = one;
                    two.Send(start);
                    start.Stat = two;

                    one.Send(start);
                    start.DialogID = ArenaAction.Match;
                    start.OptionID = ArenaAction.MatchOn;
                    one.Send(start);

                    one.Health = one.MaxHealth;
                    one.RemoveFlag1(Effect1.Ghost);
                    one.RemoveFlag1(Effect1.Dead);
                    one.RemoveFlag1(Effect1.Riding);
                    one.Transformation = 0;

                    two.Send(start);
                    two.Health = two.MaxHealth;
                    two.RemoveFlag1(Effect1.Ghost);
                    two.RemoveFlag1(Effect1.Dead);
                    two.RemoveFlag1(Effect1.Riding);
                    two.Transformation = 0;

                    one.Send(one.QualifierMatch);
                    two.Send(two.QualifierMatch);

                }
            }
        /*    else
            {
                one.ArenaStats.Opponent = null;
                one.ArenaStats.AcceptBox = false;
                one.ArenaStats.Status = ArenaStatistics.WaitingForOpponent;
                one.Send(one.ArenaStats);

                two.ArenaStats.Opponent = null;
                two.ArenaStats.AcceptBox = false;
                two.ArenaStats.Status = ArenaStatistics.WaitingForOpponent;
                two.Send(one.ArenaStats);
            }*/

        }
    }
}
