using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Albetros.Game;
using Albetros.Game.Packet;
using Albetros.Login;

// Two ends of one connection in this process.
internal sealed class BotPipe : Stream
{
    sealed class Way { internal readonly Queue<byte> Bytes = new Queue<byte>(); internal bool Closed; }
    readonly Way input, output;

    BotPipe(Way input, Way output) { this.input = input; this.output = output; }

    internal static BotPipe[] Pair()
    {
        Way a = new Way(), b = new Way();
        return new[] { new BotPipe(a, b), new BotPipe(b, a) };
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        lock (input)
        {
            while (input.Bytes.Count == 0)
            {
                if (input.Closed) return 0;
                if (!Monitor.Wait(input, 10000)) throw new TimeoutException();
            }
            int n = 0;
            while (n < count && input.Bytes.Count > 0) buffer[offset + n++] = input.Bytes.Dequeue();
            return n;
        }
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        lock (output)
        {
            if (output.Closed) throw new IOException("closed");
            for (int i = 0; i < count; ++i) output.Bytes.Enqueue(buffer[offset + i]);
            Monitor.PulseAll(output);
        }
    }

    protected override void Dispose(bool disposing)
    {
        foreach (var way in new[] { input, output }) lock (way) { way.Closed = true; Monitor.PulseAll(way); }
        base.Dispose(disposing);
    }

    public override bool CanRead { get { return true; } }
    public override bool CanWrite { get { return true; } }
    public override bool CanSeek { get { return false; } }
    public override long Length { get { throw new NotSupportedException(); } }
    public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
    public override void SetLength(long value) { throw new NotSupportedException(); }
}

// The server side of the check: ciphers, readers and writers of the built Login and Game, without database or network.
internal sealed class BotVisitorException : Exception { }

internal static class BotCheck
{
    const uint Token = 0x5A17C3E9, Uid = 1000321, Monster = 400123, Shop = 4711, Potion = 70001, Dropped = 171;
    const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    static void Must(bool good, string what)
    {
        if (!good) throw new InvalidDataException(what);
    }

    static object Call(string type, string method, params object[] values)
    {
        return typeof(DHKeyExchange).Assembly.GetType("Albetros.Game." + type, true).GetMethod(method, Hidden).Invoke(null, values);
    }

    static byte[] Encoded(string type, string method, params object[] values)
    {
        var frame = (byte[])Call(type, method, values);
        Must(frame != null, "encoder " + type);
        return frame;
    }

    static byte[] Texts(params string[] texts)
    {
        var list = new List<byte> { (byte)texts.Length };
        foreach (var t in texts) { list.Add((byte)t.Length); list.AddRange(Encoding.ASCII.GetBytes(t)); }
        return list.ToArray();
    }

    // A message in the layout of the original server, before the encoder for the 5987 client.
    static byte[] Old(int fixedPart, ushort id, byte[] texts, int padding)
    {
        var p = BotBytes.Frame(fixedPart + (texts == null ? 0 : texts.Length) + padding, id);
        if (texts != null) texts.CopyTo(p, fixedPart);
        return p;
    }

    static byte[] Text(int channel, string words, string sender = "SYSTEM")
    {
        var p = Old(24, 1004, Texts(sender, "ALLUSERS", "", words), 3);
        BotBytes.Put32(p, 8, (uint)channel);
        return Encoded("Packet.TalkPacket", "EncodeNativeText", p, 1u, 1200u);
    }

    static byte[] General(uint id, uint data, int action, int x, int y, uint data4)
    {
        var p = Old(37, 10010, null, 0);
        BotBytes.Put32(p, 4, id);
        BotBytes.Put32(p, 8, data);
        BotBytes.Put16(p, 20, action);
        BotBytes.Put16(p, 24, x);
        BotBytes.Put16(p, 26, y);
        BotBytes.Put32(p, 28, data4);
        return Encoded("Packet.DataPacket", "EncodeNativeFixedAction", p);
    }

    static byte[] Dialog(int option, int action, string text)
    {
        var p = Old(12, 2032, text == null ? new byte[1] : Texts(text), 3);
        p[10] = (byte)option;
        p[11] = (byte)action;
        return Encoded("Packet.NpcReply", "EncodeNativeDialog", p, 1u);
    }

    static byte[] Hero()
    {
        var info = new PlayerInfoPacket { Id = Uid, Lookface = 11003, Money = 1234, EMoney = 56, Experience = 789, Mana = 21, Level = 5, Profession = 10, StringPacker = new NetStringPacker() };
        info.StringPacker.AddString("BotHero");
        info.StringPacker.AddString(String.Empty);
        info.StringPacker.AddString("None");
        return Encoded("Packet.PlayerInfoPacket", "EncodeNative", info, 93u);
    }

    static IEnumerable<byte[]> Surroundings()
    {
        var life = Old(12 + 2 * 20, 10017, null, 0);
        BotBytes.Put32(life, 4, Uid);
        BotBytes.Put32(life, 8, 2);
        BotBytes.Put32(life, 12, BotWorld.MaxHp);
        BotBytes.Put32(life, 16, 110);
        BotBytes.Put32(life, 32, BotWorld.Stamina);
        BotBytes.Put32(life, 36, 100);
        foreach (var part in (byte[][])Call("Packet.UpdatePacket", "EncodeNativeUpdates", life)) yield return part;

        var item = Old(68, 1008, null, 0);
        BotBytes.Put32(item, 4, Potion);
        BotBytes.Put32(item, 8, 1000000);
        BotBytes.Put16(item, 16, 1);
        item[33] = 4;
        BotBytes.Put16(item, 64, 5);
        yield return Encoded("Packet.ItemInfoPacket", "EncodeNativeItem", item);

        var skill = Old(20, 1103, null, 0);
        BotBytes.Put16(skill, 8, 1045);
        BotBytes.Put16(skill, 10, 3);
        yield return Encoded("Packet.SendSpell", "EncodeNative", skill, 1u);

        var monster = Old(218, 10014, Texts("Pheasant", "", ""), 0);
        BotBytes.Put32(monster, 4, 104);
        BotBytes.Put32(monster, 8, Monster);
        BotBytes.Put16(monster, 80, 33);
        BotBytes.Put16(monster, 82, 1);
        BotBytes.Put16(monster, 86, 305);
        BotBytes.Put16(monster, 88, 280);
        yield return Encoded("Packet.SpawnPlayerPacket", "EncodeNativeMonster", monster);

        var npc = Old(22, 2030, Texts("Pharmacist"), 1);
        BotBytes.Put32(npc, 4, Shop);
        BotBytes.Put16(npc, 12, 301);
        BotBytes.Put16(npc, 14, 279);
        yield return Encoded("Packet.SpawnNpc", "EncodeNative", npc);

        yield return Ground(1);
    }

