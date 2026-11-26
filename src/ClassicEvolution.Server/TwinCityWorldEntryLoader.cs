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
    public const uint MarketMapId = 1036;
    public const uint MarketScrollNpcId = 5004;
    public const int MarketNpcX = 242, MarketNpcY = 242;
    public const int MarketEntryX = 240, MarketEntryY = 242;
    public const string MarketMode = "static-market-gmtest";

    // Explicit local-only Market intake. No asset is shipped or executed.
    public static WorldEntryLocation LoadVerifiedMarket5517Client(string clientRoot, out DMapFloor collision)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientRoot);
        string root = Path.GetFullPath(clientRoot);
        using var index = File.OpenRead(Path.Combine(root,"ini","GameMap.dat"));
        using var map = File.OpenRead(Path.Combine(root,"map","map","street.DMap"));
        TwinCityAssetAttestation.VerifyFingerprint(index,TwinCityAssetAttestation.Client5517GameMapLength,
            TwinCityAssetAttestation.Client5517GameMapSha256,2L*1024*1024,"GameMap.dat");
        TwinCityAssetAttestation.VerifyFingerprint(map,966092,
            "fe2330854206213051830478f5156de44dc8083b48a61dd025c7ea97b1da610b",256L*1024*1024,"street.DMap");
        var entries = GameMapIndex.Read5517Client(index);
        if (!entries.TryGetValue(MarketMapId,out var market) || market.RelativePath!="map/map/street.7z" || market.PuzzleSize!=256)
            throw new InvalidDataException("Market index differs from pinned evidence.");
        var floor = DMapFloor.Read(map);
        var layers = DMapOverlayReader.ReadIndex(map);
        if (layers.Scenes.Count!=0 || layers.Covers!=189 || layers.Effects!=2 || layers.Sounds!=0 || layers.AuxiliaryRecords!=0)
            throw new InvalidDataException("Market layer inventory differs from pinned evidence.");
        var entry = ValidateMarketForGmtest(floor);
        collision = floor;
        return entry;
    }

    // Geometry-only validation also used with synthetic test floors.
    public static WorldEntryLocation ValidateMarketForGmtest(DMapFloor floor)
    {
        ArgumentNullException.ThrowIfNull(floor);
        if (floor.Width!=384 || floor.Height!=384 ||
            Enumerable.Range(MarketEntryX,3).Any(x=>!floor.IsTileAccessible(x,MarketEntryY) || floor.Elevation(x,MarketEntryY)!=0))
            throw new InvalidDataException("Market GMTest entry or NPC approach is inaccessible.");
        return new(MarketMapId,"Market",MarketEntryX,MarketEntryY,MarketMode);
    }

    // Version-specific GMTest travel references: Redux/Albetros routes and
    // official patch 5511 NPC relocation. Not a canonical 5165 travel rule.
    public const uint ConductressId = 10050, MarketControllerId = 45;
    public const int ConductressX = 435, ConductressY = 440;
    public const int MarketArrivalX = 211, MarketArrivalY = 196;
    public const int MarketTravelLeeX = 182, MarketTravelLeeY = 183;
    public const int MarketControllerX = 215, MarketControllerY = 220;
    public const int TwinReturnX = 429, TwinReturnY = 378;
    public const string MarketTravelMode = "market-travel-gmtest";

    public static WorldEntryLocation ValidateMarketTravelForGmtest(DMapFloor twin, DMapFloor market)
    {
        ArgumentNullException.ThrowIfNull(twin);
        ArgumentNullException.ThrowIfNull(market);
        if (twin.Width!=972 || twin.Height!=972 || market.Width!=384 || market.Height!=384)
            throw new InvalidDataException("Market travel requires the expected map dimensions.");
        static bool Reachable(DMapFloor floor,int x,int y,int tx,int ty)
        {
            if(!floor.IsTileAccessible(x,y) || tx<0 || ty<0 || tx>=floor.Width || ty>=floor.Height) return false;
            var seen=new HashSet<(int,int)>{(x,y)};
            var queue=new Queue<(int X,int Y)>();
            queue.Enqueue((x,y));
            while(queue.TryDequeue(out var p))
            {
                if(Math.Abs(p.X-tx)+Math.Abs(p.Y-ty)<=1 && floor.Elevation(p.X,p.Y)==floor.Elevation(tx,ty)) return true;
                foreach(var (dx,dy) in new (int,int)[]{(1,0),(-1,0),(0,1),(0,-1)})
                {
                    int nx=p.X+dx,ny=p.Y+dy;
                    if(floor.IsTileAccessible(nx,ny) && floor.Elevation(nx,ny)==floor.Elevation(p.X,p.Y) && seen.Add((nx,ny)))
                        queue.Enqueue((nx,ny));
                }
            }
            return false;
        }
        if(!Reachable(twin,PortalX,PortalY,ConductressX,ConductressY) ||
            !Reachable(twin,TwinReturnX,TwinReturnY,ConductressX,ConductressY) ||
            !Reachable(market,MarketArrivalX,MarketArrivalY,MarketTravelLeeX,MarketTravelLeeY) ||
            !Reachable(market,MarketArrivalX,MarketArrivalY,MarketControllerX,MarketControllerY))
            throw new InvalidDataException("Market travel NPC approach is inaccessible.");
        return new(MarketMapId,"Market",MarketArrivalX,MarketArrivalY,MarketTravelMode);
    }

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
