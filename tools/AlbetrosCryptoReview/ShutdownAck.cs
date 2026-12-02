using System;
using System.Diagnostics;
using System.Threading;
namespace Albetros.Core
{
    public static class ShutdownAck
    {
        public static bool TryRequest(string line, out string nonce)
        {
            nonce = null;
            if (line == null || !line.StartsWith("/quit ", StringComparison.Ordinal)) return false;
            string value = line.Substring(6);
            Guid parsed;
            if (!Guid.TryParseExact(value, "N", out parsed) || parsed == Guid.Empty) return false;
            nonce = parsed.ToString("N");
            return value == nonce;
        }
        public static string Line(string role, string nonce, int pid)
        {
            return "CCE_SHUTDOWN_V1|" + role + "|" + nonce + "|" + pid.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|CALLS_COMPLETED";
        }
        public static void Emit(string role, string nonce)
        {
            Console.WriteLine(Line(role, nonce, Process.GetCurrentProcess().Id));
            Console.Out.Flush();
        }
    }
    public sealed class ShutdownReceipt
    {
        readonly object sync = new object();
        readonly ManualResetEventSlim received = new ManualResetEventSlim(false);
        string expected;
        public string Begin(string role, int pid)
        {
            lock (sync)
            {
                if (expected != null) throw new InvalidOperationException("Request already made.");
                string nonce = Guid.NewGuid().ToString("N");
                expected = ShutdownAck.Line(role, nonce, pid);
                return "/quit " + nonce;
            }
        }
        public void Observe(string line)
        {
            lock (sync) { if (expected != null && String.Equals(line, expected, StringComparison.Ordinal)) received.Set(); }
        }
        public bool WaitForExitAndReceipt(Process child, int timeout)
        {
            var clock = Stopwatch.StartNew();
            if (!child.WaitForExit(timeout) || child.ExitCode != 0) return false;
            return received.Wait(Math.Max(0, timeout - (int)Math.Min(Int32.MaxValue, clock.ElapsedMilliseconds)));
        }
    }
}