    static byte[] Ground(int action)
    {
        var p = Old(24, 1101, null, 0);
        BotBytes.Put32(p, 4, Dropped);
        BotBytes.Put32(p, 8, 1088001);
        BotBytes.Put16(p, 12, 302);
        BotBytes.Put16(p, 14, 277);
        p[18] = (byte)action;
        return Encoded("Packet.GroundItem", "EncodeNative", p, 1u);
    }

    static byte[] Password()
    {
        return Encoding.ASCII.GetBytes("offline-" + Guid.NewGuid().ToString("N").Substring(0, 8));
    }

    static void Login(Stream stream, byte[] password)
    {
        var cipher = new Albetros.Encryption.LoginCipher();
        Action<byte[]> send = p => { cipher.Encrypt(p, p.Length); stream.Write(p, 0, p.Length); };
        Func<int, byte[]> read = n => { var p = BotBytes.Read(stream, n); cipher.Decrypt(p, n); return p; };
        var seed = new byte[8];
        BotBytes.Put16(seed, 0, 8);
        BotBytes.Put16(seed, 2, 1059);
        send(seed);
        var session = Native5987Session.Create(read(312), password);
        Must(session != null && session.AccountName == "testbot1" && session.Realm == "Offline", "1542");
        send(session.EncodeCandidateChallenge(653));
        Must(session.ConsumeProof(read(262)), "1214");
        var ticket = new byte[54];
        BotBytes.Put16(ticket, 0, 54);
        BotBytes.Put16(ticket, 2, 1055);
        BotBytes.Put32(ticket, 4, Token);
        BotBytes.Put32(ticket, 8, Uid);
        BotBytes.Put32(ticket, 12, 5816);
        send(ticket);
    }

    sealed class Game
    {
        readonly Stream stream;
        readonly BotCast cipher = BotCast.Start();
        readonly DHKeyExchange.ServerKeyExchange exchange = new DHKeyExchange.ServerKeyExchange();
        int connects, x = 300, y = 278;
        internal readonly HashSet<string> Done = new HashSet<string>();

        internal Game(Stream stream) { this.stream = stream; }

        void Send(byte[] frame)
        {
            var p = (byte[])frame.Clone();
            Encoding.ASCII.GetBytes("TQServer").CopyTo(p, p.Length - 8);
            cipher.Encrypt(p);
            stream.Write(p, 0, p.Length);
        }

        byte[] Read(int count)
        {
            var p = BotBytes.Read(stream, count);
            cipher.Decrypt(p);
            return p;
        }

