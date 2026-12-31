// D30-VIPTIME (T39/T41/T42) regression, compiled like scripts\phase6\AlbetrosAuthResponseLayoutTest.cs and built and run
// by scripts\Test-D30-VIPTIME.ps1. Calls the real VIP line and Heaven Blessing code of the built Game server with a clock
// the test sets (unix seconds and DateTime values); no account, client, database or system clock change.
// Covered: the saved line ("vip: <level> <end>") and what Parse refuses; grant, renewal of the same level (30 days on top
// of what is left), a renewal after the end (30 days from now), a lower pack refused while a higher level runs, a higher
// pack, no end, the uint limit; the level ends at the saved second and not one second later or earlier, across a day
// change; the warnings of the last day and the last hour; the remaining time in days/hours/minutes with singular units
// and the local end time; packs 723745-723750 are stars 1-6 and nothing else is; the Heaven Blessing tooltip deadline
// never goes below 0 and survives the Pacific spring gap. The PowerShell runner adds source checks for Remote Repair
// and the Remote Warehouse refusals.
// The pack path: Database.ExecuteInventoryTransaction with ClassNpcChange.ForVip, as Player.TryNativeVipPack calls it,
// on transactional isolated Items and bugs tables: the pack leaves the bag and the line is saved together, a stack keeps
// the rest, a reload reads the newest line, renewal on top of the saved end, a lower pack refused while a higher level runs
// and allowed after the end, a changed VIP line, a changed pack row, a gone session and an uncertain commit all keep the
// pack in the bag and save nothing; a replay saves nothing more. The spring gap end is exactly 37800 seconds away.
// Not covered: which 5987 dialog the Remote Warehouse button opens, the sale rules and texts of the VIP packs, a real
// database and the tooltip as the 5987 client draws it [UNVERIFIED].
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Reflection;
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

