using System;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Parameters;

namespace Albetros.Compatibility
{
    // CFB64 streaming candidate adapted from existing ManagedCfb64.
    // CAST5, not Blowfish. OpenSSL CAST_set_key caps the input at 16 bytes.
    // Legacy interoperability only; this is not modern secure transport.
    public sealed class ManagedCastCfb64
    {
        private readonly object gate = new object();
        private readonly byte[] encIv = new byte[8], decIv = new byte[8];
        private Cast5Engine engine;
        private int encOffset, decOffset;

        public void SetKey(byte[] key)
        {
            if (key == null || key.Length < 5) throw new ArgumentException("Expected at least 5 key bytes.");
            var effective = new byte[Math.Min(16, key.Length)];
            Buffer.BlockCopy(key, 0, effective, 0, effective.Length);
            try
            {
                lock (gate)
                {
                    var next = new Cast5Engine();
                    next.Init(true, new KeyParameter(effective));
                    engine = next;
                    encOffset = decOffset = 0;
                }
            }
            finally { Array.Clear(effective, 0, effective.Length); }
        }
        public byte[] EncryptIV { set { lock (gate) CopyIv(value, encIv); } }
        public byte[] DecryptIV { set { lock (gate) CopyIv(value, decIv); } }
        private static void CopyIv(byte[] value, byte[] target)
        {
            if (value == null || value.Length != 8) throw new ArgumentException("Expected 8-byte IV.");
            Buffer.BlockCopy(value, 0, target, 0, 8);
        }
        public byte[] Encrypt(byte[] input) { lock (gate) return Transform(input, encIv, ref encOffset, true); }
        public byte[] Decrypt(byte[] input) { lock (gate) return Transform(input, decIv, ref decOffset, false); }
        private byte[] Transform(byte[] input, byte[] iv, ref int offset, bool encrypt)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (engine == null) throw new InvalidOperationException("CAST key not initialized.");
            var output = new byte[input.Length];
            for (int i = 0; i < input.Length; i++)
            {
                if (offset == 0) engine.ProcessBlock(iv, 0, iv, 0);
                byte result = (byte)(input[i] ^ iv[offset]);
                output[i] = result;
                iv[offset] = encrypt ? result : input[i];
                offset = (offset + 1) & 7;
            }
            return output;
        }
    }
}