        internal void Run()
        {
            var hello = exchange.CreateServerKeyPacket();
            cipher.Encrypt(hello);
            stream.Write(hello, 0, hello.Length);
            // As in Player.Receive.
            var head = Read(11);
            var reply = Read(BitConverter.ToInt32(head, 7) - 4);
            int junk = BitConverter.ToInt32(reply, 0), size = BitConverter.ToInt32(reply, 4 + junk);
            Must(4 + junk + 4 + size + 8 == reply.Length, "key exchange length");
            exchange.GetType().GetMethod("HandleNativeClientKeyPacket", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(exchange, new[] { Encoding.ASCII.GetString(reply, 8 + junk, size), cipher.Inner });
            while (true)
            {
                byte[] start;
                try { start = Read(4); }
                catch (EndOfStreamException) { return; }
                var frame = start.Concat(Read(BitConverter.ToUInt16(start, 0) + 4)).ToArray();
                Must(Encoding.ASCII.GetString(frame, frame.Length - 8, 8) == "TQClient", "footer");
                Handle(BitConverter.ToUInt16(frame, 2), frame);
            }
        }

        void Handle(int id, byte[] p)
        {
            object[] v;
            switch (id)
            {
                case 1052:
                    Must(p.Length == 36 && BitConverter.ToUInt32(p, 4) == Token && BitConverter.ToUInt32(p, 8) == Uid, "1052");
                    if (++connects == 1) { Send(Text(2101, "NEW_ROLE")); return; }
                    Must(connects == 2 && Done.Contains("create"), "second 1052");
                    Send(Text(2101, "ANSWER_OK"));
                    Send(Hero());
                    return;
                case 1001:
                    Must(p.Length == 132 && p[4] == 0 && Encoding.ASCII.GetString(p, 24, 16).TrimEnd('\0') == "BotHero" && BitConverter.ToUInt16(p, 72) == 1003 &&
                        CreatePlayerPacket.NativeClass(BitConverter.ToUInt16(p, 74)) == 10, "1001");
                    Done.Add("create");
                    Send(Text(2100, "ANSWER_OK"));
                    return;
                case 10010: General10010(p); return;
                case 10005:
                    v = new object[] { p, Uid, null };
                    Must((bool)Call("Packet.WalkPacket", "TryDecodeNativeWalk", v), "10005");
                    Must(p[4] == 3, "direction");
                    --x; --y; // original DeltaX and DeltaY of direction 3
                    Send(p);
                    return;
                case 1004:
                    v = new object[] { p, null };
                    Must((bool)Call("Packet.TalkPacket", "TryDecodeNativeGameplayChat", v), "1004");
                    string message = ((TalkPacket)v[1]).Words;
                    if (message == "/map 211 196 1036")
                    {
                        if (Done.Contains(message))
                            Send(Text(2005, "Teleport rejected: invalid destination or character state."));
                        else
                        {
                            Send(General(Uid, 1036, 86, 211, 196, 0));
                            Send(General(Uid, 1036, 85, 211, 196, 0));
                        }
                    }
                    Done.Add(message);
                    return;
                case 2031:
                    v = new object[] { p, null };
                    Must((bool)Call("Packet.RequestNpc", "TryDecodeNativeOpen", v) && (uint)v[1] == Shop, "2031");
                    Send(Dialog(255, 1, "What do you "));
                    Send(Dialog(255, 1, "need?"));
                    Send(Dialog(1, 2, "A potion"));
                    Send(Dialog(0, 100, null));
                    return;
                case 2032:
                    v = new object[] { p, null, null };
                    Must((bool)Call("Packet.NpcReply", "TryDecodeNativeAnswer", v) && (byte)v[1] == 1 && ((string)v[2] == "" || (string)v[2] == "12"), "2032");
                    Send(Dialog(255, 1, "Input:" + v[2]));
                    Send(Dialog(0, 100, null));
                    return;
                case 1009:
                    v = new object[] { p, Uid, null };
                    if ((bool)Call("Packet.ItemPacket", "TryCreateNativePingReply", v)) { Send((byte[])v[2]); return; }
                    v = new object[] { p, null };
                    Must((bool)Call("Packet.ItemPacket", "TryDecodeNativeRequest", v) && ((ItemPacket)v[1]).Id == Potion && BitConverter.ToUInt16(p, 16) == 4, "1009");
                    var gone = Old(84, 1009, null, 0);
                    BotBytes.Put32(gone, 4, Potion);
                    BotBytes.Put32(gone, 12, 3);
                    Send(Encoded("Packet.ItemPacket", "EncodeNativeItemReply", gone, 1u));
                    return;
                case 1024:
                    v = new object[] { p, Uid, null };
                    Must((bool)Call("Player", "TryDecodeAttributes", v), "1024");
                    Done.Add("points " + String.Join(",", (uint[])v[2]));
                    return;
                case 1101:
                    v =new object[] { p, null };
                    Must((bool)Call("Packet.GroundItem", "TryDecodeNativePickup", v) && (uint)v[1] == Dropped, "1101");
                    Send(Ground(2));
                    return;
                case 1022:
                    var fight = Fight(p, Uid);
                    if (BitConverter.ToUInt16(p, 24) == 2)
                    {
                        Must(fight.TargetId == Monster && fight.PositionX == 305 && fight.PositionY == 280, "1022");
                        var hit = Old(40, 1022, null, 0);
                        BotBytes.Put32(hit, 8, Uid);
                        BotBytes.Put32(hit, 12, Monster);
                        BotBytes.Put32(hit, 20, 14);
                        BotBytes.Put32(hit, 24, 17);
                        Send(Encoded("Packet.InteractPacket", "EncodeNative", hit, 1u));
                        return;
                    }
                    Must(fight.MagicType == 1045 && fight.MagicLevel == 3 && fight.TargetId == Monster && fight.PositionX == 305 && fight.PositionY == 280, "skill");
                    var spell = Old(52 + 32, 1105, null, 0);
                    BotBytes.Put32(spell, 4, Uid);
                    BotBytes.Put16(spell, 12, 1045);
                    BotBytes.Put32(spell, 16, 1);
                    BotBytes.Put32(spell, 20, Monster);
                    BotBytes.Put32(spell, 24, 12);
                    BotBytes.Put32(spell, 28, 1);
                    Send(Encoded("Packet.UseSpell", "EncodeNative", spell));
                    return;
                default: throw new InvalidDataException("unexpected " + id);
            }
        }

        void General10010(byte[] p)
        {
            int action = BitConverter.ToUInt16(p, 24);
            if (action == 137)
            {
                var v = new object[] { p, Uid, null };
                Must((bool)Call("Packet.DataPacket", "TryDecodeNativeJump", v), "jump");
                Must(BitConverter.ToUInt16(p, 28) == x && BitConverter.ToUInt16(p, 30) == y, "place before the jump");
                int toX = BitConverter.ToUInt16(p, 12), toY = BitConverter.ToUInt16(p, 14);
                if (toX - x >= 18) { Send(General(Uid, 0, 108, x, y, 1002)); return; }
                var done = General(Uid, BitConverter.ToUInt32(p, 12), 137, x, y, 0);
                x = toX;
                y = toY;
                Send(done);
                return;
            }
            string reader = action < 79 ? "TryDecodeNativeLogin" : "TryDecodeNativeCompletion";
            Must((bool)Call("Packet.DataPacket", reader, new object[] { p, Uid, null }), "login action " + action);
            if (action == 132) { Done.Add("world"); return; }
            if (action == 75) foreach (var frame in Surroundings()) Send(frame);
            Send(action == 74 ? General(Uid, 1002, 74, x, y, 1002) : General(Uid, 0, action, 0, 0, 0));
        }
    }

    // Player.Handler: DecodeNative and then the original reader, which takes the scrambling of a skill away.
    static unsafe InteractPacket Fight(byte[] frame, uint uid)
    {
        var legacy = (byte[])Call("Packet.InteractPacket", "DecodeNative", frame, uid);
        Must(legacy != null, "1022");
        fixed (byte* p = legacy) { InteractPacket packet = p; return packet; }
    }

    static Exception fault;
    static Thread Serve(BotPipe end, Action work)
    {
        var thread = new Thread(() =>
        {
            try { work(); }
            catch (Exception e) { fault = e.GetBaseException(); }
            finally { end.Dispose(); }
        }) { IsBackground = true };
        thread.Start();
        return thread;
    }

