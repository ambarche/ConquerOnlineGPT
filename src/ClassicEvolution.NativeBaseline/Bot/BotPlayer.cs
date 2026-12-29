using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

// JM1: the way of a test player over the open cells of a map that scripts\native_maps.py made from the client.
internal static class BotWay
{
    internal static Albetros.Game.JumpTerrain Terrain(string folder, uint map)
    {
        string root = Path.Combine(folder, "Native5987Maps"), name = "heights/" + map + ".bin";
        return File.ReadLines(Path.Combine(root, "maps.txt")).Any(line => line.StartsWith(name + " ", StringComparison.Ordinal))
            ? new Albetros.Game.JumpTerrain(Path.Combine(root, name)) : null;
    }

    // The map as native_maps.py server_map writes it: number, bytes of the cells, width, height, then one bit for each cell.
    internal static bool[] Load(string folder, uint map, out int width)
    {
        width = 0;
        string file = Path.Combine(folder, "Native5987Maps", "map", "smap", map + ".smap");
        if (!File.Exists(file)) return null;
        var data = File.ReadAllBytes(file);
        width = BitConverter.ToInt32(data, 8);
        var open = new bool[width * BitConverter.ToInt32(data, 12)];
        for (int i = 0; i < open.Length; i++) open[i] = (data[16 + i / 8] >> (i & 7) & 1) != 0;
        return open;
    }

    // The fewest jumps of at most 17 tiles (PacketHandler.NativeJumpAllowed), each after up to two steps towards its end.
    internal static List<int[]> Find(bool[] open, int width, int x, int y, int toX, int toY, Albetros.Game.JumpTerrain terrain)
    {
        int height = open.Length / width;
        if (x < 0 || y < 0 || x >= width || y >= height || toX < 0 || toY < 0 || toX >= width || toY >= height) return null;
        int start = y * width + x, end = toY * width + toX;
        if (!open[end]) return null;
        var from = new int[open.Length];
        for (int i = 0; i < from.Length; i++) from[i] = -1;
        from[start] = start;
        var queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.Count > 0 && from[end] < 0)
        {
            int at = queue.Dequeue(), ax = at % width, ay = at / width;
            for (int ny = Math.Max(0, ay - 17); ny <= Math.Min(height - 1, ay + 17); ny++)
                for (int nx = Math.Max(0, ax - 17); nx <= Math.Min(width - 1, ax + 17); nx++)
                {
                    int next = ny * width + nx;
                    if (!open[next] || from[next] >= 0) continue;
                    if (terrain != null && (Math.Abs(nx - ax) > 1 || Math.Abs(ny - ay) > 1) &&
                        !terrain.Allows(ax, ay, nx, ny, false)) continue;
                    from[next] = at;
                    queue.Enqueue(next);
                }
        }
        if (from[end] < 0) return null;
        var hops = new List<int>();
        for (int at = end; at != start; at = from[at]) hops.Add(at);
        hops.Reverse();
        var way = new List<int[]>();
        foreach (int hop in hops)
        {
            int hx = hop % width, hy = hop / width;
            for (int i = 0; i < 2; i++)
            {
                int sx = x + Math.Sign(hx - x), sy = y + Math.Sign(hy - y);
                if (sx == hx && sy == hy || !open[sy * width + sx]) break;
                if (terrain != null && (Math.Abs(hx - sx) > 1 || Math.Abs(hy - sy) > 1) &&
                    !terrain.Allows(sx, sy, hx, hy, false)) break;
                way.Add(new[] { sx, sy });
                x = sx; y = sy;
            }
            way.Add(new[] { hx, hy });
            x = hx; y = hy;
        }
        return way;
    }
}

// One test player: login, character, and the requests of the client. Layouts: docs\inventory\client5987-packets.md.
internal sealed class BotPlayer : IDisposable
{
    // Original Common.Port and Common.GamePort. Never another address than this PC.
    const int LoginPort = 9959, GamePort = 5816;

    readonly Stream stream;
    readonly TcpClient socket;
    readonly BotGameWire wire;
    readonly BotTicket ticket;
    Thread reader;
    uint lastJump;
    internal readonly BotWorld World = new BotWorld();
    internal bool TestAccount;
    internal int BadFooters { get { return wire.BadFooters; } }

    internal BotPlayer(Stream stream, BotTicket ticket, TcpClient socket)
    {
        this.stream = stream;
        this.ticket = ticket;
        this.socket = socket;
        wire = new BotGameWire(stream);
    }

    internal static bool LocalServer(string address)
    {
        IPAddress ip;
        return IPAddress.TryParse(address, out ip) && ip.ToString() == address &&
            address.StartsWith("169.254.", StringComparison.Ordinal) &&
            System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(n =>
                n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up &&
                n.GetIPProperties().UnicastAddresses.Any(a => ip.Equals(a.Address)));
    }

    static TcpClient Dial(int port, string address)
    {
        if (address != null && !LocalServer(address)) throw new InvalidOperationException("Expected the local private server");
        var client = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
        try { client.Connect(new IPEndPoint(address == null ? IPAddress.Loopback : IPAddress.Parse(address), port)); }
        catch { client.Close(); throw; }
        return client;
    }

