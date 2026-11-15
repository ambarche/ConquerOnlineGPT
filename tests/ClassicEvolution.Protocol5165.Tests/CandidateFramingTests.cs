using ClassicEvolution.Protocol5165;
using Xunit;

namespace ClassicEvolution.Protocol5165.Tests;

public sealed class CandidateFramingTests
{
    // Hand-authored SYNTHETIC envelope, not a real 5165 client capture or packet layout.
    private static readonly byte[] Fixture = Convert.FromHexString("08003412AABBCCDD5451536572766572");

    [Fact]
    public void ReadsLittleEndianHeaderPayloadAndOpaqueTrailerWithoutConsumingFollowingFrame()
    {
        var input = Fixture.Concat(Fixture).ToArray();
        var status = new CandidateGameFrameReader().Read(input, out var frame, out int consumed, out var error);
        Assert.Equal(FrameReadStatus.Complete, status);
        Assert.Null(error);
        Assert.Equal(Fixture.Length, consumed);
        Assert.Equal((ushort)0x1234, frame!.PacketType);
        Assert.Equal((ushort)8, frame.DeclaredLength);
        Assert.Equal(Convert.FromHexString("AABBCCDD"), frame.Payload.ToArray());
        Assert.Equal(Convert.FromHexString("5451536572766572"), frame.Trailer.ToArray());
        input[4] = 0;
        Assert.Equal(0xAA, frame.Payload.Span[0]);
    }

