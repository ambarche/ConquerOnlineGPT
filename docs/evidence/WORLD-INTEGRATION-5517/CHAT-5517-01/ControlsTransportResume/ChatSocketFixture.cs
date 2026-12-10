using System;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Albetros.Core;
using Albetros.Core.Enum;
using Albetros.Encryption;
using Albetros.Game;
using Albetros.Game.Packet;

// Fixture process owns only ephemeral loopback sockets and synthetic in-memory players.
// It does not run Kernel startup, authentication, database or real realm entry points.
internal static class ChatSocketFixture
{
    static int checks;
    static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
        checks++;
    }

    sealed class Peer : IDisposable
    {
        public readonly Socket Client;
        public readonly Player Server;
        private readonly GameCryptography cipher = new GameCryptography(Encoding.ASCII.GetBytes(Common.GameKey));
        public Peer(uint id, string name)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                Client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                Client.ReceiveTimeout = 3000;
                Client.Connect(listener.LocalEndpoint);
                Socket server = listener.AcceptSocket();
                server.SendTimeout = 3000;
                Server = new Player(server) { UID = id, Name = name, Exchanging = false, FinishedLogin = true };
                if (!Kernel.Clients.TryAdd(id, Server)) throw new InvalidOperationException("duplicate fixture identity");
            }
            finally { listener.Stop(); }
        }
        public byte[] ReadFrame()
        {
            byte[] header = Read(4);
            cipher.Decrypt(header);
            int size = BitConverter.ToUInt16(header, 0);
            if (size < 4 || size > 1024) throw new InvalidOperationException("invalid decrypted length " + size);
            byte[] tail = Read(size + 4);
            cipher.Decrypt(tail);
            byte[] full = header.Concat(tail).ToArray();
            if (Encoding.ASCII.GetString(full, size, 8) != "TQServer") throw new InvalidOperationException("invalid encrypted stream footer");
            return full;
        }
        byte[] Read(int size)
        {
            byte[] bytes = new byte[size];
            int pos = 0;
            while (pos != size)
            {
                int n = Client.Receive(bytes, pos, size - pos, SocketFlags.None);
                if (n <= 0) throw new InvalidOperationException("fixture socket closed");
                pos += n;
            }
            return bytes;
        }
        public bool Quiet() { return !Client.Poll(100000, SelectMode.SelectRead); }
        public void Dispose()
        {
            Player current;
            if (Kernel.Clients.TryGetValue(Server.UID, out current) && Object.ReferenceEquals(current, Server))
                Kernel.Clients.TryRemove(Server.UID, out current);
            Server.Client.Dispose();
            Client.Dispose();
        }
    }
    static byte[] Request(uint channel, string sender, string words)
    {
        string[] strings = { sender, "ALLUSERS", "", words };
        int len = 32 + strings.Sum(x => x.Length);
        byte[] bytes = new byte[len + 8];
        Buffer.BlockCopy(BitConverter.GetBytes((ushort)len), 0, bytes, 0, 2);
        Buffer.BlockCopy(BitConverter.GetBytes((ushort)1004), 0, bytes, 2, 2);
        Buffer.BlockCopy(BitConverter.GetBytes(channel), 0, bytes, 8, 4);
        bytes[24] = 4;
        int pos = 25;
        foreach (string s in strings)
        {
            bytes[pos++] = (byte)s.Length;
            pos += Encoding.ASCII.GetBytes(s, 0, s.Length, bytes, pos);
        }
        Encoding.ASCII.GetBytes("TQClient").CopyTo(bytes, len);
        return bytes;
    }
    static string[] Strings(byte[] frame, uint channel)
    {
        if (BitConverter.ToUInt16(frame, 2) != 1004 || BitConverter.ToUInt32(frame, 8) != channel || frame[24] != 4)
            throw new InvalidOperationException("unexpected fixture output channel/opcode");
        int pos = 25;
        string[] result = new string[4];
        for (int i = 0; i < 4; i++)
        {
            int len = frame[pos++];
            result[i] = Encoding.ASCII.GetString(frame, pos, len);
            pos += len;
        }
        return result;
    }
    static void Expect(Peer peer, uint channel, string sender, string words)
    {
        string[] message = Strings(peer.ReadFrame(), channel);
        if (message[0] != sender || message[3] != words) throw new InvalidOperationException("unexpected fixture message");
    }
    static bool Deliver(Player p, TalkPacket message)
    {
        var m = typeof(Player).GetMethod("TrySendLegacyChat", BindingFlags.Instance | BindingFlags.NonPublic);
        return (bool)m.Invoke(p, new object[] { message });
    }
    static void Dispatch(Peer p, uint channel, string words)
    { p.Server.Handler.Handle(Request(channel, "FakeSender", words)); }

    static int Main()
    {
        Environment.SetEnvironmentVariable("ALBETROS_GAME_NATIVE5987", null);
        Environment.SetEnvironmentVariable("ALBETROS_LOCAL_DB_CONNECTION", null);
        try
        {
            if (Kernel.Clients.Count != 0) throw new InvalidOperationException("fixture registry not empty");
            using (var a = new Peer(101, "Leader"))
            using (var b = new Peer(102, "Member"))
            using (var c = new Peer(103, "Outsider"))
            {
                var team = new TeamClass { Leader = a.Server };
                team.Members.Add(b.Server);
                a.Server.Team = team;
                b.Server.Team = team;
                Dispatch(a, 2003, "first");
                Expect(a, 2003, "Leader", "first");
                Expect(b, 2003, "Leader", "first");
                Check(c.Quiet(), "actual encrypted TCP Team peer delivery and outsider isolation");
                Dispatch(c, 2003, "reject");
                Expect(c, 2005, "SYSTEM", "You are not in a team.");
                Check(a.Quiet() && b.Quiet(), "nonmember cannot send Team");
                const int count = 24;
                Task t1 = Task.Run(() => { for (int i = 0; i < count; i++) Dispatch(a, 2003, "A" + i); });
                Task t2 = Task.Run(() => { for (int i = 0; i < count; i++) Dispatch(b, 2003, "B" + i); });
                if (!Task.WaitAll(new[] { t1, t2 }, 10000)) throw new TimeoutException("concurrent fixture sends");
                foreach (Peer peer in new[] { a, b })
                {
                    var received = new HashSet<string>();
                    for (int i = 0; i < count * 2; i++)
                    {
                        string[] values = Strings(peer.ReadFrame(), 2003);
                        string text = values[3];
                        if (values[0] != (text.StartsWith("A") ? "Leader" : "Member") || !received.Add(text))
                            throw new InvalidOperationException("duplicate or wrong sender");
                    }
                    Check(Enumerable.Range(0, count).All(i => received.Contains("A" + i) && received.Contains("B" + i)),
                          "concurrent encrypted delivery complete to " + peer.Server.Name);
                }
                Check(c.Quiet(), "concurrent sends exclude outsider");
                Player removed;
                if (!Kernel.Clients.TryRemove(b.Server.UID, out removed)) throw new InvalidOperationException("remove failed");
                using (var replacement = new Peer(102, "Member"))
                {
                    Dispatch(a, 2003, "after replacement");
                    Expect(a, 2003, "Leader", "after replacement");
                    Check(b.Quiet() && replacement.Quiet() && c.Quiet(), "stale socket and replacement excluded from old Team");
                    Check(!Deliver(b.Server, new TalkPacket("Leader", "ALLUSERS", "stale", "", 0xffffffu, ChatType.Team)), "direct stale session send rejected");
                    Dispatch(replacement, 2003, "not joined");
                    Expect(replacement, 2005, "SYSTEM", "You are not in a team.");
                    Check(a.Quiet(), "replacement cannot inherit Team membership");
                    replacement.Server.Exchanging = true;
                    Check(!Deliver(replacement.Server, new TalkPacket("Leader", "ALLUSERS", "early", "", 0xffffffu, ChatType.World)), "handshake-incomplete recipient rejected");
                    replacement.Server.Exchanging = false;
                    replacement.Server.FinishedLogin = false;
                    Check(!Deliver(replacement.Server, new TalkPacket("Leader", "ALLUSERS", "early", "", 0xffffffu, ChatType.World)), "world-entry-incomplete recipient rejected");
                    replacement.Server.FinishedLogin = true;
                    Check(Deliver(replacement.Server, new TalkPacket("Leader", "ALLUSERS", "world transport", "", 0xffffffu, ChatType.World)), "qualified World transport accepted");
                    Expect(replacement, 2021, "Leader", "world transport");
                    Check(replacement.Quiet(), "single World frame and no duplicate");
                }
                Dispatch(c, 2021, "dead");
                Expect(c, 2005, "SYSTEM", "World chat is unavailable while dead.");
                Check(a.Quiet(), "dead World sender cannot broadcast");
            }
            Check(Kernel.Clients.Count == 0, "fixture sockets and registry released");
            Console.WriteLine("CHAT_TCP_FIXTURE_TOTAL " + checks + " PASS");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
