// D30-EQUIP (T37, T33, T66, T125) regression, built and run by scripts\Test-D30-EQUIP.ps1 against the built Game server.
// Runs the real rules, plan and publication of Equipment.MoveNativeEquipment (its three compiled closures, called by
// reflection) with the real Database.ExecuteItemPositionTransaction on an isolated Items table in memory, read from the
// SQL that the server writes. No account, client or database.
// Covered: one-handers changing places in both directions with a full bag, by slot 4 and by slot 5, for every pair of
// types; promoted and unpromoted Trojan; two-hander with shield in both orders, with and without skill 10311; bow with a
// shield; two knives to a bow and back; bag limits; class and proficiency refusals; a failed write at every row, a commit
// that failed, one that may have happened and a failed rollback; a stale row; a repeated request; battle power in both
// orders and after everything came off; a relog from the saved rows.
// After every case each UID is in exactly one place, and that place is the same in memory and in the table.
// Not covered: the packets to the client, real InnoDB tables and the 5987 client itself [UNVERIFIED].
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using Albetros.Core.Enum;
using Albetros.Core.Util;
using Albetros.Game;

sealed class GearDb : IDbConnection
{
    public const uint Owner = 10000043;
    public Dictionary<uint, ushort[]> Rows = new Dictionary<uint, ushort[]>(); // uid -> position, durability
    internal Dictionary<uint, ushort[]> Work;
    public int FailWrite, Writes, Commits; public bool FailCommit, FailAfterCommit, FailRollback;
    ConnectionState state;
    internal object Run(string sql, Dictionary<string, object> p, bool reader)
    {
        if (sql.StartsWith("SELECT COUNT(*) FROM information_schema.TABLES")) return 2L;
        if (Work == null) throw new InvalidOperationException("no transaction");
        if (Convert.ToUInt32(p["@owner"]) != Owner) throw new InvalidOperationException("wrong owner");
        if (sql.StartsWith("SELECT UID FROM Characters")) return Owner;
        if (sql.StartsWith("SELECT UID,Position FROM Items"))
        {
            var t = new DataTable(); t.Columns.Add("UID", typeof(uint)); t.Columns.Add("Position", typeof(ushort));
            foreach (var r in Work.OrderBy(x => x.Key)) t.Rows.Add(r.Key, r.Value[0]);
            return t.CreateDataReader();
        }
        ushort[] row; Work.TryGetValue(Convert.ToUInt32(p["@uid"]), out row);
        if (sql.StartsWith("UPDATE Items SET Position=@to WHERE Owner=@owner AND UID=@uid AND Position=@from AND Dura=@dura"))
        {
            if (++Writes == FailWrite) throw new InvalidOperationException("injected write failure");
            if (row == null || row[0] != Convert.ToUInt16(p["@from"]) || row[1] != Convert.ToUInt16(p["@dura"])) return 0;
            row[0] = Convert.ToUInt16(p["@to"]); return 1;
        }
        if (sql.StartsWith("SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid AND Position=@to AND Dura=@dura"))
            return row != null && row[0] == Convert.ToUInt16(p["@to"]) && row[1] == Convert.ToUInt16(p["@dura"]) ? 1L : 0L;
        throw new InvalidOperationException("unexpected SQL " + sql);
    }
    internal void End(bool commit)
    {
        try
        {
            if (!commit) { if (FailRollback) throw new InvalidOperationException("injected rollback failure"); return; }
            if (FailCommit) throw new InvalidOperationException("injected commit failure");
            Rows = Work; Commits++;
            if (FailAfterCommit) throw new InvalidOperationException("injected lost acknowledgement");
        }
        finally { Work = null; }
    }
    public IDbTransaction BeginTransaction(IsolationLevel il) { Work = Rows.ToDictionary(k => k.Key, k => (ushort[])k.Value.Clone()); return new GearTx(this); }
    public IDbTransaction BeginTransaction() { return BeginTransaction(IsolationLevel.Serializable); }
    public void ChangeDatabase(string databaseName) { }
    public void Close() { state = ConnectionState.Closed; }
    public IDbCommand CreateCommand() { return new GearCommand(this); }
    public void Open() { state = ConnectionState.Open; }
    public string ConnectionString { get; set; }
    public int ConnectionTimeout { get { return 5; } }
    public string Database { get { return "isolated"; } }
    public ConnectionState State { get { return state; } }
    public void Dispose() { state = ConnectionState.Closed; }
}
sealed class GearTx : IDbTransaction
{
    readonly GearDb db; bool ended;
    public GearTx(GearDb d) { db = d; }
    public void Commit() { ended = true; db.End(true); }
    public void Rollback() { if (ended && db.Work == null && !db.FailRollback) return; ended = true; db.End(false); }
    public IDbConnection Connection { get { return db; } }
    public IsolationLevel IsolationLevel { get { return IsolationLevel.Serializable; } }
    public void Dispose() { db.Work = null; }
}
sealed class GearParameter : IDbDataParameter
{
    public DbType DbType { get; set; }
    public ParameterDirection Direction { get; set; }
    public bool IsNullable { get { return false; } }
    public string ParameterName { get; set; }
    public string SourceColumn { get; set; }
    public DataRowVersion SourceVersion { get; set; }
    public object Value { get; set; }
    public byte Precision { get; set; }
    public byte Scale { get; set; }
    public int Size { get; set; }
}
sealed class GearParameters : ArrayList, IDataParameterCollection
{
    public bool Contains(string name) { return IndexOf(name) >= 0; }
    public int IndexOf(string name) { for (int i = 0; i < Count; i++) if (((GearParameter)this[i]).ParameterName == name) return i; return -1; }
    public void RemoveAt(string name) { RemoveAt(IndexOf(name)); }
    public object this[string name] { get { return this[IndexOf(name)]; } set { this[IndexOf(name)] = value; } }
}
sealed class GearCommand : IDbCommand
{
    readonly GearDb db; readonly GearParameters parameters = new GearParameters();
    public GearCommand(GearDb d) { db = d; }
    Dictionary<string, object> Values() { return parameters.Cast<GearParameter>().ToDictionary(p => p.ParameterName, p => p.Value); }
    public void Cancel() { }
    public string CommandText { get; set; }
    public int CommandTimeout { get; set; }
    public CommandType CommandType { get; set; }
    public IDbConnection Connection { get; set; }
    public IDbDataParameter CreateParameter() { return new GearParameter(); }
    public int ExecuteNonQuery() { return Convert.ToInt32(db.Run(CommandText, Values(), false)); }
    public IDataReader ExecuteReader() { return (IDataReader)db.Run(CommandText, Values(), true); }
    public IDataReader ExecuteReader(CommandBehavior behavior) { return ExecuteReader(); }
    public object ExecuteScalar() { return db.Run(CommandText, Values(), false); }
    public IDataParameterCollection Parameters { get { return parameters; } }
    public void Prepare() { }
    public IDbTransaction Transaction { get; set; }
    public UpdateRowSource UpdatedRowSource { get; set; }
    public void Dispose() { }
}

