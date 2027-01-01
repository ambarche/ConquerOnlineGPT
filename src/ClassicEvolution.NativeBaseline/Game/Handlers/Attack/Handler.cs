using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;
using Albetros.Core.Util;
using Albetros.Core.Space;
using Albetros.Core;
using Albetros.Game.Managers;

namespace Albetros.Game
{
    // Review-only observational instrumentation. No production activation route.
    internal static class CombatDiagnostic
    {
        internal const int MaxFrames = 32;
        internal const int MaxEvents = 1024;
        private const int StoppedBit = 1 << 30;
        private const int LeaseMask = StoppedBit - 1;
        private const int MaxLeases = 1024;

        internal sealed class TraceEvent
        {
            internal readonly int Correlation;
            internal readonly long Tick;
            internal readonly string Stage, Reason;
            internal readonly long A, B;
            internal TraceEvent(int correlation, long tick, string stage, string reason, long a, long b)
            { Correlation = correlation; Tick = tick; Stage = stage; Reason = reason; A = a; B = b; }
        }
        internal sealed class Run
        {
            internal readonly Player Actor;
            internal readonly long Deadline;
            internal readonly TraceEvent[] Events = new TraceEvent[MaxEvents];
            // One atomic word: closed admission bit + outstanding admission/scope leases.
            internal int State;
            internal int Frames, Written, Dropped, Skipped;
            internal int InFlight { get { return System.Threading.Volatile.Read(ref State) & LeaseMask; } }
            internal Run(Player actor)
            {
                Actor = actor;
                Deadline = System.Diagnostics.Stopwatch.GetTimestamp() +
                    60L * System.Diagnostics.Stopwatch.Frequency;
            }
        }
        internal sealed class Scope
        {
            internal readonly Run Owner;
            internal readonly int Correlation;
            internal readonly Scope Previous;
            internal readonly System.Threading.Thread OwnerThread;
            internal bool Closed, HasHeader;
            internal Scope(Run owner, int correlation, Scope previous)
            {
                Owner = owner; Correlation = correlation; Previous = previous;
                OwnerThread = System.Threading.Thread.CurrentThread;
            }
        }
        private static Run active;
        [ThreadStatic] private static Scope current;

        private static bool IsStopped(Run run)
        { return (System.Threading.Volatile.Read(ref run.State) & StoppedBit) != 0; }

        private static bool IsDrained(Run run)
        { return System.Threading.Volatile.Read(ref run.State) == StoppedBit; }

        // No locks, sleeps or waits in these diagnostic hooks. CAS loops are lock-free, not wait-free.
        private static bool Acquire(Run run)
        {
            for (;;)
            {
                int state = System.Threading.Volatile.Read(ref run.State);
                if ((state & StoppedBit) != 0 || (state & LeaseMask) >= MaxLeases) return false;
                if (System.Threading.Interlocked.CompareExchange(ref run.State, state + 1, state) == state)
                    return true;
            }
        }
        private static void Release(Run run)
        {
            // Exactly one release for each acquired lease. Stop preserves the lease bits.
            if (System.Threading.Interlocked.Decrement(ref run.State) == StoppedBit)
                RetireIfDrained(run);
        }
        private static void RetireIfDrained(Run run)
        {
            if (IsDrained(run)) System.Threading.Interlocked.CompareExchange(ref active, null, run);
        }
        private static int Reserve(ref int counter, int cap)
        {
            for (;;)
            {
                int before = System.Threading.Volatile.Read(ref counter);
                if (before >= cap) return -1;
                if (System.Threading.Interlocked.CompareExchange(ref counter, before + 1, before) == before)
                    return before;
            }
        }
        private static void CountLoss(ref int counter)
        { Reserve(ref counter, Int32.MaxValue); }

        // Deliberately no production call sites. A stopped run remains reserved until drained.
        internal static Run Arm(Player actor)
        {
            if (actor == null || !actor.UsesNative5987Game) return null;
            var previous = System.Threading.Volatile.Read(ref active);
            if (previous != null && !IsDrained(previous)) return null;
            var run = new Run(actor);
            return Object.ReferenceEquals(System.Threading.Interlocked.CompareExchange(ref active, run, previous), previous)
                ? run : null;
        }
        internal static void Stop(Run run)
        {
            if (run == null) return;
            for (;;)
            {
                int state = System.Threading.Volatile.Read(ref run.State);
                if ((state & StoppedBit) != 0 ||
                    System.Threading.Interlocked.CompareExchange(ref run.State, state | StoppedBit, state) == state)
                { RetireIfDrained(run); return; }
            }
        }
        // No new leases or publications can follow a stopped-and-drained state.
        // The control caller may poll; never wait on a game thread.
        internal static TraceEvent[] Snapshot(Run run)
        {
            if (run == null || !IsDrained(run)) return null;
            var result = new List<TraceEvent>();
            int count = System.Threading.Volatile.Read(ref run.Written);
            for (int i = 0; i < count; i++)
            {
                var entry = System.Threading.Volatile.Read(ref run.Events[i]);
                if (entry != null) result.Add(entry);
            }
            return result.ToArray();
        }
        internal static Scope Begin(Player actor, byte[] frame)
        {
            Run run = null;
            bool lease = false;
            try
            {
                if (current != null)
                {
                    var suspended = new Scope(null, 0, current);
                    current = suspended;
                    return suspended;
                }
                run = System.Threading.Volatile.Read(ref active);
                if (run == null || !Object.ReferenceEquals(run.Actor, actor) ||
                    System.Diagnostics.Stopwatch.GetTimestamp() >= run.Deadline || !IsInteract(frame))
                    return null;
                if (!Acquire(run)) return null;
                lease = true;
                long tick = System.Diagnostics.Stopwatch.GetTimestamp();
                if (IsStopped(run) || tick >= run.Deadline) return null;
                int slot = Reserve(ref run.Frames, MaxFrames);
                if (slot < 0) { CountLoss(ref run.Skipped); return null; }
                var scope = new Scope(run, slot + 1, null);
                scope.HasHeader = Publish(run, scope.Correlation, tick, "RX", "header_observed",
                    BitConverter.ToUInt16(frame, 0), frame.Length);
                current = scope;
                lease = false; // ownership transferred to scope
                return scope;
            }
            catch
            {
                if (lease) CountLoss(ref run.Skipped);
                return null;
            }
            finally { if (lease) Release(run); }
        }
        internal static void End(Scope scope)
        {
            // Invalid closure must not mutate either thread's scope or the run counter.
            if (scope == null || !Object.ReferenceEquals(scope.OwnerThread, System.Threading.Thread.CurrentThread) ||
                !Object.ReferenceEquals(current, scope) || scope.Closed) return;
            scope.Closed = true;
            current = scope.Previous;
            if (scope.Owner != null) Release(scope.Owner);
        }
        private static bool IsInteract(byte[] frame)
        {
            // Existing common header only. No Native5987 payload fields decoded.
            return frame != null && frame.Length >= 4 && BitConverter.ToUInt16(frame, 2) == 1022;
        }
        // Caller holds a scope/admission lease. Pre-stop observations may finish publishing
        // while draining, but never after Snapshot becomes available.
        private static bool Publish(Run run, int correlation, long tick, string stage, string reason, long a, long b)
        {
            try
            {
                if (System.Threading.Volatile.Read(ref run.Written) >= MaxEvents)
                { CountLoss(ref run.Dropped); return false; }
                var entry = new TraceEvent(correlation, tick, stage, reason, a, b);
                int slot = Reserve(ref run.Written, MaxEvents);
                if (slot < 0) { CountLoss(ref run.Dropped); return false; }
                System.Threading.Volatile.Write(ref run.Events[slot], entry);
                return true;
            }
            catch { CountLoss(ref run.Dropped); return false; }
        }
        internal static void Mark(string stage, string reason, long a = 0, long b = 0)
        {
            try
            {
                var scope = current;
                if (scope == null || scope.Owner == null || scope.Closed) return;
                var run = scope.Owner;
                long tick = System.Diagnostics.Stopwatch.GetTimestamp();
                if (IsStopped(run) || tick >= run.Deadline) return;
                // If the initial RX event was lost, do not publish an orphan correlation.
                if (!scope.HasHeader) { CountLoss(ref run.Dropped); return; }
                Publish(run, scope.Correlation, tick, stage, reason, a, b);
            }
            catch { } // Telemetry must never change a gameplay outcome.
        }
        internal static void Fault(string stage, Exception error)
        {
            try { if (current != null) Mark(stage, "exception:" + Albetros.Game.Kernel.Failure(error)); }
            catch { }
        }
        internal static void Health(Entity actor, Entity target, string reason, uint damage)
        {
            try
            {
                if (current != null && current.Owner != null && Object.ReferenceEquals(current.Owner.Actor, actor) && target is Monster)
                    Mark("APPLY", reason, target.Health, damage);
            }
            catch { }
        }
        internal static void Wire(Player recipient, byte[] frame, string reason, int sent = -1)
        {
            try
            {
                if (current != null && current.Owner != null && Object.ReferenceEquals(current.Owner.Actor, recipient) && IsInteract(frame))
                    Mark("TX", reason, frame.Length, sent);
            }
            catch { }
        }
    }

    public static class AttackProcessor
    {
        internal static void RestoreMana(Entity user, uint amount)
        {
            user.Mana = (ushort)Math.Min((ulong)user.MaxMana, (ulong)user.Mana + amount);
        }

        internal static uint TrainingExp(uint amount)
        {
            return amount == 0 ? 0u : Math.Max(1u, amount / 10u);
        }

        // Return the unscaled skill/proficiency input. Player applies the training
        // divisor after fixed skill awards (e.g. Phoenix), rates and gems.
        internal static uint StructureExp(uint map, uint uid, uint life, uint damage, out uint levelExp)
        {
            levelExp = 0;
            uint hit = Math.Min(life, damage);
            if (GuildWar.IsObjective(map, uid)) return uid != 6700 || GuildWar.Running ? hit : 0;
            if (uid <= 10000 || (map == 2060 && ((uid >= 10001 && uid <= 10004) ||
                (uid >= 10011 && uid <= 10014)))) return 0;
            levelExp = map == 1039 ? TrainingExp(hit) : hit;
            return hit;
        }

        private static bool WarGate(Entity target)
        {
            return target is SOB && target.Map != null && target.Map.ID == 1038 &&
                (target.UID == 6701 || target.UID == 6702);
        }

        // Gate training is determined only by ApplyHit under RoundLock.
        internal static uint StructureHit(Entity target, uint damage, out uint levelExp)
        {
            return StructureExp(target.Map.ID, target.UID, GuildWar.IsOpenGate(target) ? 0 : target.Health, damage, out levelExp);
        }

        #region Process Packet
        public static void ProcessAttackPacket(Packet.InteractPacket packet, Entity user)
        {
            try
            {
                if (user is Player)
                {
                    if (packet.Action == InteractAction.MagicAttack && RejectSkill(user, packet.MagicType)) return;
                    if (user.ContainsFlag2(Effect2.CaryingFlag))
                    { CombatDiagnostic.Mark("VALIDATE", "carrying_flag"); return; }
                    Player role = user as Player;
                    if (role.NextAttack > DateTime.Now)
                    {
                        CombatDiagnostic.Mark("VALIDATE", "cooldown_queued");
                        role.AttackPacket = packet;
                        return;
                    }    
                    if (role.Event != null)
                    {
                        switch (role.Tournament)
                        {
                            case TournamentType.FreezeTourny:
                            case TournamentType.Infection:
                                if (packet.Action != InteractAction.MagicAttack)//skill only. 
                                    { CombatDiagnostic.Mark("VALIDATE", "tournament_skill_only"); return; }
                                //Only linear
                                if (!Kernel.LineSkills.Contains(packet.MagicType))
                                {
                                    user.Send(new Packet.TalkPacket("Only linear skills such as fb/ss are allowed in this tournament!"));
                                    CombatDiagnostic.Mark("VALIDATE", "tournament_line_skill_required");
                                    return;
                                }
                                break;
                        }
                    }
                    //No attacking before arena match starts
                    if (role.QualifierMatch != null && DateTime.Now < role.QualifierMatch.StartedAt.AddSeconds(11))
                        { CombatDiagnostic.Mark("VALIDATE", "arena_not_started"); return; }
                    if(role.Tournament == TournamentType.SkillTournament)
                        if (packet.MagicType == 1045 || packet.MagicType == 1046 || packet.MagicType == 11005 || packet.MagicType == 11000)
                            { CombatDiagnostic.Mark("VALIDATE", "skill_tournament_restriction"); return; }
                }
                if (user is Player && user.ContainsFlag1(Effect1.LuckyTime) &&
                    (packet.Action != InteractAction.MagicAttack || packet.MagicType != (ushort)LeftToAdd.Bless))
                {
                    var channeler = (Player)user;
                    channeler.RemoveFlag1(Effect1.LuckyTime);
                    channeler.Action = ConquerAction.None;
                    channeler.SendToScreen(new Packet.DataPacket { Id = user.UID, Action = DataAction.ChangeAction, Data1Low = (ushort)channeler.Action }, true);
                }
                // Canyon ends a charge at every new attack or skill (BattleSystem 163, MagicDataProcessing 297).
                using (user is Player ? ((Player)user).ClaimFocus() : null)
                switch (packet.Action)
                {
                    case InteractAction.Attack:
                        CombatDiagnostic.Mark("DECODE", "legacy_melee_branch_unverified");
                        ProcessMeleeAttack(packet, user);
                        break;
                    case InteractAction.MagicAttack:                       
                        CombatDiagnostic.Mark("DECODE", "legacy_magic_branch_out_of_scope");
                        ProcessMagicAttack(packet, user);
                        break;
                    case InteractAction.Shoot:
                        CombatDiagnostic.Mark("DECODE", "legacy_archer_branch_out_of_scope");
                        if (UsesNativeKnife(user as Player))
                        {
                            packet.Action = InteractAction.Attack;
                            ProcessMeleeAttack(packet, user);
                        }
                        else ProcessArcherAttack(packet, user);
                        break;
                }
            }
            catch { CombatDiagnostic.Mark("VALIDATE", "existing_catch"); }
        }
        #endregion        
        #region Process Magic
        // Shuriken Vortex (6010) goes on as 6012 for as long as its flag is on. The original queued that attack and then
        // cancelled it at the end of the same spell on every map but 1039, so the whirl never hit anything.
        internal static bool KeepsWhirl(ushort spellId, bool whirling) { return whirling && (spellId == 6010 || spellId == 6012); }
        // Toxic Fog (6001) and Roar (1040) are in the original spell table, but its server never had code for them.
        // Fog: a tenth of the life at once, then every 3 seconds for a minute Power - 30000 percent of what is left, never the
        // last point (CandyConquer SectorSkills.cs and MonsterThreadController.cs, Canyon StatusSet.TOXIC_FOG).
        internal static uint ToxicLoss(uint life, int percent, int detoxication)
        {
            if (percent <= 0 || detoxication >= 100) return 0;
            ulong loss = (ulong)life * (uint)Math.Min(100, percent) / 100 * (uint)(100 - Math.Max(0, detoxication)) / 100;
            return loss >= life ? 0 : life > 1 ? (uint)Math.Max(1, loss) : 0;
        }
        private sealed class Fog { internal Entity Role; internal int Percent, Left = 20; internal DateTime Next = DateTime.Now.AddSeconds(3); }
        private static readonly Dictionary<Entity, Fog> fogs = new Dictionary<Entity, Fog>();
        // The flag says who is poisoned. A monster that died and came back has lost it, so an old entry is simply replaced.
        private static bool StartToxicFog(Entity role, int percent)
        {
            if (percent <= 0) return false;
            lock (fogs)
            {
                if (role.ContainsFlag1(Effect1.Poisoned)) return false;
                role.AddFlag1(Effect1.Poisoned);
                if (!role.ContainsFlag1(Effect1.Poisoned)) return false;
                fogs[role] = new Fog { Role = role, Percent = percent };
                return true;
            }
        }
        // Only the attack thread calls this, inside its combat boundary.
        internal static void ProcessToxicFogs()
        {
            Fog[] due;
            lock (fogs) due = fogs.Values.Where(f => DateTime.Now >= f.Next).ToArray();
            foreach (var fog in due)
            {
                var role = fog.Role; var player = role as Player;
                lock (fogs)
                {
                    Fog current;
                    if (!fogs.TryGetValue(role, out current) || current != fog) continue;
                    if (!role.Alive || role.Map == null || !role.ContainsFlag1(Effect1.Poisoned) || player != null && !player.Client.Connected)
                    {
                        fogs.Remove(role);
                        role.RemoveFlag1(Effect1.Poisoned);
                        continue;
                    }
                    fog.Next = DateTime.Now.AddSeconds(3);
                }
                uint loss = ToxicLoss(role.Health, fog.Percent, role.Detoxication);
                bool last = --fog.Left <= 0;
                if (loss > 0) role.Health -= loss;
                // 10010 is the message of the original for a poisoned one that loses life.
                var shown = new Packet.UseSpell { AttackerID = role.UID, SpellID = 10010, TargetX = role.X, TargetY = role.Y };
                shown.AddTarget(role.UID, loss);
                if (loss > 0) role.SendToScreen(shown, true);
                if (!last) continue;
                lock (fogs)
                {
                    Fog current; // the last of the 20 times also ends the poison
                    if (fogs.TryGetValue(role, out current) && current == fog) { fogs.Remove(role); role.RemoveFlag1(Effect1.Poisoned); }
                }
            }
        }
        // Rules of the owner (2026-12-23): no second cast while the same skill still works, and with Magic Shield no other
        // of these skills. Healing is not one of them. Nothing is paid for a refused cast.
        internal static bool SkillBlocked(uint map, ushort skill, int shieldLeft)
        {
            // NewGeneration MagicEffect.ini [70010..70030] CanBeUsedInMarket=1.
            return (map == 1036 && (skill < 7001 || skill > 7003)) ||
                ((skill == 8002 || skill == 8003) && shieldLeft > 0);
        }

        // NewGeneration MagicEffect.ini: ChainBolt (representation 103) and
        // handled spells with a TraceEffect. Y offsets alone also occur on ground casts.
        internal static bool EmptyTrace(ushort skill, int targetCount)
        {
            if (targetCount != 0) return false;
            switch (skill)
            {
                case 10309:
                case 1150: case 1160: case 1320:
                case 6001: case 6002: case 6004: case 7017:
                case 10313: case 10363: case 30010:
                    return true;
                default: return false;
            }
        }

        private static void RefuseEmptySpell(Player player)
        {
            if (player == null) return;
            player.AttackPacket = null;
            player.SendSystemMsg("This skill is not ready yet.");
            global::Albetros.Game.Handler.PlayJournal.Write(player, "skill_refused", "reason=not ready");
        }

        private static bool RejectSkill(Entity user, ushort skill)
        {
            var player = user as Player;
            if (player == null || !SkillBlocked(user.MapID, skill,
                skill == 8002 || skill == 8003 ? SecondsLeft(user, StatusType.Defense1) : 0)) return false;
            player.AttackPacket = null;
            return true;
        }

        internal static bool NativeBuffRefusal(ushort skill, int sameLeft, int shieldLeft)
        {
            return sameLeft > 0 || (skill != 1090 && shieldLeft > 0);

        }
        private static int SecondsLeft(Entity target, StatusType status)
        {
            var active = target.QueryStatus(status) as Structures.StatusOnce;
            return active == null ? 0 : active.SecondsLeft;
        }
        private static bool NativeBuffRefused(Entity user, Entity target, SpellInformation spell)
        {
            var caster = user as Player;
            if (caster == null || !caster.UsesNative5987Game || target == null) return false;
            var kind = spell.ID == 1075 ? StatusType.Hidden : spell.ID == 1085 ? StatusType.Hitrate : spell.ID == 1090 ? StatusType.Defense1 : StatusType.Attack;
            if (NativeBuffRefusal(spell.ID, SecondsLeft(target, kind), SecondsLeft(target, StatusType.Defense1))) return true;

            if (spell.ID != 1090 && Calculations.Damage.CanUseSkill(spell, user))
                 caster.SendSystemMsg((spell.ID == 1075 ? "Invisibility" : spell.ID == 1085 ? "Star of Accuracy" : "Stigma") + ": " + spell.Duration + " seconds.");
            return false;
        }

