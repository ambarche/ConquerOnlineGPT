using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Numerics;
using System.Security.Cryptography;
using Albetros.Login;
using Fetih.Network.Security;
using F = Albetros.Login.Native5987Frames;

internal static class BotLogin
{
    static byte[] Frame(int size, ushort id)
    {
        var p = new byte[size];
        BitConverter.GetBytes((ushort)size).CopyTo(p, 0);
        BitConverter.GetBytes(id).CopyTo(p, 2);
        return p;
    }

    internal static byte[] Request(string name, string realm)
    {
        if ((name != "testbot1" && name != "testbot2") || String.IsNullOrEmpty(realm)
            || realm.Length > 16 || realm.Any(c => c < 32 || c > 126))
            throw new ArgumentException();
        var p = Frame(F.AccountRequestSize, F.AccountRequestId);
        Encoding.ASCII.GetBytes(name).CopyTo(p, F.AccountNameOffset);
        Encoding.ASCII.GetBytes(realm).CopyTo(p, F.RealmNameOffset);
        return p;
    }

    static byte[] Field(byte[] frame, int offset)
    {
        int n = frame[offset];
        if (n < 1 || n > 32) throw new InvalidDataException();
        return frame.Skip(offset + 1).Take(n).ToArray();
    }

    static byte[] Hash(params byte[][] parts)
    {
        using (var h = SHA1.Create()) return h.ComputeHash(Srp6.Concat(parts));
    }

    static byte[] Minimal(byte[] bytes)
    {
        return Srp6.ToBytes(Srp6.FromBytes(bytes));
    }

    // Client side of Login/Srp6.cs. The server rejects short secrets.
    internal static byte[] Answer(byte[] request, byte[] challenge, byte[] password)
    {
        string name, realm;
        byte[] identity;
        if (!Native5987Session.TryReadRequest(request, out name, out realm, out identity)
            || (name != "testbot1" && name != "testbot2")
            || (challenge.Length != 520 && challenge.Length != 653)
            || BitConverter.ToUInt16(challenge, 0) != challenge.Length
            || BitConverter.ToUInt16(challenge, 2) != F.ChallengeId
            || Srp6.FromBytes(Field(challenge, 133)) != Srp6.G
            || Srp6.FromBytes(Field(challenge, 262)) != Srp6.N) throw new InvalidDataException();
        var salt = Field(challenge, F.ChallengeSaltLengthOffset);
        var b = Field(challenge, F.ChallengePublicLengthOffset);
        var B = Srp6.FromBytes(b);
        if (B <= 0 || B >= Srp6.N) throw new InvalidDataException();
        var x = Srp6.FromBytes(Hash(salt, Srp6.PasswordBlock(password)));
        var basis = (B - Srp6.K * BigInteger.ModPow(Srp6.G, x, Srp6.N)) % Srp6.N;
        if (basis.Sign < 0) basis += Srp6.N;
        if (basis.IsZero) throw new InvalidDataException();
        for (int attempt = 0; attempt < 8; ++attempt)
        {
            var a = Srp6.FromBytes(Srp6.CreateSalt());
            var A = Srp6.ToBytes(BigInteger.ModPow(Srp6.G, a, Srp6.N));
            var u = Srp6.FromBytes(Hash(A, b));
            var secret = Srp6.ToBytes(BigInteger.ModPow(basis, a + u*x, Srp6.N));
            if (secret.Length != Srp6.SessionSecretSize) continue;
            var key = Srp6.Interleave(secret);
            Array.Clear(secret, 0, secret.Length);
            var group = Hash(Srp6.ToBytes(Srp6.N));
            var generator = Hash(Srp6.ToBytes(Srp6.G));
            for (int i = 0; i < group.Length; ++i) group[i] ^= generator[i];
            var proof = Hash(Minimal(group), Minimal(Hash(identity)), salt, A, b, Minimal(key));
            Array.Clear(key, 0, key.Length);
            var p = Frame(F.ProofSize, F.ProofId);
            p[F.ClientPublicLengthOffset] = (byte)A.Length;
            A.CopyTo(p, F.ClientPublicOffset);
            p[F.ClientProofLengthOffset] = (byte)proof.Length;
            proof.CopyTo(p, F.ClientProofOffset);
            return p;
        }
        throw new InvalidDataException();
    }

    internal static void Check()
    {
        var password = Srp6.CreateSalt();
        try
        {
            foreach (int size in new[] { 520, 653 })
            {
                var request = Request(size == 520 ? "testbot1" : "testbot2", "Offline");
                var login = Native5987Session.Create(request, password);
                var answer = Answer(request, login.EncodeCandidateChallenge(size), password);
                if (!login.ConsumeProof(answer) || !login.MatchesCurrentPassword(password)
                    || login.ConsumeProof(answer)) throw new InvalidDataException();
                login = Native5987Session.Create(request, password);
                answer = Answer(request, login.EncodeCandidateChallenge(size), password);
                answer[F.ClientProofOffset] ^= 1;
                if (login.ConsumeProof(answer)) throw new InvalidDataException();
            }
        }
        finally { Array.Clear(password, 0, password.Length); }
    }
}