    [Fact]
    public void EveryIncompletePrefixRequestsMoreDataWithoutConsumption()
    {
        for (int size = 0; size < Fixture.Length; size++)
        {
            var result = new CandidateGameFrameReader().Read(Fixture.AsSpan(0, size), out var frame, out int used, out var error);
            Assert.Equal(FrameReadStatus.NeedMoreData, result);
            Assert.Null(frame);
            Assert.Null(error);
            Assert.Equal(0, used);
        }
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4097)] [InlineData(65535)]
    public void RejectsInvalidOrOversizeLengthBeforeBodyArrives(int size)
    {
        byte[] header = [(byte)(size & 255), (byte)(size >> 8)];
        Assert.Equal(FrameReadStatus.InvalidData, new CandidateGameFrameReader().Read(header, out var frame, out int used, out var error));
        Assert.Null(frame);
        Assert.Equal(0, used);
        Assert.NotNull(error);
    }

    [Fact]
    public void UnknownTrailerBytesArePreservedWithoutClaimingClientMarkerValidation()
    {
        var input = Fixture.ToArray();
        input.AsSpan(8).Fill(0xFE);
        Assert.Equal(FrameReadStatus.Complete, new CandidateGameFrameReader().Read(input, out var frame, out _, out _));
        Assert.All(frame!.Trailer.ToArray(), b => Assert.Equal(0xFE, b));
    }

    [Fact]
    public void EveryTcpSplitAcrossTwoCoalescedFramesProducesIdenticalPackets()
    {
        var input = Fixture.Concat(Fixture).ToArray();
        for (int split = 0; split <= input.Length; split++)
        {
            var packets = new List<CandidateGameFrame>();
            var decoder = new CandidateGameStreamDecoder();
            decoder.Append(input.AsSpan(0, split), packets.Add);
            decoder.Append(input.AsSpan(split), packets.Add);
            decoder.Complete();
            Assert.Equal(2, packets.Count);
            Assert.All(packets, p => Assert.Equal(Fixture, p.Bytes.ToArray()));
            Assert.Equal(0, decoder.PendingByteCount);
        }
    }

    [Fact]
    public void OneByteChunksRetainPartialFrames()
    {
        var decoder = new CandidateGameStreamDecoder();
        var packets = new List<CandidateGameFrame>();
        foreach (byte value in Fixture) decoder.Append(new byte[] { value }, packets.Add);
        decoder.Complete();
        Assert.Single(packets);
    }

    [Fact]
    public void TruncatedStreamFailsExplicitlyAndCannotResume()
    {
        var decoder = new CandidateGameStreamDecoder();
        decoder.Append(Fixture.AsSpan(0, 5), _ => Assert.Fail("Incomplete packet emitted"));
        Assert.Equal(5, decoder.PendingByteCount);
        Assert.Throws<InvalidDataException>(decoder.Complete);
        Assert.True(decoder.IsFaulted);
        Assert.Throws<InvalidOperationException>(() => decoder.Append(Fixture, _ => { }));
    }

    [Fact]
    public void MalformedLengthFaultsWithoutEmittingPacket()
    {
        var decoder = new CandidateGameStreamDecoder();
        Assert.Throws<InvalidDataException>(() => decoder.Append(new byte[] { 0xFF, 0xFF }, _ => Assert.Fail("Malformed packet emitted")));
        Assert.True(decoder.IsFaulted);
        Assert.Throws<InvalidOperationException>(decoder.Complete);
    }

    [Theory]
    [InlineData(4)] [InlineData(4096)] [InlineData(65535)]
    public void SupportsConfiguredBoundaryIncludingLargestRepresentableLength(int length)
    {
        var bytes = new byte[length + 8];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)length);
        int emitted = 0;
        var decoder = new CandidateGameStreamDecoder(length);
        decoder.Append(bytes, frame => { Assert.Equal(bytes.Length, frame.Bytes.Length); emitted++; });
        decoder.Complete();
        Assert.Equal(1, emitted);
    }

    [Fact]
    public void RecursiveAppendIsRejectedBeforeItCanChangePendingState()
    {
        var decoder = new CandidateGameStreamDecoder();
        var input = Fixture.Concat(Fixture).ToArray();
        int emitted = 0;

        decoder.Append(input, _ =>
        {
            Assert.Throws<InvalidOperationException>(() =>
                decoder.Append(Fixture.AsSpan(0, 5), _ => Assert.Fail("Recursive packet emitted")));
            Assert.Equal(0, decoder.PendingByteCount);
            emitted++;
        });

        decoder.Complete();
        Assert.Equal(2, emitted);
        Assert.False(decoder.IsFaulted);
    }

    [Fact]
    public void CompleteFromCallbackIsRejectedWithoutFaultingCaughtCall()
    {
        var decoder = new CandidateGameStreamDecoder();

        decoder.Append(Fixture, _ => Assert.Throws<InvalidOperationException>(decoder.Complete));

        decoder.Complete();
        Assert.False(decoder.IsFaulted);
    }

    [Fact]
    public void SuccessfulCompletionIsIdempotentAndRejectsFurtherInput()
    {
        var decoder = new CandidateGameStreamDecoder();
        decoder.Append(Fixture, _ => { });

        decoder.Complete();
        decoder.Complete();

        Assert.Throws<InvalidOperationException>(() => decoder.Append(Fixture, _ => { }));
        Assert.False(decoder.IsFaulted);
        Assert.Equal(0, decoder.PendingByteCount);
    }

    [Fact]
    public void CallbackFailureStopsCoalescedInputAndFaultsDecoder()
    {
        var decoder = new CandidateGameStreamDecoder();
        int emitted = 0;
        var failure = new IOException("Consumer failed.");

        var actual = Assert.Throws<IOException>(() => decoder.Append(Fixture.Concat(Fixture).ToArray(), _ =>
        {
            emitted++;
            throw failure;
        }));

        Assert.Same(failure, actual);
        Assert.Equal(1, emitted);
        Assert.True(decoder.IsFaulted);
        Assert.Throws<InvalidOperationException>(decoder.Complete);
        Assert.Throws<InvalidOperationException>(() => decoder.Append(Fixture, _ => { }));
    }

    [Fact]
    public void MalformedHeaderAfterValidFrameStopsWithoutResynchronization()
    {
        var decoder = new CandidateGameStreamDecoder();
        var input = Fixture.Concat(new byte[] { 0, 0 }).Concat(Fixture).ToArray();
        int emitted = 0;

        Assert.Throws<InvalidDataException>(() => decoder.Append(input, _ => emitted++));

        Assert.Equal(1, emitted);
        Assert.True(decoder.IsFaulted);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(65536)]
    public void RejectsResourceCapsOutsideRepresentableFrameLength(int maximumLength)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CandidateGameFrameReader(maximumLength));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CandidateGameStreamDecoder(maximumLength));
    }
}
