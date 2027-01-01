using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Util;
using Albetros.Core.Enum;

namespace Albetros.Game.Capture_The_Flag
{
    public class Handler
    {
        public volatile bool WaitingPeriod = false;
        internal readonly DateTime Opened = DateTime.Now;
        public Map Map;
        public Team Red;
        public IList<Point> RedSpawns = new List<Point> { new Point(35, 79), new Point(78, 35) };
        public Team Blue;
        public IList<Point> BlueSpawns = new List<Point> { new Point(180, 216), new Point(211, 178) };
        public Team White;
        public IList<Point> WhiteSpawns = new List<Point> { new Point(49, 133), new Point(111, 192) };
        public Team Black;
        public IList<Point> BlackSpawns = new List<Point> { new Point(195, 106), new Point(146, 56) };
        public int ScoreLimit;
        public GenericActionList<DelayedActionType> DelayedActions = new GenericActionList<DelayedActionType>();
        public void TriggerWaitingPeriod()
        {
            Kernel.EventInProgress = true;
            foreach (Player role in Kernel.Clients.Values)
            {
                role.LastNPC = 8589;
                role.Send(Packet.NpcReply.Create(1, DialogAction.Popup, "Capture the flag is starting. Do you wish to join?"));
            }
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "Capture the flag will start in one minute! Enter the waiting map to join!"));
            WaitingPeriod = true;
            DelayedActions.AddAction(DelayedActionType.CTFStart,
                Albetros.Game.Handler.MatchTimer(Start, () => WaitingPeriod = false), 60000);
        }
        internal readonly object Settlement = new object();
        internal static volatile byte[] LastStandings;
        internal bool Ended { get; private set; }

        public bool Destroy()
        {
            return Finish(null);
        }

        private void RemoveFlags()
        {
            if (Red != null)
            {
                Map.Remove(Red.Flag,true);
                Map.Remove(Red.GroundFlag, true);
            }
            if (Blue != null)
            {
                Map.Remove(Blue.Flag, true);
                Map.Remove(Blue.GroundFlag, true);
            }
            if (White != null)
            {
                Map.Remove(White.Flag, true);
                Map.Remove(White.GroundFlag, true);
            } 
            if (Black != null)
            {
                Map.Remove(Black.Flag, true);
                Map.Remove(Black.GroundFlag, true);
            }
            DelayedActions.RemoveAction(DelayedActionType.CTFStart);

        }
        public void Start()
        {
            WaitingPeriod = false; // also close registration when fewer than four joined
            Kernel.EventInProgress = false;
            bool fourPerson = false;
            ScoreLimit = 5;
            var query = Kernel.Clients.Values.Where(I => I.MapID == 1616 && !I.NativeVisitor).OrderByDescending(I => I.BattlePower/10).ThenBy(I => I.ProfessionSort);
            if(Kernel.RandomNext(101) > 50)
               query = Kernel.Clients.Values.Where(I => I.MapID == 1616 && !I.NativeVisitor).OrderBy(I => I.BattlePower / 10).ThenBy(I => I.ProfessionSort);
            if (query.Count() < 4)
            {
                Albetros.Game.Handler.ReturnWaitingPlayers();
                if (Kernel.CaptureTheFlag == this) Kernel.CaptureTheFlag = null;
                Kernel.SendToServer(new Packet.TalkPacket(Core.Enum.ChatType.Center, "Capture the flag cannot start with less than 4 players"));
                return;
            }
            List<Player> Players = new List<Player>();
            foreach (Player role in query)
                if (!Players.Contains(role))
                    Players.Add(role);
            if (Players.Count > 16)
            { fourPerson = true; ScoreLimit = 10; }
            if (!Kernel.Maps.ContainsKey(2060))
                Kernel.Maps.Add(2060, new Map(2060, 2060));
            Map = Kernel.Maps[2060];
            Red = new Team(TeamType.Red,  new Point(63, 63), 10001, this);
            Blue = new Team(TeamType.Blue, new Point(197, 200), 10002, this);

            if (fourPerson)
            {
                White = new Team(TeamType.White, new Point(86, 179), 10003, this);
                Black = new Team(TeamType.Black, new Point(184, 90), 10004, this);
            }

            int loop = 1;
            if (Calculations.Damage.PercentSuccess(50))
                loop = 2;
            if (fourPerson)
                loop = Kernel.RandomNext(1, 4);
            while (Players.Count > 0)
            {
                if (loop == 1)
                {
                    Red.Members.Add(Players[0]);
                    Players[0].CtfTeam = Red;
                    Players.RemoveAt(0);
                    loop = 2;
                }
                else if (loop == 2)
                {
                    Blue.Members.Add(Players[0]);
                    Players[0].CtfTeam = Blue;
                    Players.RemoveAt(0);
                    if (fourPerson)
                        loop = 3;
                    else
                        loop = 1;
                }
                else if (loop == 3)
                {
                    if (!fourPerson)
                    { loop = 1; continue; }
                    White.Members.Add(Players[0]);
                    Players[0].CtfTeam = White;
                    Players.RemoveAt(0);
                    if (fourPerson)
                        loop = 4;                    
                }
                else if (loop == 4)
                {
                    if (!fourPerson)
                    { loop = 1; continue; }
                    Black.Members.Add(Players[0]);
                    Players[0].CtfTeam = Black;
                    Players.RemoveAt(0);
                    loop = 1;
                }
            } 
            
            //we have teams sorted... start the event/teleport them!
           
            foreach (Player role in Red.Members)
            {
                role.AddEffect1(Core.Enum.Effect1.IceBlock, 10000);
                if (role.ChangeMap(64, 64, 2060))
                    role.SetDisguiseGarment(181625);
            }
            foreach (Player role in Blue.Members)
            {
                role.AddEffect1(Core.Enum.Effect1.IceBlock, 10000);
                if (role.ChangeMap(194, 197, 2060))
                    role.SetDisguiseGarment(181825);
            }
            if (fourPerson)
            {
                foreach (Player role in Black.Members)
                {
                    role.AddEffect1(Core.Enum.Effect1.IceBlock, 10000);
                    if (role.ChangeMap(182, 92, 2060))
                        role.SetDisguiseGarment(181625);
                }
                foreach (Player role in White.Members)
                {
                    role.AddEffect1(Core.Enum.Effect1.IceBlock, 10000);
                    if (role.ChangeMap(89, 181, 2060))
                        role.SetDisguiseGarment(181825);
                }
            }
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "Capture the flag has started! Those who did not join must wait till next time!"));
        }
        internal static void ReleaseMember(Team team, Player role)
        {
            if (team == null || role.CtfTeam != team) return;
            role.CaptureFlagOwner = TeamType.NONE;
            role.CtfTeam = null;
        }

        private void ReturnTeam(Team team)
        {
            if (team == null) return;
            foreach (var role in team.Members.ToArray())
            {
                if (role.CtfTeam != team) continue;
                try
                {
                    role.RemoveFlag1(Effect1.BlueName);
                    role.RemoveFlag2(Effect2.CaryingFlag);
                    role.SetDisguiseGarment(0);
                }
                catch (Exception error)
                {
                    Console.WriteLine("CTF_RETURN_FAIL " + Albetros.Game.Kernel.Failure(error));
                }
                finally
                {
                    Player.CleanupStep("ctf_return", role.LeaveEvent);
                    ReleaseMember(team, role);
                }
            }
        }

        internal int AwardOnce(HashSet<uint> paid, Team winner, Team team, Player role)
        {
            if (winner == null || team == null || role.CtfTeam != team || !paid.Add(role.UID)) return 0;
            return team == winner ? 600 : 300;
        }

        internal bool Finish(Team winner)
        {
            lock (Settlement)
            {
                if (Ended || Kernel.CaptureTheFlag != this) return false;
                var teams = new[] { Red, Blue, White, Black };
                if (winner != null && (!teams.Contains(winner) || ScoreLimit <= 0 || winner.Score < ScoreLimit))
                    return false;
                Ended = true;
                try
                {
                    if (winner != null)
                    {
                        Player.CleanupStep("ctf_standings", () => LastStandings = PacketHandler.CtfStandings(this));
                        var paid = new HashSet<uint>();
                        foreach (var team in teams)
                        {
                            if (team == null) continue;
                            foreach (var role in team.Members.ToArray())
                            {
                                int amount = AwardOnce(paid, winner, team, role);
                                if (amount > 0)
                                    Player.CleanupStep("ctf_reward_save", () => role.AwardMatchExperience(amount));
                            }
                        }
                        Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "The " + winner.TeamName + " team is victorious! CTF has ended"));
                    }
                }
                finally
                {
                    Player.CleanupStep("ctf_flags", RemoveFlags);
                    foreach (var team in teams) ReturnTeam(team);
                    Red = Blue = White = Black = null;
                    if (Kernel.CaptureTheFlag == this) Kernel.CaptureTheFlag = null;
                }
                return true;
            }
        }
    }
}
