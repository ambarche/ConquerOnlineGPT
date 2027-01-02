// D30-FRIENDS (T21) regression after the Codex review of 7e0754f9, compiled like scripts\phase6\AlbetrosAuthResponseLayoutTest.cs
// and built and run by scripts\Test-D30-FRIENDS.ps1. Calls the real Player.AskFriend, Player.BreakFriends and
// Database.SaveFriendPair/BreakFriendPair of the built Game server on synthetic players, with an isolated friend table
// (FakeStore, put in Player.FriendStore) that keeps transactions and fails on demand; no account, client or database.
// Covered: the limits of STR_VIP_Friendadd (VIP0 49/50/51, VIP3 69/70, VIP6 99/100/101), a full target, asking oneself,
// a request of a third player that no longer wipes another pending request, a saved pair in one transaction with the
// names of the server, a failed second row, a failed undo and an uncertain commit that publish nothing and keep the
// request for a retry that joins, a half pair left by an older failure completed only after both ask (never Already), a
// break that removes both rows (also of a friend who is not on line) or nothing, crossed requests at the same moment,
// 100 races of a break and a new request, an expired VIP that keeps every friend, the copy that readers take.
// Not covered: the SQL against the real friend table, the stored procedures that load the list at login, presence
// packets on a live map and the 5987 window [UNVERIFIED].
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Albetros.Game;

