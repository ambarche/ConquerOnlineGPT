using System;
using System.IO;
using Albetros.Encryption;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;

namespace Albetros.Game
{
    public static class DHKeyExchange
    {
        public class ServerKeyExchange
        {
            // Legacy compatibility only; preserve existing wire group, not a modern security claim.
            DHParameters _dhParameters;
            DHPrivateKeyParameters _dhPrivate;
            byte[] _serverIv;
            byte[] _clientIv;

            public byte[] CreateServerKeyPacket()
            {
                _clientIv = new byte[8];
                _serverIv = new byte[8];
                string P = "E7A69EBDF105F2A6BBDEAD7E798F76A209AD73FB466431E2E7352ED262F8C558F10BEFEA977DE9E21DCEE9B04D245F300ECCBBA03E72630556D011023F9E857F";
                string G = "05";
                _dhParameters = new DHParameters(new BigInteger(P, 16), new BigInteger(G, 16));
                var generator = new DHKeyPairGenerator();
                generator.Init(new DHKeyGenerationParameters(new SecureRandom(), _dhParameters));
                var pair = generator.GenerateKeyPair();
                _dhPrivate = (DHPrivateKeyParameters)pair.Private;
                var publicValue = (DHPublicKeyParameters)pair.Public;
                return GeneratePacket(_serverIv, _clientIv, P, G, FormatLegacyPublic(publicValue.Y));
            }

            private static string FormatLegacyPublic(BigInteger value)
            {
                // BN_bn2hex emits uppercase byte-aligned hex for positive nonzero values.
                if (value == null || value.SignValue <= 0)
                    throw new InvalidOperationException("Invalid DH public value.");
                return BitConverter.ToString(value.ToByteArrayUnsigned()).Replace("-", "");
            }

            private byte[] ComputeLegacyKey(string publicKey)
            {
                if (_dhParameters == null || _dhPrivate == null)
                    throw new InvalidOperationException("DH exchange not initialized.");
                // Keep library peer validation; never override unsafe-parameter checks.
                var peer = new DHPublicKeyParameters(new BigInteger(publicKey, 16), _dhParameters);
                var agreement = new DHBasicAgreement();
                agreement.Init(_dhPrivate);
                byte[] minimal = agreement.CalculateAgreement(peer).ToByteArrayUnsigned();
                try
                {
                    // Original wrapper allocates DH_size and returns the entire buffer.
                    // DH_compute_key writes minimal unsigned bytes at offset zero.
                    int width = (_dhParameters.P.BitLength + 7) / 8;
                    if (minimal.Length == 0 || minimal.Length > width)
                        throw new InvalidOperationException("Unexpected DH result width.");
                    var result = new byte[width];
                    Buffer.BlockCopy(minimal, 0, result, 0, minimal.Length);
                    return result;
                }
                finally { Array.Clear(minimal, 0, minimal.Length); }
            }

            public GameCryptography HandleClientKeyPacket(string PublicKey, GameCryptography cryptographer)
            {
                byte[] key = ComputeLegacyKey(PublicKey);
                // Diagnostic metadata only: never print key material or IV bytes.
                cryptographer.SetKey(key);
                cryptographer.SetIvs(_clientIv, _serverIv);
                return cryptographer;
            }
            internal void HandleNativeClientKeyPacket(string publicKey, Native5987CastCipher cryptographer)
            {
                byte[] key = ComputeLegacyKey(publicKey);
                try
                {
                    byte[] sessionKey = Native5987CastCipher.DeriveSessionKey(key);
                    try { cryptographer.Rekey(sessionKey, _clientIv, _serverIv); }
                    finally { Array.Clear(sessionKey, 0, sessionKey.Length); }
                }
                finally { if (key != null) Array.Clear(key, 0, key.Length); }
            }

            public byte[] GeneratePacket(byte[] ServerIV1, byte[] ServerIV2, string P, string G, string ServerPublicKey)
            {
                int PAD_LEN = 11;
                int _junk_len = 12;
                string tqs = "TQServer";
                MemoryStream ms = new MemoryStream();
                byte[] pad = new byte[PAD_LEN];
                Kernel.RND.NextBytes(pad);
                byte[] junk = new byte[_junk_len];
                Kernel.RND.NextBytes(junk);
                int size = 47 + P.Length + G.Length + ServerPublicKey.Length + 12 + 8 + 8;
                BinaryWriter bw = new BinaryWriter(ms);
                bw.Write(pad);
                bw.Write(size - PAD_LEN);
                bw.Write((UInt32)_junk_len);
                bw.Write(junk);
                bw.Write((UInt32)ServerIV2.Length);
                bw.Write(ServerIV2);
                bw.Write((UInt32)ServerIV1.Length);
                bw.Write(ServerIV1);
                bw.Write((UInt32)P.ToCharArray().Length);
                foreach (char fP in P.ToCharArray())
                {
                    bw.BaseStream.WriteByte((byte)fP);
                }
                bw.Write((UInt32)G.ToCharArray().Length);
                foreach (char fG in G.ToCharArray())
                {
                    bw.BaseStream.WriteByte((byte)fG);
                }
                bw.Write((UInt32)ServerPublicKey.ToCharArray().Length);
                foreach (char SPK in ServerPublicKey.ToCharArray())
                {
                    bw.BaseStream.WriteByte((byte)SPK);
                }
                foreach (char tq in tqs.ToCharArray())
                {
                    bw.BaseStream.WriteByte((byte)tq);
                }
                byte[] Packet = new byte[ms.Length];
                Packet = ms.ToArray();
                ms.Close();
                return Packet;
            }
        }
    }
}

