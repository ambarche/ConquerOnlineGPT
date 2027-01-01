using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Game.Packet;
using Albetros.Core.Enum;

namespace Albetros.Game
{
    // The team of the original with its messages (1023 and 1026) and its size, a leader and up to five others. Put right here: who accepts an invitation
    // knows his team, a kick takes the member and not the leader, only the leader can kick or dismiss, nobody joins without having been asked or
    // having asked, everybody is told who leads, and a player who leaves the game leaves the team too.
    public class TeamClass
    {
        public Player Leader;
        // Without the leader. A new list for every change, because fights on other threads read it meanwhile.
        public List<Player> Members = new List<Player>();
        internal const int MostMembers = 5;

        private static readonly object gate = new object();
        private DateTime vipUntil;
        private int vipDestination;
        private readonly HashSet<Player> vipGuests = new HashSet<Player>();

        // Mode 1 asks the team, 3 is the yes of a guest. Null when the player has arrived, otherwise the reason; the same for move.
        internal string VipTravel(Player player, int mode, int point, DateTime[] ready, Func<int, string> move)
        {
            lock (gate)
            {
                if (player.Team != this || !All.Contains(player)) return "You are not in a team.";
                string refusal;
                if (mode == 3)
                {
                    if (DateTime.UtcNow >= vipUntil || point != vipDestination || !vipGuests.Contains(player))
                        return "This invitation of your team is over.";
                    refusal = move(point);
                    if (refusal == null) vipGuests.Remove(player);
                    return refusal;
                }
                int timer = point <= 5 ? 2 : 3;
                string service = PacketHandler.VipTravelName(true, point);
                refusal = PacketHandler.VipLevelRefusal(service, PacketHandler.VipTravelLevel(true, point), player.VipLevel) ??
                    PacketHandler.VipWait(service, ready[timer] - DateTime.UtcNow) ??
                    PacketHandler.VipWait("The next teleport of your team", vipUntil - DateTime.UtcNow) ?? move(point);
                if (refusal != null) return refusal;
                ready[timer] = DateTime.UtcNow.AddSeconds(300);
                vipDestination = point;
                vipUntil = DateTime.UtcNow.AddSeconds(30);
                vipGuests.Clear();
                foreach (var guest in All.Where(p => p != player && p.UsesNative5987Game))
                {
                    vipGuests.Add(guest);
                    guest.Send(PacketHandler.VipQuestion(point, player.Name));
                }
                return null;
            }
        }
        private bool closed, autoInvite;
        // 5987 file 4B6476 calls 775DFB (2045 mode 0, byte 8). 776000 displays
        // StrRes 11140. Reject is local (4B64FE sets the byte tested at 793B1A).
        internal static void AutoInvite(Player user, byte[] packet)
        {
            if (packet.Length != 28 || BitConverter.ToUInt16(packet, 0) != 20 ||
                BitConverter.ToUInt16(packet, 4) != 0 || packet[8] > 1) return;
            lock (gate)
            {
                var team = user.Team;
                if (team == null || team.Leader != user || team.autoInvite == (packet[8] != 0)) return;
                team.autoInvite = packet[8] != 0;
                foreach (var one in team.All.Where(p => p.UsesNative5987Game))
                {
                    var notice = new byte[28];
                    Buffer.BlockCopy(packet, 0, notice, 0, 4);
                    notice[8] = packet[8];
                    one.Send(notice);
                }
            }
        }

        // A question about one team, good for a minute, for one answer and only while both players and the team are there. Under gate.
        private sealed class Question { internal TeamActionID What; internal uint From, To; internal TeamClass Team; internal DateTime At; }
        private static readonly List<Question> asked = new List<Question>();
        private static readonly List<Question> declined = new List<Question>();
        internal static bool Ask(TeamActionID what, uint from, uint to, TeamClass team)
        {
            var now = DateTime.UtcNow;
            asked.RemoveAll(q => Math.Abs((now - q.At).TotalSeconds) >= 60);
            declined.RemoveAll(q => Math.Abs((now - q.At).TotalSeconds) >= 60);
            if (team.closed) return false;
            if (what == TeamActionID.RequestInvite)
            {
                // One pending captain UID in 5987. Its 30s retry must not replace the question or extend it.
                if (asked.Any(q => q.What == what && q.To == to) ||
                    declined.Any(q => q.From == from && q.To == to)) return false;
            }
            else asked.RemoveAll(q => q.What == what && q.From == from && q.To == to);
            asked.Add(new Question { What = what, From = from, To = to, Team = team, At = now });
            return true;
        }
        internal static void Decline(uint from, uint to, TeamClass team)
        {
            if (Took(TeamActionID.RequestInvite, from, to, team))
                declined.Add(new Question { From = from, To = to, At = DateTime.UtcNow });
        }
        internal static bool Took(TeamActionID what, uint from, uint to, TeamClass team)
        {
            return asked.RemoveAll(q => q.What == what && q.From == from && q.To == to && q.Team == team && Math.Abs((DateTime.UtcNow - q.At).TotalSeconds) < 60) > 0;
        }
        internal static void Forget(uint player)
        {
            asked.RemoveAll(q => q.From == player || q.To == player);
            declined.RemoveAll(q => q.From == player || q.To == player);
        }

