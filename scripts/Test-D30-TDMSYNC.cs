// D30-TDMSYNC (T19) regression, built and run by scripts\Test-D30-TDMSYNC.ps1 against the built Game server.
// Two players and a spectator are real Player objects on real loopback sockets. Every frame is read and decrypted at the
// other end, so a check is about what each client really received. The real TDM Handler and Team run: StartEvent, scores,
// Leave through TryDisconnectWithCleanupReceipt, EndEvent and Timeout, and the real SetDisguiseGarment and ChangeMap.
// All database calls go to a provider in this process (FakeDb); no server, client or database is started or opened.
// Set by hand and not covered: the blow that kills (the test raises the score as Handlers\Attack\Handler.cs does and sets
// the life to 0), the login from the database, the picture in the client [UNVERIFIED]. The prize of the winner needs the saved
// character, so its step ends in SESSION_CLEANUP_FAIL tdm_reward_save here; the match must still end cleanly after that.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Runtime.Serialization;
using System.Threading;
using Albetros.Core.Enum;
using Albetros.Core.Space;
using Albetros.Game;

// Answers MySqlHandler.IProvider, which is internal: writes are counted, reads are empty.
sealed class FakeDb : RealProxy
{
    internal static int Writes;
    FakeDb(Type type) : base(type) { }
    internal static void Install()
    {
        var connections = typeof(MySqlHandler.MySqlCommand).Assembly.GetType("MySqlHandler.Connections", true);
        const BindingFlags All = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var provider = typeof(MySqlHandler.MySqlCommand).Assembly.GetType("MySqlHandler.IProvider", true);
        connections.GetMethod("Install", All).Invoke(null, new[] { new FakeDb(provider).GetTransparentProxy() });
    }
    public override IMessage Invoke(IMessage message)
    {
        var call = (IMethodCallMessage)message; object result = null;
        if (call.MethodName == "Write") { Interlocked.Increment(ref Writes); result = 1; }
        else if (call.MethodName == "Read") result = new DataTable();
        else if (call.MethodName == "GetType") result = typeof(object);
        return new ReturnMessage(result, null, 0, call.LogicalCallContext, call);
    }
}

// One player of the server and the far end of his socket.
sealed class Client
{
    internal readonly Player P; readonly Socket far; readonly object cipher; readonly MethodInfo decrypt;
    readonly List<byte> rest = new List<byte>(); internal readonly List<byte[]> Frames = new List<byte[]>();
    internal Client(uint uid, string name, uint garment, uint garmentUid)
    {
        var listen = new TcpListener(IPAddress.Loopback, 0); listen.Start();
        far = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp); far.Connect(listen.LocalEndpoint);
        P = new Player(listen.AcceptSocket()); listen.Stop();
        cipher = typeof(Player).GetMethod("CreateNative5987Cryptographer", T.All).Invoke(null, null);
        decrypt = cipher.GetType().GetMethod("Decrypt", T.All);
        P.UID = uid; P.Name = name; P.Exchanging = false;
        T.Set(P, "_body", 1003); T.Set(P, "_maxLife", 1000); T.Set(P, "_health", 1000); T.Set(P, "_level", 130);
        P.Equipment.Garment = new Structures.ItemInfo { UniqueID = garmentUid, StaticID = garment, Location = (ushort)ItemLocation.Garment, CurrentDura = 1, MaximumDura = 1 };
        P.PreviousMapUSEINTOURNIES = T.City; P.PreviousMap = T.City; P.PreviousX = 60; P.PreviousY = 60;
        P.Transformation = 0; // works out the mesh of the body; a look without a mesh is not sent
        P.FinishedLogin = true;
    }
    internal void Enter(uint map, ushort x, ushort y)
    {
        P.MapID = map; P.X = x; P.Y = y;
        if (!Kernel.Maps.ContainsKey(map)) Kernel.Maps.Add(map, new Map(map, map));
        if (!Kernel.Maps[map].Insert(P)) throw new InvalidOperationException("cannot enter " + map);
    }
    // Everything that has arrived. Quiet for 80 ms is the end; some lists are sent on another thread.
    internal List<byte[]> Read()
    {
        var fresh = new List<byte[]>(); int quiet = 0;
        while (quiet < 8)
        {
            int n = far.Available;
            if (n == 0) { quiet++; Thread.Sleep(10); continue; }
            quiet = 0; var part = new byte[n]; int got = far.Receive(part); Array.Resize(ref part, got);
            decrypt.Invoke(cipher, new object[] { part }); rest.AddRange(part);
        }
        while (rest.Count >= 4)
        {
            int size = (rest[0] | rest[1] << 8) + 8; if (rest.Count < size) break;
            var frame = rest.GetRange(0, size).ToArray(); rest.RemoveRange(0, size);
            if (System.Text.Encoding.ASCII.GetString(frame, size - 8, 8) != "TQServer") throw new InvalidOperationException("the stream of " + P.Name + " cannot be read");
            fresh.Add(frame);
        }
        Frames.AddRange(fresh); return fresh;
    }
}

