using ClassicEvolution.Gameplay.Items;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Characters;

namespace ClassicEvolution.World;

/// <summary>
/// Single-process GMTest world/session owner. Optional validated Twin City
/// collision supports cardinal steps, bounded peer views and opt-in test hits.
/// A successful entry owns one fenced character lease until that transport exits.
/// </summary>
public sealed record WorldEntry(Guid LeaseId, Guid CharacterId, Guid TransportSessionId,
    string Scene, int X, int Y, uint MapId = 0, string Mode = "static-gmtest-sandbox", string Name = "");

/// <summary>Server-validated single entry point; not a mutable player position.</summary>
public sealed record WorldEntryLocation(uint MapId, string Scene, int X, int Y, string Mode);

/// <summary>Bounded read-only collision view for an authenticated world lease.</summary>
public sealed record WorldPeer(Guid CharacterId, string Name, int X, int Y);
public enum WorldEntityKind { Npc, Monster }
public sealed record WorldEntity(uint Id, WorldEntityKind Kind, string Name, uint MapId, int X, int Y,
    int? Health = null, int? MaxHealth = null, GmtestMonsterResponse? Response = null);
// Presentation-only bounded counterattack cue; not player damage or production AI.
public sealed record GmtestMonsterResponse(int Sequence, int TargetX, int TargetY);
public sealed record GmtestMonsterHit(uint EntityId, int Damage, int Health, int MaxHealth, bool Defeated,
    long? ExperienceAwarded = null, long? TotalExperience = null, int? Level = null, TestGroundItem? Drop = null, long? Silver = null);
public sealed record GmtestNpcDialogue(uint EntityId, string Title, string Text);
public sealed record GmtestPlayerVitals(int Health, int MaxHealth, bool Defeated,
    Guid? DeathId = null, bool ReviveReady = false, bool TestMagicShieldActive = false, bool TestStigmaActive = false, bool TestStarOfAccuracyActive = false);
public sealed record GmtestMonsterAttack(uint EntityId, int Damage, int Health, bool Defeated);
public sealed record WorldPortal(int X, int Y, uint DestinationMapId, string DestinationScene);
public sealed record WorldViewport(int OriginX, int OriginY, int Size, string[] Rows,
    WorldPeer[] Peers, bool PeersTruncated, WorldEntity[] Entities, bool EntitiesTruncated,
    GmtestPlayerVitals? PlayerVitals = null, WorldPortal? Portal = null);

public sealed class WorldSessionRegistry
{
    public const string TestScene = "GMTest Sandbox";
    private readonly object _gate = new();
    private readonly Dictionary<Guid, WorldEntry> _byCharacter = new();
    private readonly HashSet<Guid> _outOfWorldTransitions = new();
    private readonly WorldEntryLocation _entryPoint;
    private readonly DMapFloor? _collision;
    private readonly DMapFloor? _annexCollision;
    private readonly WorldEntryLocation? _annexEntry;
    private readonly Func<Guid, CharacterWorldPosition?>? _readPosition;
    private readonly Action<Guid, CharacterWorldPosition>? _savePosition;
    private readonly WorldEntity[] _entities;
    private readonly bool _testCombat;
    public bool MarketScrollFixture { get; }
    public bool MarketTravelFixture { get; }
    public bool MarketHuntingFixture { get; }
    private readonly TimeSpan? _testSkillCooldown;
    private readonly int? _testRetainedCureHp;
    private readonly TimeSpan? _testMagicShieldDuration;
    private readonly Dictionary<Guid, long> _testMagicShields = new();
    private readonly TimeSpan? _testStigmaDuration;
    private readonly Dictionary<Guid,long> _testStigmas = new();
    private readonly TimeSpan? _testStarOfAccuracyDuration;
    private readonly Dictionary<Guid,long> _testAccuracyBuffs = new();
    private readonly Dictionary<Guid, long> _testSkillUses = new();
    private readonly long? _testKillExperience;
    private readonly Func<Guid, Guid, long, (int Level, long Experience)?>? _settleTestExperience;
    private Guid _testKillGrant = Guid.NewGuid();
    private Guid? _testKillRecipient;
    private readonly Func<TestDropIntent, TestGroundItem?>? _createTestDrop;
    private TestDropIntent? _pendingDrop;
    private readonly Func<TestDropIntent, long, TestCombinedReward?>? _settleCombined;
    private readonly bool _pheasantResponse;
    private readonly TimeSpan? _testRespawnDelay;
    private readonly TimeProvider _clock;
    private long? _testMonsterDeathTimestamp;
    private readonly TimeSpan? _testAttackInterval;
    private readonly int? _testChaseRadius;
    private readonly WorldEntity? _testMonsterHome;
    private Guid? _testMonsterTarget;
    private long _lastTestAttackTimestamp;
    // Test-only process lifetime health; disconnecting never restores HP.
    private readonly Dictionary<Guid, int> _testPlayerHealth = new();
    private readonly TimeSpan? _testReviveDelay;
    private readonly Dictionary<Guid, (Guid Id, long Timestamp)> _testDeaths = new();
    private const int TestPlayerHealth = 3;
    private const int TestMonsterDamage = 1;
    private const int TestPlayerLimit = 256;
    // Deliberately synthetic fixture values, NOT classic damage or health balance.
    private const int TestMonsterHealth = 3;
    private const int TestHitDamage = 1;
    public bool MovementEnabled => _collision is not null;
    private readonly int? _testJumpRadius;
    private readonly TimeSpan? _testJumpCooldown;
    private readonly Dictionary<Guid,long> _testJumpUses = new();
    public bool TestJumpEnabled => _testJumpRadius.HasValue;