    // Login, ticket, Game and the character. A new one gets this name and class when the account has none.
    internal static BotPlayer Enter(string account, string realm, byte[] password, string name, int place, string address, uint peerUid = 0)
    {
        BotTicket ticket;
        using (var login = Dial(LoginPort, address))
        using (var stream = login.GetStream())
        {
            stream.ReadTimeout = stream.WriteTimeout = 15000;
            ticket = new BotLoginWire(stream).Run(account, realm, password);
        }
        if (ticket.Port != GamePort) throw new InvalidDataException("Login names port " + ticket.Port);
        var game = Dial(GamePort, address);
        var player = new BotPlayer(game.GetStream(), ticket, game);
        player.World.Shared = address != null;
        player.TestAccount = (account == "testbot1" && name == "TestBot1") ||
            (account == "testbot2" && name == "TestBot2");
        player.World.PeerUid = peerUid;
        player.World.PeerName = name == "TestBot1" ? "TestBot2" : "TestBot1";
        try { player.Start(name, place); return player; }
        catch
        {
            player.Dispose();
            if (player.World.Retreat) throw new BotVisitorException();
            throw;
        }
    }

    internal void Start(string name, int place)
    {
        if (socket != null) socket.ReceiveTimeout = 15000;
        wire.Handshake();
        if (socket != null) socket.ReceiveTimeout = 0; // the game may be silent
        reader = new Thread(ReadAll) { IsBackground = true, Name = "bot reader" };
        reader.Start();
        wire.Send(Connect(ticket));
        if (Reply(2101, 0) == "NEW_ROLE")
        {
            int before = Spoken();
            wire.Send(Create(ticket.Uid, name, place));
            string answer = Reply(0, before);
            if (answer != "ANSWER_OK") throw new InvalidOperationException("Character refused: " + answer);
            before = Spoken();
            // 0x60D7FF: the client asks once more on the same connection.
            wire.Send(Connect(ticket));
            answer = Reply(2101, before);
            if (answer != "ANSWER_OK") throw new InvalidOperationException("Login after creation: " + answer);
        }
        if (!World.Wait(() => World.Uid != 0, 15000)) throw new InvalidOperationException("No 1006 for the own player: " + World.Failure);
        if (World.Uid != ticket.Uid) throw new InvalidDataException("1006 of another player");
        // The client asks for the next thing when the last one was answered; 132 has no answer.
        foreach (int action in new[] { 74, 75, 76, 77, 78, 97, 251 })
        {
            int asked = action;
            wire.Send(Data(World.Uid, action, 0, 0, 0, 0));
            if (!World.Wait(() => World.Answered.Contains(asked), 15000))
                throw new InvalidOperationException("No answer to login action " + action + ": " + World.Failure);
        }
        wire.Send(Data(World.Uid, 132, 0, 0, 0, 0));
    }

    int Spoken() { lock (World.Sync) return World.Texts.Count; }

    // Login answers come on 2101 and 2100, a refusal as a message box on 2102. Channel 0: any of them.
    string Reply(int channel, int from)
    {
        BotText found = null;
        World.Wait(() => (found = World.Texts.Skip(from).FirstOrDefault(t => channel == 0 ? t.Channel >= 2100 && t.Channel <= 2102 : t.Channel == channel)) != null, 15000);
        if (found == null) throw new InvalidOperationException("The game did not answer the login: " + World.Failure);
        if (channel == 2101 && found.Words != "ANSWER_OK" && found.Words != "NEW_ROLE") throw new InvalidOperationException("Login refused: " + found.Words);
        return found.Words;
    }

    void ReadAll()
    {
        try
        {
            while (!World.Retreat) World.Apply(wire.Receive());
            World.Close("nearby player");
            stream.Dispose();
        }
        catch (Exception e) { World.Close(e.GetBaseException().Message); }
    }

    internal static uint Tick { get { return (uint)Environment.TickCount; } }

    // ConnectPacket: ticket, account, and 16 bytes of text that the server does not use; they stay empty.
    internal static byte[] Connect(BotTicket ticket)
    {
        var p = BotBytes.Frame(28, 1052);
        BotBytes.Put32(p, 4, ticket.Token);
        BotBytes.Put32(p, 8, ticket.Uid);
        return p;
    }

    // 0x78BA49. The place is the one in ini\selectCharacter.ini: even is a man, odd a woman. The network address stays empty.
    internal static byte[] Create(uint account, string name, int place)
    {
        if (name == null || name.Length < 4 || name.Length > 15 || !name.All(c => c < 128 && Char.IsLetterOrDigit(c)) || place < 0 || place > 9)
            throw new ArgumentException("Name or class of the new character");
        var p = BotBytes.Frame(124, 1001);
        Encoding.ASCII.GetBytes(name).CopyTo(p, 24);
        BotBytes.Put16(p, 72, place % 2 == 0 ? 1003 : 2001);
        BotBytes.Put16(p, 74, place);
        BotBytes.Put32(p, 76, account);
        return p;
    }

    // DataPacket.TryDecodeNativeCityRevive, ordinary button (mode zero).
    internal static byte[] CityRevive(uint uid) { return Data(uid, 94, 0, 0, 0, 0); }

    // 0x750910 and 0x750C27.
    internal static byte[] Data(uint uid, int action, uint data, int direction, int x, int y)
    {
        var p = BotBytes.Frame(42, 10010);
        uint now = Tick;
        BotBytes.Put32(p, 4, now);
        BotBytes.Put32(p, 8, uid);
        BotBytes.Put32(p, 12, data);
        BotBytes.Put32(p, 20, now);
        BotBytes.Put16(p, 24, action);
        BotBytes.Put16(p, 26, direction);
        BotBytes.Put16(p, 28, x);
        BotBytes.Put16(p, 30, y);
        return p;
    }

