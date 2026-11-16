using System.Net;
using System.Net.Sockets;
using ClassicEvolution.Transport;
using Xunit;

namespace ClassicEvolution.Transport.Tests;

public sealed class SocketTransportConnectionTests
{
    [Fact]
    public async Task LoopbackReceivePreservesByteOrderAndReportsCleanEof()
    {
        await using SocketPair pair = await SocketPair.ConnectAsync();
        await using var connection = new SocketTransportConnection(pair.Server);
        await using var pump = new BoundedConnectionPump(connection, receiveBufferSize: 3);
        var handler = new AggregateHandler();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        Task receive = pump.ReceiveUntilEofAsync(handler, timeout.Token).AsTask();
        await pair.Client.SendAsync(new byte[] { 1, 2 }, SocketFlags.None, timeout.Token);
        await pair.Client.SendAsync(new byte[] { 3, 4, 5, 6 }, SocketFlags.None, timeout.Token);
        pair.Client.Shutdown(SocketShutdown.Send);
        await receive;

        Assert.Equal("010203040506", Convert.ToHexString(handler.Bytes.ToArray()));
        Assert.Equal(1, handler.CompletionCount);
    }

    [Fact]
    public async Task ConcurrentFramesAreSerializedWithoutByteInterleaving()
    {
        await using SocketPair pair = await SocketPair.ConnectAsync();
        await using var connection = new SocketTransportConnection(pair.Server);
        await using var pump = new BoundedConnectionPump(connection);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        byte[] first = Enumerable.Repeat((byte)0x11, 8192).ToArray();
        byte[] second = Enumerable.Repeat((byte)0x22, 8192).ToArray();
        Task[] sends =
        [
            pump.SendAllAsync(first, timeout.Token).AsTask(),
            pump.SendAllAsync(second, timeout.Token).AsTask()
        ];
        byte[] received = await ReceiveExactlyAsync(pair.Client, first.Length + second.Length,
            timeout.Token);
        await Task.WhenAll(sends);

        bool firstThenSecond = received[..first.Length].All(value => value == 0x11)
            && received[first.Length..].All(value => value == 0x22);
        bool secondThenFirst = received[..second.Length].All(value => value == 0x22)
            && received[second.Length..].All(value => value == 0x11);
        Assert.True(firstThenSecond || secondThenFirst);
    }

    [Fact]
    public async Task CancelledSocketReceiveFaultsPumpClosed()
    {
        await using SocketPair pair = await SocketPair.ConnectAsync();
        await using var connection = new SocketTransportConnection(pair.Server);
        await using var pump = new BoundedConnectionPump(connection);
        var handler = new AggregateHandler();
        using var cancellation = new CancellationTokenSource();
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pump.ReceiveUntilEofAsync(handler, cancellation.Token).AsTask());
        Assert.True(pump.IsFaulted);
        Assert.Equal(0, handler.CompletionCount);
    }

    [Fact]
    public async Task DisposalClosesSocketAndRejectsFurtherIo()
    {
        await using SocketPair pair = await SocketPair.ConnectAsync();
        var connection = new SocketTransportConnection(pair.Server);
        await connection.DisposeAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        byte[] buffer = new byte[1];
        Assert.Equal(0, await pair.Client.ReceiveAsync(buffer, SocketFlags.None, timeout.Token));
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => connection.SendAsync(new byte[] { 1 }, timeout.Token).AsTask());
    }

    [Fact]
    public void ConstructorRejectsUnconnectedOrDatagramSockets()
    {
        using var stream = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        using var datagram = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        Assert.Throws<ArgumentException>(() => new SocketTransportConnection(stream));
        Assert.Throws<ArgumentException>(() => new SocketTransportConnection(datagram));
    }

    private static async Task<byte[]> ReceiveExactlyAsync(Socket socket, int length,
        CancellationToken cancellationToken)
    {
        byte[] result = new byte[length];
        int received = 0;
        while (received < result.Length)
        {
            int count = await socket.ReceiveAsync(result.AsMemory(received), SocketFlags.None,
                cancellationToken);
            if (count == 0) throw new IOException("Loopback peer closed before the expected bytes arrived.");
            received += count;
        }
        return result;
    }

    private sealed class AggregateHandler : IInboundByteHandler
    {
        public List<byte> Bytes { get; } = [];
        public int CompletionCount { get; private set; }

        public ValueTask OnBytesAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
        {
            Bytes.AddRange(bytes.Span.ToArray());
            return ValueTask.CompletedTask;
        }

        public ValueTask OnCompletedAsync(CancellationToken cancellationToken)
        {
            CompletionCount++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class SocketPair(Socket client, Socket server) : IAsyncDisposable
    {
        public Socket Client { get; } = client;
        public Socket Server { get; } = server;

        public static async Task<SocketPair> ConnectAsync()
        {
            using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream,
                ProtocolType.Tcp);
            listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            listener.Listen(1);
            var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                Task<Socket> accept = listener.AcceptAsync();
                await client.ConnectAsync(listener.LocalEndPoint!);
                return new SocketPair(client, await accept);
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }

        public ValueTask DisposeAsync()
        {
            Client.Dispose();
            Server.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
