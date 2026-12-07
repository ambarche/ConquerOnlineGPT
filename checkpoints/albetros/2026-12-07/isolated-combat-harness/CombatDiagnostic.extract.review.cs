using System;
using System.Collections.Generic;
namespace Albetros.Game
{
    // Review-only observational instrumentation. No production activation route.
    internal static class CombatDiagnostic
    {
        internal const int MaxFrames = 32;
        internal const int MaxEvents = 1024;
        internal sealed class TraceEvent
        {
            internal readonly int Correlation;
            internal readonly long Tick;
            internal readonly string Stage, Reason;
            internal readonly long A, B;
            internal TraceEvent(int correlation, string stage, string reason, long a, long b)
            {
                Correlation = correlation; Tick = System.Diagnostics.Stopwatch.GetTimestamp();
                Stage = stage; Reason = reason; A = a; B = b;
            }
        }
        internal sealed class Run
        {
            internal readonly Player Actor;
            internal readonly long Deadline;
            internal readonly TraceEvent[] Events = new TraceEvent[MaxEvents];
            internal int Frames, Written, Dropped, Skipped, InFlight;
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
            internal Scope(Run owner, int correlation, Scope previous)
            { Owner = owner; Correlation = correlation; Previous = previous; }
        }
        private static Run active;
        [ThreadStatic] private static Scope current;

        // Deliberately no call sites: only a separately reviewed isolated harness may arm.
        internal static Run Arm(Player actor)
        {
            if (actor == null || !actor.UsesNative5987Game) return null;
            var run = new Run(actor);
            return System.Threading.Interlocked.CompareExchange(ref active, run, null) == null ? run : null;
        }
        internal static void Stop(Run run)
        {
            if (run != null) System.Threading.Interlocked.CompareExchange(ref active, null, run);
        }
        // Null means not stopped or not drained. The caller must not block game threads.
        internal static TraceEvent[] Snapshot(Run run)
        {
            if (run == null || Object.ReferenceEquals(System.Threading.Volatile.Read(ref active), run) ||
                System.Threading.Volatile.Read(ref run.InFlight) != 0) return null;
            var result = new List<TraceEvent>();
            foreach (var entry in run.Events) if (entry != null) result.Add(entry);
            return result.ToArray();
        }
        internal static Scope Begin(Player actor, byte[] frame)
        {
            Run run = null;
            bool entered = false;
            try
            {
                if (current != null)
                {
                    var suspended = new Scope(null, 0, current);
                    current = suspended; // Suppress all nested dispatch until its scope is restored.
                    return suspended;
                }
                run = System.Threading.Volatile.Read(ref active);
                if (run == null || !Object.ReferenceEquals(run.Actor, actor) ||
                    System.Diagnostics.Stopwatch.GetTimestamp() >= run.Deadline ||
                    !IsInteract(frame)) return null;
                System.Threading.Interlocked.Increment(ref run.InFlight); entered = true;
                if (!Object.ReferenceEquals(System.Threading.Volatile.Read(ref active), run)) return null;
                int id = System.Threading.Interlocked.Increment(ref run.Frames);
                if (id > MaxFrames)
                {
                    System.Threading.Interlocked.Increment(ref run.Skipped);
                    return null;
                }
                var scope = new Scope(run, id, null);
                current = scope; entered = false;
                Mark("RX", "header_observed", BitConverter.ToUInt16(frame, 0), frame.Length);
                return scope;
            }
            catch { return null; }
            finally { if (entered) System.Threading.Interlocked.Decrement(ref run.InFlight); }
        }
        internal static void End(Scope scope)
        {
            if (scope == null) return;
            current = scope.Previous;
            if (scope.Owner != null) System.Threading.Interlocked.Decrement(ref scope.Owner.InFlight);
        }
        private static bool IsInteract(byte[] frame)
        {
            // Existing common header only; no Native5987 payload fields are decoded.
            return frame != null && frame.Length >= 4 && BitConverter.ToUInt16(frame, 2) == 1022;
        }
        internal static void Mark(string stage, string reason, long a = 0, long b = 0)
        {
            try
            {
                var scope = current;
                if (scope == null || scope.Owner == null) return;
                var run = scope.Owner;
                if (!Object.ReferenceEquals(System.Threading.Volatile.Read(ref active), run) ||
                    System.Diagnostics.Stopwatch.GetTimestamp() >= run.Deadline) return;
                int index = System.Threading.Interlocked.Increment(ref run.Written) - 1;
                if (index >= MaxEvents)
                {
                    System.Threading.Interlocked.Increment(ref run.Dropped);
                    return;
                }
                System.Threading.Interlocked.Exchange(ref run.Events[index],
                    new TraceEvent(scope.Correlation, stage, reason, a, b));
            }
            catch { } // Telemetry must never alter an existing gameplay outcome.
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
