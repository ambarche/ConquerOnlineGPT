using System.Text;

namespace ClassicEvolution.World;

public sealed record GameMapEntry(uint MapId, string RelativePath, uint PuzzleSize);

/// <summary>
/// Reads only the documented GameMap.dat index, never map geometry. Paths are
/// untrusted asset references; gameplay must not treat an index entry as collision proof.
/// </summary>
public static class GameMapIndex
{
    private const int MaximumEntries = 8192;
    private const int MaximumPathBytes = 256;
    public const uint TwinCityMapId = 1002;

    public static IReadOnlyDictionary<uint, GameMapEntry> Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var reader = new BinaryReader(source, Encoding.ASCII, leaveOpen: true);
        try
        {
            uint count = reader.ReadUInt32();
            if (count is 0 or > MaximumEntries)
                throw new InvalidDataException("Invalid map index entry count.");
            var maps = new Dictionary<uint, GameMapEntry>((int)count);
            for (uint index = 0; index < count; index++)
            {
                uint id = reader.ReadUInt32();
                uint length = reader.ReadUInt32();
                if (id == 0 || length is 0 or > MaximumPathBytes)
                    throw new InvalidDataException("Invalid map index record.");
                byte[] pathBytes = reader.ReadBytes(checked((int)length));
                if (pathBytes.Length != (int)length || pathBytes.Any(b => b < 33 || b > 126))
                    throw new InvalidDataException("Invalid map index path bytes.");
                string path = Encoding.ASCII.GetString(pathBytes).Replace('\\', '/');
                if (path.StartsWith('/') || path.Contains(':')
                    || path.Split('/').Any(part => part is "" or "." or "..")
                    || !path.StartsWith("map/map/", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unsafe map index path.");
                uint puzzle = reader.ReadUInt32();
                if (!maps.TryAdd(id, new GameMapEntry(id, path, puzzle)))
                    throw new InvalidDataException("Duplicate map ID.");
            }
            if (source.ReadByte() != -1)
                throw new InvalidDataException("Unexpected trailing map index data.");
            return maps;
        }
        catch (EndOfStreamException error)
        {
            throw new InvalidDataException("Truncated map index.", error);
        }
    }

    /// <summary>
    /// Identifies the historical Twin City asset only. No spawn or collision
    /// decision can be made without parsing and verifying the physical DMap.
    /// A 5517 GameMap.dat may point to newplain.7z instead of newplain.DMap.
    /// </summary>
    public static GameMapEntry RequireTwinCity(IReadOnlyDictionary<uint, GameMapEntry> maps)
    {
        ArgumentNullException.ThrowIfNull(maps);
        if (!maps.TryGetValue(TwinCityMapId, out var twin)
            || !string.Equals(twin.RelativePath, "map/map/newplain.DMap",
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(
                "Twin City 1002 newplain.DMap is not present in this legacy index.");
        return twin;
    }

    /// <summary>
    /// Physical 5517 GameMap.dat points to its compressed .7z client asset;
    /// it is not the on-disk collision geometry. Only the validated separately
    /// pinned newplain.DMap may serve the floor decoder.
    /// </summary>
    public static GameMapEntry RequireTwinCity5517(
        IReadOnlyDictionary<uint, GameMapEntry> maps)
    {
        ArgumentNullException.ThrowIfNull(maps);
        if (!maps.TryGetValue(TwinCityMapId, out var twin)
            || !string.Equals(twin.RelativePath, "map/map/newplain.7z",
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(
                "5517 Twin City 1002 newplain.7z is not present in this client index.");
        return twin;
    }

    public static bool HasVerifiedCollisionData => false;
}
