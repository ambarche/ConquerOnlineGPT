using System;
using Canyon.Network.Security.BouncyCastle;

namespace Albetros.Game
{
    // Qualified legacy protocol compatibility only. Each connection owns both CFB states.
    internal sealed class Native5987CastCipher
    {
        private Cast5Engine engine;
        private readonly byte[] encryptIv = new byte[8], decryptIv = new byte[8];
        private int encryptOffset, decryptOffset;

        internal Native5987CastCipher(byte[] key)
        {
            Rekey(key, new byte[8], new byte[8]);
        }

        internal void Rekey(byte[] key, byte[] outgoingIv, byte[] incomingIv)
        {
            if (key == null || key.Length == 0) throw new ArgumentException("Missing CAST key");
            if (outgoingIv == null || outgoingIv.Length != 8 || incomingIv == null || incomingIv.Length != 8)
                throw new ArgumentException("Expected eight-byte IVs");
            byte[] effective = new byte[Math.Min(key.Length, 16)];
            Buffer.BlockCopy(key, 0, effective, 0, effective.Length);
            try
            {
                lock (this)
                {
                    var next = new Cast5Engine(Cast5Profile.Native5987);
                    next.SetKey(effective);
                    if (engine != null) engine.Clear();
                    engine = next;
                    Buffer.BlockCopy(outgoingIv, 0, encryptIv, 0, 8);
                    Buffer.BlockCopy(incomingIv, 0, decryptIv, 0, 8);
                    encryptOffset = decryptOffset = 0;
                }
            }
            finally { Array.Clear(effective, 0, effective.Length); }
        }

        // Native5987 client uses a lowercase MD5 hex string over the C-string
        // prefix of the DH result, then MD5 over two copies of that hex string.
        // Protocol interoperability only; not a password hash or modern KDF.
        internal static byte[] DeriveSessionKey(byte[] secret)
        {
            if (secret == null || secret.Length == 0) throw new ArgumentException("Missing DH result");
            int length = Array.IndexOf(secret, (byte)0);
            if (length < 0) length = secret.Length;
            var result = new byte[64];
            var twice = new byte[64];
            byte[] first = null, second = null;
            try
            {
                using (var md5 = System.Security.Cryptography.MD5.Create())
                {
                    first = md5.ComputeHash(secret, 0, length);
                    WriteLowerHex(first, result, 0);
                    Buffer.BlockCopy(result, 0, twice, 0, 32);
                    Buffer.BlockCopy(result, 0, twice, 32, 32);
                    second = md5.ComputeHash(twice);
                    WriteLowerHex(second, result, 32);
                }
                return result;
            }
            catch { Array.Clear(result, 0, result.Length); throw; }
            finally
            {
                Array.Clear(twice, 0, twice.Length);
                if (first != null) Array.Clear(first, 0, first.Length);
                if (second != null) Array.Clear(second, 0, second.Length);
            }
        }

        private static void WriteLowerHex(byte[] value, byte[] target, int offset)
        {
            const string digits = "0123456789abcdef";
            for (int i = 0; i < value.Length; i++)
            {
                target[offset + i * 2] = (byte)digits[value[i] >> 4];
                target[offset + i * 2 + 1] = (byte)digits[value[i] & 15];
            }
        }
        internal void Encrypt(byte[] buffer)
        {
            lock (this) Transform(buffer, encryptIv, ref encryptOffset, true);
        }

        internal void Decrypt(byte[] buffer)
        {
            lock (this) Transform(buffer, decryptIv, ref decryptOffset, false);
        }

        private void Transform(byte[] buffer, byte[] iv, ref int offset, bool encrypt)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            engine.TransformCfb64(buffer, buffer, iv, ref offset, encrypt);
        }
    }
}
