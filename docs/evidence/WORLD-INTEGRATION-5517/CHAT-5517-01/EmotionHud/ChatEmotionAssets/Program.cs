using System.Security.Cryptography;
using OpenConquer.Content;
using OpenConquer.Content.Ani;
using OpenConquer.Content.Images;

if (args.Length != 3 || Directory.Exists(args[2]))
{
    throw new ArgumentException("Supply the original content root, the verified HUD artwork root, and a new local staging directory.");
}

var source = PackagedClientContentSource.Open(args[0]);
var control = AniIndexFile.Load(source, "ani/Control.Ani", ContentLookupMode.LooseThenPackage);
const string emotionIndexPath = "ani/EmotionIco.ani";
var emotions = AniIndexFile.Load(source, emotionIndexPath, ContentLookupMode.LooseThenPackage);
const int emotionCount = 68;
string[] buttons = ["Button50", "Button51", "Button52", "Button53", "Button54", "Button55",
    "Button57", "Button510", "Button511", "Button512", "Button513", "Button514"];

Directory.CreateDirectory(args[2]);
foreach (string path in Directory.EnumerateFiles(args[1], "*.dds"))
{
    File.Copy(path, Path.Combine(args[2], Path.GetFileName(path)));
}

using (Stream index = source.OpenRequiredRead(emotionIndexPath, ContentLookupMode.LooseThenPackage))
using (FileStream output = File.Create(Path.Combine(args[2], "EmotionIco.ani")))
{
    index.CopyTo(output);
}

foreach (string button in buttons)
{
    var section = control.GetRequiredSection(button);
    if (section.FrameCount != 2)
    {
        throw new InvalidDataException($"Expected two frames for {button}.");
    }
    string path = section.FramePaths[1].Replace('\\', '/');
    Extract(path, Path.GetFileName(path), null);
}

var extractedFrames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
for (int id = 0; id < emotionCount; id++)
{
    var section = emotions.GetRequiredSection(FormattableString.Invariant($"ICON{id}"));
    if (section.FrameCount == 0)
    {
        throw new InvalidDataException($"Missing frames in {section.Name}.");
    }
    foreach (string frame in section.FramePaths)
    {
        string path = frame.Replace('\\', '/');
        if (!path.StartsWith("data/EmotionIco/", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Unexpected emotion path {path}.");
        }
        if (extractedFrames.Add(path))
        {
            Extract(path, path["data/".Length..].Replace('/', '_'), 64);
        }
    }
}

Console.WriteLine($"PASS art definitions {buttons.Length} pressed buttons, {emotionCount} emotions, {extractedFrames.Count} unique emotion frames.");

void Extract(string path, string name, int? maximumDimension)
{
    byte[] data = ContentReader.ReadRequiredBytes(source, path, ContentLookupMode.LooseThenPackage, 65536);
    var image = DdsImageReader.Decode(data, allowLegacyMissingLinearSize: true);
    if (maximumDimension is { } limit && (image.Width > limit || image.Height > limit))
    {
        throw new InvalidDataException($"Unexpected dimensions in {name}.");
    }

    string destination = Path.Combine(args[2], name);
    using var output = new FileStream(destination, FileMode.CreateNew);
    output.Write(data);
    Console.WriteLine($"{Convert.ToHexString(SHA256.HashData(data))}  {name} {image.Width}x{image.Height}");
}
