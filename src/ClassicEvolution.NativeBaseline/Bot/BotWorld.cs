using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

internal sealed class BotRole
{
    internal uint Uid, Look;
    internal string Kind, Name; // player, monster, npc, stake
    internal int X, Y, Level;
    internal long Life = -1; // -1: the server did not say it
    internal bool Dead;
    internal ulong Flags; // original Effect1
    internal ulong Third; // Game Effect3, the status bits 128 to 191
    internal uint Left, Right; // the kinds of the weapons in the hands of a player
}

internal sealed class BotItem
{
    internal uint Uid, Type;
    internal int Durability, MaxDurability, Place, Gem1, Gem2, Plus, Bless, Enchant, Amount;
}

internal sealed class BotText
{
    internal int Channel;
    internal string From, To, Words;
}

internal sealed class BotHit
{
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
    internal readonly long ReceivedMs = Clock.ElapsedMilliseconds;
    internal uint From, To, Damage, ActivationType;
    internal int Action, Skill;
    internal bool Struck;
}

internal sealed class BotPage
{
    internal string Text = "";
    internal readonly Dictionary<int, string> Options = new Dictionary<int, string>();
    internal bool Complete;
}

// What the client would know: only from messages of the server. Layouts: docs\inventory\client5987-packets.md.
internal sealed class BotWorld
{
    internal const int Hp = 0, MaxHp = 1, Mana = 2, Money = 4, Experience = 5, PkPoints = 6, Stamina = 8, BankMoney = 9, Level = 12, Effects = 25, XpCircle = 27, Cp = 29;
    // Original Common.DeltaX and DeltaY; for a horse the table of the 5987 client, 0x958D18 and 0x958CB8.
    static readonly int[] StepX = { 0, -1, -1, -1, 0, 1, 1, 1 }, StepY = { 1, 1, 0, -1, -1, -1, 0, 1 };
    static readonly int[] RideX = { 0, -2, -2, -2, 0, 2, 2, 2, -1, -2, -2, -1, 1, 2, 2, 1, -1, -2, -2, -1, 1, 2, 2, 1 };
    static readonly int[] RideY = { 2, 2, 0, -2, -2, -2, 0, 2, 2, 1, -1, -2, -2, -1, 1, 2, 2, 1, -1, -2, -2, -1, 1, 2 };

    internal readonly object Sync = new object();
    internal uint Uid, Look;
    internal string Name;
    internal uint Map;
    internal int X, Y, Profession, Reborns, Corrections, Loads, Vigour, Pings;
    internal int UpgradeReplies, UpgradeAction;
    internal readonly Queue<Tuple<byte[], BotItem>> EmbedReplies = new Queue<Tuple<byte[], BotItem>>();
    internal uint UpgradeUid, UpgradeResult;
    internal bool Closed;
    internal bool Shared;
    internal uint PeerUid;
    internal string PeerName;
    internal int ChatStart = -1;
    internal bool PeerVisible()
    {
        BotRole role;
        return PeerUid != 0 && Roles.TryGetValue(PeerUid, out role) &&
            role.Kind == "player" && role.Name == PeerName;
    }
    internal bool HeardPeer()
    {
        if (ChatStart < 0 || Retreat || Closed) return false;
        for (int i = ChatStart; i < Texts.Count; i++)
        {
            var t = Texts[i];
            if (t.Channel == 2000 && t.From == PeerName && t.To == "ALLUSERS" && t.Words == "bot-check") return true;
        }
        return false;
    }
    internal volatile bool Retreat;
    internal uint Purchased;
    internal bool Stored;
    internal BotItem DroppedPurchase;
    internal void CheckVisitor(uint who, bool monster)
    {
        if (Shared && !monster && who != Uid && (who != PeerUid || !PeerVisible())) Retreat = true;
    }
    internal string Failure;
    internal ulong Third; // the same bits of the own player
    internal readonly Dictionary<int, ulong> Values = new Dictionary<int, ulong>(); // the numbers above, original UpdateType
    internal readonly Dictionary<uint, BotItem> Items = new Dictionary<uint, BotItem>(); // place 0 is the bag
    internal readonly Dictionary<int, int> Skills = new Dictionary<int, int>(), Weapons = new Dictionary<int, int>();
    internal readonly Dictionary<uint, BotRole> Roles = new Dictionary<uint, BotRole>();
    internal uint GuardKills, VipFlags;
    internal readonly Dictionary<uint, BotItem> Ground = new Dictionary<uint, BotItem>();
    internal readonly Dictionary<uint, int[]> GroundPlace = new Dictionary<uint, int[]>();
    internal readonly List<BotText> Texts = new List<BotText>();
    private int focusPictures, focusSounds, focusEnds;
    private uint focusCaster;
    internal readonly List<BotHit> Hits = new List<BotHit>();

