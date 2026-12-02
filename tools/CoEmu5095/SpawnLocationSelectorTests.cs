using System;
using CoEmu_v2_GameServer.Structs;

internal static class SpawnLocationSelectorTests
{
    private sealed class FirstCoordinateRandom : Random
    {
        public int Calls;
        public override int Next(int minValue, int maxValue)
        {
            Calls++;
            return minValue;
        }
    }
    private static int passed;
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("FAIL " + name);
        passed++;
        Console.WriteLine("PASS " + name);
    }
    public static int Main()
    {
        int x, y;
        var rng = new FirstCoordinateRandom();
        var tiles = new ushort[3, 4];
        tiles[2, 3] = 1;
        Check(SpawnLocationSelector.TrySelect(tiles, 0, 0, 3, 4, rng, out x, out y)
            && x == 2 && y == 3 && rng.Calls == 64, "finite fallback reaches last tile");
        Check(SpawnLocationSelector.TrySelect(tiles, 2, 3, 0, 0, rng, out x, out y)
            && x == 2 && y == 3, "zero extents preserve point");
        Check(!SpawnLocationSelector.TrySelect(tiles, 0, 0, 2, 4, rng, out x, out y),
            "half-open extent excludes next column");
        Check(!SpawnLocationSelector.TrySelect(new ushort[2, 2], 0, 0, 2, 2, rng, out x, out y),
            "all blocked terminates");
        Check(!SpawnLocationSelector.TrySelect(tiles, 2, 3, 2, 1, rng, out x, out y),
            "out of bounds is not clipped");
        Check(!SpawnLocationSelector.TrySelect(tiles, -1, 0, 1, 1, rng, out x, out y),
            "negative start rejected");
        Check(!SpawnLocationSelector.TrySelect(tiles, 0, 0, -1, 1, rng, out x, out y),
            "negative extent rejected");
        Check(!SpawnLocationSelector.TrySelect(tiles, int.MaxValue, 0, int.MaxValue, 1, rng, out x, out y),
            "integer overflow rejected");
        Check(!SpawnLocationSelector.TrySelect(null, 0, 0, 1, 1, rng, out x, out y), "missing map rejected");
        Check(!SpawnLocationSelector.TrySelect(tiles, 0, 0, 1, 1, null, out x, out y), "missing random rejected");
        Check(!SpawnLocationSelector.TrySelect(new ushort[0, 0], 0, 0, 0, 0, rng, out x, out y), "empty map rejected");
        var unknown = new ushort[1, 1]; unknown[0, 0] = 2;
        Check(!SpawnLocationSelector.TrySelect(unknown, 0, 0, 1, 1, rng, out x, out y), "unknown tile rejected");
        Check(SpawnLocationSelector.TrySelect(tiles, 2, 3, 1, 1, new Random(17), out x, out y)
            && x == 2 && y == 3, "normal random valid tile");
        Console.WriteLine("SPAWN_LOCATION_TESTS_PASS count=" + passed);
        return 0;
    }
}