        // Every skill keeps the original limit: its own Distance as the crow flies. Only FastBlade and ScentSword, which the owner saw
        // refused, take the limit of Canyon (MagicDataProcessing.cs:261-266): steps, up to weapon range + distance of the row + 1.
        // SpellDatabase takes 1 off the distance of their rows (10), so it is added again. The reach of the hit stays as it was.
        internal static bool AimAllowed(ushort skill, int distance, int weaponRange, ushort x, ushort y, ushort aimX, ushort aimY)
        {
            if (skill == 1045 || skill == 1046)
                return Calculations.Movement.Distance(x, y, aimX, aimY) <= weaponRange + (distance + 1) + 1;
            return Calculations.Movement.GetDistance(x, y, aimX, aimY) <= distance;
        }
        // Canyon counts only weapons (4xxxxx, 5xxxxx, 6xxxxx), not a shield.
        private static int WeaponReach(Structures.ItemInfo item)
        {
            return item != null && item.ItemtypeData != null && item.StaticID / 100000 >= 4 && item.StaticID / 100000 <= 6
                ? item.ItemtypeData.Value.AttackRange : 0;
        }
        // NewGeneration weapon 613, Canyon CheckWeaponSubType accepts either hand.
        // Canyon IsInFan compares angular deviation to 60 degrees on either side.
        internal static bool WaveHit(int dx, int dy, int tx, int ty, int distance)
        {
            double dot = (double)dx * tx + (double)dy * ty;
            double length2 = (double)tx * tx + (double)ty * ty;
            return dot > 0 && length2 <= (double)distance * distance &&
                4 * dot * dot >= ((double)dx * dx + (double)dy * dy) * length2;
        }

        internal static bool KnifeCastAllowed(bool learned, uint right, uint left)
        {
            return learned && (right / 1000 == 613 || left / 1000 == 613);
        }

        // The client lets the other six be cast only in the form (MagicEffect.ini NeedStatus=145), and no skill of the bow
        // in it (text of 116200; the rows with weapon 500 in Canyon cq_magictype). Null means the cast goes on.
        internal static string KnifeRefusal(ushort skill, bool learned, uint right, uint left, bool form)
        {
            if (System.Array.IndexOf(global::Albetros.Game.Database.ClassNpcChange.KnifeLessons, skill) < 0)
                return form && (skill == 8000 || skill == 8001 || skill == 8002 || skill == 8003 || skill == 8030 ||
                    skill == 9000 || skill == 10313) ? "You cannot use bow skills in this form. Use PathOfShadow again to end it." : null;
            if (!learned) return "You have not learned this skill.";
            if (skill == 11620) return right / 1000 == 613 ? null : "Put a Throwing Knife in your right hand first.";
            if (!KnifeCastAllowed(learned, right, left)) return "Equip a Throwing Knife first.";
            return form ? null : "Use PathOfShadow first.";
        }

        // Canyon MagicDataProcessing 1342-1393: a second cast ends the form. The start carries the uid of the caster
        // where other skills have X and Y; the end has no target.
        internal static Packet.UseSpell PathOfShadowEffect(uint uid, ushort x, ushort y, bool start)
        {
            var shown = new Packet.UseSpell { AttackerID = uid, SpellID = 11620,
                TargetX = start ? (ushort)(uid & 0xFFFF) : x, TargetY = start ? (ushort)(uid >> 16) : y };
            if (start) shown.AddTarget(uid, 1, false, 0, uid, x, y);
            return shown;
        }

        private static void TogglePathOfShadow(Player user, uint knifeUid)
        {
            user.AttackPacket = null;
            if (!user.Alive || !user.CanAcceptSessionInput())
            {
                global::Albetros.Game.Handler.PlayJournal.Write(user, "skill_refused", "id=11620 reason=dead or busy");
                return;
            }
            bool start = !user.ContainsFlag3(Effect3.PathOfShadow);
            if (!start) user.EndPathOfShadow();
            user.SendToScreen(PathOfShadowEffect(user.UID, user.X, user.Y, start), true);
            if (start) user.StartPathOfShadow(knifeUid);
            user.NextAttack = DateTime.Now.AddMilliseconds(750);
            global::Albetros.Game.Handler.PlayJournal.Write(user, "path_of_shadow", start ? "on" : "off");
        }

        private static bool IsKnifeSkill(ushort skill)
        {
            return System.Array.IndexOf(global::Albetros.Game.Database.ClassNpcChange.KnifeLessons, skill) >= 0;
        }

        private static void RefuseKnife(Player user, ushort skill, string sentence)
        {
            if (user == null) return;
            user.AttackPacket = null;
            user.SendSystemMsg(sentence);
            global::Albetros.Game.Handler.PlayJournal.Write(user, "skill_refused", "id=" + skill + " reason=" + sentence);
        }

        private static SpellInformation KnifeRank(Player user, ushort skill)
        {
            Structures.ProficiencySpellStructure learned;
            if (!user.Skills.TryGetValue(skill, out learned) || learned.Level > byte.MaxValue) return null;
            var ranks = SpellTable.SpellInformations[skill];
            return ranks != null && ranks.ContainsKey((byte)learned.Level) ? ranks[(byte)learned.Level] : null;
        }

        private static SpellInformation SpiritFocusRank(Player user) { return KnifeRank(user, 11670); }

        // Without a rank, dead or busy: no sentence, only the line in the log, as with the other two.
        private static bool KnifeReady(Player user, ushort skill, SpellInformation spell)
        {
            user.AttackPacket = null;
            if (spell != null && user.Alive && user.CanAcceptSessionInput()) return true;
            global::Albetros.Game.Handler.PlayJournal.Write(user, "skill_refused", "id=" + skill + " reason=" + (spell == null ? "no rank" : "dead or busy"));
            return false;
        }

        private static Targ KnifeHit(Player caster, Entity target, SpellInformation spell, int hop, int? stormFocus = null)
        {
            int damage;
            using (stormFocus.HasValue ? caster.StormFocus(stormFocus.Value) : null)
                damage = Calculations.Damage.MeleeDamage(caster, target, spell);
            var hit = new Targ(target, SparkDamage(damage, hop));
            if (Calculations.Damage.PercentSuccess(caster.CriticalChance))
            {
                hit.Dmg = (int)(hit.Dmg * 1.5);
                hit.ActivationType = 4;
            }
            return hit;
        }

        // KineticSpark: a click turns it on, the next one off (Canyon MagicDataProcessing 4234-4256, value 1 and 0).
        internal static Packet.UseSpell KineticSparkEffect(uint uid, ushort x, ushort y, ushort level, bool on)
        {
            var shown = new Packet.UseSpell { AttackerID = uid, SpellID = 11590, SpellLevel = level, TargetX = x, TargetY = y };
            shown.AddTarget(uid, on ? 1u : 0u);
            return shown;
        }

        private static void ToggleKineticSpark(Player user)
        {
            var spell = KnifeRank(user, 11590);
            if (!KnifeReady(user, 11590, spell)) return;
            bool on = !user.ContainsFlag3(Effect3.KineticSpark);
            if (on) user.AddFlag3(Effect3.KineticSpark); else user.RemoveFlag3(Effect3.KineticSpark);
            user.SendToScreen(KineticSparkEffect(user.UID, user.X, user.Y, spell.Level, on), true);
            user.NextAttack = DateTime.Now.AddMilliseconds(750);
            global::Albetros.Game.Handler.PlayJournal.Write(user, "kinetic_spark", on ? "on" : "off");
        }

        // The client text gives the chance to fragment. Canyon 4265 rolls it a second time and the wrong way round.
        private static bool SparkFires(Player user)
        {
            if (!user.ContainsFlag3(Effect3.KineticSpark) || user.Shaped || !UsesNativeKnife(user)) return false;
            var spell = KnifeRank(user, 11590);
            return spell != null && Calculations.Damage.PercentSuccess(spell.Percent);
        }

        // 20 percent less for each further target, never below 20 (Canyon 4313).
        internal static int SparkDamage(int damage, int hop)
        {
            return hop <= 0 ? damage : Math.Max(1, (int)((long)damage * Math.Max(20, 100 - 20 * hop) / 100));
        }

        // Canyon 4287-4362: the one who was hit first, then always the nearest one within the range of the row.
        private static void SparkTargets(Player caster, Entity first, SpellInformation spell, ThreadSafeList<Targ> hits)
        {
            var remaining = caster.Map.QueryScreen(caster).OfType<Entity>()
                .Where(e => e.UID != caster.UID && e.UID != first.UID && e.Alive).ToList();
            Entity current = first;
            for (int hop = 0; hop < spell.NativeActiveTimes && current != null; hop++)
            {
                hits.Add(KnifeHit(caster, current, spell, hop));
                var previous = current;
                var next = remaining.Where(e => Calculations.Movement.Distance(previous, e) <= spell.Range)
                    .OrderBy(e => Calculations.Movement.Distance(previous, e)).ThenBy(e => e.UID)
                    .FirstOrDefault(e => ValidTarget(caster, e));
                if (next != null) remaining.Remove(next);
                current = next;
            }
        }

        // BladeFlurry: the XP circle only starts the 45 seconds, without a trace (Canyon 355-383). Each cast in them throws.
        private static void BeginBladeFlurry(Player user)
        {
            var spell = KnifeRank(user, 11610);
            if (!KnifeReady(user, 11610, spell)) return;
            if (!Calculations.Damage.CanUseSkill(spell, user) || !Calculations.Damage.TakeCost(spell, user))
            { RefuseKnife(user, 11610, "Your XP circle is not full yet."); return; }
            user.RemoveFlag1(Effect1.StartXp);
            user.XP = 0;
            user.StartBladeFlurry(spell.Duration);
            user.NextAttack = DateTime.Now.AddMilliseconds(750);
            global::Albetros.Game.Handler.PlayJournal.Write(user, "blade_flurry", "on seconds=" + spell.Duration);
        }

        // DaggerStorm lays the trap 1058. Canyon cq_traptype: look 50 ([Type50] in MapMagicItem.ini of the 5987 client), a hit
        // every 2000 ms, two times, size 13. MapTrap.ProcessTrapBombAsync hits within half of the size.
        internal const uint StormLook = 50;
        internal const int StormPause = 2000, StormTimes = 2, StormReach = 13 / 2;
        private const uint FirstStorm = 900001, LastStorm = 989999; // Canyon IdentityManager.MAGICTRAPID
        private static uint lastStorm = FirstStorm - 1;
        private sealed class Storm
        {
            internal Player Owner; internal Map Map; internal GroundItem Trap; internal SpellInformation Spell;
            internal int Focus;
            internal int Visit;
            internal bool OnOriginalMap
            {
                get { return SameVisit(Owner, Visit); }
            }
            internal bool SameVisit(Entity role, int visit)
            {
                return role.MapVisit == visit && object.ReferenceEquals(role.Map, Map);
            }
            internal int Left = StormTimes; internal DateTime Next = DateTime.Now.AddMilliseconds(StormPause);
        }
        private static readonly List<Storm> storms = new List<Storm>();

        // Canyon ProcessLayTrapAsync: no target, and the uid of the caster where other skills have X and Y.
        internal static Packet.UseSpell DaggerStormEffect(uint uid, ushort level)
        {
            return new Packet.UseSpell { AttackerID = uid, SpellID = 11600, SpellLevel = level,
                TargetX = (ushort)(uid & 0xFFFF), TargetY = (ushort)(uid >> 16) };
        }

        private static void CastDaggerStorm(Player user, SpellInformation spell, ushort x, ushort y)
        {
            if (!KnifeReady(user, 11600, spell)) return;
            int visit = user.MapVisit;
            var map = user.Map as Map;
            if (map == null) return;
            double wait = (user.StormReady - DateTime.Now).TotalSeconds;
            if (wait > 0) { RefuseKnife(user, 11600, "DaggerStorm is ready again in " + (int)Math.Ceiling(wait) + " seconds."); return; }
            if (!Calculations.Damage.CanUseSkill(spell, user) || !Calculations.Damage.TakeCost(spell, user))
            { RefuseKnife(user, 11600, "You cannot use this skill now."); return; }
            user.StormReady = DateTime.Now.AddMilliseconds(spell.NativeColdTime);
            int focus = user.TakeStormFocus();
            user.SendToScreen(DaggerStormEffect(user.UID, spell.Level), true);
            uint uid;
            lock (storms) uid = lastStorm = lastStorm >= LastStorm ? FirstStorm : lastStorm + 1;
            var trap = new GroundItem(uid, StormLook, new Point(x, y), map, user.UID, DateTime.Now.AddMilliseconds(StormPause * (StormTimes + 2)));
            lock (storms) storms.Add(new Storm { Owner = user, Map = map, Visit = visit, Spell = spell, Trap = trap, Focus = focus });
            // Map.Insert only notes it for who is there; who comes later gets it from UpdateBroadcastSet.
            foreach (var near in map.QueryScreen(trap).OfType<Player>()) near.Send(Packet.GroundItem.Create(trap, 1));
            user.SkillExp(11600, 1);
            user.NextAttack = DateTime.Now.AddMilliseconds(Math.Max(750, spell.NativeDelay));
            global::Albetros.Game.Handler.PlayJournal.Write(user, "dagger_storm", "at " + x + "," + y);
        }

        // Only the attack thread calls this, inside its combat boundary.
        internal static void ProcessDaggerStorms()
        {
            Storm[] due;
            lock (storms) due = storms.Where(s => !s.OnOriginalMap || DateTime.Now >= s.Next).ToArray();
            foreach (var storm in due)
            {
                storm.Next = storm.Next.AddMilliseconds(StormPause);
                bool over = --storm.Left <= 0;
                try
                {
                    // The rules of who may be hit ask the map of the owner, so the storm ends when the owner leaves it.
                    if (storm.OnOriginalMap && storm.Owner.Client != null && storm.Owner.Client.Connected) StormHit(storm);
                    else over = true;
                }
                catch (Exception P) { Console.WriteLine(P); }
                if (!over) continue;
                lock (storms) storms.Remove(storm);
                storm.Map.Remove(storm.Trap, true);
            }
        }

        // Canyon ProcessTrapBombAsync: the trap is the sender of each hit, the caster gets the experience and answers for it.
        // It leaves out standing NPCs; the text of the client says all targets, and the other skills of the original hit them.
        // Canyon MapTrap accepts characters and monsters only.
        internal static bool StormTarget(Entity role) { return role is Player || role is AI || role is Monster; }

        private static void StormHit(Storm storm)
        {
            var owner = storm.Owner;
            ulong gain = 0;
            var elimination = owner.Event as Handlers.Events.EliminationMatch;
            foreach (var target in storm.Map.QueryScreen(storm.Trap).OfType<Entity>().Select(e => new { Role = e, Visit = e.MapVisit }).ToArray())
            {
                if (!storm.OnOriginalMap) break;
                var role = target.Role;
                if (!StormTarget(role) || !storm.SameVisit(role, target.Visit) || Calculations.Movement.Distance(storm.Trap, role) > StormReach || role.ContainsFlag1(Effect1.Fly) || !ValidTarget(owner, role)) continue;
                var hit = KnifeHit(owner, role, storm.Spell, 0, storm.Focus);
                if (!storm.OnOriginalMap) break;
                if (!storm.SameVisit(role, target.Visit)) continue;
                role.SendToScreen(new Packet.InteractPacket { Action = InteractAction.Attack, SenderId = storm.Trap.UID, TargetId = role.UID,
                    PositionX = storm.Trap.X, PositionY = storm.Trap.Y, Effect = (uint)hit.Dmg, ActivationType = hit.ActivationType }, true);
                if (!storm.OnOriginalMap) break;
                if (!storm.SameVisit(role, target.Visit)) continue;
                if (elimination != null && role is Player) { elimination.Hit(owner, (Player)role); continue; }
                if (role is Monster) gain += Calculations.Experience.GiveExp(role, owner, (uint)hit.Dmg);
                ApplyHit(new Packet.InteractPacket { SenderId = owner.UID }, owner, role, (uint)hit.Dmg, "11600/" + storm.Spell.Level, hit.ActivationType == 4, false);
            }
            if (gain > 0 && owner.Level < 140) owner.GainExp(gain);
            if (gain > 0) owner.SkillExp(11600, (uint)Math.Min(gain, uint.MaxValue));
        }

        // MagicEffect.ini [116700]. 5987 MsgName 7A75E7 attaches the effect to the role.
        // 7A7837 requires two strings even for a WAV. With zero coordinates 7A78CE
        // subtracts one from the play count, so "1" gives the usual zero repeats.
        internal static byte[] SpiritFocusPicture(uint uid)
        {
            return Packet.StringPacket.Create(StringAction.RoleEffect, "zf2-e058", uid);
        }

        // 5987 MsgName jump table 7A80AD: action 24 (7A7AA0) removes the named effect from the role (668743),
        // out of the list that action 10 fills. 1022 action 22 has no case in the receiver 76A594, and
        // 10010 action 103 (7520D8, 765477) ends only a charge which the own client began itself.
        internal static byte[] SpiritFocusPictureEnd(uint uid)
        {
            return Packet.StringPacket.Create((StringAction)24, "zf2-e058", uid);
        }

        internal static byte[] SpiritFocusSound()
        {
            var wave = Packet.StringPacket.Create(StringAction.PlayerWave, @"sound\Gathering.wav");
            wave.Strings.AddString("1");
            return wave;
        }

        private static void BeginSpiritFocus(Player user)
        {
            user.AttackPacket = null;
            var spell = SpiritFocusRank(user);
            if (spell == null || !user.Alive || !user.CanAcceptSessionInput())
            {
                global::Albetros.Game.Handler.PlayJournal.Write(user, "skill_refused", "id=11670 reason=" + (spell == null ? "no rank" : "dead or busy"));
                return;
            }
            user.BeginFocus(spell.NativeIntone); // shows the picture
            user.SendToScreen(SpiritFocusSound(), true);
            user.NextAttack = DateTime.Now.AddMilliseconds(750);
            global::Albetros.Game.Handler.PlayJournal.Write(user, "spirit_focus", "charging");
        }

        // Canyon ProcessAttachAsync 1240-1445: message 1105 with the caster and value 1, the status, one experience for each use.
        internal static Packet.UseSpell SpiritFocusEffect(uint uid, ushort x, ushort y, ushort level)
        {
            var shown = new Packet.UseSpell { AttackerID = uid, SpellID = 11670, SpellLevel = level, TargetX = x, TargetY = y };
            shown.AddTarget(uid, 1);
            return shown;
        }

        internal static void FinishSpiritFocus(Player user)
        {
            var spell = SpiritFocusRank(user);
            if (spell == null || !user.ContainsFlag3(Effect3.PathOfShadow) || !user.CanAcceptSessionInput())
            {
                global::Albetros.Game.Handler.PlayJournal.Write(user, "skill_refused", "id=11670 reason=charge lost");
                return;
            }
            user.SendToScreen(SpiritFocusEffect(user.UID, user.X, user.Y, spell.Level), true);
            user.StartFocus(spell.Power % 1000, spell.Duration);
            user.SkillExp(11670, 1);
            global::Albetros.Game.Handler.PlayJournal.Write(user, "spirit_focus", "on percent=" + spell.Power % 1000 + " seconds=" + spell.Duration);
        }

        private static int WeaponRange(Player player)
        {
            return player == null ? KnifeRange(0, 0) : KnifeRange(WeaponReach(player.Equipment.WeaponR), WeaponReach(player.Equipment.ActiveWeaponL));
        }

