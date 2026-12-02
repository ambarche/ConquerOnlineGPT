using System;
using System.Collections.Generic;

namespace Albetros.Core
{
    public static class ShutdownSequence
    {
        public static void Run(Action stop, Func<bool> drain, Action teardown,
            IEnumerable<Action> saves, IEnumerable<Action> barriers, Action finalize)
        {
            stop();
            if (!drain()) throw new TimeoutException("Active work did not drain; save skipped.");
            var failures = new List<Exception>();
            Try(teardown, failures);
            foreach (var save in saves) Try(save, failures);
            foreach (var barrier in barriers) Try(barrier, failures);
            if (failures.Count != 0) throw new AggregateException("Shutdown failed.", failures);
            finalize();
        }
        public static void StopPair(Func<bool> stopLogin, Func<bool> stopGame)
        {
            if (!stopLogin()) throw new InvalidOperationException("Login did not confirm stop; Game remains running.");
            if (!stopGame()) throw new InvalidOperationException("Game did not confirm persistence and stop.");
        }
        private static void Try(Action action, List<Exception> failures)
        {
            try { action(); } catch (Exception error) { failures.Add(error); }
        }
    }
}