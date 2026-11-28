using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static partial class Program
{
    private static readonly string[] NewGenerationTables = { "itemtype.dat", "ItemtypeSub.dat" };
    private const string NewGenerationShop = "emoneyShopV2.ini";
    private const string NewGenerationSettings = "common.ini";
    private static readonly Regex NewGenerationShopRow = new(
        @"(?m)^[ \t]*([0-9]{1,10})[ \t]+[^\r\n]+(?:\r\n|\n|\r|\z)", RegexOptions.CultureInvariant);

    private sealed record NewGenerationPin(string File, string OriginalSHA256, string CandidateSHA256);

    private static void StageNewGenerationData(string[] args)
    {
        Require(args.Length == 4,
            "Usage: ReleaseBuilder --stage-newgeneration-data client-root data-only-candidate client-error-log");
        string client = Path.GetFullPath(args[1]);
        string candidate = Path.GetFullPath(args[2]);
        string evidence = Path.GetFullPath(args[3]);
        string output = Sub(candidate, "Repaired-NewGeneration");
        string originalDir = Sub(candidate, "original-NewGeneration");
        string referenceDir = Sub(candidate, "reference-5987");
        foreach (string input in new[] { client, Sub(client, "ini"), candidate, originalDir, referenceDir,
            Sub(candidate, "manifest.json"), evidence }) Ordinary(input);
        Require(!Directory.Exists(output) && !File.Exists(output), "The repair stage already exists.");

        var pins = JsonSerializer.Deserialize<NewGenerationPin[]>(File.ReadAllText(Sub(candidate, "manifest.json")));
        Require(pins is not null && pins.Length == 3, "Expected three original/reference data pins.");
        var originals = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var references = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (string file in NewGenerationTables.Append(NewGenerationShop))
        {
            var pin = pins!.Single(p => p.File.Equals(file, StringComparison.OrdinalIgnoreCase));
            string liveFile = Sub(client, "ini", file);
            string original = Sub(originalDir, file);
            string reference = Sub(referenceDir, file);
            Ordinary(original);
            Ordinary(reference);
            byte[] originalBytes = File.ReadAllBytes(original);
            byte[] referenceBytes = File.ReadAllBytes(reference);
            Require(Hash(liveFile) == pin.OriginalSHA256 && FileDigest(originalBytes) == pin.OriginalSHA256 &&
                FileDigest(referenceBytes) == pin.CandidateSHA256, "Input changed since it was pinned: " + file);
            originals.Add(file, originalBytes);
            references.Add(file, referenceBytes);
        }

        string originalSettings = Sub(client, "ini", NewGenerationSettings);
        Ordinary(originalSettings);
        originals.Add(NewGenerationSettings, File.ReadAllBytes(originalSettings));
        byte[] settings = RemoveLegacyStatusUrl(originals[NewGenerationSettings]);
        var originalTables = NewGenerationTables.ToDictionary(file => file,
            file => Encoding.Latin1.GetString(TransformNewGenerationTable(originals[file], encrypt: false)));
        var referenceRows = new Dictionary<uint, (string File, string Line)>();
        foreach (string file in NewGenerationTables)
        {
            string decoded = Encoding.Latin1.GetString(TransformNewGenerationTable(references[file], encrypt: false));
            var byFile = new HashSet<uint>();
            foreach (var line in NonemptyLines(decoded))
            {
                Require(TryNewGenerationItemId(line, out uint id) && line.EndsWith("@@", StringComparison.Ordinal) &&
                    line.Split("@@", StringSplitOptions.None).Length == 66 && byFile.Add(id),
                    "The 5987 reference no longer has its verified item format: " + file);
                referenceRows[id] = (file, line);
            }
            Require(byFile.Count > 0, "The reference item table is empty: " + file);
        }

        var corrections = new List<string>();
        var repairedTables = new Dictionary<string, string>();
        foreach (string file in NewGenerationTables)
        {
            repairedTables[file] = Regex.Replace(originalTables[file], @"(?m)^721460@(?!@)([^\r\n]+)", match =>
            {
                string row = "721460@@" + match.Groups[1].Value;
                if (!row.EndsWith("@@", StringComparison.Ordinal) ||
                    row.Split("@@", StringSplitOptions.None).Length is not (62 or 66)) return match.Value;
                corrections.Add(file);
                return row;
            });
        }
        var present = new HashSet<uint>();
        var preservedDisabledIds = new HashSet<uint>();
        foreach (string catalogue in repairedTables.Values)
        {
            foreach (var line in NonemptyLines(catalogue))
            {
                if (TryNewGenerationItemId(line, out uint id)) present.Add(id);
                else
                {
                    Match disabled = Regex.Match(line, @"^(?://)?([0-9]{1,10})@");
                    if (disabled.Success && uint.TryParse(disabled.Groups[1].Value, out id)) preservedDisabledIds.Add(id);
                }
            }
        }
        Require(present.Count > 0, "The NewGeneration item tables did not decode.");

        string shop = Encoding.Latin1.GetString(originals[NewGenerationShop]);
        var shopRows = NewGenerationShopRow.Matches(shop);
        Require(shopRows.Count > 0 && shop.Contains("MoneyType=", StringComparison.OrdinalIgnoreCase),
            "The original shop format could not be recognized.");
        var referencedIds = new SortedSet<uint>();
        foreach (Match row in shopRows)
            if (uint.TryParse(row.Groups[1].Value, out uint id)) referencedIds.Add(id);
        var logged = new SortedSet<uint>();
        foreach (string line in File.ReadLines(evidence, Encoding.Latin1))
        {
            Match item = Regex.Match(line, @"(?i)Read Error in ItemType\.dat, itemtypeID=([0-9]+)\b");
            if (item.Success && uint.TryParse(item.Groups[1].Value, out uint id) && id != 0) logged.Add(id);
        }
        Require(logged.Count > 0, "The supplied log contains no matching item load errors.");

        var restored = new SortedSet<uint>();
        var additions = NewGenerationTables.ToDictionary(file => file, _ => new List<string>());
        foreach (uint id in logged.Concat(referencedIds).Distinct().Order())
        {
            if (present.Contains(id) || preservedDisabledIds.Contains(id) || !referenceRows.TryGetValue(id, out var row)) continue;
            additions[row.File].Add(row.Line);
            present.Add(id);
            restored.Add(id);
        }
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [NewGenerationSettings] = settings,
            // The custom sections have mixed row delimiters and declared counts.
            // Preserve them when a referenced item has no verified definition.
            [NewGenerationShop] = originals[NewGenerationShop]
        };
        foreach (string file in NewGenerationTables)
        {
            string table = repairedTables[file];
            if (additions[file].Count > 0)
            {
                string ending = table.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
                if (!table.EndsWith('\n')) table += ending;
                table += string.Join(ending, additions[file]) + ending;
            }
            var plain = Encoding.Latin1.GetBytes(table);
            var encoded = TransformNewGenerationTable(plain, encrypt: true);
            Require(plain.AsSpan().SequenceEqual(TransformNewGenerationTable(encoded, encrypt: false)),
                "Item table failed byte-for-byte round trip: " + file);
            files[file] = encoded;
        }

        string pending = Sub(candidate, ".newgeneration-data-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pending);
        try
        {
            Directory.CreateDirectory(Sub(pending, "ini"));
            Directory.CreateDirectory(Sub(pending, "rollback", "ini"));
            foreach (var (file, data) in files)
            {
                File.WriteAllBytes(Sub(pending, "ini", file), data);
                File.WriteAllBytes(Sub(pending, "rollback", "ini", file), originals[file]);
                Require(Hash(Sub(pending, "ini", file)) == FileDigest(data) &&
                    Hash(Sub(pending, "rollback", "ini", file)) == FileDigest(originals[file]),
                    "Staged write or rollback verification failed: " + file);
            }
            var proof = new
            {
                Kind = "NewGeneration 5987 data-only repair",
                ServerStatusUrlRemoved = true,
                RestoredItemIds = restored,
                CorrectedItem721460Tables = corrections,
                RemainingLoggedItemIds = logged.Where(id => !present.Contains(id)),
                ShopRowsChecked = shopRows.Count,
                RemainingShopItemIds = referencedIds.Where(id => !present.Contains(id)),
                Files = files.Select(pair => new { File = "ini/" + pair.Key, Before = FileDigest(originals[pair.Key]), After = FileDigest(pair.Value) })
            };
            Write(Sub(pending, "repair-evidence.json"), JsonSerializer.Serialize(proof, new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Directory.Move(pending, output);
            Console.WriteLine(JsonSerializer.Serialize(proof));
            Console.WriteLine("Repaired data staged at " + output);
        }
        catch
        {
            if (Directory.Exists(pending)) Directory.Delete(pending, recursive: true);
            throw;
        }
    }

    private static byte[] RemoveLegacyStatusUrl(byte[] original)
    {
        string text = Encoding.Latin1.GetString(original);
        Match[] sections = Regex.Matches(text, @"(?m)^[ \t]*\[([^\]\r\n]+)\][^\r\n]*(?:\r\n|\n|\r|\z)").Cast<Match>().ToArray();
        int index = Array.FindIndex(sections, part => part.Groups[1].Value.Equals("ServerStatus", StringComparison.OrdinalIgnoreCase));
        Require(index >= 0 && sections.Count(part => part.Groups[1].Value.Equals("ServerStatus", StringComparison.OrdinalIgnoreCase)) == 1,
            "Expected one ServerStatus section in the original common.ini.");
        int start = sections[index].Index + sections[index].Length;
        int end = index + 1 < sections.Length ? sections[index + 1].Index : text.Length;
        var entries = Regex.Matches(text[start..end], @"(?im)^[ \t]*URL[ \t]*=[ \t]*([^\r\n]*)(?:\r\n|\n|\r|\z)");
        Require(entries.Count == 1, "Expected one ServerStatus URL key in the original common.ini.");
        Match url = entries[0];
        Require(Uri.TryCreate(url.Groups[1].Value.Trim(), UriKind.Absolute, out var address) &&
            address.Scheme == Uri.UriSchemeHttp && address.Host.Equals("newgenerationco.com", StringComparison.OrdinalIgnoreCase),
            "The ServerStatus URL differs from the endpoint recorded in the crash.");
        return Encoding.Latin1.GetBytes(text.Remove(start + url.Index, url.Length));
    }

    private static IEnumerable<string> NonemptyLines(string data) =>
        Regex.Matches(data, @"[^\r\n]+").Select(match => match.Value);

    private static bool TryNewGenerationItemId(string line, out uint id)
    {
        id = 0;
        int separator = line.IndexOf("@@", StringComparison.Ordinal);
        return separator > 0 && uint.TryParse(line.AsSpan(0, separator), out id) && id != 0;
    }

    private static string FileDigest(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

    // Format reference: https://conquer-online.github.io/wiki/security/tqfile.html
    private static byte[] TransformNewGenerationTable(byte[] input, bool encrypt)
    {
        Span<byte> key = stackalloc byte[128];
        uint state = 9527;
        for (int index = 0; index < key.Length; index++)
        {
            state = unchecked(state * 214013 + 2531011);
            key[index] = (byte)(state >> 16);
        }
        var output = new byte[input.Length];
        for (int index = 0; index < input.Length; index++)
        {
            int shift = index & 7;
            int mask = key[index & 127];
            int value = input[index];
            if (encrypt) output[index] = (byte)(((value << shift) | (value >> (8 - shift))) ^ mask);
            else
            {
                value ^= mask;
                output[index] = (byte)((value >> shift) | (value << (8 - shift)));
            }
        }
        return output;
    }
}
