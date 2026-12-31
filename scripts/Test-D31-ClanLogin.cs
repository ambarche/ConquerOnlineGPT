// D31 T067. Run against a staged Game assembly with its PacketHandler.cs path as the only argument.
// Compile with the .NET Framework x86 csc and reference Albetros.Game.exe and Albetros.Core.dll.
// Exercises the actual decoder, stage transitions and 1312 builder. No socket, user or database.
using System;
using System.IO;
using System.Reflection;
using System.Text;

static class ClanLoginTest
{
    const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    static readonly Assembly Game = typeof(Albetros.Game.Packet.DataPacket).Assembly;
    static readonly MethodInfo Decode = Game.GetType("Albetros.Game.Packet.DataPacket", true).GetMethod("TryDecodeNativeCompletion", Static);
    static readonly MethodInfo Advance = Game.GetType("Albetros.Game.PacketHandler", true).GetMethod("AdvanceNativeCompletion", Static);
    static int checks, failures;

    static void Check(bool test, string name)
    {
        checks++;
        if (!test) { failures++; Console.WriteLine("FAIL " + name); }
    }

    static bool Accept(ref int stage, uint uid, uint sent, ushort action)
    {
        var frame = new byte[50];
        BitConverter.GetBytes((ushort)42).CopyTo(frame, 0);
        BitConverter.GetBytes((ushort)10010).CopyTo(frame, 2);
        BitConverter.GetBytes(sent).CopyTo(frame, 8);
        BitConverter.GetBytes(action).CopyTo(frame, 24);
        object[] args = { frame, uid, (ushort)0 };
        if (!(bool)Decode.Invoke(null, args)) return false;
        object[] step = { stage, args[2] };
        bool accepted = (bool)Advance.Invoke(null, step);
        stage = (int)step[0];
        return accepted;
    }

    static int Main(string[] args)
    {
        if (args.Length != 1) return 2;
        int stage = 1;
        const uint who = 101;
        Check(!Accept(ref stage, who, who, 132) && stage == 1, "early completion");
        Check(Accept(ref stage, who, who, 97) && stage == 2, "guild stage");
        Check(!Accept(ref stage, who, who, 97) && stage == 2, "duplicate guild stage");
        Check(Accept(ref stage, who, 0, 251) && stage == 3, "intermediate stage");
        Check(!Accept(ref stage, who, 102, 132) && stage == 3, "other character");
        Check(Accept(ref stage, who, who, 132) && stage == 4, "final stage");
        Check(!Accept(ref stage, who, who, 132) && stage == 4, "final replay");

        var strings = Game.GetType("Albetros.Game.Packet.ClanPacket", true).GetMethod("Strings", Static);
        string[] values = { "6 1 1 1250000 0 100 0 0 0 0 1 1000000", "TestClan", "Leader" };
        var frame = (byte[])strings.Invoke(null, new object[] { 1, 6u, values });
        Check(BitConverter.ToUInt16(frame,2) == 1312 && BitConverter.ToUInt16(frame,4) == 1 &&
              BitConverter.ToUInt32(frame,8) == 6 && frame[16] == 3, "own clan frame");
        int at = 17;
        foreach (string value in values)
        {
            int size = frame[at++];
            Check(Encoding.ASCII.GetString(frame, at, size) == value, "membership field " + at);
            at += size;
        }

        // Wiring check only. Display and observer delivery require the live client.
        string source = File.ReadAllText(args[0]);
        int start = source.IndexOf("private void HandleNativeCompletion(", StringComparison.Ordinal);
        int end = source.IndexOf("NATIVE_LOGIN_COMPLETION", start, StringComparison.Ordinal);
        string handler = source.Substring(start, end-start);
        int registered = handler.IndexOf("!NativeRegistered()", StringComparison.Ordinal);
        int advance = handler.IndexOf("!AdvanceNativeCompletion(", StringComparison.Ordinal);
        int publish = handler.IndexOf("if (action == 132 && Clans.Ready) Clans.Publish(user);", StringComparison.Ordinal);
        Check(registered >= 0 && advance > registered && publish > advance &&
              handler.IndexOf("Clans.Publish(user);", StringComparison.Ordinal) ==
              handler.LastIndexOf("Clans.Publish(user);", StringComparison.Ordinal) &&
              !handler.Contains("Clans.Login("), "authenticated clan publication at stage 132 without membership writes");
        Console.WriteLine("CLAN_LOGIN=" + (checks - failures) + "/" + checks);
        return failures == 0 ? 0 : 1;
    }
}