static class T
{
    internal const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    internal const uint City = 1002, Waiting = 1616, Arena = 1505;
    const uint Own = 182305;
    static int count, failed;
    static void Check(string name, bool ok) { count++; if (!ok) failed++; Console.WriteLine((ok ? "PASS" : "FAIL") + " D30-TDMSYNC " + name); }
    static FieldInfo Field(Type t, string name)
    {
        for (; t != null; t = t.BaseType)
        {
            var f = t.GetField(name, All | BindingFlags.DeclaredOnly) ?? t.GetField("<" + name + ">k__BackingField", All | BindingFlags.DeclaredOnly);
            if (f != null) return f;
        }
        return null;
    }
    internal static void Set(object o, string name, object value)
    {
        var f = Field(o.GetType(), name); if (f == null) throw new MissingFieldException(o.GetType().Name + "." + name);
        f.SetValue(o, value == null || f.FieldType.IsInstanceOfType(value) ? value : Convert.ChangeType(value, f.FieldType));
    }
    static object Get(object o, string name)
    {
        var f = Field(o.GetType(), name); if (f != null) return f.GetValue(o);
        return o.GetType().GetProperty(name, All).GetValue(o, null);
    }
    static object Call(object o, string name, params object[] args)
    {
        var m = o.GetType().GetMethods(All).First(x => x.Name == name && x.GetParameters().Length == args.Length); return m.Invoke(o, args);
    }

    static ushort Op(byte[] f) { return BitConverter.ToUInt16(f, 2); }
    static uint U(byte[] f, int at) { return BitConverter.ToUInt32(f, at); }
    // 10014: uid at 12, garment at 56 (SpawnPlayerPacket.NativePlayerFields). 1008: item at 4, type at 8. 1009: item at 8, action at 16, garment of DisplayGears at 68.
    static uint[] Looks(IEnumerable<byte[]> frames, Player who) { return frames.Where(f => Op(f) == 10014 && U(f, 12) == who.UID).Select(f => U(f, 56)).ToArray(); }
    static int Items(IEnumerable<byte[]> frames, uint uid) { return frames.Count(f => Op(f) == 1008 && U(f, 4) == uid); }
    static uint[] ItemTypes(IEnumerable<byte[]> frames) { return frames.Where(f => Op(f) == 1008).Select(f => U(f, 8)).ToArray(); }
    static int Actions(IEnumerable<byte[]> frames, uint uid, ItemAction action) { return frames.Count(f => Op(f) == 1009 && U(f, 8) == uid && BitConverter.ToUInt16(f, 16) == (ushort)action); }
    static uint LastGear(IEnumerable<byte[]> frames) { var f = frames.LastOrDefault(x => Op(x) == 1009 && BitConverter.ToUInt16(x, 16) == (ushort)ItemAction.DisplayGears); return f == null ? 0 : U(f, 68); }
    static bool Back(List<byte[]> frames, Client c)
    {
        uint own = c.P.Equipment.Garment.UniqueID;
        return c.P._disguiseGarment == null && Items(frames, own) == 1 && Actions(frames, own, ItemAction.Equip) == 1 && LastGear(frames) == own;
    }
    static bool NoneBack(List<byte[]> frames, Client c) { uint own = c.P.Equipment.Garment.UniqueID; return Items(frames, own) == 0 && Actions(frames, own, ItemAction.Equip) == 0; }
    static bool Sees(Client who, Player other) { return ((IEnumerable)Get(Get(who.P, "_screenEntity"), "Values")).Cast<uint>().Contains(other.UID); }
    static uint Colour(object team) { return (uint)Call(team, "GetDisguiseType"); }
    static int Members(object team) { return ((ICollection)Get(team, "Members")).Count; }

