using System;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities;

namespace Albetros.Compatibility
{
    public sealed class ManagedAlbetrosDh
    {
        private readonly BigInteger p, g;
        private BigInteger privateKey, publicKey;
        public ManagedAlbetrosDh()
        {
            p = new BigInteger("E7A69EBDF105F2A6BBDEAD7E798F76A209AD73FB466431E2E7352ED262F8C558F10BEFEA977DE9E21DCEE9B04D245F300ECCBBA03E72630556D011023F9E857F", 16); g = new BigInteger("05", 16);
            if (p.BitLength != 512 || g.CompareTo(BigInteger.Two) < 0 || g.CompareTo(p.Subtract(BigInteger.Two)) > 0)
                throw new ArgumentException("Unexpected legacy group.");
        }
        public void GenerateKeys()
        {
            privateKey = BigIntegers.CreateRandomInRange(BigInteger.Two, p.Subtract(BigInteger.Two), new SecureRandom());
            publicKey = g.ModPow(privateKey, p);
        }
        public string PublicKeyHex
        {
            get
            {
                if (publicKey == null) throw new InvalidOperationException("DH not initialized.");
                string value = publicKey.ToString(16).ToUpperInvariant();
                return value.Length % 2 == 0 ? value : "0" + value;
            }
        }
        public byte[] ComputeKey(string peerHex)
        {
            if (privateKey == null || String.IsNullOrEmpty(peerHex) || peerHex.Length > 128
                || !System.Text.RegularExpressions.Regex.IsMatch(peerHex, @"\A[0-9a-fA-F]+\z"))
                throw new ArgumentException("Invalid legacy peer key.");
            var peer = new BigInteger(peerHex, 16);
            if (peer.CompareTo(BigInteger.Two) < 0 || peer.CompareTo(p.Subtract(BigInteger.Two)) > 0)
                throw new ArgumentException("Invalid legacy peer range.");
            var secret = peer.ModPow(privateKey, p);
            if (secret.CompareTo(BigInteger.One) <= 0) throw new ArgumentException("Trivial legacy agreement.");
            return FormatSecret(secret, (p.BitLength + 7) / 8);
        }
        internal static byte[] FormatSecret(BigInteger secret, int length)
        {
            byte[] bytes = secret.ToByteArrayUnsigned();
            var buffer = new byte[length];
            // Original wrapper allocated DH_size bytes and ignored DH_compute_key length.
            // OpenSSL wrote the minimal unsigned big-endian secret at offset zero.
            Buffer.BlockCopy(bytes, 0, buffer, 0, bytes.Length);
            return buffer;
        }
    }
}