    public WorldSessionRegistry(WorldEntryLocation? verifiedEntryPoint = null, DMapFloor? collision = null,
        bool enableTestEntities = false, bool enableTestCombat = false, bool enablePheasantPreview = false,
        bool enablePheasantResponse = false, TimeSpan? testRespawnDelay = null,
        TimeProvider? clock = null, TimeSpan? testAttackInterval = null,
        TimeSpan? testReviveDelay = null, int? testChaseRadius = null,
        long? testKillExperience = null, Func<Guid, Guid, long, (int Level, long Experience)?>? settleTestExperience = null,
        Func<TestDropIntent, TestGroundItem?>? createTestDrop = null,
        Func<TestDropIntent, long, TestCombinedReward?>? settleCombined = null, TimeSpan? testSkillCooldown = null, int? testJumpRadius = null, TimeSpan? testJumpCooldown = null, int? testRetainedCureHp = null, TimeSpan? testMagicShieldDuration = null, TimeSpan? testStigmaDuration = null, TimeSpan? testStarOfAccuracyDuration = null,
        Func<Guid, CharacterWorldPosition?>? readPosition = null,
        Action<Guid, CharacterWorldPosition>? savePosition = null, bool enableTrainingPortal = false, bool enableMarketScrollNpc = false, DMapFloor? marketTravelCollision = null, bool enableMarketHunting = false, bool enableMarketTestGuide = false)
    {
        _entryPoint = verifiedEntryPoint ??
            new WorldEntryLocation(0, TestScene, 0, 0, "static-gmtest-sandbox");
        MarketTravelFixture = marketTravelCollision is not null;
        MarketHuntingFixture = enableMarketHunting;
        if (enableMarketTestGuide && !MarketHuntingFixture)
            throw new ArgumentException("The Market travel Test Guide requires the combined hunting fixture.");
        if (enableMarketHunting && (!MarketTravelFixture || !enableTestEntities || !enableTestCombat ||
            !testKillExperience.HasValue || settleCombined is null || createTestDrop is not null || settleTestExperience is not null ||
            enablePheasantPreview || enablePheasantResponse || testChaseRadius.HasValue ||
            testMagicShieldDuration.HasValue || testStarOfAccuracyDuration.HasValue ||
            (testAttackInterval.HasValue || testReviveDelay.HasValue || testRetainedCureHp.HasValue || testStigmaDuration.HasValue) &&
            (!testAttackInterval.HasValue || !testReviveDelay.HasValue ||
             (!testRetainedCureHp.HasValue && !testStigmaDuration.HasValue))))
            throw new ArgumentException("Market hunting requires the existing stationary combined reward fixture; retained Cure/Stigma require explicit monster attacks and revive.");
        MarketScrollFixture = enableMarketScrollNpc || MarketTravelFixture;
        if (enableMarketScrollNpc && (collision is null ||
            _entryPoint != TwinCityWorldEntryLoader.ValidateMarketForGmtest(collision) ||
            enableTestEntities || enableTestCombat || createTestDrop is not null || settleCombined is not null ||
            readPosition is not null || savePosition is not null || enableTrainingPortal || testJumpRadius.HasValue))
            throw new ArgumentException("Market requires its isolated scroll-only GMTest fixture.");
        if (MarketTravelFixture && (enableMarketScrollNpc || collision is null ||
            _entryPoint != TwinCityWorldEntryLoader.ValidatePortalForGmtest(collision,TwinCityWorldEntryLoader.PortalX,TwinCityWorldEntryLoader.PortalY) ||
            (!MarketHuntingFixture && (enableTestEntities || enableTestCombat || createTestDrop is not null ||
                settleCombined is not null || testJumpRadius.HasValue)) ||
            readPosition is null || savePosition is null || enableTrainingPortal))
            throw new ArgumentException("Market travel requires its isolated persistent two-map fixture.");
        bool supportedMap = GmtestMaps.SupportsGroundItems(_entryPoint.MapId) || enableMarketScrollNpc;
        if (_entryPoint.MapId == 0 && _entryPoint.Scene != TestScene)
            throw new ArgumentException("Unknown world entry scene.");
        if (_entryPoint.X < 0 || _entryPoint.Y < 0 ||
            _entryPoint.MapId != 0 && !supportedMap)
            throw new ArgumentException("Invalid GMTest map entry point.");
        if (collision is not null && (!supportedMap ||
            !collision.IsTileAccessible(_entryPoint.X, _entryPoint.Y)))
            throw new ArgumentException("Movement requires a valid GMTest map entry.");
        _collision = collision;
        if ((readPosition is null) != (savePosition is null) || (savePosition is not null && collision is null))
            throw new ArgumentException("Position persistence requires both operations and verified collision.");
        _readPosition = readPosition;
        _savePosition = savePosition;
        if (enableTrainingPortal)
        {
            if (_entryPoint.MapId != GmtestMaps.TrainingGround || collision is null || savePosition is null ||
                _entryPoint.X != 5 || _entryPoint.Y != 5 ||
                !collision.IsTileAccessible(5, 4) || !collision.IsTileAccessible(5, 5) ||
                collision.Elevation(5, 4) != collision.Elevation(5, 5))
                throw new ArgumentException("Training portal requires the persistent Training Ground fixture.");
            _annexCollision = DMapFloor.CreateGmtestTrainingAnnex();
            _annexEntry = new(GmtestMaps.TrainingAnnex, "Training Annex", 8, 8, "gmtest-training-annex");
            if (!_annexCollision.IsTileAccessible(8, 7) || !_annexCollision.IsTileAccessible(8, 8) ||
                _annexCollision.Elevation(8, 7) != _annexCollision.Elevation(8, 8))
                throw new InvalidDataException("Invalid Training Annex portal geometry.");
        }
        if (marketTravelCollision is not null)
        {
            _annexCollision = marketTravelCollision;
            _annexEntry = TwinCityWorldEntryLoader.ValidateMarketTravelForGmtest(collision!,marketTravelCollision);
        }
        // Explicit bounded diagnostic fixture, not historical 5165 balance.
        if (testJumpRadius.HasValue != testJumpCooldown.HasValue ||
            testJumpRadius is int jumpRadius && (collision is null || jumpRadius is < 1 or > 10 ||
                testJumpCooldown < TimeSpan.FromMilliseconds(100) || testJumpCooldown > TimeSpan.FromSeconds(60)))
            throw new ArgumentException("Test jump requires collision and explicit bounded radius/cooldown.");
        _testJumpRadius = testJumpRadius;
        _testJumpCooldown = testJumpCooldown;
        // GMTest fixtures only: content-table style map/identity/position records.
        // No NPC scripts, combat, loot, occupation or production spawn rules.
        if (enableTestCombat && !enableTestEntities)
            throw new ArgumentException("Test combat requires enabled test entities.");
        _testCombat = enableTestCombat;
        if (testSkillCooldown is { } cooldown && (!enableTestCombat || cooldown < TimeSpan.FromSeconds(1) || cooldown > TimeSpan.FromSeconds(60)))
            throw new ArgumentException("Skill fixture requires combat and explicit cooldown.");
        _testSkillCooldown = testSkillCooldown;
        if (testRetainedCureHp is int heal && (heal is < 1 or > TestPlayerHealth ||
            !testSkillCooldown.HasValue || !testAttackInterval.HasValue || collision is null))
            throw new ArgumentException("Retained Cure fixture requires explicit HP, skill cooldown, collision and monster attacks.");
        _testRetainedCureHp = testRetainedCureHp;
        if (testMagicShieldDuration is { } shield && (shield < TimeSpan.FromSeconds(1) || shield > TimeSpan.FromSeconds(60) ||
            !testSkillCooldown.HasValue || !testAttackInterval.HasValue || collision is null))
            throw new ArgumentException("Test Magic Shield requires explicit duration, skill cooldown, collision and monster attacks.");
        _testMagicShieldDuration = testMagicShieldDuration;
        if (testStigmaDuration is { } stigma && (stigma < TimeSpan.FromSeconds(1) || stigma > TimeSpan.FromSeconds(60) ||
            !testSkillCooldown.HasValue || !testAttackInterval.HasValue || collision is null || !enableTestCombat))
            throw new ArgumentException("Test Stigma requires explicit duration, skill cooldown, collision and monster attacks.");
        _testStigmaDuration = testStigmaDuration;
        if (testStarOfAccuracyDuration is { } accuracy && (accuracy < TimeSpan.FromSeconds(1) || accuracy > TimeSpan.FromSeconds(60) ||
            !testSkillCooldown.HasValue || !testAttackInterval.HasValue || collision is null || !enableTestCombat))
            throw new ArgumentException("Test Star of Accuracy requires explicit duration, skill cooldown, collision and monster attacks.");
        _testStarOfAccuracyDuration = testStarOfAccuracyDuration;
        if (testKillExperience.HasValue != (settleTestExperience is not null || settleCombined is not null) ||
            (testKillExperience is long amount && (!enableTestCombat || amount is < 1 or > 100000)))
            throw new ArgumentException("Test kill EXP requires combat, an explicit amount, and a durable settlement owner.");
        _testKillExperience = testKillExperience;
        _settleTestExperience = settleTestExperience;
        if (createTestDrop is not null && (!enableTestCombat || testKillExperience.HasValue))
            throw new ArgumentException("Test drop requires combat and isolated loot-only settlement.");
        if (settleCombined is not null && (settleTestExperience is not null || createTestDrop is not null))
            throw new ArgumentException("Combined settlement cannot use separate reward writers.");
        _settleCombined = settleCombined;
        _createTestDrop = createTestDrop;
        if (enablePheasantPreview && (!enableTestEntities || !enableTestCombat))
            throw new ArgumentException("Pheasant preview requires enabled test combat and entities.");
        if (enablePheasantResponse && !enablePheasantPreview)
            throw new ArgumentException("Pheasant response requires the Pheasant preview.");
        _pheasantResponse = enablePheasantResponse;
        if (testRespawnDelay is { } delay && (!enableTestCombat || delay < TimeSpan.FromSeconds(1) || delay > TimeSpan.FromMinutes(10)))
            throw new ArgumentException("Test respawn requires combat and an explicit delay of 1 to 600 seconds.");
        _testRespawnDelay = testRespawnDelay;
        _clock = clock ?? TimeProvider.System;
        if (testAttackInterval is { } interval && (!enableTestCombat ||
            interval < TimeSpan.FromSeconds(1) || interval > TimeSpan.FromMinutes(10)))
            throw new ArgumentException("Test monster attacks require combat and an explicit interval of 1 to 600 seconds.");
        _testAttackInterval = testAttackInterval;
        _lastTestAttackTimestamp = _clock.GetTimestamp();
        _entities = MarketTravelFixture
            ? [new(TwinCityWorldEntryLoader.ConductressId,WorldEntityKind.Npc,"Conductress",GmtestMaps.TwinCity,
                    TwinCityWorldEntryLoader.ConductressX,TwinCityWorldEntryLoader.ConductressY),
                new(TwinCityWorldEntryLoader.MarketControllerId,WorldEntityKind.Npc,"Market Controller",TwinCityWorldEntryLoader.MarketMapId,
                    TwinCityWorldEntryLoader.MarketControllerX,TwinCityWorldEntryLoader.MarketControllerY),
                new(TwinCityWorldEntryLoader.MarketScrollNpcId,WorldEntityKind.Npc,"Millionaire Lee",TwinCityWorldEntryLoader.MarketMapId,
                    TwinCityWorldEntryLoader.MarketTravelLeeX,TwinCityWorldEntryLoader.MarketTravelLeeY)]
            : MarketScrollFixture
            ? [new(TwinCityWorldEntryLoader.MarketScrollNpcId,WorldEntityKind.Npc,"Millionaire Lee",
                TwinCityWorldEntryLoader.MarketMapId,TwinCityWorldEntryLoader.MarketNpcX,TwinCityWorldEntryLoader.MarketNpcY)]
            : enableTestEntities ? BuildTestEntities(enablePheasantPreview) : [];
        if (MarketHuntingFixture)
            _entities = _entities.Concat(BuildTestEntities(false)
                .Where(e => enableMarketTestGuide || e.Kind == WorldEntityKind.Monster)).ToArray();
        if (testReviveDelay is { } revive && (!_testAttackInterval.HasValue ||
            revive < TimeSpan.FromSeconds(1) || revive > TimeSpan.FromMinutes(10) ||
            _entities.Any(e => e.Kind == WorldEntityKind.Monster &&
                Math.Abs(e.X - _entryPoint.X) + Math.Abs(e.Y - _entryPoint.Y) <= 1)))
            throw new ArgumentException("Test revive requires monster AI, 1 to 600 test seconds, and a safe entry tile.");
        _testReviveDelay = testReviveDelay;
        _testMonsterHome = _entities.FirstOrDefault(e => e.Kind == WorldEntityKind.Monster);
        if (testChaseRadius is int radius && (!_testAttackInterval.HasValue || _testMonsterHome is null ||
            radius is < 2 or > 8 || Distance(_testMonsterHome.X, _testMonsterHome.Y, _entryPoint.X, _entryPoint.Y) <= 1))
            throw new ArgumentException("Test chase requires monster AI, safe home, and a radius of 2 to 8 tiles.");
        _testChaseRadius = testChaseRadius;
    }

