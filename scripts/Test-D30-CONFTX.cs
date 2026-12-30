// D30-CONFTX (T25) regression, compiled like scripts\phase6\AlbetrosAuthResponseLayoutTest.cs and built and run by
// scripts\Test-D30-CONFTX.ps1. Calls the real Confiscator rules and Database.SettleDetention of the built Game server
// on one confiscated item UID, with isolated tables (DetainedItem and Items in memory, read from the SQL the server
// writes); no account, client, database or clock change.
// Covered: who may redeem and who may claim, the seven days to the second, a full bag, too few CPs, a missing or bound
// item; one settlement per entry: redeem moves the item to the loser once and leaves an entry of CPs for the hunter,
// the hunter takes those CPs once, the hunter takes an expired item once; a second redeem or claim, another player, a
// changed bag, a stale entry (other price or time) and an item row that moved meanwhile are refused and change nothing.
// The PowerShell runner adds source checks for the debit and award of UseConfiscator and its locks.
// Not covered: the transaction of TryNativePayment against a real database, reconnect in the middle of a payment and
// the 5987 window [UNVERIFIED]. The existing action 34 decision is not touched.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Reflection;
using Albetros.Game;

sealed class Tables
{
    // DetainedItem: ID, ItemUID (0 = NULL), LoserUID, HunterUID, Price, DetainedAt. Items: UID -> owner, position.
    public List<uint[]> Detained = new List<uint[]>();
    public Dictionary<uint, uint[]> Items = new Dictionary<uint, uint[]>();
    public int BagCount;
    public List<string> Writes = new List<string>();
    internal object Run(string sql, uint[] w)
    {
        if (sql.StartsWith("SELECT COUNT(*) FROM Items")) return (long)BagCount;
        if (sql.StartsWith("UPDATE DetainedItem SET ItemUID=NULL") || sql.StartsWith("DELETE FROM DetainedItem"))
        {
            bool thing = !sql.Contains("ItemUID IS NULL");
            var row = Detained.FirstOrDefault(r => r[0] == w[0] && r[2] == w[1] && r[3] == w[2] && r[4] == w[3] && r[5] == w[4] && (thing ? r[1] == w[5] : r[1] == 0));
            if (row == null) return 0;
            if (sql.StartsWith("UPDATE")) row[1] = 0; else Detained.Remove(row);
            Writes.Add(sql.StartsWith("UPDATE") ? "redeem-row" : "delete-row");
            return 1;
        }
        if (sql.StartsWith("UPDATE Items SET Owner="))
        {
            uint[] item;
            if (!Items.TryGetValue(w[1], out item) || item[0] != w[2] || item[1] != w[3]) return 0;
            item[0] = w[0]; item[1] = 0; Writes.Add("item-to-" + w[0]);
            return 1;
        }
        throw new InvalidOperationException("unexpected SQL " + sql);
    }
}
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
sealed class TableCommand : DbCommand
{
    readonly Tables tables; readonly TableParameters parameters = new TableParameters();
    public TableCommand(Tables t) { tables = t; }
    uint[] Values()
    {
        var names = System.Text.RegularExpressions.Regex.Matches(CommandText, "@w[0-9]+").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value);
        return names.Select(n => Convert.ToUInt32(parameters.Cast<DbParameter>().First(p => p.ParameterName == n).Value)).ToArray();
    }
    public override string CommandText { get; set; }
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; }
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    protected override DbConnection DbConnection { get; set; }
    protected override DbParameterCollection DbParameterCollection { get { return parameters; } }
    protected override DbTransaction DbTransaction { get; set; }
    public override void Cancel() { }
    public override int ExecuteNonQuery() { return Convert.ToInt32(tables.Run(CommandText, Values())); }
    public override object ExecuteScalar() { return tables.Run(CommandText, Values()); }
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() { return new TableParameter(); }
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) { throw new NotSupportedException(); }
}

