// D30-TRADETX (T61) regression, compiled like scripts\phase6\AlbetrosAuthResponseLayoutTest.cs and built and run by
// scripts\Test-D30-TRADETX.ps1. Calls the real Database.TryTradeBalances, ValidTradeItems and ExecuteTradeSettlement of
// the built Game server against isolated Characters and Items tables in memory, with transactions and injected
// failures, read from the SQL the server writes; no account, client or database. The server settles trades on MySQL
// (MySqlHandler), not PostgreSQL as the unit text says.
// Covered: two players exchanging an item, Silver and CPs with exact balances, more than a player has, the silver cap,
// a full bag on either side, the same item offered twice or by both sides, a balance or bag that changed after the
// accept, an item that became locked, a repeated confirmation of the same accept, two settlements at the same moment,
// a session that ends before the commit, a failed write, a commit that may not have happened and a failed rollback.
// After every case the whole state (each item UID with owner, place and amount, Silver and CPs of each player) is
// compared with what it must be, with negative controls; an empty trade, a lost acknowledgement with a reload and a replay. The runner adds
// source checks for CommitNativeExchange.
// Not covered: the real InnoDB tables, the trade window packets of 5987 and live disconnects [UNVERIFIED].
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Reflection;
using Albetros.Game;

sealed class TradeDb : IDbConnection
{
    public Dictionary<uint, uint[]> Chars = new Dictionary<uint, uint[]>();            // uid -> money, cp
    public Dictionary<uint, uint[]> Items = new Dictionary<uint, uint[]>();            // uid -> owner, position, amount, free, locked, suspicious
    internal Dictionary<uint, uint[]> C, I;
    public int FailWrite, Writes, Commits, Rollbacks; public bool FailCommit, FailAfterCommit, FailRollback;
    ConnectionState state;
    static Dictionary<uint, uint[]> Copy(Dictionary<uint, uint[]> d) { return d.ToDictionary(k => k.Key, k => (uint[])k.Value.Clone()); }
    internal object Run(string sql, Dictionary<string, object> p, bool reader)
    {
        Func<string, uint> V = n => Convert.ToUInt32(p[n]);
        if (sql == "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('items','characters') AND ENGINE='InnoDB'") return 2L;
        if (C == null) throw new InvalidOperationException("no transaction");
        if (sql == "SELECT Money,CP FROM Characters WHERE UID=@owner FOR UPDATE")
        {
            var t = new DataTable(); t.Columns.Add("Money", typeof(uint)); t.Columns.Add("CP", typeof(uint));
            uint[] ch; if (C.TryGetValue(V("@owner"), out ch)) t.Rows.Add(ch[0], ch[1]);
            return t.CreateDataReader();
        }
        if (sql == "SELECT UID,Amount,Free,Locked,Suspicious FROM Items WHERE Owner=@owner AND Position=0 ORDER BY UID FOR UPDATE")
        {
            var t = new DataTable(); foreach (var n in new[] { "UID", "Amount", "Free", "Locked", "Suspicious" }) t.Columns.Add(n, typeof(uint));
            foreach (var it in I.Where(x => x.Value[0] == V("@owner") && x.Value[1] == 0).OrderBy(x => x.Key)) t.Rows.Add(it.Key, it.Value[2], it.Value[3], it.Value[4], it.Value[5]);
            return t.CreateDataReader();
        }
        if (sql == "UPDATE Items SET Owner=@receiver WHERE Owner=@owner AND UID=@uid AND Position=0 AND Amount=@amount AND Free=0 AND Locked=0 AND Suspicious=0")
        {
            if (++Writes == FailWrite) throw new InvalidOperationException("injected write failure");
            uint[] it; if (!I.TryGetValue(V("@uid"), out it) || it[0] != V("@owner") || it[1] != 0 || it[2] != V("@amount") || it[3] + it[4] + it[5] != 0) return 0;
            it[0] = V("@receiver"); return 1;
        }
        if (sql == "SELECT COUNT(*) FROM Items WHERE Owner=@receiver AND UID=@uid AND Position=0 AND Amount=@amount")
        { uint[] it; return (long)(I.TryGetValue(V("@uid"), out it) && it[0] == V("@receiver") && it[1] == 0 && it[2] == V("@amount") ? 1 : 0); }
        if (sql == "UPDATE Characters SET Money=@money,CP=@cp WHERE UID=@owner AND Money=@oldMoney AND CP=@oldCp")
        {
            if (++Writes == FailWrite) throw new InvalidOperationException("injected write failure");
            uint[] ch; if (!C.TryGetValue(V("@owner"), out ch) || ch[0] != V("@oldMoney") || ch[1] != V("@oldCp")) return 0;
            ch[0] = V("@money"); ch[1] = V("@cp"); return 1;
        }
        if (sql == "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money=@money AND CP=@cp")
        { uint[] ch; return (long)(C.TryGetValue(V("@owner"), out ch) && ch[0] == V("@money") && ch[1] == V("@cp") ? 1 : 0); }
        throw new InvalidOperationException("unexpected SQL " + sql);
    }
    public IDbTransaction BeginTransaction(IsolationLevel il) { System.Threading.Monitor.Enter(this); C = Copy(Chars); I = Copy(Items); return new TradeTx(this); }
    public IDbTransaction BeginTransaction() { return BeginTransaction(IsolationLevel.Serializable); }
    internal void End(bool commit)
    {
        try
        {
            if (commit) { if (FailCommit) throw new InvalidOperationException("injected commit failure"); Chars = C; Items = I; Commits++; if (FailAfterCommit) throw new InvalidOperationException("injected lost acknowledgement"); }
            else { if (FailRollback) throw new InvalidOperationException("injected rollback failure"); Rollbacks++; }
        }
        finally { C = null; I = null; System.Threading.Monitor.Exit(this); }
    }
    public void ChangeDatabase(string databaseName) { }
    public void Close() { state = ConnectionState.Closed; }
    public IDbCommand CreateCommand() { return new TradeCommand(this); }
    public void Open() { state = ConnectionState.Open; }
    public string ConnectionString { get; set; }
    public int ConnectionTimeout { get { return 5; } }
    public string Database { get { return "isolated"; } }
    public ConnectionState State { get { return state; } }
    public void Dispose() { state = ConnectionState.Closed; }
}
sealed class TradeTx : DbTransaction
{
    readonly TradeDb db; bool ended;
    public TradeTx(TradeDb d) { db = d; }
    public override void Commit() { ended = true; db.End(true); }
    public override void Rollback() { if (ended) return; ended = true; db.End(false); }
    protected override DbConnection DbConnection { get { return null; } }
    public override IsolationLevel IsolationLevel { get { return IsolationLevel.Serializable; } }
    protected override void Dispose(bool disposing) { if (!ended) { ended = true; try { db.End(false); } catch (Exception) { } } }
}
sealed class TradeParameter : DbParameter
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
sealed class TradeParameters : DbParameterCollection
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
sealed class TradeCommand : DbCommand
{
    readonly TradeDb db; readonly TradeParameters parameters = new TradeParameters();
    public TradeCommand(TradeDb d) { db = d; }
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
    public override int ExecuteNonQuery() { return Convert.ToInt32(db.Run(CommandText, Values(), false)); }
    public override object ExecuteScalar() { return db.Run(CommandText, Values(), false); }
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() { return new TradeParameter(); }
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) { return (DbDataReader)db.Run(CommandText, Values(), true); }
}