// Codex on a4bd803c: the pack goes through the real Database.ExecuteInventoryTransaction with ClassNpcChange.ForVip, as
// Player.TryNativeVipPack calls it, on transactional isolated tables: Items (the bag) and bugs (the VIP lines).
// A statement the tables do not know sets Unexpected and fails the harness.
sealed class PackDb : IDbConnection
{
    public List<Dictionary<string, long>> Items = new List<Dictionary<string, long>>();
    public List<object[]> Bugs = new List<object[]>(); // id, user_id, user_name, bug
    List<Dictionary<string, long>> I; List<object[]> B; long lastId;
    public uint Owner; public int Commits, Rollbacks; public bool FailCommit; public static volatile bool Unexpected;
    ConnectionState state;
    public string Snapshot()
    {
        lock (this) return string.Join(";", Items.OrderBy(r => r["UID"]).Select(r => string.Join(",", r.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value)))) + "|" +
            string.Join(";", Bugs.Select(b => b[0] + ":" + b[1] + ":" + b[3]));
    }
    public static Dictionary<string, long> Row(uint owner, uint uid, uint id, int amount)
    {
        var r = new Dictionary<string, long>();
        foreach (var k in new[] { "Locked", "Suspicious", "Free", "Dura", "MaxDura", "Plus", "Minus", "Enchant", "Soc1", "Soc2", "Color", "SocketProgress", "Progress", "Position" }) r[k] = 0;
        r["Owner"] = owner; r["UID"] = uid; r["ID"] = id; r["Amount"] = amount; return r;
    }
    bool Where(Dictionary<string, long> row, string where, Dictionary<string, object> p)
    {
        foreach (var part in System.Text.RegularExpressions.Regex.Split(where.Trim(), " AND "))
        {
            var m = System.Text.RegularExpressions.Regex.Match(part.Trim(), "^([A-Za-z]+)=(@[A-Za-z0-9]+|[0-9]+)$");
            if (!m.Success || !row.ContainsKey(m.Groups[1].Value)) { Unexpected = true; throw new InvalidOperationException("unexpected condition " + part); }
            long v = m.Groups[2].Value.StartsWith("@") ? Convert.ToInt64(p[m.Groups[2].Value]) : long.Parse(m.Groups[2].Value);
            if (row[m.Groups[1].Value] != v) return false;
        }
        return true;
    }
    internal object Run(string sql, Dictionary<string, object> p)
    {

        var w = System.Text.RegularExpressions.Regex.Matches(sql, "@w[0-9]+").Cast<System.Text.RegularExpressions.Match>().Select(m => p[m.Value]).ToArray();
        if (sql.StartsWith("SELECT COUNT(*) FROM information_schema.TABLES"))
        {
            var list = System.Text.RegularExpressions.Regex.Match(sql, @"IN ?\(([^)]*)\)");
            return (long)(list.Success ? System.Text.RegularExpressions.Regex.Matches(list.Groups[1].Value, "'").Count / 2 : 1);
        }
        if (sql.StartsWith("SELECT COUNT(*) FROM information_schema.COLUMNS")) return 0L;
        if (I == null) { Unexpected = true; throw new InvalidOperationException("no transaction " + sql); }
        if (sql == "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE") return Convert.ToUInt32(p["@owner"]) == Owner ? (object)Owner : null;
        if (sql.StartsWith("SELECT UID,Amount FROM Items WHERE ") && sql.EndsWith(" ORDER BY UID FOR UPDATE"))
        {
            var where = sql.Substring(35, sql.Length - 35 - 24);
            var t = new DataTable(); t.Columns.Add("UID", typeof(uint)); t.Columns.Add("Amount", typeof(ushort));
            foreach (var r in I.Where(r => Where(r, where, p)).OrderBy(r => r["UID"])) t.Rows.Add((uint)r["UID"], (ushort)r["Amount"]);
            return t.CreateDataReader();
        }
        if (sql.StartsWith("SELECT COUNT(*) FROM Items WHERE ")) return (long)I.Count(r => Where(r, sql.Substring(33), p));
        if (sql.StartsWith("DELETE FROM Items WHERE ")) { var hit = I.Where(r => Where(r, sql.Substring(24), p)).ToList(); foreach (var r in hit) I.Remove(r); return hit.Count; }
        if (sql.StartsWith("UPDATE Items SET Amount=@next WHERE "))
        { var hit = I.Where(r => Where(r, sql.Substring(36), p)).ToList(); foreach (var r in hit) r["Amount"] = Convert.ToInt64(p["@next"]); return hit.Count; }
        if (sql.StartsWith("SELECT COALESCE(MAX(id),0) FROM bugs WHERE user_id=@w") && sql.EndsWith(" AND LENGTH(user_name)=0 AND bug LIKE 'vip: %'"))
            return B.Where(b => Convert.ToUInt32(b[1]) == Convert.ToUInt32(w[0]) && (string)b[2] == "" && ((string)b[3]).StartsWith("vip: ")).Select(b => (long)b[0]).DefaultIfEmpty(0L).Max();
        if (sql.StartsWith("INSERT INTO bugs (user_id,user_name,time,bug) VALUES (@w"))
        { lastId = Math.Max(lastId, Bugs.Concat(B).Select(b => (long)b[0]).DefaultIfEmpty(0L).Max()) + 1; B.Add(new object[] { lastId, Convert.ToUInt32(w[0]), Convert.ToString(w[1]), Convert.ToString(w[3]) }); return 1; }
        if (sql == "SELECT LAST_INSERT_ID()") return lastId;
        Unexpected = true;
        throw new InvalidOperationException("unexpected SQL " + sql);
    }
    public long Newest(uint owner) { lock (this) return Bugs.Where(b => Convert.ToUInt32(b[1]) == owner).Select(b => (long)b[0]).DefaultIfEmpty(0L).Max(); }
    public string NewestText(uint owner) { lock (this) return Bugs.Where(b => Convert.ToUInt32(b[1]) == owner).OrderBy(b => (long)b[0]).Select(b => (string)b[3]).LastOrDefault(); }
    public IDbTransaction BeginTransaction(IsolationLevel il)
    {
        System.Threading.Monitor.Enter(this);
        I = Items.Select(r => new Dictionary<string, long>(r)).ToList(); B = Bugs.Select(b => (object[])b.Clone()).ToList();
        return new PackTx(this);
    }
    public IDbTransaction BeginTransaction() { return BeginTransaction(IsolationLevel.Serializable); }
    internal void End(bool commit)
    {
        try
        {
            if (commit) { if (FailCommit) throw new InvalidOperationException("injected commit failure"); Items = I; Bugs = B; Commits++; }
            else Rollbacks++;
        }
        finally { I = null; B = null; System.Threading.Monitor.Exit(this); }
    }
    public void ChangeDatabase(string databaseName) { }
    public void Close() { state = ConnectionState.Closed; }
    public IDbCommand CreateCommand() { return new PackCommand(this); }
    public void Open() { state = ConnectionState.Open; }
    public string ConnectionString { get; set; }
    public int ConnectionTimeout { get { return 5; } }
    public string Database { get { return "isolated"; } }
    public ConnectionState State { get { return state; } }
    public void Dispose() { state = ConnectionState.Closed; }
}
sealed class PackTx : DbTransaction
{
    readonly PackDb db; bool ended;
    public PackTx(PackDb d) { db = d; }
    public override void Commit() { ended = true; db.End(true); }
    public override void Rollback() { if (ended) return; ended = true; db.End(false); }
    protected override DbConnection DbConnection { get { return null; } }
    public override IsolationLevel IsolationLevel { get { return IsolationLevel.Serializable; } }
    protected override void Dispose(bool disposing) { if (!ended) { ended = true; try { db.End(false); } catch (Exception) { } } }
}
sealed class PackCommand : DbCommand
{
    readonly PackDb db; readonly TableParameters parameters = new TableParameters();
    public PackCommand(PackDb d) { db = d; }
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

static class VipTimeTest
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int count, failed;
    static void Check(string name, bool ok) { count++; if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static Type Named(Assembly a, string name) { foreach (var t in a.GetTypes()) if (t.Name == name) return t; throw new TypeLoadException(name); }
    static readonly Type line = Named(typeof(Player).Assembly, "VipLine");
    static object V(byte kept, uint end) { return Activator.CreateInstance(line, All, null, new object[] { kept, end, 0L }, null); }
    static object Call(object o, string name, params object[] args) { return line.GetMethod(name, All).Invoke(o, args); }
    static byte Level(object v, uint now) { return (byte)Call(v, "Level", now); }
    static int Stage(object v, uint now) { return (int)Call(v, "Stage", now); }
    static string Left(object v, uint now, bool login) { return (string)Call(v, "TimeLeft", now, login); }
    static uint End(object v) { return (uint)line.GetField("End", All).GetValue(v); }
    static byte Kept(object v) { return (byte)line.GetField("Kept", All).GetValue(v); }
    static object After(object v, byte star, uint now, out string refusal)
    {
        var args = new object[] { star, now, null };
        var next = line.GetMethod("After", All).Invoke(v, args);
        refusal = (string)args[2];
        return next;
    }

    static readonly Type database = typeof(Player).Assembly.GetType("Albetros.Game.Database", true);
    static readonly Type writeType = database.GetNestedType("InventoryWrite", All);
    const uint Owner = 1000301, Days30 = 30 * 86400, T0 = 1800000000;
    static object PV(byte kept, uint end, long row) { return Activator.CreateInstance(line, All, null, new object[] { kept, end, row }, null); }
    static void Set(object o, string n, object v)
    {
        var p = o.GetType().GetProperty(n, All);
        if (p != null && p.CanWrite) { p.SetValue(o, Convert.ChangeType(v, p.PropertyType), null); return; }
        var f = o.GetType().GetField(n, All) ?? o.GetType().GetField("<" + n + ">k__BackingField", All);
        if (f == null) throw new MissingMemberException(n);
        f.SetValue(o, Convert.ChangeType(v, f.FieldType));
    }
    static object Pack(uint uid, uint id, ushort amount)
    {
        var t = Named(typeof(Player).Assembly, "ItemInfo"); object o;
        try { o = Activator.CreateInstance(t, true); } catch (MissingMethodException) { o = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t); }
        Set(o, "UniqueID", uid); Set(o, "StaticID", id); Set(o, "Amount", amount);
        return o;
    }
    static PackDb Bag(params uint[] packs)
    {
        var d = new PackDb { Owner = Owner };
        for (int i = 0; i < packs.Length; i += 3) d.Items.Add(PackDb.Row(Owner, packs[i], packs[i + 1], (int)packs[i + 2]));
        return d;
    }
    // As ReadVip: the newest line with its row, or level 0 when nothing is kept.
    static object Read(PackDb d) { var text = d.NewestText(Owner); return text == null ? PV(0, 0, 0) : Call(null, "Parse", text, d.Newest(Owner)); }
    static Dictionary<uint, ushort> Rows(PackDb d) { return d.Items.Where(r => r["Owner"] == Owner && r["Position"] == 0).ToDictionary(r => (uint)r["UID"], r => (ushort)r["Amount"]); }
    // As Player.TryNativeVipPack: After decides, then the pack and the new line in one inventory transaction.
    static string Use(PackDb d, uint uid, uint id, ushort amount, object prior, uint now, out object change, Dictionary<uint, ushort> rows = null, Func<bool> owns = null)
    {
        byte star = (byte)Call(null, "Star", id); string refusal; change = null;
        var next = After(prior, star, now, out refusal);
        if (next == null) return "Refused";
        change = Activator.CreateInstance(database.GetNestedType("VipChange", All), All, null, new[] { prior, next }, null);
        var plan = database.GetNestedType("ClassNpcChange", All).GetMethod("ForVip", All).Invoke(null, new object[] { (byte)15, (byte)70, change });
        var c = writeType.GetConstructors(All).First(x => x.GetParameters().Length >= 3 && x.GetParameters()[0].ParameterType.Name == "ItemInfo");
        var cp = c.GetParameters(); var ca = new object[cp.Length];
        ca[0] = Pack(uid, id, amount); ca[1] = amount; ca[2] = amount > 1 ? (object)(ushort)(amount - 1) : null;
        for (int i = 3; i < cp.Length; i++) ca[i] = cp[i].DefaultValue;
        var writes = Array.CreateInstance(writeType, 1); writes.SetValue(c.Invoke(ca), 0);
        var m = database.GetMethod("ExecuteInventoryTransaction", All); var ps = m.GetParameters(); var a = new object[ps.Length];
        a[0] = d; a[1] = Owner; a[2] = rows ?? Rows(d); a[3] = writes; a[4] = owns ?? (() => true);
        for (int i = 5; i < ps.Length; i++) a[i] = ps[i].Name == "character" ? plan : ps[i].DefaultValue;
        return m.Invoke(null, a).ToString();
    }
    static object Saved(object change) { return change.GetType().GetField("Saved", All).GetValue(change); }

