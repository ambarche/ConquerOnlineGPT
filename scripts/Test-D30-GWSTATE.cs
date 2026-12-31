// D30-GWSTATE (T9/T10, 29 Dec GW1) regression, compiled like scripts\phase6\AlbetrosAuthResponseLayoutTest.cs and
// built and run by scripts\Test-D30-GWSTATE.ps1. Calls the real GuildWar of the built Game server on raw gates, guilds and
// players. Covered: a fallen gate keeps 100 life (zf5517 5030161/5030221); only the leader of the holder repairs it, for
// 100000 guild silver (zf5517 5030130-5030157 and 5030190-5030216), all or nothing; a fund below the price pays nothing,
// and a take that cannot be saved is rolled back and repairs nothing; a paid repair stands the gate shut with the life of
// a shut gate again; a deputy, another guild or a stale dialog cannot repair; a repaired gate can fall again; a sound
// gate still opens and closes for leader and deputy; the pole bars the holder and stale membership, not a rival or a
// guildless player; skill and weapon experience from the pole only while the war runs. Before this unit a leader or
// deputy "closing" a fallen gate left it at 100 life, so it fell again at the next hit until the next round.
// The fund is saved through an isolated writer (FakeGuilds, put in Guild.Writer) that counts saves or fails on demand. Not covered: the 100000 debit against a real database,
// collision, the pole in a live fight, simultaneous final hits on a live map, the 5987 dialog text for a fallen gate (it
// is a page of this server, not a 5987 asset) and the 10000000 life that 402771 writes [UNVERIFIED]. Starts no server, client or database.
using System;
using System.Collections;
using System.Reflection;
using System.Runtime.Serialization;
using Albetros.Game;

// D30-GWSTATE correction: isolated persistence for the guild fund, put in Guild.Writer, so no database is ever opened.
static class FakeGuilds
{
    internal static bool Fail; internal static int Saves;
    internal static void Write(Albetros.Core.Database.Domain.DbGuild row)
    {
        if (Fail) throw new InvalidOperationException("injected guild save failure");
        System.Threading.Interlocked.Increment(ref Saves);
    }
}