        internal Player[] All { get { return new[] { Leader }.Concat(Members).Where(p => p != null).Distinct().ToArray(); } }
        private void Tell(TeamActionID what, uint uid) { foreach (var one in All) one.Send(new TeamAction { Subtype = what, Target = uid }); }

        internal static void Handle(Player user, TeamAction packet)
        {
            Player target;
            if (!user.FinishedLogin || packet.Target == 0 || !Kernel.Clients.TryGetValue(packet.Target, out target) || target == null) return;
            lock (gate)
            {
                var team = user.Team;
                switch (packet.Subtype)
                {
                    case TeamActionID.Create:
                        if (target != user || team != null) return;
                        user.Team = new TeamClass { Leader = user }; Forget(user.UID);
                        user.AddEffect1(Effect1.TeamLeader, 0, false);
                        user.Send(new TeamAction { Subtype = TeamActionID.Leader, Target = user.UID });
                        user.Send(new TeamAction { Subtype = TeamActionID.Create, Target = user.UID });
                        break;
                    case TeamActionID.Dismiss: if (team != null && team.Leader == user) team.End(); break;
                    case TeamActionID.LeaveTeam: Leave(user); break;
                    case TeamActionID.Kick:
                        if (team != null && team.Leader == user && team.Members.Contains(target)) team.Out(target, TeamActionID.Kick);
                        break;
                    case (TeamActionID)8: // 5987 StrRes 100112/100113 and Canyon MsgTeam Forbid/RemoveForbid
                    case (TeamActionID)9:
                        if (team == null || team.Leader != user || target != user) return;
                        team.closed = packet.Subtype == (TeamActionID)8;
                        if (team.closed) asked.RemoveAll(q => q.Team == team);
                        team.Tell(packet.Subtype, user.UID);
                        break;
                    case (TeamActionID)14: // No on dialog 0xDF3 (793BCB, 5D6840..5D68D5), pending UID +15A4
                        if (target.Team != null && target.Team.Leader == target)
                            Decline(target.UID, user.UID, target.Team);
                        break;
                    case TeamActionID.RequestJoin: // to the leader, whoever of the team was clicked
                        if (team != null || target.Team == null || target == user) return;
                        if (target.Team.closed) { user.SendSystemMsg("The team is closed."); return; }
                        if (target.Team.Members.Count >= MostMembers) { user.SendSystemMsg("The team is full."); return; }
                        Ask(TeamActionID.RequestJoin, user.UID, target.Team.Leader.UID, target.Team);
                        target.Team.Leader.Send(new TeamAction { Subtype = TeamActionID.RequestJoin, Target = user.UID });
                        break;
                    case TeamActionID.AcceptJoin:
                        if (team == null || team.Leader != user || !Took(TeamActionID.RequestJoin, target.UID, user.UID, team)) return;
                        team.In(target);
                        break;
                    case TeamActionID.RequestInvite:
                        if (team == null || team.Leader != user || target == user) return;
                        if (target.Team != null) { user.SendSystemMsg(target.Name + " already belongs to a team."); return; }
                        if (team.Members.Count >= MostMembers) { user.SendSystemMsg("The team is full."); return; }
                        if (!target.FinishedLogin || !Ask(TeamActionID.RequestInvite, user.UID, target.UID, team)) return;
                        target.Send(new TeamAction { Subtype = TeamActionID.RequestInvite, Target = user.UID });
                        break;
                    case TeamActionID.AcceptInvite: // the target is the leader who asked
                        if (target.Team == null || target.Team.Leader != target || !Took(TeamActionID.RequestInvite, target.UID, user.UID, target.Team)) return;
                        target.Team.In(user);
                        break;
                }
            }
        }

        // Out of the game: also what he asked and what he was asked is over.
        internal static void Gone(Player user) { lock (gate) { Leave(user); Forget(user.UID); } }

        // The leader takes the team with him, as in the original.
        private static void Leave(Player user)
        {
            var team = user.Team; if (team == null) return;
            if (team.Leader == user) team.End(); else team.Out(user, TeamActionID.LeaveTeam);
        }

        private void In(Player user)
        {
            if (user.Team != null || Members.Count >= MostMembers) return;
            Members = Members.Concat(new[] { user }).ToList(); user.Team = this;
            Forget(user.UID); // whoever is in a team has no open question to another one
            user.Send(new TeamAction { Subtype = TeamActionID.Leader, Target = Leader.UID });
            foreach (var one in All)
            {
                if (one != user) one.Send(TeamMember.Create(user));
                user.Send(TeamMember.Create(one));
            }
        }
        private void Out(Player user, TeamActionID how)
        {
            Tell(how, user.UID);
            vipGuests.Remove(user);
            Members = Members.Where(p => p != user).ToList(); user.Team = null;
        }
        private void End()
        {
            Tell(TeamActionID.Dismiss, Leader.UID);
            Leader.RemoveFlag1(Effect1.TeamLeader); asked.RemoveAll(q => q.Team == this);
            foreach (var one in All) one.Team = null;
        }
    }
}