        // Message 1022 action 27 as the client reads it (0x76A70B): damage in 24 bits, then 4 bits of direction, then 4 bits
        // "nobody was pushed". With direction 8 nobody moves, below 8 the client moves the caster and the one who was hit.
        internal static uint DashData(int direction, uint damage, bool hit, bool pushed)
        {
            if (hit && !pushed) return 1u << 28 | 8u << 24 | damage & 0xFFFFFF;
            return (uint)(direction & 7) << 24 | damage & 0xFFFFFF;
        }
        // 80 percent of a plain hit for who is pushed and for a standing NPC (SOB), which never moves; else the power of the skill
        // (zf5517 MagicData.cs:1349-1362).
        internal static bool DashPlain(bool pushed, bool standingNpc)
        {
            return pushed || standingNpc;
        }
        private static bool DashFree(uint mapId, int x, int y)
        {
            DMapLoader.DMap map;
            return Kernel.DmapHandler.Maps.TryGetValue((int)mapId, out map) && map != null &&
                PacketHandler.IsWalkableSpawn(map.Width, map.Height, x, y, map.Check);
        }
        // Dash (1051, sort 12): the client sends the direction as the target. One step forward; who stands there is hit and pushed one
        // step back for 80 percent, or is hit with the power of the skill if there is no room (see DashPlain; zf5517 MagicData.cs ProcessCollide,
        // Canyon ProcessCollideFailAsync and COLLIDE_POWER_PERCENT). The original server had no code for it.
        private static void ProcessDash(Packet.InteractPacket packet, Player user)
        {
            if (user == null) return;
            user.AttackPacket = null;
            if (packet.TargetId > 7 || !user.Alive || user.Map == null || !user.Skills.ContainsKey(1051)) return;
            var ranks = SpellTable.SpellInformations[1051];
            byte rank = (byte)user.Skills[1051].Level;
            var spell = ranks == null ? null : ranks.ContainsKey(rank) ? ranks[rank] : ranks[0];
            if (spell == null || !Calculations.Damage.CanUseSkill(spell, user)) return;
            int direction = (int)packet.TargetId, stepX = Common.DeltaX[direction], stepY = Common.DeltaY[direction];
            int toX = user.X + stepX, toY = user.Y + stepY;
            if (!DashFree(user.MapID, toX, toY)) return;
            var target = user.Map.QueryScreen(user).OfType<Entity>().FirstOrDefault(role =>
                role.X == toX && role.Y == toY && role.Alive && !role.ContainsFlag1(Effect1.Fly) && ValidTarget(user, role));
            // A hit wears the left hand by 3, but not on the training map (MagicData.cs:1365). First, so that a refusal takes no stamina.
            if (target != null && user.MapID != 1039 && !user.TryWearLeftHand(3)) return;
            if (!Calculations.Damage.TakeCost(spell, user)) return;

            var hurt = target as Player; var beast = target as Monster;
            bool pushed = false;
            if ((hurt != null || beast != null && !beast.Boss && !IsGuard(beast)) && DashFree(user.MapID, toX + stepX, toY + stepY))
            {
                var back = new Point(toX + stepX, toY + stepY);
                if (hurt != null)
                    pushed = hurt.UsesNative5987Game ? hurt.TryTranslateNative(back) : hurt.Map.Translate(hurt, back);
                else if (Calculations.Movement.MonsterCheck(beast.Map, back))
                {
                    beast.Location = back;
                    beast.NextMove = DateTime.Now.AddMilliseconds(Kernel.RandomNext(700, 850));
                    pushed = true;
                }
            }
            if ((target == null || pushed) &&
                !(user.UsesNative5987Game ? user.TryTranslateNative(new Point(toX, toY)) : user.Map.Translate(user, new Point(toX, toY)))) return;

            uint damage = 0; bool critical = false;
            if (target != null)
            {
                bool plain = DashPlain(pushed, target is SOB);
                double hit = Calculations.Damage.MeleeDamage(user, target, plain ? null : spell);
                if (plain) hit = hit * 80 / 100;
                critical = Calculations.Damage.PercentSuccess(user.CriticalChance);
                if (critical) hit *= 1.5;
                damage = (uint)Math.Max(1, Math.Min(0xFFFFFF, hit));
            }
            if (user.StatusSet.ContainsKey(StatusType.ReviveProtection)) user.DetachStatus(StatusType.ReviveProtection);
            if (target == null || pushed) user.LastWalk = Native.timeGetTime();
            user.Action = ConquerAction.None;
            user.Direction = (byte)direction;
            user.SendToScreen(new Packet.InteractPacket
            {
                Action = InteractAction.Dash,
                SenderId = user.UID,
                TargetId = target == null ? 0 : target.UID,
                PositionX = (ushort)toX,
                PositionY = (ushort)toY,
                Effect = DashData(direction, damage, target != null, pushed),
                ActivationType = critical ? 4u : 0u
            }, true);
            user.UpdateBroadcastSet();
            if (pushed && hurt != null) hurt.UpdateBroadcastSet();
            user.NextAttack = DateTime.Now.AddMilliseconds(750);
            if (target == null) return;

            uint levelAward = 0, skillAward = 0;
            if (beast != null) skillAward = levelAward = (uint)Calculations.Experience.GiveExp(target, user, damage);
            else if (target is SOB && !WarGate(target)) skillAward = StructureHit(target, damage, out levelAward);
            if (levelAward > 0 && user.Level < 140) user.GainExp(levelAward);
            if (skillAward > 0) user.SkillExp(1051, skillAward);
            uint gateAward = ApplyHit(packet, user, target, damage, "1051/" + spell.Level, critical, false);
            if (gateAward > 0) user.SkillExp(1051, gateAward);
        }

        // NewGeneration MagicEffect 103090..4. Canyon ProcessChainXpAsync
        // reduces each target's own magic damage by 20 points per hop.
        internal static int BoltLimit(int rank)
        {
            return rank < 0 || rank > 4 ? 0 : rank < 2 ? 2 : rank == 2 ? 3 : 4;
        }

        internal static int BoltDamage(int damage, int hop)
        {
            return (int)((long)damage * (100 - 20 * hop) / 100);
        }

        private static void ChainTargets(Player caster, Entity first, SpellInformation spell, ThreadSafeList<Targ> hits)
        {
            var remaining = caster.Map.QueryScreen(caster).OfType<Entity>()
                .Where(e => e.UID != caster.UID && e.UID != first.UID && e.Alive &&
                    Calculations.Movement.GetDistance(caster.X, caster.Y, e.X, e.Y) <= spell.Distance).ToList();
            Entity current = first;
            int limit = BoltLimit(spell.Level);
            for (int hop = 0; hop < limit && current != null; hop++)
            {
                int damage = Calculations.Damage.MagicDamage(spell, caster, current);
                hits.Add(new Targ(current, BoltDamage(damage, hop)));
                if (hop + 1 == limit) break;
                var previous = current;
                current = remaining.OrderBy(e => Calculations.Movement.GetDistance(previous.X, previous.Y, e.X, e.Y))
                    .ThenBy(e => e.UID).FirstOrDefault(e => ValidTarget(caster, e));
                if (current != null) remaining.RemoveAll(e => e.UID == current.UID);
            }
        }

        // The chain replaces the plain attack, so it is queued again as that attack: it goes on like every
        // other hit, and when the 30 seconds are over it is an ordinary hit and never a second cast.
        internal static Packet.InteractPacket BoltRepeat(Packet.InteractPacket packet)
        {
            packet.Action = InteractAction.Attack;
            packet.Effect = 0;
            return packet;
        }

        // Canyon GetDirection uses slopes 41 and 241 per hundred. Stop at the last legal tile.
        internal static Point StarLanding(int x, int y, int tx, int ty, Func<int,int,bool> free)
        {
            int dx = tx - x, dy = ty - y;
            if (dx == 0 && dy == 0) return new Point(tx, ty);
            int sx = Math.Abs(dy) * 100 >= Math.Abs(dx) * 241 ? 0 : Math.Sign(dx);
            int sy = Math.Abs(dy) * 100 <= Math.Abs(dx) * 41 ? 0 : Math.Sign(dy);
            for (int i = 0; i < 4 && free(tx + sx, ty + sy); i++)
            {
                tx += sx;
                ty += sy;
            }
            return new Point(tx, ty);
        }

        internal static bool StarTarget(Entity target)
        {
            return target is Player || target is Monster || target is SOB || target is AI;
        }

        private static void PushStarTarget(Entity user, Entity target)
        {
            var player = target as Player;
            var monster = target as Monster;
            if (player == null && monster == null) return;
            if (monster != null && (monster.Boss || IsGuard(monster))) return;
            DMapLoader.DMap map;
            if (!Kernel.DmapHandler.Maps.TryGetValue((int)user.MapID, out map) || map == null) return;
            var back = StarLanding(user.X, user.Y, target.X, target.Y, (x,y) =>
                DashFree(user.MapID, x, y) &&
                Math.Abs((int)map.GetHeight((ushort)x, (ushort)y) - map.GetHeight(user.X, user.Y)) < 26 &&
                (monster == null || Calculations.Movement.MonsterCheck(monster.Map, new Point(x,y))));
            if (back.X == target.X && back.Y == target.Y) return;
            if (player != null)
            {
                if (player.UsesNative5987Game) player.TryTranslateNative(back);
                else player.Map.Translate(player, back);
            }
            else
            {
                monster.Location = back;
                monster.NextMove = DateTime.Now.AddMilliseconds(Kernel.RandomNext(700, 850));
            }
        }

        // Albetros counter frame and skill award, Canyon sort 29 uses the learned power.
        private static bool TryCounterKill(Entity defender, Entity attacker)
        {
            var ninja = defender as Player;
            if (ninja == null || !ninja.CounterKill || !ninja.Alive || !attacker.Alive ||
                ninja.ContainsFlag1(Effect1.Fly)) return false;
            var rank = KnifeRank(ninja, 6003);
            if (rank == null || DateTime.Now < ninja.LastCounter.AddMilliseconds(rank.NativeColdTime) ||
                !Calculations.Damage.PercentSuccess(rank.Percent) || !ValidTarget(ninja, attacker)) return false;
            lock (ninja.CounterGate)
            {
                var now = DateTime.Now;
                if (!ninja.CounterKill || now < ninja.LastCounter.AddMilliseconds(rank.NativeColdTime)) return false;
                ninja.LastCounter = now;
            }
            uint damage = (uint)Math.Max(0, Calculations.Damage.MeleeDamage(ninja, attacker, rank));
            var reply = new Packet.InteractPacket {
                Action = InteractAction.CounterKill, SenderId = ninja.UID, TargetId = attacker.UID,
                PositionX = attacker.X, PositionY = attacker.Y, Unknown2 = damage };
            ulong exp = attacker is Monster ? Calculations.Experience.GiveExp(attacker, ninja, damage) : 0UL;
            ApplyHit(reply, ninja, attacker, damage, "6003/" + rank.Level, false, true);
            ninja.SendToScreen(reply, true);
            if (exp > 0 && ninja.Level < 140) ninja.GainExp(exp);
            ninja.SkillExp(6003, 100);
            return true;
        }

        // Canyon Item.AdditionPoints: every plus step is positive, only +12 adds progress.
        internal static bool SteedCanDismount(byte plus, uint progress, byte otherPlus, uint otherProgress)
        {
            return plus > otherPlus || (plus == otherPlus && (plus < 12 || progress >= otherProgress));
        }

        private static void DismountRiders(Player caster, ushort id, uint targetId, uint delay)
        {
            caster.AttackPacket = null;
            if (!caster.Alive || !caster.Skills.ContainsKey(id)) return;
            var mount = caster.Equipment.Steed;
            if (mount == null || !caster.ContainsFlag1(Effect1.Riding))
            { caster.SendSystemMsg("Mount your steed first."); return; }
            bool single = id == 7002;
            var now = DateTime.Now;
            if (now < (single ? caster.NextSpook : caster.NextWarCry))
            { caster.SendSystemMsg("That steed skill is still cooling down."); return; }

            // Fixed rank. Both rows have crime=0, so Canyon's PK map check does
            // not bar these effects in Twin City. Keep team and guild protection.
            if (single && (targetId == 0 || targetId == caster.UID))
            { caster.SendSystemMsg("Select another mounted rider."); return; }
            var spell = SpellTable.SpellInformations[id][0];
            var riders = new List<Player>();
            string refusal = single ? "Select another mounted rider." : "No eligible riders nearby.";
            var team = caster.Team;
            var own = caster.Guild;
            var guild = own == null ? null : GuildManager.GetGuild(own.MasterGuildId);
            IEnumerable<Player> candidates = single
                ? new Player[] { caster.Map.Search<Entity>(targetId) as Player }
                : caster.Map.QueryScreen(caster).OfType<Player>();
            foreach (var rider in candidates)
            {
                if (rider == null || rider.UID == caster.UID || rider.Map != caster.Map ||
                    !rider.FinishedLogin || !rider.Alive) continue;
                if (Calculations.Movement.Distance(caster, rider) > spell.Distance)
                { if (single) refusal = "The target is too far away."; continue; }
                var other = rider.Equipment.Steed;
                if (other == null || !rider.ContainsFlag1(Effect1.Riding))
                { if (single) refusal = "The target is not riding."; continue; }
                if ((team != null && team == rider.Team) ||
                    (caster.EventTeam != null && caster.EventTeam == rider.EventTeam) ||
                    (own != null && rider.Guild != null &&
                     (own.MasterGuildId == rider.MasterGuildId || (guild != null && guild.IsAllied(rider.GuildId)))))
                { if (single) refusal = "You cannot dismount an ally."; continue; }
                if (!SteedCanDismount(mount.Plus, mount.Composition, other.Plus, other.Composition))
                { if (single) refusal = "His steed is stronger than yours."; continue; }
                riders.Add(rider);
            }
            if (riders.Count == 0) { caster.SendSystemMsg(refusal); return; }
            if (!Calculations.Damage.CanUseSkill(spell, caster) || !Calculations.Damage.TakeCost(spell, caster))
            { caster.SendSystemMsg("You cannot use that steed skill yet."); return; }

            // MagicEffect.ini [70020] and [70030] give separate cooldowns.
            if (single) caster.NextSpook = now.AddSeconds(15);
            else caster.NextWarCry = now.AddSeconds(60);
            caster.NextAttack = now.AddMilliseconds(delay);
            caster.ConsumeFocus();
            var center = single ? riders[0] : caster;
            // UseSpell.AddTarget accepts at most 29 entries per frame.
            for (int start = 0; start < riders.Count; start += 29)
            {
                var effect = new Packet.UseSpell { AttackerID = caster.UID, SpellID = id,
                    SpellLevel = spell.Level, TargetX = center.X, TargetY = center.Y };
                for (int i = start; i < riders.Count && i < start + 29; i++)
                    effect.AddTarget(riders[i].UID, 0);
                caster.SendToScreen(effect, true);
            }
            foreach (var rider in riders) rider.RemoveFlag1(Effect1.Riding);
        }

