using System.Buffers.Binary;

namespace ClassicEvolution.Protocol5165;

public enum FrameReadStatus { NeedMoreData, Complete, InvalidData }

/// <summary>Owned copy of a candidate, decrypted, post-handshake game frame.</summary>
public sealed class CandidateGameFrame
{
    private readonly byte[] _bytes;

    internal CandidateGameFrame(byte[] bytes)
    {
        _bytes = bytes;
        DeclaredLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        PacketType = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(2));
    }

    public ushort DeclaredLength { get; }
    public ushort PacketType { get; }
    public ReadOnlyMemory<byte> Bytes => _bytes;
    public ReadOnlyMemory<byte> Payload => _bytes.AsMemory(4, DeclaredLength - 4);
    // Inbound marker value is unverified. Retain the eight bytes without inventing a marker.
    public ReadOnlyMemory<byte> Trailer => _bytes.AsMemory(DeclaredLength, 8);
}

/// <summary>
/// Candidate envelope observed in Korolos3: uint16 LE length (header + payload),
/// uint16 LE type, payload, eight opaque trailer bytes. This is not an auth/handshake codec.
/// </summary>
public sealed class CandidateGameFrameReader
{
    public const int HeaderLength = 4;
    public const int TrailerLength = 8;

    // 4096 is a local diagnostic resource cap, not a claimed protocol limit.
    public CandidateGameFrameReader(int maximumDeclaredLength = 4096)
    {
        if (maximumDeclaredLength is < HeaderLength or > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(maximumDeclaredLength));
        MaximumDeclaredLength = maximumDeclaredLength;
    }

    public int MaximumDeclaredLength { get; }

    public FrameReadStatus Read(ReadOnlySpan<byte> input, out CandidateGameFrame? frame,
        out int bytesConsumed, out string? error)
    {
        frame = null;
        bytesConsumed = 0;
        error = null;
        // Length can be rejected before the rest of the header arrives.
        if (input.Length < sizeof(ushort)) return FrameReadStatus.NeedMoreData;
        int declaredLength = BinaryPrimitives.ReadUInt16LittleEndian(input);
        if (declaredLength < HeaderLength || declaredLength > MaximumDeclaredLength)
        {
            error = $"Declared length {declaredLength} is outside {HeaderLength}..{MaximumDeclaredLength}.";
            return FrameReadStatus.InvalidData;
        }
        int wireLength = declaredLength + TrailerLength;
        if (input.Length < wireLength) return FrameReadStatus.NeedMoreData;
        frame = new CandidateGameFrame(input[..wireLength].ToArray());
        bytesConsumed = wireLength;
        return FrameReadStatus.Complete;
    }
}
