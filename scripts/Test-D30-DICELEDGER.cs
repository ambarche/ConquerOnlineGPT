// D30-DICELEDGER (T49) regression, compiled like scripts\phase6\AlbetrosAuthResponseLayoutTest.cs and built and run by
// scripts\Test-D30-DICELEDGER.ps1. Calls the real DiceKing code of the built Game server; no account, client or database.
// Covered: every one of the 216 rolls with a single Small 40000, a single Big 50000, equal 50000/50000 and mixed
// 40000/50000 both ways, against a ledger the test keeps itself (Small 4-10, Big 11-17, a triple loses both stakes,
// even money): no roll moves more than the stakes, equal stakes only lose on a triple, and the funds rule refuses a
// balance below both stakes or one that a win would carry past the silver cap; the chip frames the 5987 client sends
// (100, 1000, 10000 only, cancel of any placed amount, side 0 or 1); the outcome of a settlement and when the balance is
// shown; a seat that cannot be settled (no session, less silver than its stakes) is refused and keeps its silver.
// The PowerShell runner adds source checks: one snapshot of the table per roll, cancellation of a whole stake, leaving
// the table drops the bets, a session that is gone is never settled.
// Stage 1: Player.SettleDiceResult on an isolated transactional Characters table (Player.CurrencyStore): every roll and
// stake set saved exactly, stakes above the balance, a replaced session, a stale saved balance, an uncertain commit
// that holds the session and shows no balance, a lost commit answer and the next login.
// Stage 2: the real table (DiceRequest, BetDice, CloseDiceRound) with synthetic players beside DiceKing on map 1036,
// fixed faces (PacketHandler.DiceFace) and the packets that would reach the client (Player.SendCapture): joining, all
// rolls and stake sets as chips, one player's ledger over 216 rounds, refused chips, whole-side cancel, leaving before
// and after the table is taken for the roll, a delayed save with a chip and a second close meanwhile, a repeated close,
// a reconnect before and after a round, an unknown commit, a lost answer, two seats with one refused, and a notice right
// after another message.
// Not covered: the reported 210000 loss (no accepted bet for it is in the live log, so it stays [UNVERIFIED]), a real
// database, Hide and reopen of the 5987 window and which button sends side 0 [UNVERIFIED].
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Serialization;
using Albetros.Game;

sealed class TableParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; }
    public override bool IsNullable { get; set; }
    public override string ParameterName { get; set; }
    public override string SourceColumn { get; set; }
    public override DataRowVersion SourceVersion { get; set; }
    public override object Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override void ResetDbType() { }
}
sealed class TableParameters : DbParameterCollection
{
    readonly List<DbParameter> items = new List<DbParameter>();
    public override int Count { get { return items.Count; } }
    public override object SyncRoot { get { return items; } }
    public override int Add(object value) { items.Add((DbParameter)value); return items.Count - 1; }
    public override void AddRange(Array values) { foreach (var v in values) Add(v); }
    public override void Clear() { items.Clear(); }
    public override bool Contains(object value) { return items.Contains((DbParameter)value); }
    public override bool Contains(string value) { return IndexOf(value) >= 0; }
    public override void CopyTo(Array array, int index) { ((ICollection)items).CopyTo(array, index); }
    public override IEnumerator GetEnumerator() { return items.GetEnumerator(); }
    protected override DbParameter GetParameter(int index) { return items[index]; }
    protected override DbParameter GetParameter(string name) { return items[IndexOf(name)]; }
    public override int IndexOf(object value) { return items.IndexOf((DbParameter)value); }
    public override int IndexOf(string name) { return items.FindIndex(p => p.ParameterName == name); }
    public override void Insert(int index, object value) { items.Insert(index, (DbParameter)value); }
    public override void Remove(object value) { items.Remove((DbParameter)value); }
    public override void RemoveAt(int index) { items.RemoveAt(index); }
    public override void RemoveAt(string name) { items.RemoveAt(IndexOf(name)); }
    protected override void SetParameter(int index, DbParameter value) { items[index] = value; }
    protected override void SetParameter(string name, DbParameter value) { items[IndexOf(name)] = value; }
}

