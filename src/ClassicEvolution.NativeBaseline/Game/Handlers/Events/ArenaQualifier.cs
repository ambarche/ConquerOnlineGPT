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
        public void Destroy(Player winner)
        {
            try
            {
                if (Player1 == null || Player2 == null)
                    return;
                Player loser = Player2;
                if(Player2 == winner)
                    loser = Player1;
                ArenaAction send = new ArenaAction();              
                send.DialogID = 1;
                Player1.Send(send);
                Player2.Send(send);

                bool settle = Kernel.AutomaticEventSettlementQualified && (winner == Player1 || winner == Player2);
                if (settle)
                {
                    if (winner == Player1)
                    {
                        int pointChange = (int)(Player2.ArenaStats.ArenaPoints * .03);
                        //Update ArenaStats
                        Player1.ArenaStats.ArenaPoints += pointChange;
                        Player2.ArenaStats.ArenaPoints -= pointChange;
                        //Show Win/Lose Window
                        send.DialogID = 10;
                        Player2.Send(send);
                        send.OptionID = 1;
                        Player1.Send(send);
    
                        //Update win/loss for character/db
                        Player2.ArenaStats.LossesTotal++;
                        Player1.ArenaStats.WinsTotal++;
                        Database.ModifyCharacter(Player2.ArenaStats.LossesTotal, "LossesTotal", Player2.UID);
                        Database.ModifyCharacter(Player1.ArenaStats.LossesTotal, "WinsTotal", Player1.UID);
                    }
                    else
                    {
                        int pointChange = (int)(Player1.ArenaStats.ArenaPoints * .03);
                        //Update ArenaStats
                        Player1.ArenaStats.ArenaPoints -= pointChange;
                        Player2.ArenaStats.ArenaPoints += pointChange;
                        //Show Win/Lose Window                   
                        send.DialogID = 10;
                        Player1.Send(send);
                        send.OptionID = 1;
                        Player2.Send(send); 
                        
                        //Update win/loss for character/db
                        Player1.ArenaStats.LossesTotal++;
                        Player2.ArenaStats.WinsTotal++;
                        Database.ModifyCharacter(Player1.ArenaStats.LossesTotal, "LossesTotal", Player1.UID);
                        Database.ModifyCharacter(Player2.ArenaStats.LossesTotal, "WinsTotal", Player2.UID);
                    }
                }
                else
                {
                    Console.WriteLine("ARENA_RANKED_SETTLEMENT_WITHHELD_UNQUALIFIED");
                }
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
                    //Update Database
                    Database.ModifyCharacter(Player1.ArenaStats.ArenaPoints, "ArenaPoints", Player1.UID);
                    Database.ModifyCharacter(Player2.ArenaStats.ArenaPoints, "ArenaPoints", Player2.UID);
    
                    //Update Rank
                    Player1.ArenaStats.Rank = Database.ArenaRanking(Player1.UID);
                    Player2.ArenaStats.Rank = Database.ArenaRanking(Player2.UID);
    
                    //Send Msgs
                    foreach (Player role in Kernel.Clients.Values)                
                        role.SendMessage("SYSTEM", "", winner.Name + " has defeated " + loser.Name + " in the qualifier and currently ranks " + winner.ArenaStats.Rank, uint.MaxValue, ChatType.Qualifier);
                }
                //Set inactive
                Player1.ArenaStats.Opponent = null;
                Player2.ArenaStats.Opponent = null;
                Player1.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                Player2.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                Player1.Send(Player1.ArenaStats);
                Player2.Send(Player2.ArenaStats);

                //Heal players
                Player1.Health = Player1.MaxHealth;
                Player2.Health = Player2.MaxHealth;

                //Remove flashing
                Player1.RemoveFlag1(Effect1.BlueName);
                Player2.RemoveFlag1(Effect1.BlueName);

                //Destroy Match
                if(ArenaQualifier.Matches.Contains(this))
                    ArenaQualifier.Matches.Remove(this);
                DelayedActions.RemoveAction(DelayedActionType.UpdateQualifierScores);
                Player1 = null;
                Player2 = null;
                Watchers = null;
                DelayedActions = null;
            }
            catch (Exception p) { Console.WriteLine(p.ToString()); }
        }
        #endregion       
    }
    public static class ArenaQualifier
    {
        public static byte[] BuildPacket(ushort page)
        {
            MemoryStream strm = new MemoryStream();
            BinaryWriter wtr = new BinaryWriter(strm);
            wtr.Write((ushort)0);
            wtr.Write((ushort)2206);
            wtr.Write((uint)page);
            wtr.Write((uint)0x6);
            wtr.Write((uint)Matches.Count);
            wtr.Write((uint)PlayersInWaiting.Count);
            wtr.Write((uint)0);
            page--;
            wtr.Write((uint)(Matches.Count - page));
            QualifierMatch[] GroupsList = Matches.ToArray();
            for (int count = page; count < page + 6; count++)
            {
                if (count >= Matches.Count)
                    break;

                QualifierMatch entry = GroupsList[count];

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

        public static void DoQuit(Player user)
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
            try
            {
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
                    user.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                    user.Send(user.ArenaStats);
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
            try
            {
                var Match =
                                  from I in PlayersInWaiting
                                  where (Math.Abs(user.Level - I.Level) < 20 && user.UID != I.UID && user.ArenaStats.ArenaPoints > 0)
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
                    opponent.Send(user.ArenaStats);

                    ArenaAction action = new ArenaAction();
                    action.DialogID = ArenaAction.StartCountDown;
                    action.Stat = user;
                    user.Send(action);

                    action.Stat = opponent;
                    opponent.Send(action);

                    user.DelayedActions.AddAction(DelayedActionType.ArenaJoinTimeout, new Action(() => DoJoinTimeout(user, opponent)), 60000);
                }
            }
            catch { }
        }
        public static void DoJoinTimeout(Player one, Player two)
        {
            try
            {
                if (!one.ArenaStats.AcceptBox)
                {
                    if (!two.ArenaStats.AcceptBox)
                    {
                        two.SendMessage("SYSTEM", two.Name, "You did not accept the challenge in time and were removed from the waiting list!", uint.MaxValue, ChatType.Qualifier);
                        two.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                        two.Send(one.ArenaStats);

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
            try
            {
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
        //    if (one.ArenaStats.Opponent == two.ArenaStats.Opponent && one.QualifierMatch == null && two.QualifierMatch == null)
            {
                if (one.ArenaStats.AcceptBox && two.ArenaStats.AcceptBox)
                {
                    QualifierMatch match = new QualifierMatch();
                    match.Player1 = one;
                    match.Player1Damage = 0;
                    match.Player1Cheers = 0;

                    match.Player2 = two;
                    match.Player2Damage = 0;
                    match.Player2Damage = 0;

                    one.QualifierMatch = match;
                    two.QualifierMatch = match;


                    Map dynaMap = new Map(one.UID, 700);
                    one.GotoDynamicMap((ushort)Kernel.RandomNext(35, 70), (ushort)Kernel.RandomNext(35, 70), 700, dynaMap);
                    two.GotoDynamicMap((ushort)Kernel.RandomNext(35, 70), (ushort)Kernel.RandomNext(35, 70), 700, dynaMap);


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
                    Matches.Add(match);
                    if (PlayersInWaiting.Contains(one))
                        PlayersInWaiting.Remove(one);
                    if (PlayersInWaiting.Contains(two))
                        PlayersInWaiting.Remove(two);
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