// An isolated friend table with transactions and injected failures; it reads the SQL of Database.SaveFriendPair and
// BreakFriendPair only, and never opens a real connection.
sealed class FriendRow { public uint Id, User, Friend; public string Name; public FriendRow Copy() { return (FriendRow)MemberwiseClone(); } }
sealed class FakeStore : IDbConnection
{
    public List<FriendRow> Rows = new List<FriendRow>();
    internal List<FriendRow> Stage;
    public int FailInsert, FailDelete, Commits, Rollbacks, Inserts;
    public bool FailCommit, FailRollback, LoseAck, Unexpected, Engine = true; public int FailBegin;
    uint next = 1, last;
    ConnectionState state = ConnectionState.Closed;
    public int Count(uint user, uint friend) { lock (this) return Rows.Count(r => r.User == user && r.Friend == friend); }
    public void Seed(uint user, uint friend, string name) { lock (this) Rows.Add(new FriendRow { Id = next++, User = user, Friend = friend, Name = name }); }
    internal object Run(string sql, Dictionary<string, object> p, bool scalar)
    {
        var w = System.Text.RegularExpressions.Regex.Matches(sql, "@w[0-9]+").Cast<System.Text.RegularExpressions.Match>().Select(m => p[m.Value]).ToArray();
        if (sql == "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='friend' AND ENGINE='InnoDB'") return Engine ? 1L : 0L;
        if (Stage == null) { Unexpected = true; throw new InvalidOperationException("no transaction"); }
        if (sql.StartsWith("SELECT id,userid FROM friend WHERE (userid=@w") && sql.EndsWith(" FOR UPDATE"))
        {
            var t = new DataTable(); t.Columns.Add("id", typeof(uint)); t.Columns.Add("userid", typeof(uint));
            foreach (var r in Stage.Where(x => x.User == Convert.ToUInt32(w[0]) && x.Friend == Convert.ToUInt32(w[1]) || x.User == Convert.ToUInt32(w[2]) && x.Friend == Convert.ToUInt32(w[3]))) t.Rows.Add(r.Id, r.User);
            return t.CreateDataReader();
        }
        if (sql.StartsWith("SELECT COUNT(DISTINCT friend) FROM friend WHERE userid=@w")) return (long)Stage.Where(r => r.User == Convert.ToUInt32(w[0])).Select(r => r.Friend).Distinct().Count();
        if (sql.StartsWith("SELECT COUNT(*) FROM friend")) return (long)Stage.Count(r => r.User == Convert.ToUInt32(w[0]) && r.Friend == Convert.ToUInt32(w[1]));
        if (sql.StartsWith("SELECT LAST_INSERT_ID()")) return (ulong)last;
        if (sql.StartsWith("INSERT INTO friend"))
        {
            if (++Inserts == FailInsert) throw new InvalidOperationException("injected insert failure");
            Stage.Add(new FriendRow { Id = last = next++, User = Convert.ToUInt32(w[0]), Friend = Convert.ToUInt32(w[1]), Name = (string)w[2] });
            return 1;
        }
        if (sql.StartsWith("DELETE FROM friend"))
        {
            if (FailDelete > 0 && --FailDelete == 0) throw new InvalidOperationException("injected delete failure");
            return Stage.RemoveAll(r => r.User == Convert.ToUInt32(w[0]) && r.Friend == Convert.ToUInt32(w[1]));
        }
        Unexpected = true; throw new InvalidOperationException("unexpected SQL " + sql);
    }
    public IDbTransaction BeginTransaction(IsolationLevel il) { if (FailBegin > 0 && --FailBegin == 0) throw new InvalidOperationException("injected connection failure"); System.Threading.Monitor.Enter(this); Stage = Rows.Select(r => r.Copy()).ToList(); return new FakeTx(this); }
    public IDbTransaction BeginTransaction() { return BeginTransaction(IsolationLevel.Serializable); }
    internal void End(bool commit)
    {
        try
        {
            if (commit) { if (FailCommit) throw new InvalidOperationException("injected commit failure"); Rows = Stage; Commits++; if (LoseAck) { LoseAck = false; throw new InvalidOperationException("injected lost acknowledgement"); } }
            else { if (FailRollback) throw new InvalidOperationException("injected rollback failure"); Rollbacks++; }
        }
        finally { Stage = null; System.Threading.Monitor.Exit(this); }
    }
    public void ChangeDatabase(string databaseName) { }
    public void Close() { state = ConnectionState.Closed; }
    public IDbCommand CreateCommand() { return new FakeCommand(this); }
    public void Open() { state = ConnectionState.Open; }
    public string ConnectionString { get; set; }
    public int ConnectionTimeout { get { return 5; } }
    public string Database { get { return "isolated"; } }
    public ConnectionState State { get { return state; } }
    public void Dispose() { state = ConnectionState.Closed; }
}
sealed class FakeTx : DbTransaction
{
    readonly FakeStore store; bool ended;
    public FakeTx(FakeStore s) { store = s; }
    public override void Commit() { ended = true; store.End(true); }
    public override void Rollback() { if (ended) return; ended = true; store.End(false); }
    protected override DbConnection DbConnection { get { return null; } }
    public override IsolationLevel IsolationLevel { get { return IsolationLevel.Serializable; } }
    protected override void Dispose(bool disposing) { if (!ended) { ended = true; try { store.End(false); } catch (Exception) { } } }
}
sealed class FakeParameter : DbParameter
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
sealed class FakeParameters : DbParameterCollection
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
sealed class FakeCommand : DbCommand
{
    readonly FakeStore store; readonly FakeParameters parameters = new FakeParameters();
    public FakeCommand(FakeStore s) { store = s; }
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
    public override int ExecuteNonQuery() { return Convert.ToInt32(store.Run(CommandText, Values(), false)); }
    public override object ExecuteScalar() { return store.Run(CommandText, Values(), true); }
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() { return new FakeParameter(); }
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) { return (DbDataReader)store.Run(CommandText, Values(), true); }
}

