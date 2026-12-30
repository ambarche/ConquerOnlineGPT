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
// Not covered: the reported 210000 loss (no accepted bet for it is in the live log, so it stays [UNVERIFIED]), a saved
// balance against a database, Hide and reopen of the 5987 window and which button sends side 0 [UNVERIFIED].
using System;
using System.Reflection;
using System.Runtime.Serialization;
using Albetros.Game;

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
        var poor = Settle(600000, 500000);
        Check("a seat with less silver than its stakes at the roll is refused and keeps its silver", poor == "Rejected" && (uint)Field(typeof(Player), "_money").GetValue(p) == 1000000u);

        Console.WriteLine(count - failed + "/" + count + (failed == 0 ? " PASS" : " FAIL"));
        return failed == 0 ? 0 : 1;
    }
}