    static void Session()
    {
        // Every second mask of a skill, for several players.
        for (uint uid = Uid; uid < Uid + 3000; uid += 7)
            for (int skill = 1000; skill < 12000; skill += 997)
            {
                var f = Fight(BotPlayer.Fight(24, uid, Monster, 305, 280, skill, 4), uid);
                Must(f.MagicType == skill && f.MagicLevel == 4 && f.TargetId == Monster && f.PositionX == 305 && f.PositionY == 280, "scrambled skill");
            }

        var password = Password();
        var login = BotPipe.Pair();
        var thread = Serve(login[1], () => Login(login[1], password));
        BotTicket ticket;
        try { ticket = new BotLoginWire(login[0]).Run("testbot1", "Offline", password); }
        catch (Exception) { if (fault != null) throw fault; throw; }
        finally { Array.Clear(password, 0, password.Length); }
        thread.Join(5000);
        Must(ticket.Token == Token && ticket.Uid == Uid && ticket.Port == 5816, "ticket");

        var pipe = BotPipe.Pair();
        var game = new Game(pipe[1]);
        thread = Serve(pipe[1], game.Run);
        try
        {
            using (var player = new BotPlayer(pipe[0], ticket, null))
            {
                player.Start("BotHero", 2);
                var w = player.World;
                Must(w.Wait(() => w.Ground.Count == 1, 5000), "surroundings");
                Must(w.Name == "BotHero" && w.Map == 1002 && w.X == 300 && w.Y == 278 && w.Profession == 10 && w.Value(BotWorld.Hp) == 93 && w.Value(BotWorld.MaxHp) == 110 &&
                    w.Value(BotWorld.Money) == 1234 && w.Value(BotWorld.Cp) == 56 && w.Value(BotWorld.Stamina) == 100 && w.Value(BotWorld.Level) == 5, "own player");
                Must(w.Items[Potion].Plus == 4 && w.Items[Potion].Amount == 5 && w.Items[Potion].Place == 0 && w.Skills[1045] == 3, "things");
                int homeX = -1, homeY = -1;
                string own = SharedStep(player, "state", ref homeX, ref homeY);
                Must(own.Contains("item " + Potion + " ") && !own.Contains("Pheasant") && !own.Contains("Pharmacist"), "shared inventory privacy");
                foreach (string forbidden in new[] { "attack 1", "trade", "/call TestBot1", "/broadcast hi", "/monsters", "walk\n/goto Owner" })
                    Must(SharedStep(player, forbidden, ref homeX, ref homeY) == "REFUSED shared test", "shared command refusal");
                Must(w.Roles[Monster].Name == "Pheasant" && w.Roles[Monster].X == 305 && w.Roles[Monster].Life == 33 && w.Roles[Shop].Kind == "npc" && w.Roles[Shop].Y == 279, "screen");
                Must(player.Walk(3, false) && w.X == 299 && w.Y == 277, "walk");
                Must(player.Jump(304, 281) && w.X == 304 && w.Y == 281, "jump");
                Must(!player.Jump(330, 281) && w.X == 304 && w.Corrections == 1, "jump that is too far");
                string seen = player.Do("state");
                string oldBlade = "item 1484 type=410005 place=4 amount=0 plus=0";
                string returnedBlade = BotAnswer.ReturnedWeapon(oldBlade);
                foreach(uint type in new uint[]{613019,500003})
                {
                    string original="item 17 type="+type+" place=0 amount=1 plus=0";
                    string snapshot=BotAnswer.Things(original);
                    Must(BotAnswer.NewBagItem(snapshot,original,type)==null &&
                        BotAnswer.NewBagItem(snapshot,original+"\n"+original.Replace("17 ","18 "),type)=="18",
                        "AS1 never equip a pre-existing "+type);
                }
                string newBlade = oldBlade.Replace("1484", "2711");
                string swapped = newBlade + "\n" + oldBlade.Replace("place=4", "place=0");
                Must(BotAnswer.EmbedBagMatches(BotAnswer.ReturnedWeapon(""), newBlade) &&
                    BotAnswer.EmbedBagMatches(returnedBlade, swapped) &&
                    !BotAnswer.EmbedBagMatches(returnedBlade, newBlade) &&
                    !BotAnswer.EmbedBagMatches(returnedBlade, swapped.Replace("1484", "1485")) &&
                    !BotAnswer.EmbedBagMatches(returnedBlade, swapped + "\nitem 9 type=1088000 place=0 amount=0 plus=0"),
                    "EM1 empty hand or exact returned weapon and no spare material");
                Must(BotAnswer.Thing(seen, 1000000, 0) == Potion.ToString() && BotAnswer.Thing(seen, 1000000, 4) == null && BotAnswer.Thing(seen, 100000, 0) == null, "a thing in the state");
                string potion = Potion + " 1000000 0 5 4", things = BotAnswer.Things(seen);
                Must(things.Split('\n').Contains(potion) && BotAnswer.Things("state BotHero map=1002") == "", "the list of things");
                Must(BotAnswer.Things(seen.Replace(" amount=5 ", " amount=4 ")) != things, "a smaller stack in the list of things");
                Must(BotAnswer.Kept(potion, new[] { "8 410005 4 0 0", potion }) == potion && BotAnswer.Kept(potion, new string[0]) == "" &&
                    BotAnswer.Kept(potion, new[] { Potion + " 1000000 4 5 4" }) != potion && BotAnswer.Kept(potion, new[] { Potion + " 1000000 0 4 4" }) != potion &&
                    BotAnswer.Kept(potion, new[] { potion, "8 410005 0 0 0" }) != potion, "saved things");
                Must(BotAnswer.Near(seen, "monster", 1) == Monster.ToString() && BotAnswer.Near(seen, "monster", 0) == null && BotAnswer.Near(seen, "stake", 18) == null, "a target in the state");
                string pkNames = player.Do("pk");
                Must(BotAnswer.Points(pkNames) == 0 && BotAnswer.Life(pkNames) == 93 && BotAnswer.Coloured(pkNames, Uid.ToString(), 29) && !BotAnswer.Coloured(pkNames, null, 30), "PK points in the answer");
                Must(BotWorld.Colour(1UL << 14 | 1) == "red" && BotWorld.Colour(1UL << 15) == "black" && BotWorld.Colour(1UL | 1UL << 5) == "white" &&
                    BotAnswer.Coloured("sees 7 name=red", "7", 30) && !BotAnswer.Coloured("sees 7 name=red", "7", 100) && !BotAnswer.Coloured("sees 7 name=red", "8", 30), "name colours");
                Must(BotAnswer.Blue("pk 7 points=0\n" + BotWorld.BlueLine(7, 1UL << 14 | 1), "7") && !BotAnswer.Blue(BotWorld.BlueLine(71, 1), "7") && BotWorld.BlueLine(7, 1UL << 14) == "", "BN1 blue name");
                var figures = BotAnswer.Stats(player.Do("points 1 2 3 4294967295"));
                Must(game.Done.Contains("points 1,2,3,4294967295") && figures != null && figures[5] == 93 && figures[6] == 110 && BotAnswer.Stats("state") == null, "attribute points");
                Must(BotAnswer.LifeOf(10, 10) == 240 && BotAnswer.LifeOf(15, 10) == 276 && BotAnswer.LifeOf(135, 10) == 240, "life of the vitality");
                player.Do("say bot check");
                player.Do("/map 1036");
                Must(game.Done.Contains("bot check") && game.Done.Contains("/map 1036"), "talk");
                lock (w.Sync)
                {
                    w.PeerUid = Uid + 2;
                    w.PeerName = "TestBot2";
                    w.Roles[w.PeerUid] = new BotRole { Kind = "player", Name = w.PeerName };
                }
                Must(SharedStep(player, "say /broadcast hello", ref homeX, ref homeY) == "REFUSED shared test", "fixed text only");
                Must(SharedStep(player, "listen", ref homeX, ref homeY) == "LISTENING", "arm listener");
                Must(SharedStep(player, "say bot-check", ref homeX, ref homeY) == "SENT" &&
                    player.Settle() && game.Done.Contains("bot-check"), "shared talk decoded");
                w.Apply(Text(2000, "bot-check", "TestBot2"));
                Must(SharedStep(player, "heard", ref homeX, ref homeY) == "chat bot-check" && !w.HeardPeer(), "consume once");
                Must(player.Npc(Shop) && w.Page.Text == "What do you need?" && w.Page.Options[1] == "A potion", "page");
                Must(player.Answer(1, "12") && w.Page.Text == "Input:12" && w.Page.Options.Count == 0 && player.Answer(1, ""), "answer");
                player.Item(4, Potion, 0, 0);
                Must(w.Wait(() => !w.Items.ContainsKey(Potion), 5000), "item");
                Must(player.PickUp(Dropped), "pick up");
                player.Skill(1045, Monster);
                Must(w.Wait(() => w.Hits.Any(h => h.Skill == 1045 && h.Damage == 12 && h.Struck), 5000), "skill");
                player.Attack(Monster, false);
                Must(w.Wait(() => w.Roles[Monster].Dead, 5000), "attack");
                Must(BotAnswer.Near(player.Do("state"), "monster", 1) == null, "a dead target in the state");
                Must(player.Do("state").Contains("BotHero map=1002 x=304 y=281") && player.BadFooters == 0 && game.Done.Contains("world"), "state");
                Must(SharedStep(player, "/map 211 196 1036", ref homeX, ref homeY) == "REFUSED shared test", "no raw map command");
                Must(SharedStep(player, "/map 1036", ref homeX, ref homeY).StartsWith("state BotHero map=1036 x=211 y=196 "), "market arrival");
                Must(SharedStep(player, "/map 1036", ref homeX, ref homeY) == "REFUSED market", "stale market position");
                Console.WriteLine("BOT10_MARKET_PASS");
            }
        }
        catch (Exception) { if (fault != null) throw fault; throw; }
        thread.Join(5000);
        if (fault != null) throw fault;
    }

