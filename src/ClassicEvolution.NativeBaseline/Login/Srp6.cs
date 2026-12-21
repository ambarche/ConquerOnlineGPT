// Adapted from erkenms/fetih f876773552c99be2bc3c8aa51f83d38356d61800 (AGPL-3.0); local evaluation only. API compatibility changes for .NET Framework 4.8.
using System; using System.Linq; namespace Fetih.Network.Security {

using System.Numerics;
using System.Security.Cryptography;

// WoW-style SRP6 (256-bit N, g = 7, k = 3, SHA-1), but x leaves out the identity and the
// password is pre-hashed:
// p  = 00 00 00 00 || MD5(password || A3 AC A1 A3 "fdjf,jkgfkl")
// x  = SHA1(s || p)                     v = g^x mod N
// B  = k*v + g^b mod N                  u = SHA1(A || B)
// S  = (A * v^u)^b mod N                K = interleave(SHA1(even bytes of S), SHA1(odd))
// M1 = SHA1((SHA1(N) xor SHA1(g)) || SHA1(username) || s || A || B || K)
// Numbers are hashed and sent as little-endian bytes exactly as long as the number, and
// digests are read back as little-endian numbers.
public sealed class Srp6
{
    public const int SaltSize = 32;
    public const int PrivateKeySize = 32;
    public const int SessionSecretSize = 32;
    public static readonly BigInteger N = BigInteger.Parse(
        "0894B645E89E1535BBDAD5B8B290650530801B18EBFBF5E8FAB3C82872A3E9BB7",
        System.Globalization.NumberStyles.HexNumber);
    public static readonly BigInteger G = 7;
    public static readonly BigInteger K = 3;

    // Appended to the password before MD5 ("£¬¡£fdjf,jkgfkl" in the client's GBK)
    private static readonly byte[] PasswordSalt = new byte[] {
        0xA3, 0xAC, 0xA1, 0xA3, 0x66, 0x64, 0x6A, 0x66, 0x2C, 0x6A, 0x6B, 0x67, 0x66,
        0x6B, 0x6C
    };

    private readonly BigInteger PrivateKey;
    public BigInteger Salt { get; private set; }
    public BigInteger Verifier { get; private set; }
    public BigInteger ServerPublicKey { get; private set; }
    public byte[] SessionKey { get; private set; }

    // The client always hashes 32 bytes of S, reading past a shorter one, so such a login
    // (about 1 in 256) fails even with the right password.
    public bool ShortSessionSecret { get; private set; }

    public Srp6(byte[] salt, byte[] verifier, byte[] privateKey = null)
    {
        this.Salt = Srp6.FromBytes(salt);
        this.Verifier = Srp6.FromBytes(verifier);
        this.PrivateKey = Srp6.FromBytes(
            privateKey ?? RandomBytes(Srp6.PrivateKeySize));
        this.ServerPublicKey = (Srp6.K * this.Verifier
            + BigInteger.ModPow(Srp6.G, this.PrivateKey, Srp6.N)) % Srp6.N;
    }

    public byte[] SaltBytes { get { return Srp6.ToBytes(this.Salt); } }

    public byte[] ServerPublicKeyBytes { get { return Srp6.ToBytes(this.ServerPublicKey); } }

    // Top byte never zero, so the salt is as long as a number as it is as bytes.
    public static byte[] CreateSalt()
    {
        var salt = RandomBytes(Srp6.SaltSize);
        if (salt[salt.Length - 1] == 0) salt[salt.Length - 1] = 1;
        return salt;
    }

    public static byte[] ComputeVerifier(byte[] salt, byte[] password)
    {
        var x = Srp6.FromBytes(Sha1(Srp6.Concat(
            Srp6.ToBytes(Srp6.FromBytes(salt)), Srp6.PasswordBlock(password))));
        return Srp6.ToBytes(BigInteger.ModPow(Srp6.G, x, Srp6.N));
    }

    public static byte[] PasswordBlock(byte[] password)
    {
        var block = new byte[20];
        Md5(Srp6.Concat(password, Srp6.PasswordSalt)).CopyTo(block, 4);
        return block;
    }

    public bool Verify(byte[] username, byte[] clientPublicKey, byte[] clientProof)
    {
        if (this.SessionKey != null) Array.Clear(this.SessionKey, 0, this.SessionKey.Length);
        this.SessionKey = null;
        this.ShortSessionSecret = false;
        if (username == null || username.Length == 0 ||
            clientPublicKey == null || clientPublicKey.Length == 0 || clientPublicKey.Length > 32 ||
            clientProof == null || clientProof.Length == 0 || clientProof.Length > 20)
            return false;
        var a = Srp6.FromBytes(clientPublicKey);
        if (a.Sign <= 0 || a >= Srp6.N)
            return false;

        var u = Srp6.FromBytes(Sha1(Srp6.Concat(
            Srp6.ToBytes(a), Srp6.ToBytes(this.ServerPublicKey))));
        var secret = BigInteger.ModPow(
            a * BigInteger.ModPow(this.Verifier, u, Srp6.N) % Srp6.N,
            this.PrivateKey, Srp6.N);

        var secretBytes = Srp6.ToBytes(secret);
        this.ShortSessionSecret = secretBytes.Length < Srp6.SessionSecretSize;
        Array.Resize(ref secretBytes, Srp6.SessionSecretSize);
        var sessionKey = Srp6.Interleave(secretBytes);
        Array.Clear(secretBytes, 0, secretBytes.Length);

        var hashN = Sha1(Srp6.ToBytes(Srp6.N));
        var hashG = Sha1(Srp6.ToBytes(Srp6.G));
        for (int i = 0; i < hashN.Length; i++) hashN[i] ^= hashG[i];

        var expected = Srp6.FromBytes(Sha1(Srp6.Concat(
            Srp6.ToBytes(Srp6.FromBytes(hashN)),
            Srp6.ToBytes(Srp6.FromBytes(Sha1(username))),
            Srp6.ToBytes(this.Salt),
            Srp6.ToBytes(a),
            Srp6.ToBytes(this.ServerPublicKey),
            Srp6.ToBytes(Srp6.FromBytes(sessionKey)))));

        // Numeric little-endian equivalence without early-exit digest comparison.
        // Lengths are public; compare all 20 digest positions.
        var expectedBytes = Srp6.ToBytes(expected);
        bool matches = ProofMatches(expectedBytes, clientProof);
        Array.Clear(expectedBytes, 0, expectedBytes.Length);
        if (!matches)
        {
            Array.Clear(sessionKey, 0, sessionKey.Length);
            return false;
        }
        this.SessionKey = sessionKey;
        return true;
    }

    internal static bool ProofMatches(byte[] expected, byte[] supplied)
    {
        if (expected == null || supplied == null || expected.Length > 20 ||
            supplied.Length == 0 || supplied.Length > 20) return false;
        int diff = 0;
        for (int i = 0; i < 20; i++)
            diff |= (i < expected.Length ? expected[i] : 0) ^
                    (i < supplied.Length ? supplied[i] : 0);
        return diff == 0;
    }

    internal static byte[] Interleave(byte[] secret)
    {
        var even = Sha1(secret.Where((_, i) => i % 2 == 0).ToArray());
        var odd = Sha1(secret.Where((_, i) => i % 2 == 1).ToArray());
        var key = new byte[even.Length * 2];
        for (int i = 0; i < even.Length; i++)
        {
            key[i * 2] = even[i];
            key[i * 2 + 1] = odd[i];
        }

        return key;
    }

    // Framework 4.8 compatibility: unsigned little-endian conversion.
    public static BigInteger FromBytes(byte[] bytes) {
        if (bytes == null) throw new ArgumentNullException("bytes");
        var positive = new byte[bytes.Length + 1];
        Buffer.BlockCopy(bytes, 0, positive, 0, bytes.Length);
        return new BigInteger(positive);
    }
    public static byte[] ToBytes(BigInteger value) {
        if (value.Sign < 0) throw new ArgumentOutOfRangeException("value");
        if (value.IsZero) return new byte[0];
        var b = value.ToByteArray();
        if (b[b.Length - 1] == 0) Array.Resize(ref b, b.Length - 1);
        return b;
    }
    internal static byte[] Concat(params byte[][] parts) {
        return parts.SelectMany(x => x).ToArray();
    }
    private static byte[] RandomBytes(int count) {
        var b = new byte[count];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
        return b;
    }
    private static byte[] Sha1(byte[] data) {
        using (var hash = SHA1.Create()) return hash.ComputeHash(data);
    }
    private static byte[] Md5(byte[] data) {
        using (var hash = MD5.Create()) return hash.ComputeHash(data);
    }
}
}