    private WorldEntryLocation? LocationFor(uint mapId) =>
        mapId == _entryPoint.MapId ? _entryPoint : _annexEntry?.MapId == mapId ? _annexEntry : null;

    private DMapFloor? CollisionFor(uint mapId) =>
        mapId == _entryPoint.MapId ? _collision : _annexEntry?.MapId == mapId ? _annexCollision : null;

    private WorldPortal? PortalFor(uint mapId) => _annexEntry is null ? null : mapId switch
    {
        GmtestMaps.TrainingGround => new(5, 4, _annexEntry.MapId, _annexEntry.Scene),
        GmtestMaps.TrainingAnnex => new(8, 7, _entryPoint.MapId, _entryPoint.Scene),
        _ => null
    };

    private WorldEntity[] BuildTestEntities(bool pheasantPreview)
    {
        if (_collision is null)
            throw new ArgumentException("Test entities require GMTest map collision.");
        var positions = new List<(int X, int Y)>();
        // Pick two distinct accessible positions near the attested entry. These
        // are test-fixture positions, not canonical Conquer spawn coordinates.
        foreach (var offset in new (int X, int Y)[] { (2, 0), (0, 2), (-2, 0), (0, -2),
            (2, 2), (-2, 2), (2, -2), (-2, -2), (1, 0), (0, 1), (-1, 0), (0, -1) })
        {
            int x = _entryPoint.X + offset.X, y = _entryPoint.Y + offset.Y;
            if (_collision.IsTileAccessible(x, y) &&
                _collision.Elevation(x, y) == _collision.Elevation(_entryPoint.X, _entryPoint.Y))
                positions.Add((x, y));
            if (positions.Count == 2) break;
        }
        if (positions.Count != 2)
            throw new InvalidOperationException("No two accessible GMTest entity positions.");
        return [
            new(1, WorldEntityKind.Npc, "Test Guide", _entryPoint.MapId, positions[0].X, positions[0].Y),
            new(2, WorldEntityKind.Monster, pheasantPreview ? "Pheasant (Test)" : "Test Monster", _entryPoint.MapId, positions[1].X, positions[1].Y,
                _testCombat ? TestMonsterHealth : null, _testCombat ? TestMonsterHealth : null)
        ];
    }

    public bool TryEnter(Guid characterId, Guid transportSessionId, out WorldEntry? entry,
        string name = "")
    {
        if (characterId == Guid.Empty || transportSessionId == Guid.Empty)
            throw new ArgumentException("Character and transport session IDs are required.");
        lock (_gate)
        {
            if (_byCharacter.ContainsKey(characterId) || _outOfWorldTransitions.Contains(characterId))
            {
                entry = null;
                return false;
            }
            var saved = _readPosition?.Invoke(characterId);
            var savedLocation = saved is null ? null : LocationFor(saved.MapId);
            bool usable = saved is not null && savedLocation is not null &&
                CollisionFor(saved.MapId)?.IsTileAccessible(saved.X, saved.Y) == true;
            var location = usable ? savedLocation! : _entryPoint;
            if (_testAttackInterval.HasValue && !_testPlayerHealth.ContainsKey(characterId))
            {
                if (_testPlayerHealth.Count >= TestPlayerLimit) { entry = null; return false; }
                _testPlayerHealth.Add(characterId, TestPlayerHealth);
            }
            entry = new WorldEntry(Guid.CreateVersion7(), characterId,
                transportSessionId, location.Scene, usable ? saved!.X : location.X, usable ? saved!.Y : location.Y,
                location.MapId, location.Mode, name);
            _byCharacter.Add(characterId, entry);
            return true;
        }
    }

