using System;
using System.Collections.Generic;
using System.Threading;
namespace Albetros.Core
{
    public static class ShutdownTimers
    {
        private static readonly object sync = new object();
        private static readonly List<WeakReference> timers = new List<WeakReference>();
        private static bool sealedRegistry;
        public static Timer Create(TimerCallback callback, object state, long dueTime, long period)
        {
            lock (sync)
            {
                if (sealedRegistry) throw new InvalidOperationException("Timer registry closed.");
                timers.RemoveAll(w => !w.IsAlive);
                var timer = new Timer(callback, state, dueTime, period);
                timers.Add(new WeakReference(timer));
                return timer;
            }
        }
        public static void DisposeAll()
        {
            List<Timer> snapshot = new List<Timer>();
            lock (sync)
            {
                sealedRegistry = true;
                foreach (var weak in timers)
                {
                    var timer = weak.Target as Timer;
                    if (timer != null) snapshot.Add(timer);
                }
                timers.Clear();
            }
            var errors = new List<Exception>();
            foreach (var timer in snapshot)
                try { timer.Dispose(); } catch (Exception e) { errors.Add(e); }
            if (errors.Count > 0) throw new AggregateException(errors);
        }
    }
}