    // 0x7B5936 and 0x7B5984.
    internal static byte[] Step(uint uid, int direction, bool run)
    {
        var p = BotBytes.Frame(24, 10005);
        p[4] = (byte)(direction & 7);
        BotBytes.Put32(p, 8, uid);
        p[12] = (byte)(run ? 1 : 0);
        BotBytes.Put32(p, 16, Tick);
        return p;
    }

    internal static byte[] Say(string from, string to, string words, int channel)
    {
        var texts = new[] { from, to, "", words, "", "", "" }.Select(t => Encoding.Default.GetBytes(t)).ToArray();
        if (texts[0].Length > 15 || texts[1].Length > 15 || texts[3].Length < 1 || texts[3].Length > 255) throw new ArgumentException("Text for the chat");
        var p = BotBytes.Frame(28 + 1 + texts.Sum(t => t.Length + 1) + 3, 1004);
        var now = DateTime.Now;
        BotBytes.Put32(p, 4, Tick);
        BotBytes.Put32(p, 8, 0xffffff);
        BotBytes.Put16(p, 12, channel);
        BotBytes.Put32(p, 16, (uint)(now.Hour * 100 + now.Minute));
        p[28] = 7;
        int at = 29;
        foreach (var t in texts)
        {
            p[at++] = (byte)t.Length;
            t.CopyTo(p, at);
            at += t.Length;
        }
        return p;
    }

    // 0x79E7C1.
    internal static byte[] Click(uint npc)
    {
        var p = BotBytes.Frame(20, 2031);
        BotBytes.Put32(p, 4, Tick);
        BotBytes.Put32(p, 8, npc);
        return p;
    }

    internal static byte[] Choose(int option, string input)
    {
        var text = Encoding.Default.GetBytes(input ?? "");
        if (option < 0 || option > 255 || text.Length > 255) throw new ArgumentException("Answer to an NPC");
        var p = BotBytes.Frame(16 + 1 + (text.Length == 0 ? 0 : 1 + text.Length) + 3, 2032);
        BotBytes.Put32(p, 4, Tick);
        p[14] = (byte)option;
        p[15] = 101; // original DialogAction.Answer
        if (text.Length != 0) { p[16] = 1; p[17] = (byte)text.Length; text.CopyTo(p, 18); }
        return p;
    }

    // 0x75A011; the actions are in the table of 1009.
    internal static byte[] Thing(int action, uint id, uint data1, uint data2)
    {
        var p = BotBytes.Frame(92, 1009);
        BotBytes.Put32(p, 4, Tick);
        BotBytes.Put32(p, 8, id);
        BotBytes.Put32(p, 12, data1);
        BotBytes.Put16(p, 16, action);
        BotBytes.Put32(p, 24, data2);
        return p;
    }

    // 0x7B52BA. The client puts a check value of its own at 12. How it is made is not known and the server does not read it, so it stays empty.
    internal static byte[] Take(uint uid, int x, int y)
    {
        var p = BotBytes.Frame(32, 1101);
        BotBytes.Put32(p, 4, Tick);
        BotBytes.Put32(p, 8, uid);
        BotBytes.Put16(p, 16, x);
        BotBytes.Put16(p, 18, y);
        p[22] = 3;
        return p;
    }

    // Strength, agility, vitality, spirit. 5987 0x7A65AE clears the body and leaves bytes 8..11 zero.
    internal static byte[] Points(uint[] add)
    {
        var p = BotBytes.Frame(28, 1024);
        BotBytes.Put32(p, 4, Tick);
        for (int i = 0; i < 4; i++) BotBytes.Put32(p, 12 + 4 * i, add[i]);
        return p;
    }

    static uint Right16(uint value, int bits) { value &= 0xffff; return (value >> bits | value << (16 - bits)) & 0xffff; }

    // 0x76A185 and following. 2 hit, 28 shoot, 24 skill.
    internal static byte[] Fight(int action, uint uid, uint target, int x, int y, int skill, int level)
    {
        var p = BotBytes.Frame(44, 1022);
        uint now = Tick;
        BotBytes.Put32(p, 4, now);
        BotBytes.Put32(p, 8, now);
        BotBytes.Put32(p, 12, uid);
        if (action == 24)
        {
            // Original InteractPacket.EncodeMagicAttack, and the second mask of the 5987 client at 0x76A246.
            uint t = (target - 0x8b90b51a) ^ uid ^ 0x5f2d2463;
            target = t >> 19 | t << 13;
            x = (int)((Right16((uint)x - 0xdd12, 1) ^ uid ^ 0x2ed6) & 0xffff);
            y = (int)((Right16((uint)y - 0x76de, 5) ^ uid ^ 0xb99b) & 0xffff);
            skill = (int)((Right16((uint)skill - 0x14be, 3) ^ uid ^ 0x915d) & 0xffff);
            level = (int)((((uint)level + 0x100 * (now % 0x100)) ^ 0x3721) & 0xffff);
            if (skill >= 1000 && skill <= 1002 || skill == 1030 || skill == 1125 || skill == 1150 || skill == 1160 || skill == 1165) level ^= 0x6279;
        }
        BotBytes.Put32(p, 16, target);
        BotBytes.Put16(p, 20, x);
        BotBytes.Put16(p, 22, y);
        BotBytes.Put16(p, 24, action);
        BotBytes.Put16(p, 28, skill);
        BotBytes.Put16(p, 30, level);
        return p;
    }

    // The server answers a step or a jump with the same message to everybody, or it puts the player back (108).
    bool Moved(byte[] frame, int x, int y)
    {
        int back;
        lock (World.Sync) back = World.Corrections;
        wire.Send(frame);
        return World.Wait(() => World.Corrections != back || World.X == x && World.Y == y, 3000) && World.Corrections == back;
    }

