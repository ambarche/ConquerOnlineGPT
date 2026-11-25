namespace ClassicEvolution.World;

/// <summary>
/// Single-process GMTest world/session owner. Optional validated Twin City
/// collision supports cardinal steps; no visibility, combat or persistent location.
/// A successful entry owns one fenced character lease until that transport exits.
/// </summary>
public sealed record WorldEntry(Guid LeaseId, Guid CharacterId, Guid TransportSessionId,
    string Scene, int X, int Y, uint MapId = 0, string Mode = "static-gmtest-sandbox");

/// <summary>Server-validated single entry point; not a mutable player position.</summary>
public sealed record WorldEntryLocation(uint MapId, string Scene, int X, int Y, string Mode);

public sealed class WorldSessionRegistry
{
    public const string TestScene = "GMTest Sandbox";
    private readonly object _gate = new();
    private readonly Dictionary<Guid, WorldEntry> _byCharacter = new();
    private readonly WorldEntryLocation _entryPoint;
    private readonly DMapFloor? _collision;
    public bool MovementEnabled => _collision is not null;

    public WorldSessionRegistry(WorldEntryLocation? verifiedEntryPoint = null, DMapFloor? collision = null)
    {
        _entryPoint = verifiedEntryPoint ??
            new WorldEntryLocation(0, TestScene, 0, 0, "static-gmtest-sandbox");
        if (_entryPoint.MapId == 0 && _entryPoint.Scene != TestScene)
            throw new ArgumentException("Unknown world entry scene.");
        if (_entryPoint.X < 0 || _entryPoint.Y < 0 ||
            _entryPoint.MapId != 0 && _entryPoint.MapId != GameMapIndex.TwinCityMapId)
            throw new ArgumentException("Invalid GMTest map entry point.");
        if (collision is not null && (_entryPoint.MapId != GameMapIndex.TwinCityMapId ||
            !collision.IsTileAccessible(_entryPoint.X, _entryPoint.Y)))
            throw new ArgumentException("Movement requires a valid Twin City entry.");
        _collision = collision;
    }

    public bool TryEnter(Guid characterId, Guid transportSessionId, out WorldEntry? entry)
    {
        if (characterId == Guid.Empty || transportSessionId == Guid.Empty)
            throw new ArgumentException("Character and transport session IDs are required.");
        lock (_gate)
        {
            if (_byCharacter.ContainsKey(characterId))
            {
                entry = null;
                return false;
            }
            entry = new WorldEntry(Guid.CreateVersion7(), characterId,
                transportSessionId, _entryPoint.Scene, _entryPoint.X, _entryPoint.Y,
                _entryPoint.MapId, _entryPoint.Mode);
            _byCharacter.Add(characterId, entry);
            return true;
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
            if (!_collision.IsTileAccessible(x, y) ||
                _collision.Elevation(x, y) != _collision.Elevation(current.X, current.Y))
                return false;
            moved = current with { X = x, Y = y };
            _byCharacter[current.CharacterId] = moved;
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