    // BOT2: -1 when the rule refuses the account.
    static int AccountStep(int found, int owned, bool gm)
    {
        try { return BotAccountRule.Step("testbot1", found, owned, gm); }
        catch (InvalidOperationException) { return -1; }
    }

    // BOT2: a test with bots changes only accounts that carry its own mark.
    static void Accounts()
    {
        int mark = BotAccountRule.Mark.Length;
        var screen = new BotWorld { Shared = true, Uid = Uid };
        screen.CheckVisitor(Uid, false);
        screen.CheckVisitor(Monster, true);
        Must(!screen.Retreat, "self and monsters");
        screen.PeerUid = Uid + 2;
        screen.PeerName = "TestBot2";
        screen.Roles[screen.PeerUid] = new BotRole { Kind = "player", Name = screen.PeerName };
        screen.CheckVisitor(screen.PeerUid, false);
        Must(!screen.Retreat && screen.PeerVisible(), "marked peer");
        screen.Apply(Text(2000, "bot-check", "TestBot2"));
        screen.ChatStart = screen.Texts.Count;
        screen.Apply(Text(2001, "bot-check", "TestBot2"));
        screen.Apply(Text(2000, "bot-check"));
        screen.Apply(Text(2000, "other", "TestBot2"));
        Must(!screen.HeardPeer(), "ignore stale, private, unrelated and wrong sender");
        screen.Apply(Text(2000, "bot-check", "TestBot2"));
        Must(screen.HeardPeer(), "fresh local chat");
        screen.CheckVisitor(Uid + 1, false);
        Must(!screen.HeardPeer(), "visitor overrides chat");
        Console.WriteLine("BOT10_CHAT_PASS");
        screen.CheckVisitor(Uid, false);
        Must(screen.Retreat, "visitor forces retreat even after leaving");
        Must(!BotPlayer.LocalServer("192.0.2.1") && !BotPlayer.LocalServer("localhost") &&
            !BotPlayer.LocalServer("0.0.0.0"), "shared bots refuse external addresses, host names and wildcard binds");
        Must(ObservationOnly("state") && !ObservationOnly("attack 1") && !ObservationOnly("/call TestBot1") &&
            !ObservationOnly("state\n/broadcast hello"), "shared bots only report their own state");
        Must(mark > 0 && mark <= 40, "the mark fits accounts.email");
        Must(AccountStep(0, 0, true) == 1 && AccountStep(1, 1, true) == 2, "a test makes a missing account and changes its own");
        Must(AccountStep(1, 0, true) == -1 && AccountStep(2, 1, true) == -1, "a test refuses an account of somebody else");
        Must(AccountStep(1, 1, false) == 2 && AccountStep(1, 0, false) == 0 && AccountStep(2, 1, false) == 2 && AccountStep(0, 0, false) == 0,
            "a server start locks only the account of the test");
        Must(BotTestLogin.Allows("127.0.0.1", "testbot1") && BotTestLogin.Allows("127.0.0.1", "testbot2") && !BotTestLogin.Allows("127.0.0.1", "owner") &&
            !BotTestLogin.Allows("127.0.0.1", "testbot10") && !BotTestLogin.Allows("127.0.0.1", null) && BotTestLogin.Allows(null, "owner") && BotTestLogin.Allows("", "owner"),
            "during a test only the test players log in, otherwise everybody");
        Must(BotPictureRule.Old(new[] { "20261224-130000", "mine", "20261225-090000", "20261223-080000", "20261224-140000" }).SequenceEqual(new[] { "20261224-130000", "20261223-080000" }),
            "a new run leaves the pictures of the two before it");
        Must(BotPlaceRule.Steps("1002 300 278 5 6", 1002, 300, 278) == 0 && BotPlaceRule.Steps("1002 303 274 5 6", 1002, 300, 278) == 4 &&
            BotPlaceRule.Steps("1039 300 278 5 6", 1002, 300, 278) == -1 && BotPlaceRule.Steps(null, 1002, 300, 278) == -1, "steps from a saved place");
    }

    static bool ObservationOnly(string line) { return line == "state"; }

