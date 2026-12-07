// REVIEW ONLY. Standalone synthetic fixture; never include in Game project.
// Pair only with the pinned, verbatim extracted CombatDiagnostic class.
// No game assembly, client, socket, database, or actual packet dispatch.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Linq;

namespace Albetros.Game
{
    internal class Entity { public uint Health; }
    internal sealed class Player : Entity { public bool UsesNative5987Game; }
    internal sealed class Monster : Entity { }

    internal static class CombatDiagnosticHarness
    {
        private const int WaitMs = 5000;
        // Existing common header only: inert local test input, not a wire packet.
        private static byte[] Header() { return new byte[] { 4, 0, 254, 3 }; }
        private static Player Native() { return new Player { UsesNative5987Game = true }; }
        private static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
        }
        private static CombatDiagnostic.Run Arm(Player p)
        {
            var run = CombatDiagnostic.Arm(p);
            Check(run != null, "arm");
            return run;
        }
        private static void Within(Player p, Action body)
        {
            var scope = CombatDiagnostic.Begin(p, Header());
            Check(scope != null && scope.Owner != null, "accepted scope");
            try { body(); }
            finally { CombatDiagnostic.End(scope); }
        }
        private static CombatDiagnostic.TraceEvent[] Drain(CombatDiagnostic.Run run)
        {
            CombatDiagnostic.Stop(run);
            var watch = Stopwatch.StartNew();
            do
            {
                var snapshot = CombatDiagnostic.Snapshot(run);
                if (snapshot != null) return snapshot;
                Thread.Sleep(5);
            } while (watch.ElapsedMilliseconds < WaitMs);
            throw new TimeoutException("diagnostic drain");
        }
        private static void Validate(CombatDiagnostic.TraceEvent[] events, CombatDiagnostic.Run run)
        {
            Check(events.Length <= CombatDiagnostic.MaxEvents, "event bound");
            var stages = new HashSet<string> { "RX", "DECODE", "VALIDATE", "CALC", "APPLY", "TX" };
            foreach (var group in events.GroupBy(e => e.Correlation))
            {
                Check(group.Key >= 1 && group.Key <= CombatDiagnostic.MaxFrames, "correlation bound");
                var entries = group.ToArray();
                Check(entries[0].Stage == "RX" && entries[0].Reason == "header_observed", "first event");
                Check(entries.Count(e => e.Stage == "RX" && e.Reason == "header_observed") == 1, "one RX");
                for (int i = 0; i < entries.Length; i++)
                {
                    Check(stages.Contains(entries[i].Stage), "known stage");
                    Check(!String.IsNullOrEmpty(entries[i].Reason), "reason");
                    Check(entries[i].Tick > 0, "monotonic timestamp");
                    if (i > 0) Check(entries[i].Tick >= entries[i-1].Tick, "per-correlation time");
                }
            }
            // Only called after all fixture threads have joined. Slot order is not global time order.
            Check(run.InFlight == 0, "drained");
        }
        private static void Inactive()
        {
            var p = Native();
            Check(CombatDiagnostic.Begin(p, Header()) == null, "inactive");
            CombatDiagnostic.Mark("CALC", "inactive");
            CombatDiagnostic.Wire(p, Header(), "inactive");
            CombatDiagnostic.Health(p, new Monster(), "inactive", 1);
            Check(CombatDiagnostic.Arm(null) == null, "null arm");
            Check(CombatDiagnostic.Arm(new Player()) == null, "legacy arm");
            var r = Arm(p);
            try
            {
                Check(CombatDiagnostic.Arm(Native()) == null, "single active run");
                Check(CombatDiagnostic.Begin(Native(), Header()) == null, "wrong actor");
                Check(CombatDiagnostic.Begin(p, null) == null, "null input");
                Check(CombatDiagnostic.Begin(p, new byte[3]) == null, "short header");
                Check(CombatDiagnostic.Begin(p, new byte[4]) == null, "other opcode");
                Check(CombatDiagnostic.Snapshot(r) == null, "active snapshot unavailable");
                Check(Drain(r).Length == 0, "no inactive events");
            }
            finally { CombatDiagnostic.Stop(r); }
        }
        private static void CorrelationAndValues()
        {
            var p = Native(); var r = Arm(p);
            try
            {
                Within(p, () => {
                    CombatDiagnostic.Mark("DECODE", "legacy_parser_returned_unverified");
                    CombatDiagnostic.Mark("VALIDATE", "monster_melee_reached_formula");
                    CombatDiagnostic.Mark("CALC", "after_accuracy", 3);
                    var m = new Monster { Health = 10 };
                    CombatDiagnostic.Wire(Native(), Header(), "wrong_recipient");
                    CombatDiagnostic.Wire(p, Header(), "send_complete", 4);
                    CombatDiagnostic.Health(Native(), m, "wrong_actor", 3);
                    CombatDiagnostic.Health(p, new Entity(), "wrong_target", 3);
                    CombatDiagnostic.Health(p, m, "entry_hp", 3);
                    m.Health = 7; // Synthetic state only; does not invoke game damage.
                    CombatDiagnostic.Health(p, m, "nonlethal_hp_after", 3);
                    CombatDiagnostic.Fault("APPLY", new InvalidOperationException("not logged"));
                });
                var e = Drain(r); Validate(e, r);
                Check(e.Length == 8 && e.All(x => x.Correlation == 1), "eight same-scope events");
                Check(e[0].A == 4 && e[0].B == 4, "header metadata");
                Check(e[3].A == 3 && e[4].A == 4 && e[4].B == 4, "calc and TX values");
                Check(e[5].A == 10 && e[6].A == 7 && e[6].B == 3, "HP samples");
                Check(e[7].Reason == "exception:InvalidOperationException", "type-only fault");
                Check(e.Select(x => x.Stage).Distinct().Count() == 6, "six stages");
            }
            finally { CombatDiagnostic.Stop(r); }
        }
        private static void Nested()
        {
            var p = Native(); var r = Arm(p);
            try
            {
                Within(p, () => {
                    var a = CombatDiagnostic.Begin(p, Header());
                    Check(a != null && a.Owner == null, "nested suppressed");
                    try
                    {
                        var b = CombatDiagnostic.Begin(p, Header());
                        Check(b != null && b.Owner == null, "deep nested suppressed");
                        try { CombatDiagnostic.Mark("CALC", "not_outer"); }
                        finally { CombatDiagnostic.End(b); }
                        CombatDiagnostic.Mark("CALC", "also_suppressed");
                    }
                    finally { CombatDiagnostic.End(a); }
                    CombatDiagnostic.Mark("CALC", "outer_restored");
                });
                var e = Drain(r); Validate(e,r);
                Check(e.Length == 2 && e[1].Reason == "outer_restored", "nested isolation");
            }
            finally { CombatDiagnostic.Stop(r); }
        }
        private static void FrameLimit()
        {
            var p = Native(); var r = Arm(p);
            try
            {
                for (int i=0;i<32;i++) Within(p, () => {});
                for (int i=0;i<8;i++) Check(CombatDiagnostic.Begin(p, Header()) == null, "frame cap");
                var e = Drain(r); Validate(e,r);
                Check(e.Length == 32 && e.Select(x=>x.Correlation).Distinct().Count()==32, "32 admitted");
                Check(r.Frames == 40 && r.Skipped == 8, "attempt versus skipped counts");
            }
            finally { CombatDiagnostic.Stop(r); }
        }
        private static void EventLimit()
        {
            var p = Native(); var r = Arm(p);
            try
            {
                Within(p, () => {
                    for (int i=0;i<1100;i++) CombatDiagnostic.Mark("CALC", "fixture_event", i);
                });
                var e = Drain(r); Validate(e,r);
                Check(e.Length == 1024 && r.Written == 1101 && r.Dropped == 77, "event cap accounting");
            }
            finally { CombatDiagnostic.Stop(r); }
        }
        private static void Parallel()
        {
            var p = Native(); var r = Arm(p);
            var start = new ManualResetEventSlim(false);
            var threads = new Thread[4]; var errors = new Exception[4];
            try
            {
                for (int i=0;i<threads.Length;i++)
                {
                    int worker = i;
                    threads[i] = new Thread(() => {
                        try {
                            Check(start.Wait(WaitMs), "start deadline");
                            for (int j=0;j<8;j++) Within(p, () => {
                                for (int k=0;k<3;k++) CombatDiagnostic.Mark("CALC", "parallel", worker);
                            });
                        } catch (Exception ex) { errors[worker]=ex; }
                    });
                    threads[i].IsBackground = true; threads[i].Start();
                }
                start.Set();
                var watch=Stopwatch.StartNew();
                foreach(var t in threads) Check(t.Join(Math.Max(0, WaitMs-(int)watch.ElapsedMilliseconds)), "join deadline");
                Check(errors.All(e=>e==null), "worker failures");
                var events=Drain(r); Validate(events,r);
                Check(events.Length==128 && r.Skipped==0 && r.Dropped==0, "parallel counts");
                Check(events.GroupBy(e=>e.Correlation).Count()==32, "parallel unique scopes");
                foreach(var g in events.GroupBy(e=>e.Correlation))
                    Check(g.Count()==4 && g.Skip(1).Select(e=>e.A).Distinct().Count()==1, "thread isolation");
            }
            finally { start.Set(); CombatDiagnostic.Stop(r); }
        }
        private static void StopDrainAndRearm()
        {
            var p=Native(); var r=Arm(p); var entered=new ManualResetEventSlim(false);
            var release=new ManualResetEventSlim(false); Exception error=null;
            var worker=new Thread(() => {
                try { Within(p, () => {
                    entered.Set(); Check(release.Wait(WaitMs), "release deadline");
                    CombatDiagnostic.Mark("CALC", "after_stop");
                }); } catch(Exception ex) { error=ex; entered.Set(); }
            });
            worker.IsBackground=true;
            CombatDiagnostic.Run next=null;
            try
            {
                worker.Start(); Check(entered.Wait(WaitMs), "enter deadline");
                CombatDiagnostic.Stop(r);
                Check(CombatDiagnostic.Snapshot(r)==null, "inflight snapshot refused");
                next=Arm(p); CombatDiagnostic.Stop(r); // stale stop must not disarm next
                Within(p, () => CombatDiagnostic.Mark("CALC","new_run"));
                release.Set(); Check(worker.Join(WaitMs) && error==null, "old worker drained");
                var old=Drain(r); var fresh=Drain(next); Validate(old,r); Validate(fresh,next);
                Check(old.Length==1 && fresh.Length==2 && fresh[1].Reason=="new_run", "run isolation");
                Check(CombatDiagnostic.Snapshot(r).Length==old.Length, "repeat snapshot");
            }
            finally { release.Set(); CombatDiagnostic.Stop(r); CombatDiagnostic.Stop(next); }
        }
        private static void Deadline()
        {
            var p=Native(); var r=Arm(p);
            try
            {
                var scope=CombatDiagnostic.Begin(p,Header());
                try
                {
                    Check(scope!=null, "deadline initial scope");
                    var watch=Stopwatch.StartNew();
                    // Actual monotonic deadline; no reflection, clock override, or shortened production constant.
                    while (Stopwatch.GetTimestamp()<r.Deadline && watch.ElapsedMilliseconds<65000) Thread.Sleep(20);
                    Check(Stopwatch.GetTimestamp()>=r.Deadline, "deadline reached");
                    CombatDiagnostic.Mark("CALC", "expired_event");
                }
                finally { CombatDiagnostic.End(scope); }
                var expired=CombatDiagnostic.Begin(p,Header());
                try { Check(expired==null, "expired admission rejected"); }
                finally { CombatDiagnostic.End(expired); }
                Check(CombatDiagnostic.Arm(p)==null, "expired run still requires stop");
                var e=Drain(r); Validate(e,r);
                Check(e.Length==1, "expired mark ignored");
                Check(CombatDiagnostic.Begin(p,Header())==null, "stopped admission");
            }
            finally { CombatDiagnostic.Stop(r); }
        }
        public static int Main()
        {
            try
            {
                Inactive(); CorrelationAndValues(); Nested(); FrameLimit(); EventLimit();
                Parallel(); StopDrainAndRearm(); Deadline();
                Console.WriteLine("COMBAT_DIAGNOSTIC_SYNTHETIC_HARNESS_PASS"); return 0;
            }
            catch(Exception ex) { Console.Error.WriteLine(ex.GetType().Name+": "+ex.Message); return 1; }
        }
    }
}
