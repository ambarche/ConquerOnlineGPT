using System;
using System.Collections.Generic;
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
            try { if (current != null) Mark(stage, "exception:" + error.GetType().Name); }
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

}
