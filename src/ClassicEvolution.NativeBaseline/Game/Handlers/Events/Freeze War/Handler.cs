using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;
using Albetros.Core;

namespace Albetros.Game.Handlers.Events.Freeze_War
{
    public class Handler: IEvent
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
        public bool WinConditions(ITeam team)
        {
            //This is the team that is being HURT. We want to check if they are all frozen. if so we destroy their team.            
            //If only 1 team is remaining not nulled out then that team must be the winner!
            if (Red != null)
            {
                if (Red.AllFrozen())
                    Red.Destroy();
            }
             if (Blue != null)
            {
                if (Blue.AllFrozen())
                    Blue.Destroy();
            }
             if (White != null)
            {
                if (White.AllFrozen())
                    White.Destroy();
            }
             if (Black != null)
            {
                if (Black.AllFrozen())
                    Black.Destroy();
            }

            var teamcount = 0;
            if (Red != null)
                teamcount++;
            if (Blue != null)
                teamcount++;
            if (White != null)
                teamcount++;
            if (Black != null)
                teamcount++;

            if (teamcount == 1)//winner found!
            {
                if (Red != null)
                    Red.Win();
                 if (Blue != null)
                    Blue.Win();
                 if (White != null)
                    White.Win();
                 if (Black != null)
                    Black.Win();
                return true;
            }
            else return false;
        }
        public List<Player> AllUsers
        {
            get
            {
                List<Player> all = new List<Player>();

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
                return all;
            }
        }      
        public void StartEvent()
        {try{
            Kernel.EventInProgress = false;
            Map = Kernel.EventMaps[Kernel.RandomNext(0, Kernel.EventMaps.Count - 1)];
            bool fourTeams = false;
            var query = Kernel.Clients.Values.Where(I => I.MapID == 1616).OrderByDescending(I => I.ProfessionSort).ThenBy(I => I.BattlePower);  
            if (query.Count() < 2)
            {
                Albetros.Game.Handler.ReturnWaitingPlayers();
                Kernel.SendToServer(new Packet.TalkPacket(Core.Enum.ChatType.Center, "Freeze War cannot start with less than 2 players")); Destroy(); return;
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
        {
            try{Kernel.EventInProgress = true;
            foreach (Player role in Kernel.Clients.Values)
            {
                role.LastNPC = 8589;
                role.Send(Packet.NpcReply.Create(1, DialogAction.Popup, "Freeze war is starting. Do you wish to join?"));
            }
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "Freeze war will start in one minute! Enter the waiting map to join!"));
            WaitingPeriod = true;
            DelayedActions.AddAction(DelayedActionType.CTFStart,
                Albetros.Game.Handler.MatchTimer(StartEvent, () => WaitingPeriod = false), 60000);

            }
            catch (Exception P) { Console.WriteLine(P); }
        }
        public bool WaitingPeriod = false;
        public void EndEvent(ITeam winner)
        {
            try{
            if (Kernel.AutomaticEventSettlementQualified)
            {
                //award
                if(winner != null)
                    foreach (Player p in winner.Members)
                    {
                        p.GainExpBall(300, true);//EXTRA half exp ball. Messy but works.
                    }
            }
            else
            {
                Console.WriteLine("FREEZE_WIN_REWARD_WITHHELD_UNQUALIFIED");
            }
            //Grats
            if(winner != null)
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, winner.ToString() + " team have emerged the winners in the freeze event! Congrats!"));
            else
                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center,  "The freeze event has ended with no winner!"));
        }
        catch (Exception P) { Console.WriteLine(P); }

        //Destroy handler and teams
        Destroy();
        }
        public void Destroy()
        {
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
    }
}