    internal string BoltPath()
    {
        return String.Join(",", Hits.Where(h => h.Skill == 10309)
            .Select(h => h.From + "/" + h.To + "/" + h.Damage).ToArray());
    }
    internal readonly Dictionary<int, int> Seen = new Dictionary<int, int>(); // message, how often
    internal readonly Dictionary<int, byte[]> Last = new Dictionary<int, byte[]>();
    internal readonly HashSet<int> Answered = new HashSet<int>(); // 10010 actions about the own player
    internal BotPage Page = new BotPage();
    internal string Popup;

    static int U16(byte[] p, int at) { return BitConverter.ToUInt16(p, at); }
    static uint U32(byte[] p, int at) { return BitConverter.ToUInt32(p, at); }

    static List<string> Strings(byte[] p, int at)
    {
        var list = new List<string>();
        int end = p.Length - 8;
        if (at >= end) return list;
        int count = p[at++];
        for (int i = 0; i < count; ++i)
        {
            if (at >= end || at + 1 + p[at] > end) throw new InvalidDataException("Texts in message " + U16(p, 2));
            list.Add(Encoding.Default.GetString(p, at + 1, p[at]));
            at += 1 + p[at];
        }
        return list;
    }

    // Waits for messages until the condition holds. False: the time is over or the connection has ended.
    internal bool Wait(Func<bool> condition, int milliseconds)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        lock (Sync)
            while (!condition())
            {
                long left = milliseconds - clock.ElapsedMilliseconds;
                if (Closed || left <= 0) return false;
                Monitor.Wait(Sync, (int)left);
            }
        return true;
    }

    internal void Close(string why)
    {
        lock (Sync) { Closed = true; Failure = why; Monitor.PulseAll(Sync); }
    }

    internal ulong Value(int kind)
    {
        ulong v;
        lock (Sync) return Values.TryGetValue(kind, out v) ? v : 0;
    }

    internal static int Direction(int dx, int dy)
    {
        for (int i = 0; i < 8; ++i)
            if (StepX[i] == Math.Sign(dx) && StepY[i] == Math.Sign(dy)) return i;
        return 0;
    }

    internal void Apply(byte[] p)
    {
        lock (Sync)
        {
            int id = U16(p, 2), n;
            Seen[id] = Seen.TryGetValue(id, out n) ? n + 1 : 1;
            Last[id] = p;
            try { Read(id, p); }
            catch (ArgumentException) { throw new InvalidDataException("Message " + id + " is too short: " + p.Length); }
            catch (IndexOutOfRangeException) { throw new InvalidDataException("Message " + id + " is too short: " + p.Length); }
            finally { Monitor.PulseAll(Sync); }
        }
    }

    void Move(uint uid, int x, int y)
    {
        BotRole role;
        if (uid == Uid) { X = x; Y = y; }
        else if (Roles.TryGetValue(uid, out role)) { role.X = x; role.Y = y; }
    }

    void NewMap(uint map)
    {
        Map = map;
        Roles.Clear();
        Ground.Clear();
        GroundPlace.Clear();
        Traps.Clear();
    }

    void Read(int id, byte[] p)
    {
        switch (id)
        {
            case 1006: // own player
                Uid = U32(p, 8);
                Look = U32(p, 14);
                Values[Money] = U32(p, 20);
                Values[Cp] = U32(p, 24);
                Values[Experience] = BitConverter.ToUInt64(p, 28);
                Values[Hp] = U32(p, 66);
                Values[Mana] = (ulong)U16(p, 70);
                Values[PkPoints] = (ulong)U16(p, 72);
                Values[Level] = p[74];
                Profession = p[75];
                Reborns = p[79]; // PlayerInfoPacket.EncodeNative
                var own = Strings(p, 122);
                if (own.Count == 0) throw new InvalidDataException("1006 without a name");
                Name = own[0];
                break;
            case 10017: Update(p); break;
            case 10010: Action(p); break;
            case 10005: Step(p); break;
            case 1110: if (Map != U32(p, 4)) NewMap(U32(p, 4)); break;
            case 10014:
                var names = Strings(p, 257);
                uint who = U32(p, 12);
                // SpawnPlayerPacket.IsNativeMonsterUid; the two kinds have their level at different places.
                bool monster = who >= 400000 && who <= 500500;
                Roles[who] = new BotRole { Uid = who, Look = U32(p, 8), Kind = monster ? "monster" : "player", Name = names.Count == 0 ? "" : names[0],
                    X = U16(p, 102), Y = U16(p, 104), Level = monster ? U16(p, 100) : U16(p, 117), Life = monster ? U16(p, 94) : -1, Flags = BitConverter.ToUInt64(p, 26),
                    Third = BitConverter.ToUInt64(p, 42), Left = monster ? 0 : U32(p, 64), Right = monster ? 0 : U32(p, 68) }; // NativePlayerFields: 52 and 56 go to 64 and 68
                CheckVisitor(who, monster);
                break;
            case 2030:
                var npc = Strings(p, 26);
                Roles[U32(p, 8)] = new BotRole { Uid = U32(p, 8), Look = (uint)U16(p, 20), Kind = "npc", Name = npc.Count == 0 ? "" : npc[0], X = U16(p, 16), Y = U16(p, 18) };
                break;
            case 1109:
                var sob = Strings(p, 36); // as the client: Conquer.exe 0x3D043D
                Roles[U32(p, 4)] = new BotRole { Uid = U32(p, 4), Look = (uint)U16(p, 24), Kind = "stake", Name = sob.Count == 0 ? "" : sob[0], X = U16(p, 20), Y = U16(p, 22), Life = U32(p, 16) };
                break;
            case 1008:
                // 1 new, 3 changed. 2 is an item of the other side of a trade, 9 only shows the details.
                if (U16(p, 16) != 1 && U16(p, 16) != 3) break;
                Items[U32(p, 4)] = new BotItem { Uid = U32(p, 4), Type = U32(p, 8), Durability = U16(p, 12), MaxDurability = U16(p, 14), Place = U16(p, 18),
                    Gem1 = p[24], Gem2 = p[25], Plus = p[33], Bless = p[34], Enchant = p[36], Amount = U16(p, 68) };
                break;
            case 1009: ItemAnswer(p); break;
            case 1129: VipFlags = U32(p, 4); break;
            case 1034:
                if (Kept.ContainsKey(U32(p, 4))) DuplicateDetention = true;
                Kept[U32(p, 4)] = new uint[] { p[20], U32(p, 8), U32(p, 12), U32(p, 56), U32(p, 76), U32(p, 100), U32(p, 104), U32(p, 108) }; break;
            case 1027:
                BotItem embedded;
                if (p.Length < 24 || !Items.TryGetValue(U32(p, 12), out embedded))
                    throw new InvalidDataException("Gem reply without equipment");
                // Each 1008 replaces the BotItem. Keep the version visible at this reply.
                EmbedReplies.Enqueue(Tuple.Create(p, embedded));
                break;
            case 1101: OnGround(p); break;
            case 1103: Skills[U16(p, 12)] = U16(p, 16); break;
            case 1025: Weapons[(int)U32(p, 4)] = U16(p, 8); break;
            case 1033: if (p[8] == 2) Vigour = (int)U32(p, 12); break;
            case 1004:
                var words = Strings(p, 28);
                if (words.Count < 4) throw new InvalidDataException("1004 without words");
                Texts.Add(new BotText { Channel = U16(p, 12), From = words[0], To = words[1], Words = words[3] });
                break;
            case 2032: Dialog(p); break;
            case 1015:
                if (p[12] == 10 || p[12] == 20 || p[12] == 24)
                {
                    var cues = Strings(p, 13);
                    if (p[12] == 24 && cues.Count == 1 && cues[0] == "zf2-e058" && U32(p, 8) == focusCaster)
                        focusEnds++;
                    if (p[12] == 10 && cues.Count == 1 && cues[0] == "zf2-e058")
                    {
                        focusCaster = U32(p, 8);
                        focusPictures++;
                    }
                    if (p[12] == 20 && cues.Count == 2 && cues[0] == @"sound\Gathering.wav" && cues[1] == "1")
                        focusSounds++;
                }
                break;
            case 1022:
                Hits.Add(new BotHit { From = U32(p, 12), To = U32(p, 16), Action = U16(p, 24), Damage = U32(p, 28), Struck = true });
                BotRole fallen;
                BotRole killer;
                if (U16(p, 24) == 14 && U32(p, 16) == Uid && Roles.TryGetValue(U32(p, 12), out killer) &&
                    killer.Kind == "monster" && killer.Look == 900) GuardKills++;
                if (U16(p, 24) == 14 && Roles.TryGetValue(U32(p, 16), out fallen)) fallen.Dead = true;
                break;
            case 1105:
                for (int i = 0; i < p[19]; ++i)
                    Hits.Add(new BotHit { From = U32(p, 4), To = U32(p, 20 + 32 * i), Damage = U32(p, 24 + 32 * i), Action = 24, Skill = U16(p, 12), Struck = U32(p, 28 + 32 * i) != 0, ActivationType = U32(p, 32 + 32 * i) });
                if (p[19] == 0) Hits.Add(new BotHit { From = U32(p, 4), Action = 24, Skill = U16(p, 12) });
                break;
        }
    }

    void Update(byte[] p)
    {
        uint who = U32(p, 8);
        int count = (int)U32(p, 12);
        for (int i = 0; i < count; ++i)
        {
            int at = 16 + 28 * i, kind = (int)U32(p, at);
            ulong value = BitConverter.ToUInt64(p, at + 4);
            BotRole role;
            if (who == Uid)
            {
                Values[kind] = value;
                if (kind == 7) Profession = (int)value;
                if (kind == Effects) Third = BitConverter.ToUInt64(p, at + 20);
            }
            else if (kind == Hp && Roles.TryGetValue(who, out role)) role.Life = (long)value;
            else if (kind == Effects && Roles.TryGetValue(who, out role))
            {
                role.Flags = value;
                role.Third = BitConverter.ToUInt64(p, at + 20);
            }
        }
    }

    void Action(byte[] p)
    {
        uint who = U32(p, 8);
        int action = U16(p, 24), x = U16(p, 28), y = U16(p, 30);
        if (who == Uid) Answered.Add(action);
        if (who == Uid && action == 126) LastDialog = U32(p, 12);
        switch (action)
        {
            case 74: // the native answer has the document of the map at 12 and the map itself at 32
                if (who == Uid) { NewMap(U32(p, 32)); Move(who, x, y); }
                break;
            case 85:
            case 86:
                if (who == Uid) { NewMap(U32(p, 12)); Move(who, x, y); if (action == 85) ++Loads; }
                break;
            case 108:
                if (who == Uid) ++Corrections;
                Move(who, x, y);
                break;
            case 135: Roles.Remove(who); break;
            case 137: Move(who, U16(p, 12), U16(p, 14)); break;
        }
    }

    void Step(byte[] p)
    {
        uint who = U32(p, 8);
        BotRole role = null;
        if (who != Uid && !Roles.TryGetValue(who, out role)) return;
        int x = role == null ? X : role.X, y = role == null ? Y : role.Y;
        if (p[12] == 9) { int d = p[4] % 24; Move(who, x + RideX[d], y + RideY[d]); }
        else if (p[12] < 2) { int d = p[4] & 7; Move(who, x + StepX[d], y + StepY[d]); }
    }

    // DR1: what was taken off (6, with its slot) and removed (3), in the order of the messages, since the last question.
    readonly StringBuilder gone = new StringBuilder();
    internal string Gone()
    {
        string all = gone.ToString();
        gone.Length = 0;
        return all;
    }

    // CF1: the list of the Confiscator, by his number: mode, thing, type, loser, hunter, CPs to claim, price, days that are over.
    internal uint LastDialog;
    internal bool DuplicateDetention;
    readonly SortedDictionary<uint, uint[]> Kept = new SortedDictionary<uint, uint[]>();
    internal string Detained()
    {
        return String.Concat(Kept.Select(k => "detained " + k.Key + " mode=" + k.Value[0] + " item=" + k.Value[1] + " type=" + k.Value[2] + " loser=" + k.Value[3] +
            " hunter=" + k.Value[4] + " pay=" + k.Value[5] + " price=" + k.Value[6] + " days=" + k.Value[7] + "\n").ToArray());
    }

    void ItemAnswer(byte[] p)
    {
        BotItem item;
        uint[] kept;
        uint uid = U32(p, 8), data = U32(p, 12);
        if (U16(p, 16) == 6) gone.Append("off " + uid + " slot=" + data + "\n");
        if (U16(p, 16) == 3) gone.Append("gone " + uid + "\n");
        switch (U16(p, 16)) // original ItemAction
        {
            case 3: Items.Remove(uid); break;
            case 5: if (Items.TryGetValue(uid, out item)) item.Place = (int)data; break;
            case 6: if (Items.TryGetValue(uid, out item)) item.Place = 0; break;
            case 9: Values[BankMoney] = data; break;
            case 19:
            case 20:
                ++UpgradeReplies;
                UpgradeAction = U16(p, 16);
                UpgradeUid = uid;
                UpgradeResult = data;
                break;
            case 27: ++Pings; break;
            case 32: // the client: its own uid closes the entry, another one turns it into the CPs at 28
            case 33:
                if (data == Uid) Kept.Remove(uid);
                else if (U16(p, 16) == 32 && Kept.TryGetValue(uid, out kept)) { kept[0] = 2; kept[5] = U32(p, 28); }
                break;
            case 17: if (Items.TryGetValue(uid, out item)) item.Durability = (int)data; break;
        }
    }

    void OnGround(byte[] p)
    {
        uint uid = U32(p, 8);
        if (p[22] == 1)
        {
            Ground[uid] = new BotItem { Uid = uid, Type = U32(p, 12) };
            GroundPlace[uid] = new[] { U16(p, 16), U16(p, 18) };
        }
        else if (p[22] == 2) { Ground.Remove(uid); GroundPlace.Remove(uid); }
        else if (p[22] == 11) Traps[uid] = "trap " + uid + " look=" + U32(p, 12) + " x=" + U16(p, 16) + " y=" + U16(p, 18) + "\n";
        else if (p[22] == 12) Traps.Remove(uid);
    }

    // Traps of skills that lie on the screen now, DaggerStorm has look 50.
    readonly Dictionary<uint, string> Traps = new Dictionary<uint, string>();
    internal string Storms() { return "traps " + Traps.Count + "\n" + String.Concat(Traps.Values.ToArray()); }

    void Dialog(byte[] p)
    {
        var words = Strings(p, 16);
        string text = words.Count == 0 ? "" : words[0];
        int kind = p[15]; // original DialogAction
        if (kind == 6) { Popup = text; return; }
        if (kind == 100) { Page.Complete = true; return; }
        if (Page.Complete) Page = new BotPage();
        if (kind == 1) Page.Text += text;
        else if (kind == 2 || kind == 3) Page.Options[p[14]] = text;
    }

    // Original Effect1: RedName is bit 14, BlackName bit 15.
    internal static string Colour(ulong flags) { return (flags & 1UL << 15) != 0 ? "black" : (flags & 1UL << 14) != 0 ? "red" : "white"; }

    // Original Effect1: BlueName is bit 0. One line for each blue name, own or on the screen.
    internal static string BlueLine(uint uid, ulong flags) { return (flags & 1UL) != 0 ? "blue " + uid + "\n" : ""; }

    internal string Names()
    {
        return "pk " + Uid + " points=" + Value(PkPoints) + " name=" + Colour(Value(Effects)) + " life=" + Value(Hp) + " reborn=" + Reborns + "\n" +
            "guardkills=" + GuardKills + "\n" + BlueLine(Uid, Value(Effects)) +
            String.Concat(Roles.Values.Where(r => r.Kind == "player").Select(r => BlueLine(r.Uid, r.Flags)).ToArray()) +
            String.Concat(Roles.Values.Where(r => r.Kind == "player").Select(r => "sees " + r.Uid + " name=" + Colour(r.Flags) + "\n").ToArray());
    }

    // What the other players on the screen hold.
    internal string Hands()
    {
        return String.Concat(Roles.Values.Where(r => r.Kind == "player").Select(r => "sees " + r.Uid + " right=" + r.Right + " left=" + r.Left + "\n").ToArray());
    }

    internal string Charge()
    {
        return "charge " + focusCaster + " pictures=" + focusPictures + " sounds=" + focusSounds +
            " finishes=" + Hits.Count(h => h.Skill == 11670 && h.From == focusCaster && h.To == focusCaster) + "\n" +
            "broken " + focusCaster + " pictures=" + focusPictures + " ends=" + focusEnds + "\n" +
            String.Concat(Roles.Values.Where(r => r.Kind == "player").Select(r => "focus " + r.Uid +
                ((r.Flags & (1UL << 28)) != 0 ? " on\n" : " off\n")).ToArray());
    }

    // The third status value of the own player and of every player on the screen. PathOfShadow is 131072.
    internal string Forms()
    {
        return "form " + Uid + " third=" + Third + "\n" +
            "focus " + ((Value(Effects) & (1UL << 28)) != 0 ? "on" : "off") + "\n" + // Player.SpiritFocus
            String.Concat(Roles.Values.Where(r => r.Kind == "player").Select(r => "sees " + r.Uid + " third=" + r.Third + "\n").ToArray());
    }

    // Original UpdateType: 15 strength, 16 agility, 14 vitality, 13 spirit, 10 the free points, 3 the most mana.
    internal string Attributes()
    {
        return "stats " + String.Join(" ", new[] { 15, 16, 14, 13, 10, Hp, MaxHp, Mana, 3 }.Select(i => Value(i).ToString()).ToArray()) + "\n";
    }

    internal string Describe()
    {
        lock (Sync)
            return "state " + Name + " map=" + Map + " x=" + X + " y=" + Y + " class=" + Profession + " level=" + Value(Level) + " life=" + Value(Hp) + "/" + Value(MaxHp) +
                " mana=" + Value(Mana) + " stamina=" + Value(Stamina) + " money=" + Value(Money) + " cp=" + Value(Cp) + " bag=" + Items.Values.Count(i => i.Place == 0) +
                " worn=" + Items.Values.Count(i => i.Place != 0) + " skills=" + Skills.Count + " screen=" + Roles.Count + " ground=" + Ground.Count + " corrections=" + Corrections;
    }
}