    internal static byte[] AcceptInvitation()
    {
        // NpcReply.TryDecodeNativeInvitation and the native invitation fixture.
        var reply = BotBytes.Frame(20, 2032);
        reply[14] = 1;
        reply[15] = 6; // DialogAction.Popup
        return reply;
    }

    bool JoinDeathmatch()
    {
        lock (World.Sync) World.Popup = null;
        Talk("/tdm");
        if (!World.Wait(() => World.Popup != null && World.Popup.StartsWith("Team Deathmatch", StringComparison.Ordinal), 5000))
            return false;
        wire.Send(AcceptInvitation());
        return World.Wait(() => World.Map == 1616 && World.X == 54 && World.Y == 65, 5000);
    }

    // PT1: DataAction.ChangeMap. A client in a portal stays on its loading screen until 85 comes back, also when the portal
    // is refused; a correction (108) alone is a failure. Without a place the server looks around its own tile.
    bool Portal(int x, int y)
    {
        int loads;
        lock (World.Sync) loads = World.Loads;
        wire.Send(Data(World.Uid, 85, (uint)(x & 0xffff | y << 16), 0, 0, 0));
        return World.Wait(() => World.Loads > loads, 5000);
    }

    internal bool Walk(int direction, bool run)
    {
        int d = direction & 7, x, y;
        lock (World.Sync) { x = World.X; y = World.Y; }
        // The way of a step is counted in BotWorld; here only that it arrives somewhere else.
        int back;
        lock (World.Sync) back = World.Corrections;
        wire.Send(Step(World.Uid, d, run));
        return World.Wait(() => World.Corrections != back || World.X != x || World.Y != y, 3000) && World.Corrections == back;
    }

    internal bool Jump(int x, int y)
    {
        int fromX, fromY;
        lock (World.Sync) { fromX = World.X; fromY = World.Y; }
        // NativeJumpAllowed: at least 400 ms between two jumps, on both clocks.
        while (lastJump != 0 && unchecked(Tick - lastJump) < 500) Thread.Sleep(20);
        lastJump = Tick;
        return Moved(Data(World.Uid, 137, (uint)(x & 0xffff | y << 16), BotWorld.Direction(x - fromX, y - fromY), fromX, fromY), x, y);
    }

    // JM1: walks and jumps to a far place without being put back once. Null: arrived, else what stopped him.
    string Way(int toX, int toY)
    {
        uint map; int x, y, back;
        lock (World.Sync) { map = World.Map; x = World.X; y = World.Y; back = World.Corrections; }
        int width;
        var open = BotWay.Load(AppDomain.CurrentDomain.BaseDirectory, map, out width);
        if (open == null) return "no map " + map;
        var way = BotWay.Find(open, width, x, y, toX, toY, BotWay.Terrain(AppDomain.CurrentDomain.BaseDirectory, map));
        if (way == null) return "no way from " + x + "," + y;
        foreach (var next in way)
        {
            bool step = Math.Max(Math.Abs(next[0] - x), Math.Abs(next[1] - y)) == 1;
            bool moved = step ? Walk(BotWorld.Direction(next[0] - x, next[1] - y), false) : Jump(next[0], next[1]);
            lock (World.Sync)
                if (!moved || World.Map != map || World.X != next[0] || World.Y != next[1] || World.Corrections != back)
                    return (step ? "step" : "jump") + " from " + x + "," + y + " to " + next[0] + "," + next[1];
            x = next[0]; y = next[1];
            if (step) Thread.Sleep(200); // PacketHandler.StepPause: 150 ms after a step
        }
        return null;
    }

    internal void Talk(string words) { wire.Send(Say(World.Name, "ALLUSERS", words, World.Value(BotWorld.Hp) == 0 ? 2013 : 2000)); }
    internal void Whisper(string to, string words) { wire.Send(Say(World.Name, to, words, 2001)); }

    // The page is complete with the message 100 at its end.
    bool Paged(byte[] frame)
    {
        lock (World.Sync) World.Page = new BotPage();
        wire.Send(frame);
        return World.Wait(() => World.Page.Complete, 5000);
    }

    internal bool Npc(uint uid) { return Paged(Click(uid)); }
    internal void OpenKeeper(uint uid) { wire.Send(Click(uid)); }
    internal static byte[] WarehouseMove(uint npc, uint uid, bool deposit)
    {
        var p = BotBytes.Frame(80, 1102);
        BotBytes.Put32(p, 4, npc);
        p[8] = (byte)(deposit ? 1 : 2);
        p[9] = 10;
        BotBytes.Put32(p, 16, uid);
        return p;
    }
    internal void Store(uint npc, uint uid, bool deposit) { wire.Send(WarehouseMove(npc, uid, deposit)); }
    internal bool Answer(int option, string input) { return Paged(Choose(option, input)); }
    internal void Item(int action, uint id, uint data1, uint data2) { wire.Send(Thing(action, id, data1, data2)); }

    internal void TakeAt(uint uid, int x, int y) { wire.Send(Take(uid, x, y)); }
    internal bool PickUp(uint uid)
    {
        int[] at;
        lock (World.Sync) if (!World.GroundPlace.TryGetValue(uid, out at)) return false;
        TakeAt(uid, at[0], at[1]);
        return World.Wait(() => !World.Ground.ContainsKey(uid), 5000);
    }

    // Place of the target when it is on the screen, else the own place.
    void Aim(uint target, out int x, out int y)
    {
        BotRole role;
        lock (World.Sync)
        {
            bool known = World.Roles.TryGetValue(target, out role);
            x = known ? role.X : World.X;
            y = known ? role.Y : World.Y;
        }
    }

