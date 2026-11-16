using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using ClassicEvolution.Transport;
using Xunit;

namespace ClassicEvolution.Transport.Tests;

public sealed class TcpSessionServerTests
{
    [Fact]
    public async Task RealListenerProcessesArbitrarilySplitBytesAndCleanDisconnect()
    {
        var handler = new CaptureHandler();
        var audit = new RecordingSessionAudit();
        await using var server = CreateServer(handler, audit);
        await server.StartAsync();
        using var client = await ConnectAsync(server.LocalEndPoint);

        foreach (byte value in new byte[] { 1, 2, 3, 4, 5 })
            await client.SendAsync(new[] { value }, SocketFlags.None);
        client.Shutdown(SocketShutdown.Send);

        Assert.Equal("0102030405", Convert.ToHexString(await handler.Captured.Task.WaitAsync(
            TimeSpan.FromSeconds(5))));
        await audit.WaitForAsync(TransportSessionOutcome.Completed, 1);
        await server.StopAsync();
        Assert.Equal(0, server.ActiveSessions);
    }

    [Fact]
    public async Task IdleConnectionTimesOutAndIsClosed()
    {
        var audit = new RecordingSessionAudit();
        await using var server = CreateServer(new DrainHandler(), audit, new TcpServerOptions
        {
            MaximumConcurrentConnections = 4,
            MaximumConnectionsPerAddress = 4,
            IoLimits = IoLimits(receiveTimeout: TimeSpan.FromMilliseconds(100))
        });
        await server.StartAsync();
        using var client = await ConnectAsync(server.LocalEndPoint);

        await audit.WaitForAsync(TransportSessionOutcome.TimedOut, 1);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        Assert.Equal(0, await client.ReceiveAsync(new byte[1], SocketFlags.None, timeout.Token));
    }

    [Fact]
    public async Task ConnectionCapacityRejectsOverloadWithoutStartingHandler()
    {
        var handler = new BlockingHandler();
        var audit = new RecordingSessionAudit();
        await using var server = CreateServer(handler, audit, new TcpServerOptions
        {
            MaximumConcurrentConnections = 1,
            MaximumConnectionsPerAddress = 1,
            IoLimits = IoLimits()
        });
        await server.StartAsync();
        using var first = await ConnectAsync(server.LocalEndPoint);
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var second = await ConnectAsync(server.LocalEndPoint);

        await audit.WaitForAsync(TransportSessionOutcome.RejectedOverload, 1);
        Assert.Equal(1, handler.Invocations);
        Assert.Equal(1, server.RejectedConnections);
        handler.Release.TrySetResult();
        first.Shutdown(SocketShutdown.Send);
        await audit.WaitForAsync(TransportSessionOutcome.Completed, 1);
    }

    [Fact]
    public async Task PerAddressCapacityRejectsEvenWhenGlobalCapacityRemains()
    {
        var handler = new BlockingHandler();
        var audit = new RecordingSessionAudit();
        await using var server = CreateServer(handler, audit, new TcpServerOptions
        {
            MaximumConcurrentConnections = 2,
            MaximumConnectionsPerAddress = 1,
            IoLimits = IoLimits()
        });
        await server.StartAsync();
        using var first = await ConnectAsync(server.LocalEndPoint);
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var second = await ConnectAsync(server.LocalEndPoint);

        await audit.WaitForAsync(TransportSessionOutcome.RejectedOverload, 1);
        Assert.Equal(1, handler.Invocations);
        Assert.Equal(1, server.ActiveSessions);
        handler.Release.TrySetResult();
        first.Shutdown(SocketShutdown.Send);
        await audit.WaitForAsync(TransportSessionOutcome.Completed, 1);
    }

    [Fact]
    public async Task InboundByteBudgetTerminatesAbusiveSession()
    {
        var audit = new RecordingSessionAudit();
        await using var server = CreateServer(new DrainHandler(receiveBufferSize: 4), audit,
            new TcpServerOptions
            {
                MaximumConcurrentConnections = 4,
                MaximumConnectionsPerAddress = 4,
                IoLimits = IoLimits(maximumOperationBytes: 4, maximumSessionBytes: 4)
            });
        await server.StartAsync();
        using var client = await ConnectAsync(server.LocalEndPoint);
        await client.SendAsync(new byte[8], SocketFlags.None);

        await audit.WaitForAsync(TransportSessionOutcome.LimitExceeded, 1);
    }

    [Fact]
    public async Task GracefulShutdownCancelsAndDrainsActiveSession()
    {
        var handler = new BlockingHandler();
        var audit = new RecordingSessionAudit();
        await using var server = CreateServer(handler, audit);
        await server.StartAsync();
        using var client = await ConnectAsync(server.LocalEndPoint);
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await server.StopAsync();

        Assert.Equal(0, server.ActiveSessions);
        await audit.WaitForAsync(TransportSessionOutcome.Cancelled, 1);
    }