    // Shop 2888, NewGeneration itemtype and Albetros itemtype agree on the Meteor price.
    const uint Meteor = 1088001, Price = 13, Keeper = 44;

    static uint NewMeteor(BotWorld w, HashSet<uint> before, ulong cp, ulong money)
    {
        if (w.Retreat || w.Closed || cp < Price || w.Value(BotWorld.Cp) != cp - Price ||
            w.Value(BotWorld.Money) != money || w.Items.Count != before.Count + 1 ||
            !before.All(w.Items.ContainsKey)) return 0;
        var item = w.Items.Values.Single(i => !before.Contains(i.Uid));
        return item.Type == Meteor && item.Place == 0 ? item.Uid : 0;
    }

    static string BuyMeteor(BotPlayer player)
    {
        var w = player.World;
        lock (w.Sync)
        {
            if (w.Retreat || w.Closed || w.Purchased != 0) return "REFUSED purchase";
            if (w.Value(BotWorld.Cp) < Price) player.Talk("/set CP " + Price);
        }
        if (!w.Wait(() => w.Retreat || w.Value(BotWorld.Cp) >= Price, 2000)) return "REFUSED CP setup";
        HashSet<uint> before;
        ulong cp, money;
        lock (w.Sync)
        {
            if (w.Retreat || w.Closed) return "RETREAT";
            before = new HashSet<uint>(w.Items.Keys);
            cp = w.Value(BotWorld.Cp);
            money = w.Value(BotWorld.Money);
            player.Item(1, 2888, Meteor, 1);
        }
        if (!player.Settle()) return "REFUSED purchase ping";
        lock (w.Sync)
        {
            w.Purchased = NewMeteor(w, before, cp, money);
            return w.Purchased != 0 ? "item-added-and-price-paid " + w.Purchased : "REFUSED Meteor or CP change";
        }
    }

    // Import-Albetros NPC 141, the Market drugstore. Sell only the recorded single purchase.
    const uint Drugstore = 141;
    static bool CanSellMeteor(BotWorld w, uint uid)
    {
        BotRole npc;
        BotItem item;
        return w.Shared && !w.Retreat && !w.Closed && w.Map == 1036 && uid != 0 &&
            w.Roles.TryGetValue(Drugstore, out npc) && npc.Kind == "npc" &&
            Math.Abs(w.X - npc.X) <= 18 && Math.Abs(w.Y - npc.Y) <= 18 &&
            w.Items.TryGetValue(uid, out item) && item.Type == Meteor && item.Place == 0 &&
            item.Amount == 1 && item.Plus == 0;
    }

    static string SellMeteor(BotPlayer player, uint uid)
    {
        var w = player.World;
        HashSet<uint> remaining;
        ulong cp;
        lock (w.Sync)
        {
            if (!CanSellMeteor(w, uid)) return "REFUSED Meteor sale";
            remaining = new HashSet<uint>(w.Items.Keys);
            remaining.Remove(uid);
            cp = w.Value(BotWorld.Cp);
            player.Item(2, Drugstore, uid, 0);
        }
        if (!player.Settle()) return "REFUSED sale ping";
        lock (w.Sync)
            return !w.Closed && !w.Retreat && remaining.SetEquals(w.Items.Keys) && cp == w.Value(BotWorld.Cp)
                ? "purchase-sold" : "REFUSED sale inventory";
    }

    static bool InBag(BotWorld w)
    {
        BotItem item;
        return w.Items.TryGetValue(w.Purchased, out item) && item.Place == 0 && item.Type == Meteor;
    }

    // Warehouse.EncodeNativeMutationAck followed by the corresponding inventory reply.
    static bool Moved(BotWorld w, bool deposit)
    {
        byte[] p;
        if (w.Retreat || w.Closed || w.Purchased == 0 || !w.Last.TryGetValue(1102, out p) ||
            p.Length != 88 || BitConverter.ToUInt32(p, 4) != Keeper || p[8] != (deposit ? 1 : 2) ||
            p[9] != 10 || BitConverter.ToUInt32(p, 16) != w.Purchased) return false;
        return deposit ? BitConverter.ToUInt16(p, 20) == 1 && BitConverter.ToUInt32(p, 24) == w.Purchased &&
            BitConverter.ToUInt32(p, 28) == Meteor && !w.Items.ContainsKey(w.Purchased) :
            BitConverter.ToUInt16(p, 20) == 0 && InBag(w);
    }

    static string MoveMeteor(BotPlayer player, bool deposit)
    {
        var w = player.World;
        lock (w.Sync)
        {
            if (w.Retreat || w.Closed || w.Purchased == 0 || w.Stored == deposit ||
                (deposit ? !InBag(w) : w.Items.ContainsKey(w.Purchased))) return "REFUSED item state";
            // Import-Albetros.sql, npcs row 44 in Market.
            if (deposit) player.Talk("/map 182 180 1036");
        }
        if (deposit)
        {
            if (!player.Settle()) return "REFUSED keeper travel";
            lock (w.Sync)
            {
                BotRole npc;
                if (w.Retreat || w.Closed || w.Map != 1036 || w.X != 182 || w.Y != 180 ||
                    !w.Roles.TryGetValue(Keeper, out npc) || npc.Kind != "npc") return "REFUSED keeper absent";
                player.OpenKeeper(Keeper);
            }
            if (!player.Settle()) return "REFUSED keeper ping";
        }
        lock (w.Sync)
        {
            if (w.Retreat || w.Closed) return "RETREAT";
            w.Last.Remove(1102);
            player.Store(Keeper, w.Purchased, deposit);
        }
        if (!w.Wait(() => w.Retreat || Moved(w, deposit), 3000)) return "REFUSED warehouse reply";
        lock (w.Sync)
        {
            if (!Moved(w, deposit)) return "REFUSED warehouse state";
            w.Stored = deposit;
            return deposit ? "item-moved-to-warehouse" : "item-returned-to-bag";
        }
    }

    // GroundItem allocates a map UID independently of the durable inventory UID.
    static BotItem NearbyMeteor(BotWorld w)
    {
        if (w.Retreat || w.Closed || w.Items.ContainsKey(w.Purchased)) return null;
        BotItem found = null;
        foreach (var item in w.Ground.Values)
        {
            if (item.Type != Meteor) continue;
            int[] at = w.GroundPlace[item.Uid];
            if (found != null || Math.Abs(w.X - at[0]) > 1 || Math.Abs(w.Y - at[1]) > 1) return null;
            found = item;
        }
        return found;
    }

