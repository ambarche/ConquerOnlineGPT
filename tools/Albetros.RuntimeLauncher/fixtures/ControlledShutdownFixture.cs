using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

internal static class ControlledShutdownFixture
{
    private const string CandidateHash = "90C6CF0A8ADD079828CB533D97029195F25603C5AD6FD15EB56FA8D4E64F221A";
    private static int passed;
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    private static Process Spawn(string args)
    {
        return Process.Start(new ProcessStartInfo(typeof(ControlledShutdownFixture).Assembly.Location, args)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true });
    }
    private static void Scenario(Assembly candidate, string mode, bool expected, bool timeout, bool throwLog)
    {
        var stop = (Func<IList<Process>, int, Action<string>, bool>)Delegate.CreateDelegate(
            typeof(Func<IList<Process>, int, Action<string>, bool>),
            candidate.GetType("ControlledShutdown", true).GetMethod("Stop", BindingFlags.Static | BindingFlags.NonPublic));
        var jt = candidate.GetType("ChildProcessJob", true);
        var add = jt.GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic);
        var children = new List<Process>();
        using (var job = (IDisposable)Activator.CreateInstance(jt, true))
        {
            try
            {
                var game = Spawn("--game " + mode);
                children.Add(game); add.Invoke(job, new object[] { game });
                var login = Spawn("--login");
                children.Add(login); add.Invoke(job, new object[] { login });
                Console.WriteLine("PIDS=" + game.Id + "," + login.Id);
                if (mode == "early") Check(game.WaitForExit(3000), "early exit");
                else Check(!game.HasExited, "game starts alive");
                bool loginFirst = false, timeoutSeen = false, aliveAtTimeout = false;
                var clock = Stopwatch.StartNew();
                bool result = stop(children, timeout ? 100 : 5000, message =>
                {
                    Console.WriteLine(message);
                    if (message == "LOGIN_EXIT_OBSERVED") loginFirst = login.HasExited;
                    if (message.StartsWith("GAME_GRACE_TIMEOUT"))
                    {
                        timeoutSeen = true;
                        aliveAtTimeout = !game.HasExited && login.HasExited;
                        if (throwLog) throw new IOException("synthetic log failure");
                    }
                });
                Check(result == expected, "shutdown result");
                Check(loginFirst && login.HasExited && game.HasExited, "both exited in order");
                Check(timeoutSeen == timeout, "timeout status");
                if (timeout) Check(aliveAtTimeout && clock.ElapsedMilliseconds >= 600, "job retained through timeout");
                if (mode == "normal" || mode == "slow") Check(game.ExitCode == -1, "game exited via command, not job kill");
                if (mode == "unexpected") Check(game.ExitCode == 0, "unexpected exit code");
                Console.WriteLine("PASS " + mode + " logThrows=" + throwLog + " result=" + result + " elapsed_ms=" + clock.ElapsedMilliseconds);
                passed++;
            }
            finally
            {
                foreach (var child in children)
                {
                    if (!child.HasExited) { child.Kill(); child.WaitForExit(5000); }
                    child.Dispose();
                }
            }
        }
    }
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--login") { Thread.Sleep(30000); return 0; }
        if (args.Length == 2 && args[0] == "--game")
        {
            if (args[1] == "early") return 3;
            if (Console.ReadLine() != "/exit") return 4;
            if (args[1] == "slow") Thread.Sleep(900);
            return args[1] == "unexpected" ? 0 : -1;
        }
        if (args.Length != 1) return 2;
        try
        {
            using (var sha = SHA256.Create())
            using (var input = File.OpenRead(args[0]))
                Check(BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "") == CandidateHash, "candidate pin");
            var candidate = Assembly.LoadFrom(Path.GetFullPath(args[0]));
            Scenario(candidate, "normal", true, false, false);
            Scenario(candidate, "slow", false, true, false);
            Scenario(candidate, "slow", false, true, true);
            Scenario(candidate, "early", false, false, false);
            Scenario(candidate, "unexpected", false, false, false);
            Console.WriteLine("PASS_COUNT=" + passed);
            return 0;
        }
        catch (Exception e) { Console.WriteLine("FAIL " + e); return 1; }
    }
}
