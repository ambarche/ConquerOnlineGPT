using System;
using System.Diagnostics;
using System.Threading;
namespace Albetros.Core
{
    public sealed class WorkDrain
    {
        private readonly object sync = new object();
        private bool stopping;
        private int active;
        public bool IsStopping { get { lock (sync) return stopping; } }
        public IDisposable TryEnter()
        {
            lock (sync) { if (stopping) return null; active++; return new Lease(this); }
        }
        public bool Run(Action action)
        {
            if (action == null) throw new ArgumentNullException("action");
            using (var lease = TryEnter()) { if (lease == null) return false; action(); return true; }
        }
        public void Stop() { lock (sync) stopping = true; }
        public bool WaitForDrain(int timeoutMilliseconds)
        {
            if (timeoutMilliseconds < 0) throw new ArgumentOutOfRangeException("timeoutMilliseconds");
            var clock = Stopwatch.StartNew();
            lock (sync)
            {
                if (!stopping) throw new InvalidOperationException("Stop admission before draining.");
                while (active != 0)
                {
                    long remaining = timeoutMilliseconds - clock.ElapsedMilliseconds;
                    if (remaining <= 0) return false;
                    Monitor.Wait(sync, (int)remaining);
                }
                return true;
            }
        }
        private void Leave() { lock (sync) { if (--active == 0) Monitor.PulseAll(sync); } }
        private sealed class Lease : IDisposable
        {
            private WorkDrain owner;
            internal Lease(WorkDrain value) { owner = value; }
            public void Dispose()
            {
                var value = Interlocked.Exchange(ref owner, null);
                if (value != null) value.Leave();
            }
        }
    }
    public static class ShutdownWork { public static readonly WorkDrain Gate = new WorkDrain(); }
}