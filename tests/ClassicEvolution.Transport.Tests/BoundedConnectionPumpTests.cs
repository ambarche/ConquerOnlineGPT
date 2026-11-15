using ClassicEvolution.Transport;
using Xunit;

namespace ClassicEvolution.Transport.Tests;

public sealed class BoundedConnectionPumpTests
{
    [Fact]
    public async Task ReceiveForwardsArbitraryChunksInOrderAndCompletesOnce()
    {
        await using var connection = new ScriptedConnection(["01", "0203", "040506"]);
        await using var pump = new BoundedConnectionPump(connection, receiveBufferSize: 3);
        var handler = new RecordingHandler();

        await pump.ReceiveUntilEofAsync(handler);

        Assert.Equal(["01", "0203", "040506"], handler.HexChunks);
        Assert.Equal(1, handler.CompletionCount);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => pump.ReceiveUntilEofAsync(handler).AsTask());
    }

    [Fact]
    public async Task SendLoopsOverPartialWritesAndPreservesFrameOrder()
    {
        await using var connection = new ScriptedConnection([], maximumSend: 2);
        await using var pump = new BoundedConnectionPump(connection);

        await Task.WhenAll(
            pump.SendAllAsync(Convert.FromHexString("01020304")).AsTask(),
            pump.SendAllAsync(Convert.FromHexString("AABBCC")).AsTask());

        string combined = Convert.ToHexString(connection.SentBytes.ToArray());
        Assert.Contains(combined, new[] { "01020304AABBCC", "AABBCC01020304" });
    }

    [Fact]
    public async Task QueuedSendOwnsCallerBytes()
    {
        await using var connection = new ScriptedConnection([], maximumSend: 1, pauseFirstSend: true);
        await using var pump = new BoundedConnectionPump(connection);
        byte[] caller = [1, 2, 3];

        Task send = pump.SendAllAsync(caller).AsTask();
        await connection.FirstSendEntered.Task;
        caller.AsSpan().Fill(9);
        connection.ContinueFirstSend.TrySetResult();
        await send;

        Assert.Equal("010203", Convert.ToHexString(connection.SentBytes.ToArray()));
    }

    [Fact]
    public async Task OversizeSendIsRejectedBeforeTransportUseWithoutFaultingPump()
    {
        await using var connection = new ScriptedConnection([]);
        await using var pump = new BoundedConnectionPump(connection, maximumOutboundBytes: 3);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => pump.SendAllAsync(new byte[4]).AsTask());
        await pump.SendAllAsync(new byte[] { 1, 2, 3 });
        Assert.Equal(3, connection.SentBytes.Count);
    }

    [Fact]
    public async Task ZeroOrOversizeSendCountFaultsClosed()
    {
        foreach (int invalidCount in new[] { 0, 99 })
        {
            await using var connection = new ScriptedConnection([], forcedSendCount: invalidCount);
            await using var pump = new BoundedConnectionPump(connection);
            await Assert.ThrowsAsync<IOException>(
                () => pump.SendAllAsync(new byte[] { 1 }).AsTask());
            Assert.True(pump.IsFaulted);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => pump.SendAllAsync(new byte[] { 2 }).AsTask());
        }
    }

    [Fact]
    public async Task HandlerFailureFaultsPumpAndDoesNotSignalCleanEof()
    {
        await using var connection = new ScriptedConnection(["01"]);
        await using var pump = new BoundedConnectionPump(connection);
        var handler = new RecordingHandler(throwOnBytes: true);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => pump.ReceiveUntilEofAsync(handler).AsTask());
        Assert.True(pump.IsFaulted);
        Assert.Equal(0, handler.CompletionCount);
    }

    [Theory]
    [InlineData(0)] [InlineData(1048577)]
    public void InvalidReceiveBufferSizeIsRejected(int size)
    {
        var connection = new ScriptedConnection([]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundedConnectionPump(connection, size));
    }

    private sealed class RecordingHandler(bool throwOnBytes = false) : IInboundByteHandler
    {
        public List<string> HexChunks { get; } = [];
        public int CompletionCount { get; private set; }

        public ValueTask OnBytesAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
        {
            if (throwOnBytes) throw new InvalidDataException("synthetic handler failure");
            HexChunks.Add(Convert.ToHexString(bytes.Span));
            return ValueTask.CompletedTask;
        }

        public ValueTask OnCompletedAsync(CancellationToken cancellationToken)
        {
            CompletionCount++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ScriptedConnection : ITransportConnection
    {
        private readonly Queue<byte[]> _receives;
        private readonly int _maximumSend;
        private readonly int? _forcedSendCount;
        private readonly bool _pauseFirstSend;
        private bool _firstSend = true;

        public ScriptedConnection(IEnumerable<string> receives, int maximumSend = int.MaxValue,
            int? forcedSendCount = null, bool pauseFirstSend = false)
        {
            _receives = new Queue<byte[]>(receives.Select(Convert.FromHexString));
            _maximumSend = maximumSend;
            _forcedSendCount = forcedSendCount;
            _pauseFirstSend = pauseFirstSend;
        }

        public List<byte> SentBytes { get; } = [];
        public TaskCompletionSource FirstSendEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ContinueFirstSend { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (_receives.Count == 0) return ValueTask.FromResult(0);
            byte[] next = _receives.Dequeue();
            next.CopyTo(buffer);
            return ValueTask.FromResult(next.Length);
        }

        public async ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (_forcedSendCount.HasValue) return _forcedSendCount.Value;
            if (_pauseFirstSend && _firstSend)
            {
                _firstSend = false;
                FirstSendEntered.TrySetResult();
                await ContinueFirstSend.Task.WaitAsync(cancellationToken);
            }
            int count = Math.Min(_maximumSend, buffer.Length);
            SentBytes.AddRange(buffer.Span[..count].ToArray());
            return count;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
