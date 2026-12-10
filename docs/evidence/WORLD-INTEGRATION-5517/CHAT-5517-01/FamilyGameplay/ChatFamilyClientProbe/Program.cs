using System.Text;
using OpenConquer.Networking.Game.Framing;
using OpenConquer.Networking.Game.World;

int passed = 0;
void Check(bool condition, string label)
{
    if (!condition)
    {
        throw new InvalidOperationException(label);
    }
    Console.WriteLine("PASS " + label);
    passed++;
}

byte[] original = [16, 0, 240, 7, 0, 0, 0, 0, 0, 0, 1, 101, 0, 0, 0, 0];
Check(GameNpcPackets.Answer(1).SequenceEqual(original), "standard 2032 link answer remains byte-for-byte compatible");

byte[] entered = GameNpcPackets.Answer(1, "FixtureClan");
Span<byte> scratch = stackalloc byte[GameMessageBuffer.Capacity];
Check(GameMessageBuffer.TryLoad(entered, scratch, out var frame) && frame.Type == 2032 &&
    frame.ReadByte(10) == 1 && frame.ReadByte(11) == 101 && frame.ReadByte(12) == 1 &&
    entered[13] == 11 && Encoding.ASCII.GetString(entered.AsSpan(14, 11)) == "FixtureClan" &&
    entered.AsSpan(25).SequenceEqual(new byte[3]), "Clan name packs in the existing 2032 string section");
Check(GameNpcPackets.Answer(1, new string('A', 15)).Length == 32, "exact fifteen-character input limit");
AssertRejected("With Space");
AssertRejected(new string('A', 16));
AssertRejected("Clinñ");

byte[] edit = [21, 0, 240, 7, 0, 0, 0, 0, 15, 0, 1, 3, 1, 4, 78, 97, 109, 101, 0, 0, 0];
Check(GameMessageBuffer.TryLoad(edit, scratch, out frame) && GameNpcPackets.TryDialog(frame, out var dialog) &&
    dialog is { Action: 3, Option: 1, InputLimit: 15, Text: "Name" }, "Clan Officer edit exposes the verified limit and option");
Console.WriteLine($"FAMILY CLIENT TOTAL {passed} PASS");

void AssertRejected(string input)
{
    try
    {
        _ = GameNpcPackets.Answer(1, input);
    }
    catch (ArgumentException)
    {
        Check(true, "unsupported name input rejected at the codec");
        return;
    }
    Check(false, "unsupported name input reached the codec");
}
