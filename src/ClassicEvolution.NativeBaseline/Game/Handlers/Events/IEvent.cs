using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Util;
using Albetros.Core.Enum;

namespace Albetros.Game.Handlers.Events
{
    public interface IEvent
    {
         GenericActionList<DelayedActionType> DelayedActions { get; set; }
         List<Player> AllUsers { get;  }
         void StartEvent();
         void EndEvent(ITeam winner);
         void Destroy();
         bool WinConditions(ITeam team);
    }

    // Freeze War and Infection share a single terminal transition with GM cancellation.
    public abstract class EliminationMatch : IEvent
    {
        private readonly object settlement = new object();
        private readonly HashSet<uint> eliminated = new HashSet<uint>();
        private bool ended;
        public GenericActionList<DelayedActionType> DelayedActions { get; set; }
        public abstract List<Player> AllUsers { get; }
        protected abstract ITeam[] Teams { get; }
        protected abstract void StartRound();
        protected abstract void ApplyHit(Player attacker, Player target);
        protected abstract bool Eliminated(ITeam team);
        protected abstract string EventName { get; }
        protected virtual int Participation { get { return 0; } }

        public void StartEvent()
        {
            lock (settlement)
                if (!ended) StartRound();
        }

        internal void Hit(Player attacker, Player target)
        {
            lock (settlement)
            {
                if (ended || attacker.Event != this || target.Event != this ||
                    attacker.EventTeam == null || target.EventTeam == null) return;
                ApplyHit(attacker, target);
                WinConditions(target.EventTeam);
            }
        }

        internal void Leave(Player player)
        {
            lock (settlement)
            {
                if (ended || player.Event != this || player.EventTeam == null) return;
                var team = player.EventTeam;
                if (team.Members.Remove(player)) WinConditions(team);
            }
        }

        public bool WinConditions(ITeam team)
        {
            lock (settlement)
            {
                if (ended) return false;
                foreach (var side in Teams)
                {
                    if (side == null || !Eliminated(side)) continue;
                    // Frozen teams return immediately, but a later stop must pay nobody.
                    if (Participation != 0) eliminated.UnionWith(side.Members.Select(p => p.UID));
                    side.Destroy();
                }
                var remaining = Teams.Where(t => t != null).ToArray();
                if (remaining.Length > 1) return false;
                EndEvent(remaining.FirstOrDefault());
                return remaining.Length == 1;
            }
        }

        internal int AwardOnce(HashSet<uint> paid, uint uid, bool winner)
        {
            return paid.Add(uid) ? Participation + (winner ? 300 : 0) : 0;
        }

        internal const int FreezeParticipation = 300;
        private static void RecordParticipation(uint uid, int amount)
        {
            Player role;
            if (Kernel.Clients.TryGetValue(uid, out role) && !role.UsesNative5987Game)
            {
                role.AwardMatchExperience(amount);
                return;
            }
            // Commit before looking up the session again. Login and settlement can race.
            long line = 0;
            if (amount != FreezeParticipation || !Database.WriteLine(uid, "", Database.FreezeCredit, ref line))
                throw new InvalidOperationException("Freeze participation write failed");
            if (Kernel.Clients.TryGetValue(uid, out role)) ClaimParticipation(role);
        }

        internal static void ClaimParticipation(Player role)
        {
            // Read under the same persistence gate as the XP change. A failed snapshot
            // retains its delete callback and prevents another claim until saved.
            long line = 0;
            while (role.SaveTogether(() =>
            {
                line = Database.NextFreezeCredit(role.UID);
                return line > 0 && (role.Level >= 140 || role.GainExpBall(FreezeParticipation, true));
            }, c => Database.ConsumeFreezeCredit(c, role.UID, line)))
                if (role.SavePending) break;
        }

        public void EndEvent(ITeam winner) { Finish(winner, true); }
        public void Destroy() { Finish(null, false); }

        private void Finish(ITeam winner, bool announce)
        {
            lock (settlement)
            {
                if (ended) return;
                var teams = Teams.Where(t => t != null).ToArray();
                if (winner != null && (teams.Length != 1 || teams[0] != winner || winner.Members.Count == 0)) return;
                ended = true;
                try
                {
                    if (winner != null)
                    {
                        var paid = new HashSet<uint>();
                        foreach (var role in winner.Members.ToArray())
                        {
                            if (!Kernel.AutomaticEventSettlementQualified(role, this, winner)) continue;
                            int amount = AwardOnce(paid, role.UID, true);
                            if (amount > 0) Player.CleanupStep("winner_save", () => role.AwardMatchExperience(amount));
                        }
                        foreach (var uid in eliminated)
                        {
                            int amount = AwardOnce(paid, uid, false);
                            uint recipient = uid;
                            if (amount > 0) Player.CleanupStep("participation_save", () => RecordParticipation(recipient, amount));
                        }
                    }
                    if (announce)
                        Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, winner == null
                            ? "The " + EventName + " event has ended with no winner!"
                            : winner + " team won the " + EventName + " event! Congrats!"));
                }
                finally
                {
                    eliminated.Clear();
                    if (DelayedActions != null)
                        Player.CleanupStep("event_timer", () => DelayedActions.RemoveAction(DelayedActionType.ArenaMatchTimeout));
                    DelayedActions = null;
                    foreach (var side in teams) Player.CleanupStep("event_team", side.Destroy);
                }
            }
        }
    }
}