    internal void Attack(uint target, bool shoot)
    {
        int x, y;
        Aim(target, out x, out y);
        wire.Send(Fight(shoot ? 28 : 2, World.Uid, target, x, y, 0, 0));
    }

    internal void Skill(int skill, uint target)
    {
        int x, y, level;
        Aim(target, out x, out y);
        lock (World.Sync) if (!World.Skills.TryGetValue(skill, out level)) throw new InvalidOperationException("The player has no skill " + skill);
        wire.Send(Fight(24, World.Uid, target, x, y, skill, level));
    }

    internal void SkillAt(int skill, int x, int y)
    {
        int level;
        lock (World.Sync) if (!World.Skills.TryGetValue(skill, out level)) throw new InvalidOperationException("The player has no skill " + skill);
        wire.Send(Fight(24, World.Uid, 0, x, y, skill, level));
    }

    // The ping of the client comes back unchanged, so everything sent before it was handled.
    internal bool Settle()
    {
        int before;
        lock (World.Sync) before = World.Pings;
        Thread.Sleep(600); // the server leaves out a ping within half a second of the last one
        wire.Send(Thing(27, World.Uid, 0, 0));
        return World.Wait(() => World.Pings > before, 5000);
    }

    static uint Number(string[] words, int at, uint otherwise)
    {
        return words.Length > at ? UInt32.Parse(words[at]) : otherwise;
    }

    // EM1. Send both inserts before waiting, as the Embed button does.
    bool EmbedStep(uint blade, int place, int slot, params uint[] stones)
    {
        var requests = new List<byte[]>();
        foreach (uint stone in stones)
        {
            var p = BotBytes.Frame(24, 1027);
            BotBytes.Put32(p, 4, Tick);
            BotBytes.Put32(p, 8, World.Uid);
            BotBytes.Put32(p, 12, blade);
            BotBytes.Put32(p, 16, stone);
            BotBytes.Put16(p, 20, slot++);
            BotBytes.Put16(p, 22, stone == 0 ? 1 : 0);
            requests.Add(p);
            wire.Send(p);
        }
        if (!Settle()) return false;
        lock (World.Sync)
        {
            if (World.EmbedReplies.Count != requests.Count) return false;
            foreach (var request in requests)
            {
                var reply = World.EmbedReplies.Dequeue();
                var item = reply.Item2;
                int first = request[22] == 1 && request[20] == 1 ? 255 : 11;
                int second = place == 0 ? 0 : request[20] == 2 && request[22] == 0 ? 1 : 255;
                if (!request.Take(24).SequenceEqual(reply.Item1.Take(24)) || item.Place != place ||
                    item.Gem1 != first || item.Gem2 != second) return false;
            }
            return stones.All(id => id == 0 || !World.Items.ContainsKey(id));
        }
    }

    bool RepeatEmbed(int place)
    {
        if (!TestAccount || World.Shared) return false;
        uint blade;
        uint[] dragons, phoenix;
        lock (World.Sync)
        {
            var items = World.Items.Values;
            var target = items.FirstOrDefault(i => i.Type == 410005 && i.Place == place);
            if (target == null || target.Gem1 != (place == 0 ? 0 : 255) || target.Gem2 != 0) return false;
            blade = target.Uid;
            dragons = items.Where(i => i.Place == 0 && i.Type == 700011).Select(i => i.Uid).ToArray();
            phoenix = items.Where(i => i.Place == 0 && i.Type == 700001).Select(i => i.Uid).ToArray();
        }
        Item(43, blade, 0, 0);
        if (!Settle() || dragons.Length != 2) return false;
        if (place == 0)
            return dragons.All(id => EmbedStep(blade, place, 1, id) && EmbedStep(blade, place, 1, 0));
        return phoenix.Length == 2 &&
            EmbedStep(blade, place, 1, dragons[0], phoenix[0]) &&
            EmbedStep(blade, place, 2, 0) && EmbedStep(blade, place, 1, 0) &&
            EmbedStep(blade, place, 1, dragons[1], phoenix[1]) &&
            EmbedStep(blade, place, 2, 0) && EmbedStep(blade, place, 1, 0);
    }

    // UP1. Import-Albetros blade rows, Canyon costs. One bag and one session throughout.
    internal static bool SingleUpgradeStone(BotItem item, uint material)
    {
        // Albetros Structures/Items.cs caps a single at min(1, StackLimit).
        return item.Place == 0 && item.Type == material && (item.Amount == 0 || item.Amount == 1);
    }