    static void Packs()
    {
        object ch;
        for (uint id = 723745; id <= 723750; id++)
        {
            uint uid = 6100000 + id;
            var store = Bag(uid, id, 1);
            var result = Use(store, uid, id, 1, Read(store), T0, out ch);
            var restored = Read(store);
            Check("grant and reload pack " + id, result == "Committed" && store.Commits == 1 &&
                store.Items.Count == 0 && store.Bugs.Count == 1 && restored != null &&
                Kept(restored) == id - 723744 && End(restored) == T0 + Days30);
        }
        var d = Bag(5000001, 723747, 1);
        var r = Use(d, 5000001, 723747, 1, Read(d), T0, out ch);
        var saved = Saved(ch); var back = Read(d);
        Check("a 3-star pack used from the bag (" + r + ") goes from the bag and saves one line vip: 3 <now + 30 days> in the same transaction",
            r == "Committed" && d.Commits == 1 && d.Items.Count == 0 && d.Bugs.Count == 1 && d.NewestText(Owner) == "vip: 3 " + (T0 + Days30) &&
            saved != null && Kept(saved) == 3 && End(saved) == T0 + Days30 && (long)line.GetField("Row", All).GetValue(saved) == d.Newest(Owner));
        Check("after a reload the saved line gives VIP 3 until the saved second and level 0 from that second",
            Kept(back) == 3 && Level(back, T0 + Days30 - 1) == 3 && Level(back, T0 + Days30) == 0);
        string granted = d.Snapshot();
        var replay = Use(d, 5000001, 723747, 1, PV(0, 0, 0), T0, out ch);
        Check("rejected replay cannot consume a pack or save another line", replay == "Rejected" &&
            d.Snapshot() == granted && d.Commits == 1);

        d.Items.Add(PackDb.Row(Owner, 5000002, 723747, 2)); string before = d.Snapshot();
        r = Use(d, 5000002, 723747, 2, Read(d), T0 + 86400, out ch); back = Read(d);
        Check("a second 3-star pack from a stack of 2 (" + r + ") leaves 1 in the stack and adds 30 days on top of the saved end",
            r == "Committed" && d.Items.Count == 1 && d.Items[0]["Amount"] == 1 && Kept(back) == 3 && End(back) == T0 + 2 * Days30 && d.Bugs.Count == 2);

        d.Items.Add(PackDb.Row(Owner, 5000003, 723745, 1)); before = d.Snapshot(); int commits = d.Commits;
        string refusal; After(Read(d), 1, T0 + 86400, out refusal);
        r = Use(d, 5000003, 723745, 1, Read(d), T0 + 86400, out ch);
        Check("a 1-star pack while VIP 3 runs is refused before any write and stays in the bag", r == "Refused" && d.Snapshot() == before && d.Commits == commits &&
            refusal != null && refusal.Contains("higher than this pack"));
        uint later = T0 + 2 * Days30 + 1;
        r = Use(d, 5000003, 723745, 1, Read(d), later, out ch); back = Read(d);
        Check("after VIP 3 has ended the 1-star pack (" + r + ") gives VIP 1 for 30 days from that moment", r == "Committed" && Kept(back) == 1 && End(back) == later + Days30 && Level(back, later) == 1);

        d = Bag(5000004, 723750, 1); Use(d, 5000004, 723750, 1, Read(d), T0, out ch);
        d.Items.Add(PackDb.Row(Owner, 5000005, 723750, 1));
        var stale = Read(d); d.Bugs.Add(new object[] { 99L, Owner, "", "vip: 6 0" }); before = d.Snapshot(); int rollbacks = d.Rollbacks;
        r = Use(d, 5000005, 723750, 1, stale, T0, out ch);
        Check("a VIP line that changed between the read and the use (" + r + ") is refused and rolled back: the pack is still in the bag and no line is added",
            r == "Rejected" && d.Snapshot() == before && d.Rollbacks == rollbacks + 1 && d.Items.Any(x => x["UID"] == 5000005 && x["Amount"] == 1));

        d = Bag(5000006, 723748, 1); var rows = Rows(d); d.Items[0]["Amount"] = 3; before = d.Snapshot();
        r = Use(d, 5000006, 723748, 1, Read(d), T0, out ch, rows);
        Check("a pack row that changed after the bag was read (" + r + ") is refused and nothing is written", r == "Rejected" && d.Snapshot() == before && d.Bugs.Count == 0);
        d.Items[0]["Amount"] = 1; before = d.Snapshot();
        r = Use(d, 5000006, 723748, 1, Read(d), T0, out ch, null, () => false);
        Check("a session that is gone (" + r + ") keeps the pack and gives no VIP", r == "Rejected" && d.Snapshot() == before && d.Bugs.Count == 0);
        d.FailCommit = true; r = Use(d, 5000006, 723748, 1, Read(d), T0, out ch); d.FailCommit = false;
        Check("a commit that may not have happened (" + r + ") is uncertain, never done, and the bag and lines are as before", r == "Indeterminate" && d.Snapshot() == before);
        r = Use(d, 5000006, 723748, 1, Read(d), T0, out ch); back = Read(d);
        Check("the same pack used again after that (" + r + ") saves VIP 4 once", r == "Committed" && d.Items.Count == 0 && d.Bugs.Count == 1 && Kept(back) == 4);
        Check("all isolated pack stores recognized every statement", !PackDb.Unexpected);
    }

