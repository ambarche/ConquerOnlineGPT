using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Albetros.Game
{
    // Candidate only. Integrate under an exclusive world/session mutation gate.
    // Caller MUST consume a fresh authenticated handoff and enforce account bans
    // before invoking either method. This class neither authenticates nor kicks.
    internal sealed class NativeDuplicateLoginGate<TSession> where TSession : class
    {
        private sealed class Pending
        {
            internal TSession Owner;
            internal long Started;
        }

        private readonly object gate = new object();
        private readonly Dictionary<uint, Pending> pending = new Dictionary<uint, Pending>();
        private readonly Func<long> clock;
        private readonly long ttl;
        private readonly int capacity;

        internal NativeDuplicateLoginGate()
            : this(Stopwatch.GetTimestamp, checked(Stopwatch.Frequency * 30L), 4096) { }

        internal NativeDuplicateLoginGate(Func<long> clock, long ttl, int capacity)
        {
            if (clock == null) throw new ArgumentNullException("clock");
            if (ttl <= 0) throw new ArgumentOutOfRangeException("ttl");
            if (capacity <= 0) throw new ArgumentOutOfRangeException("capacity");
            this.clock = clock;
            this.ttl = ttl;
            this.capacity = capacity;
        }

        private bool IsFresh(Pending item, long now)
        {
            return now >= item.Started &&
                unchecked((ulong)now - (ulong)item.Started) < (ulong)ttl;
        }

        // Call ONLY after authenticated first attempt received a qualified warning.
        // Duplicate attempts against the same owner do not extend the deadline.
        internal bool RecordWarning(uint uid, TSession owner)
        {
            if (uid == 0 || owner == null) return false;
            lock (gate)
            {
                long now = clock();
                var expired = new List<uint>();
                foreach (var entry in pending)
                    if (!IsFresh(entry.Value, now)) expired.Add(entry.Key);
                foreach (uint key in expired) pending.Remove(key);
                Pending old;
                if (pending.TryGetValue(uid, out old))
                {
                    if (Object.ReferenceEquals(old.Owner, owner)) return true;
                    pending.Remove(uid);
                }
                if (pending.Count >= capacity) return false;
                pending.Add(uid, new Pending { Owner = owner, Started = now });
                return true;
            }
        }

        // Consumes permission once. The caller must still save synchronously,
        // disconnect precisely this owner, verify registry removal / DB ordering,
        // and register the new session in one exclusive mutation transaction.
        // If saving or cleanup fails, reject the new login (no automatic retry).
        internal bool TryConsume(uint uid, TSession currentOwner)
        {
            if (uid == 0 || currentOwner == null) return false;
            lock (gate)
            {
                Pending item;
                if (!pending.TryGetValue(uid, out item)) return false;
                pending.Remove(uid);
                return Object.ReferenceEquals(item.Owner, currentOwner)
                    && IsFresh(item, clock());
            }
        }

        // Call on ordinary session cleanup with the exact departing owner.
        internal void Forget(uint uid, TSession departingOwner)
        {
            lock (gate)
            {
                Pending item;
                if (pending.TryGetValue(uid, out item) &&
                    Object.ReferenceEquals(item.Owner, departingOwner))
                    pending.Remove(uid);
            }
        }
    }
}
