using System.Buffers.Binary;
using Xunit;

namespace ClassicEvolution.Protocol5517.Tests;

public sealed class VerifiedMessageTests
{
    [Fact]
    public void SeedEncoderWritesConfirmedLittleEndianLayout()
    {
        byte[] packet = LoginSeedPacket5517.Encode(0x1234_5678);

        Assert.Equal(new byte[] { 0x08, 0x00, 0x23, 0x04, 0x78, 0x56, 0x34, 0x12 }, packet);
    }

    [Fact]
    public void GameConnectParserReadsOnlyConfirmedDecryptedShape()
    {
        byte[] body = new byte[GameConnectMessage5517.DeclaredSize];
        BinaryPrimitives.WriteUInt16LittleEndian(body, GameConnectMessage5517.DeclaredSize);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), GameConnectMessage5517.PacketType);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4), 0x1122_3344);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 0x5566_7788);
        for (int index = 0; index < 16; index++) body[12 + index] = (byte)(index + 1);

        Assert.True(GameConnectMessage5517.TryParseDecryptedBody(body, out var message));
        Assert.NotNull(message);
        Assert.Equal(0x1122_3344u, message.FieldAtOffset4);
        Assert.Equal(0x5566_7788u, message.FieldAtOffset8);
        Assert.Equal(Enumerable.Range(1, 16).Select(value => (byte)value),
            message.OpaqueFieldAtOffset12.ToArray());

        body[12] = 0xff;
        Assert.Equal(1, message.OpaqueFieldAtOffset12.Span[0]);
    }

    [Theory]
    [InlineData(27, 1052)]
    [InlineData(29, 1052)]
    [InlineData(28, 1051)]
    [InlineData(28, 1053)]
    public void GameConnectParserRejectsUnconfirmedShapes(int length, ushort type)
    {
        byte[] body = new byte[length];
        if (length >= 4)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(body, (ushort)length);
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), type);
        }

        Assert.False(GameConnectMessage5517.TryParseDecryptedBody(body, out var message));
        Assert.Null(message);
    }

    [Fact]
    public void GameConnectParserRejectsMismatchedDeclaredLength()
    {
        byte[] body = new byte[GameConnectMessage5517.DeclaredSize];
        BinaryPrimitives.WriteUInt16LittleEndian(body, 24);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), GameConnectMessage5517.PacketType);

        Assert.False(GameConnectMessage5517.TryParseDecryptedBody(body, out _));
    }
}