    static int Main()
    {
        const uint day = 86400, d30 = 30 * 86400;
        uint now = 1798588800; // 30 Dec 2026 00:00 UTC, a day change
        string why;

        var saved = V(4, now + 5000);
        var back = line.GetMethod("Parse", All).Invoke(null, new object[] { (string)line.GetProperty("Text", All).GetValue(saved, null), 7L });
        Check("the saved line reads back to the same level and end", back != null && Kept(back) == 4 && End(back) == now + 5000);
        Func<string, bool> refused = s => line.GetMethod("Parse", All).Invoke(null, new object[] { s, 0L }) == null;
        Check("Parse refuses level 7, a missing part, another prefix and nothing", refused("vip: 7 1") && refused("vip: 3") && refused("VIP: 3 1") && refused(null));

        var none = V(0, 0);
        var first = After(none, 3, now, out why);
        Check("a 3-star pack on no VIP gives level 3 for 30 days", first != null && why == null && Kept(first) == 3 && End(first) == now + d30);
        var renewed = After(first, 3, now + 10 * day, out why);
        Check("renewing the same level adds 30 days to what is left", renewed != null && End(renewed) == now + 2 * d30);
        var late = After(first, 3, now + d30 + 5, out why);
        Check("renewing after the end counts 30 days from now", late != null && End(late) == now + d30 + 5 + d30);
        var lower = After(first, 2, now + day, out why);
        Check("a lower pack is refused while the higher level runs and stays in the bag", lower == null && why != null && why.Contains("higher"));
        var higher = After(first, 5, now + day, out why);
        Check("a higher pack gives its level for 30 days from now [the days left of the lower level are not carried, UNVERIFIED]", higher != null && Kept(higher) == 5 && End(higher) == now + day + d30);
        var permanent = After(V(6, 0), 6, now, out why);
        Check("the same level without an end is refused", permanent == null && why != null && why.Contains("without an end"));
        var full = After(V(6, uint.MaxValue - 10), 6, now, out why);
        Check("a renewal past the uint limit is refused", full == null && why != null);
        Check("star 0 gives nothing", After(none, 0, now, out why) == null);

        var running = V(4, now + day);
        Check("the level holds up to one second before its end", Level(running, now + day - 1) == 4);
        Check("the level ends at the saved second and stays ended", Level(running, now + day) == 0 && Level(running, now + 2 * day) == 0);
        Check("a level without an end never ends", Level(V(6, 0), uint.MaxValue) == 6);
        Check("warnings: none with more than a day, the last day, the last hour, ended",
            Stage(running, now - 1) == 0 && Stage(running, now) == 1 && Stage(running, now + day - 3600) == 2 && Stage(running, now + day) == 3 && Stage(V(0, now), now) == 0 && Stage(V(6, 0), now) == 0);

        var long1 = V(5, now + 2 * day + 5 * 3600 + 60);
        var text = Left(long1, now, false);
        var local = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(now + 2 * day + 5 * 3600 + 60).ToLocalTime().ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture);
        Check("remaining time in days and hours with the local end (" + text + ")", text == "VIP 5: 2 days 5 hours left, until " + local + ".");
        Check("one of each unit is singular", Left(V(5, now + day + 3600 + 30), now, false).StartsWith("VIP 5: 1 day 1 hour left"));
        Check("under a day it counts hours and minutes", Left(V(5, now + 59 * 60 + 30), now, false).StartsWith("VIP 5: 0 hours 59 minutes left"));
        Check("under a minute says so", Left(V(5, now + 30), now, false).StartsWith("VIP 5: less than a minute left"));
        Check("at login only the last three days are announced", Left(V(5, now + 3 * day), now, true) == null && Left(V(5, now + 3 * day - 1), now, true) != null);
        Check("no end is shown when asked and not at login, an ended level shows nothing",
            Left(V(6, 0), now, false) == "VIP 6: no end date." && Left(V(6, 0), now, true) == null && Left(V(4, now), now, false) == null);