    // Reserve an out-of-world transition across the asynchronous durable write.
    // Entry and transitions share the same gate; no lock is held during database I/O.
    public async Task<T?> TryRunOutOfWorldAsync<T>(Guid characterId, Func<Task<T?>> operation)
        where T : class
    {
        lock (_gate)
        {
            if (characterId == Guid.Empty || _byCharacter.ContainsKey(characterId) ||
                !_outOfWorldTransitions.Add(characterId))
                return null;
        }
        try { return await operation(); }
        finally
        {
            lock (_gate) _outOfWorldTransitions.Remove(characterId);
        }
    }

    // Reserve the same lease gate across the database
    // transaction. Temporarily removing the lease prevents all old world actions.
    // A denied/failed transaction restores the exact lease; success leaves World.
    public uint ScrollNpcId => MarketScrollFixture ? TwinCityWorldEntryLoader.MarketScrollNpcId : 1u;
    public bool SupportsTestScrollConversion => _collision is not null &&
        _entities.Any(e=>e.Id==ScrollNpcId && e.Kind==WorldEntityKind.Npc);
    public bool SupportsTestGuide => _collision is not null &&
        _entities.Any(e => e.Id == 1 && e.Kind == WorldEntityKind.Npc);

    public async Task<T?> TryRunAtTestGuideAsync<T>(WorldEntry? lease, Func<Task<T?>> operation)
        where T : class
    {
        WorldEntry current;
        lock (_gate)
        {
            if (!SupportsTestGuide || lease is null ||
                GetTestNpcDialogue(lease, 1) is null ||
                !_byCharacter.TryGetValue(lease.CharacterId, out var resolved) ||
                !_outOfWorldTransitions.Add(lease.CharacterId))
                return null;
            current = resolved;
            _byCharacter.Remove(current.CharacterId);
        }
        T? result = null;
        try
        {
            result = await operation();
            return result;
        }
        finally
        {
            lock (_gate)
            {
                if (result is null) _byCharacter.Add(current.CharacterId, current);
                _outOfWorldTransitions.Remove(current.CharacterId);
            }
        }
    }

    public bool IsCurrent(WorldEntry? entry)
    {
        if (entry is null) return false;
        lock (_gate)
            return _byCharacter.TryGetValue(entry.CharacterId, out var current)
                && current.LeaseId == entry.LeaseId
                && current.TransportSessionId == entry.TransportSessionId;
    }

