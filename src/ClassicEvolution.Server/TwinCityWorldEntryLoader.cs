namespace ClassicEvolution.World;

/// <summary>
/// GMTest-only static entry into the physical 5517 Twin City map. The
/// coordinates originate from the TwinCity cq_map portal0 fields in the
/// locally inspected Albetros 1.1 SQL backup, NOT character-creation defaults.
/// No movement, native client protocol, persistence of location, portal
/// transitions or rendered world are claimed by this entry gate.
/// </summary>
public static class TwinCityWorldEntryLoader
{
    public const uint MapId = GameMapIndex.TwinCityMapId;
    public const int PortalX = 430;
    public const int PortalY = 380;
    private const int NeighborRadius = 3;

    public static WorldEntryLocation LoadVerified5517Client(string clientRoot) =>
        LoadVerified5517Client(clientRoot, out _);

    public static WorldEntryLocation LoadVerified5517Client(string clientRoot, out DMapFloor collision)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientRoot);
        string root = Path.GetFullPath(clientRoot);
        using var index = File.OpenRead(Path.Combine(root, "ini", "GameMap.dat"));
        using var dmap = File.OpenRead(
            Path.Combine(root, "map", "map", "newplain.DMap"));
        TwinCityValidatedCollision verified = TwinCityAssetAttestation.Load5517SceneCollision(
            index, dmap, relativePath => File.OpenRead(
                Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar))));
        if (verified.Evidence.SceneCount != 2 || verified.Evidence.ScenePartCount != 15 ||
            verified.Evidence.SceneTileCount != 945 ||
            verified.Evidence.BecamePassable != 187 ||
            verified.Evidence.BecameBlocked != 149)
            throw new InvalidDataException("Twin City scene collision differs from physical evidence.");
        WorldEntryLocation entry = ValidatePortalForGmtest(verified.Floor, PortalX, PortalY);
        collision = verified.Floor;
        return entry;
    }

    /// <summary>
    /// This is a geometry-only entry point validator used after source
    /// attestation. A synthetic floor in tests does not prove real world entry.
    /// </summary>
    public static WorldEntryLocation ValidatePortalForGmtest(DMapFloor floor, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(floor);
        for (int offsetY = -NeighborRadius; offsetY <= NeighborRadius; offsetY++)
        {
            for (int offsetX = -NeighborRadius; offsetX <= NeighborRadius; offsetX++)
            {
                int tx = checked(x + offsetX);
                int ty = checked(y + offsetY);
                if (!floor.IsTileAccessible(tx, ty) || floor.Elevation(tx, ty) != 0)
                    throw new InvalidDataException(
                        "Twin City GMTest entry portal or its surrounding tiles are inaccessible.");
            }
        }
        return new WorldEntryLocation(MapId, "Twin City", x, y,
            "static-twin-city-gmtest");
    }
}
