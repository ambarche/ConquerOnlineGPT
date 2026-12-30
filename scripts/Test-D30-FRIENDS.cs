// D30-FRIENDS (T21) regression, compiled like scripts\phase6\AlbetrosAuthResponseLayoutTest.cs and built and run by
// scripts\Test-D30-FRIENDS.ps1. Calls the real Player.AskFriend of the built Game server on synthetic players: no
// account, no client and no database (the test stops if the server has a database context). Covered: the limits of
// STR_VIP_Friendadd at VIP0 49/50/51, VIP3 69/70 and VIP6 99/100/101, either side full, a row left on one side by an
// older failure, a duplicate, asking oneself, a request of a third player that no longer wipes another pending
// request, crossed requests that reach one save, a failed save that leaves nobody on one list and keeps the request,
// an expired VIP that keeps every friend and only refuses new ones, the copy that readers of the list take, and the
// old FetchApply(type) read that wiped a pending request (the defect before this unit).
// Not covered: a saved pair against a database (every save fails here and is taken back), offline answers (a request
// needs both players on line, as before), presence packets on a live map and the 5987 window [UNVERIFIED].
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using Albetros.Game;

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
    static void Set(object row, string name, object value)
    {
        var p = row.GetType().GetProperty(name, All);
        if (p != null) p.SetValue(row, value, null); else Field(row.GetType(), name).SetValue(row, value);
    }
    static object Raw(Type t) { return FormatterServices.GetUninitializedObject(t); }
    static Type Named(Assembly a, string name)
    {
        foreach (var t in a.GetTypes()) if (t.Name == name) return t;
        throw new TypeLoadException(name);
    }
    static readonly Assembly core = typeof(Albetros.Core.Enum.GuildRank).Assembly;
    static readonly Type vipType = Named(typeof(Player).Assembly, "VipLine");
    static readonly Type rowType = Named(core, "DbFriend");
    static readonly MethodInfo ask = typeof(Player).GetMethod("AskFriend", All);
    static readonly MethodInfo applied = typeof(Player).GetMethod("AppliedTo", All);
    static readonly object friendKind = Enum.Parse(applied.GetParameters()[0].ParameterType, "Friend");

    static object Vip(byte level, uint end) { return Activator.CreateInstance(vipType, All, null, new object[] { level, end, 0L }, null); }
    static IList List(Player p) { return (IList)Field(typeof(Player), "_friends").GetValue(p); }
    static void Row(Player p, uint friend)
    {
        var row = Raw(rowType); Set(row, "UserId", p.UID); Set(row, "FriendId", friend); Set(row, "FriendName", "F" + friend);
        List(p).Add(Activator.CreateInstance(typeof(Structures.Friend), row));
    }
    static Player P(byte vip, int friends)
    {
        var p = (Player)Raw(typeof(Player));
        p.UID = ++next; p.Name = "Synthetic" + p.UID;
        Field(typeof(Player), "_friends").SetValue(p, new List<Structures.Friend>());
        Field(typeof(Player), "vip").SetValue(p, Vip(vip, 0));
        for (int i = 0; i < friends; i++) Row(p, 900000 + (uint)i);
        return p;
    }
    static string Ask(Player a, Player b) { return ask.Invoke(null, new object[] { a, b }).ToString(); }
    static bool Applied(Player p, Player to) { return (bool)applied.Invoke(p, new[] { friendKind, (object)to.UID }); }
    static int Count(Player p) { return List(p).Count; }
    static void Apply(Player p, Player to) { typeof(Player).GetMethod("SetApply", All).Invoke(p, new[] { friendKind, (object)to.UID }); }

    static int Main()
    {
        var dbType = core.GetType("Albetros.Core.Database.ServerDatabase");
        object context = null;
        if (dbType != null)
        {
            var prop = dbType.GetProperty("Context", All);
            context = prop != null ? prop.GetValue(null, null) : Field(dbType, "Context").GetValue(null);
        }
        if (context != null) { Console.WriteLine("FAIL a database context is open; this test runs without one"); return 1; }

        var limits = typeof(Player).GetMethod("FriendLimit", All);
        var seen = new List<int>();
        for (byte v = 0; v <= 7; v++) seen.Add((int)limits.Invoke(null, new object[] { v }));
        Check("FriendLimit follows STR_VIP_Friendadd 50,55,60,70,80,90,100 and an unknown level is VIP0", string.Join(",", seen) == "50,55,60,70,80,90,100,50");

        Player a, b;
        a = P(0, 49); b = P(0, 0); Check("VIP0 with 49 friends may ask", Ask(a, b) == "Asked" && Applied(a, b));
        a = P(0, 50); b = P(0, 0); Check("VIP0 with 50 friends is full", Ask(a, b) == "Full" && !Applied(a, b) && Count(a) == 50);
        a = P(0, 51); b = P(0, 0); Check("VIP0 with 51 friends is full and keeps all 51", Ask(a, b) == "Full" && Count(a) == 51);
        a = P(3, 69); b = P(0, 0); var three = Ask(a, b); a = P(3, 70);
        Check("VIP3 asks at 69 and is full at 70", three == "Asked" && Ask(a, b) == "Full");
        a = P(6, 99); b = P(0, 0); Check("VIP6 with 99 friends may ask", Ask(a, b) == "Asked");
        a = P(6, 100); Check("VIP6 with 100 friends is full", Ask(a, b) == "Full");
        a = P(6, 101); Check("VIP6 with 101 friends is full and keeps all 101", Ask(a, b) == "Full" && Count(a) == 101);

        a = P(0, 0); b = P(0, 50); Check("a full target refuses the request", Ask(a, b) == "TargetFull" && !Applied(a, b));
        a = P(0, 0); b = P(0, 50); Row(b, a.UID);
        Check("a full target that already lists the asker is no reason to refuse", Ask(a, b) == "Asked");
        a = P(0, 0); b = P(0, 0); Row(a, b.UID); Check("a duplicate is refused and asks nothing", Ask(a, b) == "Already" && !Applied(a, b) && Count(a) == 1);
        a = P(0, 0); Check("asking oneself does nothing", Ask(a, a) == "Self" && !Applied(a, a) && Count(a) == 0);

        // Before: the answer of B to A read A.FetchApply(type), which takes whatever A had asked.
        a = P(0, 0); var c = P(0, 0); Apply(a, c);
        typeof(Player).GetMethod("FetchApply", new[] { friendKind.GetType() }).Invoke(a, new[] { friendKind });
        Check("evidence: the old read FetchApply(type) wipes the request of A to C", !Applied(a, c));

        a = P(0, 0); b = P(0, 0); c = P(0, 0);
        var first = Ask(a, c); var third = Ask(b, a);
        Check("a request of a third player keeps the pending request of A to C", first == "Asked" && third == "Asked" && Applied(a, c) && Applied(b, a));
        var answer = Ask(c, a);
        Check("C answers A: the save is tried, fails without a database and leaves nobody on a list", answer == "Failed" && Count(a) == 0 && Count(c) == 0);
        Check("after a failed save the request of A to C still waits for another try", Applied(a, c));

        a = P(0, 0); b = P(0, 0); Apply(a, b); Apply(b, a);
        var results = new string[2];
        var t1 = new System.Threading.Thread(() => results[0] = Ask(a, b)); var t2 = new System.Threading.Thread(() => results[1] = Ask(b, a));
        t1.Start(); t2.Start(); t1.Join(); t2.Join();
        Check("crossed requests at the same moment each reach the save once and leave no row", results[0] == "Failed" && results[1] == "Failed" && Count(a) == 0 && Count(b) == 0);

        a = P(6, 100); Field(typeof(Player), "vip").SetValue(a, Vip(6, 1)); b = P(0, 0);
        Check("an expired VIP6 keeps 100 friends and may not add more", Ask(a, b) == "Full" && Count(a) == 100);

        a = P(0, 3); var copy = (Structures.Friend[])typeof(Player).GetMethod("FriendSnapshot", All).Invoke(a, null); Row(a, 1);
        Check("a reader gets a copy of the list", copy.Length == 3 && Count(a) == 4);
        Check("an index outside the list is nobody", a.GetFriendByIndex(-1) == null && a.GetFriendByIndex(4) == null && a.GetFriendByIndex(3) != null);
        Check("removing someone who is not a friend changes nothing", !a.DeleteFriend(123) && Count(a) == 4);

        Console.WriteLine(count - failed + "/" + count + (failed == 0 ? " PASS" : " FAIL"));
        return failed == 0 ? 0 : 1;
    }
}
