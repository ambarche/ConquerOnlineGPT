using System;
using System.Threading;
using Albetros.Game;

internal static class NativeDuplicateLoginGateFixture
{
    private static int checks;
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        checks++;
    }

    public static void Main()
    {
        long now = 100;
        var gate = new NativeDuplicateLoginGate<object>(() => now, 30, 2);
        var owner = new object();
        var other = new object();
        Check(!gate.TryConsume(1, owner), "first attempt cannot replace");
        Check(!gate.RecordWarning(0, owner), "invalid UID");
        Check(!gate.RecordWarning(1, null), "missing owner");
        Check(gate.RecordWarning(1, owner), "first warning recorded");
        Check(!gate.TryConsume(2, owner), "different UID not authorized");
        Check(gate.TryConsume(1, owner), "second attempt same owner");
        Check(!gate.TryConsume(1, owner), "confirmation one-use");
        Check(gate.RecordWarning(1, owner), "new warning");
        Check(!gate.TryConsume(1, other), "replacement owner mismatch");
        Check(!gate.TryConsume(1, owner), "mismatch invalidates old confirmation");
        Check(gate.RecordWarning(1, owner), "expiry setup");
        now += 29;
        Check(gate.RecordWarning(1, owner), "warning repeat");
        now++;
        Check(!gate.TryConsume(1, owner), "exact expiry; warning did not extend");
        Check(gate.RecordWarning(1, owner), "cleanup setup");
        gate.Forget(1, other);
        Check(gate.TryConsume(1, owner), "unrelated cleanup cannot clear");
        Check(gate.RecordWarning(1, owner), "owner cleanup setup");
        gate.Forget(1, owner);
        Check(!gate.TryConsume(1, owner), "owner departure invalidates");
        Check(gate.RecordWarning(1, owner) && gate.RecordWarning(2, other), "capacity fill");
        Check(!gate.RecordWarning(3, owner), "bounded capacity");
        now += 30;
        Check(gate.RecordWarning(3, owner), "expired entries reclaimed");
        Check(gate.TryConsume(3, owner), "reclaimed entry");
        Check(gate.RecordWarning(1, owner), "clock rollback setup");
        now--;
        Check(!gate.TryConsume(1, owner), "clock rollback rejected");
        Check(gate.RecordWarning(1, owner), "concurrency setup");
        int successes = 0;
        var threads = new Thread[16];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new Thread(() => {
                if (gate.TryConsume(1, owner)) Interlocked.Increment(ref successes);
            });
            threads[i].Start();
        }
        foreach (var thread in threads) thread.Join();
        Check(successes == 1, "only one concurrent confirmation");
        Console.WriteLine("NATIVE_DUPLICATE_GATE_PASS " + checks);
    }
}