        var star = line.GetMethod("Star", All);
        var stars = "";
        for (uint id = 723744; id <= 723751; id++) stars += star.Invoke(null, new object[] { id });
        Check("packs 723745-723750 are stars 1-6 and their neighbours are none", stars == "01234560");

        var bless = typeof(Player).GetMethod("BlessingDisplaySeconds", All);
        Func<DateTime, DateTime, long> B = (u, l) => (long)bless.Invoke(null, new object[] { u, l });
        var pacific = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
        var nowUtc = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);
        var wall = TimeZoneInfo.ConvertTimeFromUtc(nowUtc.AddHours(2), pacific);
        Check("the blessing tooltip counts down to its deadline", B(nowUtc, wall) == 7200);
        Check("a blessing that has ended shows 0, never less", B(nowUtc, wall.AddHours(-5)) == 0);
        var gap = new DateTime(2027, 3, 14, 2, 30, 0);
        long inGap = -1; try { inGap = B(new DateTime(2027, 3, 14, 0, 0, 0, DateTimeKind.Utc), gap); } catch { }
        Check("an end at 02:30 inside the Pacific spring gap uses 03:30 PDT, exactly 37800 seconds after 00:00 UTC (" + inGap + ")", inGap == 37800);

        Packs();
        Console.WriteLine(count - failed + "/" + count + (failed == 0 ? " PASS" : " FAIL"));
        return failed == 0 ? 0 : 1;
    }
}
