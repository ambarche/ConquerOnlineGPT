namespace ClassicEvolution.World;

/// <summary>
/// Single-process GMTest world/session owner. Deliberately virtual test scene:
/// no asset map, movement, visibility, combat or persistent location.
/// A successful entry owns one fenced character lease until that transport exits.
/// </summary>
public sealed record WorldEntry(Guid LeaseId, Guid CharacterId, Guid TransportSessionId,
    string Scene, int X, int Y);

public sealed class WorldSessionRegistry
{
    public const string TestScene = "GMTest Sandbox";
    private readonly object _gate = new();
    private readonly Dictionary<Guid, WorldEntry> _byCharacter = new();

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
                transportSessionId, TestScene, 0, 0);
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