static class FriendsTest
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int count, failed;
    static uint next = 7100000;
    static void Check(string name, bool ok) { count++; if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static FieldInfo Field(Type t, string name)
    {
        for (; t != null; t = t.BaseType) { var f = t.GetField(name, All); if (f != null) return f; }
        throw new MissingFieldException(name);
    }
    static object Raw(Type t) { return FormatterServices.GetUninitializedObject(t); }
    static Type Named(Assembly a, string name) { foreach (var t in a.GetTypes()) if (t.Name == name) return t; throw new TypeLoadException(name); }
    static readonly Type vipType = Named(typeof(Player).Assembly, "VipLine");
    static readonly MethodInfo ask = typeof(Player).GetMethod("AskFriend", All), brk = typeof(Player).GetMethod("BreakFriends", All);
    static readonly MethodInfo applied = typeof(Player).GetMethod("AppliedTo", All);
    static readonly object friendKind = Enum.Parse(applied.GetParameters()[0].ParameterType, "Friend");
    static FakeStore store = new FakeStore();
    // Who is on line, in place of Kernel.Clients.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<uint, Player> live = new System.Collections.Concurrent.ConcurrentDictionary<uint, Player>();

    static object Vip(byte level, uint end) { return Activator.CreateInstance(vipType, All, null, new object[] { level, end, 0L }, null); }
    static IList List(Player p) { return (IList)Field(typeof(Player), "_friends").GetValue(p); }
    // A row already saved before the test: in the list of the player and in the store.
    static void Row(Player p, uint friend, bool saved = false)
    {
        var row = new Albetros.Core.Database.Domain.DbFriend { UserId = p.UID, FriendId = friend, FriendName = "F" + friend };
        List(p).Add(new Structures.Friend(row));
        if (saved) store.Seed(p.UID, friend, row.FriendName);
    }
    static Player P(byte vip, int friends)
    {
        var p = (Player)Raw(typeof(Player));
        p.UID = ++next; p.Name = "Synthetic" + p.UID;
        Field(typeof(Player), "_friends").SetValue(p, new List<Structures.Friend>());
        Field(typeof(Player), "vip").SetValue(p, Vip(vip, 0));
        for (int i = 0; i < friends; i++) Row(p, 900000 + (uint)i);
        live[p.UID] = p;
        return p;
    }
    static string Ask(Player a, Player b) { return ask.Invoke(null, new object[] { a, b, null }).ToString(); }
    // The server looks the friend up itself; null here means that the friend is not on line.
    static string Break(Player a, uint friend, Player online) { Player gone; if (online == null) live.TryRemove(friend, out gone); return brk.Invoke(null, new object[] { a, friend, null }).ToString(); }
    static bool Applied(Player p, Player to) { return (bool)applied.Invoke(p, new[] { friendKind, (object)to.UID }); }
    static void Apply(Player p, Player to) { typeof(Player).GetMethod("SetApply", All).Invoke(p, new[] { friendKind, (object)to.UID }); }
    static int Count(Player p) { return List(p).Count; }
    static bool Lists(Player p, Player f) { return p.GetFriend(f.UID) != null; }
    // Both lists and both saved rows say the same, once each.
    static bool Pair(Player a, Player b) { return Lists(a, b) && Lists(b, a) && store.Count(a.UID, b.UID) == 1 && store.Count(b.UID, a.UID) == 1; }
    static bool Nothing(Player a, Player b) { return !Lists(a, b) && !Lists(b, a) && store.Count(a.UID, b.UID) == 0 && store.Count(b.UID, a.UID) == 0; }
    static void Reset() { store.FailInsert = 0; store.FailDelete = 0; store.FailCommit = false; store.FailRollback = false; store.Inserts = 0; store.LoseAck = false; store.Engine = true; store.FailBegin = 0; }
    // A publish callback of AskFriend that hands the answer on as text.
    static object Publish(Action<string> note)
    {
        var t = ask.GetParameters()[2].ParameterType; var e = t.GetGenericArguments()[0];
        var p = System.Linq.Expressions.Expression.Parameter(e, "answer");
        var text = System.Linq.Expressions.Expression.Call(System.Linq.Expressions.Expression.Convert(p, typeof(object)), typeof(object).GetMethod("ToString"));
        return System.Linq.Expressions.Expression.Lambda(t, System.Linq.Expressions.Expression.Invoke(System.Linq.Expressions.Expression.Constant(note), text), p).Compile();
    }
    static Player[] Asked(Player a, Player b) { Ask(a, b); Reset(); return new[] { a, b }; }

    static int Main()
    {
        var real = Field(typeof(Player), "FriendStore");
        var saved = real.GetValue(null);
        real.SetValue(null, (Func<IDbConnection>)(() => store));
        var rowsField = Field(typeof(Player), "FriendRows"); var savedRows = rowsField.GetValue(null);
        rowsField.SetValue(null, (Func<uint, int, IEnumerable<Albetros.Core.Database.Domain.DbFriend>>)((uid, limit) =>
        {
            lock (store) return store.Rows.Where(r => r.User == uid).Select(r => new Albetros.Core.Database.Domain.DbFriend { Id = r.Id, UserId = r.User, FriendId = r.Friend, FriendName = r.Name }).ToList();
        }));
        var onlineField = Field(typeof(Player), "FriendOnline"); var savedOnline = onlineField.GetValue(null);
        onlineField.SetValue(null, (Func<uint, Player>)(uid => { Player p; return live.TryGetValue(uid, out p) ? p : null; }));
        try { Run(); }
        catch (Exception error) { failed++; Console.WriteLine("FAIL harness: " + (error.InnerException ?? error)); }
        finally { real.SetValue(null, saved); rowsField.SetValue(null, savedRows); onlineField.SetValue(null, savedOnline); }
        Console.WriteLine(count - failed + "/" + count + (failed == 0 ? " PASS" : " FAIL"));
        return failed == 0 ? 0 : 1;
    }

    static void Run()
    {
        var limits = typeof(Player).GetMethod("FriendLimit", All);
        var seen = new List<int>();
        for (byte v = 0; v <= 7; v++) seen.Add((int)limits.Invoke(null, new object[] { v }));
        Check("FriendLimit follows STR_VIP_Friendadd 50,55,60,70,80,90,100 and an unknown level is VIP0", string.Join(",", seen) == "50,55,60,70,80,90,100,50");

        Player a, b, c;
        a = P(0, 49); b = P(0, 0); Check("VIP0 with 49 friends may ask", Ask(a, b) == "Asked" && Applied(a, b));
        a = P(0, 50); b = P(0, 0); Check("VIP0 with 50 friends is full", Ask(a, b) == "Full" && !Applied(a, b) && Count(a) == 50);
        a = P(0, 51); b = P(0, 0); Check("VIP0 with 51 friends is full and keeps all 51", Ask(a, b) == "Full" && Count(a) == 51);
        a = P(3, 69); b = P(0, 0); var three = Ask(a, b); a = P(3, 70);
        Check("VIP3 asks at 69 and is full at 70", three == "Asked" && Ask(a, b) == "Full");
        a = P(6, 99); b = P(0, 0); Check("VIP6 with 99 friends may ask", Ask(a, b) == "Asked");
        a = P(6, 100); Check("VIP6 with 100 friends is full", Ask(a, b) == "Full");
        a = P(6, 101); Check("VIP6 with 101 friends is full and keeps all 101", Ask(a, b) == "Full" && Count(a) == 101);
        a = P(0, 0); b = P(0, 50); Check("a full target refuses the request", Ask(a, b) == "TargetFull" && !Applied(a, b));
        a = P(0, 0); Check("asking oneself does nothing", Ask(a, a) == "Self" && !Applied(a, a) && Count(a) == 0);

        a = P(0, 0); c = P(0, 0); Apply(a, c);
        typeof(Player).GetMethod("FetchApply", new[] { friendKind.GetType() }).Invoke(a, new[] { friendKind });
        Check("evidence: the old read FetchApply(type) wipes the request of A to C", !Applied(a, c));
        a = P(0, 0); b = P(0, 0); c = P(0, 0);
        var first = Ask(a, c); var third = Ask(b, a);
        Check("a request of a third player keeps the pending request of A to C", first == "Asked" && third == "Asked" && Applied(a, c) && Applied(b, a));

        a = P(0, 0); b = P(0, 0); Reset(); int commits = store.Commits;
        var asked = Ask(a, b); var joined = Ask(b, a);
        Check("B answers the request of A: both rows are saved in one transaction and both lists show it", asked == "Asked" && joined == "Joined" && Pair(a, b) && store.Commits == commits + 1);
        Check("the saved rows carry the names of the server and the ids of the store",
            a.GetFriend(b.UID).FriendName == b.Name && b.GetFriend(a.UID).FriendName == a.Name && a.GetFriend(b.UID).Id != 0 && a.GetFriend(b.UID).Id != b.GetFriend(a.UID).Id);
        Check("both requests are answered and asking again says Already", !Applied(a, b) && !Applied(b, a) && Ask(a, b) == "Already" && Pair(a, b));

        a = P(0, 0); b = P(0, 0); Asked(a, b); store.FailInsert = 2;
        var second = Ask(b, a);
        Check("a failed second row saves neither row and changes neither list", second == "Failed" && Nothing(a, b));
        Reset();
        Check("the request still waits, and the retry joins them instead of saying Already", Applied(a, b) && Ask(b, a) == "Joined" && Pair(a, b));

        a = P(0, 0); b = P(0, 0); Asked(a, b); store.FailInsert = 2; store.FailRollback = true;
        var undo = Ask(b, a);
        Check("a failed second row whose undo fails too publishes nothing", undo == "Failed" && !Lists(a, b) && !Lists(b, a));
        Reset();
        a = P(0, 0); b = P(0, 0); Asked(a, b); store.FailCommit = true;
        var commit = Ask(b, a);
        Check("a commit that may not have happened publishes nothing", commit == "Failed" && !Lists(a, b) && !Lists(b, a));
        Reset();

        // A row left on one side by an older failure: B lists A, A does not list B.
        a = P(0, 0); b = P(0, 0); Row(b, a.UID, true);
        var halfA = Ask(a, b); var halfB = Ask(b, a);
        Check("a half pair asks for consent: A is asked, then B completes it with the one missing row", halfA == "Asked" && halfB == "Joined" && Pair(a, b));
        a = P(0, 0); b = P(0, 0); Row(b, a.UID, true);
        var fromB = Ask(b, a); var fromA = Ask(a, b);
        Check("a half pair asked from the side that lists asks first and then joins, never Already", fromB == "Asked" && fromA == "Joined" && Pair(a, b));
        a = P(0, 0); b = P(0, 50); Row(b, a.UID, true);
        Check("a full player who already lists the asker is no reason to refuse", Ask(a, b) == "Asked");

        a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a);
        Check("a break removes both rows and both lists", Break(a, b.UID, b) == "Committed" && Nothing(a, b));
        a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a);
        Check("a break while the friend is not on line removes the row of the friend too", Break(a, b.UID, null) == "Committed" && !Lists(a, b) && store.Count(b.UID, a.UID) == 0 && store.Count(a.UID, b.UID) == 0);
        a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a); store.FailDelete = 2;
        Check("a break whose second row fails removes nothing", Break(a, b.UID, b) != "Committed" && Pair(a, b));
        Reset();
        Check("a break of someone who is not a friend saves nothing", Break(a, 123, null) == "Rejected" && Pair(a, b));

        a = P(0, 0); b = P(0, 0); Apply(a, b); Apply(b, a);
        var results = new string[2];
        var t1 = new System.Threading.Thread(() => results[0] = Ask(a, b)); var t2 = new System.Threading.Thread(() => results[1] = Ask(b, a));
        t1.Start(); t2.Start(); t1.Join(); t2.Join();
        Check("crossed requests at the same moment save the pair once (" + results[0] + ", " + results[1] + ")",
            (results[0] == "Joined") != (results[1] == "Joined") && Array.IndexOf(results, "Already") >= 0 && Pair(a, b) && Count(a) == 1 && Count(b) == 1);
        int bad = 0;
        for (int i = 0; i < 100; i++)
        {
            a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a); Apply(b, a);
            var x = new System.Threading.Thread(() => Break(a, b.UID, b)); var y = new System.Threading.Thread(() => Ask(a, b));
            x.Start(); y.Start(); x.Join(); y.Join();
            if (!(Pair(a, b) || Nothing(a, b)) || Count(a) > 1 || Count(b) > 1) bad++;
        }
        Check("100 races of a break and a new request leave both sides and the store in agreement, never one-sided", bad == 0);

        a = P(6, 100); Field(typeof(Player), "vip").SetValue(a, Vip(6, 1)); b = P(0, 0);
        Check("an expired VIP6 keeps 100 friends and may not add more", Ask(a, b) == "Full" && Count(a) == 100);
        a = P(0, 3); var copy = (Structures.Friend[])typeof(Player).GetMethod("FriendSnapshot", All).Invoke(a, null); Row(a, 1);
        Check("a reader gets a copy of the list", copy.Length == 3 && Count(a) == 4);
        Check("an index outside the list is nobody", a.GetFriendByIndex(-1) == null && a.GetFriendByIndex(4) == null && a.GetFriendByIndex(3) != null);
        // ef3ccc04 returned: a commit whose answer is lost, a reconnect after it, a late answer after a break, stale lists
        // against the table, a login reload during a write and the order of the messages.
        Func<Player, Player> Relogin = old =>
        {
            var p = (Player)Raw(typeof(Player)); p.UID = old.UID; p.Name = old.Name;
            Field(typeof(Player), "_friends").SetValue(p, new List<Structures.Friend>());
            Field(typeof(Player), "vip").SetValue(p, Vip(0, 0));
            live[p.UID] = p;
            typeof(Player).GetMethod("CreateAllFriend", All).Invoke(p, null);
            return p;
        };
        a = P(0, 0); b = P(0, 0); Asked(a, b); store.LoseAck = true;
        var lostJoin = Ask(b, a);
        Check("a join whose commit answer is lost is read again on a new connection: both rows and both lists (" + lostJoin + ")", lostJoin == "Joined" && Pair(a, b) && !Applied(a, b));
        Check("asking again after it says Already and saves nothing", Ask(a, b) == "Already" && Pair(a, b) && store.Inserts == 2);
        store.LoseAck = true; var lostBreak = Break(a, b.UID, b);
        Check("a break whose commit answer is lost is read again: no row and no list on either side (" + lostBreak + ")", lostBreak == "Committed" && Nothing(a, b));
        Check("breaking again saves nothing", Break(a, b.UID, b) == "Rejected" && Nothing(a, b));

        a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a); store.LoseAck = true; Break(a, b.UID, b);
        var b2 = Relogin(b); var reAsk = Ask(b2, a); var reJoin = Ask(a, b2);
        Check("after that break B logs in again with no friend, asks A, and the answer of A saves both rows (" + reAsk + ", " + reJoin + ")",
            reAsk == "Asked" && reJoin == "Joined" && Pair(a, b2));

        a = P(0, 0); b = P(0, 0); Asked(a, b); store.LoseAck = true; store.FailBegin = 2;
        var blind = Ask(b, a);
        var none = (Structures.Friend[])typeof(Player).GetMethod("FriendSnapshot", All).Invoke(a, null);
        Check("when the pair cannot be read again either, nothing is shown and friends stop for both until they log in (" + blind + ")",
            blind == "Failed" && Count(a) == 0 && Count(b) == 0 && none.Length == 0 && Ask(a, b) == "Failed" && store.Count(a.UID, b.UID) == 1 && store.Count(b.UID, a.UID) == 1);
        Reset(); var a2 = Relogin(a); var b3 = Relogin(b);
        Check("the next login of both reads the saved pair and friends work again", Pair(a2, b3) && Ask(a2, b3) == "Already");

        a = P(0, 0); b = P(0, 0); Row(a, b.UID, true);
        var legacyAsk = Ask(a, b); var legacyBreak = Break(a, b.UID, b); var late = Ask(b, a);
        Check("A lists B only, asks B, then breaks: the request dies with it and the late answer of B is a new request (" + legacyAsk + ", " + legacyBreak + ", " + late + ")",
            legacyAsk == "Asked" && legacyBreak == "Committed" && !Applied(a, b) && late == "Asked" && Nothing(a, b));

        a = P(0, 0); b = P(0, 0); for (uint i = 0; i < 50; i++) store.Seed(a.UID, 800000 + i, "S");
        Apply(a, b); var staleFull = Ask(b, a);
        Check("limits count the saved friends: A has 50 in the table though the list shows none, so B cannot add A (" + staleFull + ")",
            staleFull == "TargetFull" && store.Count(a.UID, b.UID) == 0 && store.Count(b.UID, a.UID) == 0 && Count(a) == 0 && Count(b) == 0);
        a = P(0, 0); b = P(0, 0); store.Seed(a.UID, b.UID, "D"); store.Seed(a.UID, b.UID, "D"); Apply(a, b);
        var dup = Ask(b, a);
        Check("two saved rows for one direction are refused and nothing is added (" + dup + ")", dup == "Failed" && store.Count(a.UID, b.UID) == 2 && store.Count(b.UID, a.UID) == 0 && Count(a) == 0 && Count(b) == 0);
        a = P(0, 0); b = P(0, 0); Apply(a, b); store.Engine = false;
        var noEngine = Ask(b, a); Reset();
        Check("a friend table that is not transactional is never written (" + noEngine + ")", noEngine == "Failed" && Nothing(a, b));

        a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a);
        var reloaded = (Player)Raw(typeof(Player)); reloaded.UID = a.UID; reloaded.Name = a.Name;
        Field(typeof(Player), "_friends").SetValue(reloaded, new List<Structures.Friend>()); Field(typeof(Player), "vip").SetValue(reloaded, Vip(0, 0));
        var gate = Field(typeof(Player), "FriendGate").GetValue(null); bool early; System.Threading.Thread loader;
        lock (gate)
        {
            loader = new System.Threading.Thread(() => typeof(Player).GetMethod("CreateAllFriend", All).Invoke(reloaded, null)); loader.Start();
            System.Threading.Thread.Sleep(200);
            early = Count(reloaded) != 0;
            Break(a, b.UID, b);
        }
        loader.Join();
        Check("a login reload waits for the friend gate, so it reads the table after a break and not before it", !early && Count(reloaded) == 0 && Nothing(a, b));

        int disorder = 0;
        for (int i = 0; i < 100; i++)
        {
            a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a);
            var events = new List<string> { "joined" };
            Action<string> note = e => { lock (events) events.Add(e); };
            Player ra = a, rb = b;
            var x = new System.Threading.Thread(() => brk.Invoke(null, new object[] { ra, rb.UID, (Action<Player>)(online => note("broken")) }));
            var y = new System.Threading.Thread(() => { Ask(ra, rb); ask.Invoke(null, new object[] { rb, ra, Publish(r => { if (r == "Joined") note("joined"); }) }); });
            x.Start(); y.Start(); x.Join(); y.Join();
            string lastEvent; lock (events) lastEvent = events[events.Count - 1];
            if (!(Pair(a, b) && lastEvent == "joined" || Nothing(a, b) && lastEvent == "broken")) disorder++;
        }
        Check("100 races of a break and an immediate re-add: the last message sent always matches the saved pair", disorder == 0);
        // 2d8a794f returned: a break whose end stays unknown, a request that outlives it, and a session that is replaced.
        Action<Player> load = p => typeof(Player).GetMethod("CreateAllFriend", All).Invoke(p, null);
        a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a); store.LoseAck = true; store.FailBegin = 2;
        var unknown = Break(a, b.UID, b);
        var hidden = (Structures.Friend[])typeof(Player).GetMethod("FriendSnapshot", All).Invoke(a, null);
        Check("a break whose end cannot be read shows no friend to any reader on either side (" + unknown + ")",
            unknown == "Indeterminate" && hidden.Length == 0 && !Lists(a, b) && !Lists(b, a) && a.GetFriendAmount() == 0 && b.GetFriendAmount() == 0 &&
            a.GetFriendByIndex(0) == null && b.GetFriendByIndex(0) == null && Ask(a, b) == "Failed");
        Reset(); load(a); load(b);
        Check("the next reload shows what the table holds and friends work again", Nothing(a, b) && Ask(a, b) == "Asked" && Ask(b, a) == "Joined" && Pair(a, b));

        a = P(0, 0); b = P(0, 0); Row(a, b.UID, true);
        var open = Ask(a, b); store.LoseAck = true; store.FailBegin = 2; var cut = Break(a, b.UID, b); var waits = Applied(a, b);
        Reset(); load(a); load(b); var lateAnswer = Ask(b, a);
        Check("A lists B only, asks, and a break with an unknown end voids the request: after the reload of both the late answer of B is a new request (" + open + ", " + cut + ", " + lateAnswer + ")",
            open == "Asked" && cut == "Indeterminate" && !waits && lateAnswer == "Asked" && Nothing(a, b));

        a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a); var oldB = b; var newB = Relogin(b); Player told = null;
        var replaced = brk.Invoke(null, new object[] { a, b.UID, (Action<Player>)(p => told = p) }).ToString();
        Check("B logs in again just before the gate: the break changes and tells the new session (" + replaced + ")", replaced == "Committed" && Nothing(a, newB) && ReferenceEquals(told, newB));
        a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a); Player away; live.TryRemove(b.UID, out away); oldB = b; told = a;
        newB = Relogin(b); brk.Invoke(null, new object[] { a, b.UID, (Action<Player>)(p => told = p) });
        Check("B comes back on line just before the gate: the break reaches the new session too", Nothing(a, newB) && ReferenceEquals(told, newB));
        a = P(0, 0); b = P(0, 0); Asked(a, b); oldB = b; newB = Relogin(b);
        Check("a replaced session saves nothing, neither as the one who asks nor as the one who is asked", Ask(oldB, a) == "Failed" && Ask(a, oldB) == "Failed" && Nothing(a, newB) && Ask(newB, a) == "Joined" && Pair(a, newB));
        Check("a replaced session breaks nothing", Break(oldB, a.UID, a) == "Rejected" && Pair(a, newB));

        // "On line" and "off line" wait for the gate, so after a break nobody is told about the other. A raw player has no
        // connection, so a message to the friend of before would end in an error here.
        var presence = new Dictionary<string, Action<Player>>
        {
            { "on line", p => p.SendFriendInfo() },
            { "off line", p => { ((System.Collections.Concurrent.ConcurrentDictionary<uint, Player>)Field(typeof(Albetros.Game.Managers.UserManager), "_userList").GetValue(null))[p.UID] = p; Albetros.Game.Managers.UserManager.LogoutUser(p); } },
        };
        foreach (var tell in presence)
        {
            a = P(0, 0); b = P(0, 0); Asked(a, b); Ask(b, a); Exception wrong = null; bool waited; var who = a;
            var teller = new System.Threading.Thread(() => { try { tell.Value(who); } catch (Exception error) { wrong = error; } });
            lock (gate) { teller.Start(); System.Threading.Thread.Sleep(200); waited = teller.IsAlive; Break(a, b.UID, b); }
            teller.Join();
            Check("the message \"" + tell.Key + "\" waits for a break and is not sent after it" + (wrong == null ? "" : " (" + wrong.GetType().Name + ")"), waited && wrong == null && Nothing(a, b));
        }
        Check("the isolated table met no statement it does not know", !store.Unexpected);

    }
}