// Codex on 2d7546c9: an isolated, transactional Characters table for Player.CommitNativeCurrency through the
// Player.CurrencyStore seam, with injected failures and a save that can be held open. Unknown SQL fails the harness.
sealed class CharDb : IDbConnection
{
    public Dictionary<uint, uint[]> Chars = new Dictionary<uint, uint[]>();   // uid -> money, cp
    Dictionary<uint, uint[]> C;
    public int Commits, Rollbacks; public bool FailCommit, LoseAck, Unexpected;
    public System.Threading.ManualResetEvent Held, Release; // set: the money write waits here until Release
    ConnectionState state;
    public uint Money(uint uid) { lock (this) return Chars[uid][0]; }
    public void Set(uint uid, uint money) { lock (this) Chars[uid] = new uint[] { money, 0 }; }
    internal object Run(string sql, Dictionary<string, object> p)
    {
        Func<string, uint> V = n => Convert.ToUInt32(p[n]);
        if (sql.StartsWith("SELECT COUNT(*) FROM information_schema.TABLES"))
        {
            var m = System.Text.RegularExpressions.Regex.Match(sql, @"IN \(([^)]*)\)");
            return m.Success ? (long)m.Groups[1].Value.Split(',').Length : 1L;
        }
        if (C == null) { Unexpected = true; throw new InvalidOperationException("no transaction " + sql); }
        if (sql == "SELECT Money,CP FROM Characters WHERE UID=@owner FOR UPDATE")
        {
            var t = new DataTable(); t.Columns.Add("Money", typeof(uint)); t.Columns.Add("CP", typeof(uint));
            uint[] ch; if (C.TryGetValue(V("@owner"), out ch)) t.Rows.Add(ch[0], ch[1]);
            return t.CreateDataReader();
        }
        if (sql == "UPDATE Characters SET Money=@money,CP=@cp WHERE UID=@owner AND Money=@oldMoney AND CP=@oldCp")
        {
            var held = Held; if (held != null) { held.Set(); Release.WaitOne(); }
            uint[] ch; if (!C.TryGetValue(V("@owner"), out ch) || ch[0] != V("@oldMoney") || ch[1] != V("@oldCp")) return 0;
            ch[0] = V("@money"); ch[1] = V("@cp"); return 1;
        }
        if (sql == "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money=@money AND CP=@cp")
        { uint[] ch; return (long)(C.TryGetValue(V("@owner"), out ch) && ch[0] == V("@money") && ch[1] == V("@cp") ? 1 : 0); }
        Unexpected = true;
        throw new InvalidOperationException("unexpected SQL " + sql);
    }
    public IDbTransaction BeginTransaction(IsolationLevel il)
    {
        System.Threading.Monitor.Enter(this);
        C = Chars.ToDictionary(k => k.Key, k => (uint[])k.Value.Clone());
        return new CharTx(this);
    }
    public IDbTransaction BeginTransaction() { return BeginTransaction(IsolationLevel.Serializable); }
    internal void End(bool commit)
    {
        try
        {
            if (commit)
            {
                if (FailCommit) throw new InvalidOperationException("injected commit failure");
                Chars = C; Commits++;
                if (LoseAck) { LoseAck = false; throw new InvalidOperationException("injected lost acknowledgement"); }
            }
            else Rollbacks++;
        }
        finally { C = null; System.Threading.Monitor.Exit(this); }
    }
    public void ChangeDatabase(string databaseName) { }
    public void Close() { state = ConnectionState.Closed; }
    public IDbCommand CreateCommand() { return new CharCommand(this); }
    public void Open() { state = ConnectionState.Open; }
    public string ConnectionString { get; set; }
    public int ConnectionTimeout { get { return 5; } }
    public string Database { get { return "isolated"; } }
    public ConnectionState State { get { return state; } }
    public void Dispose() { state = ConnectionState.Closed; }
}
sealed class CharTx : DbTransaction
{
    readonly CharDb db; bool ended;
    public CharTx(CharDb d) { db = d; }
    public override void Commit() { ended = true; db.End(true); }
    public override void Rollback() { if (ended) return; ended = true; db.End(false); }
    protected override DbConnection DbConnection { get { return null; } }
    public override IsolationLevel IsolationLevel { get { return IsolationLevel.Serializable; } }
    protected override void Dispose(bool disposing) { if (!ended) { ended = true; try { db.End(false); } catch (Exception) { } } }
}
sealed class CharCommand : DbCommand
{
    readonly CharDb db; readonly TableParameters parameters = new TableParameters();
    public CharCommand(CharDb d) { db = d; }
    Dictionary<string, object> Values() { var d = new Dictionary<string, object>(); foreach (DbParameter p in parameters) d[p.ParameterName] = p.Value; return d; }
    public override string CommandText { get; set; }
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; }
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    protected override DbConnection DbConnection { get; set; }
    protected override DbParameterCollection DbParameterCollection { get { return parameters; } }
    protected override DbTransaction DbTransaction { get; set; }
    public override void Cancel() { }
    public override int ExecuteNonQuery() { return Convert.ToInt32(db.Run(CommandText, Values())); }
    public override object ExecuteScalar() { return db.Run(CommandText, Values()); }
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() { return new TableParameter(); }
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) { return (DbDataReader)db.Run(CommandText, Values()); }
}