    // The lease is the authority; neither the browser nor an old coordinate
    // snapshot can choose another character or overwrite the current position.
    public bool TryMove(WorldEntry? lease, string? direction, out WorldEntry? moved)
    {
        moved = null;
        lock (_gate)
        {
            if (_collision is null || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId, out var current) ||
                current.LeaseId != lease.LeaseId ||
                current.TransportSessionId != lease.TransportSessionId)
                return false;
            if (IsTestPlayerDefeated(current.CharacterId)) return false;
            (int dx, int dy) = direction switch
            {
                "north" => (0, -1), "south" => (0, 1),
                "west" => (-1, 0), "east" => (1, 0),
                _ => (0, 0)
            };
            if (dx == 0 && dy == 0) return false;
            int x = current.X + dx, y = current.Y + dy;
            // Conservative GMTest-only gate: no diagonal, elevation change,
            // teleport or speed/Old Jump balance claim.
            var floor = CollisionFor(current.MapId);
            if (floor is null || !floor.IsTileAccessible(x, y) ||
                floor.Elevation(x, y) != floor.Elevation(current.X, current.Y))
                return false;
            moved = current with { X = x, Y = y };
            // A portal is activated by an accepted cardinal step onto its
            // server-owned source tile, never by client-supplied coordinates.
            if (PortalFor(current.MapId) is { } portal && portal.X == x && portal.Y == y)
            {
                var destination = LocationFor(portal.DestinationMapId);
                if (destination is null || !TryBuildMapTransition(current,destination,destination.X,destination.Y,out moved))
                { moved = null; return false; }
            }
            SaveAndPublishPosition(moved!);
            return true;
        }
    }

    // Reuse the same fenced map transition for existing walking portals and
    // the explicit NPC-authorized route. Coordinates never come from a client.
    private bool TryBuildMapTransition(WorldEntry current,WorldEntryLocation destination,int x,int y,out WorldEntry? moved)
    {
        moved=null;
        if(CollisionFor(destination.MapId)?.IsTileAccessible(x,y)!=true) return false;
        moved=current with { LeaseId=Guid.CreateVersion7(),MapId=destination.MapId,
            Scene=destination.Scene,Mode=destination.Mode,X=x,Y=y };
        return true;
    }

    public string? TravelDestination(uint npcId) => !MarketTravelFixture ? null : npcId switch
    {
        TwinCityWorldEntryLoader.ConductressId => "Market",
        TwinCityWorldEntryLoader.MarketControllerId => "Twin City",
        _ => null
    };

    public bool TryTravelNpc(WorldEntry? lease,uint npcId,out WorldEntry? moved)
    {
        moved=null;
        lock(_gate)
        {
            if(TravelDestination(npcId) is null || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId,out var current) ||
                GetTestNpcDialogue(lease,npcId) is null) return false;
            bool toMarket=npcId==TwinCityWorldEntryLoader.ConductressId;
            var target=toMarket?_annexEntry:_entryPoint;
            if(target is null || !TryBuildMapTransition(current,target,
                toMarket?target.X:TwinCityWorldEntryLoader.TwinReturnX,
                toMarket?target.Y:TwinCityWorldEntryLoader.TwinReturnY,out moved)) return false;
            SaveAndPublishPosition(moved!);
            return true;
        }
    }

    // Test-only jump gate: server-owned origin and lease, safe same-elevation
    // corridor and landing. Neither range metric nor timing claims 5165 parity.
    public bool TryTestJump(WorldEntry? lease, int x, int y, out WorldEntry? jumped)
    {
        jumped = null;
        lock (_gate)
        {
            if (_collision is null || _testJumpRadius is not int radius ||
                _testJumpCooldown is not TimeSpan cooldown || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId, out var current) ||
                current.LeaseId != lease.LeaseId || current.TransportSessionId != lease.TransportSessionId ||
                IsTestPlayerDefeated(current.CharacterId))
                return false;
            var floor = CollisionFor(current.MapId);
            if (floor is null || x < 0 || y < 0 || x >= floor.Width || y >= floor.Height ||
                PortalFor(current.MapId) is { } portal && portal.X == x && portal.Y == y)
                return false;
            int dx = Math.Abs(x-current.X), dy = Math.Abs(y-current.Y);
            if (Math.Max(dx,dy) > radius || dx+dy == 0) return false;
            if (_testJumpUses.TryGetValue(current.CharacterId, out long last))
            {
                if (_clock.GetElapsedTime(last) < cooldown) return false;
            }
            else if (_testJumpUses.Count >= TestPlayerLimit) return false;
            bool Open(int px, int py) => floor.IsTileAccessible(px,py) &&
                floor.Elevation(px,py) == floor.Elevation(current.X,current.Y);
            // Conservative diagnostic corridor: no wall crossings or corner cutting.
            int cx=current.X, cy=current.Y, sx=Math.Sign(x-cx), sy=Math.Sign(y-cy), error=dx-dy;
            while(cx!=x || cy!=y)
            {
                int nx=cx, ny=cy, twice=2*error;
                if(twice > -dy) { error-=dy; nx+=sx; }
                if(twice < dx) { error+=dx; ny+=sy; }
                if(!Open(nx,ny) || (nx!=cx && ny!=cy && (!Open(nx,cy) || !Open(cx,ny)))) return false;
                cx=nx; cy=ny;
            }
            jumped=current with { X=x,Y=y };
            SaveAndPublishPosition(jumped);
            _testJumpUses[current.CharacterId]=_clock.GetTimestamp();
            return true;
        }
    }

    // The existing World lock fences disconnect and concurrent commands until
    // the character owner commits. A failed write leaves the published tile intact.
    private void SaveAndPublishPosition(WorldEntry entry)
    {
        _savePosition?.Invoke(entry.CharacterId, new(entry.MapId, entry.X, entry.Y));
        _byCharacter[entry.CharacterId] = entry;
    }

    // Project the existing collision owner, not a second map or movement engine.
    // Align the window to eight-cell chunks so adjacent moves usually move the
    // marker within the same view. This size is UI-only, not a gameplay radius.
    public WorldViewport? GetViewport(WorldEntry? lease)
    {
        const int size = 21;
        lock (_gate)
        {
            if (_collision is null || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId, out var current) ||
                current.LeaseId != lease.LeaseId ||
                current.TransportSessionId != lease.TransportSessionId)
                return null;
            var floor = CollisionFor(current.MapId);
            if (floor is null) return null;
            int originX = current.X / 8 * 8 - 6, originY = current.Y / 8 * 8 - 6;
            var rows = new string[size];
            for (int y = 0; y < size; y++)
            {
                var row = new char[size];
                for (int x = 0; x < size; x++)
                {
                    int tx = originX + x, ty = originY + y;
                    row[x] = tx < 0 || ty < 0 || tx >= floor.Width || ty >= floor.Height
                        ? ' ' : !floor.IsTileAccessible(tx, ty) ? '#' : '.';
                }
                rows[y] = new string(row);
            }
            // Only active leases within the existing UI viewport; no account IDs,
            // transport IDs, or off-screen characters. The cap bounds response size.
            const int peerLimit = 16;
            var peers = _byCharacter.Values
                .Where(p => p.CharacterId != current.CharacterId && p.MapId == current.MapId &&
                    p.X >= originX && p.X < originX + size &&
                    p.Y >= originY && p.Y < originY + size)
                .OrderBy(p => p.CharacterId).Take(peerLimit + 1)
                .Select(p => new WorldPeer(p.CharacterId, p.Name, p.X, p.Y)).ToArray();
            RefreshTestMonsterUnderLock();
            const int entityLimit = 16;
            var entities = _entities.Where(e => e.MapId == current.MapId &&
                e.X >= originX && e.X < originX + size &&
                e.Y >= originY && e.Y < originY + size)
                .OrderBy(e => e.Id).Take(entityLimit + 1).ToArray();
            return new WorldViewport(originX, originY, size, rows,
                peers.Take(peerLimit).ToArray(), peers.Length > peerLimit,
                entities.Take(entityLimit).ToArray(), entities.Length > entityLimit,
                (!MarketHuntingFixture || current.MapId == GmtestMaps.TwinCity) &&
                _testPlayerHealth.TryGetValue(current.CharacterId, out int hp)
                    ? ProjectTestVitals(current.CharacterId, hp) : null,
                PortalFor(current.MapId) is { } portal && portal.X >= originX && portal.X < originX + size &&
                    portal.Y >= originY && portal.Y < originY + size ? portal : null);
        }
    }

    // Keep the authoritative lease, alive state, distance and elevation gate
    // stable until the central item owner has completed the transaction.
    public TestInventoryItem? TryTestPickup(WorldEntry? lease, Guid itemId,
        Func<Guid, Guid, uint, Func<int, int, bool>, TestInventoryItem?> pickup)
    {
        lock (_gate)
        {
            if ((_createTestDrop is null && _settleCombined is null) || _collision is null || itemId == Guid.Empty || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId, out var current) ||
                current.LeaseId != lease.LeaseId || current.TransportSessionId != lease.TransportSessionId ||
                IsTestPlayerDefeated(current.CharacterId)) return null;
            var floor = CollisionFor(current.MapId);
            if (floor is null || !GmtestMaps.SupportsGroundItems(current.MapId)) return null;
            return pickup(current.CharacterId, itemId, current.MapId, (x, y) =>
                floor.IsTileAccessible(x, y) && Distance(current.X, current.Y, x, y) <= 1 &&
                floor.Elevation(x, y) == floor.Elevation(current.X, current.Y));
        }
    }

    public TestEquipmentMove? TryTestEquipmentMove(WorldEntry? lease, Guid itemId,
        Func<Guid, Guid, TestEquipmentMove?> move)
    {
        lock (_gate)
        {
            if ((_createTestDrop is null && _settleCombined is null) || itemId == Guid.Empty || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId, out var current) ||
                current.LeaseId != lease.LeaseId || current.TransportSessionId != lease.TransportSessionId ||
                IsTestPlayerDefeated(current.CharacterId)) return null;
            return move(current.CharacterId, itemId);
        }
    }

    // Same World lock protects current living lease and nearby interaction.
    public T? TryTestStorageOperation<T>(WorldEntry? lease, Guid? nearbyPeer, bool atGuide,
        Func<Guid,T?> operation, bool scrollConversion = false) where T : class
    {
        lock (_gate)
        {
            if ((scrollConversion ? !SupportsTestScrollConversion :
                (_createTestDrop is null && _settleCombined is null)) || _collision is null || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId,out var current) ||
                current.LeaseId != lease.LeaseId || current.TransportSessionId != lease.TransportSessionId ||
                IsTestPlayerDefeated(current.CharacterId)) return null;
            var floor = CollisionFor(current.MapId);
            if (floor is null || (scrollConversion || atGuide) && GetTestNpcDialogue(current,scrollConversion ? ScrollNpcId : 1u) is null) return null;
            if (nearbyPeer is Guid peer &&
                (peer == current.CharacterId || !_byCharacter.TryGetValue(peer,out var target) ||
                 target.MapId != current.MapId || IsTestPlayerDefeated(peer) ||
                 Distance(target.X,target.Y,current.X,current.Y)>1 ||
                 floor.Elevation(target.X,target.Y)!=floor.Elevation(current.X,current.Y))) return null;
            return operation(current.CharacterId);
        }
    }

    // Read-only GMTest interaction. Resolve the current position and the target
    // under the same World lock; never trust coordinates or identity from the browser.
    public GmtestNpcDialogue? GetTestNpcDialogue(WorldEntry? lease, uint entityId)
    {
        lock (_gate)
        {
            if (_collision is null || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId, out var current) ||
                current.LeaseId != lease.LeaseId ||
                current.TransportSessionId != lease.TransportSessionId)
                return null;
            if (IsTestPlayerDefeated(current.CharacterId)) return null;
            var npc = _entities.FirstOrDefault(e => e.Id == entityId &&
                e.Kind == WorldEntityKind.Npc && e.MapId == current.MapId);
            // Same tile or one cardinal step only, for this test fixture.
            // This is not an approved production NPC interaction distance.
            var floor=CollisionFor(current.MapId);
            if (npc is null || floor is null || Math.Abs(current.X - npc.X) + Math.Abs(current.Y - npc.Y) > 1 ||
                floor.Elevation(current.X, current.Y) != floor.Elevation(npc.X, npc.Y))
                return null;
            string? destination=TravelDestination(npc.Id);
            return new GmtestNpcDialogue(npc.Id,npc.Name,destination is not null
                ? $"Travel to {destination}. Private GMTest route; no production travel fee is configured."
                : MarketScrollFixture && npc.Id==ScrollNpcId
                    ? "Pack ten Meteors or DragonBalls into a scroll, or unpack a scroll into ten items. Inventory only."
                    : $"Welcome to {current.Scene}! This is a private GMTest dialogue. Move around and explore the test area.");
        }
    }

    // World owns the shared entity state and its lock. The existing Gameplay
    // damage application owns the health transition. No client-supplied damage,
    // position, rewards or player health are accepted.
    public bool TestSkillEnabled => _testSkillCooldown.HasValue;
    public bool TestRetainedCureEnabled => _testRetainedCureHp.HasValue;
    public bool TestRetainedMagicShieldEnabled => _testMagicShieldDuration.HasValue;
    public bool TestRetainedStigmaEnabled => _testStigmaDuration.HasValue;

    // Diagnostic +1 hit only; production damage formulas remain under review.
    private bool HasTestStigma(Guid characterId)
    {
        if (_testStigmaDuration is not { } duration || !_testStigmas.TryGetValue(characterId,out long start)) return false;
        if (_clock.GetElapsedTime(start) < duration) return true;
        _testStigmas.Remove(characterId);
        return false;
    }

    public GmtestPlayerVitals? TryTestRetainedStigma(WorldEntry? lease,bool authorized)
    {
        lock (_gate)
        {
            if (!authorized || !TestRetainedStigmaEnabled || _testSkillCooldown is not { } cooldown ||
                lease is null || !IsCurrent(lease) ||
                (MarketHuntingFixture && _byCharacter[lease.CharacterId].MapId != GmtestMaps.TwinCity) ||
                !_testPlayerHealth.TryGetValue(lease.CharacterId,out int hp) || hp<=0 ||
                HasTestStigma(lease.CharacterId)) return null;
            if (_testSkillUses.TryGetValue(lease.CharacterId,out long last))
            {
                if (_clock.GetElapsedTime(last)<cooldown) return null;
            }
            else if (_testSkillUses.Count>=TestPlayerLimit) return null;
            long now=_clock.GetTimestamp();
            _testStigmas[lease.CharacterId]=now;
            _testSkillUses[lease.CharacterId]=now;
            return ProjectTestVitals(lease.CharacterId,hp);
        }
    }

    public bool TestRetainedStarOfAccuracyEnabled => _testStarOfAccuracyDuration.HasValue;

    // Diagnostic accuracy buff only; production hit probability remains under review.
    private bool HasTestStarOfAccuracy(Guid characterId)
    {
        if (_testStarOfAccuracyDuration is not { } duration || !_testAccuracyBuffs.TryGetValue(characterId,out long start)) return false;
        if (_clock.GetElapsedTime(start) < duration) return true;
        _testAccuracyBuffs.Remove(characterId);
        return false;
    }

    public GmtestPlayerVitals? TryTestRetainedStarOfAccuracy(WorldEntry? lease,bool authorized)
    {
        lock (_gate)
        {
            if (!authorized || !TestRetainedStarOfAccuracyEnabled || _testSkillCooldown is not { } cooldown ||
                lease is null || !IsCurrent(lease) ||
                !_testPlayerHealth.TryGetValue(lease.CharacterId,out int hp) || hp<=0 ||
                HasTestStarOfAccuracy(lease.CharacterId)) return null;
            if (_testSkillUses.TryGetValue(lease.CharacterId,out long last))
            {
                if (_clock.GetElapsedTime(last)<cooldown) return null;
            }
            else if (_testSkillUses.Count>=TestPlayerLimit) return null;
            long now=_clock.GetTimestamp();
            _testAccuracyBuffs[lease.CharacterId]=now;
            _testSkillUses[lease.CharacterId]=now;
            return ProjectTestVitals(lease.CharacterId,hp);
        }
    }

    // Diagnostic one-hit shield only, not a historical defense formula.
    // Duration and cooldown use the existing authoritative monotonic clock.
    private bool HasTestMagicShield(Guid characterId)
    {
        if (_testMagicShieldDuration is not { } duration ||
            !_testMagicShields.TryGetValue(characterId, out long start)) return false;
        if (_clock.GetElapsedTime(start) < duration) return true;
        _testMagicShields.Remove(characterId);
        return false;
    }

    public GmtestPlayerVitals? TryTestRetainedMagicShield(WorldEntry? lease, bool authorized)
    {
        lock (_gate)
        {
            if (!authorized || !TestRetainedMagicShieldEnabled || _testSkillCooldown is not { } cooldown ||
                lease is null || !IsCurrent(lease) ||
                !_testPlayerHealth.TryGetValue(lease.CharacterId, out int hp) || hp <= 0 ||
                HasTestMagicShield(lease.CharacterId)) return null;
            if (_testSkillUses.TryGetValue(lease.CharacterId, out long last))
            {
                if (_clock.GetElapsedTime(last) < cooldown) return null;
            }
            else if (_testSkillUses.Count >= TestPlayerLimit) return null;
            long now = _clock.GetTimestamp();
            _testMagicShields[lease.CharacterId] = now;
            _testSkillUses[lease.CharacterId] = now;
            return ProjectTestVitals(lease.CharacterId, hp);
        }
    }

    // Same vitals and cooldown owner as existing GMTest combat. Authorization
    // is a server-side durable read, never a request field. Self target only.
    public GmtestPlayerVitals? TryTestRetainedCure(WorldEntry? lease, bool authorized)
    {
        lock (_gate)
        {
            if (!authorized || _testRetainedCureHp is not int heal ||
                _testSkillCooldown is not { } cooldown || !IsCurrent(lease) ||
                lease is null || (MarketHuntingFixture && _byCharacter[lease.CharacterId].MapId != GmtestMaps.TwinCity) ||
                !_testPlayerHealth.TryGetValue(lease.CharacterId, out int hp) ||
                hp <= 0 || hp >= TestPlayerHealth) return null;
            if (_testSkillUses.TryGetValue(lease.CharacterId, out long last))
            {
                if (_clock.GetElapsedTime(last) < cooldown) return null;
            }
            else if (_testSkillUses.Count >= TestPlayerLimit) return null;
            int restored = Math.Min(TestPlayerHealth, hp + heal);
            _testPlayerHealth[lease.CharacterId] = restored;
            _testSkillUses[lease.CharacterId] = _clock.GetTimestamp();
            return ProjectTestVitals(lease.CharacterId, restored);
        }
    }

    // Synthetic active skill exercises the same authoritative attack and reward path.
    // No classic skill ID, mana, damage formula or class rule is implied.
    public GmtestMonsterHit? TryTestSkill(WorldEntry? lease, uint entityId)
    {
        lock (_gate)
        {
            if (_testSkillCooldown is not { } cooldown || lease is null) return null;
            if (_testSkillUses.TryGetValue(lease.CharacterId, out long last))
            {
                if (_clock.GetElapsedTime(last) < cooldown) return null;
            }
            else if (_testSkillUses.Count >= TestPlayerLimit) return null;
            var hit = TryTestMonsterHit(lease, entityId, isBasicAttack: false);
            if (hit is not null) _testSkillUses[lease.CharacterId] = _clock.GetTimestamp();
            return hit;
        }
    }

    public GmtestMonsterHit? TryTestMonsterHit(WorldEntry? lease, uint entityId) =>
        TryTestMonsterHit(lease, entityId, isBasicAttack: true);

    private GmtestMonsterHit? TryTestMonsterHit(WorldEntry? lease, uint entityId, bool isBasicAttack)
    {
        lock (_gate)
        {
            if (!_testCombat || _collision is null || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId, out var current) ||
                current.LeaseId != lease.LeaseId ||
                current.TransportSessionId != lease.TransportSessionId)
                return null;
            if (IsTestPlayerDefeated(current.CharacterId)) return null;
            RefreshTestMonsterUnderLock();
            int index = Array.FindIndex(_entities, e => e.Id == entityId &&
                e.Kind == WorldEntityKind.Monster && e.MapId == current.MapId);
            if (index < 0) return null;
            var monster = _entities[index];
            if (monster.Health is not int hp || hp <= 0 || monster.MaxHealth is not int max ||
                Math.Abs(current.X - monster.X) + Math.Abs(current.Y - monster.Y) > 1 ||
                _collision.Elevation(current.X, current.Y) != _collision.Elevation(monster.X, monster.Y))
                return null;
            // Explicit opt-in fixture: a valid unbuffed basic attack misses without mutation or rewards.
            // Never alters range, elevation, skill attacks or the default combat path.
            if (isBasicAttack && TestRetainedStarOfAccuracyEnabled && !HasTestStarOfAccuracy(current.CharacterId))
                return new GmtestMonsterHit(monster.Id, 0, hp, max, false);
            int remaining = DamageApplication.ApplyPrecomputedHit(hp, TestHitDamage + (HasTestStigma(current.CharacterId) ? 1 : 0));
            (int Level, long Experience)? progress = null;
            TestGroundItem? drop = null;
            long? silver = null;
            if (remaining == 0 && _settleCombined is not null && _testKillExperience is long combinedAmount)
            {
                _pendingDrop ??= new TestDropIntent(_testKillGrant, current.CharacterId, monster.MapId, monster.X, monster.Y);
                if (_pendingDrop.CharacterId != current.CharacterId) return null;
                var settled = _settleCombined(_pendingDrop, combinedAmount);
                if (settled is null) return null;
                progress = (settled.Level, settled.Experience);
                drop = settled.Drop;
                silver = settled.Silver;
            }
            else if (remaining == 0 && _testKillExperience is long amount)
            {
                // Reserve one recipient before attempting persistence. On an ambiguous
                // database failure retry the same identity, never grant to a second killer.
                _testKillRecipient ??= current.CharacterId;
                if (_testKillRecipient != current.CharacterId) return null;
                progress = _settleTestExperience!(_testKillGrant, current.CharacterId, amount);
                if (!progress.HasValue) return null; // fail closed; no death acknowledged
            }
            if (remaining == 0 && _createTestDrop is not null)
            {
                _pendingDrop ??= new TestDropIntent(_testKillGrant, current.CharacterId, monster.MapId, monster.X, monster.Y);
                if (_pendingDrop.CharacterId != current.CharacterId) return null;
                drop = _createTestDrop(_pendingDrop);
                if (drop is null) return null;
            }
            // A surviving Pheasant responds once per accepted hit. The bounded sequence
            // is derived from authoritative HP; invalid or lethal hits emit no cue.
            var response = _pheasantResponse && remaining > 0
                ? new GmtestMonsterResponse(max - remaining, current.X, current.Y) : null;
            _entities[index] = monster with { Health = remaining, Response = response };
            if (remaining == 0)
            {
                _testMonsterTarget = null;
                if (_testRespawnDelay.HasValue) _testMonsterDeathTimestamp = _clock.GetTimestamp();
            }
            return new GmtestMonsterHit(monster.Id, hp - remaining, remaining, max, remaining == 0,
                progress.HasValue ? _testKillExperience : null, progress?.Experience, progress?.Level, drop, silver);
        }
    }

    // Materialize a due respawn only on authoritative world access, under the
    // existing lock. No client clock or client command can shorten the delay.
    // A fresh entity ID fences delayed attacks against the previous incarnation.
    private void RefreshTestMonsterUnderLock()
    {
        if (_testRespawnDelay is not { } delay || _testMonsterDeathTimestamp is not long death ||
            _clock.GetElapsedTime(death) < delay)
            return;
        int index = Array.FindIndex(_entities, e => e.Kind == WorldEntityKind.Monster && e.Health == 0);
        if (index < 0) return;
        var dead = _entities[index];
        // Fail closed rather than wrap and reuse an old ID.
        if (dead.Id == uint.MaxValue || dead.MaxHealth is not int maximum) return;
        _entities[index] = dead with { Id = dead.Id + 1, Health = maximum, Response = null,
            X = _testMonsterHome!.X, Y = _testMonsterHome.Y };
        _testMonsterTarget = null;
        _testMonsterDeathTimestamp = null;
        _testKillGrant = Guid.NewGuid();
        _testKillRecipient = null;
        _pendingDrop = null;
        _lastTestAttackTimestamp = _clock.GetTimestamp();
    }

    private bool IsTestPlayerDefeated(Guid characterId) =>
        _testPlayerHealth.TryGetValue(characterId, out int hp) && hp == 0;

    // Called by the existing server clock. One attack or cardinal move per interval;
    // chase is opt-in, and the original stationary fixture stays unchanged.
    public GmtestMonsterAttack? TickTestMonsterAi()
    {
        lock (_gate)
        {
            if (_testAttackInterval is not { } interval || _collision is null) return null;
            RefreshTestMonsterUnderLock();
            if (_clock.GetElapsedTime(_lastTestAttackTimestamp) < interval) return null;
            _lastTestAttackTimestamp = _clock.GetTimestamp(); // no catch-up burst
            var monster = _entities.FirstOrDefault(e => e.Kind == WorldEntityKind.Monster && e.Health > 0);
            if (monster is null) return null;
            if (_pendingDrop is not null) return null; // freeze until reserved lethal settlement succeeds
            var target = _testChaseRadius is int radius
                ? SelectTestChaseTarget(monster, radius)
                : _byCharacter.Values
                    .Where(p => p.MapId == monster.MapId && !IsTestPlayerDefeated(p.CharacterId) &&
                        Distance(p.X, p.Y, monster.X, monster.Y) <= 1 &&
                        _collision.Elevation(p.X, p.Y) == _collision.Elevation(monster.X, monster.Y))
                    .OrderBy(p => Distance(p.X, p.Y, monster.X, monster.Y))
                    .ThenBy(p => p.CharacterId).FirstOrDefault();
            if (_testChaseRadius is int leash)
            {
                if (target is null)
                {
                    StepTestMonster(monster, null, leash);
                    return null;
                }
                if (Distance(target.X, target.Y, monster.X, monster.Y) > 1)
                {
                    StepTestMonster(monster, target, leash);
                    return null;
                }
            }
            if (target is null) return null;
            int hp = _testPlayerHealth[target.CharacterId];
            bool absorbed = HasTestMagicShield(target.CharacterId);
            if (absorbed) _testMagicShields.Remove(target.CharacterId);
            int remaining = absorbed ? hp : DamageApplication.ApplyPrecomputedHit(hp, TestMonsterDamage);
            _testPlayerHealth[target.CharacterId] = remaining;
            if (remaining == 0)
            {
                _testStigmas.Remove(target.CharacterId);
                _testAccuracyBuffs.Remove(target.CharacterId);
            }
            if (remaining == 0 && _testReviveDelay.HasValue)
                _testDeaths[target.CharacterId] = (Guid.NewGuid(), _clock.GetTimestamp());
            return new GmtestMonsterAttack(monster.Id, hp - remaining, remaining, remaining == 0);
        }
    }

    private static int Distance(int ax, int ay, int bx, int by) =>
        Math.Abs(ax - bx) + Math.Abs(ay - by);

    // Reference behavior: retain a living in-range target; clear it on invalidation.
    // The entry tile is a test sanctuary, not an approved production safe zone.
    private WorldEntry? SelectTestChaseTarget(WorldEntity monster, int radius)
    {
        var home = _testMonsterHome!;
        bool Eligible(WorldEntry p) => p.MapId == monster.MapId && !IsTestPlayerDefeated(p.CharacterId) &&
            (p.X != _entryPoint.X || p.Y != _entryPoint.Y) &&
            Distance(p.X, p.Y, home.X, home.Y) <= radius &&
            Distance(p.X, p.Y, monster.X, monster.Y) <= radius &&
            _collision!.Elevation(p.X, p.Y) == _collision.Elevation(monster.X, monster.Y);
        if (_testMonsterTarget is Guid id && _byCharacter.TryGetValue(id, out var current) && Eligible(current))
            return current;
        var target = _byCharacter.Values.Where(Eligible)
            .OrderBy(p => Distance(p.X, p.Y, monster.X, monster.Y))
            .ThenBy(p => p.CharacterId).FirstOrDefault();
        _testMonsterTarget = target?.CharacterId;
        return target;
    }

    // Bounded local search, at most the home-radius diamond (radius <= 8).
    // Only one step is committed; blocked tiles, elevation, occupied tiles,
    // NPCs and the revive sanctuary cannot be crossed.
    private void StepTestMonster(WorldEntity monster, WorldEntry? target, int radius)
    {
        var home = _testMonsterHome!;
        var start = (X: monster.X, Y: monster.Y);
        bool Goal((int X, int Y) p) => target is null ? p == (home.X, home.Y)
            : Distance(p.X, p.Y, target.X, target.Y) <= 1;
        if (Goal(start)) return;
        var occupied = _byCharacter.Values.Where(p => p.MapId == monster.MapId)
            .Select(p => (p.X, p.Y)).ToHashSet();
        foreach (var npc in _entities.Where(e => e.Kind == WorldEntityKind.Npc && e.MapId == monster.MapId))
            occupied.Add((npc.X, npc.Y));
        bool Allowed((int X, int Y) p) => Distance(p.X, p.Y, home.X, home.Y) <= radius &&
            Distance(p.X, p.Y, _entryPoint.X, _entryPoint.Y) > 1 &&
            !occupied.Contains(p) && _collision!.IsTileAccessible(p.X, p.Y) &&
            _collision.Elevation(p.X, p.Y) == _collision.Elevation(monster.X, monster.Y);
        var queue = new Queue<((int X, int Y) Tile, (int X, int Y) First)>();
        var seen = new HashSet<(int X, int Y)> { start };
        queue.Enqueue((start, start));
        (int X, int Y)[] offsets = [(0, -1), (1, 0), (0, 1), (-1, 0)];
        while (queue.TryDequeue(out var node))
        {
            foreach (var offset in offsets)
            {
                var next = (X: node.Tile.X + offset.X, Y: node.Tile.Y + offset.Y);
                if (!seen.Add(next) || !Allowed(next)) continue;
                var first = node.Tile == start ? next : node.First;
                if (Goal(next))
                {
                    int index = Array.FindIndex(_entities, e => e.Id == monster.Id);
                    _entities[index] = monster with { X = first.X, Y = first.Y, Response = null };
                    return;
                }
                queue.Enqueue((next, first));
            }
        }
        // No legal route: release an unreachable target, never teleport or cross collision.
        _testMonsterTarget = null;
    }

    private GmtestPlayerVitals ProjectTestVitals(Guid characterId, int hp)
    {
        if (hp == 0 && _testReviveDelay is { } delay && _testDeaths.TryGetValue(characterId, out var death))
            return new(hp, TestPlayerHealth, true, death.Id, _clock.GetElapsedTime(death.Timestamp) >= delay);
        return new(hp, TestPlayerHealth, hp == 0, TestMagicShieldActive: hp > 0 && HasTestMagicShield(characterId), TestStigmaActive: hp > 0 && HasTestStigma(characterId), TestStarOfAccuracyActive: hp > 0 && HasTestStarOfAccuracy(characterId));
    }

    // Adapt the historical dead-only, delayed, full-HP return-to-spawn behavior.
    // The existing World owner chooses coordinates; no legacy packet, timer or code is imported.
    public bool TryTestRevive(WorldEntry? lease, Guid deathId, out WorldEntry? revived)
    {
        revived = null;
        lock (_gate)
        {
            if (_testReviveDelay is not { } delay || lease is null ||
                !_byCharacter.TryGetValue(lease.CharacterId, out var current) ||
                current.LeaseId != lease.LeaseId || current.TransportSessionId != lease.TransportSessionId ||
                !IsTestPlayerDefeated(current.CharacterId) ||
                !_testDeaths.TryGetValue(current.CharacterId, out var death) ||
                death.Id != deathId || _clock.GetElapsedTime(death.Timestamp) < delay)
                return false;
            var location = LocationFor(current.MapId);
            if (location is null || CollisionFor(location.MapId)?.IsTileAccessible(location.X, location.Y) != true) return false;
            revived = current with { LeaseId = Guid.CreateVersion7(), X = location.X, Y = location.Y };
            SaveAndPublishPosition(revived);
            _testPlayerHealth[current.CharacterId] = TestPlayerHealth;
            _testDeaths.Remove(current.CharacterId);
            _testMagicShields.Remove(current.CharacterId);
            _testStigmas.Remove(current.CharacterId);
            _testAccuracyBuffs.Remove(current.CharacterId);
            return true;
        }
    }

    public bool Leave(WorldEntry? entry)
    {
        if (entry is null) return false;
        lock (_gate)
        {
            if (!_byCharacter.TryGetValue(entry.CharacterId, out var current)
                || current.LeaseId != entry.LeaseId
                || current.TransportSessionId != entry.TransportSessionId)
                return false;
            _byCharacter.Remove(entry.CharacterId);
            return true;
        }
    }
}
