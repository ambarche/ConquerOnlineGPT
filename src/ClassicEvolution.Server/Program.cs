using System.Text.Json;
using ClassicEvolution.Core;
using ClassicEvolution.Protocol5165;
using ClassicEvolution.Gameplay;

try
{
    if (args.Length == 0 || args is ["--help"])
    {
        Console.WriteLine("Classic Evolution — Classic 5165 gameplay bootstrap (offline)");
        Console.WriteLine("Client/wire version: UNDECIDED; 5518 is a candidate only.");
        Console.WriteLine("Client compatibility: UNVERIFIED; Old Jump 5065 style: pending validation.");
        Console.WriteLine("--check-config [path]     Validate gameplay profile and candidate metadata.");
        Console.WriteLine("--show-rules             Show the implemented classic gameplay policies.");
        Console.WriteLine("--inspect-frame <hex>     Inspect a candidate 5165 game envelope offline.");
        Console.WriteLine("--replay <path>           Decode a candidate 5165 stream offline.");
        return 0;
    }

    if (args[0] == "--check-config" && args.Length is 1 or 2)
    {
        string path = args.Length == 2 ? args[1] : Path.Combine(AppContext.BaseDirectory, "config", "server.json");
        var settings = SettingsLoader.Load(path);
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            gameplayProfile = settings.GameplayProfile,
            candidateClientVersion = settings.CandidateClientVersion,
            liveProtocolSelection = "undecided",
            implementedDiagnosticCodecs = new[] { 5165 },
            oldJumpStyle = settings.OldJumpStyle,
            clientCompatibilityVerified = settings.ClientCompatibilityVerified,
            mode = "offline-development"
        }));
        return 0;
    }

    // All offline protocol operations still validate the packaged project constraints.
    SettingsLoader.Load(Path.Combine(AppContext.BaseDirectory, "config", "server.json"));
    if (args is ["--show-rules"])
    {
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            gameplayProfile = ProjectSettings.SupportedGameplayProfile,
            classes = Enum.GetNames<PlayableClass>(),
            maximumRebirths = RebornPolicy.MaximumRebirths,
            firstWaterRebirthLevel = RebornPolicy.FirstWaterLevel,
            firstOtherRebirthLevel = RebornPolicy.FirstOtherClassLevel,
            secondRebirthLevel = RebornPolicy.SecondRebirthLevel,
            potency = "display-only; full combat formula unimplemented",
            autoHunt = "VIP eligibility only; automation unimplemented",
            clientCompatibility = "unverified"
        }));
        return 0;
    }
    if (args is ["--inspect-frame", var hex])
    {
        // Bound input before conversion and allocation (default diagnostic cap is 4096+8).
        if (hex.Length > (4096 + 8) * 2) throw new InvalidDataException("Frame exceeds diagnostic resource cap.");
        var input = Convert.FromHexString(hex);
        var status = new CandidateGameFrameReader().Read(input, out var frame, out int used, out var error);
        if (status != FrameReadStatus.Complete) throw new InvalidDataException(error ?? "Incomplete candidate game frame.");
        if (used != input.Length) throw new InvalidDataException("Expected exactly one frame; trailing data remains.");
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            candidateCodecVersion = 5165,
            packetType = frame!.PacketType,
            declaredLength = frame.DeclaredLength,
            payloadBytes = frame.Payload.Length,
            wireBytes = frame.Bytes.Length,
            compatibility = "unverified",
            evidence = "candidate-envelope-only"
        }));
        return 0;
    }

    if (args is ["--replay", var replayPath])
    {
        using var stream = File.OpenRead(replayPath);
        if (stream.Length > 64 * 1024 * 1024) throw new InvalidDataException("Replay exceeds 64 MiB diagnostic limit.");
        var decoder = new CandidateGameStreamDecoder();
        byte[] buffer = new byte[4096];
        long count = 0;
        long totalBytes = 0;
        int read;
        while ((read = stream.Read(buffer)) > 0)
        {
            totalBytes += read;
            if (totalBytes > 64 * 1024 * 1024) throw new InvalidDataException("Replay exceeds 64 MiB diagnostic limit.");
            decoder.Append(buffer.AsSpan(0, read), _ => count++);
        }
        decoder.Complete();
        Console.WriteLine(JsonSerializer.Serialize(new { frames = count, bytes = totalBytes, candidateCodecVersion = 5165, compatibility = "unverified" }));
        return 0;
    }

    Console.Error.WriteLine("Unsupported arguments. Use --help.");
    return 2;
}
catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or FormatException or ArgumentException)
{
    // No packet payload, credential, or stack trace logging in diagnostics.
    Console.Error.WriteLine($"Diagnostic failed: {error.Message}");
    return 2;
}