        public static void ProcessMagicAttack(Packet.InteractPacket packet, Entity user, bool plainAttack = false, ushort procWeapon = 0)
        {
            try
            {
                if (RejectSkill(user, packet.MagicType)) return;
                var caller5987 = user as Player;
                if (caller5987 != null && caller5987.Shaped) // Canyon CheckConditionAsync: no skill in another shape
                {
                    caller5987.AttackPacket = null;
                    caller5987.SendSystemMsg("You cannot use skills in this shape.");
                    return;
                }
                if (caller5987 != null)
                {
                    var rightKnife = caller5987.Equipment.WeaponR;
                    var leftKnife = caller5987.Equipment.ActiveWeaponL;
                    string refusal = KnifeRefusal(packet.MagicType, caller5987.Skills.ContainsKey(packet.MagicType),
                        rightKnife == null ? 0u : rightKnife.StaticID, leftKnife == null ? 0u : leftKnife.StaticID,
                        caller5987.ContainsFlag3(Effect3.PathOfShadow));
                    if (refusal != null)
                    {
                        caller5987.AttackPacket = null;
                        caller5987.SendSystemMsg(refusal);
                        global::Albetros.Game.Handler.PlayJournal.Write(caller5987, "skill_refused", "id=" + packet.MagicType + " reason=" + refusal);
                        return;
                    }
                    if (packet.MagicType == 11620) { TogglePathOfShadow(caller5987, rightKnife.UniqueID); return; }
                    if (packet.MagicType == 11670) { BeginSpiritFocus(caller5987); return; }
                    if (packet.MagicType == 11590 && !plainAttack) { ToggleKineticSpark(caller5987); return; }
                    if (packet.MagicType == 11610)
                    {
                        if (!caller5987.ContainsFlag3(Effect3.BladeFlurry)) { BeginBladeFlurry(caller5987); return; }
                        if (!KnifeReady(caller5987, 11610, KnifeRank(caller5987, 11610))) return;
                        // Client text: in all directions around the caster, wherever the click was.
                        packet.TargetId = 0;
                        packet.PositionX = user.X;
                        packet.PositionY = user.Y;
                    }
                }
                Func<Entity, bool> starAim = null;
                if (packet.MagicType == 10313)
                {
                    if (caller5987 == null) return;
                    starAim = caller5987.StarArrowAim;
                    caller5987.AttackPacket = null;
                    if (!user.Alive || !user.Skills.ContainsKey(10313) || user.Map == null) return;
                }
                if (packet.MagicType == 10315)
                {
                    if (caller5987 == null) return;
                    caller5987.AttackPacket = null;
                    if (!user.Alive || !user.Skills.ContainsKey(10315)) return;
                    packet.TargetId = 0;
                    packet.PositionX = user.X;
                    packet.PositionY = user.Y;
                }
                if (packet.MagicType == 1051) { ProcessDash(packet, caller5987); return; }
                uint nextSpellDelay = 750;
                if (packet.MagicType == 7002 || packet.MagicType == 7003)
                {
                    if (caller5987 != null) DismountRiders(caller5987, packet.MagicType, packet.TargetId, nextSpellDelay);
                    return;
                }
                //We set up the total targets BEFORE continuing. This lets us simply assign targets within the spell handler and execute them all at the end.
                //Makes it far easier to handle things such as exp right at the end. Saves us some legwork of re-writing code.
                ThreadSafeList<Targ> SpellTargets = new ThreadSafeList<Targ>();

                // NewGeneration MagicEffect [98760] targets the caster.
                if (packet.MagicType == (ushort)LeftToAdd.Bless)
                {
                    var caster = user as Player;
                    if (caster == null || !caster.Alive || caster.Reborn < 2 || !caster.Skills.ContainsKey(packet.MagicType)) return;
                    packet.TargetId = 0;
                    packet.PositionX = user.X;
                    packet.PositionY = user.Y;
                }
                if (packet.MagicType == 10309)
                {
                    if (caller5987 == null) return;
                    caller5987.AttackPacket = null;
                    if (!caller5987.Alive || !user.Skills.ContainsKey(10309)) return;
                    var rank = user.Skills[10309].Level;
                    if (rank > 4 || !SpellTable.SpellInformations[10309].ContainsKey((byte)rank)) return;
                    if (!user.ContainsFlag2(Effect2.ChainBoltActive))
                    {
                        var bolt = SpellTable.SpellInformations[10309][(byte)rank];
                        if (!user.ContainsFlag1(Effect1.StartXp) || !Calculations.Damage.CanUseSkill(bolt, user) ||
                            !Calculations.Damage.TakeCost(bolt, user)) return;
                        user.RemoveFlag1(Effect1.StartXp);
                        caller5987.XP = 0;
                        // Client status 88 maps to Albetros ChainBoltActive (Canyon status 93).
                        user.AddEffect2(Effect2.ChainBoltActive, 30000);
                        caller5987.NextAttack = DateTime.Now.AddMilliseconds(nextSpellDelay);
                        return; // Activation has no trace and sends no 1105.
                    }
                    if (packet.TargetId == 0 || packet.TargetId == user.UID) return;
                }
                Entity Target = user;
                if (packet.TargetId != 0)
                    //Target = user.Map.Search(packet.TargetId) as Entity;
                    Target = user.Map.Search<Entity>(packet.TargetId);
                if (Target == null || (packet.MagicType == 11660 && packet.TargetId == 0))
                {
                    if (EmptyTrace(packet.MagicType, 0))
                        RefuseEmptySpell(caller5987);
                    else if (IsKnifeSkill(packet.MagicType))
                        RefuseKnife(caller5987, packet.MagicType, "Your target is gone.");
                    else if (user is Player)
                        (user as Player).AttackPacket = null;
                    return;
                }

                SpellInformation spell = null;
                ushort spellID = packet.MagicType;
                if (packet.MagicType >= 3090 && packet.MagicType <= 3306)
                    spellID = 3090;
                if (spellID == 7001 && user.ContainsFlag1(Core.Enum.Effect1.Riding))
                {
                    user.RemoveFlag1(Core.Enum.Effect1.Riding);
                    return;
                }
                if (spellID == 6012)
                { spell = SpellTable.SpellInformations[6010][0]; packet.PositionX = user.X; packet.PositionY = user.Y; }
                else
                {
                    byte choselevel = 0;
                    if (spellID == packet.MagicType)
                        choselevel = (byte)user.Skills[spellID].Level;
                    var ranks = SpellTable.SpellInformations[spellID];
                    if (ranks != null && !ranks.ContainsKey(choselevel))
                        choselevel = (byte)(SpellTable.SpellInformations[spellID].Count - 1);
                    spell = ranks == null ? null : ranks[choselevel];
                }
                if (spell == null)
                {
                    if (user is Player)
                        (user as Player).AttackPacket = null;
                    return;
                }
                if (spellID == 10313 || spellID == 30000 || spellID == 10310 ||
                    ((spellID == 11650 || spellID == 11660 || spellID == 10309 || spellID == 11590 || spellID == 11600) && Target != user))
                {
                    packet.PositionX = Target.X;
                    packet.PositionY = Target.Y;
                }
                if (!AimAllowed(spell.ID, spell.Distance, WeaponRange(caller5987), user.X, user.Y, packet.PositionX, packet.PositionY))
                {
                    if (user is Player)
                    {
                        (user as Player).AttackPacket = null;
                        if (IsKnifeSkill(spell.ID)) (user as Player).SendSystemMsg("The target is too far away.");
                        global::Albetros.Game.Handler.PlayJournal.Write(user as Player, "skill_refused", "id=" + spell.ID + " distance=" + spell.Distance +
                            " aim=" + packet.PositionX + "," + packet.PositionY);
                    }
                    return;
                }

                Packet.UseSpell ToSend = new Packet.UseSpell
                {
                    AttackerID = user.UID,
                    SpellID = spell.ID,
                    SpellLevel = spell.Level,
                    TargetX = packet.PositionX,
                    TargetY = packet.PositionY,
                };
                if (Target != user)
                {
                    ToSend.TargetX = Target.X;
                    ToSend.TargetY = Target.Y;
                }
                switch (spellID)
                {
                    case (ushort)LeftToAdd.Bless:
                        var praying = (Player)user;
                        praying.AttackPacket = null;
                        if (praying.ContainsFlag1(Effect1.LuckyTime) ||
                            !Calculations.Damage.CanUseSkill(spell, user) || !Calculations.Damage.TakeCost(spell, user)) return;
                        ToSend.AddTarget(user.UID, 1);
                        user.SendToScreen(ToSend, true);
                        praying.NextAttack = DateTime.Now.AddMilliseconds(nextSpellDelay);
                        praying.BeginBless();
                        return;
                    case 10309:
                        if (!ValidTarget(user, Target)) return;
                        // Canyon starts the ordered trace at the caster's coordinates.
                        ToSend.TargetX = user.X;
                        ToSend.TargetY = user.Y;
                        ChainTargets(caller5987, Target, spell, SpellTargets);
                        break;
                    #region Single Magic
                    case 10310:
                    case 1000:
                    case 1001:
                    case 1002:
                    case 1150:
                    case 1160:
                    case 1180:
                        {
                            if (!ValidTarget(user, Target))
                            {
                                if (user is Player)
                                    (user as Player).AttackPacket = null;
                                break;
                            }
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            // Canyon checks the chance before charging for the cast.
                            if (spellID == 10310 && !Calculations.Damage.PercentSuccess(spell.Percent))
                            {
                                if (caller5987 != null)
                                {
                                    caller5987.AttackPacket = null;
                                    caller5987.NextAttack = DateTime.Now.AddMilliseconds(nextSpellDelay);
                                    global::Albetros.Game.Handler.PlayJournal.Write(caller5987, "skill_refused", "id=10310 chance");
                                }
                                return;
                            }
                            if (!Calculations.Damage.TakeCost(spell, user)) return;
                            int dmg = Calculations.Damage.MagicDamage(spell, user, Target);

                            Targ T = new Targ(Target, dmg);

                            if (Calculations.Damage.PercentSuccess(user.Penetration / 100))
                            {
                                T.Dmg = (int)(T.Dmg * (user.Penetration / 100 + 1));
                                T.ActivationType = 2;
                            }
                            if (spellID > 999 && spellID < 1003 && user is Player)
                            {
                                (user as Player).AttackPacket = packet;
                                (user as Player).NextAttack = DateTime.Now.AddMilliseconds(1100);
                            }
                            SpellTargets.Add(T);
                            break;
                        }
                    #endregion
                    #region Restore (verified 5517 self-target row)
                    case 1105:
                        {
                            var restoreUser = user as Player;
                            if (restoreUser == null || !spell.RestoreFullHealth ||
                                !Object.ReferenceEquals(Target, user) || !restoreUser.FinishedLogin ||
                                !restoreUser.CanAcceptSessionInput() || !restoreUser.Alive ||
                                !restoreUser.Skills.ContainsKey(spellID) ||
                                !restoreUser.ContainsFlag1(Effect1.StartXp))
                                return;
                            uint maximum = restoreUser.MaxHealth;
                            uint amount = spell.RestoreAmount(restoreUser.Health, maximum);
                            if (amount == 0 || !Calculations.Damage.CanUseSkill(spell, restoreUser) ||
                                !Calculations.Damage.TakeCost(spell, restoreUser))
                                return;
                            restoreUser.RemoveFlag1(Effect1.StartXp);
                            restoreUser.XP = 0;
                            restoreUser.Health = maximum;
                            nextSpellDelay = 1200;
                            ToSend.AddTarget(restoreUser.UID, amount, true);
                            break;
                        }
                    #endregion
                    #region Self Heals
                    case 1190:
                    case 1195:
                    case 7016:
                        {
                            nextSpellDelay = 1200;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            uint dmg = spell.Power;
                            if (spell.ID == 1190 || spell.ID == 7016)
                                user.Health += (ushort)dmg;
                            else
                                RestoreMana(user, dmg);
                            ToSend.AddTarget(user.UID, dmg, true);
                            if (user is Player)
                            {
                                var role = user as Player;
                                role.SkillExp(spellID, dmg);
                            }
                            break;
                        }
                    #endregion
                    #region Multi Heal
                    case 1005:
                    case 1055:
                    case 1170:
                    case 1175:
                        {
                            uint dmg = spell.Power;
                            if (Target != null && Target.Alive)
                            {
                                ToSend.AddTarget(Target.UID, dmg);
                                Target.Health += (ushort)dmg;
                                if (user is Player)
                                {
                                    var role = user as Player;
                                    role.SkillExp(spellID, dmg);
                                }
                            }
                            else if (user.Alive)
                            {
                                ToSend.AddTarget(user.UID, dmg);
                                user.Health += (ushort)dmg;
                            }
                            if (spell.Multi)
                            {
                                if (Target.UID != user.UID && user.Alive)
                                {
                                    user.Health += (ushort)dmg;
                                    ToSend.AddTarget(user.UID, dmg);
                                }
                                //heal team!
                            }
                            break;
                        }
                    #endregion
                    #region Revive/Pray
                    case 1050:
                    case 1100:
                        {
                            if (Target == null || Target.Map is NpcServices.MonthlyRoom || Target is Player && ((Player)Target).JailTransferPending)
                                break;
                            if (Target is Player)
                            {
                                if (!Target.Alive)
                                {
                                    if (!Calculations.Damage.CanUseSkill(spell, user))
                                        return;
                                    Calculations.Damage.TakeCost(spell, user);
                                    ((Player)Target).DelayedActions.RemoveAction(DelayedActionType.ToGhost);
                                    (Target as Player).Transformation = 0;

                                    (Target as Player).AttachStatus(StatusType.ReviveProtection, 0, 5);
                                    Target.Health = Target.MaxHealth;
                                    Target.RemoveFlag1(Core.Enum.Effect1.Dead);
                                    Target.RemoveFlag1(Core.Enum.Effect1.Ghost);
                                    ((Player)Target).RefreshRevivedAppearance();
                                    ToSend.AddTarget(Target.UID, 0, true);

                                }
                            }
                            break;
                        }
                    #endregion
                    #region Line
                    case 1045:
                    case 1046:
                    case 1260:
                    case 11005:
                    case 11000:
                    case 10381:
                    case 30014:
                        {
                            if (spellID == 1260 && Target != user && Calculations.Movement.Distance(user, Target) <= 2)
                            {
                                packet.PositionX = Target.X;
                                packet.PositionY = Target.Y;
                            }
                            if (user.Map.ID != 1039)
                                nextSpellDelay = 300;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            Calculations.Attack.Targeting.InLineAlgorithm ila = new Calculations.Attack.Targeting.InLineAlgorithm(user.X, packet.PositionX, user.Y, packet.PositionY, (byte)spell.Range, Calculations.Attack.Targeting.InLineAlgorithm.Algorithm.DDA);
                            IEnumerable<ILocatableObject> posTargets = user.Map.QueryScreen(user);
                            var possibleTargets =
             from I in posTargets
             where (I is Entity && ((Entity)I).Health > 0)
             select I;
                            if (possibleTargets.Count() > 0)
                                foreach (Entity _obj in possibleTargets)
                                {
                                    if (!ila.InLine(_obj.X, _obj.Y))
                                        continue;
                                    if (ValidTarget(user, _obj))
                                    {
                                        int dmg = Calculations.Damage.MeleeDamage(user, _obj, spell);
                                        Targ T = new Targ(_obj, dmg);
                                        if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                                        {
                                            T.Dmg = (int)(T.Dmg * 1.5);
                                            T.ActivationType = 4;
                                        }
                                        if (packet.PositionX == _obj.X && packet.PositionY == _obj.Y && user is Player)
                                        {
                                            var p = user as Player;
                                            var tm = Native.timeGetTime() - _obj.LastJump;
                                            if (tm <250) 
                                             Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, p.Name +" possibly aimbotting! Unlikely hit within "+ tm+" ms!"));
                                            if (tm < 50)
                                            {

                                                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, p.Name + " Kicked for aimbotting!"));
                                                p.Disconnect(false);
                                                return;
                                            }
                                        }
                                        SpellTargets.Add(T);
                                    }
                                }