    [Fact]
    public async Task ConcurrentShortConnectionLoadCompletesWithinBounds()
    {
        const int clients = 32;
        var handler = new CountingDrainHandler(clients);
        var audit = new RecordingSessionAudit();
        await using var server = CreateServer(handler, audit, new TcpServerOptions
        {
            Backlog = clients,
            MaximumConcurrentConnections = clients,
            MaximumConnectionsPerAddress = clients,
            IoLimits = IoLimits()
        });
        await server.StartAsync();

        await Task.WhenAll(Enumerable.Range(0, clients).Select(async value =>
        {
            using Socket client = await ConnectAsync(server.LocalEndPoint);
            await client.SendAsync(new[] { (byte)value }, SocketFlags.None);
            client.Shutdown(SocketShutdown.Send);
        }));
        await handler.AllCompleted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await audit.WaitForAsync(TransportSessionOutcome.Completed, clients);

        Assert.Equal(clients, server.AcceptedConnections);
        Assert.Equal(0, server.RejectedConnections);
        Assert.Equal(clients, handler.Completions);
    }

    private static TcpSessionServer CreateServer(ITransportSessionHandler handler,
        ITransportSessionAuditSink audit, TcpServerOptions? options = null) => new(
        new IPEndPoint(IPAddress.Loopback, 0), options ?? new TcpServerOptions
        {
            MaximumConcurrentConnections = 64,
            MaximumConnectionsPerAddress = 64,
            IoLimits = IoLimits()
        }, handler, audit);

    private static TransportIoLimits IoLimits(int maximumOperationBytes = 4096,
        long maximumSessionBytes = 1024 * 1024, TimeSpan? receiveTimeout = null) => new()
        {
            MaximumOperationBytes = maximumOperationBytes,
            MaximumInboundBytes = maximumSessionBytes,
            MaximumOutboundBytes = maximumSessionBytes,
            ReceiveTimeout = receiveTimeout ?? TimeSpan.FromSeconds(2),
            SendTimeout = TimeSpan.FromSeconds(2)
        };

    private static async Task<Socket> ConnectAsync(IPEndPoint endpoint)
    {
        var socket = new Socket(endpoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await socket.ConnectAsync(endpoint, timeout.Token);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private sealed class CaptureHandler : ITransportSessionHandler
    {
        public TaskCompletionSource<byte[]> Captured { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask HandleAsync(TransportSessionContext context,
            ITransportConnection connection, CancellationToken cancellationToken)
        {
            await using var pump = new BoundedConnectionPump(connection, receiveBufferSize: 2);
            var inbound = new CaptureInbound();
            await pump.ReceiveUntilEofAsync(inbound, cancellationToken);
            Captured.TrySetResult(inbound.Bytes.ToArray());
        }
    }

    private sealed class DrainHandler(int receiveBufferSize = 4096) : ITransportSessionHandler
    {
        public async ValueTask HandleAsync(TransportSessionContext context,
            ITransportConnection connection, CancellationToken cancellationToken)
        {
            await using var pump = new BoundedConnectionPump(connection, receiveBufferSize);
            await pump.ReceiveUntilEofAsync(new CaptureInbound(), cancellationToken);
        }
    }

    private sealed class CountingDrainHandler(int target) : ITransportSessionHandler
    {
        private int _completions;
        public int Completions => Volatile.Read(ref _completions);
        public TaskCompletionSource AllCompleted { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask HandleAsync(TransportSessionContext context,
            ITransportConnection connection, CancellationToken cancellationToken)
        {
            await using var pump = new BoundedConnectionPump(connection);
            await pump.ReceiveUntilEofAsync(new CaptureInbound(), cancellationToken);
            if (Interlocked.Increment(ref _completions) == target) AllCompleted.TrySetResult();
        }
    }

    private sealed class BlockingHandler : ITransportSessionHandler
    {
        private int _invocations;
        public int Invocations => Volatile.Read(ref _invocations);
        public TaskCompletionSource Started { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask HandleAsync(TransportSessionContext context,
            ITransportConnection connection, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _invocations);
            Started.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
        }
    }

    private sealed class CaptureInbound : IInboundByteHandler
    {
        public List<byte> Bytes { get; } = [];
        public ValueTask OnBytesAsync(ReadOnlyMemory<byte> bytes,
            CancellationToken cancellationToken)
        {
            Bytes.AddRange(bytes.Span.ToArray());
            return ValueTask.CompletedTask;
        }
        public ValueTask OnCompletedAsync(CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }

    private sealed class RecordingSessionAudit : ITransportSessionAuditSink
    {
        private readonly ConcurrentQueue<TransportSessionEvent> _events = new();
        private readonly SemaphoreSlim _signal = new(0);
        public IReadOnlyCollection<TransportSessionEvent> Events => _events.ToArray();

        public ValueTask AppendAsync(TransportSessionEvent sessionEvent,
            CancellationToken cancellationToken = default)
        {
            _events.Enqueue(sessionEvent);
            _signal.Release();
            return ValueTask.CompletedTask;
        }

        public async Task WaitForAsync(TransportSessionOutcome outcome, int count)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (_events.Count(item => item.Outcome == outcome) < count)
                await _signal.WaitAsync(timeout.Token);
        }
    }
}
