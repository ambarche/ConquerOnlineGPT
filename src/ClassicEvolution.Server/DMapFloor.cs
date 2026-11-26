using System.Buffers.Binary;
using System.Text;

namespace ClassicEvolution.World;

/// <summary>
/// Strict original DMap floor-grid decoder. This is collision evidence for the
/// six-byte base tiles only; supplemental scene/object collision is not covered.
/// Until physical Twin City data and overlays are verified, World Entry remains
/// the isolated GMTest sandbox.
/// </summary>
public sealed class DMapFloor
{
    private readonly byte[] _blocked;
    private readonly short[] _elevations;

    private DMapFloor(int width, int height, string puzzle, byte[] blocked,
        short[] elevations)
    {
        Width = width;
        Height = height;
        PuzzlePath = puzzle;
        _blocked = blocked;
        _elevations = elevations;
    }

    public int Width { get; }
    public int Height { get; }
    public string PuzzlePath { get; }

    public bool IsTileAccessible(int x, int y) =>
        x >= 0 && y >= 0 && x < Width && y < Height &&
        _blocked[checked(y * Width + x)] == 0;

    // The World owner is the sole writer of collision state. Only validated
    // scene composition calls this; public consumers get read-only queries.
    internal void SetSceneAccessibility(int x, int y, bool passable)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            throw new InvalidDataException("Scene tile exceeds DMap bounds.");
        _blocked[checked(y * Width + x)] = passable ? (byte)0 : (byte)1;
    }

    public short Elevation(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), "Tile outside map bounds.");
        return _elevations[checked(y * Width + x)];
    }

    internal static DMapFloor CreateGmtestTrainingGround()
    {
        const int width = 24, height = 20;
        var floor = new DMapFloor(width, height, "", new byte[width * height], new short[width * height]);
        for (int x = 0; x < width; x++)
        {
            floor.SetSceneAccessibility(x, 0, false);
            floor.SetSceneAccessibility(x, height - 1, false);
        }
        for (int y = 1; y < height - 1; y++)
        {
            floor.SetSceneAccessibility(0, y, false);
            floor.SetSceneAccessibility(width - 1, y, false);
        }
        for (int y = 3; y <= 16; y++)
            if (y != 10)
                floor.SetSceneAccessibility(12, y, false);
        return floor;
    }

    internal static DMapFloor CreateGmtestTrainingAnnex()
    {
        var floor = CreateGmtestTrainingGround();
        // Distinct collision proves that World uses the destination map, not
        // the primary floor. This is original test geometry, not classic content.
        floor.SetSceneAccessibility(9, 8, false);
        return floor;
    }

    public static DMapFloor Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);
        try
        {
            ulong version = reader.ReadUInt64();
            // Legacy DMap format is observed with either an integer header
            // or an ASCII DMAP prefix; accept these without claiming a patch.
            bool dmapPrefix = (version & 0xffffffff) == 0x50414d44;
            if (!dmapPrefix && version is not (1000 or 1001 or 1002 or 1003 or 1004))
                throw new InvalidDataException("Unsupported DMap header.");

            byte[] pathBytes = reader.ReadBytes(260);
            if (pathBytes.Length != 260)
                throw new InvalidDataException("Truncated DMap header.");
            int length = Array.IndexOf(pathBytes, (byte)0);
            if (length < 0) length = pathBytes.Length;
            string puzzle = Encoding.ASCII.GetString(pathBytes, 0, length);
            if (puzzle.Any(c => char.IsControl(c)))
                throw new InvalidDataException("Unsafe DMap puzzle path.");

            uint width = reader.ReadUInt32();
            uint height = reader.ReadUInt32();
            if (width == 0 || height == 0 || width > 4096 || height > 4096
                || (ulong)width * height > 4_000_000)
                throw new InvalidDataException("DMap floor dimensions exceed limits.");

            int size = checked((int)(width * height));
            var blocked = new byte[size];
            var elevations = new short[size];
            for (int y = 0; y < (int)height; y++)
            {
                uint checksum = 0;
                for (int x = 0; x < (int)width; x++)
                {
                    ushort invalidMovement = reader.ReadUInt16();
                    ushort surface = reader.ReadUInt16();
                    short elevation = reader.ReadInt16();
                    if (invalidMovement is not (0 or 1))
                        throw new InvalidDataException("Invalid DMap tile movement flag.");
                    int tileIndex = checked(y * (int)width + x);
                    blocked[tileIndex] = checked((byte)invalidMovement);
                    elevations[tileIndex] = elevation;
                    // Row checksum: documented DMap cell contribution, unsigned
                    // 32-bit wraparound is intentionally preserved.
                    checksum = unchecked(checksum +
                        (uint)(invalidMovement * (surface + (uint)y + 1) +
                        (elevation + 2) * (long)(surface + (uint)x + 1)));
                }
                uint recorded = reader.ReadUInt32();
                if (recorded != checksum)
                    throw new InvalidDataException("DMap tile checksum mismatch.");
            }

            // Require the passageway count field to prove that the complete
            // floor-grid was consumed, without parsing unknown layer payloads.
            uint portalCount = reader.ReadUInt32();
            if (portalCount > 4096)
                throw new InvalidDataException("DMap passageway count exceeds limits.");
            for (uint i = 0; i < portalCount; i++)
            {
                _ = reader.ReadUInt32(); // x
                _ = reader.ReadUInt32(); // y
                _ = reader.ReadUInt32(); // client portal index
            }
            return new DMapFloor((int)width, (int)height, puzzle, blocked, elevations);
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException("Truncated DMap floor grid.", ex);
        }
    }
}