static class DiceLedgerTest
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int count, failed;
    static void Check(string name, bool ok) { count++; if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static FieldInfo Field(Type t, string name)
    {
        for (; t != null; t = t.BaseType) { var f = t.GetField(name, All); if (f != null) return f; }
        throw new MissingFieldException(name);
    }
    static readonly Type handler = typeof(Player).Assembly.GetType("Albetros.Game.PacketHandler", true);
    static MethodInfo M(Type t, string name) { var m = t.GetMethod(name, All); if (m == null) throw new MissingMethodException(name); return m; }
    static readonly MethodInfo balance = M(handler, "DiceBalance"), funds = M(handler, "DiceFunds"), chip = M(handler, "DiceChip"),
        outcome = M(handler, "DiceOutcome"), publishes = M(handler, "DicePublishes");
    static long Balance(uint money, uint small, uint big, int a, int b, int c) { return (long)balance.Invoke(null, new object[] { money, small, big, a, b, c }); }
    static bool Funds(uint money, uint small, uint big) { return (bool)funds.Invoke(null, new object[] { money, small, big }); }
    static byte[] Chip(byte action, byte side, uint amount, int size = 28)
    {
        var f = new byte[size];
        BitConverter.GetBytes((ushort)20).CopyTo(f, 0); BitConverter.GetBytes((ushort)1113).CopyTo(f, 2);
        f[4] = action; f[5] = 1; BitConverter.GetBytes(9999u).CopyTo(f, 8); f[12] = side; BitConverter.GetBytes(amount).CopyTo(f, 16);
        return f;
    }
    static bool Valid(byte[] f) { return (bool)chip.Invoke(null, new object[] { f }); }
    // The ledger of the test: the rule of the owner (NP2, 28 Dec 2026), written out again here.
    static long Expected(uint small, uint big, int a, int b, int c)
    {
        if (a == b && b == c) return -((long)small + big);
        return a + b + c <= 10 ? (long)small - big : (long)big - small;
    }

    // Codex on 2d7546c9, in two stages. Stage 1: Player.SettleDiceResult against an isolated Characters table.
    // Stage 2: the real DiceKing table (DiceRequest, BetDice, CloseDiceRound) with synthetic players on a map with
    // DiceKing, fixed faces and the packets that would go to the client. The ledger of the test is Expected above.
    static readonly CharDb db = new CharDb();
    static readonly List<KeyValuePair<uint, byte[]>> sent = new List<KeyValuePair<uint, byte[]>>();
    static readonly Queue<int> faces = new Queue<int>();
    static Action afterFaces;
    static Map table;
    static readonly uint[][] stakeSets = { new uint[] { 40000, 0 }, new uint[] { 0, 50000 }, new uint[] { 50000, 50000 }, new uint[] { 40000, 50000 }, new uint[] { 50000, 40000 } };

    static object Conv(object v, Type t) { return v == null || t.IsInstanceOfType(v) ? v : t.IsEnum ? Enum.ToObject(t, v) : Convert.ChangeType(v, t); }
    static void SetAny(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            const BindingFlags Own = All | BindingFlags.DeclaredOnly;
            var f = t.GetField(name, Own) ?? t.GetField("_" + char.ToLower(name[0]) + name.Substring(1), Own) ?? t.GetField(char.ToLower(name[0]) + name.Substring(1), Own) ?? t.GetField("<" + name + ">k__BackingField", Own);
            if (f != null) { f.SetValue(o, Conv(value, f.FieldType)); return; }
            var p = t.GetProperty(name, Own);
            if (p != null && p.GetSetMethod(true) != null) { p.SetValue(o, Conv(value, p.PropertyType), null); return; }
        }
        throw new MissingMemberException(name);
    }
    static object Point(int x, int y)
    {
        var c = Field(typeof(Player), "_location").FieldType.GetConstructors().First(k => k.GetParameters().Length == 2);
        var ps = c.GetParameters();
        return c.Invoke(new[] { Conv(x, ps[0].ParameterType), Conv(y, ps[1].ParameterType) });
    }
    static Map Table()
    {
        if (table != null) return table;
        table = new Map(1036, 1036);
        var king = new Npc(); SetAny(king, "UID", 9999u); SetAny(king, "Location", Point(305, 300));
        table.Objects.Add(king);
        return table;
    }
    // A player in the Market next to DiceKing, logged in with a loaded balance that the isolated table also holds.
    static Socket connected;
    static Player Seat(uint uid, uint money, out object seat)
    {
        var p = (Player)FormatterServices.GetUninitializedObject(typeof(Player));
        SetAny(p, "persistenceGate", new object());
        SetAny(p, "Client", connected);
        var cipher = Field(typeof(Player), "nativeCryptographer"); cipher.SetValue(p, FormatterServices.GetUninitializedObject(cipher.FieldType));
        SetAny(p, "UID", uid); SetAny(p, "Name", "Dice" + uid);
        SetAny(p, "_money", money); SetAny(p, "_cp", 0u); SetAny(p, "nativeCurrencyLoaded", true); SetAny(p, "FinishedLogin", true);
        SetAny(p, "mapID", 1036u); SetAny(p, "Map", Table());
        Field(typeof(Player), "_location").SetValue(p, Point(300, 300));
        if (!p.Alive) SetAny(p, "Health", 100);
        if (!p.Alive) throw new InvalidOperationException("the synthetic player is not alive");
        Kernel.Clients[uid] = p;
        db.Set(uid, money);
        seat = FormatterServices.GetUninitializedObject(handler);
        Field(handler, "user").SetValue(seat, p); Field(handler, "diceSeat").SetValue(seat, new object());
        return p;
    }
    static uint Mem(Player p) { return Convert.ToUInt32(Field(typeof(Player), "_money").GetValue(p)); }
    static bool Uncertain(Player p) { return Convert.ToInt32(Field(typeof(Player), "itemPositionUncertain").GetValue(p)) != 0; }
    static List<byte[]> To(uint uid) { lock (sent) return sent.Where(s => s.Key == uid).Select(s => s.Value).ToList(); }
    static bool Said(uint uid, string text) { return To(uid).Any(b => b.Length > 4 && BitConverter.ToUInt16(b, 2) == 1004 && System.Text.Encoding.Default.GetString(b).Contains(text)); }
    static int Rolled(uint uid) { return To(uid).Count(b => b.Length > 4 && BitConverter.ToUInt16(b, 2) == 1004 && System.Text.Encoding.Default.GetString(b).Contains("DiceKing rolled ")); }
    static byte[] MoneyFrame(uint uid, uint money)
    {
        var t = typeof(Player).Assembly.GetTypes().First(x => x.Name == "UpdatePacket");
        var m = t.GetMethods(All).First(x => x.Name == "Create" && x.GetParameters().Length == 3 && x.GetParameters()[1].ParameterType.IsEnum);
        var ps = m.GetParameters();
        var o = m.Invoke(null, new[] { Conv(uid, ps[0].ParameterType), Enum.Parse(ps[1].ParameterType, "Money"), Conv(money, ps[2].ParameterType) });
        var bytes = o as byte[] ?? (byte[])o.GetType().GetMethods(All).First(x => (x.Name == "op_Implicit" || x.Name == "op_Explicit") && x.ReturnType == typeof(byte[])).Invoke(null, new[] { o });
        return ((byte[][])M(t, "EncodeNativeUpdates").Invoke(null, new object[] { bytes })).Single();
    }
    // UpdatePacket.EncodeNativeUpdates writes Environment.TickCount at bytes 4..7.
    static bool Shown(Player p, uint money) { var f = MoneyFrame(p.UID, money); return To(p.UID).Any(b => b.Take(4).SequenceEqual(f.Take(4)) && b.Skip(8).SequenceEqual(f.Skip(8))); }
    static bool AnyMoney(Player p) { var f = MoneyFrame(p.UID, 0); return To(p.UID).Any(b => b.Length == f.Length && BitConverter.ToUInt16(b, 2) == BitConverter.ToUInt16(f, 2)); }
    static void Static(string n, object v) { Field(handler, n).SetValue(null, v); }
    static void ResetCooldown(Player p) { p.lastTalk = Albetros.Core.Native.timeGetTime().AddMilliseconds(-1000); }
    // A new countdown: no bets, nobody settling, every seat watching this round.
    static void Open(params object[] seats)
    {
        ((IDictionary)Field(handler, "diceBets").GetValue(null)).Clear(); Static("settlingDice", false);
        var end = DateTime.UtcNow.AddSeconds(30); Static("diceEnd", end);
        foreach (var s in seats)
        {
            ResetCooldown((Player)Field(handler, "user").GetValue(s));
            Field(handler, "diceMap").SetValue(s, ((Player)Field(handler, "user").GetValue(s)).MapID);
            Field(handler, "watchingUntil").SetValue(s, end);
            Field(handler, "sendCountdown").SetValue(s, false);
        }
        lock (sent) sent.Clear();
    }
    static void Bet(object seat, byte action, byte side, uint amount) { M(handler, "BetDice").Invoke(seat, new object[] { Chip(action, side, amount) }); }
    static void Stake(object seat, byte side, uint amount)
    {
        foreach (uint c in new uint[] { 10000, 1000, 100 }) while (amount >= c) { Bet(seat, 0, side, c); amount -= c; }
    }
    static void Faces(int a, int b, int c) { faces.Clear(); faces.Enqueue(a); faces.Enqueue(b); faces.Enqueue(c); Static("diceEnd", DateTime.UtcNow.AddSeconds(-1)); }
    static void Close(int a, int b, int c) { Faces(a, b, c); M(handler, "CloseDiceRound").Invoke(null, null); }
    static string Rolled(int a, int b, int c, long net) { return "DiceKing rolled " + a + "-" + b + "-" + c + " (" + (a + b + c) + "). Silver change: " + net + "."; }
    static string Settle(Player p, uint small, uint big, int a, int b, int c) { return typeof(Player).GetMethod("SettleDiceResult", All).Invoke(p, new object[] { small, big, a, b, c }).ToString(); }

    static void Stages()
    {
        var store = Field(typeof(Player), "CurrencyStore"); var keepStore = store.GetValue(null);
        var capture = Field(typeof(Player), "SendCapture");
        var face = Field(handler, "DiceFace"); var keepFace = face.GetValue(null);
        store.SetValue(null, (Func<IDbConnection>)(() => db));
        capture.SetValue(null, (Action<Player, byte[]>)((pl, b) => { lock (sent) sent.Add(new KeyValuePair<uint, byte[]>(pl.UID, b)); }));
        face.SetValue(null, (Func<int>)(() =>
        {
            int f = faces.Count > 0 ? faces.Dequeue() : 1;
            if (faces.Count == 0 && afterFaces != null) { var a = afterFaces; afterFaces = null; a(); }
            return f;
        }));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        try
        {
            listener.Start();
            using (var peer = new TcpClient())
            {
                peer.Connect(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
                using (connected = listener.AcceptSocket()) { Stage1(); Stage2(); }
            }
        }
        catch (Exception error) { count++; failed++; Console.WriteLine("FAIL harness: " + (error.InnerException ?? error)); }
        finally { listener.Stop(); store.SetValue(null, keepStore); capture.SetValue(null, null); face.SetValue(null, keepFace); }
    }

    static void Stage1()
    {
        object seat; var p = Seat(7300001, 1000000, out seat);
        int wrong = 0, rounds = 0, quiet = 0;
        foreach (var st in stakeSets)
            for (int a = 1; a <= 6; a++) for (int b = 1; b <= 6; b++) for (int c = 1; c <= 6; c++)
            {
                SetAny(p, "_money", 1000000u); db.Set(p.UID, 1000000); lock (sent) sent.Clear();
                var r = Settle(p, st[0], st[1], a, b, c);
                uint after = (uint)(1000000 + Expected(st[0], st[1], a, b, c));
                if (r != "Committed" || Mem(p) != after || db.Money(p.UID) != after) wrong++;
                if (To(p.UID).Count != 0) quiet++;
                rounds++;
            }
        Check("stage 1: all 216 rolls with the five stake sets save exactly the balance of the test ledger, in memory and in the table (" + rounds + " settlements, " + wrong + " wrong)", rounds == 1080 && wrong == 0);
        Check("stage 1: a settlement sends no balance itself, the table shows it after the round", quiet == 0);
        int commits = db.Commits;
        SetAny(p, "_money", 1000000u); db.Set(p.UID, 1000000);
        Check("stage 1: stakes above the balance are refused before any save", Settle(p, 600000, 600000, 1, 2, 3) == "Rejected" && db.Commits == commits && db.Money(p.UID) == 1000000);
        var poor = Settle(p, 600000, 500000, 1, 2, 3);
        Check("a logged-in seat with less silver than its stakes keeps its silver", poor == "Rejected" && Mem(p) == 1000000 && db.Money(p.UID) == 1000000 && db.Commits == commits);
        Player gone; Kernel.Clients.TryRemove(p.UID, out gone);
        Check("stage 1: a session that is no longer the logged in one is never settled", Settle(p, 40000, 0, 1, 2, 3) == "Rejected" && db.Commits == commits && Mem(p) == 1000000);
        Kernel.Clients[p.UID] = p;
        db.Set(p.UID, 900000);
        var stale = Settle(p, 40000, 0, 1, 2, 3);
        Check("stage 1: a saved balance that changed meanwhile refuses the settlement and keeps both balances (" + stale + ")", stale == "Rejected" && Mem(p) == 1000000 && db.Money(p.UID) == 900000 && !Uncertain(p));
        var q = Seat(7300002, 1000000, out seat); db.FailCommit = true;
        var failedCommit = Settle(q, 40000, 0, 1, 2, 3); db.FailCommit = false;
        lock (sent) sent.Clear();
        var published = (bool)typeof(Player).GetMethod("PublishDiceMoney", All).Invoke(q, null);
        Check("stage 1: a commit that may not have happened is uncertain, the session is held and no balance is shown (" + failedCommit + ")",
            failedCommit == "Indeterminate" && Uncertain(q) && !published && To(q.UID).Count == 0 && db.Money(q.UID) == 1000000 && Mem(q) == 1000000);
        var l = Seat(7300003, 1000000, out seat); db.LoseAck = true;
        var lost = Settle(l, 40000, 0, 1, 2, 3);
        object again; var reload = Seat(7300003, db.Money(7300003), out again);
        Check("stage 1: a commit whose answer is lost is uncertain, and the next login reads the paid balance of the ledger (" + lost + ")",
            lost == "Indeterminate" && Uncertain(l) && Mem(l) == 1000000 && Mem(reload) == 1040000);
    }

    static void Stage2()
    {
        object s1; var p1 = Seat(7400001, 1000000, out s1);
        Open(); ResetCooldown(p1); M(handler, "DiceRequest").Invoke(s1, new object[] { true });
        Check("stage 2: joining the table sends the seat, the rules and the countdown",
            To(p1.UID).Any(b => BitConverter.ToUInt16(b, 2) == 1015) && Said(p1.UID, "Small 4-10, Big 11-17") && To(p1.UID).Any(b => BitConverter.ToUInt16(b, 2) == 1113 && b[4] == 4));

        int wrong = 0, rounds = 0;
        foreach (var st in stakeSets)
            for (int a = 1; a <= 6; a++) for (int b = 1; b <= 6; b++) for (int c = 1; c <= 6; c++)
            {
                SetAny(p1, "_money", 1000000u); db.Set(p1.UID, 1000000); Open(s1);
                if (st[0] != 0) Stake(s1, 0, st[0]);
                if (st[1] != 0) Stake(s1, 1, st[1]);
                var accepted = new uint[2];
                foreach (var reply in To(p1.UID))
                    if (reply.Length == 28 && BitConverter.ToUInt16(reply, 2) == 1113 && reply[4] == 1)
                        accepted[reply[12]] += BitConverter.ToUInt32(reply, 16);
                if (!accepted.SequenceEqual(st)) wrong++;
                Close(a, b, c);
                long net = Expected(st[0], st[1], a, b, c); uint after = (uint)(1000000 + net);
                if (db.Money(p1.UID) != after || Mem(p1) != after || !Said(p1.UID, Rolled(a, b, c, net)) || !Shown(p1, after) || Rolled(p1.UID) != 1) wrong++;
                rounds++;
            }
        Check("stage 2: 216 rolls with the five stake sets placed as chips at the table: saved balance, balance in memory, the notice and the shown balance all follow the ledger (" + rounds + " rounds, " + wrong + " wrong)", rounds == 1080 && wrong == 0);

        object s2; var p2 = Seat(7400002, 10000000, out s2); long ledger = 0; int notices = 0;
        for (int a = 1; a <= 6; a++) for (int b = 1; b <= 6; b++) for (int c = 1; c <= 6; c++)
        {
            Open(s2); Stake(s2, 0, 40000); Stake(s2, 1, 50000); Close(a, b, c);
            ledger += Expected(40000, 50000, a, b, c); notices += Rolled(p2.UID);
        }
        Check("stage 2: one player through 216 rounds of 40000 Small and 50000 Big: the accepted ledger equals the saved balance, one notice per round (" + ledger + ")",
            db.Money(p2.UID) == 10000000 + ledger && Mem(p2) == db.Money(p2.UID) && notices == 216);

        SetAny(p1, "_money", 15000u); db.Set(p1.UID, 15000); Open(s1);
        Bet(s1, 0, 0, 500); bool odd = Said(p1.UID, "Use 100, 1000 or 10000 silver chips");
        ResetCooldown(p1);
        Bet(s1, 0, 0, 10000); Bet(s1, 0, 0, 10000); bool funds = Said(p1.UID, "Keep enough silver for all chips and room for the winnings.");
        Close(1, 2, 3);
        Check("stage 2: a 500 chip and a chip beyond the balance are refused with a notice and only the accepted 10000 is settled",
            odd && funds && db.Money(p1.UID) == 25000 && Mem(p1) == 25000 && Said(p1.UID, Rolled(1, 2, 3, 10000)));

        SetAny(p1, "_money", 1000000u); db.Set(p1.UID, 1000000); Open(s1); int commits = db.Commits;
        Stake(s1, 0, 40000); Bet(s1, 2, 0, 30000); bool changed = Said(p1.UID, "That stake has changed.");
        Bet(s1, 2, 0, 40000); Close(1, 2, 3);
        Check("stage 2: a cancel must name the whole stake of its side; after it the roll moves no silver and says nothing",
            changed && db.Commits == commits && db.Money(p1.UID) == 1000000 && Rolled(p1.UID) == 0);

        Open(s1); Stake(s1, 0, 40000); M(handler, "DiceRequest").Invoke(s1, new object[] { false });
        bool left = To(p1.UID).Any(b => BitConverter.ToUInt16(b, 2) == 1015); Close(1, 2, 3);
        Check("stage 2: leaving the table before the roll drops the bets: nothing is saved and nothing is said",
            left && db.Commits == commits && db.Money(p1.UID) == 1000000 && Rolled(p1.UID) == 0);

        Open(s1); Stake(s1, 0, 40000); afterFaces = () => SetAny(p1, "mapID", 1002u); Close(1, 2, 3); SetAny(p1, "mapID", 1036u);
        Check("stage 2: leaving after the table was taken for the roll is not settled; the player is told the silver did not change",
            db.Commits == commits && db.Money(p1.UID) == 1000000 && Said(p1.UID, "DiceKing could not settle this round. Your silver did not change.") && Shown(p1, 1000000));

        Open(s1, s2); Stake(s1, 0, 40000);
        db.Held = new System.Threading.ManualResetEvent(false); db.Release = new System.Threading.ManualResetEvent(false);
        Faces(1, 2, 3); var closer = new System.Threading.Thread(() => M(handler, "CloseDiceRound").Invoke(null, null)); closer.Start();
        bool reached = db.Held.WaitOne(5000);
        bool waited, idle;
        try
        {
            // The first seat holds its currency lock until the save finishes.
            Bet(s2, 0, 0, 10000); waited = Said(p2.UID, "Wait for the next DiceKing countdown.");
            M(handler, "CloseDiceRound").Invoke(null, null); idle = db.Commits == commits;
        }
        finally { db.Release.Set(); closer.Join(); db.Held = null; db.Release = null; }
        Check("stage 2: while a save is delayed a new chip waits for the next countdown and a second close does nothing; the round is saved once",
            reached && waited && idle && db.Commits == commits + 1 && db.Money(p1.UID) == 1040000 && Mem(p1) == 1040000 && Rolled(p1.UID) == 1);
        M(handler, "CloseDiceRound").Invoke(null, null); Static("diceEnd", DateTime.UtcNow.AddSeconds(-1)); M(handler, "CloseDiceRound").Invoke(null, null);
        Check("stage 2: closing the same round again, now or after its end, settles nothing more", db.Commits == commits + 1 && db.Money(p1.UID) == 1040000);

        SetAny(p1, "_money", 1000000u); db.Set(p1.UID, 1000000); Open(s1); Stake(s1, 0, 40000); commits = db.Commits;
        object s1b; var p1b = Seat(p1.UID, 1000000, out s1b); Close(1, 2, 3);
        Check("stage 2: a reconnect before the roll leaves the old seat unsettled and silent, and the new login keeps the saved balance",
            db.Commits == commits && db.Money(p1.UID) == 1000000 && Mem(p1b) == 1000000 && Rolled(p1.UID) == 0 && !Said(p1.UID, "DiceKing could not"));
        Open(s1b); Stake(s1b, 1, 50000); Close(6, 6, 5);
        Check("stage 2: the new login bets on the balance it loaded and its round is saved on top of it", db.Money(p1.UID) == 1050000 && Mem(p1b) == 1050000);

        object s3; var p3 = Seat(7400003, 1000000, out s3); Open(s3); Stake(s3, 0, 40000); db.FailCommit = true; Close(1, 2, 3); db.FailCommit = false;
        bool held = Uncertain(p3) && !AnyMoney(p3) && Said(p3.UID, "DiceKing could not confirm settlement. Check your balance.");
        Open(s3); Bet(s3, 0, 0, 10000);
        Check("stage 2: an unknown commit tells the player to check the balance, shows none, holds the session and refuses its next chip",
            held && db.Money(p3.UID) == 1000000 && Mem(p3) == 1000000 && Said(p3.UID, "Stand near DiceKing while alive and finish trading first."));
        object s4; var p4 = Seat(7400004, 1000000, out s4); Open(s4); Stake(s4, 0, 40000); db.LoseAck = true; Close(1, 2, 3);
        bool unknown = Said(p4.UID, "DiceKing could not confirm settlement. Check your balance.") && !AnyMoney(p4) && Uncertain(p4);
        object s4b; var p4b = Seat(p4.UID, db.Money(p4.UID), out s4b);
        Check("stage 2: a lost commit answer says it could not confirm, and the next login reads the paid balance of the ledger",
            unknown && Mem(p4) == 1000000 && Mem(p4b) == 1040000);

        object s5; var p5 = Seat(7400005, 1000000, out s5); object s6; var p6 = Seat(7400006, 1000000, out s6);
        db.Set(p5.UID, 900000); Open(s5, s6); Stake(s5, 0, 40000); Stake(s6, 1, 50000); Close(1, 2, 3);
        Check("stage 2: two seats in one round: a stale saved balance refuses only that seat, the other is settled",
            db.Money(p5.UID) == 900000 && Mem(p5) == 1000000 && Said(p5.UID, "DiceKing could not settle this round. Your silver did not change.") &&
            db.Money(p6.UID) == 950000 && Mem(p6) == 950000 && Said(p6.UID, Rolled(1, 2, 3, -50000)));

        object s7; var p7 = Seat(7400007, 1000000, out s7); Open(s7); Stake(s7, 0, 40000);
        Field(typeof(Player), "lastTalk").SetValue(p7, Albetros.Core.Native.timeGetTime()); db.FailCommit = true; Close(1, 2, 3); db.FailCommit = false;
        Check("stage 2: a settlement notice is sent even right after another message (before, SendMessage dropped a line within 500 ms)",
            Said(p7.UID, "DiceKing could not confirm settlement. Check your balance."));
        Check("the isolated table met no statement it does not know", !db.Unexpected);
    }


    static int Main()
    {
        uint cap = 0;
        foreach (var t in typeof(Albetros.Core.Enum.GuildRank).Assembly.GetTypes())
        {
            var f = t.GetField("MAX_USERMONEY", All);
            if (f != null) { cap = Convert.ToUInt32(f.GetValue(null)); break; }
        }
        var stakes = new[] { new uint[] { 40000, 0 }, new uint[] { 0, 50000 }, new uint[] { 50000, 50000 }, new uint[] { 40000, 50000 }, new uint[] { 50000, 40000 } };
        const uint money = 1000000;
        int rolls = 0, wrong = 0, beyond = 0, equalMoves = 0, triples = 0;
        for (int a = 1; a <= 6; a++) for (int b = 1; b <= 6; b++) for (int c = 1; c <= 6; c++)
        {
            rolls++;
            if (a == b && b == c) triples++;
            foreach (var s in stakes)
            {
                long net = Balance(money, s[0], s[1], a, b, c) - money;
                if (net != Expected(s[0], s[1], a, b, c)) wrong++;
                if (Math.Abs(net) > (long)s[0] + s[1]) beyond++;
                if (s[0] == s[1] && net != 0 && !(a == b && b == c)) equalMoves++;
            }
        }
        Check("all 216 rolls (6 triples) settle every stake set as the ledger of the test", rolls == 216 && triples == 6 && wrong == 0);
        Check("no roll moves more silver than the stakes on the table", beyond == 0);
        Check("equal stakes move nothing unless the roll is a triple", equalMoves == 0);
        Check("a triple loses both stakes, 90000 for 40000/50000", Balance(money, 40000, 50000, 4, 4, 4) == money - 90000);
        Check("sum 10 is Small and sum 11 is Big", Balance(money, 40000, 0, 3, 3, 4) == money + 40000 && Balance(money, 40000, 0, 3, 4, 4) == money - 40000);
        Check("a face outside 1-6 settles nothing", Balance(money, 40000, 0, 0, 3, 4) == -1 && Balance(money, 40000, 0, 7, 3, 4) == -1);
        Check("less silver than both stakes settles nothing, exactly both stakes may play", Balance(89999, 40000, 50000, 1, 2, 3) == -1 && Balance(90000, 40000, 50000, 1, 2, 3) == 80000);
        Check("the silver cap is known", cap > 0);
        Check("a win that would carry the balance past the cap is refused before the roll", !Funds(cap - 9999, 10000, 0) && Funds(cap - 10000, 10000, 0) && Funds(cap, 10000, 10000));

        Check("a 5987 chip of 100, 1000 or 10000 on side 0 or 1 is accepted", Valid(Chip(0, 0, 100)) && Valid(Chip(0, 1, 1000)) && Valid(Chip(0, 0, 10000)));
        Check("any other chip, a third side or another frame size is refused", !Valid(Chip(0, 0, 40000)) && !Valid(Chip(0, 2, 100)) && !Valid(Chip(0, 0, 100, 32)) && !Valid(null));
        Check("a cancel names the placed amount and never 0", Valid(Chip(2, 1, 50000)) && !Valid(Chip(2, 1, 0)) && !Valid(Chip(1, 1, 100)));

        var resultType = outcome.GetParameters()[1].ParameterType.GetGenericArguments()[0];
        Func<long, string, string> O = (net, r) => (string)outcome.Invoke(null, new object[] { net, r == null ? null : Enum.Parse(resultType, r) });
        Check("committed is paid, nothing to save is even, a refused save is rejected, an uncertain one unknown",
            O(50000, "Committed") == "paid" && O(0, null) == "even" && O(-40000, "Rejected") == "rejected" && O(-40000, null) == "rejected" && O(-40000, "Indeterminate") == "unknown");
        Check("only an unknown settlement keeps the balance from the player",
            (bool)publishes.Invoke(null, new object[] { "paid" }) && (bool)publishes.Invoke(null, new object[] { "rejected" }) && !(bool)publishes.Invoke(null, new object[] { "unknown" }));

        var p = (Player)FormatterServices.GetUninitializedObject(typeof(Player));
        Field(typeof(Player), "persistenceGate").SetValue(p, new object());
        Field(typeof(Player), "_money").SetValue(p, 1000000u);
        var settle = M(typeof(Player), "SettleDiceResult");
        Func<uint, uint, string> Settle = (s, b) => settle.Invoke(p, new object[] { s, b, 1, 2, 3 }).ToString();
        var noSession = Settle(40000, 0);
        Check("a seat without a live session is refused and keeps its silver (" + noSession + ")", noSession == "Rejected" && (uint)Field(typeof(Player), "_money").GetValue(p) == 1000000u);

        Stages();

        Console.WriteLine(count - failed + "/" + count + (failed == 0 ? " PASS" : " FAIL"));
        return failed == 0 ? 0 : 1;
    }
}
