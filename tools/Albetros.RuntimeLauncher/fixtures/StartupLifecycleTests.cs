using System;
using System.Collections.Generic;

internal static class StartupLifecycleTests
{
    private static int passed;
    private static void Check(string name, bool ok)
    {
        if (!ok) throw new Exception("FAIL " + name);
        Console.WriteLine("PASS " + name); passed++;
    }
    private static void Scenario(string name, Func<bool> start, bool expected, string expectedOrder)
    {
        var trace = new List<string>();
        bool result = StartupLifecycle.Run(() => { trace.Add("start"); return start(); },
            () => trace.Add("cleanup"), error => trace.Add("error:" + error.GetType().Name));
        Check(name, result == expected && String.Join(",", trace) == expectedOrder);
    }
    private static int Main()
    {
        Scenario("success", () => true, true, "start,cleanup");
        Scenario("cancel", () => false, false, "start,cleanup");
        Scenario("startup_failure", () => { throw new InvalidOperationException(); }, false, "start,cleanup,error:InvalidOperationException");
        var trace = new List<string>();
        bool result = StartupLifecycle.Run(() => { trace.Add("start"); return true; },
            () => { trace.Add("cleanup"); throw new ApplicationException(); },
            e => trace.Add("error:" + e.GetType().Name));
        Check("cleanup_failure", !result && String.Join(",", trace) == "start,cleanup,error:ApplicationException");
        trace.Clear();
        try { StartupLifecycle.Run(() => { throw new InvalidOperationException(); }, () => trace.Add("cleanup"),
            e => { trace.Add("report"); throw new ApplicationException(); }); }
        catch (ApplicationException) { trace.Add("propagated"); }
        Check("report_failure_after_cleanup", String.Join(",", trace) == "cleanup,report,propagated");
        Console.WriteLine("PASS_COUNT=" + passed); return 0;
    }
}
