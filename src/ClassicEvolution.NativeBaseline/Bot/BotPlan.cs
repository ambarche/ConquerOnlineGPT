using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

internal sealed class BotPlan
{
    internal readonly string Id, Action, Expected;
    internal readonly int Timeout;

    static int Positive(string value)
    {
        int n;
        if (!int.TryParse(value, out n) || n <= 0) throw new InvalidDataException("BOT3 number");
        return n;
    }

    BotPlan(string line)
    {
        var fields = line.Split('|');
        if (fields.Length != 5) throw new InvalidDataException("BOT3 fields");
        Id = Positive(fields[0]) + "." + Positive(fields[1]);
        Action = fields[2].Trim();
        Expected = fields[3].Trim();
        Timeout = Positive(fields[4]);
        if (Action.Length == 0 || Expected.Length == 0) throw new InvalidDataException("BOT3 empty field");
    }

    internal static List<BotPlan> Load(string path)
    {
        var steps = new List<BotPlan>();
        var ids = new HashSet<string>();
        foreach (var raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            var step = new BotPlan(line);
            if (!ids.Add(step.Id)) throw new InvalidDataException("BOT3 duplicate " + step.Id);
            steps.Add(step);
        }
        if (steps.Count == 0) throw new InvalidDataException("BOT3 empty plan");
        return steps;
    }

    // Adapter supplies only public game observations, never authentication frames.
    // receive waits at most the supplied milliseconds and returns null on timeout.
    internal string Run(Action<string> send, Func<int, string> receive)
    {
        var clock = Stopwatch.StartNew();
        send(Action);
        if (Expected == "PICTURE") return "PICTURE " + Id + " " + Action;
        string last = "no observation";
        while (true)
        {
            long left = Timeout - clock.ElapsedMilliseconds;
            if (left <= 0) break;
            string value = receive((int)left);
            if (value == null) break;
            last = value.Replace('\r', ' ').Replace('\n', ' ');
            if (clock.ElapsedMilliseconds > Timeout) { last = "late " + last; break; }
            if (value == Expected) return "PASS " + Id;
        }
        return "FAIL " + Id + " expected " + Expected + " saw " + last;
    }

    internal static void Check(string path)
    {
        var steps = Load(path);
        string sent = null;
        var events = new Queue<string>(new[] { "connected", "world-entered" });
        if (steps[0].Run(a => sent = a, ms => events.Dequeue()) != "PASS 1.1" || sent != "login")
            throw new InvalidDataException("BOT3 login replay");
        var map = new BotPlan("1|10|/map 1036|map 1036|10000");
        events.Enqueue("map 1002");
        if (map.Run(a => sent = a, ms => events.Count == 0 ? null : events.Dequeue())
            != "FAIL 1.10 expected map 1036 saw map 1002")
            throw new InvalidDataException("BOT3 mismatch");
        if (map.Run(a => sent = a, ms => null) != "FAIL 1.10 expected map 1036 saw no observation")
            throw new InvalidDataException("BOT3 timeout");
        if (new BotPlan("1|14|open bag|PICTURE|5000").Run(a => sent = a, null) != "PICTURE 1.14 open bag")
            throw new InvalidDataException("BOT3 picture");
    }
}
