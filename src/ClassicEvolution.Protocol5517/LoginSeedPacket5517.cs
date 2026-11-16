using System.Buffers.Binary;

namespace ClassicEvolution.Protocol5517;

/// <summary>
/// The only outbound 5517 login message currently confirmed both in the physical
/// client and by independent legacy references. Runtime acceptance is still untested.
/// </summary>
public static class LoginSeedPacket5517
{
    public const ushort DeclaredSize = 8;
    public const ushort PacketType = 1059;

    public static byte[] Encode(uint seed)
    {
        byte[] packet = new byte[DeclaredSize];
        BinaryPrimitives.WriteUInt16LittleEndian(packet, DeclaredSize);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(2), PacketType);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(4), seed);
        return packet;
    }
}