    static string GroundMeteor(BotPlayer player, bool drop)
    {
        var w = player.World;
        lock (w.Sync)
        {
            if (w.Retreat || w.Closed || w.Map != 1036 || w.Purchased == 0 || w.Stored)
                return "REFUSED ground state";
            if (drop)
            {
                if (!InBag(w) || w.DroppedPurchase != null || w.Ground.Values.Any(i => i.Type == Meteor))
                    return "REFUSED ambiguous drop";
                player.Item(37, w.Purchased, 0, 0);
            }
            else
            {
                var item = w.DroppedPurchase;
                if (item == null || NearbyMeteor(w) != item) return "REFUSED changed ground item";
                int[] at = w.GroundPlace[item.Uid];
                player.TakeAt(item.Uid, at[0], at[1]);
            }
        }
        if (!player.Settle()) return "REFUSED ground ping";
        lock (w.Sync)
        {
            if (w.Retreat || w.Closed) return "RETREAT";
            if (drop)
            {
                w.DroppedPurchase = NearbyMeteor(w);
                return w.DroppedPurchase != null ? "item-moved-to-ground" : "REFUSED missing drop";
            }
            if (!InBag(w) || w.Ground.ContainsKey(w.DroppedPurchase.Uid)) return "REFUSED pickup";
            w.DroppedPurchase = null;
            return "item-returned-to-bag";
        }
    }

    static void CheckSharedItems()
    {
        var w = new BotWorld { Shared = true, X = 302, Y = 277 };
        var before = new HashSet<uint> { Potion };
        w.Items[Potion] = new BotItem { Uid = Potion, Type = Meteor };
        var item = Old(68, 1008, null, 0);
        uint uid = Potion + 1;
        BotBytes.Put32(item, 4, uid);
        BotBytes.Put32(item, 8, Meteor);
        BotBytes.Put16(item, 16, 1);
        var bag = Encoded("Packet.ItemInfoPacket", "EncodeNativeItem", item);
        Must(NewMeteor(w, before, Price, 0) == 0, "old Meteor");
        w.Apply(bag);
        Must(NewMeteor(w, before, Price + 1, 0) == 0, "wrong charge");
        w.Purchased = NewMeteor(w, before, Price, 0);
        Must(w.Purchased == uid, "new Meteor only");
        Must(w.Items[uid].Amount == 0 && BotPlayer.SingleUpgradeStone(w.Items[uid], Meteor) &&
            !BotPlayer.SingleUpgradeStone(w.Items[uid], 1088000), "UP1 unstackable Meteor only");
        w.Map = 1036;
        w.Roles[Drugstore] = new BotRole { Kind = "npc", X = w.X, Y = w.Y };
        w.Items[uid].Amount = 1;
        Must(BotPlayer.SingleUpgradeStone(w.Items[uid], Meteor), "UP1 single Meteor");
        Must(CanSellMeteor(w, uid) && !CanSellMeteor(w, uid + 1), "sale requires exact bag UID");
        w.Items[uid].Amount = 2;
        Must(!BotPlayer.SingleUpgradeStone(w.Items[uid], Meteor), "UP1 reject stacked Meteors");
        Must(!CanSellMeteor(w, uid), "never sell a stack");
        w.Items[uid].Amount = 1;
        var sale = new object[] { BotPlayer.Thing(2, Drugstore, uid, 0), null };
        Must((bool)Call("Packet.ItemPacket", "TryDecodeNativeRequest", sale) &&
            ((ItemPacket)sale[1]).Id == Drugstore && ((ItemPacket)sale[1]).Data1 == uid &&
            ((ItemPacket)sale[1]).Action == Albetros.Core.Enum.ItemAction.Sell, "native sale request");
        foreach (bool deposit in new[] { true, false })
        {
            var args = new object[] { BotPlayer.WarehouseMove(Keeper, uid, deposit), null, null, null };
            Must((bool)Call("Packet.Items.Warehouse", "TryDecodeNativeMove", args) &&
                (uint)args[1] == Keeper && (uint)args[2] == uid && (bool)args[3] == deposit, "keeper request");
            w.Apply(Encoded("Packet.Items.Warehouse", "EncodeNativeMutationAck", Keeper, uid, deposit, deposit ? item : null));
            Must(!Moved(w, deposit), "ack alone");
            if (deposit) w.Items.Remove(uid); else w.Apply(bag);
            Must(Moved(w, deposit), "keeper and bag agree");
        }
        w.Apply(Ground(1));
        Must(NearbyMeteor(w) == null, "still in bag");
        w.Items.Remove(uid);
        var first = NearbyMeteor(w);
        Must(first != null && first.Uid == Dropped, "ground UID");
        w.Apply(Ground(2));
        w.Apply(Ground(1));
        Must(NearbyMeteor(w) != first, "reused ground UID");
        w.CheckVisitor(Uid, false);
        Must(NearbyMeteor(w) == null, "visitor stops pickup");
        w.Items[uid] = new BotItem { Uid = uid, Type = Meteor, Amount = 1 };
        Must(!CanSellMeteor(w, uid), "visitor stops sale");
        Console.WriteLine("BOT10_SALE_PASS");
    }

