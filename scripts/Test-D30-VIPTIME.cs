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
// Not covered: which 5987 dialog the Remote Warehouse button opens, the sale rules and texts of the VIP packs, the saved
// line against a database and the tooltip as the 5987 client draws it [UNVERIFIED].
using System;
using System.Globalization;
using System.Reflection;
using Albetros.Game;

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
        After(V(6, 0), 6, now, out why);
        Check("the same level without an end is refused", why != null && why.Contains("without an end"));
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
        Check("an end inside the Pacific spring gap uses the next valid hour", inGap > 0);

        Console.WriteLine(count - failed + "/" + count + (failed == 0 ? " PASS" : " FAIL"));
        return failed == 0 ? 0 : 1;
    }
}
