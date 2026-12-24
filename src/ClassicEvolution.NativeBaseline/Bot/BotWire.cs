using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using Albetros.Game;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using F = Albetros.Login.Native5987Frames;

// The other end of Albetros.Encryption LoginCipher (original AuthCrypt.cs): the same key tables, the steps in reverse order.
internal sealed class BotLoginCipher
{
    static readonly byte[] Key1 = new byte[256], Key2 = new byte[256];
    ushort sent, received;

    static BotLoginCipher()
    {
        byte a = 0x9D, b = 0x62;
        for (int i = 0; i < 256; ++i)
        {
            Key1[i] = a;
            Key2[i] = b;
            a = (byte)((0x0F + (byte)(a * 0xFA)) * a + 0x13);
            b = (byte)((0x79 - (byte)(b * 0x5C)) * b + 0x6D);
        }
    }

    static void Turn(byte[] bytes, ref ushort counter)
    {
        for (int i = 0; i < bytes.Length; ++i)
        {
            int v = bytes[i] ^ Key1[counter & 255] ^ Key2[counter >> 8];
            bytes[i] = (byte)((v >> 4 | v << 4) ^ 0xAB);
            counter = (ushort)(counter + 1);
        }
    }

    internal void Encrypt(byte[] bytes) { Turn(bytes, ref sent); }
    internal void Decrypt(byte[] bytes) { Turn(bytes, ref received); }
}

// The CAST cipher of the Game program itself; the build pins the hash of that file.
internal sealed class BotCast
{
    static readonly Type Cipher = typeof(DHKeyExchange).Assembly.GetType("Albetros.Game.Native5987CastCipher", true);
    const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic;
    internal readonly object Inner;
    internal readonly Action<byte[]> Encrypt, Decrypt;

    internal BotCast(byte[] key)
    {
        Inner = Activator.CreateInstance(Cipher, Own, null, new object[] { key }, null);
        Encrypt = (Action<byte[]>)Delegate.CreateDelegate(typeof(Action<byte[]>), Inner, Cipher.GetMethod("Encrypt", Own));
        Decrypt = (Action<byte[]>)Delegate.CreateDelegate(typeof(Action<byte[]>), Inner, Cipher.GetMethod("Decrypt", Own));
    }

    // Player.CreateNative5987Cryptographer: both ends start with this key and empty vectors.
    internal static BotCast Start() { return new BotCast(Encoding.ASCII.GetBytes("C238xs65pjy7HU9Q")); }

    internal void Rekey(byte[] secret, byte[] outgoing, byte[] incoming)
    {
        var key = (byte[])Cipher.GetMethod("DeriveSessionKey", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { secret });
        try { Cipher.GetMethod("Rekey", Own).Invoke(Inner, new object[] { key, outgoing, incoming }); }
        finally { Array.Clear(key, 0, key.Length); }
    }
}

internal sealed class BotTicket
{
    internal uint Token, Uid, Port;
}

internal static class BotBytes
{
    internal static byte[] Read(Stream stream, int count)
    {
        var bytes = new byte[count];
        int have = 0;
        while (have < count)
        {
            int n = stream.Read(bytes, have, count - have);
            if (n <= 0) throw new EndOfStreamException("The server closed the connection");
            have += n;
        }
        return bytes;
    }

    // Body and the 8 bytes of the footer.
    internal static byte[] Frame(int body, ushort id)
    {
        var p = new byte[body + 8];
        Put16(p, 0, body);
        Put16(p, 2, id);
        return p;
    }

    internal static void Put16(byte[] p, int at, int value) { p[at] = (byte)value; p[at + 1] = (byte)(value >> 8); }
    internal static void Put32(byte[] p, int at, uint value) { BitConverter.GetBytes(value).CopyTo(p, at); }
}

// Login: whole length in the header, no footer.
internal sealed class BotLoginWire
{
    readonly Stream stream;
    readonly BotLoginCipher cipher = new BotLoginCipher();

    internal BotLoginWire(Stream stream) { this.stream = stream; }

    void Send(byte[] frame)
    {
        var copy = (byte[])frame.Clone();
        cipher.Encrypt(copy);
        stream.Write(copy, 0, copy.Length);
        stream.Flush();
    }

    byte[] Receive(ushort id)
    {
        var head = BotBytes.Read(stream, 4);
        cipher.Decrypt(head);
        int size = BitConverter.ToUInt16(head, 0), type = BitConverter.ToUInt16(head, 2);
        if (size < 4 || size > 4096) throw new InvalidDataException("Login message with length " + size);
        var rest = BotBytes.Read(stream, size - 4);
        cipher.Decrypt(rest);
        var frame = head.Concat(rest).ToArray();
        // A refusal comes as 1055 in place of the challenge too.
        if (type == 1055 && id != 1055) Ticket(frame);
        if (type != id) throw new InvalidDataException("Login sent " + type + " in place of " + id);
        return frame;
    }