    static void World()
    {
        FakeDb.Install();
        var dmaps = (IDictionary)Get(Kernel.DmapHandler, "Maps"); var dmap = dmaps.GetType().GetGenericArguments()[1];
        var make = dmap.GetConstructors(All).First(c => c.GetParameters().Length == 4); object floor = null;
        foreach (byte walk in new byte[] { 0, 1, 255 })
        {
            object f = make.Invoke(new object[] { (ushort)400, (ushort)400, Enumerable.Repeat(walk, 160000).ToArray(), new byte[320000] });
            if ((bool)dmap.GetMethod("Check", All, null, new[] { typeof(int), typeof(int) }, null).Invoke(f, new object[] { 50, 50 })) { floor = f; break; }
        }
        if (floor == null) throw new InvalidOperationException("no floor can be walked on");
        var native = (HashSet<uint>)typeof(Kernel).GetField("NativeMaps", All).GetValue(null); var city = (IDictionary)Kernel.CQMAP;
        uint twin = (uint)typeof(Player).Assembly.GetType("Albetros.Game.Handlers.NewTwinCity", true).GetField("MapId", All).GetValue(null);
        foreach (uint id in new[] { City, twin, Arena, Waiting }.Distinct())
        {
            dmaps[(int)id] = floor; native.Add(id);
            object status = FormatterServices.GetUninitializedObject(typeof(Structures.MapStatus)); Set(status, "MapID", id); Set(status, "DocID", id); city[id] = status;
        }
        foreach (uint id in new uint[] { 181625, 181825, 181325, 181525, Own })
        {
            object type = FormatterServices.GetUninitializedObject(typeof(Structures.Itemtype)); ((IDictionary)Kernel.Itemtypes)[id] = type;
        }
        Kernel.NextItemUID = new Kernel.NextUid(); // its first value is read from the database, here 0
        // The rank of nobility is part of every look. No donation, no rank.
        var context = typeof(Albetros.Core.Database.ServerDatabase).GetProperty("Context", All); object data = FormatterServices.GetUninitializedObject(context.PropertyType);
        var ranks = context.PropertyType.GetFields(All).Single(z => z.FieldType.Name == "NobilityRepository"); ranks.SetValue(data, Activator.CreateInstance(ranks.FieldType, true)); context.SetValue(null, data, null);
        Kernel.EventMaps.Clear();
        Kernel.EventMaps.Add(new EventLocation { MapID = Arena, RedSpawn = new Point(50, 50), BlueSpawn = new Point(55, 55), WhiteSpawn = new Point(50, 55), BlackSpawn = new Point(55, 50) });
    }

    static uint next = 1000001;
    static Client Join(string name, uint map, ushort x, ushort y, uint uid = 0)
    {
        if (uid == 0) uid = next++;
        var c = new Client(uid, name, Own, 5000000 + uid % 1000 * 10 + next % 10);
        if (!Kernel.Clients.TryAdd(uid, c.P)) throw new InvalidOperationException("the session is still there");
        c.Enter(map, x, y); return c;
    }
    static void Clear() { foreach (var p in Kernel.Clients.Values.ToArray()) { if (p.Map != null) Kernel.Maps[p.MapID].Remove(p, false); } Kernel.Clients.Clear(); }
    static object NewMatch() { return Activator.CreateInstance(typeof(Player).Assembly.GetType("Albetros.Game.Handlers.Events.TDM.Handler", true), true); }
    static bool Off(Client c) { return c.P.Event == null && c.P.EventTeam == null && c.P.Tournament == TournamentType.None; }