                            break;
                        }
                    #endregion
                    #region Circle
                    case 1010://lightning tao
                    case 1120://fc
                    case 1125://volc
                    case 3090://pervade
                    case 5001://speed
                    case 8030://arrows
                    case 7013://flame shower
                    case 30011://small ice circle
                    case 30012://large ice circle
                    case 10360:
                    case 10361:
                    case 10392:
                    case 10308:
                        {
                            nextSpellDelay = 2800;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            IEnumerable<ILocatableObject> posTargets = user.Map.QueryScreen(user);
                            var possibleTargets =
                                     from I in posTargets
                                     where (I is Entity && ((Entity)I).Alive && Calculations.Movement.GetDistance(user.X, user.Y, (ushort)I.Location.X, (ushort)I.Location.Y) < spell.Range)
                                     select I;
                            if (possibleTargets.Count() < 1)
                                break;
                            foreach (Entity role in possibleTargets)
                            {
                                if (role == null)
                                    continue;
                                if (!ValidTarget(user, role))
                                    continue;
                                if(role.UID == user.UID)
                                continue;

                                int dmg = 0; 
                                Targ T = new Targ(role, dmg);
                                if (spell.ID == 8030 || spell.ID == 10308 || spell.ID == 7013 || spell.ID > 10360)
                                {
                                    T.Dmg = Calculations.Damage.ArcherDamage(spell, user, role); if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                                    {
                                        T.Dmg = (int)(T.Dmg * 1.5);
                                        T.ActivationType = 4;
                                    }
                                }
                                else
                                {
                                    T.ActivationType = 0;
                                    T.Dmg = Calculations.Damage.MagicDamage(spell, user, role);
                                    if (Calculations.Damage.PercentSuccess(user.Penetration / 100))
                                    {
                                        T.Dmg = (int)(T.Dmg * (user.Penetration / 100 + 1));
                                        T.ActivationType = 2;
                                    }
                                }
                                SpellTargets.Add(T);
                            }
                            break;
                        }
                    #endregion;
                    #region Buffs
                    case 1075://invis
                        {
                            if (NativeBuffRefused(user, Target, spell)) return;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            Entity.AttachStatus(Target, StatusType.Hidden, spell.Power % 1000, spell.Duration);  
                            Target.AddEffect1(Core.Enum.Effect1.PartiallyInvisible, spell.Duration * 1000, true);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 1085://Accuracy
                        {
                            if (NativeBuffRefused(user, Target, spell)) return;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            Entity.AttachStatus(Target, StatusType.Hitrate, spell.Power % 1000, spell.Duration);  
                            Target.AddEffect1(Core.Enum.Effect1.StarOfAccuracy, spell.Duration * 1000, true);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 1090://magic Shield
                        {
                            if (NativeBuffRefused(user, Target, spell)) return;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            Entity.AttachStatus(Target, StatusType.Defense1, spell.Power % 1000, spell.Duration);  
                            Target.AddEffect1(Core.Enum.Effect1.Shield, spell.Duration * 1000, true);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 1095://stigma
                        {
                            if (NativeBuffRefused(user, Target, spell)) return;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            Entity.AttachStatus(Target, StatusType.Attack, spell.Power % 1000, spell.Duration);                            
                            Target.AddEffect1(Core.Enum.Effect1.Stig, spell.Duration * 1000, true);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 30000://azure shield
                        {
                            if (!(Target is Player) || !Target.Alive || spell.NativeStatusData0 <= 0 ||
                                !Calculations.Damage.CanUseSkill(spell, user) || !Calculations.Damage.TakeCost(spell, user))
                                return;
                            Target.CastAzure(spell);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 10395://tyrant aura
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);

                            if (user is Player)
                            {
                                var role = user as Player;
                                var auraTeam = role.Team;
                                if (auraTeam != null)
                                {
                                    foreach (Player p in auraTeam.Members)
                                    {
                                        if (Calculations.Movement.Distance(user, p) > 18)
                                            continue;
                                        p.AttachStatus(StatusType.TyrantAura, spell.Power % 1000, spell.Duration);
                                        p.AddEffect2(Core.Enum.Effect2.TyrantAura, spell.Duration * 1000);
                                        ToSend.AddTarget(p.UID, 0, true);
                                    }
                                    if (Calculations.Movement.Distance(user, auraTeam.Leader) < 18)
                                    {
                                        auraTeam.Leader.AttachStatus(StatusType.TyrantAura, spell.Power % 1000, spell.Duration);
                                        auraTeam.Leader.AddEffect2(Core.Enum.Effect2.TyrantAura, spell.Duration * 1000);
                                        ToSend.AddTarget(auraTeam.Leader.UID, 0, true);
                                    }
                                }
                            }
                            else
                            {
                                Entity.AttachStatus(Target, StatusType.TyrantAura, spell.Power % 1000, spell.Duration);
                                Target.AddEffect2(Core.Enum.Effect2.TyrantAura, spell.Duration * 1000, true);
                                ToSend.AddTarget(Target.UID, 0, true);
                            }
                            
                            break;
                        }
                    case 10410://fend aura
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;                           
                            Calculations.Damage.TakeCost(spell, user);
                            if (user is Player)
                            {
                                var role = user as Player;
                                var auraTeam = role.Team;
                                if (auraTeam != null)
                                {
                                    foreach (Player p in auraTeam.Members)
                                    {
                                        if (Calculations.Movement.Distance(user, p) > 18)
                                            continue;
                                        p.AttachStatus(StatusType.FendAura, spell.Power % 1000, spell.Duration);
                                        p.AddEffect2(Core.Enum.Effect2.FendAura, spell.Duration * 1000);
                                        ToSend.AddTarget(p.UID, 0, true);
                                    }
                                    if (Calculations.Movement.Distance(user, auraTeam.Leader) < 18)
                                    {
                                        auraTeam.Leader.AttachStatus(StatusType.FendAura, spell.Power % 1000, spell.Duration);
                                        auraTeam.Leader.AddEffect2(Core.Enum.Effect2.FendAura, spell.Duration * 1000);
                                        ToSend.AddTarget(auraTeam.Leader.UID, 0, true);
                                    }
                                }
                            }
                            else
                            {
                                Entity.AttachStatus(Target, StatusType.FendAura, spell.Power % 1000, spell.Duration);
                                Target.AddEffect2(Core.Enum.Effect2.FendAura, spell.Duration * 1000, true);
                                ToSend.AddTarget(Target.UID, 0, true);
                            }                            
                            break;
                        }
                    case 10420://metal
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Entity.AttachStatus(Target, StatusType.MetalAura, spell.Power % 1000, spell.Duration);  
                            Calculations.Damage.TakeCost(spell, user);
                            Target.AddEffect2(Core.Enum.Effect2.MetalAura, spell.Duration * 1000, true);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 10421://wood
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Entity.AttachStatus(Target, StatusType.WoodAura, spell.Power % 1000, spell.Duration);  
                            Calculations.Damage.TakeCost(spell, user);
                            Target.AddEffect2(Core.Enum.Effect2.WoodAura, spell.Duration * 1000, true);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 10422://water
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Entity.AttachStatus(Target, StatusType.WaterAura, spell.Power % 1000, spell.Duration);  
                            Calculations.Damage.TakeCost(spell, user);
                            Target.AddEffect2(Core.Enum.Effect2.WaterAura, spell.Duration * 1000, true);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 10423://fire
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Entity.AttachStatus(Target, StatusType.FireAura, spell.Power % 1000, spell.Duration);  
                            Calculations.Damage.TakeCost(spell, user);
                            Target.AddEffect2(Core.Enum.Effect2.FireAura, spell.Duration * 1000, true);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 10424://earth
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Entity.AttachStatus(Target, StatusType.EarthAura, spell.Power % 1000, spell.Duration); 
                            Calculations.Damage.TakeCost(spell, user);
                            Target.AddEffect2(Core.Enum.Effect2.EarthAura, spell.Duration * 1000, true);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 10470://shield block 
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            ToSend.AddTarget(Target.UID, 0, true);
                            break;
                        }
                    case 10425://tranqulity
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            Target.RemoveFlag1(Core.Enum.Effect1.Poisoned);
                            Target.RemoveFlag2(Core.Enum.Effect2.Shackled);
                            Target.RemoveFlag1(Core.Enum.Effect1.NoPotion);
                            ToSend.AddTarget(Target.UID, 1, true);
                            break;
                        }
                    case 10405://shackle
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            if (Target != user)
                            {
                                if (Kernel.RandomNext(1, 100) > 50)
                                {
                                    ToSend.AddTarget(Target.UID, 1, true);
                                    Target.AddEffect2(Core.Enum.Effect2.Shackled, spell.Power * 1000, true);
                                }
                                else
                                    ToSend.AddTarget(Target.UID, 0, false);
                            }
                            break;
                        }
                    #endregion
                    #region Fly
                    case 8002:
                        {
                            if (Kernel.CQMAP.ContainsKey(user.MapID))
                            {
                                if (Kernel.CQMAP[user.MapID].ContainsFlag(MapTypeFlags.WingDisable))
                                    return;
                            }
                            if (user.MapID == 2060)
                                return;
                            if (!user.ContainsFlag1(Effect1.StartXp))
                                break;
                            user.RemoveFlag1(Core.Enum.Effect1.StartXp);
                            (user as Player).XP = 0;
                            user.AddEffect1(Core.Enum.Effect1.Fly, 40000);
                            ToSend.AddTarget(user.UID, 0);
                            break;
                        }
                    case 8003:
                        {
                            if (user.MapID == 2060)
                                return;
                            if (Kernel.CQMAP.ContainsKey(user.MapID))
                            {
                                if (Kernel.CQMAP[user.MapID].ContainsFlag(MapTypeFlags.WingDisable))
                                    return;
                            }
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            user.AddEffect1(Effect1.Fly, 40000, true);
                            ToSend.AddTarget(user.UID, 0);
                            break;
                        }
                    #endregion
                    #region Ninja
                    case 6001:
                        {
                            ushort fogX = Target == user ? packet.PositionX : Target.X, fogY = Target == user ? packet.PositionY : Target.Y;
                            if (Calculations.Movement.GetDistance(user.X, user.Y, fogX, fogY) > spell.Distance ||
                                !Calculations.Damage.CanUseSkill(spell, user)) return;
                            bool fogPaid = false;
                            foreach (var role in user.Map.QueryScreen(user).OfType<Entity>().ToArray())
                            {
                                var beast = role as Monster; // a boss would lose half of its life every 3 seconds
                                if (role is SOB || beast != null && beast.Boss || !ValidTarget(user, role) || role.ContainsFlag1(Effect1.Fly) ||
                                    Calculations.Movement.GetDistance(fogX, fogY, role.X, role.Y) > spell.Range) continue;
                                if (spell.Power <= 30000 || role.ContainsFlag1(Effect1.Poisoned)) continue;
                                if (!fogPaid && !Calculations.Damage.TakeCost(spell, user)) return;
                                fogPaid = true;
                                uint first = ToxicLoss(role.Health, 10, role.Detoxication);
                                if (StartToxicFog(role, spell.Power - 30000)) SpellTargets.Add(new Targ(role, (int)first));
                            }
                            break;
                        }
                    case 6000:
                        {
                            if (Calculations.Movement.GetDistance(user.X, user.Y, Target.X, Target.Y) > spell.Distance)
                                return;
                            if (Target.ContainsFlag1(Effect1.Fly))
                                return;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);                          
                            if (!ValidTarget(user, Target))
                                return;
                            int dmg = Calculations.Damage.MeleeDamage(user, Target, spell);
                            Targ T = new Targ(Target, dmg);
                            if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                            {
                                T.Dmg = (int)(T.Dmg * 1.5);
                                T.ActivationType = 4;
                            }
                            SpellTargets.Add(T);
                            break;
                        }
                    case 6002:
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            if (!ValidTarget(user, Target))
                                break;
                            if (!Calculations.Damage.TakeCost(spell, user)) return;
                            Targ T = new Targ(Target, spell.Level * 100, true);

                            if (Calculations.Damage.PercentSuccess(Math.Max(30, Math.Min(90, Math.Max(0, user.Level - Target.Level)))))
                                Target.AddEffect1(Effect1.Confused, spell.Level + 2* 5000, true);
                            else
                            {
                                T.Dmg = 0;
                                T.Hit = false;
                            }
                            SpellTargets.Add(T);
                            break;
                        }
                    case 6004:
                          if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            if (!ValidTarget(user, Target) || !Target.ContainsFlag1(Effect1.Fly))
                                break;
                            if (!Calculations.Damage.TakeCost(spell, user)) return;
                            if (Calculations.Damage.PercentSuccess(75))
                            {
                                Target.RemoveFlag1(Effect1.Fly);
                                int dmg = Calculations.Damage.MeleeDamage(user, Target, spell);
                                SpellTargets.Add(new Targ(Target, dmg, true));
                            }
                            else
                                SpellTargets.Add(new Targ(Target, 0, false));

                        break;
                    #endregion
                    #region Riding
                    case 7001:
                        {
                            Player role = user as Player;
                            if (role == null)
                                break;
                            if (role.Map is NpcServices.MonthlyRoom)
                            { role.SendSystemMsg("You cannot mount in Monthly PK."); break; }
                            if (role.Equipment.Steed == null)
                            { if (role.UsesNative5987Game) role.SendSystemMsg("Please equip a steed first."); break; }
                            if (role.ContainsFlag1(Effect1.Riding))
                            {
                                role.RemoveFlag1(Effect1.Riding);
                                break;
                            }
                            if (role.Stamina < 100)
                            { if (role.UsesNative5987Game) role.SendSystemMsg("You need 100 stamina to mount, you have {0}.", role.Stamina); break; }
                            role.Stamina -= 100;
                            role.Vigor = role.MaxVigor;
                            if (role.MapID == 1039 && role.Equipment.Steed.Plus < 6)
                                break;
                            role.Send(Packet.SteedVigor.Create(role.Vigor));
                            role.AddFlag1(Effect1.Riding);
                            ToSend.AddTarget(role.UID, 0);
                            break;
                        }
                    #endregion
                    #region KineticSpark, BladeFlurry, DaggerStorm
                    case 11590: // only from ProcessMeleeAttack: the throw fragments
                        {
                            if (caller5987 == null || !ValidTarget(user, Target)) return;
                            SparkTargets(caller5987, Target, spell, SpellTargets);
                            nextSpellDelay = (uint)Kernel.RandomNext(800, 1000); // the pace of the throw it replaces
                            break;
                        }
                    case 11610:
                        {
                            if (caller5987 == null) return;
                            var onPlayers = spell.AgainstPlayers();
                            foreach (var role in user.Map.QueryScreen(user).OfType<Entity>().ToArray())
                            {
                                // Canyon ProcessBombAsync 1093 and 4670: range + the size of both.
                                if (Calculations.Movement.Distance(user, role) > spell.Range + 2 || role.ContainsFlag1(Effect1.Fly) ||
                                    !ValidTarget(user, role)) continue;
                                SpellTargets.Add(KnifeHit(caller5987, role, role is Player || role is AI ? onPlayers : spell, 0));
                            }
                            nextSpellDelay = (uint)spell.NativeColdTime;
                            break;
                        }
                    case 11600:
                        if (caller5987 != null) CastDaggerStorm(caller5987, spell, packet.PositionX, packet.PositionY);
                        return;
                    #endregion
                    #region Mortal Wound
                    // Canyon ProcessAttackAsync 677: one target, also one that flies (only Twofold Blades refuse it).
                    case 11660:
                        {
                            if (caller5987 == null) return;
                            // Canyon CheckConditionAsync rejects these casts before LaunchAsync spends Focus.
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                            { RefuseKnife(caller5987, spellID, "You do not have enough stamina."); return; }
                            if (!Target.Alive || ((Target is Player || Target is AI) && Target.UID != user.UID &&
                                (Kernel.NoPkMap.Contains(user.Map.ID) ||
                                 (Kernel.CQMAP.ContainsKey(user.MapID) && Kernel.CQMAP[user.MapID].ContainsFlag(MapTypeFlags.PkDisable)))))
                            { RefuseKnife(caller5987, spellID, "You cannot attack this target."); return; }
                            if (!ValidTarget(user, Target))
                            {
                                // Canyon 660-663 runs after even a failed ProcessAttackAsync.
                                caller5987.ConsumeFocus();
                                RefuseKnife(caller5987, spellID, "You cannot attack this target.");
                                return;
                            }
                            if (!Calculations.Damage.TakeCost(spell, user))
                            { RefuseKnife(caller5987, spellID, "You do not have enough stamina."); return; }
                            Targ T = new Targ(Target, Calculations.Damage.MeleeDamage(user, Target, spell));
                            if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                            {
                                T.Dmg = (int)(T.Dmg * 1.5);
                                T.ActivationType = 4;
                            }
                            SpellTargets.Add(T);
                            break;
                        }
                    #endregion
                    #region Archer
                    case 10313:
                        {
                            var bow = caller5987.Equipment.WeaponR;
                            var arrows = caller5987.Equipment.ActiveWeaponL;
                            if (!StarTarget(Target) || Target.Map != user.Map ||
                                !ValidTarget(user, Target) || bow == null || bow.StaticID / 1000 != 500 ||
                                !Calculations.Damage.CanUseSkill(spell, user) || arrows == null ||
                                !Calculations.Items.IsArrow(arrows.StaticID) || arrows.CurrentDura < spell.UseArrows)
                            {
                                global::Albetros.Game.Handler.PlayJournal.Write(caller5987, "skill_refused", "id=10313 reason=invalid target or requirements");
                                return;
                            }
                            if (starAim == null)
                            {
                                // AttackThread re-enters through normal validation after the intone.
                                var startMap = user.Map;
                                var startX = user.X;
                                var startY = user.Y;
                                var ready = DateTime.Now.AddMilliseconds(spell.NativeIntone);
                                caller5987.NextAttack = ready;
                                caller5987.AttackPacket = packet;
                                caller5987.StarArrowAim = victim => victim == Target && user.Map == startMap &&
                                    user.X == startX && user.Y == startY && DateTime.Now >= ready;
                                return;
                            }
                            if (!starAim(Target))
                            {
                                global::Albetros.Game.Handler.PlayJournal.Write(caller5987, "skill_refused", "id=10313 reason=aim interrupted");
                                return;
                            }
                            goto case 8000;
                        }
                    case 8000:
                    case 9991:
                    case 7012:
                    case 7015:
                    case 7017:
                    case 1320:
                        {
                            if (spellID == 10313)
                            {
                                if (!Calculations.Damage.TakeCost(spell, user)) return;
                                if (!Calculations.Damage.PercentSuccess(spell.Percent))
                                {
                                    SpellTargets.Add(new Targ(Target, 0, false));
                                    break;
                                }
                            }
                            else
                            {
                                if (!Calculations.Damage.CanUseSkill(spell, user)) return;
                                Calculations.Damage.TakeCost(spell, user);
                            }
                            int dmg = Calculations.Damage.ArcherDamage(spell, user, Target);
                            Targ T = new Targ(Target, dmg);
                            if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                            {
                                T.Dmg = (int)(T.Dmg * 1.5);
                                T.ActivationType = 4;
                            }
                            if (spellID == 1320)
                                Target.AddEffect1(Effect1.Confused, 5000);
                            SpellTargets.Add(T);
                            break;
                        }

                    #endregion
                    #region FOH
                    case 1165:
                    case 7014:
                        {
                            nextSpellDelay = 1000;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            Calculations.Attack.Targeting.Sector sector = new Calculations.Attack.Targeting.Sector(user.X, user.Y, packet.PositionX, packet.PositionY);
                            sector.Arrange(spell.Sector, spell.Distance);
                            IEnumerable<ILocatableObject> posTargets = user.Map.QueryScreen(user);
                            var possibleTargets =
                              from I in posTargets
                              where (I is Entity && ((Entity)I).Alive)
                              select I;
                            if (possibleTargets.Count() < 1)
                                return;
                            foreach (Entity role in possibleTargets)
                            {
                                if (role == null)
                                    continue;
                                if (!sector.Inside(role.X, role.Y))
                                    continue;
                                if (!ValidTarget(user, role))
                                    continue;
                                int dmg = Calculations.Damage.MagicDamage(spell, user, role);
                                Targ T = new Targ(role, dmg);
                                if (Calculations.Damage.PercentSuccess(user.Penetration / 100))
                                {
                                    T.Dmg = (int)(T.Dmg * (user.Penetration / 100 + 1));
                                    T.ActivationType = 4;
                                }
                                SpellTargets.Add(T);
                            }


                            break;
                        }
                    #endregion
                    #region Scatter
                    case 8001:
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            Calculations.Attack.Targeting.Sector sector = new Calculations.Attack.Targeting.Sector(user.X, user.Y, packet.PositionX, packet.PositionY);
                            sector.Arrange(spell.Sector, spell.Distance);
                            IEnumerable<ILocatableObject> posTargets = user.Map.QueryScreen(user);
                            var possibleTargets =
                              from I in posTargets
                              where (I is Entity && ((Entity)I).Alive && sector.Inside(I.Location.X, I.Location.Y))
                              select I;
                            if (possibleTargets.Count() < 1)
                                return;
                            foreach (Entity role in possibleTargets)
                            {
                                if (role == null)
                                    continue;
                                if (!sector.Inside(role.X, role.Y))
                                    continue;
                                if (!ValidTarget(user, role))
                                    continue;
                                int dmg = Calculations.Damage.ArcherDamage(spell, user, role);
                                Targ T = new Targ(role, dmg);
                                if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                                {
                                    T.Dmg = (int)(T.Dmg * 1.5);
                                    T.ActivationType = 4;
                                }
                                SpellTargets.Add(T);
                            }
                            nextSpellDelay = 1000;
                            if (user is Player)
                                (user as Player).AttackPacket = null;
                            break;
                        }
                    #endregion
                    #region Weapon Skills
                    #region Single Target
                    case 10490:
                        {
                            if (!ValidTarget(user, Target))
                                break;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);

                            bool crit = Calculations.Damage.PercentSuccess(user.CriticalChance);
                            Targ T = new Targ(Target, 0);
                            T.Dmg = Math.Max( 1,Calculations.Damage.MeleeDamage(user, Target, spell) / 3);
                            if (crit)
                            { T.Dmg = (int)(T.Dmg * 1.5); T.ActivationType = 4; }                           
                            SpellTargets.Add(T);
                            T.Dmg = Math.Max(1, Calculations.Damage.MeleeDamage(user, Target, spell) / 3);
                            if (crit)
                            { T.Dmg = (int)(T.Dmg * 1.5); T.ActivationType = 4; }
                            SpellTargets.Add(T);
                            T.Dmg = Math.Max(1, Calculations.Damage.MeleeDamage(user, Target, spell) / 3);
                            if (crit)
                            { T.Dmg = (int)(T.Dmg * 1.5); T.ActivationType = 4; }
                            SpellTargets.Add(T);

                            if (user is Player)
                            {
                                packet.Action = InteractAction.Attack;
                                packet.MagicLevel = 0;
                                packet.MagicType = 0;
                                packet.ActivationType = 0;
                                packet.ActivationValue = 0;
                                (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(900,1300));
                                if (user.ContainsFlag1(Effect1.Cyclone))
                                    (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(300, 400));
                                (user as Player).AttackPacket = packet;
                            }

                            break;
                        }
                    case 10363:
                    case  10364:
                    case 1290:
                    case 5030:
                    case 5040:
                    case 7000:
                    case 7010:
                    case 7030:
                    case 7040:
                    case 30010:
                        {
                            if (!ValidTarget(user, Target))
                                break;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            int dmg = Calculations.Damage.MeleeDamage(user, Target, spell);
                            Targ T = new Targ(Target, dmg);
                            if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                            {
                                T.Dmg = (int)(T.Dmg * 1.5);
                                T.ActivationType = 4;
                            }
                            if (user is Player)
                            {
                                if (spellID == 30010)
                                {
                                    user.AddEffect1(Effect1.IceBlock, 1000);
                                    (user as Player).AttackPacket = null;
                                }
                                if (spellID == 10364)
                                {
                                    user.AddEffect1(Effect1.Dazed, 3000); 
                                    (user as Player).AttackPacket = null; }                             
                                packet.Action = InteractAction.Attack;
                                packet.MagicLevel = 0;
                                packet.MagicType = 0;
                                packet.ActivationType = 0;
                                packet.ActivationValue = 0;
                                (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(900, 1300));
                                if (user.ContainsFlag1(Effect1.Cyclone))
                                    (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(300, 500));
                                (user as Player).AttackPacket = packet;
                            }
                            SpellTargets.Add(T);
                            break;
                        }
                    #endregion

                    #region Vortex
                    case 6012:
                        {
                            nextSpellDelay = 1500;
                            packet.PositionX = user.X;
                            packet.PositionY = user.Y;
                            if (!user.ContainsFlag1(Effect1.Vortex)&& user is Player)
                            {
                                var p = user as Player;
                                p.AttackPacket = null;
                                return;
                            }
                            IEnumerable<ILocatableObject> posTargets = user.Map.QueryScreen(user);
                            var possibleTargets =
                              from I in posTargets
                              where (I is Entity && ((Entity)I).Alive && Calculations.Movement.GetDistance(user.X, user.Y, (ushort)I.Location.X, (ushort)I.Location.Y) < spell.Distance)
                              select I;
                            if (possibleTargets.Count() < 1)
                                return;
                            foreach (Entity role in possibleTargets)
                            {
                                if (role == null)
                                    continue;
                                if (!ValidTarget(user, role))
                                    continue;
                                if (role.ContainsFlag1(Effect1.Fly))
                                    continue;
                                int dmg = Calculations.Damage.MeleeDamage(user, role, spell);
                                Targ T = new Targ(role, dmg);
                                if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                                {
                                    T.Dmg = (int)(T.Dmg * 1.5);
                                    T.ActivationType = 4;
                                }
                                if (user is Player)
                                {
                                    var p = user as Player;
                                    packet.Damage = 6012;
                                    packet.TargetId = 0;
                                    p.AttackPacket = packet;
                                }
                                SpellTargets.Add(T);
                            }
                            break;
                        }
                    #endregion
                    #region Circle
                    case 10315:
                        {
                            if (!Calculations.Damage.CanUseSkill(spell, user) || !Calculations.Damage.TakeCost(spell, user)) return;
                            foreach (var role in user.Map.QueryScreen(user).OfType<Entity>().ToArray())
                            {
                                if (role == user || !role.Alive || role.ContainsFlag1(Effect1.Fly) ||
                                    Calculations.Movement.Distance(user, role) > spell.Range || !ValidTarget(user, role)) continue;
                                int damage = Calculations.Damage.MeleeDamage(user, role, spell);
                                var hit = new Targ(role, damage);
                                if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                                {
                                    hit.Dmg = (int)(damage * 1.5);
                                    hit.ActivationType = 4;
                                }
                                SpellTargets.Add(hit);
                            }
                            break;
                        }
                    case 5010:
                    case 7020:
                    case 10415:
                    case 1115://herc
                        {
                            nextSpellDelay = 990;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                                return;
                            Calculations.Damage.TakeCost(spell, user);
                            if (spell.ID == 10415)
                            {
                                ToSend.TargetX = 6;
                                ToSend.TargetY = 0;
                            }
                            nextSpellDelay = 2000;
                            IEnumerable<ILocatableObject> posTargets = user.Map.QueryScreen(user);
                            var possibleTargets =
                              from I in posTargets
                              where (I is Entity && ((Entity)I).Alive && Calculations.Movement.GetDistance(user.X, user.Y, (ushort)I.Location.X, (ushort)I.Location.Y) < spell.Distance)
                              select I;
                            if (possibleTargets.Count() < 1)
                                return;
                            foreach (Entity role in possibleTargets)
                            {
                                if (role == null)
                                    continue;
                                if (!ValidTarget(user, role))
                                    continue;
                                if (role.ContainsFlag1(Effect1.Fly))
                                    continue;
                                if (role.UID == user.UID)
                                    continue;
                                int dmg = Calculations.Damage.MeleeDamage(user, role, spell);
                                Targ T = new Targ(role, dmg);
                                if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                                {
                                    T.Dmg = (int)(T.Dmg * 1.5);
                                    T.ActivationType = 4;
                                }
                                if (user is Player)
                                {
                                    packet.Action = InteractAction.Attack;
                                    packet.MagicLevel = 0;
                                    packet.MagicType = 0;
                                    packet.ActivationType = 0;
                                    packet.ActivationValue = 0;
                                    (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(900, 1300));
                                    if (user.ContainsFlag1(Effect1.Cyclone))
                                        (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(300, 500));
                                    (user as Player).AttackPacket = packet;
                                }
                                SpellTargets.Add(T);
                            }
                            break;
                        }
                    #endregion
                    // Canyon ProcessDispatchXpAsync, DISPATCHXP_NUMBER: 20 XP for every other living member of the team nearby.
                    case 1040:
                        {
                            var caller = user as Player;
                            if (caller == null || !user.ContainsFlag1(Effect1.StartXp)) break;
                            user.RemoveFlag1(Effect1.StartXp);
                            caller.XP = 0;
                            // MagicEffect.ini [10400] has only an effect "OfTarget": with nobody in the list the client showed nothing.
                            ToSend.AddTarget(user.UID, 0);
                            var callersTeam = caller.Team; if (callersTeam == null) break;
                            foreach (var member in callersTeam.All)
                            {
                                if (member == null || member == caller || !member.Alive || member.Map != caller.Map ||
                                    Calculations.Movement.GetDistance(user.X, user.Y, member.X, member.Y) > 36) continue;
                                if (!member.ContainsFlag1(Effect1.StartXp) && !member.ContainsFlag3(Effect3.BladeFlurry))
                                {
                                    member.XP = (byte)Math.Min(100, member.XP + 20);
                                    if (member.XP >= 100) member.AddEffect1(Effect1.StartXp, 20000);
                                }
                                ToSend.AddTarget(member.UID, 20);
                            }
                            break;
                        }
                    #region XpSpell (Self)
                    case 1015:
                    case 1020:
                    case 1025:
                    case 1110:
                    case 6010:
                    case 6011:
                    case 10390:
                        {
                            if (!user.ContainsFlag1(Effect1.StartXp))
                                break;
                            user.RemoveFlag1(Core.Enum.Effect1.StartXp);                           
                            if (user is Player)
                            {
                                Player role = user as Player;
                                role.XP = 0;
                                if (spell.ID == 6011)
                                    role.AddEffect1(Effect1.FatalStrike, 60000);
                                else
                                {
                                    if (!role.KoSpellActive)
                                        role.KoCount = 0;
                                    if (spell.ID == 1110)
                                    {
                                        role.ActiveXpSkill = 1110;
                                        role.AddFlag1(Effect1.Cyclone);
                                        role.CycloneStarted = Native.timeGetTime();
                                        role.CycloneDuration = 15000; role.KoCount = 0;
                                    }
                                    else if (spell.ID == 6010)
                                    {
                                        packet.Damage = 6012;
                                        packet.TargetId = 0;
                                        role.AttackPacket = packet;
                                        role.AddEffect1(Effect1.Vortex, 20000); role.ActiveXpSkill = 6012; role.KoCount = 0;
                                    }
                                    else if (spell.ID == 10390)
                                    { role.AddEffect2(Effect2.Oblivion, 22000); role.ActiveXpSkill = 10390; }
                                    else if (spell.ID == 1025)
                                    {
                                        role.ActiveXpSkill = 1025;
                                        role.AddFlag1(Effect1.Superman);
                                        role.SupermanStarted = Native.timeGetTime();
                                        role.SupermanDuration = 15000; role.KoCount = 0;
                                    }
                                    else if (spell.ID == 1015)
                                    {
                                        role.AddEffect1(Effect1.StarOfAccuracy, 30000);
                                    }
                                    else if (spell.ID == 1020)
                                    {
                                        role.AddEffect1(Effect1.Shield, 30000);
                                    }

                                    role.KoStarted = Native.timeGetTime();
                                }
                            }
                            break;
                        }
                    #endregion 
                    #region Arc
                    case 11650:
                    case 1250:
                    case 5050:
                    case 5020:
                    case 1300:
                        {
                            bool wave = spellID == 11650;
                            if (!Calculations.Damage.CanUseSkill(spell, user))
                            {
                                if (wave) RefuseKnife(caller5987, spellID, "You do not have enough stamina.");
                                return;
                            }
                            int dx = packet.PositionX - user.X, dy = packet.PositionY - user.Y;
                            if (wave && (caller5987 == null || (dx == 0 && dy == 0)))
                            { RefuseKnife(caller5987, spellID, "Aim beside yourself."); return; }
                            if (!Calculations.Damage.TakeCost(spell, user) && wave)
                            { RefuseKnife(caller5987, spellID, "You do not have enough stamina."); return; }
                            Calculations.Attack.Targeting.Sector sector = new Calculations.Attack.Targeting.Sector(user.X, user.Y, packet.PositionX, packet.PositionY);
                            sector.Arrange(spell.Sector, spell.Range);
                            var possibleTargets =
              from I in user.Map.QueryScreen(user)
              where (I is Entity && (I as Entity).Health > 0)
              select I;
                            // One pass only. Count living candidates and retain at most 12 decision samples.
                            int waveSeen=0, waveOutside=0, waveInvalid=0, waveFlying=0, waveAccepted=0;
                            var waveTrace=wave ? new System.Text.StringBuilder(192) : null;
                            if (!wave && possibleTargets.Count() < 1)
                                return;
                            foreach (ILocatableObject _obj in possibleTargets)
                            {
                                Entity role = _obj as Entity;
                                if (role == null)
                                    continue;
                                if (wave)
                                {
                                    waveSeen++;
                                    string reason;
                                    if (!WaveHit(dx, dy, role.X - user.X, role.Y - user.Y, spell.Distance + 2))
                                    { waveOutside++; reason="WaveHit"; }
                                    else if (!ValidTarget(user, role)) { waveInvalid++; reason="ValidTarget"; }
                                    else if (role.ContainsFlag1(Effect1.Fly)) { waveFlying++; reason="Fly"; }
                                    else { waveAccepted++; reason="accepted"; }
                                    if (waveSeen <= 12 || role.UID == packet.TargetId)
                                        waveTrace.Append(' ').Append(role.UID).Append('=').Append(reason);
                                    if (reason != "accepted") continue;
                                }
                                else if (!sector.Inside(role.X, role.Y) || !ValidTarget(user, role) || role.ContainsFlag1(Effect1.Fly))
                                    continue;
                                int dmg = Calculations.Damage.MeleeDamage(user, role, spell);
                                Targ T = new Targ(role, dmg);
                                if (Calculations.Damage.PercentSuccess(user.CriticalChance))
                                {
                                    T.Dmg = (int)(T.Dmg * 1.5);
                                    T.ActivationType = 4;
                                } 
                                if (!wave && user is Player)
                                {
                                    packet.Action = InteractAction.Attack;
                                    packet.MagicLevel = 0;
                                    packet.MagicType = 0;
                                    packet.ActivationType = 0;
                                    packet.ActivationValue = 0;
                                    (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(900, 1300));
                                    if (user.ContainsFlag1(Effect1.Cyclone))
                                        (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(300, 500));
                                    (user as Player).AttackPacket = packet;
                                }
                                SpellTargets.Add(T);
                            }
                            if (wave)
                                global::Albetros.Game.Handler.PlayJournal.Write(caller5987, "blistering_wave",
                                    "id=11650 target="+packet.TargetId+" aim="+packet.PositionX+","+packet.PositionY+
                                    " possibleTargets="+waveSeen+" WaveHit="+waveOutside+" ValidTarget="+waveInvalid+
                                    " Fly="+waveFlying+" accepted="+waveAccepted+" samples:"+waveTrace);
                            break;
                        }
                    #endregion
                    #endregion
                    // Golem 1270 and every other change of the shape. The original has the rows, but had no code for them.
                    default:
                        {
                            if (spell.Sort != SpellSort.Specials)
                            {
                                RefuseEmptySpell(caller5987);
                                return;
                            }
                            var changer = user as Player;
                            if (changer == null) return;
                            changer.AttackPacket = null;
                            Structures.MonsterInfo form;
                            if (Target != user || !changer.Alive || changer.Transformation != 0 || changer.ContainsFlag1(Effect1.Fly) ||
                                spell.Duration <= 0 || !Kernel.BaseMonsters.TryGetValue(spell.Power, out form) || !Player.ShapeUsable(form) ||
                                !Calculations.Damage.CanUseSkill(spell, user) || !Calculations.Damage.TakeCost(spell, user)) return;
                            if (spell.NeedXP == 1)
                            {
                                changer.RemoveFlag1(Effect1.StartXp);
                                changer.XP = 0;
                            }
                            ToSend.AddTarget(changer.UID, 0);
                            changer.SendToScreen(ToSend, true);
                            changer.BeginShape(form, spell.Duration);
                            changer.NextAttack = DateTime.Now.AddMilliseconds(nextSpellDelay);
                            changer.SkillExp(spellID, 1); // one for each use, as in Canyon (AWARDEXP_BY_TIMES)
                            return;
                        }
                }
                ulong expGain = 0, skillGain = 0, weaponGain = 0;
                var struck = new HashSet<uint>();
                // Canyon LaunchAsync 660: every skill uses the focus up, only a buff (sort 6) does not. All damage is counted by now.
                if (caller5987 != null && spell.Sort != SpellSort.XP) caller5987.ConsumeFocus();

                if (SpellTargets.Count > 0)
                    foreach (Targ t in SpellTargets.ToArray())
                    {

                        //Check tournaments for skill hits
                        if (user is Player)
                        {
                            Player p1 = user as Player;
                            var elimination = p1.Event as Handlers.Events.EliminationMatch;
                            if (elimination != null && t.Who is Player)
                            {
                                if (spellID != 10313 || t.Hit) elimination.Hit(p1, (Player)t.Who);
                                ToSend.AddTarget(t.Who.UID, (uint)t.Dmg, true, t.ActivationType, t.ActivationValue);
                                continue;
                            }

                        }


                        if (t.Hit && TryCounterKill(t.Who, user))
                        {
                            if (!user.Alive) break;
                            continue;
                        }
                        if (spellID == 10313 && t.Hit)
                        {
                            PushStarTarget(user, t.Who);
                            ToSend.TargetX = t.Who.X;
                            ToSend.TargetY = t.Who.Y;
                        }
                        if (t.Hit && t.Dmg > 0 && t.Who is Monster)
                        {
                            ulong earned = Calculations.Experience.GiveExp(t.Who, user as Player, (uint)t.Dmg);
                            expGain += earned;
                            skillGain += earned;
                            weaponGain += Math.Min(t.Who.Health, (uint)t.Dmg);
                        }
                        else if (t.Hit && t.Dmg > 0 && t.Who is SOB && !WarGate(t.Who))
                        {
                            uint levelAward;
                            uint earned = StructureHit(t.Who, (uint)t.Dmg, out levelAward);
                            expGain += levelAward;
                            skillGain += earned;
                            weaponGain += earned;
                        }
                        ToSend.AddTarget(t.Who.UID, (uint)t.Dmg, true, t.ActivationType, t.ActivationValue);
                        if (t.Hit)
                        {
                            uint gateAward = ApplyHit(packet, user, t.Who, (uint)t.Dmg, spell.ID + "/" + spell.Level, t.ActivationType == 4, false, struck);
                            skillGain += gateAward;
                            weaponGain += gateAward;
                        }
                        else
                            global::Albetros.Game.Handler.PlayJournal.Hit(user, t.Who, 0, t.Who.Health, spell.ID + "/" + spell.Level, false, false, true);
                    }
                if (EmptyTrace(ToSend.SpellID, ToSend.TargetCount))
                {
                    RefuseEmptySpell(caller5987);
                    return;
                }
                user.SendToScreen(ToSend, true);
                if (spellID == 10313 && Target is Player) ((Player)Target).UpdateBroadcastSet();
                foreach (Targ t in SpellTargets.ToArray()) GuildWar.ShowHealth(t.Who); // the frame of the skill comes after its hits
                if (user is Player)
                {
                    var r = user as Player;
                    if (expGain > 0 && user.Level < 140) r.GainExp(expGain);
                    if (spellID == 11590 || spellID == 30000) skillGain = 1; // Canyon AWARDEXP_BY_TIMES
                    if (skillGain > 0) r.SkillExp(spellID, (uint)Math.Min(skillGain, uint.MaxValue));
                    if (procWeapon != 0 && weaponGain > 0) r.ProfExp(procWeapon, (uint)Math.Min(weaponGain, uint.MaxValue));
                    if (user.ContainsFlag1(Effect1.Cyclone))
                        nextSpellDelay = 300;
                    if (user.ContainsFlag1(Effect1.Superman))
                        nextSpellDelay = 800;
                    r.NextAttack = DateTime.Now.AddMilliseconds(nextSpellDelay);

                    if (spellID == 10309 && (plainAttack || user.Map.ID == 1039))
                        r.AttackPacket = BoltRepeat(packet);
                    else if (spellID == 11590)
                        r.AttackPacket = BoltRepeat(packet);
                    else if (user.Map.ID == 1039)
                        (user as Player).AttackPacket = packet;
                    else if (!SpellTable.WeaponSpells.ContainsValue(spellID) && !KeepsWhirl(spellID, user.ContainsFlag1(Effect1.Vortex)))
                        r.AttackPacket = null;
                }
            }
            catch (Exception P) { Console.WriteLine(P); }
        }
                #endregion
        #region Process Archer
        public static void ProcessArcherAttack(Packet.InteractPacket packet, Entity user)
        {
            try
            {
                var targ = user.Map.Search<Entity>(packet.TargetId);
                if (targ == null)
                {
                    if (user is Player)
                        (user as Player).AttackPacket = null;
                    return;
                }
                //speed checks
                if (!targ.Alive)
                {
                    if (user is Player)
                        (user as Player).AttackPacket = null;
                    return;
                }
                if (!ValidTarget(user, targ))
                {
                    if (user is Player)
                        (user as Player).AttackPacket = null;
                    return;
                }
                if (user is Player)
                {
                    Player role = user as Player;
                    if (role.UsesNative5987Game)
                    {
                        if (!role.CanAcceptSessionInput() || !role.Alive || role.Equipment.WeaponR == null ||
                            Calculations.Movement.Distance(user, targ) > 15) { role.AttackPacket = null; return; }
                        if (role.Equipment.ActiveWeaponL == null || role.Equipment.ActiveWeaponL.CurrentDura == 0)
                        { role.ReloadArrows(); return; }
                        if (!Calculations.Items.IsArrow(role.Equipment.ActiveWeaponL.StaticID)) return;
                        if (role.MapID != 1039 && !role.TryConsumeNativeArrows(1)) return;
                    }
                    else
                    {
                    if (role.Equipment.ActiveWeaponL == null)
                    { role.ReloadArrows(); return; }
                    if (!Calculations.Items.IsArrow(role.Equipment.ActiveWeaponL.StaticID))
                        return;
                    if (role.Equipment.WeaponR == null)
                        return;
                    if (role.Equipment.ActiveWeaponL.CurrentDura < 1)
                    {
                        Structures.ItemInfo store = role.Equipment.ActiveWeaponL;
                        if (!store.Unequip(role) && role.UsesNative5987Game) return;
                        role.RemoveItem(store);
                        { role.ReloadArrows();  }
                    }
                    else if(role.MapID != 1039)
                    {
                        role.Equipment.ActiveWeaponL.CurrentDura -= 1;
                        user.Send(Packet.ItemInfoPacket.Create(role.Equipment.ActiveWeaponL, 3));
                    }                   
                    if (Calculations.Movement.Distance(user, targ) > 15)
                    { role.AttackPacket = null; return; }
                    }
                }
               

                uint dmg = (uint)Calculations.Damage.ArcherDamage(null, user, targ);

                bool rolledCritical = Calculations.Damage.PercentSuccess(user.CriticalChance);
                if (rolledCritical)
                {
                    dmg = (uint)(dmg * 1.5);
                    packet.ActivationType = 4;
                } 
                bool missed = !AccuracyCheck(user, targ);
                if (missed)
                {
                    packet.Action = InteractAction.Shoot;
                    dmg = 0;
                    packet.ActivationType = 0;
                    packet.ActivationValue = 0;
                }
                else if (user is Player) ((Player)user).ConsumeFocus(); // Canyon BattleSystem 253: a miss keeps it
                packet.Effect = dmg;
                targ.SendToScreen(packet, true);
                if (user is Player)
                {

                    packet.Action = InteractAction.Shoot;
                    packet.Effect = 0;
                    packet.ActivationType = 0;
                    packet.ActivationValue = 0;
                    (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(400, 650));
                    if (user.ContainsFlag1(Effect1.Cyclone))
                        (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(150, 350));
                    (user as Player).AttackPacket = packet;
                    if (dmg > 0)
                    {
                        if (targ is Monster)
                        {
                            (user as Player).ProfExp(500, Math.Min(targ.Health, dmg));
                            if (user.Level < 140)
                                (user as Player).GainExp(Calculations.Experience.GiveExp(targ, user as Player, dmg));
                        }
                        else if (targ is SOB && !WarGate(targ))
                        {
                            uint levelAward;
                            uint profDmg = StructureHit(targ, dmg, out levelAward);
                            if (profDmg > 0) ((Player)user).ProfExp(500, profDmg);
                            if (levelAward > 0 && user.Level < 140) ((Player)user).GainExp(levelAward);
                        }
                    }
                }
                if (TryCounterKill(targ, user)) return;
                if(dmg > 0)
                {
                    uint gateAward = ApplyHit(packet, user, targ, dmg, "shoot", rolledCritical, false);
                    if (gateAward > 0 && user is Player)
                    {
                        ((Player)user).ProfExp(500, gateAward);
                    }
                }
                else global::Albetros.Game.Handler.PlayJournal.Hit(user, targ, 0, targ.Health, "shoot", false, false, missed);
                //check arrows, reduce them?

            }

            catch { }
        }
        #endregion 
        private static bool UsesNativeKnife(Player player)
        {
            return player != null && player.UsesNative5987Game && player.Equipment.WeaponR != null &&
                player.Equipment.WeaponR.StaticID / 1000 == 613;
        }

        // Canyon CharacterBattle.GetAttackRange with Role.SizeAddition = 1 for both roles.
        internal static int KnifeRange(int right, int left)
        {
            int range = right > 0 && left > 0 ? (right + left) / 2 : Math.Max(1, Math.Max(right, left));
            return range + 2;
        }

        // X29-13 (owner, 29 Dec): normal melee on a moving player follows him. While he is out of reach the attack waits
        // without a hit, and it hits again once he is in reach. It ends on his death, another map, out of view or a step away.
        // Canyon BattleSystem.IsBattleMaintain ends it at once; how the 5987 client chases is [UNVERIFIED].
        internal const int PursuitRange = 18;
        internal static Player PursuedPlayer(Player attacker, Packet.InteractPacket? attack)
        {
            if (attacker == null || !attacker.UsesNative5987Game || !attacker.Alive || attacker.Map == null ||
                !attack.HasValue || attack.Value.Action != InteractAction.Attack || UsesNativeKnife(attacker)) return null;
            var target = attacker.Map.Search<Entity>(attack.Value.TargetId) as Player;
            return target != null && target.Alive && !object.ReferenceEquals(target, attacker) &&
                object.ReferenceEquals(target.Map, attacker.Map) &&
                Calculations.Movement.Distance(attacker, target) <= PursuitRange ? target : null;
        }

        // A step of the attacker keeps the attack only when it brings him closer to the player he follows.
        internal static bool KeepsPursuit(Player attacker, Packet.InteractPacket? attack, int before)
        {
            var target = PursuedPlayer(attacker, attack);
            return target != null && Calculations.Movement.Distance(attacker, target) < before;
        }

        #region Process Melee
        public static void ProcessMeleeAttack(Packet.InteractPacket packet, Entity user)
        {
            try
            {
                ushort wep1Type = 0;
                ushort wep2Type = 0;

                if (user.ContainsFlag1(Effect1.Vortex))
                    { CombatDiagnostic.Mark("VALIDATE", "vortex"); return; }
                var targ = user.Map.Search<Entity>(packet.TargetId);
                if (targ == null)
                {
                    CombatDiagnostic.Mark("VALIDATE", "target_not_found");
                    if (user is Player)
                        (user as Player).AttackPacket = null;
                    return;
                }
                //speed checks
                if (!targ.Alive)
                {
                    CombatDiagnostic.Mark("VALIDATE", "target_dead");
                    if (user is Player)
                        (user as Player).AttackPacket = null;
                    return;
                }
                // Only now: a target that is gone ends the attack without a word. In another shape he hits as that shape.
                if (user is Player && user.ContainsFlag2(Effect2.ChainBoltActive) && user.Skills.ContainsKey(10309) &&
                    !((Player)user).Shaped)
                {
                    packet.Action = InteractAction.MagicAttack;
                    packet.MagicType = 10309;
                    ProcessMagicAttack(packet, user, true);
                    return;
                }
                if (targ.ContainsFlag1(Effect1.Fly))
                    { CombatDiagnostic.Mark("VALIDATE", "target_flying"); return; }
                if (!ValidTarget(user, targ))
                {
                    CombatDiagnostic.Mark("VALIDATE", "valid_target_rejected");
                    if (user is Player)
                        (user as Player).AttackPacket = null;
                    return;
                }
                if (Environment.TickCount - targ.LastJump < 400)
                    { CombatDiagnostic.Mark("VALIDATE", "recent_target_jump"); return; }
                var dist = 2;
                uint dmg = 0;
                if (user is Player)
                {
                    Player attacker = user as Player;
                    if (attacker.Equipment.WeaponR != null)
                        if (Calculations.Items.IsTwoHand(attacker.Equipment.WeaponR.StaticID))
                            dist = 3;
                    if (UsesNativeKnife(attacker))
                    {
                        var right = attacker.Equipment.WeaponR;
                        var left = attacker.Equipment.ActiveWeaponL;
                        dist = KnifeRange(right.ItemtypeData.Value.AttackRange,
                            left != null && left.StaticID / 1000 == 613 ? left.ItemtypeData.Value.AttackRange : 0);
                    }
                    if (attacker.ContainsFlag1(Effect1.FatalStrike) && targ is Monster)
                    {
                        packet.Action = InteractAction.FatalStrike;
                        dist = 18;
                        user.FlashStep(targ.X, targ.Y);
                        //move us to target. Then attack
                    }
                    if (Calculations.Movement.Distance(user, targ) > dist)
                    {
                        CombatDiagnostic.Mark("VALIDATE", "out_of_range");
                        // X29-13: a player who steps out of reach is followed; the attack waits without a hit.
                        if (PursuedPlayer(attacker, attacker.AttackPacket) == null) attacker.AttackPacket = null;
                        return;
                    }
                    if (SparkFires(attacker))
                    {
                        packet.Action = InteractAction.MagicAttack;
                        packet.Effect = 0;
                        packet.MagicType = 11590;
                        ProcessMagicAttack(packet, user, true, 613);
                        return;
                    }
                    #region Right
                    // In another shape the weapon does no skill of its own (Canyon AutoSkillAttackAsync).
                    if (attacker.Equipment.WeaponR != null && !attacker.Shaped)
                    {
                        ushort subtype = (ushort)(attacker.Equipment.WeaponR.StaticID / 1000);
                        wep1Type = subtype;
                        if (subtype == 421)
                            subtype--;
                        if (SpellTable.WeaponSpells.ContainsKey(subtype))
                            subtype = SpellTable.WeaponSpells[subtype];
                        if (user.Skills.ContainsKey(subtype))
                        {
                            SpellInformation spell = SpellTable.SpellInformations[subtype][(byte)user.Skills[subtype].Level];
                            if (spell != null)
                                if (Calculations.Damage.PercentSuccess(spell.Percent))
                                {
                                    packet.MagicType = spell.ID;
                                    packet.MagicLevel = spell.Level;
                                    packet.Action = Core.Enum.InteractAction.MagicAttack;
                                    CombatDiagnostic.Mark("VALIDATE", "weapon_proc_magic_out_of_scope");
                                    ProcessMagicAttack(packet, user, false, wep1Type);
                                    return;
                                }
                        }
                    }
                    #endregion
                    #region Left
                    if (attacker.Equipment.ActiveWeaponL != null && !attacker.Shaped)
                    {
                        ushort subtype = (ushort)(attacker.Equipment.ActiveWeaponL.StaticID / 1000);
                        wep2Type = subtype;
                        if (subtype == 421)
                            subtype--;
                        if (SpellTable.WeaponSpells.ContainsKey(subtype))
                            subtype = SpellTable.WeaponSpells[subtype];
                        if (user.Skills.ContainsKey(subtype))
                        {
                            SpellInformation spell = SpellTable.SpellInformations[subtype][(byte)user.Skills[subtype].Level];
                            if (spell != null)
                                if (Calculations.Damage.PercentSuccess(spell.Percent * .7))
                                {
                                    packet.MagicType = spell.ID;
                                    packet.MagicLevel = spell.Level;
                                    packet.Action = Core.Enum.InteractAction.MagicAttack;
                                    CombatDiagnostic.Mark("VALIDATE", "weapon_proc_magic_out_of_scope");
                                    ProcessMagicAttack(packet, user, false, wep2Type);
                                    return;
                                }
                        }
                    }
                    #endregion
                }
                else if (user is Monster)
                {
                    Monster attacker = user as Monster;
                    if (Calculations.Movement.Distance(user, targ) > attacker.BaseMonster.AttackRange)
                        return;
                    //handle monster skills!
                }
                CombatDiagnostic.Mark("VALIDATE", targ is Monster ? "monster_melee_reached_formula" : "nonmonster_out_of_scope");
                dmg = (uint)Calculations.Damage.MeleeDamage(user, targ);
                CombatDiagnostic.Mark("CALC", "formula_damage", dmg);
                bool rolledCritical = Calculations.Damage.PercentSuccess(user.CriticalChance);
                if (rolledCritical)
                {
                    dmg = Common.MulDiv(dmg, 150, 100);
                    packet.ActivationType = 4;
                }
                CombatDiagnostic.Mark("CALC", "after_critical", dmg);

                bool missed = !AccuracyCheck(user, targ);
                if (missed)
                {
                    CombatDiagnostic.Mark("VALIDATE", "accuracy_miss");
                    packet.Action = InteractAction.Attack;
                    dmg = 0;
                    packet.ActivationType = 0;
                }
                else if (user is Player) ((Player)user).ConsumeFocus(); // Canyon BattleSystem 253: a miss keeps it
                CombatDiagnostic.Mark("CALC", "after_accuracy", dmg);
                packet.Effect = dmg;
                if (user.ContainsFlag1(Effect1.FatalStrike))
                    packet.Action = InteractAction.FatalStrike;
               
                CombatDiagnostic.Mark("TX", "melee_broadcast_begin");
                targ.SendToScreen(packet, true);
                CombatDiagnostic.Mark("TX", "melee_broadcast_returned");

                #region Player Rates/Attack lockon
                if (user is Player)
                {                   
                    (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(800, 1000));
                    if (user.ContainsFlag1(Effect1.Cyclone))
                        (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(300, 500));
                    if (user.ContainsFlag1(Effect1.Superman))
                        (user as Player).NextAttack = DateTime.Now.AddMilliseconds(Kernel.RandomNext(650, 850));
                    (user as Player).AttackPacket = packet;
                    if (dmg > 0) // the original took packet.Damage, only 16 bits, so a hit of 65536 gave no experience at all
                    {
                        if (targ is Monster)
                        {
                            if (user.Level < 140)
                            (user as Player).GainExp(Calculations.Experience.GiveExp(targ, user as Player, dmg));
                            (user as Player).ProfExp(wep1Type, Math.Min(targ.Health, dmg));

                            if (wep2Type != wep1Type && wep2Type != 0)
                                (user as Player).ProfExp(wep2Type, Math.Min(targ.Health, dmg));
                        }
                        else if (targ is SOB && !WarGate(targ))
                        {
                            uint levelAward;
                            uint profDmg = StructureHit(targ, dmg, out levelAward);
                            var fighter = (Player)user;
                            if (levelAward > 0 && user.Level < 140) fighter.GainExp(levelAward);
                            if (profDmg > 0 && wep1Type != 0) fighter.ProfExp(wep1Type, profDmg);
                            if (profDmg > 0 && wep2Type != 0 && wep2Type != wep1Type)
                                fighter.ProfExp(wep2Type, profDmg);
                        }
                    }
                }
                #endregion
                #region Counter Kill
                if (TryCounterKill(targ, user)) return;
                #endregion

                if (dmg > 0)
                {
                    uint gateAward = ApplyHit(packet, user, targ, dmg, "melee", rolledCritical, false);
                    if (gateAward > 0 && user is Player)
                    {
                        var fighter = (Player)user;
                        if (wep1Type != 0) fighter.ProfExp(wep1Type, gateAward);
                        if (wep2Type != 0 && wep2Type != wep1Type) fighter.ProfExp(wep2Type, gateAward);
                    }
                }
                else
                {
                    global::Albetros.Game.Handler.PlayJournal.Hit(user, targ, 0, targ.Health, "melee", false, false, missed);
                    CombatDiagnostic.Mark("APPLY", "zero_damage_no_apply");
                }
                return;
            }
            catch (Exception P) { CombatDiagnostic.Fault("APPLY", P); Console.WriteLine(P); }
        }
        #endregion 
        #region Execute Damage
        public static void DealDamage(Packet.InteractPacket packet, Entity attacker, Entity attacked, uint damage)
        {
            ApplyHit(packet, attacker, attacked, damage, "normal", false, false);
        }

        // Only closed gates return training. StructureExp gives no level experience on objectives.
        private static uint ApplyHit(Packet.InteractPacket packet, Entity attacker, Entity attacked, uint damage,
            string attack, bool critical, bool counter, HashSet<uint> struck = null)
        {
            var monthly = attacker.Map as NpcServices.MonthlyRoom;
            if (monthly != null || attacked.Map is NpcServices.MonthlyRoom)
            {
                if (!NpcServices.MonthlyTarget(monthly, attacker as Player, attacked as Player, true)) return 0;
                try { ApplyHitCore(packet, attacker, attacked, damage, attack, critical, counter); }
                finally { NpcServices.EndMonthlyHit(monthly); }
                return 0;
            }
            if (attacked is SOB && attacked.Map != null && GuildWar.IsObjective(attacked.Map.ID, attacked.UID))
            {
                bool open;
                uint training = 0;
                lock (GuildWar.RoundLock)
                {
                    open = GuildWar.IsOpenGate(attacked);
                    if (WarGate(attacked))
                    {
                        if (damage == 0 || !attacked.Alive) return 0;
                        if (struck != null && !struck.Add(attacked.UID) && open) return 0;
                        uint levelAward;
                        if (!open) training = StructureHit(attacked, damage, out levelAward);
                        var gate = (SOB)attacked;
                        uint before = gate.Health;
                        if (!gate.BrokenGate)
                        {
                            if (damage >= before) GuildWar.BreakGate(gate);
                            else gate.Health -= damage;
                        }
                        global::Albetros.Game.Handler.PlayJournal.Hit(attacker, gate, damage, before, attack, critical, counter, false);
                    }
                    else
                    {
                        if (!GuildWar.Running || GuildWar.Barred(attacker)) return 0;
                        if (attacker is Player) GuildWar.TellGuildless((Player)attacker, DateTime.Now);
                        ApplyHitCore(packet, attacker, attacked, damage, attack, critical, counter);
                    }
                    GuildWar.ShowHealth(attacked);
                }
                if (open && damage > 0 && attacker is Player) GuildWar.FillCircle((Player)attacker);
                return training;
            }
            ApplyHitCore(packet, attacker, attacked, damage, attack, critical, counter);
            return 0;
        }

        // BN1 (owner, 26 Dec): who hits or kills a player on the Guild War map keeps the name colour, war or not. A blue name from another map runs out by itself.
        internal static void GiveBlueName(Entity attacker, int time)
        {
            if (attacker.Map is NpcServices.MonthlyRoom) return;
            if (attacker.Map != null && attacker.Map.ID == 1038) return;
            // X29-12 (owner, 29 Dec): PvP in jail 6000 and 6001 gives no new flashing blue name. PK points and a name the
            // attacker already has stay as they are.
            if (attacker.Map != null && (attacker.Map.ID == 6000 || attacker.Map.ID == 6001)) return;
            attacker.AddEffect1(Effect1.BlueName, time);
        }

        private static void ApplyHitCore(Packet.InteractPacket packet, Entity attacker, Entity attacked, uint damage,
            string attack, bool critical, bool counter)
        {
            try
            {
                CombatDiagnostic.Health(attacker, attacked, "entry_hp", damage);
                if (!attacked.Alive)
                    { CombatDiagnostic.Mark("APPLY", "target_no_longer_alive"); return; }
                if (attacked is Player && attacked.ContainsFlag2(Effect2.AzureShield))
                    damage = attacked.AbsorbAzure(damage);
                uint before = attacked.Health;
                if (attacked.Health > damage)
                {
                    attacked.Health -= damage; // the original cut it to 16 bits, so a hit above 65535 did almost nothing
                    CombatDiagnostic.Health(attacker, attacked, "nonlethal_hp_after", damage);
                    global::Albetros.Game.Handler.PlayJournal.Hit(attacker, attacked, damage, before, attack, critical, counter, false);
                    if (attacker is Player)
                    {
                        Player role = attacker as Player;
                        if (role.QualifierMatch != null)
                        {
                            if (role.QualifierMatch.Player1 == role)
                            {
                                role.QualifierMatch.Player1Damage += (int)damage;
                                role.QualifierMatch.Player1.Send(role.QualifierMatch);
                                role.QualifierMatch.Player2.Send(role.QualifierMatch);
                            }
                            else if (role.QualifierMatch.Player2 == role)
                            {
                                role.QualifierMatch.Player2Damage += (int)damage;
                                role.QualifierMatch.Player1.Send(role.QualifierMatch);
                                role.QualifierMatch.Player2.Send(role.QualifierMatch);
                            }
                        }
                        if (attacked is Monster && IsGuard(attacked as Monster))
                            role.AddEffect1(Effect1.BlueName, 10000);
                        else if (attacked is Player)
                            if (!attacked.ContainsFlag1(Effect1.BlueName) && !attacked.ContainsFlag1(Effect1.BlackName))
                                GiveBlueName(role, 10000);
                        if (attacked is SOB)
                        {
                            SOB sobatk = attacked as SOB;
                            if (role.Guild != null && attacker.Map.ID == 1038 && GuildWar.Running)
                            {

                                switch (sobatk.UID)
                                {
                                    case 6700://pole 
                                        GuildWar.RecordDamage(role.Guild, damage, false);
                                        GuildWar.PayHit(role, damage);
                                        break;
                                }
                            }
                        }
                    }
                }
                else
                {
                    var qualifier = attacker is Player ? ((Player)attacker).QualifierMatch : null;
                    if (qualifier != null && ((qualifier.Player1 == attacker && qualifier.Player2 == attacked) ||
                                              (qualifier.Player2 == attacker && qualifier.Player1 == attacked)))
                    {
                        qualifier.Destroy((Player)attacker);
                        global::Albetros.Game.Handler.PlayJournal.Hit(attacker, attacked, damage, before, attack, critical, counter, false);
                        return;
                    }
                    if (attacked is Monster && IsGuard(attacked as Monster))
                        attacker.AddEffect1(Effect1.BlueName, 10000);
                    int guildPoints = 0;
                    short pkPoints = 0; // decided by the names before the death, given after it
                    if (attacker is Player)
                    {
                        Player role = attacker as Player;
                        if (attacked.UID == packet.TargetId && attacked is Monster && !role.ContainsFlag1(Effect1.Vortex))
                            role.AttackPacket = null;
                        if (attacked is SOB)
                        {
                            SOB sobatk = attacked as SOB;
                            #region CTF sobs
                            if (Kernel.CaptureTheFlag != null && attacker.Map.ID == 2060)
                            {
                                switch (sobatk.UID)
                                {
                                    case 10001://red alive
                                        if (Kernel.CaptureTheFlag == null)
                                            return;
                                        if (!Kernel.CaptureTheFlag.Red.FlagAtBase)
                                            return;
                                        if (Kernel.CaptureTheFlag.Red.Members.Contains(role))
                                            return;
                                        role.RemoveFlag1(Effect1.Cyclone);
                                        role.AddFlag2(Effect2.CaryingFlag);
                                        role.CaptureFlagOwner = Capture_The_Flag.TeamType.Red;
                                        Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.Red.Flag, true);
                                        break;
                                    case 10002://blue alive
                                        if (Kernel.CaptureTheFlag == null)
                                            return;
                                        if (!Kernel.CaptureTheFlag.Blue.FlagAtBase)
                                            return;
                                        if (Kernel.CaptureTheFlag.Blue.Members.Contains(role))
                                            return;
                                        role.RemoveFlag1(Effect1.Cyclone);
                                        role.AddFlag2(Effect2.CaryingFlag);
                                        role.CaptureFlagOwner = Capture_The_Flag.TeamType.Blue;
                                        Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.Blue.Flag, true);
                                        break;
                                    case 10003://white alive
                                        if (Kernel.CaptureTheFlag == null)
                                            return;
                                        if (!Kernel.CaptureTheFlag.White.FlagAtBase)
                                            return;
                                        if (Kernel.CaptureTheFlag.White.Members.Contains(role))
                                            return;
                                        role.RemoveFlag1(Effect1.Cyclone);
                                        role.AddFlag2(Effect2.CaryingFlag);
                                        role.CaptureFlagOwner = Capture_The_Flag.TeamType.White;
                                        Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.White.Flag, true);
                                        break;
                                    case 10004: //black alive   
                                        if (Kernel.CaptureTheFlag == null)
                                            return;
                                        if (!Kernel.CaptureTheFlag.Black.FlagAtBase)
                                            return;
                                        if (Kernel.CaptureTheFlag.Black.Members.Contains(role))
                                            return;
                                        role.RemoveFlag1(Effect1.Cyclone);
                                        role.AddFlag2(Effect2.CaryingFlag);
                                        role.CaptureFlagOwner = Capture_The_Flag.TeamType.Black;
                                        Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.Black.Flag, true);
                                        break;
                                    case 10011://red ground
                                        if (Kernel.CaptureTheFlag == null)
                                            return;
                                        if (Kernel.CaptureTheFlag.Red.Members.Contains(role))
                                        {
                                            Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.Red.GroundFlag, true);
                                            Kernel.CaptureTheFlag.Red.DelayedActions.RemoveAction(DelayedActionType.ReturnFlag);
                                            Kernel.CaptureTheFlag.Red.DelayedActions.AddAction(DelayedActionType.ReturnFlag, Kernel.CaptureTheFlag.Red.ReturnFlag, 10000);
                                        }
                                        else
                                        {
                                            role.RemoveFlag1(Effect1.Cyclone);
                                            role.CaptureFlagOwner = Capture_The_Flag.TeamType.Red;
                                            Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.Red.GroundFlag, true);
                                            role.AddFlag2(Effect2.CaryingFlag);
                                        }
                                        break;
                                    case 10012://blue ground
                                        if (Kernel.CaptureTheFlag == null)
                                            return;
                                        if (Kernel.CaptureTheFlag.Blue.Members.Contains(role))
                                        {
                                            Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.Blue.GroundFlag, true);
                                            Kernel.CaptureTheFlag.Blue.DelayedActions.RemoveAction(DelayedActionType.ReturnFlag);
                                            Kernel.CaptureTheFlag.Blue.DelayedActions.AddAction(DelayedActionType.ReturnFlag, Kernel.CaptureTheFlag.Blue.ReturnFlag, 10000);
                                        }
                                        else
                                        {
                                            role.RemoveFlag1(Effect1.Cyclone);
                                            role.CaptureFlagOwner = Capture_The_Flag.TeamType.Blue;
                                            Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.Blue.GroundFlag, true);
                                            role.AddFlag2(Effect2.CaryingFlag);
                                        }
                                        break;
                                    case 10013://white ground
                                        if (Kernel.CaptureTheFlag == null)
                                            return;
                                        if (Kernel.CaptureTheFlag.White.Members.Contains(role))
                                        {
                                            Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.White.GroundFlag, true);
                                            Kernel.CaptureTheFlag.White.DelayedActions.RemoveAction(DelayedActionType.ReturnFlag);
                                            Kernel.CaptureTheFlag.White.DelayedActions.AddAction(DelayedActionType.ReturnFlag, Kernel.CaptureTheFlag.White.ReturnFlag, 10000);
                                        }
                                        else
                                        {
                                            role.RemoveFlag1(Effect1.Cyclone);
                                            role.CaptureFlagOwner = Capture_The_Flag.TeamType.White;
                                            Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.White.GroundFlag, true);
                                            role.AddFlag2(Effect2.CaryingFlag);
                                        }
                                        break;
                                    case 10014: //black ground
                                        if (Kernel.CaptureTheFlag == null)
                                            return;
                                        if (Kernel.CaptureTheFlag.Black.Members.Contains(role))
                                        {
                                            Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.Black.GroundFlag, true);
                                            Kernel.CaptureTheFlag.Black.DelayedActions.RemoveAction(DelayedActionType.ReturnFlag);
                                            Kernel.CaptureTheFlag.Black.DelayedActions.AddAction(DelayedActionType.ReturnFlag, Kernel.CaptureTheFlag.Black.ReturnFlag, 10000);
                                        }
                                        else
                                        {
                                            role.RemoveFlag1(Effect1.Cyclone);
                                            role.CaptureFlagOwner = Capture_The_Flag.TeamType.Black;
                                            Kernel.CaptureTheFlag.Map.Remove(Kernel.CaptureTheFlag.Black.GroundFlag, true);
                                            role.AddFlag2(Effect2.CaryingFlag);
                                        }
                                        break;
                                }
                            }
                            #endregion
                            #region GuildWar Sobs
                            if (attacker.Map.ID == 1038 && GuildWar.Running && sobatk.UID == 6700)
                            {
                                if (role.Guild != null) GuildWar.RecordDamage(role.Guild, damage, true);
                                GuildWar.RoundEnd();
                            }
                            #endregion
                        }
                        else if (!role.ContainsFlag3(Effect3.BladeFlurry)) // Canyon Character 1289: no new circle in these 45 seconds
                            role.XP++;
                        if (attacked is Player)
                        {  
                            var victim = (Player)attacked;
                            Structures.MapStatus zone;
                            if (role.UID != victim.UID && !(role.Map is NpcServices.MonthlyRoom) &&
                                !role.InEventFight && !victim.InEventFight && !Kernel.FreePk.Contains(role.Map.ID) &&
                                Kernel.CQMAP.TryGetValue(role.MapID, out zone))
                                guildPoints = Structures.GuildAttr.BattleDonation(role.Level - victim.Level, zone.Type);
                            if (!(role.Map is NpcServices.MonthlyRoom) && !role.InEventFight && !((Player)attacked).InEventFight && !attacked.ContainsFlag1(Effect1.BlueName) && !attacked.ContainsFlag1(Effect1.BlackName))
                            {
                                GiveBlueName(role, 20000);
                                pkPoints = 10;//reduce based on enemies and such
                                if (attacked.ContainsFlag1(Effect1.RedName))
                                    pkPoints = 3;
                                if (Kernel.FreePk.Contains(attacker.Map.ID))
                                    pkPoints = 0;
                            }
                            if (attacked.ContainsFlag2(Effect2.CaryingFlag))
                            {
                                attacked.RemoveFlag2(Effect2.CaryingFlag);
                                if (attacked.Map.ID == 2060 && Kernel.CaptureTheFlag != null)
                                {
                                    switch ((attacked as Player).CaptureFlagOwner)
                                    {
                                        case Capture_The_Flag.TeamType.Red:
                                            {
                                                SOB drop = Kernel.CaptureTheFlag.Red.GroundFlag;
                                                drop.X = attacked.X;
                                                drop.Y = attacked.Y;
                                                drop.Health = drop.MaxHealth;
                                                Kernel.CaptureTheFlag.Map.Insert(drop);
                                                //TODO DELAYED ACTION
                                                break;
                                            }
                                        case Capture_The_Flag.TeamType.Blue:
                                            {
                                                SOB drop = Kernel.CaptureTheFlag.Blue.GroundFlag;
                                                drop.X = attacked.X;
                                                drop.Y = attacked.Y;
                                                drop.Health = drop.MaxHealth;
                                                Kernel.CaptureTheFlag.Map.Insert(drop);
                                                break;
                                            }
                                        case Capture_The_Flag.TeamType.White:
                                            {
                                                SOB drop = Kernel.CaptureTheFlag.White.GroundFlag;
                                                drop.X = attacked.X;
                                                drop.Y = attacked.Y;
                                                drop.Health = drop.MaxHealth;
                                                Kernel.CaptureTheFlag.Map.Insert(drop);
                                                break;
                                            }
                                        case Capture_The_Flag.TeamType.Black:
                                            {
                                                SOB drop = Kernel.CaptureTheFlag.Black.GroundFlag;
                                                drop.X = attacked.X;
                                                drop.Y = attacked.Y;
                                                drop.Health = drop.MaxHealth;
                                                Kernel.CaptureTheFlag.Map.Insert(drop);
                                                break;
                                            }
                                    }
                                }
                            }
                        }
                        if (role.KoSpellActive)
                        {
                            role.KoCount++;
                            switch (role.ActiveXpSkill)
                            {
                                case 1110:
                                    if (role.CycloneStarted + role.CycloneDuration - Native.timeGetTime() < 25000)
                                        role.CycloneDuration += 750;
                                    break;
                                case 1025:
                                    if (role.SupermanStarted + role.SupermanDuration - Native.timeGetTime() < 25000)
                                        role.SupermanDuration += 700;
                                    break;
                                case 10390:
                                    if (role.KoCount >= 30)
                                        role.OblivionEnd();
                                    break;
                            }
                        }
                    }
                    attacked.Health = 0;
                    global::Albetros.Game.Handler.PlayJournal.Hit(attacker, attacked, damage, before, attack, critical, counter, false);
                    CombatDiagnostic.Health(attacker, attacked, "lethal_hp_after", damage);
                    var hunter = attacker as Player;
                    ulong expBefore = hunter == null ? 0 : hunter.Experience; int levelBefore = hunter == null ? 0 : hunter.Level;
                    ushort deathX = attacked.X, deathY = attacked.Y;
                    attacked.Kill(attacker);
                    if (hunter != null && pkPoints != 0) hunter.PkPoints += pkPoints;
                    if (guildPoints != 0)
                    {
                        hunter.GuildAttribute.RecordBattle(guildPoints);
                        ((Player)attacked).GuildAttribute.RecordBattle(-guildPoints);
                    }
                    global::Albetros.Game.Handler.PlayJournal.Write(hunter ?? attacked as Player, hunter == null ? "died" : "kill",
                        hunter == null ? "damage=" + damage : "target=" + attacked.UID + " damage=" + damage + " exp=" + expBefore + "->" +
                        hunter.Experience + " level=" + levelBefore + "->" + hunter.Level);
                    CombatDiagnostic.Health(attacker, attacked, "kill_returned_hp", damage);
                    Packet.InteractPacket killpack = new Packet.InteractPacket
                    {
                        Action = InteractAction.Kill,
                        SenderId = attacker.UID,
                        TargetId = attacked.UID,
                        PositionX = deathX,
                        PositionY = deathY,
                        Effect = 1
                    };
                    if (attacker is Player && (attacker as Player).KoSpellActive)
                        killpack.KoCount = (ushort)(attacker as Player).KoCount;
                    attacker.SendToScreen(killpack, true);
                    //User has killed someone inside an event
                    if (attacker is Player)
                    {
                        Player role = attacker as Player; if (role.Event != null)
                        {
                            //Change handling based on event type (EG: Deathmatch doesn't require teams)
                            switch (role.Tournament)
                            {
                                case TournamentType.TeamDeathmatch:
                                    {
                                        if (role.EventTeam != null)
                                        {
                                            (role.EventTeam as Handlers.Events.TDM.Team).Score++;
                                            role.Event.WinConditions(role.EventTeam);
                                            if (role.EventTeam != null)
                                            {
                                                var targ = attacked as Player;
                                                targ.SendMessage("SYSTEM", role.Name, "You have been slain. You will be auto revived in 5 seconds", 0xffffff, ChatType.Center);
                                                targ.DelayedActions.AddAction(DelayedActionType.AutoRevive, targ.ReviveNOCHECKS, 5000);
                                            }
                                        }
                                        break;
                                    }
                            }
                        }
                    }
                }
            }
            catch { CombatDiagnostic.Mark("APPLY", "existing_catch"); }
        }
        #endregion
        #region Target Checks
        public static bool IsGuard(Monster who)
        {
            try { return who.BaseMonster.Mesh == 900; }
            catch { return false; }
        }

        internal const PkMode PkRevenge = (PkMode)4, PkGuild = (PkMode)5; // as the 5987 client counts them
        public static bool ValidTarget(Entity attacker, Entity attacked)
        {
            try
            {
                if (attacker.Map is NpcServices.MonthlyRoom || attacked.Map is NpcServices.MonthlyRoom)
                    return NpcServices.MonthlyTarget(attacker.Map as NpcServices.MonthlyRoom, attacker as Player, attacked as Player, false);
                if (!GuildWar.Running && attacked.UID == 6700 && attacked is SOB && attacked.Map != null && GuildWar.IsObjective(attacked.Map.ID, attacked.UID))
                    return false;
                if (attacker.UID == attacked.UID)
                    return false;

                if (!attacked.FinishedLogin)
                    return false;

                if (!attacked.Alive)
                    return false;

                if (attacker is Player)
                {
                    var main = attacker as Player;
                bool ctfOpposingPlayer = false;
                    
                    if (attacker.Map.ID == 2060)
                    {
                        if (attacked is Player)
                        {
                            var minor = attacked as Player; 
                            if (main.CtfTeam == minor.CtfTeam)
                                return false;
                            if (Kernel.CQMAP.ContainsKey(attacker.MapID))
                        {
                            if (Kernel.CQMAP[attacker.MapID].ContainsFlag(MapTypeFlags.PkDisable))
                                return false;
                            ctfOpposingPlayer = true;
                        }  
                        }
                        else if (attacked is SOB)
                        {
                            var minor = attacked as SOB;
                            if (main.CtfTeam == null || main.CtfTeam.Flag == minor)
                                return false;
                            // CTF flags must obey the same map attack-disable gates as CTF players.
                            if (Kernel.NoPkMap.Contains(attacker.Map.ID))
                                return false;
                            if (Kernel.CQMAP.ContainsKey(attacker.MapID) &&
                                Kernel.CQMAP[attacker.MapID].ContainsFlag(MapTypeFlags.PkDisable))
                                return false;
                        }
                    }
                    if (attacked is Player || attacked is AI)
                    {                       
                        if (attacked.StatusSet.ContainsKey(StatusType.ReviveProtection))
                            return false;
                        if (Kernel.NoPkMap.Contains(attacker.Map.ID))
                            return false;
                        var minor = attacked as Player;
                        // AI has no Player tournament/team state. Preserve legacy deny outcomes
                        // without throwing NullReferenceException into the per-hit catch.
                        if (minor == null)
                            return main.Tournament != TournamentType.TeamDeathmatch && main.AttackMode == PkMode.Pk;
                        #region Tournament Checks
                        if (main.Tournament != TournamentType.None)
                        {
                            switch(main.Tournament)
                            {
                                case TournamentType.TeamDeathmatch:
                                    //Both are in a team and the team is the same. NO HITTING TEAMMATES!
                                    if(minor.EventTeam != null && main.EventTeam != null && main.EventTeam == minor.EventTeam)
                                        return false;
                                    break;
                            }
                        }
                        #endregion
                        if (ctfOpposingPlayer) return true;
                    switch (main.AttackMode)
                        {
                            case PkMode.Pk:
                                {
                                    return true;
                                }
                            case PkMode.Capture:
                                {
                                    if (minor.ContainsFlag1(Effect1.BlueName) || minor.ContainsFlag1(Effect1.BlackName))
                                        return true;
                                    break;
                                }
                            case PkMode.Peace:
                                {
                                    return false;
                                }
                            // The original of 2011 knew four modes; the 5987 client also has Revenge and Guild.
                            case PkRevenge:
                                {
                                    return main.Enemies.ContainsKey(minor.UID);
                                }
                            case PkGuild:
                                {
                                    var own = main.GuildId == 0 ? null : GuildManager.GetGuild(main.MasterGuildId);
                                    return own != null && minor.GuildId != 0 && own.IsEnemied(minor.GuildId);
                                }
                            case PkMode.Team:
                                {
                                    var canPk = true;

                                    var mainTeam = main.Team; if (mainTeam != null && mainTeam == minor.Team) canPk = false;
                                    if (main.GetFriend(minor.UID) != null) canPk = false;
                                    if (main.Spouse == minor.Name) canPk = false;

                                    if (main.GuildId != 0)
                                    {
                                        if (main.MasterGuildId == minor.MasterGuildId) canPk = false;
                                        else
                                        {
                                            var guild = GuildManager.GetGuild(main.MasterGuildId);
                                            if (guild != null)
                                            {
                                                if (guild.IsAllied(minor.GuildId)) canPk = false;
                                            }
                                        }
                                    }

                                    return canPk;
                                }
                        }

                        return false;
                    }

                    if (attacked is Monster)
                    {
                        var minor = attacked as Monster;
                        if (IsGuard(minor)) return main.AttackMode == PkMode.Pk;
                        return true;
                    }

                    if (attacked is SOB)
                    {
                        //Handle ctf and other sobs
                        var minor = attacked as SOB;
                        return attacker.Map.ID != 1038 || minor.UID != 6700 || !GuildWar.Barred(main);
                    }
                }
                else if (attacker is Monster)
                {
                    var main = attacker as Monster;
                    if (attacked is Player)
                    {
                        var minor = attacked as Player;
                        if (IsGuard(main))
                            if (minor.ContainsFlag1(Effect1.BlueName) || minor.ContainsFlag1(Effect1.BlackName))
                                return true;
                            else
                                return false;
                        return true;
                    }
                    if (attacked is Monster)
                    {
                        var minor = attacked as Monster;
                        if (IsGuard(main))
                            return !IsGuard(minor);
                        return IsGuard(minor);
                    }
                }
                else if (attacker is AI)
                    return true;
                Kernel.WriteLine("Oops! We have an unhandled return from Valid Pk Check!");
                Kernel.WriteLine("Throw a breakpoint please!");
                return false;
            }
            catch { return false; }
        }
        #endregion
        #region Accuracy
        public static bool AccuracyCheck(Entity attacker, Entity attacked)
        {
            try
            {
                const int DODGE = 30;
                double hitrate = 60;
                long dodge = -1;
                string kind = "other";
                if (attacker.ContainsFlag1(Effect1.Superman))
                {
                    TraceAccuracy(attacker, attacked, "superman", -1, 100, true);
                    return true;
                }
                if (attacked is Monster)
                {
                    Monster role = attacked as Monster;
                    if (role != null)
                    {
                        hitrate = Math.Min(100, Math.Max(0, 100 + 40 - DODGE - role.BaseMonster.Dodge / 4));
                        dodge = role.BaseMonster.Dodge; kind = "monster";
                    }
                }
                else if (attacked is Player)
                {
                    Player role = attacked as Player;
                    if (role != null)
                    {
                        hitrate = Math.Min(100, Math.Max(0, 100 + 40 - DODGE - (role.Dodge)));
                        dodge = role.Dodge; kind = "player";
                    }
                }
                else if (attacked is SOB)
                {
                    hitrate = 75; kind = "sob";
                }
                bool hit = Calculations.Damage.PercentSuccess(hitrate);
                TraceAccuracy(attacker, attacked, kind, dodge, hitrate, hit);
                return hit;
            }
            catch { return false; }
        }

        // D29-STAT diagnostics only (X29-03): the hit chance stays the original Albetros formula above. Codex found no proof
        // for adding Agility or worn accuracy on 5987, so this only shows the terms. One line per attacking player at most
        // every 30 seconds. Agility and worn accuracy are printed, not used.
        // The limiter keeps every unexpired timestamp: at most AccuracyTraceCapacity players are tracked, a new player beyond
        // that gets no line until a sweep (at most once per window, by one thread) removes entries older than the window.
        internal const long AccuracyTraceSeconds = 30;
        internal const int AccuracyTraceCapacity = 4096;
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<uint, long> accuracyTraceTicks =
            new System.Collections.Concurrent.ConcurrentDictionary<uint, long>();
        private static int accuracyTraceSize;
        private static long accuracyTraceSwept = long.MinValue;
        internal static bool AccuracyTraceDue(uint attacker, long tick)
        {
            long window = AccuracyTraceSeconds * System.Diagnostics.Stopwatch.Frequency;
            SweepAccuracyTrace(tick, window);
            for (;;)
            {
                long last;
                if (accuracyTraceTicks.TryGetValue(attacker, out last))
                {
                    if (tick - last < window) return false;
                    if (accuracyTraceTicks.TryUpdate(attacker, tick, last)) return true;
                    continue;
                }
                if (System.Threading.Interlocked.Increment(ref accuracyTraceSize) > AccuracyTraceCapacity)
                {
                    System.Threading.Interlocked.Decrement(ref accuracyTraceSize);
                    return false; // full: skip this line, never evict a recent entry
                }
                if (accuracyTraceTicks.TryAdd(attacker, tick)) return true;
                System.Threading.Interlocked.Decrement(ref accuracyTraceSize);
            }
        }
        private static void SweepAccuracyTrace(long tick, long window)
        {
            long swept = System.Threading.Interlocked.Read(ref accuracyTraceSwept);
            if (swept != long.MinValue && tick - swept < window) return;
            if (System.Threading.Interlocked.CompareExchange(ref accuracyTraceSwept, tick, swept) != swept) return;
            var entries = (System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<uint, long>>)accuracyTraceTicks;
            foreach (var pair in accuracyTraceTicks)
                if (tick - pair.Value >= window && entries.Remove(pair)) // removes only that exact timestamp
                    System.Threading.Interlocked.Decrement(ref accuracyTraceSize);
        }
        internal static string AccuracyTraceLine(Entity attacker, Entity attacked, string kind, long dodge, double hitrate, bool hit)
        {
            var striker = attacker as Player;
            return "HIT_CHANCE_TRACE attacker=" + attacker.UID +
                (striker == null ? string.Empty : " agility=" + striker.Agility + " gear_accuracy=" + striker.EquipmentAccuracy) +
                " target=" + (attacked == null ? 0 : attacked.UID) + " kind=" + kind + " dodge=" + dodge +
                " hitrate=" + hitrate.ToString(System.Globalization.CultureInfo.InvariantCulture) + " hit=" + (hit ? 1 : 0);
        }
        private static void TraceAccuracy(Entity attacker, Entity attacked, string kind, long dodge, double hitrate, bool hit)
        {
            try
            {
                CombatDiagnostic.Mark("VALIDATE", "accuracy_terms", (long)hitrate, dodge);
                if (!(attacker is Player) || !AccuracyTraceDue(attacker.UID, System.Diagnostics.Stopwatch.GetTimestamp())) return;
                Console.WriteLine(AccuracyTraceLine(attacker, attacked, kind, dodge, hitrate, hit));
            }
            catch { } // Telemetry must never change a gameplay outcome.
        }
        #endregion

        public struct Targ
        {
            public Targ(Entity target, int dmg, bool hit = true, uint activType = 0, uint activValue = 0)
            {
                Who = target;
                Dmg = dmg;
                Hit = hit;
                ActivationType = activType;
                ActivationValue = activValue;
            }
            public Entity Who;
            public int Dmg;
            public bool Hit;
            public uint ActivationType;
            public uint ActivationValue;
        } 
    }
}
