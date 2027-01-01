using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;
using Albetros.Core;

namespace Albetros.Game.Handlers.Events.Infection
{
    public class Handler : EliminationMatch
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
        protected override ITeam[] Teams { get { return new ITeam[] { Red, Blue, White, Black }; } }
        protected override string EventName { get { return "infection"; } }
        protected override bool Eliminated(ITeam team)
        {
            team.Members.RemoveAll(p => !p.Client.Connected);
            return team.Members.Count == 0;
        }
        protected override void ApplyHit(Player attacker, Player target)
        {
            if (attacker.EventTeam == target.EventTeam) return;
            if (target.EventTeam.Members.Remove(target))
                ((Team)attacker.EventTeam).MemberChange(target);
        }
        public override List<Player> AllUsers
        {
            get
            {
                List<Player> all = new List<Player>();

             try{   if (Red != null)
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
        protected override void StartRound()
        {
            try
            {
                Kernel.EventInProgress = false;
                Map = Kernel.EventMaps[Kernel.RandomNext(0, Kernel.EventMaps.Count - 1)];
                bool fourTeams = false;
                var query = Kernel.Clients.Values.Where(I => I.MapID == 1616 && !I.NativeVisitor).OrderByDescending(I => I.ProfessionSort).ThenBy(I => I.BattlePower);
                if (query.Count() < 2)
                {
                    Albetros.Game.Handler.ReturnWaitingPlayers();
                    Kernel.SendToServer(new Packet.TalkPacket(Core.Enum.ChatType.Center, "Infection cannot start with less than 2 players")); Destroy(); return;
                }
                List<Player> Players = new List<Player>();
                foreach (Player role in query)
                    if (!Players.Contains(role))
                        Players.Add(role);
                if (Players.Count > 16)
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
            }
            catch (Exception P) { Console.WriteLine(P); }
        }
        public void TriggerWaitingPeriod()
        {try{
            Kernel.EventInProgress = true;
            foreach (Player role in Kernel.Clients.Values)
            {
                role.LastNPC = 8589;
                role.Send(Packet.NpcReply.Create(1, DialogAction.Popup, "Infection match is starting. Do you wish to join?"));
            }
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "Infection match will start in one minute! Enter the waiting map to join!"));
            WaitingPeriod = true;
                DelayedActions.AddAction(DelayedActionType.CTFStart,
                    Albetros.Game.Handler.MatchTimer(StartEvent, () => WaitingPeriod = false), 60000);
            }
            catch (Exception P) { Console.WriteLine(P); }
        }
        public bool WaitingPeriod = false;
    }
}
