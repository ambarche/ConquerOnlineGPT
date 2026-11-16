using ClassicEvolution.Transport;
using Xunit;

namespace ClassicEvolution.Transport.Tests;

public sealed class GuardedTransportConnectionTests
{
    [Fact]
    public async Task IdleReceiveDeadlineThrowsTimeout()
    {
        await using var connection = new GuardedTransportConnection(new BlockingConnection(),
            Limits(receiveTimeout: TimeSpan.FromMilliseconds(50)));
        await Assert.ThrowsAsync<TimeoutException>(() =>
            connection.ReceiveAsync(new byte[4], CancellationToken.None).AsTask());
    }

    [Fact]
    public async Task ExternalCancellationRemainsCancellation()
    {
        await using var connection = new GuardedTransportConnection(new BlockingConnection(),
            Limits(receiveTimeout: TimeSpan.FromSeconds(5)));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            connection.ReceiveAsync(new byte[4], cancellation.Token).AsTask());
    }

    [Fact]
    public async Task CumulativeInboundBudgetFaultsBeforeBytesReachHandler()
    {
        await using var connection = new GuardedTransportConnection(
            new ScriptedConnection([new byte[4], new byte[4]]), Limits(maximumBytes: 4));
        Assert.Equal(4, await connection.ReceiveAsync(new byte[4], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            connection.ReceiveAsync(new byte[4], CancellationToken.None).AsTask());
    }

    [Fact]
    public async Task OversizedOperationIsRejectedBeforeInnerTransport()
    {
        var inner = new ScriptedConnection([]);
        await using var connection = new GuardedTransportConnection(inner, Limits());
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            connection.SendAsync(new byte[5], CancellationToken.None).AsTask());
        Assert.Equal(0, inner.SendCalls);
    }

    [Fact]
    public async Task CumulativeOutboundBudgetRejectsBeforeExtraBytesAreSent()
    {
        var inner = new ScriptedConnection([]);
        await using var connection = new GuardedTransportConnection(inner, Limits());

        Assert.Equal(4, await connection.SendAsync(new byte[4], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            connection.SendAsync(new byte[1], CancellationToken.None).AsTask());

        Assert.Equal(1, inner.SendCalls);
        Assert.Equal(4, connection.OutboundBytes);
    }

    private static TransportIoLimits Limits(TimeSpan? receiveTimeout = null,
        long maximumBytes = 4) => new()
        {
            MaximumOperationBytes = 4,
            MaximumInboundBytes = maximumBytes,
            MaximumOutboundBytes = maximumBytes,
            ReceiveTimeout = receiveTimeout ?? TimeSpan.FromSeconds(1),
            SendTimeout = TimeSpan.FromSeconds(1)
        };

    private sealed class BlockingConnection : ITransportConnection
    {
        public async ValueTask<int> ReceiveAsync(Memory<byte> buffer,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken) => ValueTask.FromResult(buffer.Length);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class ScriptedConnection(IEnumerable<byte[]> receives) : ITransportConnection
    {
        private readonly Queue<byte[]> _receives = new(receives);
        public int SendCalls { get; private set; }

        public ValueTask<int> ReceiveAsync(Memory<byte> buffer,
            CancellationToken cancellationToken)
        {
            if (_receives.Count == 0) return ValueTask.FromResult(0);
            byte[] next = _receives.Dequeue();
            next.CopyTo(buffer);
            return ValueTask.FromResult(next.Length);
        }

        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken)
        {
            SendCalls++;
            return ValueTask.FromResult(buffer.Length);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
