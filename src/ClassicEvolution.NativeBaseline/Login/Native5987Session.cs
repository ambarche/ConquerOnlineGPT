using System;
using System.Diagnostics;
using System.Text;
using Fetih.Network.Security;

namespace Albetros.Login
{
    // While a test with bots runs (Bot\BotStart.cs), nobody else can log in, on whatever address the test listens.
    internal static class BotTestLogin
    {
        // testAddress: ALBETROS_BOT_TEST, empty without a test.
        internal static bool Allows(string testAddress, string account)
        {
            return String.IsNullOrEmpty(testAddress) || String.Equals(account, "testbot1", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(account, "testbot2", StringComparison.OrdinalIgnoreCase);
        }
        internal static bool Allows(string account) { return Allows(Environment.GetEnvironmentVariable("ALBETROS_BOT_TEST"), account); }
    }

    // Private evaluation: 5619 candidate parameters, 5987 request/proof envelope.
    // The 520-byte challenge and proof algorithm are NOT yet qualified on native 5987.
    internal sealed class Native5987Session
    {
        internal const int CandidateChallengeSize = 520;
        private const int SlotSize = 128;
        private readonly Srp6 srp;
        private readonly byte[] username;
        private readonly long start = Stopwatch.GetTimestamp();
        private bool consumed, issued, verified;
        internal readonly string AccountName;
        internal readonly string Realm;

        private Native5987Session(string accountName, string realm, byte[] identity, Srp6 session)
        {
            AccountName = accountName;
            Realm = realm;
            username = (byte[])identity.Clone();
            srp = session;
        }

        private static bool TryAsciiField(byte[] frame, int offset, int capacity, out byte[] value)
        {
            value = null;
            int length = 0;
            while (length < capacity && frame[offset + length] != 0)
            {
                if (frame[offset + length] < 32 || frame[offset + length] > 126) return false;
                length++;
            }
            if (length == 0) return false;
            value = new byte[length];
            Buffer.BlockCopy(frame, offset, value, 0, length);
            return true;
        }

        internal static bool TryReadRequest(byte[] frame, out string name, out string realm, out byte[] identity)
        {
            name = null; realm = null; identity = null;
            byte[] r, n;
            if (!Native5987Frames.IsAccountRequest(frame) ||
                !TryAsciiField(frame, Native5987Frames.AccountNameOffset, 128, out n) ||
                !TryAsciiField(frame, Native5987Frames.RealmNameOffset, 16, out r)) return false;
            name = Encoding.ASCII.GetString(n);
            realm = Encoding.ASCII.GetString(r);
            identity = n;
            return true;
        }

        // Test-only optional deterministic salt/private key; production caller supplies neither.
        internal static Native5987Session Create(byte[] request, byte[] password, byte[] salt = null, byte[] privateKey = null)
        {
            string name, realm; byte[] identity;
            if (!TryReadRequest(request, out name, out realm, out identity) ||
                password == null || password.Length == 0 || password.Length > 128) return null;
            salt = salt ?? Srp6.CreateSalt();
            var verifier = Srp6.ComputeVerifier(salt, password);
            var srp = new Srp6(salt, verifier, privateKey);
            if (srp.ServerPublicKey.IsZero) return null;
            return new Native5987Session(name, realm, identity, srp);
        }

        private static void WriteField(byte[] packet, int offset, byte[] field)
        {
            if (field == null || field.Length == 0 || field.Length > SlotSize)
                throw new InvalidOperationException("Invalid candidate SRP field");
            packet[offset] = (byte)field.Length;
            Buffer.BlockCopy(field, 0, packet, offset + 1, field.Length);
        }

        internal byte[] EncodeCandidateChallenge(int candidateSize = CandidateChallengeSize)
        {
            if (candidateSize != 520 && candidateSize != 653) throw new ArgumentOutOfRangeException("candidateSize");
            if (issued || consumed) throw new InvalidOperationException("Challenge already issued or consumed");
            var packet = new byte[candidateSize];
            packet[0] = (byte)(packet.Length & 255);
            packet[1] = (byte)(packet.Length >> 8);
            packet[2] = (byte)(Native5987Frames.ChallengeId & 255);
            packet[3] = (byte)(Native5987Frames.ChallengeId >> 8);
            WriteField(packet, 4, srp.ServerPublicKeyBytes);
            WriteField(packet, 133, Srp6.ToBytes(Srp6.G));
            WriteField(packet, 262, Srp6.ToBytes(Srp6.N));
            WriteField(packet, 391, srp.SaltBytes);
            issued = true; return packet;
        }

        // A proof may be attempted once per session. Expiration uses a monotonic clock.
        internal bool ConsumeProof(byte[] packet)
        {
            if (consumed || !issued) { consumed = true; verified = false; return false; }
            consumed = true;
            if (Stopwatch.GetTimestamp() - start > Stopwatch.Frequency * 30L) return false;
            byte[] a, proof;
            if (!Native5987Frames.TryReadProof(packet, out a, out proof) ||
                a.Length > 32 || proof.Length > 20) return false;
            var publicKey = Srp6.FromBytes(a);
            if (publicKey.Sign <= 0 || publicKey >= Srp6.N) return false;
            try
            {
                verified = srp.Verify(username, a, proof) && !srp.ShortSessionSecret;
                return verified;
            }
            finally
            {
                if (srp.SessionKey != null) Array.Clear(srp.SessionKey, 0, srp.SessionKey.Length);
                Array.Clear(a, 0, a.Length);
                Array.Clear(proof, 0, proof.Length);
            }
        }

        internal bool MatchesCurrentPassword(byte[] password)
        {
            if (!verified || password == null || password.Length == 0 || password.Length > 128) return false;
            var actual = Srp6.ComputeVerifier(srp.SaltBytes, password);
            var expected = Srp6.ToBytes(srp.Verifier);
            int diff = actual.Length ^ expected.Length;
            for (int i = 0; i < 32; i++)
                diff |= (i < actual.Length ? actual[i] : 0) ^ (i < expected.Length ? expected[i] : 0);
            Array.Clear(actual, 0, actual.Length);
            Array.Clear(expected, 0, expected.Length);
            return diff == 0;
        }
    }
}