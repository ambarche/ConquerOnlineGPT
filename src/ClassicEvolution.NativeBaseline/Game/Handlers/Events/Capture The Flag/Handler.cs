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
        public bool WaitingPeriod = false;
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
            DelayedActions.AddAction(DelayedActionType.CTFStart, Start, 60000);
        }
        public void Destroy()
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
            End();
        }
        public void Start()
        {
            Kernel.EventInProgress = false;
            bool fourPerson = false;
            ScoreLimit = 5;
            var query = Kernel.Clients.Values.Where(I => I.MapID == 1616).OrderByDescending(I => I.BattlePower/10).ThenBy(I => I.ProfessionSort);   
            if(Kernel.RandomNext(101) > 50)
               query = Kernel.Clients.Values.Where(I => I.MapID == 1616).OrderBy(I => I.BattlePower / 10).ThenBy(I => I.ProfessionSort);  
            if (query.Count() < 4)
            { Kernel.SendToServer(new Packet.TalkPacket(Core.Enum.ChatType.Center, "Capture the flag cannot start with less than 4 players")); return; }           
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
                role.SetDisguiseGarment(181625);
                role.ChangeMap(64, 64, 2060);
            }
            foreach (Player role in Blue.Members)
            {
                role.AddEffect1(Core.Enum.Effect1.IceBlock, 10000);
                role.SetDisguiseGarment(181825);
                role.ChangeMap(194, 197, 2060);
            }
            if (fourPerson)
            {
                foreach (Player role in Black.Members)
                {
                    role.AddEffect1(Core.Enum.Effect1.IceBlock, 10000);
                    role.SetDisguiseGarment(181625);
                    role.ChangeMap(182, 92, 2060);
                }
                foreach (Player role in White.Members)
                {
                    role.AddEffect1(Core.Enum.Effect1.IceBlock, 10000);
                    role.SetDisguiseGarment(181825);
                    role.ChangeMap(89, 181, 2060);
                }
            }
            WaitingPeriod = false;
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "Capture the flag has started! Those who did not join must wait till next time!"));
        }
        public void End()
        {
            try
            {
                if (Red != null)
                {
                    foreach (var role in Red.Members)
                    {
                        role.RemoveFlag1(Effect1.BlueName);
                        role.RemoveFlag2(Effect2.CaryingFlag);
                        role.SetDisguiseGarment(0);
                        role.ChangeMap(role.PreviousX, role.PreviousY, role.PreviousMapUSEINTOURNIES);
                        if(role.Alive)
                        role.Health = role.MaxHealth;
                    }
                }

                if (Blue != null)
                {
                    foreach (var role in Blue.Members)
                    {
                        role.RemoveFlag1(Effect1.BlueName);
                        role.RemoveFlag2(Effect2.CaryingFlag);
                        if (role.Alive)
                            role.Health = role.MaxHealth;
                        role.SetDisguiseGarment(0);
                        role.ChangeMap(role.PreviousX, role.PreviousY, role.PreviousMapUSEINTOURNIES);
                    }
                }

                if (White != null)
                {
                    foreach (var role in White.Members)
                    {
                        role.RemoveFlag1(Effect1.BlueName);
                        role.RemoveFlag2(Effect2.CaryingFlag);
                        role.SetDisguiseGarment(0);
                        role.ChangeMap(role.PreviousX, role.PreviousY, role.PreviousMapUSEINTOURNIES);
                        if (role.Alive)
                        role.Health = role.MaxHealth;
                    }
                }

                if (Black != null)
                {
                    foreach (var role in Black.Members)
                    {
                        role.RemoveFlag1(Effect1.BlueName);
                        role.RemoveFlag2(Effect2.CaryingFlag);
                        role.SetDisguiseGarment(0);
                        role.ChangeMap(role.PreviousX, role.PreviousY, role.PreviousMapUSEINTOURNIES);
                        if (role.Alive)
                        role.Health = role.MaxHealth;
                    }
                }
            }
            catch { } 
            Red = null;
                Blue = null;
                White = null;
                Black = null;
                Kernel.CaptureTheFlag = null;
           
        }
        public void Win(Team winner)
        {
            try
            {
                if (Kernel.AutomaticEventSettlementQualified)
                {
                    if (Red != null && Red.Members.Count > 0)
                        foreach (Player p in Red.Members)
                            if (Red == winner)
                                p.GainExpBall(600, true);
                            else
                                p.GainExpBall(300, true);
    
                    if (Blue != null && Blue.Members.Count > 0)
                        foreach (Player p in Blue.Members)
                            if (Blue == winner)
                                p.GainExpBall(600, true);
                            else
                                p.GainExpBall(300, true);
    
                    if (White != null && White.Members.Count > 0)
                        foreach (Player p in White.Members)
                            if (White == winner)
                                p.GainExpBall(600,true);
                            else
                                p.GainExpBall(300, true);
    
                    if (Black != null && Black.Members.Count > 0)
                        foreach (Player p in Black.Members)
                            if (Black == winner)
                                p.GainExpBall(600, true);
                            else
                                p.GainExpBall(300, true);
                }
                else
                {
                    Console.WriteLine("CTF_REWARD_WITHHELD_UNQUALIFIED");
                }
                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "The " + winner.TeamName + " team is victorious! CTF has ended"));
                Destroy();
            }
            catch { }
        }
    }
}