    static string SharedStep(BotPlayer player, string line, ref int x, ref int y)
    {
        var w = player.World;
        if (w.Retreat) return "RETREAT";
        if (line == "walk")
        {
            lock (w.Sync) { x = w.X; y = w.Y; }
            bool moved = false;
            for (int d = 0; d < 8 && !w.Retreat && !w.Closed; d++)
                if (player.Walk(d, false)) { moved = true; break; }
            if (!moved) return "REFUSED walk";
        }
        else if (line == "jump")
        {
            // Return to the tile just vacated.
            lock (w.Sync) if (x < 0 || (w.X == x && w.Y == y)) return "REFUSED jump";
            if (!player.Jump(x, y)) return "REFUSED jump";
            x = -1;
        }
        else if (line == "listen" || line == "say bot-check")
        {
            if (!w.Wait(() => w.Retreat || w.PeerVisible(), 3000)) return "REFUSED peer absent";
            lock (w.Sync)
            {
                if (w.Retreat) return "RETREAT";
                if (w.Closed || !w.PeerVisible()) return "REFUSED peer absent";
                if (line == "listen") w.ChatStart = w.Texts.Count;
                else player.Talk("bot-check");
            }
            return line == "listen" ? "LISTENING" : "SENT";
        }
        else if (line == "heard")
        {
            bool heard = w.Wait(() => w.Retreat || w.HeardPeer(), 5000);
            lock (w.Sync)
            {
                w.ChatStart = -1;
                return w.Retreat ? "RETREAT" : heard ? "chat bot-check" : "REFUSED no chat";
            }
        }
        else if (player.TestAccount && w.Shared && (w.Name == "TestBot1" || w.Name == "TestBot2") &&
            (line.StartsWith("sell purchase ", StringComparison.Ordinal) ||
             line.StartsWith("resume purchase ", StringComparison.Ordinal) ||
             line == "buy one shop item" || line == "deposit purchased item" || line == "withdraw purchased item" ||
             line == "drop purchased item" || line == "pick up dropped item"))
        {
            if (line.StartsWith("resume purchase ", StringComparison.Ordinal))
            {
                uint uid;
                lock (w.Sync)
                {
                    if (!uint.TryParse(line.Substring("resume purchase ".Length), out uid) ||
                        w.Purchased != 0 || !CanSellMeteor(w, uid)) return "REFUSED pending Meteor";
                    w.Purchased = uid;
                    return "purchase-resumed";
                }
            }
            if (line.StartsWith("sell purchase ", StringComparison.Ordinal))
            {
                uint uid;
                return uint.TryParse(line.Substring("sell purchase ".Length), out uid)
                    ? SellMeteor(player, uid) : "REFUSED sale UID";
            }
            if (line == "buy one shop item") return BuyMeteor(player);
            if (line == "drop purchased item" || line == "pick up dropped item")
                return GroundMeteor(player, line == "drop purchased item");
            return MoveMeteor(player, line == "deposit purchased item");
        }
        else if (line == "/map 1036")
        {
            // Albetros Command_ChangeMap takes X Y MapID. NPC 6298 option 1 returns here.
            lock (w.Sync)
            {
                w.Answered.Remove(86);
                w.Answered.Remove(85);
            }
            if (w.Retreat) return "RETREAT";
            player.Talk("/map 211 196 1036");
            // Player.SendMessage rate-limits the success text. Check ChangeMapCore's own
            // Teleport and ChangeMap replies after the ping, even on a repeat visit.
            bool settled = player.Settle();
            lock (w.Sync)
            {
                if (w.Retreat) return "RETREAT";
                if (!settled || !w.Answered.Contains(86) || !w.Answered.Contains(85) ||
                    w.Map != 1036 || w.X != 211 || w.Y != 196) return "REFUSED market";
                x = -1;
            }
        }
        else if (!ObservationOnly(line)) return "REFUSED shared test";
        lock (w.Sync)
        {
            if (w.Closed) return "disconnected";
            var answer = new StringBuilder(w.Describe());
            foreach (var i in w.Items.Values)
                answer.Append("\nitem " + i.Uid + " type=" + i.Type + " place=" + i.Place + " amount=" + i.Amount + " plus=" + i.Plus);
            return answer.ToString();
        }
    }

    // --observe replaces the realm argument with the local address and reads the realm after the password.
    static int Play(string[] args)
    {
        string first = (Console.ReadLine() ?? "").TrimStart('\uFEFF'); // .NET starts a redirected input with this mark when the PC uses UTF-8
        if (first.Length == 0) return 2;
        var password = Encoding.ASCII.GetBytes(first);
        first = null;
        BotPlayer player;
        bool observe = args[0] == "--observe";
        try { player = BotPlayer.Enter(args[1], observe ? Console.ReadLine() : args[2], password, args[3], Int32.Parse(args[4]), observe ? args[2] : null,
            observe && args.Length == 6 ? UInt32.Parse(args[5]) : 0u); }
        catch (BotVisitorException) { Console.WriteLine("RETREAT"); return 0; }
        finally { Array.Clear(password, 0, password.Length); }
        using (player)
        {
            int x = -1, y = -1;
            if (player.World.Retreat) { Console.WriteLine("RETREAT"); return 0; }
            Console.WriteLine("ENTERED " + player.World.Describe());
            Console.WriteLine(".");
            string line;
            while ((line = Console.ReadLine()) != null && line.Trim() != "logout")
            {
                try
                {
                    if (!observe) Console.WriteLine(player.Do(line));
                    else
                    {
                        string answer = SharedStep(player, line, ref x, ref y);
                        Console.WriteLine(player.World.Retreat ? "RETREAT" : answer);
                    }
                }
                catch (Exception e) { Console.WriteLine(player.World.Retreat ? "RETREAT" : "FAILED " + line + ": " + e.GetBaseException().Message); }
                Console.WriteLine("."); // end of the answer to one line
                if (!observe && player.World.Closed) return 1;
            }
        }
        Console.WriteLine(player.World.Retreat ? "RETREAT" : "LOGOUT");
        return 0;
    }

    static int Main(string[] args)
    {
        bool play = args.Length == 5 && (args[0] == "--play" || args[0] == "--observe");
        if (args.Length == 6 && args[0] == "--observe") play = true;
        if (!play && (args.Length != 1 || args[0] != "--check")) return 2;
        string stage = play ? "BOT1_PLAY" : "BOT1_OFFLINE";
        try
        {
            using (var hash = SHA256.Create())
            using (var file = File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Albetros.Game.exe")))
                if (BitConverter.ToString(hash.ComputeHash(file)).Replace("-", "") != BotPins.Game)
                    throw new InvalidDataException("Albetros.Game.exe is of another build");
            if (play) return Play(args);
            BotLogin.Check();
            Session();
            Console.WriteLine("BOT1_OFFLINE_PASS");
            stage = "BOT2_ACCOUNTS";
            Accounts();
            Console.WriteLine("BOT10_VISITOR_PASS");
            stage = "BOT10_ITEMS";
            CheckSharedItems();
            Console.WriteLine("BOT10_ITEMS_PASS");
            Console.WriteLine("BOT2_ACCOUNTS_PASS");
            stage = "BOT3_OFFLINE";
            BotPlan.Check(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "basic.txt"));
            Console.WriteLine("BOT3_OFFLINE_PASS");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(stage + "_FAIL " + e.GetBaseException().GetType().Name + " " + e.GetBaseException().Message);
            return 1;
        }
    }
}