static class TradeTxTest
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int count, failed;
    static void Check(string name, bool ok) { count++; if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static readonly Type database = typeof(Player).Assembly.GetType("Albetros.Game.Database", true);
    static readonly Type side = database.GetNestedType("TradeSide", All);
    const uint A = 1000201, B = 1000202, Sword = 3000001, Gem = 3000002;

    static TradeDb Fresh(uint aMoney = 5000, uint aCp = 100, uint bMoney = 2000, uint bCp = 0, int bExtra = 0)
    {
        var db = new TradeDb();
        db.Chars[A] = new uint[] { aMoney, aCp }; db.Chars[B] = new uint[] { bMoney, bCp };
        db.Items[Sword] = new uint[] { A, 0, 1, 0, 0, 0 }; db.Items[Gem] = new uint[] { B, 0, 5, 0, 0, 0 };
        for (uint i = 0; i < bExtra; i++) db.Items[3100000 + i] = new uint[] { B, 0, 1, 0, 0, 0 };
        return db;
    }
    // Every player with Silver and CPs and every item UID with owner, place, amount and flags, in one line.
    static string State(Dictionary<uint, uint[]> chars, Dictionary<uint, uint[]> items)
    {
        return string.Join(";", chars.OrderBy(c => c.Key).Select(c => c.Key + ":" + c.Value[0] + "/" + c.Value[1])) + "|" +
            string.Join(";", items.OrderBy(i => i.Key).Select(i => i.Key + ":" + string.Join(",", i.Value)));
    }
    static string State(TradeDb db) { return State(db.Chars, db.Items); }
    // What a committed trade must leave: the given items with their new owner and the new balances, all else as it was.
    static string After(TradeDb db, uint am, uint ac, uint bm, uint bc, uint[] toB, uint[] toA)
    {
        var chars = db.Chars.ToDictionary(k => k.Key, k => (uint[])k.Value.Clone());
        var items = db.Items.ToDictionary(k => k.Key, k => (uint[])k.Value.Clone());
        chars[A] = new uint[] { am, ac }; chars[B] = new uint[] { bm, bc };
        foreach (var u in toB) items[u][0] = B;
        foreach (var u in toA) items[u][0] = A;
        return State(chars, items);
    }
    static object Side(TradeDb db, uint uid, uint giveMoney, uint giveCp, params uint[] give)
    {
        var bag = db.Items.Where(x => x.Value[0] == uid && x.Value[1] == 0).ToDictionary(x => x.Key, x => (ushort)x.Value[2]);
        return Activator.CreateInstance(side, All, null, new object[] { uid, db.Chars[uid][0], db.Chars[uid][1], giveMoney, giveCp, bag, give }, null);
    }
    static string Settle(TradeDb db, object a, object b, Func<bool> owns = null)
    {
        return database.GetMethod("ExecuteTradeSettlement", All).Invoke(null, new object[] { db, a, b, owns ?? (() => true) }).ToString();
    }
    static bool Balances(object a, object b) { var args = new object[] { a, b, 0u, 0u, 0u, 0u }; return (bool)database.GetMethod("TryTradeBalances", All).Invoke(null, args); }
    static bool ItemsValid(object a, object b) { return (bool)database.GetMethod("ValidTradeItems", All).Invoke(null, new[] { a, b }); }

    static int Main()
    {
        var db = Fresh(); string before = State(db);
        var altered = Fresh(); altered.Items[Gem][2]++;
        Check("a changed amount must fail the full-state comparison", State(altered) != before);
        var gone = Fresh(); gone.Items.Remove(Gem); var poorer = Fresh(); poorer.Chars[A][1] = 0;
        Check("negative control: the state check sees a missing item UID and a CP balance of 0 instead of 100", State(gone) != before && State(poorer) != before);

        string expected = After(db, 2000, 0, 5000, 100, new[] { Sword }, new[] { Gem });
        var r = Settle(db, Side(db, A, 5000, 100, Sword), Side(db, B, 2000, 0, Gem));
        Check("an exact trade of all Silver, all CPs and one item each commits once and leaves exactly the expected UIDs, owners, amounts and balances (" + r + ")",
            r == "Committed" && db.Commits == 1 && State(db) == expected);

        db = Fresh(); before = State(db);
        Check("more Silver or CPs than a player has is refused before any write and the state is exactly as before",
            Settle(db, Side(db, A, 5001, 0), Side(db, B, 0, 0)) == "Rejected" && Settle(db, Side(db, A, 0, 101), Side(db, B, 0, 0)) == "Rejected" &&
            !Balances(Side(db, A, 5001, 0), Side(db, B, 0, 0)) && db.Commits == 0 && State(db) == before);
        uint cap = 0;
        foreach (var ty in typeof(Albetros.Core.Enum.GuildRank).Assembly.GetTypes()) { var f = ty.GetField("MAX_USERMONEY", All); if (f != null) { cap = Math.Min(Convert.ToUInt32(f.GetValue(null)), (uint)int.MaxValue); break; } }
        db = Fresh(10, 0, cap - 5, 0);
        Check("a trade that would carry a balance past the silver cap is refused", !Balances(Side(db, A, 10, 0), Side(db, B, 0, 0)) && Balances(Side(db, A, 5, 0), Side(db, B, 0, 0)));
        db = Fresh(bExtra: 39); before = State(db);
        Check("a full bag on the receiving side refuses an item that would not fit and nothing changes", !ItemsValid(Side(db, A, 0, 0, Sword), Side(db, B, 0, 0)) &&
            ItemsValid(Side(db, A, 0, 0, Sword), Side(db, B, 0, 0, Gem)) && Settle(db, Side(db, A, 0, 0, Sword), Side(db, B, 0, 0)) == "Rejected" && State(db) == before);
        Check("a full first bag rejects an incoming item unless it gives one up",
            !ItemsValid(Side(db, B, 0, 0), Side(db, A, 0, 0, Sword)) &&
            ItemsValid(Side(db, B, 0, 0, Gem), Side(db, A, 0, 0, Sword)) &&
            Settle(db, Side(db, B, 0, 0), Side(db, A, 0, 0, Sword)) == "Rejected" && State(db) == before);
        db = Fresh(); before = State(db);
        Check("both sides offering the same UID are refused",
            !ItemsValid(Side(db, A, 0, 0, Sword), Side(db, B, 0, 0, Sword)) &&
            Settle(db, Side(db, A, 0, 0, Sword), Side(db, B, 0, 0, Sword)) == "Rejected" && State(db) == before);
        Check("the same item twice, an item that is not in the bag or the same player on both sides is refused and nothing changes",
            !ItemsValid(Side(db, A, 0, 0, Sword, Sword), Side(db, B, 0, 0)) && !ItemsValid(Side(db, A, 0, 0, Gem), Side(db, B, 0, 0)) &&
            Settle(db, Side(db, A, 0, 0, Sword), Side(db, A, 0, 0)) == "Rejected" && State(db) == before);

        db = Fresh(); var a1 = Side(db, A, 1000, 0); var b1 = Side(db, B, 0, 0, Gem);
        db.Chars[A][0] = 4000; before = State(db); // spent after the accept
        Check("a balance that changed after the accept is refused, rolled back and the state is exactly as before", Settle(db, a1, b1) == "Rejected" && db.Rollbacks == 1 && State(db) == before);
        db = Fresh(); a1 = Side(db, A, 0, 0, Sword); b1 = Side(db, B, 0, 0);
        db.Items[Sword][4] = 1; before = State(db);
        Check("an item locked after the accept is refused and the state is exactly as before", Settle(db, a1, b1) == "Rejected" && State(db) == before);
        db = Fresh(); a1 = Side(db, A, 0, 0); b1 = Side(db, B, 0, 0, Gem);
        db.Items[3200000] = new uint[] { A, 0, 1, 0, 0, 0 }; before = State(db);
        Check("a bag that changed after the accept is refused and the state is exactly as before", Settle(db, a1, b1) == "Rejected" && State(db) == before);
        db = Fresh(); before = State(db);
        Check("a trade with no offers moves no item, Silver or CP", Settle(db, Side(db, A, 0, 0), Side(db, B, 0, 0)) == "Committed" && State(db) == before);

        db = Fresh(); before = State(db); a1 = Side(db, A, 1000, 50, Sword); b1 = Side(db, B, 500, 0, Gem);
        expected = After(db, 4500, 50, 2500, 50, new[] { Sword }, new[] { Gem });
        var once = Settle(db, a1, b1); var twice = Settle(db, a1, b1);
        Check("a repeated confirmation of the same accept settles once (" + once + ", " + twice + ")", once == "Committed" && twice == "Rejected" && db.Commits == 1 && State(db) == expected);
        db = Fresh(); before = State(db); a1 = Side(db, A, 1000, 0, Sword); b1 = Side(db, B, 0, 0, Gem);
        expected = After(db, 4000, 100, 3000, 0, new[] { Sword }, new[] { Gem });
        var results = new string[2];
        var t1 = new System.Threading.Thread(() => results[0] = Settle(db, a1, b1)); var t2 = new System.Threading.Thread(() => results[1] = Settle(db, a1, b1));
        t1.Start(); t2.Start(); t1.Join(); t2.Join();
        Check("two settlements of one accept at the same moment commit once (" + results[0] + ", " + results[1] + ")",
            results.Count(x => x == "Committed") == 1 && results.Count(x => x == "Rejected") == 1 && db.Commits == 1 && State(db) == expected);

        db = Fresh(); before = State(db); int calls = 0;
        Check("a session that ends before the commit rolls everything back", Settle(db, Side(db, A, 1000, 0, Sword), Side(db, B, 0, 0), () => ++calls < 3) == "Rejected" && db.Writes == 3 && db.Rollbacks == 1 && State(db) == before);
        db = Fresh(); before = State(db);
        Check("a session that is gone before the start writes nothing", Settle(db, Side(db, A, 1000, 0), Side(db, B, 0, 0), () => false) == "Rejected" && db.Writes == 0 && db.Rollbacks == 0 && State(db) == before);
        db = Fresh(); before = State(db); db.FailWrite = 2;
        Check("a write that fails half way rolls back the first write and the state is exactly as before", Settle(db, Side(db, A, 1000, 0, Sword), Side(db, B, 0, 0, Gem)) == "Rejected" && db.Writes == 2 && db.Rollbacks == 1 && State(db) == before);
        db = Fresh(); before = State(db); db.FailCommit = true;
        Check("a commit that may not have happened is reported as uncertain, never as done", Settle(db, Side(db, A, 1000, 0), Side(db, B, 0, 0)) == "Indeterminate" && State(db) == before);
        db = Fresh(); before = State(db); db.FailWrite = 1; db.FailRollback = true;
        Check("a failed write whose rollback fails too is reported as uncertain", Settle(db, Side(db, A, 1000, 0, Sword), Side(db, B, 0, 0)) == "Indeterminate" && State(db) == before);

        db = Fresh(); before = State(db); a1 = Side(db, A, 1000, 0, Sword); b1 = Side(db, B, 0, 0, Gem); db.FailAfterCommit = true;
        expected = After(db, 4000, 100, 3000, 0, new[] { Sword }, new[] { Gem });
        var lost = Settle(db, a1, b1); db.FailAfterCommit = false;
        Check("a commit whose acknowledgement is lost is uncertain, and a reload finds it applied exactly once (" + lost + ")", lost == "Indeterminate" && State(db) == expected);
        var replay = Settle(db, a1, b1);
        Check("replaying that accept after the reload is refused and applies nothing more", replay == "Rejected" && State(db) == expected);
        var expectedReload = After(db, 4000, 100, 3000, 0, new[] { Gem }, new[] { Sword });
        var reloaded = Settle(db, Side(db, A, 0, 0, Gem), Side(db, B, 0, 0, Sword));
        Check("a new accept taken from the reloaded state settles normally", reloaded == "Committed" && State(db) == expectedReload && db.Commits == 2);

        Console.WriteLine(count - failed + "/" + count + (failed == 0 ? " PASS" : " FAIL"));
        return failed == 0 ? 0 : 1;
    }
}
