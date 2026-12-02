using System;

namespace CoEmu_v2_GameServer.Structs
{
    // First-party bounded spawn selection; no wire or database contract changes.
    internal static class SpawnLocationSelector
    {
        internal static bool TrySelect(ushort[,] tiles, int x, int y,
            int xExtent, int yExtent, Random random, out int selectedX, out int selectedY)
        {
            selectedX = selectedY = 0;
            if (tiles == null || random == null || x < 0 || y < 0 ||
                xExtent < 0 || yExtent < 0)
                return false;

            // Zero extent historically means the single starting coordinate.
            long right = (long)x + Math.Max(1, xExtent);
            long bottom = (long)y + Math.Max(1, yExtent);
            if (right > tiles.GetLength(0) || bottom > tiles.GetLength(1) ||
                right > (long)ushort.MaxValue + 1 || bottom > (long)ushort.MaxValue + 1)
                return false;

            int endX = (int)right;
            int endY = (int)bottom;
            // Preserve random selection on normal maps; never retry forever.
            for (int attempt = 0; attempt < 32; attempt++)
            {
                int px, py;
                lock (random)
                {
                    px = random.Next(x, endX);
                    py = random.Next(y, endY);
                }
                if (tiles[px, py] == 1)
                {
                    selectedX = px;
                    selectedY = py;
                    return true;
                }
            }

            // Complete finite search, without clipping or inventing coordinates.
            for (int py = y; py < endY; py++)
                for (int px = x; px < endX; px++)
                    if (tiles[px, py] == 1)
                    {
                        selectedX = px;
                        selectedY = py;
                        return true;
                    }

            return false;
        }
    }
}
