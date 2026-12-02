using System;
using System.Threading;
using Albetros.Core;
internal static class ShutdownDrainFixture
{
    private static int count;
    private static void Check(bool value) { if (!value) throw new Exception("assert " + (count + 1)); count++; }
    public static int Main()
    {
        var g = new WorkDrain();
        Check(g.Run(() => {}));
        var lease = g.TryEnter();
        Check(lease != null);
        g.Stop();
        Check(g.IsStopping && g.TryEnter() == null && !g.Run(() => { throw new Exception(); }));
        Check(!g.WaitForDrain(1));
        lease.Dispose(); lease.Dispose();
        Check(g.WaitForDrain(100));
        var h = new WorkDrain();
        try { h.Run(() => { throw new InvalidOperationException(); }); } catch (InvalidOperationException) {}
        h.Stop(); Check(h.WaitForDrain(100));
        var j = new WorkDrain();
        using (var entered = new ManualResetEvent(false))
        using (var release = new ManualResetEvent(false))
        {
            var t = new Thread(() => j.Run(() => { entered.Set(); release.WaitOne(); }));
            t.IsBackground = true; t.Start();
            try {
                Check(entered.WaitOne(2000));
                j.Stop(); Check(!j.WaitForDrain(10));
                release.Set(); Check(j.WaitForDrain(2000) && t.Join(2000));
            } finally { release.Set(); }
        }
        Console.WriteLine("PASS_COUNT=" + count);
        return 0;
    }
}