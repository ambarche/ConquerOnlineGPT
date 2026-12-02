using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

internal static class StartupFailureProcessFixture
{
    private const string CandidateHash = "59A233D19689DE99B57A478AB61D6D2CB70E0686BBA3944A3D05EC28A1BE5DAA";
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }
    private static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (var file = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
    }
    private static void Scenario(Assembly candidate, int count)
    {
        var program = candidate.GetType("Program", true);
        var lifecycle = candidate.GetType("StartupLifecycle", true);
        var jobType = candidate.GetType("ChildProcessJob", true);
        var children = (List<Process>)program.GetField("Children", Static).GetValue(null);
        Check(children.Count == 0, "initial children list");
        var cleanup = (Action)Delegate.CreateDelegate(typeof(Action), program.GetMethod("StopChildren", Static));
        var run = (Func<Func<bool>, Action, Action<Exception>, bool>)Delegate.CreateDelegate(
            typeof(Func<Func<bool>, Action, Action<Exception>, bool>), lifecycle.GetMethod("Run", Static));
        var add = jobType.GetMethod("Add", Instance);
        var job = (IDisposable)Activator.CreateInstance(jobType, true);
        var owned = new List<Process>();
        try
        {
            bool injected = false, reported = false;
            var timer = Stopwatch.StartNew();
            bool result = run(() =>
            {
                for (int i = 0; i < count; i++)
                {
                    var child = Process.Start(new ProcessStartInfo(
                        typeof(StartupFailureProcessFixture).Assembly.Location, "--child")
                    { UseShellExecute = false, CreateNoWindow = true });
                    Check(child != null, "child start");
                    owned.Add(child);
                    children.Add(child);
                    add.Invoke(job, new object[] { child });
                    Thread.Sleep(200);
                    Check(!child.HasExited, "child alive before failure");
                    Console.WriteLine("CHILD_PID=" + child.Id);
                }
                injected = true;
                throw new InvalidOperationException("synthetic startup failure");
            }, cleanup, error =>
            {
                Check(injected && error is InvalidOperationException, "expected injected failure");
                foreach (var child in owned)
                    Check(child.HasExited, "child still alive at failure report");
                reported = true;
                Console.WriteLine("ALL_CHILDREN_EXITED_BEFORE_REPORT=true");
            });
            Check(!result && reported && owned.Count == count, "failure result");
            Check(timer.ElapsedMilliseconds < 15000, "bounded failure cleanup");
            foreach (var child in owned)
                Check(child.HasExited, "orphan after return");
            Console.WriteLine("PASS children=" + count + " result=false elapsed_ms=" + timer.ElapsedMilliseconds);
        }
        finally
        {
            job.Dispose();
            foreach (var child in owned)
            {
                if (!child.HasExited) { child.Kill(); child.WaitForExit(5000); }
                child.Dispose();
            }
            children.Clear();
        }
    }
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--child") { Thread.Sleep(30000); return 0; }
        if (args.Length != 1) return 2;
        try
        {
            string path = Path.GetFullPath(args[0]);
            Check(Hash(path) == CandidateHash, "candidate identity");
            var candidate = Assembly.LoadFrom(path);
            Scenario(candidate, 1);
            Scenario(candidate, 2);
            Console.WriteLine("PASS_COUNT=2");
            return 0;
        }
        catch (Exception error) { Console.WriteLine("FAIL " + error.GetType().Name + ": " + error.Message); return 1; }
    }
}
