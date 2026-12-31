// D30-COMBAT (T54, T29, T34) regression, built and run by scripts\Test-D30-COMBAT.ps1 against the built Game server.
// Calls the real AttackProcessor.AccuracyCheck, Calculations.Damage.MeleeDamage, Entity.CastAzure, AbsorbAzure and
// ExpireAzure on synthetic objects, with a seeded random source. Starts no server, client or database.
// T54: the same seed gives the same hits and the same damage for Agility 0, 500 and 50000. The original Albetros uses
// Agility in none of the two and in no attack interval, so this is its behavior and no fault of the 5987 port.
// T29: Azure Shield below, at and above what is left, after its time, after a second cast, and with hits at the same moment.
// Not covered: the picture and the number in the client [UNVERIFIED].
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using Albetros.Core.Enum;
using Albetros.Game;

static class CombatTest
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int count, failed;
    static void Check(string name, bool ok) { count++; if (!ok) failed++; Console.WriteLine((ok ? "PASS" : "FAIL") + " D30-COMBAT " + name); }
    static object Conv(object v, Type t) { return v == null || t.IsInstanceOfType(v) ? v : t.IsEnum ? Enum.ToObject(t, v) : Convert.ChangeType(v, t); }
    static bool Put(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            const BindingFlags Own = All | BindingFlags.DeclaredOnly;
            string low = char.ToLower(name[0]) + name.Substring(1);
            var f = t.GetField(name, Own) ?? t.GetField("_" + low, Own) ?? t.GetField(low, Own) ?? t.GetField("<" + name + ">k__BackingField", Own);
            if (f != null) { f.SetValue(o, Conv(value, f.FieldType)); return true; }
        }
        return false;
    }
    static void Set(object o, string name, object value) { if (!Put(o, name, value)) throw new MissingMemberException(o.GetType().Name + "." + name); }
    static object Raw(Type t) { return FormatterServices.GetUninitializedObject(t); }
    static MethodInfo On(Type t, string name, params Type[] first) { return t.GetMethods(All).First(m => m.Name == name && first.Select((x, i) => m.GetParameters().Length > i && m.GetParameters()[i].ParameterType == x).All(b => b)); }

    static readonly Type attack = typeof(Player).Assembly.GetTypes().Single(t => t.GetMethod("AccuracyCheck", All) != null);
    static readonly MethodInfo accuracy = attack.GetMethod("AccuracyCheck", All);
    static readonly Type damage = typeof(Player).Assembly.GetTypes().Single(t => t.GetMethod("PercentSuccess", All) != null);

    // Every draw of the server from one known sequence.
    static void Seed(int seed)
    {
        object rnd = typeof(Kernel).GetField("RND", All).GetValue(null); int done = 0;
        for (var t = rnd.GetType(); t != null && t != typeof(object); t = t.BaseType)
            foreach (var f in t.GetFields(All | BindingFlags.DeclaredOnly))
                if (f.FieldType == typeof(Random)) { f.SetValue(rnd, new Random(seed)); done++; }
        if (done == 0 && rnd is Random)
            foreach (var f in typeof(Random).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)) { f.SetValue(rnd, f.GetValue(new Random(seed))); done++; }
        if (done == 0) throw new InvalidOperationException("the random source cannot be seeded: " + rnd.GetType());
    }
    // The tables that a raw object does not have: timed effects, states and skills.
    static void Fill(Entity e)
    {
        for (var t = e.GetType(); t != typeof(object); t = t.BaseType)
            foreach (var f in t.GetFields(All | BindingFlags.DeclaredOnly))
            {
                if (f.IsStatic || f.GetValue(e) != null) continue;
                if (f.Name == "effectGate") f.SetValue(e, new object());
                else if (f.FieldType.IsGenericType && f.FieldType.IsInterface && f.FieldType.Name.StartsWith("IThreadSafeDictionary"))
                    f.SetValue(e, Activator.CreateInstance(typeof(Albetros.Core.Util.ThreadSafeDictionary<,>).MakeGenericType(f.FieldType.GetGenericArguments())));
                else if (f.FieldType.IsGenericType && !f.FieldType.IsInterface && !f.FieldType.IsAbstract && f.FieldType.GetConstructor(Type.EmptyTypes) != null) f.SetValue(e, Activator.CreateInstance(f.FieldType));
            }
    }
    static Player Fighter(uint uid, int agility, int dodge)
    {
        var p = (Player)Raw(typeof(Player));
        Set(p, "Agility", (ushort)Math.Min(agility, ushort.MaxValue)); Set(p, "Level", (byte)140); Set(p, "Dodge", dodge);
        Set(p, "_attackMin", 3000); Set(p, "_attackMax", 5000);
        Fill(p);
        return p;
    }
    static Monster Beast(int dodge, int defence, byte level)
    {
        object info = Raw(typeof(Structures.MonsterInfo)); // a struct, so it stays boxed
        Set(info, "Dodge", dodge); Set(info, "Defence", defence); Set(info, "Level", level);
        var m = (Monster)Raw(typeof(Monster)); Set(m, "BaseMonster", info); return m;
    }

    static void Agility()
    {
        var beast = Beast(80, 500, 130); var melee = On(damage, "MeleeDamage", typeof(Player), typeof(Monster)); var target = Fighter(2, 0, 35);
        var runs = new List<string>(); var rates = new List<string>();
        foreach (int agility in new[] { 0, 500, 50000 })
        {
            var p = Fighter(1, agility, 0); int onBeast = 0, onPlayer = 0; long sum = 0; var line = new System.Text.StringBuilder();
            Seed(30); for (int i = 0; i < 20000; i++) { bool hit = (bool)accuracy.Invoke(null, new object[] { p, beast }); if (hit) onBeast++; line.Append(hit ? '1' : '0'); }
            Seed(54); for (int i = 0; i < 20000; i++) { bool hit = (bool)accuracy.Invoke(null, new object[] { p, target }); if (hit) onPlayer++; line.Append(hit ? '1' : '0'); }
            Seed(29); for (int i = 0; i < 5000; i++) { int d = (int)melee.Invoke(null, new object[] { p, beast, null }); sum += d; line.Append(d).Append(','); }
            runs.Add(line.ToString()); rates.Add(agility + ": " + onBeast + "/" + onPlayer + "/" + sum / 5000);
        }
        Console.WriteLine("hits of 20000 on a monster / on a player / mean damage by Agility: " + string.Join("  ", rates));
        Check("T54 Agility 0, 500 and 50000 give the same hits and damage from the same draws", runs[0] == runs[1] && runs[1] == runs[2]);
        double beastRate = double.Parse(rates[0].Split(' ')[1].Split('/')[0]) / 200, playerRate = double.Parse(rates[0].Split('/')[1]) / 200;
        Check("T54 the chance is 110 less the dodge: 90 percent at monster dodge 80 and 75 at player dodge 35", Math.Abs(beastRate - 90) < 1 && Math.Abs(playerRate - 75) < 1);
    }

    static readonly MethodInfo cast = typeof(Entity).GetMethod("CastAzure", All), absorb = typeof(Entity).GetMethod("AbsorbAzure", All), expire = typeof(Entity).GetMethod("ExpireAzure", All);
    static uint Hit(Entity e, uint n) { return (uint)absorb.Invoke(e, new object[] { n }); }
    static bool Up(Entity e) { return e.ContainsFlag2(Effect2.AzureShield); }
    static uint Left(Entity e) { return Convert.ToUInt32(typeof(Entity).GetField("azureRemaining", All).GetValue(e)); }
    static object Stat(Entity e) { return e.ActiveStat2[Effect2.AzureShield]; }
    static Entity Shielded(uint power, int seconds)
    {
        Entity e = Beast(0, 0, 1); Fill(e); Set(e, "_health", 1000);
        if (!e.Alive) throw new InvalidOperationException("the shielded one is not alive");
        Cast(e, power, seconds); return e;
    }
    static void Cast(Entity e, uint power, int seconds)
    {
        var spell = Raw(cast.GetParameters()[0].ParameterType); Set(spell, "NativeStatusData0", power); Set(spell, "Duration", seconds); Set(spell, "Level", 0);
        cast.Invoke(e, new object[] { spell });
    }

    static void Azure()
    {
        var a = Shielded(1200, 60);
        Check("T29 a hit below the rest does nothing to the life", Hit(a, 700) == 0 && Up(a) && Left(a) == 500);
        Check("T29 a hit of exactly the rest is taken whole and ends the shield", Hit(a, 500) == 0 && !Up(a) && Hit(a, 100) == 100);
        a = Shielded(1200, 60);
        Check("T29 a hit above the rest passes only the difference", Hit(a, 1201) == 1 && !Up(a) && Hit(a, 1) == 1);
        a = Shielded(1200, 60); var old = Stat(a); Hit(a, 1000); Thread.Sleep(30); Cast(a, 1200, 60);
        expire.Invoke(a, new object[] { old });
        Check("T29 a second cast is full again, and the end of the first one does not take it off", Up(a) && Left(a) == 1200 && Hit(a, 1200) == 0);
        a = Shielded(1200, 60); expire.Invoke(a, new[] { Stat(a) });
        Check("T29 at its own end the shield goes and nothing is taken any more", !Up(a) && Hit(a, 300) == 300);
        a = Shielded(1200, 0); Thread.Sleep(20);
        Check("T29 past its time a hit goes through whole, also before the timer came round", Hit(a, 300) == 300 && !Up(a));

        int wrong = 0;
        for (int round = 0; round < 300; round++)
        {
            var e = Shielded(1200, 60); long passed = 0; int per = round % 3 == 0 ? 15 : round % 3 == 1 ? 30 : 50; // 8 x 5 hits: 600, 1200 and 2000 in all
            var go = new ManualResetEvent(false);
            var threads = Enumerable.Range(0, 8).Select(i => new Thread(() => { go.WaitOne(); for (int k = 0; k < 5; k++) Interlocked.Add(ref passed, Hit(e, (uint)per)); })).ToArray();
            foreach (var t in threads) t.Start(); go.Set(); foreach (var t in threads) t.Join();
            int all = 40 * per; if (passed != Math.Max(0, all - 1200) || Up(e) != (all < 1200) || Left(e) != Math.Max(0, 1200 - all)) wrong++;
        }
        Check("T29 300 rounds of 40 hits by 8 attackers at once take exactly 1200, " + wrong + " wrong", wrong == 0);
    }

    static int Main()
    {
        foreach (var part in new Action[] { Agility, Azure })
            try { part(); }
            catch (Exception error) { count++; failed++; Console.WriteLine("FAIL D30-COMBAT harness " + part.Method.Name + ": " + (error.InnerException ?? error)); }
        Console.WriteLine("D30-COMBAT " + (count - failed) + "/" + count + " PASS");
        return failed == 0 ? 0 : 1;
    }
}