static class EquipTest
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const uint Blade = 410439, Sword = 420439, Spear = 560439, Halberd = 580439, Shield = 900309, Bow = 500429, Knife = 613429, Arrow = 1050002, Katana = 601439;
    static readonly uint[] OneHanders = { 410439, 420439, 430439, 440439, 450439, 460439, 480439, 481439, 490439 };
    static readonly Type gearType = typeof(Structures.Equipment), dbType = typeof(Database);
    static readonly Type outerType = gearType.GetNestedTypes(All).Single(t => t.GetField("repair", All) != null && t.GetMethods(All).Any(m => m.Name.StartsWith("<MoveNativeEquipment>")));
    static readonly Type innerType = gearType.GetNestedTypes(All).Single(t => t.GetField("storage", All) != null && t.GetMethods(All).Any(m => m.Name.StartsWith("<MoveNativeEquipment>")));
    static readonly MethodInfo rules = outerType.GetMethods(All).Single(m => m.Name.StartsWith("<MoveNativeEquipment>"));
    static readonly MethodInfo planner = innerType.GetMethods(All).Single(m => m.Name.StartsWith("<MoveNativeEquipment>") && m.ReturnType != typeof(void));
    static readonly MethodInfo publisher = innerType.GetMethods(All).Single(m => m.Name.StartsWith("<MoveNativeEquipment>") && m.ReturnType == typeof(void));
    static readonly MethodInfo execute = dbType.GetMethod("ExecuteItemPositionTransaction", All);
    static readonly ReaderWriterLockSlim gate = (ReaderWriterLockSlim)typeof(Kernel).GetField("worldGate", All).GetValue(null);
    static int count, failed;

    static void Check(string name, bool ok) { count++; if (!ok) failed++; Console.WriteLine((ok ? "PASS" : "FAIL") + " D30-EQUIP " + name); }
    static object Conv(object v, Type t) { return v == null || t.IsInstanceOfType(v) ? v : t.IsEnum ? Enum.ToObject(t, v) : Convert.ChangeType(v, t); }
    static void Set(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            const BindingFlags Own = All | BindingFlags.DeclaredOnly;
            string low = char.ToLower(name[0]) + name.Substring(1);
            var f = t.GetField(name, Own) ?? t.GetField("_" + low, Own) ?? t.GetField(low, Own) ?? t.GetField("<" + name + ">k__BackingField", Own);
            if (f != null) { f.SetValue(o, Conv(value, f.FieldType)); return; }
            var p = t.GetProperty(name, Own);
            if (p != null && p.GetSetMethod(true) != null) { p.SetValue(o, Conv(value, p.PropertyType), null); return; }
        }
        throw new MissingMemberException(o.GetType().Name + "." + name);
    }
    static object Raw(Type t) { return FormatterServices.GetUninitializedObject(t); }

    // One synthetic character: the bag and the hands in memory, and the same rows in the isolated table.
    sealed class Hero
    {
        public Player P; public Structures.Equipment E; public GearDb Db = new GearDb(); public uint Next = 5000; public string Why; public string Result;
        public Hero(byte job, byte level, params ushort[] skills)
        {
            P = (Player)Raw(typeof(Player));
            Set(P, "persistenceGate", new object());
            var cipher = typeof(Player).GetField("nativeCryptographer", All); cipher.SetValue(P, Raw(cipher.FieldType));
            Set(P, "UID", GearDb.Owner); Set(P, "Name", "Equip"); Set(P, "Profession", job); Set(P, "Level", level); Set(P, "Map", new Map(1002, 1002));
            P.Inventory = new ThreadSafeDictionary<uint, Structures.ItemInfo>(40);
            P.Profs = new Dictionary<ushort, Structures.ProficiencySpellStructure>(); P.Skills = new Dictionary<ushort, Structures.ProficiencySpellStructure>();
            foreach (var s in skills) P.Skills.Add(s, new Structures.ProficiencySpellStructure());
            E = (Structures.Equipment)Raw(gearType); Set(E, "Owner", P); P.Equipment = E;
        }
        public Structures.ItemInfo Thing(uint id, ushort place, byte plus = 0, byte profession = 0, byte needProf = 0)
        {
            var item = (Structures.ItemInfo)Raw(typeof(Structures.ItemInfo));
            item.UniqueID = ++Next; item.StaticID = id; item.CurrentDura = 1000; item.Location = place; item.Plus = plus;
            var data = Activator.CreateInstance(typeof(Structures.ItemInfo).GetField("ItemtypeData").FieldType.GetGenericArguments()[0]);
            var rf = data.GetType().GetField("Requirements", All); object need = rf != null ? rf.GetValue(data) : data.GetType().GetProperty("Requirements").GetValue(data, null);
            Set(need, "Profession", profession); Set(need, "Level", (byte)80); Set(need, "WeaponSkill", needProf);
            if (rf != null) rf.SetValue(data, need); else data.GetType().GetProperty("Requirements").SetValue(data, need, null);
            typeof(Structures.ItemInfo).GetField("ItemtypeData").SetValue(item, data);
            if (place == 0) P.Inventory.Add(item.UniqueID, item); else gearType.GetMethod("SetSlot", All).Invoke(E, new object[] { item, (ItemLocation)place });
            Db.Rows[item.UniqueID] = new ushort[] { place, item.CurrentDura };
            return item;
        }
        public Hero Fill(int bag) { while (P.Inventory.Count < bag) Thing(720027, 0); return this; }
        public uint In(ushort slot) { var i = E.GetItemBySlot((ItemLocation)slot); return i == null ? 0 : i.UniqueID; }
        public int Bag { get { return P.Inventory.Count; } }
        public string State() { return string.Join(",", Db.Rows.OrderBy(r => r.Key).Select(r => r.Key + ":" + r.Value[0])); }
        // Every UID of the table in one place in memory, the same place, and nothing more in memory.
        public bool Whole()
        {
            var seen = new Dictionary<uint, ushort>();
            foreach (var i in P.Inventory.Values) { if (i.Location != 0 || seen.ContainsKey(i.UniqueID)) return false; seen.Add(i.UniqueID, 0); }
            foreach (ushort s in new ushort[] { 4, 5, 24, 25 })
            {
                var i = E.GetItemBySlot((ItemLocation)s); if (i == null) continue;
                if (i.Location != s || seen.ContainsKey(i.UniqueID)) return false; seen.Add(i.UniqueID, s);
            }
            return seen.Count == Db.Rows.Count && seen.All(x => Db.Rows.ContainsKey(x.Key) && Db.Rows[x.Key][0] == x.Value);
        }
        public int Power() { typeof(Player).GetMethod("CalculateBattlePower", All).Invoke(P, null); return P.BattlePower; }
        // The steps of MoveNativeEquipment, each one the compiled code of the server. The three slot values between the
        // rules and the plan are copied from its source; the runner checks that those lines did not change.
        public bool Move(Structures.ItemInfo item, ushort slot, bool equip = true)
        {
            object outer = Raw(outerType);
            foreach (var f in outerType.GetFields(All)) if (f.FieldType == gearType) f.SetValue(outer, E);
            outerType.GetField("item", All).SetValue(outer, item); outerType.GetField("loc", All).SetValue(outer, (ItemLocation)slot);
            outerType.GetField("equip", All).SetValue(outer, equip); outerType.GetField("update", All).SetValue(outer, false);
            var refusal = gearType.GetField("MoveRefusal", All); refusal.SetValue(E, null); Why = null; Result = "Rejected";
            gate.EnterWriteLock();
            try
            {
                rules.Invoke(outer, null); // Not logged in yet: ends before any table is touched.
                Why = (string)refusal.GetValue(E); if (Why != null) return false;
                var loc = (ItemLocation)outerType.GetField("loc", All).GetValue(outer);
                object inner = Raw(innerType);
                foreach (var f in innerType.GetFields(All)) if (f.FieldType == outerType) f.SetValue(inner, outer);
                innerType.GetField("rightHand", All).SetValue(inner, loc == ItemLocation.WeaponR || loc == ItemLocation.ALTWeaponR);
                innerType.GetField("leftHand", All).SetValue(inner, loc == ItemLocation.WeaponL || loc == ItemLocation.ALTWeaponL);
                innerType.GetField("leftSlot", All).SetValue(inner, (ItemLocation)((ushort)loc + 1));
                object plan = planner.Invoke(inner, null);
                Why = (string)refusal.GetValue(E); if (plan == null) return false;
                Db.Writes = 0;
                Result = execute.Invoke(null, new object[] { Db, GearDb.Owner, plan, (Func<bool>)(() => true), null, null }).ToString();
                if (Result != "Committed") return false;
                publisher.Invoke(inner, null);
                return true;
            }
            finally { gate.ExitWriteLock(); }
        }
        // A new login: hands and bag from the saved rows, then the server's own check of both hands.
        public Hero Relog(params ushort[] skills)
        {
            var all = P.Inventory.Values.Concat(new ushort[] { 4, 5 }.Select(s => E.GetItemBySlot((ItemLocation)s)).Where(i => i != null)).ToDictionary(i => i.UniqueID);
            var h = new Hero(P.Profession, (byte)140, skills) { Db = Db };
            foreach (var r in Db.Rows)
            {
                var i = all[r.Key]; i.Location = r.Value[0];
                if (i.Location == 0) h.P.Inventory.Add(i.UniqueID, i); else gearType.GetMethod("SetSlot", All).Invoke(h.E, new object[] { i, (ItemLocation)i.Location });
            }
            return h;
        }
        public bool HandsStay() { return (bool)gearType.GetMethod("SeparateNativeHands", All).Invoke(E, new object[] { false }); }
    }

    static void Swaps()
    {
        foreach (ushort slot in new ushort[] { 4, 5 })
        {
            var h = new Hero(25, 140); var a = h.Thing(Blade, 4, 12); var b = h.Thing(Sword, 0, 9); h.Fill(40);
            int first = h.Power();
            bool there = h.Move(b, slot) && h.In(4) == b.UniqueID && a.Location == 0 && h.Bag == 40 && h.Whole();
            bool back = h.Move(a, slot) && h.In(4) == a.UniqueID && b.Location == 0 && h.Bag == 40 && h.Whole() && h.Power() == first;
            Check("T37 Warrior: Use with slot " + slot + " changes blade and sword both ways with a full bag", there && back && h.In(5) == 0);
        }
        int pairs = 0; bool good = true;
        foreach (uint x in OneHanders) foreach (uint y in OneHanders)
        {
            var h = new Hero(25, 140); var a = h.Thing(x, 4); var s = h.Thing(Shield, 5, 0, 20); var b = h.Thing(y, 0); h.Fill(40);
            pairs++; good &= h.Move(b, 4) && h.In(4) == b.UniqueID && h.In(5) == s.UniqueID && a.Location == 0 && h.Bag == 40 && h.Whole();
        }
        Check("T37 all " + pairs + " pairs of one-handers change in the right hand, the shield stays, full bag", good);
        var t = new Hero(15, 140); var r = t.Thing(Blade, 4); var l = t.Thing(Sword, 0); var n = t.Thing(480439, 0); t.Fill(40);
        Check("T37 promoted Trojan: slot 5 fills the empty left hand", t.Move(l, 5) && t.In(4) == r.UniqueID && t.In(5) == l.UniqueID && t.Bag == 39 && t.Whole());
        Check("T37 promoted Trojan: slot 4 changes only the right one", t.Move(n, 4) && t.In(4) == n.UniqueID && t.In(5) == l.UniqueID && r.Location == 0 && t.Bag == 39 && t.Whole());
        var u = new Hero(11, 40); r = u.Thing(Blade, 4); l = u.Thing(Sword, 0); u.Fill(40);
        Check("T37 Trojan before the second promotion: slot 5 changes the right one", u.Move(l, 5) && u.In(4) == l.UniqueID && u.In(5) == 0 && u.Bag == 40 && u.Whole());
    }

    static void ShieldAndTwoHander()
    {
        var one = new Hero(25, 140, 10311); var sp = one.Thing(Spear, 4, 12); var sh = one.Thing(Shield, 0, 12, 20);
        int spear = one.Power();
        bool a = one.Move(sh, 5) && one.In(4) == sp.UniqueID && one.In(5) == sh.UniqueID && one.Whole(); int both = one.Power();
        var two = new Hero(25, 140, 10311); var bl = two.Thing(Blade, 4); var sh2 = two.Thing(Shield, 5, 12, 20); var sp2 = two.Thing(Spear, 0, 12); two.Fill(40);
        bool b = two.Move(sp2, 4) && two.In(4) == sp2.UniqueID && two.In(5) == sh2.UniqueID && bl.Location == 0 && two.Bag == 40 && two.Whole();
        Check("T33 with 10311 the spear and the shield stay together in both orders", a && b);
        Check("T33 battle power is the same in both orders, counts each item once and goes back (" + spear + "/" + both + ")", both == two.Power() && both == spear + 12 + 4 && one.Move(sh, 5, false) && one.Power() == spear && one.Whole());
        Check("T33 the pair is still worn after a relog with 10311", two.Relog(10311).HandsStay() && two.Db.Commits == 1);
        Check("T33 a one-hander takes the place of the spear, the shield stays", two.Move(bl, 4) && two.In(4) == bl.UniqueID && two.In(5) == sh2.UniqueID && two.Whole());

        var no = new Hero(25, 140); no.Thing(Spear, 4); var s = no.Thing(Shield, 0, 0, 20); string before = no.State();
        Check("T33 without 10311 the shield beside the spear is refused with the client's sentence", !no.Move(s, 5) && no.Why == "You can`t equip a shield while you`ve equipped a two-handed weapon." && no.State() == before && no.Whole());
        foreach (int bag in new[] { 39, 40 })
        {
            var h = new Hero(25, 140); var x = h.Thing(Blade, 4); var y = h.Thing(Shield, 5, 0, 20); var z = h.Thing(Spear, 0); h.Fill(bag); before = h.State();
            bool moved = h.Move(z, 4);
            if (bag == 39) Check("T66 without 10311 the spear takes blade and shield off in one save, 39 in the bag", moved && h.In(4) == z.UniqueID && h.In(5) == 0 && x.Location == 0 && y.Location == 0 && h.Bag == 40 && h.Db.Commits == 1 && h.Whole());
            else Check("T66 with 40 in the bag nothing moves and the reason is told", !moved && h.Why == "Your bag is full. Make room for the weapon in your left hand first." && h.State() == before && h.Whole());
        }
        var bow = new Hero(45, 140, 10311); var w = bow.Thing(Bow, 0); bow.Thing(Blade, 4); var sb = bow.Thing(Shield, 5);
        Check("T33 a bow never keeps a shield, even with 10311", bow.Move(w, 4) && bow.In(5) == 0 && sb.Location == 0 && bow.Whole() && !bow.Move(sb, 5) && bow.Why == "A Shield and Bow can`t be equipped at the same time." && bow.Whole());
    }

    static void Knives()
    {
        foreach (int bag in new[] { 1, 39, 40 })
        {
            var h = new Hero(45, 140); var r = h.Thing(Knife, 4); var l = h.Thing(Knife, 5); var b = h.Thing(Bow, 0, 0, 40); h.Fill(bag); string before = h.State();
            bool moved = h.Move(b, 4);
            if (bag < 40) Check("T125 two knives to a bow in one save, " + bag + " in the bag", moved && h.In(4) == b.UniqueID && h.In(5) == 0 && r.Location == 0 && l.Location == 0 && h.Bag == bag + 1 && h.Db.Commits == 1 && h.Whole());
            else Check("T125 with a full bag nothing moves and the reason is told", !moved && h.Why != null && h.State() == before && h.Whole());
        }
        var a = new Hero(45, 140); var bow = a.Thing(Bow, 4, 0, 40); var q = a.Thing(Arrow, 5); var k1 = a.Thing(Knife, 0); var k2 = a.Thing(Knife, 0);
        Check("T125 bow and arrows to two knives: the arrows come off with the bow", a.Move(k1, 4) && bow.Location == 0 && q.Location == 0 && a.In(5) == 0 && a.Whole() && a.Move(k2, 5) && a.In(4) == k1.UniqueID && a.In(5) == k2.UniqueID && a.Whole());
        Check("T125 a relog keeps both knives", a.Relog().HandsStay());
    }

    static void Refusals()
    {
        var h = new Hero(45, 140); h.Thing(Blade, 4); var s = h.Thing(Shield, 0, 0, 20); string before = h.State();
        Check("an Archer gets no Warrior shield, nothing moves", !h.Move(s, 5) && h.State() == before && h.Whole());
        h = new Hero(25, 140); h.Thing(Spear, 4); var b = h.Thing(Blade, 0); before = h.State();
        Check("a Warrior gets no blade beside the spear and is told why", !h.Move(b, 5) && h.Why == "Only Trojans, Monks and Ninjas can wield this weapon in the left hand." && h.State() == before && h.Whole());
        h = new Hero(25, 140); h.Thing(Sword, 4); b = h.Thing(Blade, 0, 0, 0, 5); h.P.Profs.Add(410, new Structures.ProficiencySpellStructure()); before = h.State();
        Check("a known proficiency that is too low refuses the swap and is told", !h.Move(b, 4) && h.Why == "This weapon requires proficiency level 5." && h.State() == before && h.Whole());
        h = new Hero(25, 140); var r = h.Thing(Spear, 4); h.Thing(Shield, 5, 0, 20); h.P.Skills.Add(10311, new Structures.ProficiencySpellStructure()); h.Fill(39); before = h.State();
        Check("taking the right hand off needs two places while the left holds something", !h.Move(r, 4, false) && h.Why == "Make room for both hand items first." && h.State() == before && h.Whole());
    }

    static void Failures()
    {
        Func<Hero> fresh = () => { var x = new Hero(45, 140); x.Thing(Knife, 4); x.Thing(Knife, 5); x.Thing(Bow, 0, 0, 40); return x; };
        Func<Hero, Structures.ItemInfo> bow = x => x.P.Inventory.Values.Single(i => i.StaticID == Bow);
        bool ok = true; Hero h; string before;
        for (int n = 1; n <= 3; n++) { h = fresh(); before = h.State(); h.Db.FailWrite = n; ok &= !h.Move(bow(h), 4) && h.Result == "Rejected" && h.State() == before && h.Whole(); h.Db.FailWrite = 0; ok &= h.Move(bow(h), 4) && h.Whole(); }
        Check("a failed write of any of the three rows changes nothing, and the next try works", ok);
        h = fresh(); before = h.State(); h.Db.FailCommit = true;
        Check("a failed commit is uncertain, saves nothing and shows nothing", !h.Move(bow(h), 4) && h.Result == "Indeterminate" && h.State() == before && h.Whole());
        h = fresh(); h.Db.FailAfterCommit = true;
        bool lost = !h.Move(bow(h), 4) && h.Result == "Indeterminate" && h.Db.Commits == 1; h.Db.FailAfterCommit = false; var again = h.Relog();
        Check("a save whose answer got lost is uncertain; the relog has every item once, bow on, knives in the bag", lost && again.Whole() && again.HandsStay() && again.E.GetItemBySlot((ItemLocation)4).StaticID == Bow && again.In(5) == 0 && again.Bag == 2);
        h = fresh(); before = h.State(); h.Db.FailWrite = 2; h.Db.FailRollback = true;
        Check("a failed rollback is uncertain and shows nothing", !h.Move(bow(h), 4) && h.Result == "Indeterminate" && h.State() == before);
        h = fresh(); var b = bow(h); h.Db.Rows[b.UniqueID][0] = 5000; before = h.State();
        Check("a bow that the table has elsewhere is not put on", !h.Move(b, 4) && h.Result == "Rejected" && h.State() == before && h.In(4) != b.UniqueID);
        h = fresh(); b = bow(h); bool first = h.Move(b, 4); before = h.State();
        Check("the same request a second time does nothing", first && !h.Move(b, 4) && h.State() == before && h.Db.Commits == 1 && h.Whole());
        h = fresh(); before = h.State(); h.Db.Rows[h.In(4)][0] = 0;
        Check("negative control: a row that differs from the hands is noticed", !h.Whole() && h.State() != before);
    }

    static int Main()
    {
        foreach (var part in new Action[] { Swaps, ShieldAndTwoHander, Knives, Refusals, Failures })
            try { part(); }
            catch (Exception error) { count++; failed++; Console.WriteLine("FAIL D30-EQUIP harness " + part.Method.Name + ": " + (error.InnerException ?? error)); }
        Console.WriteLine("D30-EQUIP " + (count - failed) + "/" + count + " PASS");
        return failed == 0 ? 0 : 1;
    }
}