    static void Match()
    {
        Clear();
        var a = Join("PlayerA", Waiting, 54, 65); var b = Join("PlayerB", Waiting, 55, 66); var s = Join("Watcher", Arena, 52, 52);
        var team = new TeamClass { Leader = a.P }; team.Members.Add(s.P); Set(a.P, "Team", team); Set(s.P, "Team", team);
        a.Read(); b.Read(); s.Read();

        // Signup: the question goes to all, the spectator does not answer before the time is over.
        var match = NewMatch(); Call(match, "TriggerWaitingPeriod");
        Check("signup: a player can say yes once", Kernel.EventInProgress && Yes(a) && !Yes(a) && Yes(b));
        a.Read(); b.Read(); s.Read();
        typeof(Player).Assembly.GetType("Albetros.Game.Handler", true).GetMethod("StartSignupMatch", All).Invoke(null, new object[] { (Action)Delegate.CreateDelegate(typeof(Action), match, "StartEvent") });
        uint asked = s.P.LastNPC; bool late = Yes(s); s.P.LastNPC = 8589;
        Check("signup: an invitation that was not answered is over when the match starts", asked == 0 && !late && !Yes(s));
        var fa = a.Read(); var fb = b.Read(); var fs = s.Read();
        object ta = a.P.EventTeam, tb = b.P.EventTeam;
        Check("join: each player is in one team of two and on the event map", ta != null && tb != null && ta != tb && Members(ta) == 1 && Members(tb) == 1 && a.P.MapID == Arena && b.P.MapID == Arena && s.P.EventTeam == null);
        Check("join: each player gets the garment of his team once and not his own", ItemTypes(fa).SequenceEqual(new[] { Colour(ta) }) && ItemTypes(fb).SequenceEqual(new[] { Colour(tb) }) && NoneBack(fa, a) && NoneBack(fb, b));
        Check("join: the gear list of each player names the garment of the team", LastGear(fa) == a.P._disguiseGarment.UniqueID && LastGear(fb) == b.P._disguiseGarment.UniqueID);
        Check("join: the last look that the spectator got of each player is the team", Looks(fs, a.P).LastOrDefault() == Colour(ta) && Looks(fs, b.P).LastOrDefault() == Colour(tb));
        Check("join: both players see each other in the colour of the team", Looks(fa, b.P).LastOrDefault() == Colour(tb) && Looks(fb, a.P).LastOrDefault() == Colour(ta));
        Check("join: nobody changes the garment of the spectator", ItemTypes(fs).Length == 0 && s.P._disguiseGarment == null);
        Check("join: all three are in the lists of each other", Sees(a, b.P) && Sees(b, a.P) && Sees(s, a.P) && Sees(s, b.P) && Sees(a, s.P) && Sees(b, s.P));
        Check("join: signup is over", !Kernel.EventInProgress && !(bool)Get(match, "WaitingPeriod"));

        // Death and the automatic revive.
        b.P.Health = 0; b.P.AddFlag1(Effect1.Dead); Set(ta, "Score", 1); Call(match, "WinConditions", ta);
        a.Read(); b.Read(); s.Read();
        b.P.ReviveNOCHECKS(); fb = b.Read(); fs = s.Read(); fa = a.Read();
        Check("revive: alive, still in the team and in its garment", b.P.Alive && ReferenceEquals(b.P.EventTeam, tb) && Members(tb) == 1 && b.P._disguiseGarment != null && b.P._disguiseGarment.StaticID == Colour(tb) && NoneBack(fb, b));
        Check("revive: spectator and opponent get him again in the colour of the team", Looks(fs, b.P).LastOrDefault() == Colour(tb) && Looks(fa, b.P).LastOrDefault() == Colour(tb));

        // B goes offline in the event and comes back as a new session.
        uint uid = b.P.UID; var old = b;
        Call(b.P, "TryDisconnectWithCleanupReceipt", false);
        fb = b.Read(); fs = s.Read(); fa = a.Read();
        Check("logout: his own garment comes back exactly once", Back(fb, old));
        Check("logout: he is in no team, on no map and in no list", Members(tb) == 0 && !Kernel.Maps[Arena].Objects.Contains(old.P) && !Sees(s, old.P) && !Sees(a, old.P) && !Kernel.Clients.ContainsKey(uid));
        Check("logout: nobody gets a look of him after his own garment", Looks(fs, old.P).Skip(1).Count() == 0 && Looks(fs, old.P).All(g => g == Own));
        Check("logout: the match goes on for the others", ReferenceEquals(a.P.EventTeam, ta) && a.P._disguiseGarment != null && NoneBack(fa, a));
        // A failed cleanup keeps the UID shut. The new session is what this test is about, so the fence is taken away.
        ((IDictionary)Get(Get(typeof(Kernel)), "cleanups")).Remove(uid);
        b = Join("PlayerB", Arena, 54, 54, uid); fb = b.Read(); fs = s.Read(); fa = a.Read();
        Check("rejoin: no team, no event and his own garment", Off(b) && b.P._disguiseGarment == null && Looks(fs, b.P).SequenceEqual(new[] { Own }) && Looks(fa, b.P).SequenceEqual(new[] { Own }));
        Check("rejoin: he sees the player of the event in the colour of the team", Looks(fb, a.P).LastOrDefault() == Colour(ta));

        // The end, and the end again in all three ways.
        uint shown = Colour(ta); Call(match, "EndEvent", ta);
        fa = a.Read(); fb = b.Read(); fs = s.Read();
        Check("end: his own garment comes back exactly once", Back(fa, a));
        Check("end: he is out of the event and off its map", Off(a) && a.P.MapID != Arena && !Kernel.Maps[Arena].Objects.Contains(a.P) && !Sees(s, a.P) && !Sees(b, a.P));
        Check("end: the spectator keeps no look in the colour of the team", Looks(fs, a.P).LastOrDefault() != shown);
        Check("end: who came back later and the spectator stay where they are", b.P.MapID == Arena && s.P.MapID == Arena && NoneBack(fb, b) && NoneBack(fs, s));
        Call(match, "EndEvent", ta); Call(match, "EndEvent", new object[] { null }); Call(match, "Timeout");
        fa = a.Read(); fb = b.Read(); fs = s.Read();
        Check("end again: nobody gets anything and nothing changes", fa.Count + fb.Count + fs.Count == 0 && Off(a) && a.P._disguiseGarment == null);
        Check("team: the ordinary team of player and spectator is as before", ReferenceEquals(Get(a.P, "Team"), team) && ReferenceEquals(Get(s.P, "Team"), team) && team.Leader == a.P && team.Members.SequenceEqual(new[] { s.P }));
    }
    static bool Yes(Client c) { return (bool)typeof(Player).Assembly.GetType("Albetros.Game.Handler", true).GetMethod("AnswerMatchInvitation", All).Invoke(null, new object[] { c.P, (byte)1 }); }
    static object Get(Type t) { return t.GetField("SessionLifecycle", All).GetValue(null); }

