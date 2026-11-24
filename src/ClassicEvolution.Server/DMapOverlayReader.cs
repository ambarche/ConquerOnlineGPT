using System.Text;

namespace ClassicEvolution.World;

public sealed record DMapSceneReference(string RelativePath, int OriginX, int OriginY);

public sealed record DMapLayerIndex(
    IReadOnlyList<DMapSceneReference> Scenes,
    int Covers,
    int Effects,
    int Sounds,
    int AuxiliaryRecords);

public sealed record DMapCollisionEvidence(
    int SceneCount,
    int ScenePartCount,
    int SceneTileCount,
    int BecamePassable,
    int BecameBlocked,
    int Covers,
    int Effects,
    int Sounds,
    int AuxiliaryRecords,
    bool ReadyForWorldEntry);

/// <summary>
/// Reads the layer records following an already verified DMapFloor. Scene tile
/// overrides are parsed from separate .scene assets; cover/effect/sound
/// records do not independently establish walkability.
/// </summary>
public static class DMapOverlayReader
{
    private const int MaximumLayers = 8192;
    private const int MaximumSceneParts = 256;
    private const int MaximumSceneCells = 1_000_000;
    private const int MaximumAuxiliaryRecords = 64;

    public static DMapLayerIndex ReadIndex(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var reader = new BinaryReader(source, Encoding.ASCII, leaveOpen: true);
        try
        {
            uint count = reader.ReadUInt32();
            if (count > MaximumLayers)
                throw new InvalidDataException("DMap layer count exceeds limit.");

            var scenes = new List<DMapSceneReference>();
            int covers = 0, effects = 0, sounds = 0;
            for (uint i = 0; i < count; i++)
            {
                uint layerType = reader.ReadUInt32();
                switch (layerType)
                {
                    case 1:
                    {
                        string path = ReadRelativePath(reader, 260);
                        if (!path.StartsWith("map/Scene/", StringComparison.OrdinalIgnoreCase)
                            || !path.EndsWith(".scene", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Invalid DMap scene reference.");
                        uint originX = reader.ReadUInt32();
                        uint originY = reader.ReadUInt32();
                        if (originX > 4096 || originY > 4096 ||
                            scenes.Count >= MaximumSceneParts)
                            throw new InvalidDataException("DMap scene location or count exceeds limit.");
                        scenes.Add(new DMapSceneReference(path, (int)originX, (int)originY));
                        break;
                    }
                    case 4:
                        SkipExactly(reader, 416); // Cover: 260 + 128 bytes and 7 UInt32.
                        covers++;
                        break;
                    case 10:
                        SkipExactly(reader, 72); // Effect: 64-byte name, two UInt32.
                        effects++;
                        break;
                    case 15:
                        SkipExactly(reader, 276); // Sound: 260-byte path, four UInt32.
                        sounds++;
                        break;
                    default:
                        throw new InvalidDataException("Unsupported DMap layer type.");
                }
            }

            // The verified Twin City version 1004 has a post-layer auxiliary
            // catalogue (one record). Semantics are not treated as collision.
            uint auxiliaryCount = reader.ReadUInt32();
            if (auxiliaryCount > MaximumAuxiliaryRecords)
                throw new InvalidDataException("DMap auxiliary count exceeds limit.");
            for (uint i = 0; i < auxiliaryCount; i++)
            {
                for (int field = 0; field < 6; field++)
                    _ = reader.ReadUInt32();
                string puzzle = ReadRelativePath(reader, 260);
                if (!puzzle.StartsWith("map/puzzle/", StringComparison.OrdinalIgnoreCase)
                    || !puzzle.EndsWith(".pul", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Invalid auxiliary puzzle reference.");
            }
            if (source.ReadByte() != -1)
                throw new InvalidDataException("Unexpected trailing DMap layer bytes.");

            return new DMapLayerIndex(scenes, covers, effects, sounds, (int)auxiliaryCount);
        }
        catch (EndOfStreamException error)
        {
            throw new InvalidDataException("Truncated DMap layer record.", error);
        }
    }

    /// <summary>
    /// Validates every scene cell and coordinate before updating the private
    /// DMap floor. Coordinates and accessibility follow verified bridge scene
    /// data. No World Entry/animation/protocol semantics are inferred.
    /// </summary>
    public static DMapCollisionEvidence ApplyScenes(
        DMapFloor floor, DMapLayerIndex index, Func<string, Stream> openScene)
    {
        ArgumentNullException.ThrowIfNull(floor);
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(openScene);
        var changes = new List<(int X, int Y, bool Passable)>();
        var seen = new HashSet<(int X, int Y)>();
        int partsRead = 0;

        foreach (DMapSceneReference scene in index.Scenes)
        {
            using Stream source = openScene(scene.RelativePath);
            ArgumentNullException.ThrowIfNull(source);
            IReadOnlyList<DMapScenePart> parts = ReadScene(source);
            partsRead += parts.Count;
            foreach (DMapScenePart part in parts)
            {
                for (int y = 0; y < part.Height; y++)
                {
                    for (int x = 0; x < part.Width; x++)
                    {
                        long worldX = (long)scene.OriginX + part.StartX + x - part.Width;
                        long worldY = (long)scene.OriginY + part.StartY + y - part.Height;
                        if (worldX < 0 || worldY < 0 ||
                            worldX >= floor.Width || worldY >= floor.Height)
                            throw new InvalidDataException("Scene tile lies outside DMap bounds.");
                        int px = (int)worldX, py = (int)worldY;
                        if (!seen.Add((px, py)))
                            throw new InvalidDataException("Overlapping scene collision coordinates.");
                        changes.Add((px, py, part.Accessibility[y * part.Width + x] == 1));
                    }
                }
            }
        }

        int becamePassable = 0, becameBlocked = 0;
        foreach (var change in changes)
        {
            bool previous = floor.IsTileAccessible(change.X, change.Y);
            if (previous != change.Passable)
            {
                if (change.Passable) becamePassable++;
                else becameBlocked++;
            }
            floor.SetSceneAccessibility(change.X, change.Y, change.Passable);
        }

        return new DMapCollisionEvidence(index.Scenes.Count, partsRead, changes.Count,
            becamePassable, becameBlocked, index.Covers, index.Effects, index.Sounds,
            index.AuxiliaryRecords, ReadyForWorldEntry: false);
    }

    private static IReadOnlyList<DMapScenePart> ReadScene(Stream source)
    {
        if (!source.CanRead)
            throw new InvalidDataException("Scene stream cannot be read.");
        using var reader = new BinaryReader(source, Encoding.ASCII, leaveOpen: true);
        try
        {
            uint partCount = reader.ReadUInt32();
            if (partCount is 0 or > MaximumSceneParts)
                throw new InvalidDataException("Invalid scene part count.");
            var parts = new List<DMapScenePart>((int)partCount);
            int totalCells = 0;
            for (uint part = 0; part < partCount; part++)
            {
                SkipExactly(reader, 332); // Scene visual/animation header, not collision.
                uint width = reader.ReadUInt32();
                uint height = reader.ReadUInt32();
                if (width is 0 or > 256 || height is 0 or > 256 ||
                    (ulong)width * height > MaximumSceneCells)
                    throw new InvalidDataException("Invalid scene part dimensions.");
                _ = reader.ReadUInt32(); // Thickness (visual geometry).
                int startX = reader.ReadInt32();
                int startY = reader.ReadInt32();
                _ = reader.ReadUInt32(); // Scene visual offset.
                int cells = checked((int)(width * height));
                totalCells = checked(totalCells + cells);
                if (totalCells > MaximumSceneCells)
                    throw new InvalidDataException("Scene collision tile limit exceeded.");

                var accessible = new byte[cells];
                for (int tile = 0; tile < cells; tile++)
                {
                    uint flag = reader.ReadUInt32();
                    _ = reader.ReadInt32(); // Surface; not used in this movement slice.
                    _ = reader.ReadInt32(); // Elevation; not used in this movement slice.
                    if (flag is not (0 or 1))
                        throw new InvalidDataException("Invalid scene movement flag.");
                    accessible[tile] = (byte)flag;
                }
                parts.Add(new DMapScenePart((int)width, (int)height,
                    startX, startY, accessible));
            }
            if (source.ReadByte() != -1)
                throw new InvalidDataException("Unexpected trailing scene data.");
            return parts;
        }
        catch (EndOfStreamException error)
        {
            throw new InvalidDataException("Truncated DMap scene asset.", error);
        }
    }

    private static string ReadRelativePath(BinaryReader reader, int size)
    {
        byte[] data = reader.ReadBytes(size);
        if (data.Length != size)
            throw new InvalidDataException("Truncated DMap path.");
        int end = Array.IndexOf(data, (byte)0);
        if (end < 1) throw new InvalidDataException("Invalid DMap path.");
        for (int i = 0; i < end; i++)
            if (data[i] < 33 || data[i] > 126)
                throw new InvalidDataException("Non-ASCII DMap path.");
        string path = Encoding.ASCII.GetString(data, 0, end).Replace('\\', '/');
        string[] segments = path.Split('/');
        if (path.StartsWith('/') || path.Contains(':') ||
            segments.Any(x => x is "" or "." or ".."))
            throw new InvalidDataException("Unsafe DMap asset path.");
        return path;
    }

    private static void SkipExactly(BinaryReader reader, int amount)
    {
        if (reader.ReadBytes(amount).Length != amount)
            throw new InvalidDataException("Truncated DMap layer payload.");
    }

    private sealed record DMapScenePart(
        int Width, int Height, int StartX, int StartY, byte[] Accessibility);
}