static class GwStateTest
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int count, failed;
    static void Check(string name, bool ok) { count++; if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static FieldInfo Field(Type t, string name)
    {
        for (; t != null; t = t.BaseType) { var f = t.GetField(name, All); if (f != null) return f; }
        throw new MissingFieldException(name);
    }
    // A row of the database is a field in some classes and a property in others.
    static void Set(object row, string name, object value)
    {
        var p = row.GetType().GetProperty(name, All);
        if (p != null) p.SetValue(row, value, null); else Field(row.GetType(), name).SetValue(row, value);
    }
    static object Raw(Type t) { return FormatterServices.GetUninitializedObject(t); }
    static object Call(string method, params object[] args) { return typeof(GuildWar).GetMethod(method, All).Invoke(null, args); }

    static Type guildType = typeof(Structures.Guild);
    static IDictionary guilds;

    static Structures.Guild Guild(uint id, long fund)
    {
        var g = (Structures.Guild)Raw(guildType);
        var data = Field(guildType, "_data"); var row = Raw(data.FieldType); data.SetValue(g, row);
        Field(guildType, "_funds").SetValue(g, new object());
        Field(guildType, "_allies").SetValue(g, new uint[5]); Field(guildType, "_enemies").SetValue(g, new uint[5]);
        g.Id = id;
        Set(row, "Money", fund);
        guilds[id] = g;
        return g;
    }
    static void SetFund(Structures.Guild g, long fund) { var row = Field(guildType, "_data").GetValue(g); Set(row, "Money", fund); }
    static Player Member(uint guild, string rank)
    {
        var p = (Player)Raw(typeof(Player));
        var attrProp = typeof(Player).GetProperty("GuildAttribute", All);
        var attr = Raw(attrProp.PropertyType); var data = Field(attrProp.PropertyType, "_data"); var row = Raw(data.FieldType); data.SetValue(attr, row);
        Set(row, "GuildId", guild);
        Set(row, "Rank", Enum.Parse(typeof(Albetros.Core.Enum.GuildRank), rank));
        attrProp.GetSetMethod(true).Invoke(p, new[] { attr });
        return p;
    }
    static SOB Gate(uint uid, ushort mesh)
    {
        var g = (SOB)Raw(typeof(SOB));
        Field(typeof(SOB), "_uid").SetValue(g, uid);
        g.Mesh = mesh; g.Name = "None"; // the field initializer, which a raw object skips
        Field(typeof(SOB), "GateRevision").SetValue(g, new object());
        g.MaxHP = 5000000; g.Health = 5000000;
        return g;
    }
    // A raw map with ID 1038, as Test-D29-GW places gates: IsOpenGate reads the map of the gate.
    static SOB OnWarMap(SOB gate)
    {
        Type mapType = null;
        foreach (var t in typeof(GuildWar).Assembly.GetTypes())
            if (!t.IsInterface && !t.IsAbstract && Array.Exists(t.GetInterfaces(), i => i.Name == "IMap")) { mapType = t; break; }
        var map = Raw(mapType);
        FieldInfo id;
        try { id = Field(mapType, "<ID>k__BackingField"); } catch (MissingFieldException) { id = Field(mapType, "ID"); }
        id.SetValue(map, Convert.ChangeType(1038u, id.FieldType));
        Field(typeof(SOB), "_map").SetValue(gate, map);
        return gate;
    }
    static bool Fallen(SOB g) { return (bool)Field(typeof(SOB), "BrokenGate").GetValue(g); }
    static object Rev(SOB g) { return Field(typeof(SOB), "GateRevision").GetValue(g); }
    // The page offers the repair of a fallen gate and the toggle of a sound one; Offer answers what the page showed.
    static bool Answer(Player who, SOB gate, object revision, bool repair) { return (bool)Call("AnswerGate", who, gate, revision, repair); }
    static bool Answer(Player who, SOB gate, object revision) { return Answer(who, gate, revision, Fallen(gate)); }
    static object realWriter;
    static void UseTestRepository()
    {
        var writer = Field(typeof(Structures.Guild), "Writer");
        realWriter = writer.GetValue(null);
        writer.SetValue(null, (Action<Albetros.Core.Database.Domain.DbGuild>)FakeGuilds.Write);
    }
    static void DropTestRepository() { Field(typeof(Structures.Guild), "Writer").SetValue(null, realWriter); }
    // The page of a gate and its choices, as Player.GateOption and Player.TryNativeGate use them.
    static readonly Type offerType = typeof(GuildWar).GetNestedType("GateOffer", All);
    static object NewOffer() { return Activator.CreateInstance(offerType, true); }
    static string Page(Player who, SOB gate, object offer) { return (string)Call("Offer", who, gate, offer); }
    static string Choose(Player who, SOB gate, object offer, byte choice) { return Call("Answer", who, gate, offer, choice).ToString(); }
    static uint[] Training(uint map, uint uid, bool running)
    {
        Field(typeof(GuildWar), "Running").SetValue(null, running);
        var handler = typeof(GuildWar).Assembly.GetType("Albetros.Game.Handler", false);
        MethodInfo method = null;
        foreach (var t in typeof(GuildWar).Assembly.GetTypes()) { method = t.GetMethod("StructureExp", All); if (method != null) break; }
        var args = new object[] { map, uid, 1000u, 300u, 0u };
        uint train = (uint)method.Invoke(null, args);
        Field(typeof(GuildWar), "Running").SetValue(null, false);
        return new[] { train, (uint)args[4] };
    }

    static int Main()
    {
        try
        {
            Type manager = null;
            foreach (var t in typeof(GuildWar).Assembly.GetTypes()) if (t.Name == "GuildManager") manager = t;
            guilds = (IDictionary)Field(manager, "_guilds").GetValue(null);
            var holder = Guild(9101, 99999); var rival = Guild(9102, 500000);
            GuildWar.CurrentHolder = holder;
            Player leader = Member(9101, "GuildLeader"), deputy = Member(9101, "DeputyLeader"), plain = Member(9101, "Member"), otherLeader = Member(9102, "GuildLeader");

            var west = Gate(6701, 241);
            Call("BreakGate", west);
            Check("D30-GWSTATE a fallen gate keeps 100 life, opens and is marked fallen (" + west.Health + ", mesh " + west.Mesh + ")", west.Health == 100 && west.Mesh == 251 && Fallen(west));
            var r = Rev(west);
            Check("D30-GWSTATE a deputy of the holder cannot repair a fallen gate", !Answer(deputy, west, r) && Fallen(west) && west.Health == 100);
            Check("D30-GWSTATE the leader of another guild cannot repair it, and that guild keeps its silver", !Answer(otherLeader, west, r) && Fallen(west) && rival.Money == 500000);
            Check("D30-GWSTATE with 99999 guild silver the leader cannot repair it, and nothing is taken (" + holder.Money + ")", !Answer(leader, west, r) && Fallen(west) && west.Health == 100 && holder.Money == 99999);
            UseTestRepository();
            SetFund(holder, 100000); FakeGuilds.Fail = true;
            Check("D30-GWSTATE with exactly 100000 but a save that fails, the debit is given back and nothing is repaired (" + holder.Money + ")", !Answer(leader, west, r) && Fallen(west) && west.Health == 100 && holder.Money == 100000);
            FakeGuilds.Fail = false; FakeGuilds.Saves = 0;
            // Codex: 100000 read, 25000 spent meanwhile, then a take and a failed refund left 0 instead of 75000.
            bool spent = (bool)guildType.GetMethod("SpendFunds", All).Invoke(holder, new object[] { 25000u, false });
            Check("D30-GWSTATE after another debit of 25000 the repair is refused and the guild keeps exactly 75000 (" + holder.Money + ")", spent && !Answer(leader, west, r) && Fallen(west) && holder.Money == 75000 && FakeGuilds.Saves == 1);
            int races = 0, broken = 0;
            for (int i = 0; i < 200; i++)
            {
                SetFund(holder, 100000); var g = Gate(6701, 241); Call("BreakGate", g); var rev = Rev(g);
                bool repaired = false, other = false;
                var a = new System.Threading.Thread(() => repaired = Answer(leader, g, rev));
                var b = new System.Threading.Thread(() => other = (bool)guildType.GetMethod("SpendFunds", All).Invoke(holder, new object[] { 25000u, false }));
                a.Start(); b.Start(); a.Join(); b.Join();
                long left = holder.Money, paid = (repaired ? 100000 : 0) + (other ? 25000 : 0);
                if (left + paid != 100000 || repaired == Fallen(g) || repaired && other) broken++;
                races++;
            }
            Check("D30-GWSTATE 200 races of a repair and a debit of 25000: the fund is always what was paid out of 100000, never less", races == 200 && broken == 0);
            SetFund(holder, 100000); FakeGuilds.Saves = 0;
            Check("D30-GWSTATE the paid repair through AnswerGate debits 100000 once, saves once and stands the gate shut with 5000000 life",
                Answer(leader, west, r) && holder.Money == 0 && FakeGuilds.Saves == 1 && !Fallen(west) && west.Health == 5000000 && west.Mesh == 241 && !ReferenceEquals(Rev(west), r));
            SetFund(holder, 100000);
            Check("D30-GWSTATE a second answer to the same page repairs and pays nothing again", !Answer(leader, west, r, true) && holder.Money == 100000 && FakeGuilds.Saves == 1);
            Check("D30-GWSTATE a dialog opened before the gate changed (stale revision) repairs nothing", !Answer(leader, west, new object(), true) && holder.Money == 100000);
            Call("BreakGate", west); r = Rev(west);
            Check("D30-GWSTATE a toggle page answered at a fallen gate neither closes it nor charges", !Answer(leader, west, r, false) && Fallen(west) && holder.Money == 100000);
            Check("D30-GWSTATE a repaired gate can fall again, to 100 life", Fallen(west) && west.Health == 100 && west.Mesh == 251);

            // Codex on 60b8f64e: the choices of the page, across refresh, duplicates, a failed save and new consent.
            var offer = NewOffer(); SetFund(holder, 300000); FakeGuilds.Saves = 0;
            string page = Page(leader, west, offer);
            Check("D30-GWSTATE the leader of the holder is offered the repair by name and price at a fallen gate (" + page + ")", page == "Repair the Gate (100000 guild silver)");
            Check("D30-GWSTATE choice 2 (the free toggle) answered on the repair page pays nothing and repairs nothing", Choose(leader, west, offer, 2) == "Refused" && Fallen(west) && holder.Money == 300000);
            Check("D30-GWSTATE after that the old page is spent: choice 3 and 4 refuse until the page is shown again", Choose(leader, west, offer, 3) == "Refused" && Choose(leader, west, offer, 4) == "Refused" && holder.Money == 300000);
            Page(leader, west, offer);
            Check("D30-GWSTATE choice 4 without the price page pays nothing", Choose(leader, west, offer, 4) == "Refused" && holder.Money == 300000 && Fallen(west));
            Page(leader, west, offer);
            string ask = Choose(leader, west, offer, 3);
            Check("D30-GWSTATE choice 3 shows the price page and pays nothing yet", ask == "Confirm" && holder.Money == 300000 && Fallen(west));
            string paidRepair = Choose(leader, west, offer, 4);
            Check("D30-GWSTATE choice 4 on the price page pays 100000 once and repairs", paidRepair == "Repaired" && holder.Money == 200000 && FakeGuilds.Saves == 1 && !Fallen(west));
            Check("D30-GWSTATE a delayed duplicate of choice 4 or 3 pays nothing again", Choose(leader, west, offer, 4) == "Refused" && Choose(leader, west, offer, 3) == "Refused" && holder.Money == 200000 && FakeGuilds.Saves == 1);
            Call("BreakGate", west); Page(leader, west, offer); Choose(leader, west, offer, 3); Page(leader, west, offer);
            Check("D30-GWSTATE a refresh between the price page and the payment needs the price page again", Choose(leader, west, offer, 4) == "Refused" && holder.Money == 200000 && Fallen(west));
            Page(leader, west, offer); Choose(leader, west, offer, 3); FakeGuilds.Fail = true;
            string failedPay = Choose(leader, west, offer, 4); FakeGuilds.Fail = false;
            Check("D30-GWSTATE a payment whose save fails keeps the fund and the fallen gate, and its page is spent", failedPay == "Refused" && holder.Money == 200000 && Fallen(west) && Choose(leader, west, offer, 4) == "Refused");
            Page(leader, west, offer); Choose(leader, west, offer, 3);
            Check("D30-GWSTATE a new consent after a failed save repairs, once", Choose(leader, west, offer, 4) == "Repaired" && holder.Money == 100000 && !Fallen(west));
            Call("BreakGate", west); var deputyOffer = NewOffer();
            Check("D30-GWSTATE a deputy at a fallen gate is offered the entry only and choice 3 or 4 does nothing", Page(deputy, west, deputyOffer) == "" &&
                Choose(deputy, west, deputyOffer, 3) == "Refused" && Choose(deputy, west, deputyOffer, 4) == "Refused" && holder.Money == 100000 && Fallen(west));
            var sound = OnWarMap(Gate(6702, 271)); var toggle = NewOffer();
            string free = Page(deputy, sound, toggle);
            Check("D30-GWSTATE a sound gate offers the free toggle as choice 2 and it moves the gate for nothing", free == "Open the Gate" && Choose(deputy, sound, toggle, 2) == "Toggled" && sound.Mesh == 287 && holder.Money == 100000);
            Page(deputy, sound, toggle);
            Check("D30-GWSTATE choice 3 or 4 at a sound gate pays nothing", Choose(deputy, sound, toggle, 3) == "Refused" && holder.Money == 100000);
            Page(leader, sound, toggle); Call("BreakGate", sound);
            string late = Choose(leader, sound, toggle, 2); string fresh = Page(leader, sound, toggle);
            Check("D30-GWSTATE a toggle page answered after the gate fell fails, and the page shown again offers the paid repair (" + fresh + ")", late == "Refused" && Fallen(sound) && fresh == "Repair the Gate (100000 guild silver)" && holder.Money == 100000);
            DropTestRepository();
            var east = OnWarMap(Gate(6702, 271));
            bool opened = Answer(deputy, east, Rev(east)); ushort openMesh = east.Mesh; bool closed = Answer(leader, east, Rev(east));
            Check("D30-GWSTATE a sound gate still opens for a deputy and closes for the leader, keeping its life and the fund (" + openMesh + ", " + east.Mesh + ")", opened && openMesh == 287 && closed && east.Mesh == 271 && east.Health == 5000000 && holder.Money == 100000);
            Check("D30-GWSTATE a repair page answered at a sound gate repairs and charges nothing", !Answer(leader, east, Rev(east), true) && east.Mesh == 271 && holder.Money == 100000);
            Check("D30-GWSTATE an ordinary member opens and closes nothing", !Answer(plain, east, Rev(east)) && east.Mesh == 271);
            GuildWar.CurrentHolder = null;
            Check("D30-GWSTATE with no holder nobody moves or repairs a gate", !Answer(leader, east, Rev(east)) && !Answer(leader, west, Rev(west)));
            GuildWar.CurrentHolder = holder;

            var barred = typeof(GuildWar).GetMethod("Barred", All, null, new[] { typeof(uint) }, null);
            Check("D30-GWSTATE the pole bars the holder itself, not a rival guild or a guildless player", (bool)barred.Invoke(null, new object[] { 9101u }) && !(bool)barred.Invoke(null, new object[] { 9102u }) && !(bool)barred.Invoke(null, new object[] { 0u }));
            Check("D30-GWSTATE a guild id unknown to GuildManager is barred as stale membership", (bool)barred.Invoke(null, new object[] { 9199u }));
            uint[] idle = Training(1038, 6700, false), fight = Training(1038, 6700, true), gate = Training(1038, 6701, false);
            Check("D30-GWSTATE the pole trains skills and weapons only while the war runs, and never gives level experience (" + idle[0] + "/" + idle[1] + ", " + fight[0] + "/" + fight[1] + ", gate " + gate[0] + "/" + gate[1] + ")",
                idle[0] == 0 && fight[0] == 300 && fight[1] == 0 && gate[0] == 300 && gate[1] == 0);

            foreach (uint id in new uint[] { 9101, 9102, 9103 }) guilds.Remove(id);
            GuildWar.CurrentHolder = null;
        }
        catch (Exception error)
        {
            failed++;
            Console.WriteLine("FAIL D30-GWSTATE harness: " + (error.InnerException ?? error));
        }
        Console.WriteLine((count - failed) + "/" + count + " PASS");
        return failed == 0 ? 0 : 1;
    }
}