    bool UpgradeBlade(bool quality, uint before, int spend, uint stale, bool chance)
    {
        uint material = quality ? 1088000u : 1088001u;
        BotItem blade;
        int replies, durability;
        HashSet<uint> remaining;
        lock (World.Sync)
        {
            blade = World.Items.Values.Single(i => i.Place == 0 && i.Type == before);
            durability = blade.Durability;
            replies = World.UpgradeReplies;
            remaining = new HashSet<uint>(World.Items.Keys);
            var selected = World.Items.Values.Where(i => SingleUpgradeStone(i, material))
                .OrderBy(i => i.Uid).Take(spend).Select(i => i.Uid).ToList();
            if (selected.Count != spend || remaining.Contains(stale)) return false;
            remaining.ExceptWith(selected);
            if (stale != 0) selected.Insert(0, stale);
            if (stale != 0 && spend > 0) selected.Add(selected.Last());
            // 5987 builders 0x741934 / 0x7418DB. All stones here are singles.
            int count = selected.Count + 2;
            var p = BotBytes.Frame(8 + 4 * count, 2036);
            p[4] = (byte)(quality ? 7 : 6);
            p[5] = (byte)count;
            BotBytes.Put32(p, 8, blade.Uid);
            BotBytes.Put32(p, 12, (uint)selected.Count);
            for (int i = 0; i < selected.Count; ++i) BotBytes.Put32(p, 16 + 4 * i, selected[i]);
            wire.Send(p);
        }
        if (!Settle()) return false;
        lock (World.Sync)
        {
            if (World.UpgradeReplies != replies + 1 || World.UpgradeUid != blade.Uid ||
                World.UpgradeAction != (quality ? 19 : 20) || World.UpgradeResult > 1 ||
                !remaining.SetEquals(World.Items.Keys)) return false;
            var item = World.Items[blade.Uid];
            if (item.Place != 0) return false;
            if (World.UpgradeResult == 1) return spend > 0 && item.Type == before + (quality ? 1u : 10u);
            return (chance || spend == 0) && item.Type == before &&
                item.Durability == (chance ? durability / 2 : durability);
        }
    }

    bool RepeatUpgrades()
    {
        if (!TestAccount || World.Shared) return false;
        Item(1, 2888, 1088001, 10);
        if (!Settle()) return false;
        uint stale;
        lock (World.Sync)
        {
            var stones = World.Items.Values.Where(i => i.Place == 0 && i.Type == 1088001).ToArray();
            if (stones.Length != 10 || World.Value(BotWorld.Cp) != 2580) return false;
            stale = stones.Min(i => i.Uid);
        }
        Item(1, 2888, 1088000, 12);
        if (!Settle()) return false;
        lock (World.Sync)
            if (World.Items.Values.Count(i => i.Place == 0 && i.Type == 1088000) != 12 ||
                World.Value(BotWorld.Cp) != 0) return false;
        return UpgradeBlade(false, 410005, 2, 0, false) &&
            UpgradeBlade(false, 410015, 0, stale, false) &&
            UpgradeBlade(false, 410015, 2, stale, false) &&
            UpgradeBlade(false, 410025, 2, 0, false) &&
            UpgradeBlade(true, 410035, 1, 0, false) &&
            UpgradeBlade(true, 410036, 2, stale, false) &&
            UpgradeBlade(true, 410037, 4, 0, false) &&
            UpgradeBlade(true, 410038, 5, 0, false) &&
            UpgradeBlade(false, 410039, 1, 0, true);
    }

    internal static byte[] StatusRequest(uint target)
    {
        var p = BotBytes.Frame(140, 1040);
        BotBytes.Put32(p, 4, Tick);
        BotBytes.Put32(p, 8, target);
        return p;
    }

    // StatWindow.EncodeNative: max life, attack range, defence and the four flat bonuses.
    internal static string StatusValues(byte[] p, uint target)
    {
        if (p == null || p.Length != 148 || BitConverter.ToUInt16(p, 0) != 140 ||
            BitConverter.ToUInt16(p, 2) != 1040 || BitConverter.ToUInt32(p, 8) != target) return null;
        return String.Join(" ", new[] { 12, 20, 24, 28, 104, 108, 112, 116 }
            .Select(at => BitConverter.ToUInt32(p, at).ToString()).ToArray());
    }

    // D29-WAVE: a hit of this caster's skill on this target, with damage, that came after the cursor. Hits before it are stale.
    internal static bool SkillLanded(System.Collections.Generic.IList<BotHit> hits, int cursor, uint caster, int skill, uint target)
    {
        for (int i = Math.Max(0, cursor); i < hits.Count; i++)
        {
            var h = hits[i];
            if (h.From == caster && h.To == target && h.Skill == skill && h.Action == 24 && h.Damage > 0) return true;
        }
        return false;
    }

