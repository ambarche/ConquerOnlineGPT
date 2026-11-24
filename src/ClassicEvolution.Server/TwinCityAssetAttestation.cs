using System.Security.Cryptography;

namespace ClassicEvolution.World;

/// <summary>
/// Offline, source-pinned intake for the existing Impulse 5165 map artifacts.
/// Attestation checks the two exact archived byte streams plus the DMap base
/// floor; it does NOT certify scene-overlay collision, a spawn tile or a client.
/// No map asset is copied into the repository or loaded by the live World.
/// </summary>
public static class TwinCityAssetAttestation
{
    // Existing docs/audit/ImpulseBase5165-inventory.csv, not guessed hashes.
    public const long ImpulseGameMapLength = 5476;
    public const string ImpulseGameMapSha256 =
        "a8d9c12b7ddedecbd9443b7e938eddf4ddae85894c4c401d9ec8b7636b19cc5d";
    public const long ImpulseNewplainLength = 6577748;
    public const string ImpulseNewplainSha256 =
        "68a19eefb77933cc82cec52ca83ebc4fff08c9acf5a8852c8744c594e7ffe121";

    // Measured from the authorized physical 5517 client on Windows.
    public const long Client5517GameMapLength = 8131;
    public const string Client5517GameMapSha256 =
        "0676b7d6969dd8277438704a289b1f57e8debb89fe5d3f912819c3a7880686a0";

    public static TwinCityAssetEvidence Verify5517Client(
        Stream gameMapIndex, Stream newplainDMap) =>
        VerifyExpectedBytesCore(gameMapIndex, newplainDMap,
            Client5517GameMapLength, Client5517GameMapSha256,
            ImpulseNewplainLength, ImpulseNewplainSha256,
            client5517Index: true);

    public static TwinCityAssetEvidence VerifyImpulseSource(
        Stream gameMapIndex, Stream newplainDMap) =>
        VerifyExpectedBytes(gameMapIndex, newplainDMap,
            ImpulseGameMapLength, ImpulseGameMapSha256,
            ImpulseNewplainLength, ImpulseNewplainSha256);

    /// <summary>
    /// General byte-pair validation for fixtures or independently pinned data.
    /// A caller-supplied hash is NOT evidence of verified provenance. The CLI
    /// only uses VerifyImpulseSource, which pins known inventory fingerprints.
    /// </summary>
    public static TwinCityAssetEvidence VerifyExpectedBytes(
        Stream gameMapIndex, Stream newplainDMap, long expectedIndexLength,
        string expectedIndexSha256, long expectedMapLength, string expectedMapSha256)
        => VerifyExpectedBytesCore(gameMapIndex, newplainDMap,
            expectedIndexLength, expectedIndexSha256,
            expectedMapLength, expectedMapSha256, client5517Index: false);

    private static TwinCityAssetEvidence VerifyExpectedBytesCore(
        Stream gameMapIndex, Stream newplainDMap, long expectedIndexLength,
        string expectedIndexSha256, long expectedMapLength, string expectedMapSha256,
        bool client5517Index)
    {
        VerifyFingerprint(gameMapIndex, expectedIndexLength, expectedIndexSha256,
            2L * 1024 * 1024, "GameMap.dat");
        VerifyFingerprint(newplainDMap, expectedMapLength, expectedMapSha256,
            256L * 1024 * 1024, "newplain.DMap");

        var entries = GameMapIndex.Read(gameMapIndex);
        GameMapEntry twin = client5517Index
            ? GameMapIndex.RequireTwinCity5517(entries)
            : GameMapIndex.RequireTwinCity(entries);
        DMapFloor floor = DMapFloor.Read(newplainDMap);
        // The base-grid reader deliberately does not parse all scene overlays.
        // Consequently even matching source bytes never enable live World Entry.
        return new TwinCityAssetEvidence(twin.MapId, twin.RelativePath,
            floor.Width, floor.Height, entries.Count, true, false, false);
    }

    private static void VerifyFingerprint(Stream source, long expectedLength,
        string expectedHex, long maximumLength, string label)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanSeek || !source.CanRead ||
            expectedLength <= 0 || expectedLength > maximumLength ||
            source.Length != expectedLength ||
            expectedHex is null || expectedHex.Length != 64)
            throw new InvalidDataException(label + " length or expected fingerprint is invalid.");

        byte[] expected;
        try
        {
            expected = Convert.FromHexString(expectedHex);
        }
        catch (FormatException error)
        {
            throw new InvalidDataException(label + " fingerprint is not hexadecimal.", error);
        }

        source.Position = 0;
        byte[] actual = SHA256.HashData(source);
        if (!CryptographicOperations.FixedTimeEquals(actual, expected))
            throw new InvalidDataException(label + " SHA256 differs from the pinned source inventory.");
        source.Position = 0;
    }
}

public sealed record TwinCityAssetEvidence(
    uint MapId,
    string MapPath,
    int Width,
    int Height,
    int IndexedMapCount,
    bool BaseFloorChecksumsVerified,
    bool OverlayCollisionVerified,
    bool ReadyForWorldEntry);
