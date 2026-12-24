using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Security.Cryptography;
using Albetros.Game;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;

internal static class BotCheck
{
    static byte[] ReadField(BinaryReader r, int max)
    {
        int n = r.ReadInt32();
        if (n < 1 || n > max) throw new InvalidDataException();
        var bytes = r.ReadBytes(n);
        if (bytes.Length != n) throw new EndOfStreamException();
        return bytes;
    }

    // BlowfishExchange.GeneratePacket, with the group from original Albetros.
    static byte[] Agree(byte[] hello, out string response, out byte[] incoming, out byte[] outgoing)
    {
        using (var r = new BinaryReader(new MemoryStream(hello)))
        {
            r.ReadBytes(11);
            if (r.ReadInt32() != hello.Length - 11) throw new InvalidDataException();
            ReadField(r, 12);
            incoming = ReadField(r, 8);
            outgoing = ReadField(r, 8);
            string p = Encoding.ASCII.GetString(ReadField(r, 128));
            string g = Encoding.ASCII.GetString(ReadField(r, 2));
            string y = Encoding.ASCII.GetString(ReadField(r, 128));
            if (p != "E7A69EBDF105F2A6BBDEAD7E798F76A209AD73FB466431E2E7352ED262F8C558F10BEFEA977DE9E21DCEE9B04D245F300ECCBBA03E72630556D011023F9E857F"
                || g != "05" || Encoding.ASCII.GetString(r.ReadBytes(8)) != "TQServer"
                || r.BaseStream.Position != hello.Length) throw new InvalidDataException();
            var group = new DHParameters(new BigInteger(p, 16), new BigInteger(g, 16));
            var generator = new DHKeyPairGenerator();
            generator.Init(new DHKeyGenerationParameters(new SecureRandom(), group));
            var pair = generator.GenerateKeyPair();
            response = BitConverter.ToString(((DHPublicKeyParameters)pair.Public).Y.ToByteArrayUnsigned()).Replace("-", "");
            var dh = new DHBasicAgreement();
            dh.Init(pair.Private);
            var bytes = dh.CalculateAgreement(new DHPublicKeyParameters(new BigInteger(y, 16), group)).ToByteArrayUnsigned();
            Array.Resize(ref bytes, (group.P.BitLength + 7) / 8);
            return bytes;
        }
    }

    // Exercise the actual internal Game cipher without changing its public API.
    static void GameCheck()
    {
        var exchange = new DHKeyExchange.ServerKeyExchange();
        string reply;
        byte[] incoming, outgoing;
        var secret = Agree(exchange.CreateServerKeyPacket(), out reply, out incoming, out outgoing);
        var cipher = typeof(DHKeyExchange).Assembly.GetType("Albetros.Game.Native5987CastCipher", true);
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
        var key = (byte[])cipher.GetMethod("DeriveSessionKey", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { secret });
        Array.Clear(secret, 0, secret.Length);
        var client = Activator.CreateInstance(cipher, instance, null, new object[] { key }, null);
        cipher.GetMethod("Rekey", instance).Invoke(client, new object[] { key, outgoing, incoming });
        Array.Clear(key, 0, key.Length);
        var server = Activator.CreateInstance(cipher, instance, null, new object[] { new byte[16] }, null);
        exchange.GetType().GetMethod("HandleNativeClientKeyPacket", instance)
            .Invoke(exchange, new object[] { reply, server });
        foreach (var sender in new[] { client, server })
        {
            var receiver = sender == client ? server : client;
            var plain = Encoding.ASCII.GetBytes("Offline CAST round trip");
            var data = (byte[])plain.Clone();
            cipher.GetMethod("Encrypt", instance).Invoke(sender, new object[] { data });
            if (data.SequenceEqual(plain)) throw new InvalidDataException();
            cipher.GetMethod("Decrypt", instance).Invoke(receiver, new object[] { data });
            if (!data.SequenceEqual(plain)) throw new InvalidDataException();
        }
    }

    static int Main(string[] args)
    {
        if (args.Length != 1 || args[0] != "--check") return 2;
        string stage = "BOT1";
        try
        {
            using (var hash = SHA256.Create())
            using (var file = File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Albetros.Game.exe")))
                if (BitConverter.ToString(hash.ComputeHash(file)).Replace("-", "") != BotPins.Game)
                    throw new InvalidDataException();
            BotLogin.Check();
            GameCheck();
            Console.WriteLine("BOT1_OFFLINE_PASS");
            stage = "BOT3";
            BotPlan.Check(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "basic.txt"));
            Console.WriteLine("BOT3_OFFLINE_PASS");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(stage + "_OFFLINE_FAIL " + e.GetBaseException().GetType().Name);
            return 1;
        }
    }
}