    // One line, one action. The answer is what the server showed, or REFUSED.
    internal string Do(string line)
    {
        line = line.Trim();
        var words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "";
        int texts = Spoken(), hits;
        lock (World.Sync) hits = World.Hits.Count;
        string rest = line.Length > words[0].Length ? line.Substring(words[0].Length).Trim() : "";
        bool good = true;
        string window = null;
        if (line[0] == '/') { Talk(line); Settle(); }
        else switch (words[0])
        {
            case "state": break;
            case "viplevel": break;
            case "teamcreate":
            case "teamjoin":
            case "teamaccept":
            case "teamdismiss":
            {
                if (!TestAccount || World.Shared) return "REFUSED";
                // Albetros TeamActionID, native [1023] TeamAction.
                int action = words[0] == "teamcreate" ? 0 : words[0] == "teamjoin" ? 1 : words[0] == "teamaccept" ? 5 : 6;
                uint target = action == 0 || action == 6 ? World.Uid : Number(words, 1, 0);
                if (target == 0) return "REFUSED";
                var team = BotBytes.Frame(12, 1023);
                BotBytes.Put16(team, 4, action);
                BotBytes.Put32(team, 8, target);
                wire.Send(team);
                good = Settle();
                break;
            }
            case "vipquestion":
            {
                if (!TestAccount || World.Shared) return "REFUSED";
                uint point = Number(words, 1, 0);
                good = World.Wait(() => {
                    byte[] p;
                    return World.Last.TryGetValue(1128, out p) && p.Length == 40 &&
                        BitConverter.ToUInt32(p, 4) == 2 && BitConverter.ToUInt32(p, 8) == point &&
                        BitConverter.ToUInt32(p, 12) == 30 &&
                        Encoding.ASCII.GetString(p, 16, 16).TrimEnd('\0') == World.PeerName;
                }, 5000);
                break;
            }
            case "boothopen":
            case "boothclose":
            {
                if (!TestAccount || World.Shared) return "REFUSED";
                int x = World.X, y = World.Y;
                bool open = words[0] == "boothopen";
                var booth = Data(World.Uid, open ? 111 : 114, open ? (uint)(x | y << 16) : 0u, 0, x, y);
                if (open)
                {
                    BotBytes.Put32(booth, 20, 0);
                    BotBytes.Put32(booth, 36, UInt32.MaxValue);
                }
                wire.Send(booth);
                good = Settle();
                break;
            }
            case "upgrades": good = RepeatUpgrades(); break;
            case "embedbag": good = RepeatEmbed(0); break;
            case "embedworn": good = RepeatEmbed(4); break;
            case "traderequest":
            case "tradewait":
            {
                if (!TestAccount || World.Shared) return "REFUSED";
                uint peer = Number(words, 1, 0);
                if (peer == 0 || peer == World.Uid) return "REFUSED";
                if (words[0] == "traderequest")
                {
                    var frame = BotBytes.Frame(12, 1056);
                    BotBytes.Put32(frame, 4, peer);
                    BotBytes.Put16(frame, 8, 1);
                    wire.Send(frame);
                    good = Settle();
                }
                else
                {
                    uint action = Number(words, 2, 0);
                    good = Settle() && World.Wait(() => {
                        byte[] frame;
                        return World.Last.TryGetValue(1056, out frame) && frame.Length == 20 &&
                            BitConverter.ToUInt32(frame, 4) == peer && BitConverter.ToUInt16(frame, 8) == action;
                    }, 5000);
                }
                break;
            }
            case "secondlogin":
                if (!TestAccount || World.Shared) return "REFUSED";
                if (!World.Wait(() => World.Closed, 5000)) return "FAILED still connected";
                lock (World.Sync)
                    return World.Texts.Any(t => t.Channel == 2100 && t.Words ==
                        "Your account has just logged in from another place. If that was not you, change your password.")
                        ? "NOTICE AND CLOSED" : "FAILED missing logout notice";
            case "loginnotice": good = Settle(); break;
            case "portal": good = Portal((int)Number(words, 1, 0), (int)Number(words, 2, 0)); break;
            case "vip": // PacketHandler.PersonalVipPoint: mode 0, the place, no name
            {
                var travel = BotBytes.Frame(32, 1128);
                BotBytes.Put32(travel, 4, Number(words, 2, 0)); // 1 asks the team
                BotBytes.Put32(travel, 8, Number(words, 1, 0));
                wire.Send(travel);
                good = Settle();
                break;
            }
            case "remoterepair": Item(15, World.Uid, 0, 0); good = Settle(); break; // 1009 RepairAll
            case "remotewarehouse": // Warehouse.TryDecodeNativeView: mode 0, no item
            {
                lock (World.Sync) World.Last.Remove(1102);
                var view = WarehouseMove(Number(words, 1, 0), 0, true);
                view[8] = 0;
                wire.Send(view);
                good = Settle();
                lock (World.Sync) window = World.Last.ContainsKey(1102) ? "warehouse open" : "warehouse closed";
                break;
            }
            case "jointdm": good = JoinDeathmatch(); break;
            case "boltcheck": good = Settle(); break;
            case "walk": good = Walk((int)Number(words, 1, 0), false); break;
            case "run": good = Walk((int)Number(words, 1, 0), true); break;
            case "jump": good = Jump((int)Number(words, 1, 0), (int)Number(words, 2, 0)); break;
            case "way":
            {
                if (!TestAccount || World.Shared) return "REFUSED";
                string stopped = Way((int)Number(words, 1, 0), (int)Number(words, 2, 0));
                good = stopped == null;
                if (!good) line += ": " + stopped;
                break;
            }
            case "say": Talk(rest); Settle(); break;
            case "whisper": Whisper(words[1], rest.Substring(words[1].Length).Trim()); Settle(); break;
            case "npc": good = Npc(Number(words, 1, 0)); break;
            case "answer": good = Answer((int)Number(words, 1, 0), String.Join(" ", words.Skip(2))); break;
            case "item": Item((int)Number(words, 1, 0), Number(words, 2, 0), Number(words, 3, 0), Number(words, 4, 0)); Settle(); break;
            case "pickup": good = PickUp(Number(words, 1, 0)); break;
            case "stats": good = Settle(); break;
            case "window":
            {
                uint target = Number(words, 1, World.Uid);
                byte[] previous;
                lock (World.Sync) World.Last.TryGetValue(1040, out previous);
                wire.Send(StatusRequest(target));
                good = World.Wait(() => {
                    byte[] reply;
                    return World.Last.TryGetValue(1040, out reply) && reply != previous &&
                        (window = StatusValues(reply, target)) != null;
                }, 5000);
                break;
            }
            case "points": wire.Send(Points(Enumerable.Range(1, 4).Select(i => Number(words, i, 0)).ToArray())); good = Settle(); break;
            case "pk": good = Settle(); break;
            case "charge":
            case "form": good = Settle(); break;
            case "hands": good = Settle(); break;
            case "gone": good = Settle(); break;
            case "detained":
            {
                if (words.Length == 1) { good = Settle(); break; }
                // Reopening must produce the requested window without duplicating equipment.
                int choice = (int)Number(words, 1, 0);
                lock (World.Sync) World.LastDialog = 0;
                wire.Send(Choose(choice, ""));
                good = World.Wait(() => World.LastDialog == (choice == 1 ? 336u : 337u) && !World.DuplicateDetention, 5000);
                break;
            }
            case "traps": good = Settle(); break;
            case "pkmode": wire.Send(Data(World.Uid, 96, Number(words, 1, 0), 0, 0, 0)); Settle(); break; // original PkMode: 0 everybody, 3 only blue and black names
            case "cityrevive": wire.Send(CityRevive(World.Uid)); Settle(); break;
            case "attack": Attack(Number(words, 1, 0), false); Settle(); break;
            case "shoot": Attack(Number(words, 1, 0), true); Settle(); break;
            case "skill": Skill((int)Number(words, 1, 0), Number(words, 2, World.Uid)); Settle(); break;
            // D29-WAVE: cast, then wait on the same hit cursor (taken above, before the cast) until this caster's hit of that
            // skill on that target lands or the bounded time ends. A hit between two commands can no longer fall through.
            case "skillwait":
            {
                int skill = (int)Number(words, 1, 0);
                uint target = Number(words, 2, World.Uid);
                int limit = (int)Math.Min(Number(words, 3, 2000), 5000u);
                Skill(skill, target);
                World.Wait(() => SkillLanded(World.Hits, hits, World.Uid, skill, target), limit);
                break;
            }
            case "skillat": SkillAt((int)Number(words, 1, 0), (int)Number(words, 2, 0), (int)Number(words, 3, 0)); Settle(); break;
            case "wait": World.Wait(() => false, (int)Number(words, 1, 1000)); break;
            default: return "UNKNOWN " + words[0];
        }
        var answer = new StringBuilder(good ? "" : "REFUSED " + line + "\n");
        lock (World.Sync)
        {
            foreach (var t in World.Texts.Skip(texts)) answer.Append("text " + t.Channel + " " + t.From + ": " + t.Words + "\n");
            foreach (var h in World.Hits.Skip(hits)) answer.Append("hit " + h.From + " to " + h.To + " action=" + h.Action + " skill=" + h.Skill + " damage=" + h.Damage +
                (h.Skill == 11660 || h.Skill == 8000 ? " activation=" + h.ActivationType :
                 h.Action == 2 && h.From >= 900001 && h.From <= 989999 ? " receivedMs=" + h.ReceivedMs : "") + "\n");
            if (words[0] == "npc" || words[0] == "answer")
            {
                answer.Append("page " + World.Page.Text.Replace('\n', ' ') + "\n");
                foreach (var o in World.Page.Options) answer.Append("option " + o.Key + " " + o.Value + "\n");
            }
            // Include frames received between commands, especially by the observer.
            if (words[0] == "loginnotice")
            {
                string place = World.Map == 1002 ? "Twin City" : "map " + World.Map;
                string expected = "Your saved location was unavailable. You are now at " + place +
                    " (" + World.X + ", " + World.Y + ").";
                var notices = World.Texts.Where(t => t.Words.StartsWith("Your saved location", StringComparison.Ordinal)).ToArray();
                answer.Append("notices=" + notices.Length + " correct=" +
                    notices.Count(t => t.Channel == 2005 && t.From == "SYSTEM" && t.To == World.Name && t.Words == expected) + "\n");
            }
            if (words[0] == "boltcheck")
            {
                var bolts = World.Hits.Where(h => h.Skill == 10309).ToArray();
                answer.Append("bolt empty=" + bolts.Count(h => h.To == 0) + " first=" +
                    (bolts.Length == 0 ? 0u : bolts[0].To) + " hits=" + bolts.Length + "\n");
                answer.Append("boltpath " + World.BoltPath() + "\n");
            }
            if (words[0] == "viplevel") answer.Append("vip level=" + World.Value(39) + " flags=" + World.VipFlags + "\n"); // UpdateType.VIPLevel and 1129
            if (words[0] == "pk") answer.Append(World.Names());
            if (words[0] == "form") answer.Append(World.Forms());
            if (words[0] == "charge") answer.Append(World.Charge());
            if (words[0] == "hands") answer.Append(World.Hands());
            if (window != null) answer.Append("window " + window + "\n");
            if (words[0] == "stats") answer.Append("experience " + World.Value(BotWorld.Experience) + "\n");
            if (words[0] == "gone") answer.Append(World.Gone());
            if (words[0] == "detained") answer.Append(World.Detained());
            if (words[0] == "traps") answer.Append(World.Storms());
            if (words[0] == "stats" || words[0] == "points") answer.Append(World.Attributes());
            if (words[0] == "state")
            {
                foreach (var i in World.Items.Values) answer.Append("item " + i.Uid + " type=" + i.Type + " place=" + i.Place + " amount=" + i.Amount + " plus=" + i.Plus + "\n");
                foreach (var r in World.Roles.Values) answer.Append(r.Kind + " " + r.Uid + " " + r.Name + " " + r.X + "," + r.Y + " level=" + r.Level + " life=" + r.Life + (r.Dead ? " dead" : "") + "\n");
                foreach (var g in World.Ground.Values) answer.Append("ground " + g.Uid + " type=" + g.Type + " " + World.GroundPlace[g.Uid][0] + "," + World.GroundPlace[g.Uid][1] + "\n");
            }
            if (World.Closed) answer.Append("disconnected " + World.Failure + "\n");
        }
        return answer + World.Describe();
    }

    public void Dispose()
    {
        stream.Dispose();
        if (socket != null) socket.Close();
        if (reader != null && reader != Thread.CurrentThread) reader.Join(3000);
    }
}
