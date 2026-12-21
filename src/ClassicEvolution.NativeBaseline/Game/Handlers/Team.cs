using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Game.Packet;
using Albetros.Core.Enum;

namespace Albetros.Game
{

    public class TeamClass
    {
        public Player Leader;//Team Leader
        public List<Player> Members = new List<Player>();

        public void ProcessTeamPacket(Player user,TeamAction packet)
        {
            try
            {
                switch (packet.Subtype)
                {
                    case TeamActionID.Create:
                        {
                            if (packet.Target == Leader.UID)
                            {
                                Leader.AddEffect1(Effect1.TeamLeader, 0, false);
                                packet.Subtype = TeamActionID.Leader;
                                Leader.Send(packet); 
                                packet.Subtype = TeamActionID.Create;
                                Leader.Send(packet);
                            }
                            break;
                        }
                    case TeamActionID.Dismiss:
                        {
                            foreach (Player member in Members)
                            {
                                member.Send(packet);
                                member.Team = null;
                            }
                            Leader.RemoveFlag1(Effect1.TeamLeader);
                            Leader.Send(packet);
                            Leader.Team = null;
                            Leader = null;
                            Members = null;
                        }
                        break;
                    case TeamActionID.LeaveTeam:
                        {
                            packet.Target = user.UID;
                            foreach (Player member in Members)
                                member.Send(packet);
                            Leader.Send(packet);
                            Members.Remove(user);
                            user.Team = null;
                            break;
                        }
                    case TeamActionID.Kick:
                        {
                            Player tokick = null;
                            foreach (Player z in Members)
                                if (z.UID == packet.Target)
                                { tokick = user; break; }
                            if (tokick == null)
                                return;
                            foreach (Player member in Members)
                                member.Send(packet);
                            Leader.Send(packet);
                            Members.Remove(tokick);
                            tokick.Team = null;
                            break;
                        }
                    case TeamActionID.RequestJoin:
                        {
                            Player target = Kernel.Clients[packet.Target];
                            if (target.Team != null && target.Team.Members.Count <5)//target has a team
                            {
                                packet.Target = user.UID;
                                target.Team.Leader.Send(packet);//send the target's LEADER the request packet
                            }                            
                            break;
                        }
                    case TeamActionID.RequestInvite:
                        {
                            Player target = Kernel.Clients[packet.Target];
                            if (target.Team == null)//not in a team
                            {
                                packet.Target = user.UID;
                                target.Send(packet);//send the target an invite to this team
                            }
                            break;
                        }
                    case TeamActionID.AcceptInvite:
                        {
                            //I accept invite to Target's team
                            Player target = Kernel.Clients[packet.Target];
                            if (target == Leader)
                            {
                                if (Members.Count < 5)
                                {
                                    //add us to team
                                    Members.Add(user);
                                    Leader.Send(TeamMember.Create(user));
                                    user.Send(TeamMember.Create(Leader));
                                    foreach (Player member1 in Members)
                                    {
                                        foreach (Player member2 in Members)
                                        {
                                            member1.Send(TeamMember.Create(member2));
                                        }
                                    }
                                }
                            }
                            break;
                        }
                    case TeamActionID.AcceptJoin:
                        {
                            //I (leader) accept target to my team
                            Player target = Kernel.Clients[packet.Target];
                            if (target.Team == null && Members.Count < 5)//no team
                            {                             
                                target.Team = this;
                                Members.Add(target);

                                Leader.Send(TeamMember.Create(target));
                                target.Send(TeamMember.Create(Leader));
                                foreach (Player member1 in Members)
                                {
                                    foreach (Player member2 in Members)
                                    {
                                        member1.Send(TeamMember.Create(member2));
                                    }
                                }
                            } 
                            break;
                        }
                    default:
                        Kernel.WriteLine(user.Name + " sending unknown team subtype: " + packet.Subtype);
                        break;
                }

            }
            catch (Exception P) { Console.WriteLine(P); }
        }
    }

}

