using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;
using Albetros.Core;

namespace Albetros.Game.Handlers.Events.TDM
{
    class Handler : IEvent
    {
        public Handler()
        {
            DelayedActions = new GenericActionList<DelayedActionType>();
        }
        public Team Red;
        public Team Blue;
        public Team White;
        public Team Black;
        public EventLocation Map;
        public GenericActionList<DelayedActionType> DelayedActions { get; set; }
        //Number of Kills Required
        public int ScoreLimit;
        public bool WinConditions(ITeam team)
        {
            lock (settlement)
                return !ended && CheckScores();
        }
        private bool CheckScores()
        {
            Player.CleanupStep("tdm_scores", sendScores);
            if (Red != null && Red.Score >= ScoreLimit)
            {
                Red.Win();
                return true;
            }
            else if (Blue != null && Blue.Score >= ScoreLimit)
            {
                Blue.Win();
                return true;
            }
            else if (White != null && White.Score >= ScoreLimit)
            {
                White.Win();
                return true;
            }
            else if (Black != null && Black.Score >= ScoreLimit)
            {
                Black.Win();
                return true;
            }
            return false;
        }
        public List<Player> AllUsers
        {
            get
            {
                List<Player> all = new List<Player>();

                try
                {
                    if (Red != null)
                        foreach (Player p in Red.Members)
                            all.Add(p);
                    if (Blue != null)
                        foreach (Player p in Blue.Members)
                            all.Add(p);
                    if (White != null)
                        foreach (Player p in White.Members)
                            all.Add(p);
                    if (Black != null)
                        foreach (Player p in Black.Members)
                            all.Add(p);
                }
                catch (Exception P) { Console.WriteLine(P); }
                return all;
            }
        }
        public void StartEvent()
        {
            try
            {
                ScoreLimit = 15;
                Kernel.EventInProgress = false;
                Map = Kernel.EventMaps[Kernel.RandomNext(0, Kernel.EventMaps.Count - 1)];
                bool fourTeams = false;
                var query = Kernel.Clients.Values.Where(I => I.MapID == 1616 && !I.NativeVisitor).OrderByDescending(I => I.ProfessionSort).ThenBy(I => I.BattlePower);
                if (query.Count() < 2)
                {
                    Albetros.Game.Handler.ReturnWaitingPlayers();
                    Kernel.SendToServer(new Packet.TalkPacket(Core.Enum.ChatType.Center, "TDM cannot start with less than 2 players")); Destroy(); return;
                }
                List<Player> Players = new List<Player>();
                foreach (Player role in query)
                    if (!Players.Contains(role))
                        Players.Add(role);
                //Remove comments if you want smaller tdms to scale to only 2 teams.
                if (Players.Count > 4)
                    fourTeams = true;
                Red = new Team(TeamType.Red, this, Map.RedSpawn);
                Blue = new Team(TeamType.Blue, this, Map.BlueSpawn);
                if (fourTeams)
                {
                    White = new Team(TeamType.White, this, Map.WhiteSpawn);
                    Black = new Team(TeamType.Black, this, Map.BlackSpawn);
                }
                int loop = 1;
                if (Calculations.Damage.PercentSuccess(50))
                    loop = 2;
                if (fourTeams)
                    loop = Kernel.RandomNext(1, 4);
                while (Players.Count > 0)
                {
                    if (loop == 1)
                    {
                        Red.AddPlayer(Players[0]);
                        Players.RemoveAt(0);
                        loop = 2;
                    }
                    else if (loop == 2)
                    {
                        Blue.AddPlayer(Players[0]);
                        Players.RemoveAt(0);
                        loop = 2;
                        if (fourTeams)
                            loop = 3;
                        else
                            loop = 1;
                    }
                    else if (loop == 3)
                    {
                        if (!fourTeams)
                        { loop = 1; continue; }
                        Black.AddPlayer(Players[0]);
                        Players.RemoveAt(0);
                        if (fourTeams)
                            loop = 4;
                    }
                    else if (loop == 4)
                    {
                        if (!fourTeams)
                        { loop = 1; continue; }
                        White.AddPlayer(Players[0]);
                        Players.RemoveAt(0);
                        loop = 1;
                    }
                }

                foreach (Player p in AllUsers)
                    p.AddEffect1(Effect1.HUGEDazed, 10000);
                DelayedActions.AddAction(DelayedActionType.ArenaMatchTimeout, Timeout, 900000);
                sendScores();
            }
            catch (Exception P) { Console.WriteLine(P); }
        }
        public void Timeout()
        {
            lock (settlement) FinishOnTimeout();
        }
        private void FinishOnTimeout()
        {
            if (ended || Red == null)
                return;
            EndEvent(TimeoutLeader());
        }
        internal Team TimeoutLeader()
        {
            // Keep Albetros team order on ties, comparing each score to the leader so far.
            Team top = Red;
            if (Blue != null && Blue.Score > top.Score) top = Blue;
            if (White != null && White.Score > top.Score) top = White;
            if (Black != null && Black.Score > top.Score) top = Black;
            return top;
        }
        public void TriggerWaitingPeriod()
        {
            try
            {
                Kernel.EventInProgress = true;
                foreach (Player role in Kernel.Clients.Values)
                {
                    role.LastNPC = 8589;
                    role.Send(Packet.NpcReply.Create(1, DialogAction.Popup, "Team Deathmatch match is starting. Do you wish to join?"));
                }
                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "Team Deathmatch match will start in one minute! Enter the waiting map to join!"));
                WaitingPeriod = true;
                DelayedActions.AddAction(DelayedActionType.CTFStart,
                    Albetros.Game.Handler.MatchTimer(StartEvent, () => WaitingPeriod = false), 60000);
            }
            catch (Exception P) { Console.WriteLine(P); }
        }
        public bool WaitingPeriod = false;
        private readonly object settlement = new object();
        private bool ended;
        internal static int AwardOnce(HashSet<uint> paid, uint uid)
        {
            return paid.Add(uid) ? 300 : 0;
        }

        // Resolve a winning score before dropping the departing member, before final_save.
        internal void Leave(Player player)
        {
            lock (settlement)
            {
                var team = player.EventTeam;
                if (ended || player.Event != this || team == null) return;
                try { WinConditions(team); }
                finally
                {
                    if (!ended) team.Members.RemoveAll(p => p == player);
                }
            }
        }

        public void EndEvent(ITeam winner)
        {
            lock (settlement)
            {
                if (ended) return;
                ended = true;
                Finish(winner);
            }
        }

        private void Finish(ITeam winner)
        {
            try
            {
                var winners = winner == null ? new Player[0] : winner.Members.ToArray();
                Player.CleanupStep("tdm_board", board.Clear);

                var paid = new HashSet<uint>();
                foreach (Player p in winners)
                {
                    if (!Kernel.AutomaticEventSettlementQualified(p, this, winner)) continue;
                    int amount = AwardOnce(paid, p.UID);
                    if (amount != 0)
                        Player.CleanupStep("tdm_reward_save", () => p.AwardMatchExperience(amount));
                }
                //Grats
                if (winner != null)
                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, winner.ToString() + " team has emerged the winners in the Team Deathmatch! Congrats!"));
                else
                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "The Team Deathmatch has ended with no winner!"));
                //Destroy handler and teams
                Destroy();
            }
            catch (Exception P) { Console.WriteLine(P); }
        }
        public void Destroy()
        {
            board.Clear();
            try
            {
                DelayedActions.RemoveAction(DelayedActionType.ArenaMatchTimeout);
                DelayedActions = null;
                if (Red != null)
                    Red.Destroy();
                if (Blue != null)
                    Blue.Destroy();
                if (White != null)
                    White.Destroy();
                if (Black != null)
                    Black.Destroy();
            }
            catch (Exception P) { Console.WriteLine(P); }
        }
        public void SendToAll(byte[] data)
        {
            foreach (Player p in AllUsers)
                p.Send(data);
        }
        private readonly EventScores board = new EventScores();
        void sendScores()
        {
            if (Red == null)
                return;
            var rows = new List<string>();
            rows.Add("~~Team Deathmatch~~");
            rows.Add("First team to " + ScoreLimit + " kills wins!");
            if(Red != null)
                rows.Add("Red Score: " + Red.Score);
            if(Blue != null)
                rows.Add("Blue Score: " + Blue.Score);
            if(White != null)
                rows.Add("White Score: " + White.Score);
            if(Black != null)
                rows.Add("Black Score: " + Black.Score);
            board.Show(AllUsers, rows);
        }
    }
}
