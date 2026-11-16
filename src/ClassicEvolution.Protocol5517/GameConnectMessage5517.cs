using System.Buffers.Binary;

namespace ClassicEvolution.Protocol5517;

/// <summary>
/// Static-client-confirmed shape of the decrypted 28-byte game-connect message.
/// Field semantics, wire encryption and surrounding handshake remain unverified.
/// </summary>
public sealed class GameConnectMessage5517
{
    public const ushort DeclaredSize = 28;
    public const ushort PacketType = 1052;
    public const int OpaqueFieldLength = 16;

    private readonly byte[] _opaqueField;

    private GameConnectMessage5517(uint fieldAtOffset4, uint fieldAtOffset8,
        ReadOnlySpan<byte> opaqueField)
    {
        FieldAtOffset4 = fieldAtOffset4;
        FieldAtOffset8 = fieldAtOffset8;
        _opaqueField = opaqueField.ToArray();
    }

    public uint FieldAtOffset4 { get; }
    public uint FieldAtOffset8 { get; }
    public ReadOnlyMemory<byte> OpaqueFieldAtOffset12 => _opaqueField;

    public static bool TryParseDecryptedBody(ReadOnlySpan<byte> body,
        out GameConnectMessage5517? message)
    {
        message = null;
        if (body.Length != DeclaredSize
            || BinaryPrimitives.ReadUInt16LittleEndian(body) != DeclaredSize
            || BinaryPrimitives.ReadUInt16LittleEndian(body[2..]) != PacketType)
        {
            return false;
        }

        message = new GameConnectMessage5517(
            BinaryPrimitives.ReadUInt32LittleEndian(body[4..]),
            BinaryPrimitives.ReadUInt32LittleEndian(body[8..]),
            body.Slice(12, OpaqueFieldLength));
        return true;
    }
}
