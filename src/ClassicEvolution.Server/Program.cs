using ClassicEvolution.Economy;
using ClassicEvolution.Items.Postgres;
using System.Text.Json;
using ClassicEvolution.Accounts;
using ClassicEvolution.Characters;
using ClassicEvolution.World;
using ClassicEvolution.Authentication;
using ClassicEvolution.Core;
using ClassicEvolution.Protocol5165;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Gameplay.Items;
using ClassicEvolution.Handoff;
using ClassicEvolution.Operations;
using ClassicEvolution.Transport;
using System.Data.Common;
using System.Net;
using System.Net.Sockets;

try
{
    if (args.Length == 0 || args is ["--help"])
    {
        Console.WriteLine("Classic Evolution — Classic 5165 gameplay bootstrap (offline)");
        Console.WriteLine("Client/wire version: UNDECIDED; 5518 is a candidate only.");
        Console.WriteLine("Client compatibility: UNVERIFIED; 5165 jump parity: pending validation.");
        Console.WriteLine("--check-config [path]     Validate gameplay profile and candidate metadata.");
        Console.WriteLine("--show-rules             Show the implemented classic gameplay policies.");
        Console.WriteLine("--inspect-frame <hex>     Inspect a candidate 5165 game envelope offline.");
        Console.WriteLine("--replay <path>           Decode a candidate 5165 stream offline.");
        Console.WriteLine("--inspect-map-index <path>  Identify Twin City in an existing GameMap.dat; no geometry.");
        Console.WriteLine("--inspect-dmap <path>      Validate a local DMap base floor, no World entry.");
        Console.WriteLine("--verify-impulse-twin-city <GameMap.dat> <newplain.DMap>  Pin known source bytes and inspect floor.");
        Console.WriteLine("--verify-5517-twin-city <GameMap.dat> <newplain.DMap>  Validate physical 5517 client map pair offline.");
        Console.WriteLine("--verify-5517-scene-collision <client-root>  Verify full local Twin City bridge overlays offline.");
        Console.WriteLine("--run [options]           Start the private local transport bootstrap.");
        Console.WriteLine("  --server-config <path>  Strict project profile (default: installation root).");
        Console.WriteLine("  --realm-config <path>   Strict private GMTest realm (default: installation root).");
        Console.WriteLine("  --listen-port <port>    Loopback TCP port, 1024..65535 (default: 9959).");
        Console.WriteLine("  --browser-login-port <port>  Optional loopback browser account login (GMTest only).");
        Console.WriteLine("  --gmtest-5517-client-root <path>  Opt-in read-only verified Twin City static entry; requires browser login.");
        Console.WriteLine("  CLASSIC_EVOLUTION_GMTEST_MARKET_MAP=1  Use pinned local Market collision and scroll-only NPC with the 5517 root.");
        Console.WriteLine("  CLASSIC_EVOLUTION_GMTEST_MARKET_HUNTING=1  Combine the existing stationary reward fixture with Market travel.");
        Console.WriteLine("  CLASSIC_EVOLUTION_GMTEST_MARKET_TRAVEL=1  Enable isolated two-map NPC travel with Market mode and position persistence.");
        Console.WriteLine("  CLASSIC_EVOLUTION_GMTEST_TRAINING_MAP=1  Use the GMTest Training Ground with browser login.");
        Console.WriteLine("  CLASSIC_EVOLUTION_GMTEST_TRAINING_PORTAL=1  Enable the persistent private Training Annex portal.");
        return 0;
    }

    if (args[0] == "--run")
    {
        return await AuthoritativeServerBootstrap.RunAsync(args[1..]).ConfigureAwait(false);
    }

    if (args is ["--verify-5517-scene-collision", var clientRootPath])
    {
        string root = Path.GetFullPath(clientRootPath);
        await using var indexFile = File.OpenRead(Path.Combine(root, "ini", "GameMap.dat"));
        await using var dmapFile = File.OpenRead(
            Path.Combine(root, "map", "map", "newplain.DMap"));
        DMapCollisionEvidence collision = TwinCityAssetAttestation.Verify5517SceneCollision(
            indexFile, dmapFile, relative => File.OpenRead(
                Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar))));
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            status = "Physical5517BridgeCollisionVerified",
            mapId = GameMapIndex.TwinCityMapId,
            collision.SceneCount,
            collision.ScenePartCount,
            collision.SceneTileCount,
            collision.BecamePassable,
            collision.BecameBlocked,
            collision.Covers,
            collision.Effects,
            collision.Sounds,
            collision.AuxiliaryRecords,
            collision.ReadyForWorldEntry,
            spawn = "not-verified",
            nativeClientLogin = "not-verified"
        }));
        return 0;
    }

    if (args is ["--verify-5517-twin-city", var client5517IndexPath, var client5517DMapPath])
    {
        await using var clientIndex = new FileStream(client5517IndexPath, FileMode.Open,
            FileAccess.Read, FileShare.Read);
        await using var clientDMap = new FileStream(client5517DMapPath, FileMode.Open,
            FileAccess.Read, FileShare.Read);
        var evidence = TwinCityAssetAttestation.Verify5517Client(clientIndex, clientDMap);
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            status = "Physical5517MapBaseVerified",
            source = "5517 client + pinned legacy DMap",
            evidence.MapId, evidence.MapPath, evidence.Width, evidence.Height,
            evidence.IndexedMapCount, evidence.BaseFloorChecksumsVerified,
            evidence.OverlayCollisionVerified, evidence.ReadyForWorldEntry
        }));
        return 0;
    }

    if (args is ["--verify-impulse-twin-city", var indexPath, var sourceDMapPath])
    {
        await using var indexFile = new FileStream(indexPath, FileMode.Open,
            FileAccess.Read, FileShare.Read);
        await using var dmapFile = new FileStream(sourceDMapPath, FileMode.Open,
            FileAccess.Read, FileShare.Read);
        var evidence = TwinCityAssetAttestation.VerifyImpulseSource(indexFile, dmapFile);
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            status = "SourceMatched",
            source = "ImpulseBase5165",
            evidence.MapId,
            evidence.MapPath,
            evidence.Width,
            evidence.Height,
            evidence.IndexedMapCount,
            evidence.BaseFloorChecksumsVerified,
            evidence.OverlayCollisionVerified,
            evidence.ReadyForWorldEntry
        }));
        return 0;
    }

    if (args is ["--inspect-dmap", var dmapPath])
    {
        await using var stream = new FileStream(dmapPath, FileMode.Open,
            FileAccess.Read, FileShare.Read);
        if (stream.Length is < 284 or > 256 * 1024 * 1024)
            throw new InvalidDataException("DMap file size exceeds supported bounds.");
        DMapFloor floor = DMapFloor.Read(stream);
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            width = floor.Width,
            height = floor.Height,
            puzzle = floor.PuzzlePath,
            baseGridChecksum = "verified",
            objectLayerCollision = "not-verified",
            spawn = "not-verified",
            worldEntry = "not-integrated"
        }));
        return 0;
    }

    if (args is ["--inspect-map-index", var mapIndexPath])
    {
        await using var stream = new FileStream(mapIndexPath, FileMode.Open,
            FileAccess.Read, FileShare.Read);
        if (stream.Length > 2 * 1024 * 1024)
            throw new InvalidDataException("Map index exceeds 2 MiB.");
        var maps = GameMapIndex.Read(stream);
        var twin = GameMapIndex.RequireTwinCity(maps);
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            mapId = twin.MapId,
            path = twin.RelativePath,
            puzzleSize = twin.PuzzleSize,
            indexedMaps = maps.Count,
            collisionVerified = GameMapIndex.HasVerifiedCollisionData,
            worldEntry = "not-integrated"
        }));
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
catch (DbException)
{
    Console.Error.WriteLine("Server failed: account database is unavailable.");
    return 2;
}
catch (Exception error) when (error is IOException or InvalidDataException
    or UnauthorizedAccessException or FormatException or ArgumentException
    or InvalidOperationException or SocketException)
{
    // No packet payload, credential, or stack trace logging in diagnostics.
    Console.Error.WriteLine($"Server failed: {error.Message}");
    return 2;
}

