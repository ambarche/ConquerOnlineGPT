using System.Buffers.Binary;

namespace ClassicEvolution.Protocol5517;

/// <summary>
/// Validates only the statically evidenced 1060 body header and size.
/// Input must already be decrypted. This is not authentication, framing,
/// a credential decoder or proof of runtime client compatibility.
/// No payload is read, copied, retained or logged.
/// </summary>
public static class AccountMessageShape5517
{
    public const ushort DeclaredSize = 276;
    public const ushort PacketType = 1060;

    public static bool IsValidDecryptedBodyShape(ReadOnlySpan<byte> body) =>
        body.Length == DeclaredSize
        && BinaryPrimitives.ReadUInt16LittleEndian(body) == DeclaredSize
        && BinaryPrimitives.ReadUInt16LittleEndian(body[2..]) == PacketType;
}