    // Somebody leaves the event map in another way, for example by the command of a GM, and the match ends afterwards.
    static void Away()
    {
        Clear();
        var a = Join("PlayerA", Waiting, 54, 65); var b = Join("PlayerB", Waiting, 55, 66); var s = Join("Watcher", Arena, 52, 52);
        var match = NewMatch(); Call(match, "StartEvent"); object ta = a.P.EventTeam; a.Read(); b.Read(); s.Read();
        bool moved = a.P.ChangeMap(70, 70, City); var fa = a.Read(); var fs = s.Read();
        Check("away: his own garment comes back exactly once, before he leaves the screen", moved && Back(fa, a) && !Sees(s, a.P) && Looks(fs, a.P).LastOrDefault() != Colour(ta));
        Call(match, "EndEvent", new object[] { null }); fa = a.Read();
        Check("away: the end does not give the garment back again", NoneBack(fa, a) && Off(a) && a.P._disguiseGarment == null);
    }

    // The place of one team cannot be entered.
    static void Refused()
    {
        Clear(); var map = Kernel.EventMaps[0]; var bad = map; bad.BlueSpawn = new Point(5000, 5000); Kernel.EventMaps[0] = bad;
        try
        {
            var a = Join("PlayerA", Waiting, 54, 65); var b = Join("PlayerB", Waiting, 55, 66); a.Read(); b.Read();
            var match = NewMatch(); Call(match, "StartEvent"); var blue = Get(match, "Blue"); var left = ReferenceEquals(a.P.EventTeam, blue) ? a : b;
            var f = left.Read();
            Check("refused: who did not get onto the map wears no garment of the team", left.P.MapID == Waiting && left.P._disguiseGarment == null && ItemTypes(f).Length == 0);
            Call(match, "EndEvent", new object[] { null }); f = left.Read();
            Check("refused: the end takes him out of the waiting room without touching the garment", left.P.MapID != Waiting && Off(left) && NoneBack(f, left));
        }
        finally { Kernel.EventMaps[0] = map; }
    }

    static int Main()
    {
        Environment.SetEnvironmentVariable("ALBETROS_GAME_NATIVE5987", "1"); // read once, when Player is first used
        foreach (var part in new Action[] { World, Match, Away, Refused })
            try { part(); }
            catch (Exception error) { count++; failed++; Console.WriteLine("FAIL D30-TDMSYNC harness " + part.Method.Name + ": " + ((error as TargetInvocationException) == null ? error : error.InnerException)); if (part.Method.Name == "World") break; }
        Console.WriteLine("D30-TDMSYNC " + (count - failed) + "/" + count + " PASS");
        Environment.Exit(failed == 0 ? 0 : 1); return 0; // timers of the server would keep the process
    }
}