    // Original AuthResponsePacket: ticket, account, port. A refusal has no port and the reason in place of the account.
    static BotTicket Ticket(byte[] frame)
    {
        if (frame.Length != 54) throw new InvalidDataException("1055 with length " + frame.Length);
        var ticket = new BotTicket { Token = BitConverter.ToUInt32(frame, 4), Uid = BitConverter.ToUInt32(frame, 8), Port = BitConverter.ToUInt32(frame, 12) };
        if (ticket.Port == 0) throw new InvalidOperationException("Login refused, reason " + ticket.Uid);
        if (ticket.Token == 0 || ticket.Uid == 0) throw new InvalidDataException("Login sent an empty ticket");
        return ticket;
    }

    internal BotTicket Run(string name, string realm, byte[] password)
    {
        Receive(1059);
        var request = BotLogin.Request(name, realm);
        Send(request);
        var answer = BotLogin.Answer(request, Receive(F.ChallengeId), password);
        Send(answer);
        return Ticket(Receive(1055));
    }
}

// Game: length of the body in the header and 8 bytes of footer behind it.
internal sealed class BotGameWire
{
    readonly Stream stream;
    readonly BotCast cipher = BotCast.Start();
    readonly object sending = new object();
    internal int BadFooters;

    internal BotGameWire(Stream stream) { this.stream = stream; }

    static byte[] Field(BinaryReader r, int max)
    {
        int n = r.ReadInt32();
        if (n < 1 || n > max) throw new InvalidDataException("Key exchange field");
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
            if (r.ReadInt32() != hello.Length - 11) throw new InvalidDataException("Key exchange length");
            Field(r, 12);
            incoming = Field(r, 8);
            outgoing = Field(r, 8);
            string p = Encoding.ASCII.GetString(Field(r, 128));
            string g = Encoding.ASCII.GetString(Field(r, 2));
            string y = Encoding.ASCII.GetString(Field(r, 128));
            if (p != "E7A69EBDF105F2A6BBDEAD7E798F76A209AD73FB466431E2E7352ED262F8C558F10BEFEA977DE9E21DCEE9B04D245F300ECCBBA03E72630556D011023F9E857F"
                || g != "05" || Encoding.ASCII.GetString(r.ReadBytes(8)) != "TQServer"
                || r.BaseStream.Position != hello.Length) throw new InvalidDataException("Key exchange group");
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

    internal void Handshake()
    {
        var head = BotBytes.Read(stream, 15);
        cipher.Decrypt(head);
        int size = BitConverter.ToInt32(head, 11);
        if (size < 40 || size > 400) throw new InvalidDataException("Key exchange length");
        var rest = BotBytes.Read(stream, size - 4);
        cipher.Decrypt(rest);
        string mine;
        byte[] incoming, outgoing;
        var secret = Agree(head.Concat(rest).ToArray(), out mine, out incoming, out outgoing);
        // Read by Player.Receive: 7 bytes, length, junk, public number.
        var memory = new MemoryStream();
        var w = new BinaryWriter(memory);
        w.Write(new byte[7]);
        w.Write(4 + 4 + 12 + 4 + mine.Length + 8);
        w.Write(12);
        w.Write(new byte[12]);
        w.Write(mine.Length);
        w.Write(Encoding.ASCII.GetBytes(mine + "TQClient"));
        var reply = memory.ToArray();
        cipher.Encrypt(reply);
        stream.Write(reply, 0, reply.Length);
        stream.Flush();
        cipher.Rekey(secret, outgoing, incoming);
        Array.Clear(secret, 0, secret.Length);
        // Player.Receive takes all it has read as the answer to the key exchange, so 1052 must not come in the same piece.
        Thread.Sleep(300);
    }

    internal void Send(byte[] frame)
    {
        if (frame.Length < 12 || frame.Length > 1024 || BitConverter.ToUInt16(frame, 0) + 8 != frame.Length) throw new ArgumentException("frame");
        var copy = (byte[])frame.Clone();
        Encoding.ASCII.GetBytes("TQClient").CopyTo(copy, copy.Length - 8);
        lock (sending)
        {
            cipher.Encrypt(copy);
            stream.Write(copy, 0, copy.Length);
            stream.Flush();
        }
    }

    internal byte[] Receive()
    {
        var head = BotBytes.Read(stream, 4);
        cipher.Decrypt(head);
        int body = BitConverter.ToUInt16(head, 0);
        if (body < 4 || body > 4096) throw new InvalidDataException("Game message " + BitConverter.ToUInt16(head, 2) + " with length " + body);
        var rest = BotBytes.Read(stream, body + 4);
        cipher.Decrypt(rest);
        if (Encoding.ASCII.GetString(rest, rest.Length - 8, 8) != "TQServer") ++BadFooters;
        return head.Concat(rest).ToArray();
    }
}