internal static class AuthoritativeServerBootstrap
{
    private const int DefaultListenPort = 9959;

    public static async Task<int> RunAsync(string[] args)
    {
        BootstrapOptions bootstrap = ParseArguments(args);
        ProjectSettings project = SettingsLoader.Load(bootstrap.ServerConfigPath);
        RealmConfiguration realm = RealmConfigurationLoader.Load(bootstrap.RealmConfigPath);
        if (bootstrap.Gmtest5517ClientRoot is not null &&
            !string.Equals(realm.RealmId, "gmtest", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Physical Twin City static entry is GMTest-only.");
        WorldSessionRegistry? world = null;
        byte[]? terrain = null;
        byte[]? expandedTerrain = null;
        byte[]? characterPreview = null;
        byte[]? walkAtlas = null;
        byte[]? jumpAtlas = null;
        byte[]? pheasantPreview = null;
        bool trainingMap = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TRAINING_MAP") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest training map flag.")
        };
        if (trainingMap && (bootstrap.Gmtest5517ClientRoot is not null || bootstrap.BrowserLoginPort is null))
            throw new InvalidDataException("Training Ground requires the GMTest browser host and its own collision map.");
        bool marketMap = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_MARKET_MAP") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest Market map flag.")
        };
        if (marketMap && (trainingMap || bootstrap.Gmtest5517ClientRoot is null || bootstrap.BrowserLoginPort is null))
            throw new InvalidDataException("Market requires the GMTest browser host and pinned local 5517 map files.");
        bool marketTravel = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_MARKET_TRAVEL") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest Market travel flag.")
        };
        if(marketTravel && !marketMap) throw new InvalidDataException("Market travel requires Market mode.");
        bool marketHunting = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_MARKET_HUNTING") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest Market hunting flag.")
        };
        if(marketHunting && !marketTravel) throw new InvalidDataException("Market hunting requires Market travel.");
        bool worldMapConfigured = trainingMap || bootstrap.Gmtest5517ClientRoot is not null;
        string? pheasantPath = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_PHEASANT_PNG");
        bool pheasantEnabled = !string.IsNullOrWhiteSpace(pheasantPath);
        bool pheasantResponse = string.Equals(Environment.GetEnvironmentVariable(
            "CLASSIC_EVOLUTION_GMTEST_PHEASANT_RESPONSE"), "1", StringComparison.Ordinal);
        if (pheasantResponse && (!pheasantEnabled || bootstrap.Gmtest5517ClientRoot is null))
            throw new InvalidDataException("Pheasant response requires verified GMTest Pheasant preview.");
        TimeSpan? testRespawnDelay = null;
        string? respawnSeconds = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_RESPAWN_SECONDS");
        if (respawnSeconds is not null)
        {
            if (!worldMapConfigured ||
                !int.TryParse(respawnSeconds, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int seconds) || seconds is < 1 or > 600)
                throw new InvalidDataException("GMTest respawn requires a GMTest map and 1 to 600 test seconds.");
            testRespawnDelay = TimeSpan.FromSeconds(seconds);
        }
        TimeSpan? testAttackInterval = null;
        string? attackSeconds = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_MONSTER_ATTACK_SECONDS");
        if (attackSeconds is not null)
        {
            if (!worldMapConfigured ||
                !int.TryParse(attackSeconds, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int seconds) || seconds is < 1 or > 600)
                throw new InvalidDataException("GMTest monster AI requires a GMTest map and 1 to 600 test seconds.");
            testAttackInterval = TimeSpan.FromSeconds(seconds);
        }
        TimeSpan? testReviveDelay = null;
        string? reviveSeconds = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_REVIVE_SECONDS");
        if (reviveSeconds is not null)
        {
            if (!worldMapConfigured ||
                !int.TryParse(reviveSeconds, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int seconds) || seconds is < 1 or > 600)
                throw new InvalidDataException("GMTest revive requires a GMTest map and 1 to 600 test seconds.");
            testReviveDelay = TimeSpan.FromSeconds(seconds);
        }
        int? testChaseRadius = null;
        string? chaseRadius = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_MONSTER_CHASE_RADIUS");
        if (chaseRadius is not null)
        {
            if (!worldMapConfigured ||
                !int.TryParse(chaseRadius, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int radius) || radius is < 2 or > 8)
                throw new InvalidDataException("GMTest monster chase requires a GMTest map and 2 to 8 test tiles.");
            testChaseRadius = radius;
        }
        long? testKillExperience = null;
        string? killExperience = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_KILL_EXP");
        if (killExperience is not null)
        {
            if (!worldMapConfigured ||
                !long.TryParse(killExperience, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out long amount) || amount is < 1 or > 100000)
                throw new InvalidDataException("GMTest kill EXP requires a GMTest map and 1 to 100000 test EXP.");
            testKillExperience = amount;
        }
        long[] testLevelThresholds = [];
        string? thresholdConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_LEVEL_THRESHOLDS");
        if (thresholdConfig is not null)
        {
            string[] parts = thresholdConfig.Split(',');
            if (!testKillExperience.HasValue || parts.Length < 1 || parts.Length > GmtestLevelProgression.MaximumThresholdCount)
                throw new InvalidDataException($"GMTest level thresholds require kill EXP and 1 to {GmtestLevelProgression.MaximumThresholdCount} explicit thresholds.");
            testLevelThresholds = new long[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!long.TryParse(parts[i], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out testLevelThresholds[i]) ||
                    testLevelThresholds[i] is < 1 or > GmtestLevelProgression.MaximumThreshold)
                    throw new InvalidDataException("Invalid GMTest level threshold.");
        }
        bool testDrop = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DROP_TOKEN") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid test drop flag.")
        };
        if (testDrop && !worldMapConfigured)
            throw new InvalidDataException("Test drop requires a GMTest map.");
        int? testInventoryCapacity = null;
        string? capacityConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_INVENTORY_SLOTS");
        if (capacityConfig is not null)
        {
            if ((!testDrop && !marketMap) || !int.TryParse(capacityConfig, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int capacity) || capacity is < 1 or > 16)
                throw new InvalidDataException("GMTest pickup requires loot mode and 1 to 16 explicit test slots.");
            testInventoryCapacity = capacity;
        }
        bool testEquipment = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_EQUIPMENT") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid test equipment flag.")
        };
        if (testEquipment && !testInventoryCapacity.HasValue)
            throw new InvalidDataException("Test equipment requires explicit test inventory capacity.");
        long? testSilver = null;
        string? silverConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_KILL_SILVER");
        if (silverConfig is not null)
        {
            if (!testDrop || !testKillExperience.HasValue ||
                !long.TryParse(silverConfig, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out long amount) || amount is < 1 or > 100000)
                throw new InvalidDataException("Silver fixture requires combined rewards and 1 to 100000 explicit Silver.");
            testSilver = amount;
        }
        TimeSpan? skillCooldown = null;
        string? skillConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_SKILL_SECONDS");
        if (skillConfig is not null)
        {
            if (!worldMapConfigured ||
                !int.TryParse(skillConfig, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
                    out int seconds) || seconds is < 1 or > 60)
                throw new InvalidDataException("Skill fixture requires verified map and 1 to 60 test seconds.");
            skillCooldown = TimeSpan.FromSeconds(seconds);
        }
        int? retainedCureHp = null;
        string? cureConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_RETAINED_CURE_HP");
        if (cureConfig is not null)
        {
            if (!worldMapConfigured || !skillCooldown.HasValue ||
                !int.TryParse(cureConfig, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int heal) || heal is < 1 or > 3)
                throw new InvalidDataException("Retained Cure requires verified map, skill cooldown and 1 to 3 explicit test HP.");
            retainedCureHp = heal;
        }
        TimeSpan? magicShieldDuration = null;
        string? shieldConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_RETAINED_SHIELD_SECONDS");
        if (shieldConfig is not null)
        {
            if (!worldMapConfigured || !skillCooldown.HasValue || !testAttackInterval.HasValue ||
                !int.TryParse(shieldConfig, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int shieldSeconds) || shieldSeconds is < 1 or > 60)
                throw new InvalidDataException("Retained Shield requires verified map, skill cooldown, monster attacks and explicit duration.");
            magicShieldDuration = TimeSpan.FromSeconds(shieldSeconds);
        }
        TimeSpan? stigmaDuration = null;
        string? stigmaConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_RETAINED_STIGMA_SECONDS");
        if (stigmaConfig is not null)
        {
            if (!worldMapConfigured || !skillCooldown.HasValue || !testAttackInterval.HasValue ||
                !int.TryParse(stigmaConfig,System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture,out int stigmaSeconds) || stigmaSeconds is <1 or >60)
                throw new InvalidDataException("Retained Stigma requires verified map, cooldown, monster attacks and explicit duration.");
            stigmaDuration=TimeSpan.FromSeconds(stigmaSeconds);
        }
        TimeSpan? accuracyDuration = null;
        string? accuracyConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_RETAINED_ACCURACY_SECONDS");
        if (accuracyConfig is not null)
        {
            if (!worldMapConfigured || !skillCooldown.HasValue || !testAttackInterval.HasValue ||
                !int.TryParse(accuracyConfig,System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture,out int accuracySeconds) || accuracySeconds is <1 or >60)
                throw new InvalidDataException("Retained Star of Accuracy requires verified map, cooldown, monster attacks and explicit duration.");
            accuracyDuration=TimeSpan.FromSeconds(accuracySeconds);
        }
        int? jumpRadius = null;
        TimeSpan? jumpCooldown = null;
        string? jumpRadiusConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_JUMP_RADIUS");
        string? jumpCooldownConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_JUMP_COOLDOWN_MS");
        if (jumpRadiusConfig is not null || jumpCooldownConfig is not null)
        {
            if (!worldMapConfigured ||
                !int.TryParse(jumpRadiusConfig, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int radius) ||
                !int.TryParse(jumpCooldownConfig, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int milliseconds) ||
                radius is < 1 or > 10 || milliseconds is < 100 or > 60000)
                throw new InvalidDataException("Test jump requires verified map and explicit bounded fixture radius/cooldown.");
            jumpRadius=radius; jumpCooldown=TimeSpan.FromMilliseconds(milliseconds);
        }
        int? warehouseCapacity = null;
        string? warehouseConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_WAREHOUSE_SLOTS");
        if (warehouseConfig is not null)
        {
            if (!testInventoryCapacity.HasValue || !int.TryParse(warehouseConfig, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int slots) || slots is < 1 or > 16)
                throw new InvalidDataException("Warehouse fixture requires inventory and 1 to 16 test slots.");
            warehouseCapacity = slots;
        }
        long? FixturePrice(string name)
        {
            string? setting=Environment.GetEnvironmentVariable(name);
            if(setting is null) return null;
            if(!testInventoryCapacity.HasValue || !testSilver.HasValue ||
               !long.TryParse(setting,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out long price) ||
               price is <1 or >100000) throw new InvalidDataException("GMTest shop requires inventory, Silver and explicit fixture price.");
            return price;
        }
        long? buyPrice=FixturePrice("CLASSIC_EVOLUTION_GMTEST_SHOP_PRICE");
        long? sellPrice=FixturePrice("CLASSIC_EVOLUTION_GMTEST_SELL_PRICE");
        if(sellPrice.HasValue && (!buyPrice.HasValue || sellPrice>buyPrice))
            throw new InvalidDataException("GMTest sale requires price no greater than purchase price.");
        int? compositionThreshold = null;
        string? compositionConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_COMPOSITION_THRESHOLD");
        if (compositionConfig is not null)
        {
            if (!marketHunting || !testInventoryCapacity.HasValue ||
                !int.TryParse(compositionConfig, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int threshold) || threshold is < 1 or > 15)
                throw new InvalidDataException("GMTest composition requires Market hunting, inventory and an explicit test threshold of 1 to 15.");
            compositionThreshold = threshold;
        }
        bool testTrade = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TRADE") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid test trade flag.")
        };
        if (testTrade && !testInventoryCapacity.HasValue) throw new InvalidDataException("Trade fixture requires inventory.");
        bool testScrollConversion = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_SCROLL_CONVERSION") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest scroll conversion flag.")
        };
        if(testScrollConversion && (bootstrap.BrowserLoginPort is null || testInventoryCapacity is not int scrollSlots ||
            scrollSlots<10 || !worldMapConfigured ||
            (!marketMap && Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TEST_ENTITIES")!="1")))
            throw new InvalidDataException("GMTest scroll conversion requires a test map, Test Guide and at least ten inventory slots.");
        PostgresSilverLedger? silverLedger = null;
        bool taoistTraining = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TAOIST_TRAINING") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest Taoist training flag.")
        };
        if (taoistTraining && bootstrap.BrowserLoginPort is null)
            throw new InvalidDataException("Taoist training requires the GMTest session host.");
        bool testReborn = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_REBORN") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest Reborn flag.")
        };
        bool testNpcReborn = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_NPC_REBORN") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest NPC Reborn flag.")
        };
        if (testReborn && (bootstrap.BrowserLoginPort is null ||
            !testNpcReborn && (testDrop || testKillExperience.HasValue)))
            throw new InvalidDataException("GMTest Reborn requires a browser host and Test Guide when combined with hunting.");
        if (testNpcReborn && (!testReborn || !worldMapConfigured ||
            !string.Equals(Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TEST_ENTITIES"), "1", StringComparison.Ordinal)))
            throw new InvalidDataException("NPC Reborn requires explicit Reborn, a GMTest map and test entities.");
        bool testRebornSkillRetention = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_REBORN_SKILL_RETENTION") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest Reborn skill flag.")
        };
        if (testRebornSkillRetention && !testNpcReborn)
            throw new InvalidDataException("Skill retention requires explicit NPC Reborn fixture.");
        int? rebornEquipmentCapacity = null;
        string? rebornEquipmentConfig = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_REBORN_EQUIPMENT_SLOTS");
        if (rebornEquipmentConfig is not null)
        {
            if (!testNpcReborn || !int.TryParse(rebornEquipmentConfig, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int slots) || slots is < 1 or > 16)
                throw new InvalidDataException("Reborn equipment effect requires NPC Reborn and 1 to 16 explicit test slots.");
            rebornEquipmentCapacity = slots;
        }
        if ((testNpcReborn && testEquipment || testDrop && rebornEquipmentCapacity.HasValue) &&
            rebornEquipmentCapacity != testInventoryCapacity)
            throw new InvalidDataException("Combined NPC Reborn and equipment require the same inventory capacity.");
        bool persistPosition = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_PERSIST_POSITION") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest position persistence flag.")
        };
        if (persistPosition && (!worldMapConfigured || bootstrap.BrowserLoginPort is null))
            throw new InvalidDataException("Position persistence requires a GMTest map and the GMTest browser host.");
        bool trainingPortal = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TRAINING_PORTAL") switch
        {
            null => false, "1" => true, _ => throw new InvalidDataException("Invalid GMTest training portal flag.")
        };
        if (trainingPortal && (!trainingMap || !persistPosition))
            throw new InvalidDataException("Training portal requires the persistent Training Ground.");
        if (marketMap && (!testScrollConversion || persistPosition != marketTravel || trainingPortal ||
            (!marketHunting && (testEquipment || testTrade || warehouseCapacity.HasValue ||
             buyPrice.HasValue || testReborn || taoistTraining || jumpRadius.HasValue || testDrop ||
             Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TEST_ENTITIES")=="1" ||
             Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TEST_COMBAT")=="1"))))
            throw new InvalidDataException("Market requires bounded GMTest settings.");
        if(marketHunting && (!testDrop || !testKillExperience.HasValue || !testSilver.HasValue ||
            Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TEST_ENTITIES")!="1" ||
            Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TEST_COMBAT")!="1"))
            throw new InvalidDataException("Market hunting requires explicit combined EXP, Silver and loot.");
        PostgresItemStore? itemStore = null;
        PostgresCharacterStore? rewardStore = null;
        if (worldMapConfigured)
        {
            DMapFloor collision;
            DMapFloor? marketTravelCollision=null;
            WorldEntryLocation entry;
            if (bootstrap.Gmtest5517ClientRoot is string clientRoot)
            {
                entry = marketMap && !marketTravel ? TwinCityWorldEntryLoader.LoadVerifiedMarket5517Client(clientRoot,out collision) : TwinCityWorldEntryLoader.LoadVerified5517Client(clientRoot, out collision);
                if(marketTravel) _=TwinCityWorldEntryLoader.LoadVerifiedMarket5517Client(clientRoot,out marketTravelCollision);
            }
            else
            {
                collision = DMapFloor.CreateGmtestTrainingGround();
                entry = new(GmtestMaps.TrainingGround, "Training Ground", 5, 5, "gmtest-training-ground");
            }
            bool testEntities = string.Equals(Environment.GetEnvironmentVariable(
                "CLASSIC_EVOLUTION_GMTEST_TEST_ENTITIES"), "1", StringComparison.Ordinal);
            bool testCombat = string.Equals(Environment.GetEnvironmentVariable(
                "CLASSIC_EVOLUTION_GMTEST_TEST_COMBAT"), "1", StringComparison.Ordinal);
            world = new WorldSessionRegistry(entry, collision, enableTestEntities: testEntities,
                enableTestCombat: testCombat, enablePheasantPreview: pheasantEnabled,
                enablePheasantResponse: pheasantResponse, testRespawnDelay: testRespawnDelay,
                testAttackInterval: testAttackInterval, testReviveDelay: testReviveDelay,
                testChaseRadius: testChaseRadius, testKillExperience: testKillExperience,
                settleTestExperience: testKillExperience.HasValue && !testDrop
                    ? (grant, recipient, amount) => rewardStore!.TryAwardGmtestProgress(grant, recipient, amount, testLevelThresholds)
                    : null, createTestDrop: testDrop && !testKillExperience.HasValue ? intent => itemStore!.TryCreateDrop(intent) : null,
                settleCombined: testDrop && testKillExperience.HasValue
                    ? (intent, amount) => itemStore!.TrySettleCombined(intent, tx =>
                        rewardStore!.ApplyGmtestProgress(tx, intent.GrantId, intent.CharacterId, amount, testLevelThresholds),
                        testSilver.HasValue ? tx => silverLedger!.ApplyCredit(tx, intent.GrantId, intent.CharacterId, testSilver.Value) : null)
                    : null, testSkillCooldown: skillCooldown, testJumpRadius: jumpRadius, testJumpCooldown: jumpCooldown, testRetainedCureHp: retainedCureHp, testMagicShieldDuration: magicShieldDuration, testStigmaDuration: stigmaDuration, testStarOfAccuracyDuration: accuracyDuration,
                readPosition: persistPosition ? id => rewardStore!.ReadGmtestPosition(id) : null,
                savePosition: persistPosition ? (id, position) => rewardStore!.SaveGmtestPosition(id, position) : null,
                enableTrainingPortal: trainingPortal, enableMarketScrollNpc: marketMap && !marketTravel,
                marketTravelCollision: marketTravelCollision, enableMarketHunting: marketHunting,
                enableMarketTestGuide: marketHunting && (warehouseCapacity.HasValue || buyPrice.HasValue ||
                    testNpcReborn || compositionThreshold.HasValue));
            string? terrainPath = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_TERRAIN_PNG");
            if (!string.IsNullOrWhiteSpace(terrainPath))
            {
                if (trainingMap || marketMap) throw new InvalidDataException("Twin City images require the verified Twin City map.");
                using var image = File.OpenRead(terrainPath);
                if (image.Length != 1925939)
                    throw new InvalidDataException("Unexpected GMTest terrain image length.");
                terrain = new byte[1925939];
                image.ReadExactly(terrain);
                if (!string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(terrain)),
                    "47A6A88FB0C0D390F3F264DE8820B69CD8A9499526DFC8E91D3836973655C72E", StringComparison.Ordinal))
                    throw new InvalidDataException("Unverified GMTest terrain image.");
            }
        }
        string? expandedTerrainPath = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_EXPANDED_TERRAIN_PNG");
        if (!string.IsNullOrWhiteSpace(expandedTerrainPath))
        {
            if (terrain is null) throw new InvalidDataException("Expanded terrain requires verified base terrain.");
            using var image = File.OpenRead(expandedTerrainPath);
            if (image.Length != 6487467) throw new InvalidDataException("Unexpected expanded terrain length.");
            expandedTerrain = new byte[6487467];
            image.ReadExactly(expandedTerrain);
            if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(expandedTerrain)) !=
                "966EB8F58F4506F642A69C21FBA37BBED6A06D406D2EBC2BE5EB1652CC30FBF1")
                throw new InvalidDataException("Unverified expanded terrain image.");
        }
        string? characterPath = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_CHARACTER_PNG");
        if (!string.IsNullOrWhiteSpace(characterPath))
        {
            if (terrain is null)
                throw new InvalidDataException("Character preview requires verified GMTest terrain.");
            using var image = File.OpenRead(characterPath);
            if (image.Length != 5852)
                throw new InvalidDataException("Unexpected GMTest character preview length.");
            characterPreview = new byte[5852];
            image.ReadExactly(characterPreview);
            if (!string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(characterPreview)),
                "E89E64FB5E58424CFE7F3CF64FECB0D9E8A63A26969A31C9F88D3C6EF5987053", StringComparison.Ordinal))
                throw new InvalidDataException("Unverified GMTest character preview.");
        }
        string? jumpPath = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_JUMP_PNG");
        if (!string.IsNullOrWhiteSpace(jumpPath))
        {
            if (characterPreview is null || world?.TestJumpEnabled != true)
                throw new InvalidDataException("Jump preview requires verified character preview and enabled test jump.");
            using var image = File.OpenRead(jumpPath);
            if (image.Length != 83022) throw new InvalidDataException("Unexpected GMTest jump atlas length.");
            jumpAtlas = new byte[83022];
            image.ReadExactly(jumpAtlas);
            if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(jumpAtlas)) !=
                "0C3D93BD710F0E513148FC17A0E60C76C7C8C84F10EA184186E129C249707DB6")
                throw new InvalidDataException("Unverified GMTest jump atlas.");
        }
        string? walkPath = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_WALK_PNG");
        if (!string.IsNullOrWhiteSpace(walkPath))
        {
            if (characterPreview is null)
                throw new InvalidDataException("Walk preview requires verified character preview.");
            using var image = File.OpenRead(walkPath);
            if (image.Length != 73384)
                throw new InvalidDataException("Unexpected GMTest walk atlas length.");
            walkAtlas = new byte[73384];
            image.ReadExactly(walkAtlas);
            if (!string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(walkAtlas)),
                "2557D9AA14A7B771DF6ED332785EAA07E378239900C6FC277E0ABAB366083D2E", StringComparison.Ordinal))
                throw new InvalidDataException("Unverified GMTest walk atlas.");
        }
        if (pheasantEnabled)
        {
            if (terrain is null)
                throw new InvalidDataException("Pheasant preview requires verified GMTest terrain.");
            using var image = File.OpenRead(pheasantPath!);
            if (image.Length != 6961)
                throw new InvalidDataException("Unexpected GMTest Pheasant image length.");
            pheasantPreview = new byte[6961];
            image.ReadExactly(pheasantPreview);
            if (!string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pheasantPreview)),
                "CEA4C99EB6AA87A369073EF1C436BF061F99E3D12AB5725972C9CFCEFDC32C9E", StringComparison.Ordinal))
                throw new InvalidDataException("Unverified GMTest Pheasant image.");
        }
        string databaseConnection = await new EnvironmentSecretProvider()
            .GetRequiredAsync(realm.DatabaseCredential).ConfigureAwait(false);
        await using PostgresAccountStore accounts = await PostgresAccountStore.OpenAsync(
            databaseConnection, realm.RealmId).ConfigureAwait(false);
        await using PostgresCharacterStore characters = await PostgresCharacterStore.OpenAsync(
            databaseConnection, realm.RealmId).ConfigureAwait(false);
        rewardStore = characters;
        // Reuse the existing versioned configuration owner; the bootstrap
        // exposes no activation endpoint and keeps the current tested envelope.
        var upgradeStage = CreateBootstrapUpgradeStage();
        await using var items = (testDrop || marketMap) ? await PostgresItemStore.OpenAsync(databaseConnection, realm.RealmId, upgradeStage) : null;
        itemStore = items;
        await using var rebornOnlyItems = rebornEquipmentCapacity.HasValue && items is null
            ? await PostgresItemStore.OpenAsync(databaseConnection, realm.RealmId, upgradeStage) : null;
        var rebornEquipmentStore = rebornEquipmentCapacity.HasValue ? items ?? rebornOnlyItems : null;
        await using var silver = testSilver.HasValue ? await PostgresSilverLedger.OpenAsync(databaseConnection, realm.RealmId) : null;
        silverLedger = silver;
        var passwordHasher = new Pbkdf2PasswordHasher();
        var handoff = new HandoffTicketStore();
        var authentication = new AuthenticationService(accounts, passwordHasher,
            BootstrapAuthenticationAuditSink.Instance, handoff,
            passwordHasher.Hash(Guid.NewGuid().ToString("N")));
        var transportOptions = new TcpServerOptions
        {
            Backlog = 8,
            MaximumConcurrentConnections = 8,
            MaximumConnectionsPerAddress = 4,
            GracefulShutdownTimeout = TimeSpan.FromSeconds(5),
            IoLimits = new TransportIoLimits
            {
                MaximumOperationBytes = 4096,
                MaximumInboundBytes = 4096,
                MaximumOutboundBytes = 4096,
                ReceiveTimeout = TimeSpan.FromSeconds(5),
                SendTimeout = TimeSpan.FromSeconds(2)
            }
        };

        await using var server = new TcpSessionServer(
            new IPEndPoint(IPAddress.Loopback, bootstrap.ListenPort),
            transportOptions, new BootstrapSessionHandler(authentication));
        await using BrowserLoginHost? browser = bootstrap.BrowserLoginPort is int browserPort
            ? await BrowserLoginHost.StartAsync(browserPort, authentication, handoff, characters,
                worldRegistry: world, terrainPng: terrain, characterPreviewPng: characterPreview, walkAtlasPng: walkAtlas, pheasantPreviewPng: pheasantPreview, items: items, testInventoryCapacity: testInventoryCapacity, testEquipment: testEquipment, silverLedger: silverLedger, warehouseCapacity: warehouseCapacity, testTrade: testTrade, testShopPrice: buyPrice, testSellPrice: sellPrice, jumpAtlasPng: jumpAtlas, testReborn: testReborn, testNpcReborn: testNpcReborn, rebornEquipmentStore: rebornEquipmentStore, rebornEquipmentCapacity: rebornEquipmentCapacity, testRebornSkillRetention: testRebornSkillRetention, expandedTerrainPng: expandedTerrain, enableTaoistTraining: taoistTraining, testScrollConversion: testScrollConversion, testCompositionThreshold: compositionThreshold, requiredClientVersion: Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_REQUIRED_CLIENT_VERSION")).ConfigureAwait(false)
            : null;
        var stopped = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            stopped.TrySetResult();
        };
        Console.CancelKeyPress += cancelHandler;
        using var aiCancellation = new CancellationTokenSource();
        Task? aiTask = null;
        try
        {
            await server.StartAsync().ConfigureAwait(false);
            IPEndPoint endpoint = server.LocalEndPoint;
            WriteEvent(new
            {
                occurredAtUtc = DateTimeOffset.UtcNow,
                eventName = "server_bootstrap_started",
                realm = realm.RealmId,
                project.GameplayProfile,
                bindAddress = endpoint.Address.ToString(),
                listenPort = endpoint.Port,
                mode = "transport-bootstrap-only",
                accounts = "persistent-postgresql",
                authentication = "composed-no-packet-adapter",
                gameplayRuntime = "not-implemented",
                browserLogin = bootstrap.BrowserLoginPort is null ? "disabled" : "loopback-account-auth-only",
                gmtestWorld = trainingMap ? "training-ground" : world is null ? "sandbox" : "verified-twin-city-static-entry"
            });
            if (testAttackInterval.HasValue && world is not null)
            {
                aiTask = RunTestMonsterAiAsync(world, aiCancellation.Token);
                if (await Task.WhenAny(stopped.Task, aiTask).ConfigureAwait(false) == aiTask)
                    await aiTask.ConfigureAwait(false);
            }
            else await stopped.Task.ConfigureAwait(false);
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
            aiCancellation.Cancel();
            try { if (aiTask is not null) await aiTask.ConfigureAwait(false); }
            catch (OperationCanceledException) when (aiCancellation.IsCancellationRequested) { }
            finally { await server.StopAsync().ConfigureAwait(false); }
        }

        WriteEvent(new
        {
            occurredAtUtc = DateTimeOffset.UtcNow,
            eventName = "server_bootstrap_stopped",
            acceptedConnections = server.AcceptedConnections,
            rejectedConnections = server.RejectedConnections
        });
        return 0;
    }

    private static async Task RunTestMonsterAiAsync(WorldSessionRegistry world, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            if (world.TickTestMonsterAi() is { } hit)
                WriteEvent(new { eventName = "gmtest_monster_attack", entityId = hit.EntityId,
                    damage = hit.Damage, health = hit.Health, defeated = hit.Defeated });
    }

    private static BootstrapOptions ParseArguments(string[] args)
    {
        string serverConfigPath = Path.Combine(AppContext.BaseDirectory,
            "config", "server.json");
        string realmConfigPath = Path.Combine(AppContext.BaseDirectory,
            "config", "realms", "gmtest.json");
        int listenPort = DefaultListenPort;
        int? browserLoginPort = null;
        string? gmtest5517ClientRoot = null;
        for (int index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--server-config" when index + 1 < args.Length:
                    serverConfigPath = args[++index];
                    break;
                case "--realm-config" when index + 1 < args.Length:
                    realmConfigPath = args[++index];
                    break;
                case "--listen-port" when index + 1 < args.Length
                    && int.TryParse(args[++index], out int parsedPort)
                    && parsedPort is >= 1024 and <= 65_535:
                    listenPort = parsedPort;
                    break;
                case "--browser-login-port" when index + 1 < args.Length
                    && int.TryParse(args[++index], out int parsedBrowserPort)
                    && parsedBrowserPort is >= 1024 and <= 65_535:
                    browserLoginPort = parsedBrowserPort;
                    break;
                case "--gmtest-5517-client-root" when index + 1 < args.Length
                    && !string.IsNullOrWhiteSpace(args[index + 1]):
                    gmtest5517ClientRoot = args[++index];
                    break;
                default:
                    throw new ArgumentException("Unsupported or invalid server option. Use --help.");
            }
        }
        if (browserLoginPort == listenPort)
            throw new ArgumentException("Browser login and transport ports must be different.");
        if (gmtest5517ClientRoot is not null && browserLoginPort is null)
            throw new ArgumentException("Twin City GMTest entry requires --browser-login-port.");
        return new(serverConfigPath, realmConfigPath, listenPort, browserLoginPort,
            gmtest5517ClientRoot);
    }

    private static void WriteEvent<T>(T value) =>
        Console.WriteLine(JsonSerializer.Serialize(value));

    private sealed record BootstrapOptions(
        string ServerConfigPath, string RealmConfigPath, int ListenPort,
        int? BrowserLoginPort, string? Gmtest5517ClientRoot);

    private sealed class BootstrapSessionHandler : ITransportSessionHandler
    {
        private readonly AuthenticationService _authentication;

        public BootstrapSessionHandler(AuthenticationService authentication) =>
            _authentication = authentication;

        public ValueTask HandleAsync(TransportSessionContext context,
            ITransportConnection connection, CancellationToken cancellationToken)
        {
            // The selected protocol adapter will invoke this service in a later iteration.
            GC.KeepAlive(_authentication);
            return ValueTask.CompletedTask;
        }
    }

    private static UpgradeStageLimits CreateBootstrapUpgradeStage()
    {
        var manager = new VersionedConfigurationManager(
            [
                new("equipment.plusCap", 0, ItemUpgrades.MaximumPlus, ConfigurationReloadMode.RestartRequired),
                new("equipment.minusCap", 0, ItemUpgrades.MaximumDamageReductionMagnitude, ConfigurationReloadMode.RestartRequired)
            ],
            new Dictionary<string, int>
            {
                ["equipment.plusCap"] = ItemUpgrades.MaximumPlus,
                ["equipment.minusCap"] = ItemUpgrades.MaximumDamageReductionMagnitude
            },
            new BootstrapReadOnlyConfigurationAuditSink());
        var snapshot = manager.Current;
        return new UpgradeStageLimits(snapshot.Version,
            snapshot.Values["equipment.plusCap"], snapshot.Values["equipment.minusCap"]);
    }

    // Until persistent approval/readiness/audit activation exists, fail closed.
    private sealed class BootstrapReadOnlyConfigurationAuditSink : IConfigurationAuditSink
    {
        public ValueTask AppendAsync(ConfigurationAuditEvent auditEvent, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("GMTest bootstrap configuration activation is not enabled.");
    }

    private sealed class BootstrapAuthenticationAuditSink : IAuthenticationAuditSink
    {
        public static BootstrapAuthenticationAuditSink Instance { get; } = new();
        private BootstrapAuthenticationAuditSink() { }

        public ValueTask WriteAsync(AuthenticationAuditEvent auditEvent,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WriteEvent(new
            {
                auditEvent.OccurredAtUtc,
                eventName = "authentication_result",
                auditEvent.Source,
                auditEvent.Login,
                auditEvent.AccountId,
                reason = auditEvent.Reason.ToString()
            });
            return ValueTask.CompletedTask;
        }
    }
}