static class ConfTxTest
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int count, failed;
    static void Check(string name, bool ok) { count++; if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static Type Named(string name) { foreach (var t in typeof(Player).Assembly.GetTypes()) if (t.Name == name) return t; throw new TypeLoadException(name); }
    static readonly Type detention = Named("Detention"), confiscator = Named("Confiscator");
    static readonly Type database = detention.DeclaringType;
    const uint Loser = 1000101, Hunter = 1000102, Item = 2000001, Price = 300, Position = 250;
    const uint At = 1798588800; // 30 Dec 2026 00:00 UTC
    const uint Week = 7 * 86400;

    static object Kept(uint item, uint price = Price, uint at = At)
    {
        var d = Activator.CreateInstance(detention, true);
        foreach (var f in new[] { "Id", "Item", "Loser", "Hunter", "Price", "At" })
            detention.GetField(f, All).SetValue(d, f == "Id" ? 9u : f == "Item" ? item : f == "Loser" ? Loser : f == "Hunter" ? Hunter : f == "Price" ? price : at);
        return d;
    }
    static string Why(object kept, uint user, bool redeem, bool found, bool bound, int bag, uint cps, uint now)
    {
        return (string)confiscator.GetMethod("Refusal", All).Invoke(null, new object[] { kept, user, redeem, found, bound, bag, cps, now });
    }
    static Tables Fresh(bool redeemed = false)
    {
        var t = new Tables { BagCount = 3 };
        t.Detained.Add(new uint[] { 9, redeemed ? 0 : Item, Loser, Hunter, Price, At });
        t.Items[Item] = new uint[] { redeemed ? Loser : Loser, redeemed ? 0 : Position };
        return t;
    }
    // True when the server settled; false when it refused (it throws, and nothing was written).
    static bool Settle(Tables t, object kept, bool redeem, uint user, int bag)
    {
        try
        {
            using (var c = new TableCommand(t)) database.GetMethod("SettleDetention", All).Invoke(null, new object[] { c, kept, redeem, user, bag });
            return true;
        }
        catch (TargetInvocationException error) { if (error.InnerException is InvalidOperationException) return false; throw; }
    }

    static int Main()
    {
        uint now = At + 3600;
        Check("the loser may redeem within seven days with a free place and the CPs", Why(Kept(Item), Loser, true, true, false, 39, Price, now) == null);
        Check("the hunter may not take a thing that has neither expired nor been redeemed", Why(Kept(Item), Hunter, false, true, false, 3, 0, now) != null);
        Check("another player may neither redeem nor claim", Why(Kept(Item), Hunter, true, true, false, 3, 9999, now) != null && Why(Kept(Item), Loser, false, true, false, 3, 0, now) != null);
        Check("too few CPs, a full bag and a missing item are refused", Why(Kept(Item), Loser, true, true, false, 3, Price - 1, now) != null &&
            Why(Kept(Item), Loser, true, true, false, 40, Price, now) != null && Why(Kept(Item), Loser, true, false, false, 3, Price, now) != null);
        Check("the seven days end at the second: the last second redeems, the next claims", Why(Kept(Item), Loser, true, true, false, 3, Price, At + Week - 1) == null &&
            Why(Kept(Item), Loser, true, true, false, 3, Price, At + Week) != null && Why(Kept(Item), Hunter, false, true, false, 3, 0, At + Week) == null);
        Check("a bound thing is not given to the hunter after the seven days", Why(Kept(Item), Hunter, false, true, true, 3, 0, At + Week) != null);
        Check("a redeemed entry is CPs for the hunter at once and can not be redeemed again", Why(Kept(0), Hunter, false, false, false, 3, 0, now) == null && Why(Kept(0), Loser, true, false, false, 3, 9999, now) != null);

        var t = Fresh();
        Check("redeem: the entry loses its item and the item goes to the bag of the loser, each once", Settle(t, Kept(Item), true, Loser, 3) &&
            string.Join(",", t.Writes) == "redeem-row,item-to-" + Loser && t.Items[Item][0] == Loser && t.Items[Item][1] == 0 && t.Detained.Count == 1 && t.Detained[0][1] == 0);
        int writes = t.Writes.Count;
        Check("a second redeem of the same entry is refused and writes nothing", !Settle(t, Kept(Item), true, Loser, 3) && t.Writes.Count == writes);
        Check("the hunter takes the CPs of the redeemed entry once", Settle(t, Kept(0), false, Hunter, 3) && t.Detained.Count == 0 && t.Writes.Last() == "delete-row");
        writes = t.Writes.Count;
        Check("a second claim of those CPs is refused and writes nothing", !Settle(t, Kept(0), false, Hunter, 3) && t.Writes.Count == writes);

        t = Fresh();
        Check("after seven days the hunter takes the item once: the entry goes and the item moves to the hunter", Settle(t, Kept(Item), false, Hunter, 3) &&
            t.Detained.Count == 0 && t.Items[Item][0] == Hunter && t.Items[Item][1] == 0);
        Check("the loser can not redeem what the hunter took", !Settle(t, Kept(Item), true, Loser, 3) && t.Items[Item][0] == Hunter);

        t = Fresh();
        Check("another player is refused before anything is written", !Settle(t, Kept(Item), true, Hunter, 3) && !Settle(t, Kept(Item), false, Loser, 3) && t.Writes.Count == 0);
        Check("a bag that changed since it was counted, or a full one, is refused before anything is written", !Settle(t, Kept(Item), true, Loser, 2) && !Settle(t, Kept(Item), true, Loser, 40) && t.Writes.Count == 0);
        Check("a stale entry (other price or time) is refused and writes nothing", !Settle(t, Kept(Item, Price + 1), true, Loser, 3) && !Settle(t, Kept(Item, Price, At + 1), true, Loser, 3) && t.Writes.Count == 0);
        t.Items[Item][1] = 0;
        bool moved = Settle(t, Kept(Item), true, Loser, 3);
        Check("an item row that moved meanwhile is refused after the entry write, so the transaction around it rolls both back", !moved && t.Writes.Count == 1 && t.Writes[0] == "redeem-row");

        Console.WriteLine(count - failed + "/" + count + (failed == 0 ? " PASS" : " FAIL"));
        return failed == 0 ? 0 : 1;
    }
}
