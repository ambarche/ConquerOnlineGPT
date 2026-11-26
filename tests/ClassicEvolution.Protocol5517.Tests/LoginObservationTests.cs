using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using ClassicEvolution.Transport;
using Xunit;

namespace ClassicEvolution.Protocol5517.Tests;

public sealed class LoginObservationTests
{
    [Fact]
    public async Task ProbeHandlesPartialSendAndCountsSplitReplyWithoutPayloadLogging()
    {
        byte[] secretLikePayload = "dummy-user:do-not-log"u8.ToArray();
        var connection = new ScriptedConnection([secretLikePayload[..5], secretLikePayload[5..]], 3);
        var audit = new RecordingObservationAudit();
        var handler = new LoginObservationSessionHandler(audit, seedFactory: () => 0x1234_5678);

        await handler.HandleAsync(new(7, "127.0.0.1", DateTimeOffset.UtcNow),
            connection, CancellationToken.None);

        Assert.Equal(LoginSeedPacket5517.Encode(0x1234_5678), connection.SentBytes);
        Assert.Collection(audit.Events,
            item => Assert.Equal(LoginObservationOutcome.SeedSent, item.Outcome),
            item =>
            {
                Assert.Equal(LoginObservationOutcome.ClientBytesObserved, item.Outcome);
                Assert.Equal(secretLikePayload.Length, item.ObservedByteCount);
                Assert.Equal("client_eof", item.CompletionReason);
            });
        string json = JsonSerializer.Serialize(audit.Events);
        Assert.DoesNotContain("dummy-user", json, StringComparison.Ordinal);
        Assert.DoesNotContain("do-not-log", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProbeReportsTimeoutWithoutClaimingAuthentication()
    {
        var connection = new ScriptedConnection([], 8, timeoutWhenEmpty: true);
        var audit = new RecordingObservationAudit();
        var handler = new LoginObservationSessionHandler(audit, seedFactory: () => 1);

        await handler.HandleAsync(new(8, "127.0.0.1", DateTimeOffset.UtcNow),
            connection, CancellationToken.None);

        LoginObservationEvent final = Assert.Single(audit.Events,
            item => item.Outcome == LoginObservationOutcome.NoClientResponse);
        Assert.Equal("receive_timeout", final.CompletionReason);
        Assert.Equal(0, final.ObservedByteCount);
    }

    [Fact]
    public async Task ProbeReportsDisconnectBeforeClientReply()
    {
        var connection = new ScriptedConnection([], 8);
        var audit = new RecordingObservationAudit();
        var handler = new LoginObservationSessionHandler(audit, seedFactory: () => 1);

        await handler.HandleAsync(new(10, "127.0.0.1", DateTimeOffset.UtcNow),
            connection, CancellationToken.None);

        LoginObservationEvent final = Assert.Single(audit.Events,
            item => item.Outcome == LoginObservationOutcome.NoClientResponse);
        Assert.Equal("client_eof", final.CompletionReason);
        Assert.Equal(0, final.ObservedByteCount);
    }

    [Fact]
    public async Task UnknownReplyIsOpaqueEvidenceAndNeverAnAuthenticationResult()
    {
        var connection = new ScriptedConnection([new byte[] { 0xff, 0x00, 0x01 }], 8);
        var audit = new RecordingObservationAudit();
        var handler = new LoginObservationSessionHandler(audit, seedFactory: () => 1);

        await handler.HandleAsync(new(11, "127.0.0.1", DateTimeOffset.UtcNow),
            connection, CancellationToken.None);

        LoginObservationEvent final = Assert.Single(audit.Events,
            item => item.Outcome == LoginObservationOutcome.ClientBytesObserved);
        Assert.Equal(3, final.ObservedByteCount);
        Assert.DoesNotContain(audit.Events,
            item => item.CompletionReason.Contains("auth", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ProbeStopsAtObservationLimit()
    {
        var connection = new ScriptedConnection([new byte[8]], 8);
        var audit = new RecordingObservationAudit();
        var handler = new LoginObservationSessionHandler(audit, maximumObservedBytes: 4,
            seedFactory: () => 2);

        await handler.HandleAsync(new(9, "127.0.0.1", DateTimeOffset.UtcNow),
            connection, CancellationToken.None);

        LoginObservationEvent final = Assert.Single(audit.Events,
            item => item.Outcome == LoginObservationOutcome.ObservationLimitReached);
        Assert.Equal(4, final.ObservedByteCount);
    }

    [Fact]
    public async Task RealLoopbackProbeSendsSeedAndSanitizesFragmentedClientBytes()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var audit = new RecordingObservationAudit();
        var handler = new LoginObservationSessionHandler(audit, seedFactory: () => 0x1020_3040);
        var options = new TcpServerOptions
        {
            MaximumConcurrentConnections = 2,
            MaximumConnectionsPerAddress = 2,
            IoLimits = new TransportIoLimits
            {
                MaximumOperationBytes = 4096,
                MaximumInboundBytes = 4096,
                MaximumOutboundBytes = 4096,
                ReceiveTimeout = TimeSpan.FromSeconds(1),
                SendTimeout = TimeSpan.FromSeconds(1)
            }
        };
        await using var server = new TcpSessionServer(new(IPAddress.Loopback, 0), options, handler);
        await server.StartAsync(timeout.Token);

        using (var client = new TcpClient(AddressFamily.InterNetwork))
        {
            await client.ConnectAsync(server.LocalEndPoint, timeout.Token);
            NetworkStream stream = client.GetStream();
            byte[] seed = new byte[LoginSeedPacket5517.DeclaredSize];
            await stream.ReadExactlyAsync(seed, timeout.Token);
            Assert.Equal(LoginSeedPacket5517.Encode(0x1020_3040), seed);
            await stream.WriteAsync("dummy-"u8.ToArray(), timeout.Token);
            await stream.WriteAsync("password"u8.ToArray(), timeout.Token);
        }

        LoginObservationEvent final = await audit.FinalEvent.Task.WaitAsync(timeout.Token);
        Assert.Equal(LoginObservationOutcome.ClientBytesObserved, final.Outcome);
        Assert.Equal(14, final.ObservedByteCount);
        string json = JsonSerializer.Serialize(audit.Events);
        Assert.DoesNotContain("dummy-password", json, StringComparison.Ordinal);
        await server.StopAsync(timeout.Token);
    }

    [Fact]
    public async Task ProbeBoundsTotalObservationAfterPartialReply()
    {
        await using var connection = new WaitingConnection();
        var audit = new RecordingObservationAudit();
        var handler = new LoginObservationSessionHandler(audit, seedFactory: () => 1,
            maximumObservationDuration: TimeSpan.FromMilliseconds(150));

        using var failSafe = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await handler.HandleAsync(new(12, "127.0.0.1", DateTimeOffset.UtcNow),
            connection, failSafe.Token);

        LoginObservationEvent final = Assert.Single(audit.Events,
            item => item.Outcome == LoginObservationOutcome.ClientBytesObserved);
        Assert.Equal(1, final.ObservedByteCount);
        Assert.Equal("observation_deadline", final.CompletionReason);
    }

    [Fact]
    public async Task CallerCancellationIsNotMisreportedAsObservationDeadline()
    {
        await using var connection = new WaitingConnection();
        var audit = new RecordingObservationAudit();
        var handler = new LoginObservationSessionHandler(audit, seedFactory: () => 1);
        using var stop = new CancellationTokenSource();
        Task running = handler.HandleAsync(new(13, "127.0.0.1", DateTimeOffset.UtcNow),
            connection, stop.Token).AsTask();
        await connection.Waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        Assert.Single(audit.Events);
        Assert.Equal(LoginObservationOutcome.SeedSent, audit.Events[0].Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(61)]
    public void RejectsInvalidTotalObservationDuration(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LoginObservationSessionHandler(
            maximumObservationDuration: TimeSpan.FromSeconds(seconds)));
    }

    private sealed class WaitingConnection : ITransportConnection
    {
        private bool _sentFirstByte;
        public TaskCompletionSource Waiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!_sentFirstByte)
            {
                buffer.Span[0] = 0x42;
                _sentFirstByte = true;
                return 1;
            }
            Waiting.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
            => ValueTask.FromResult(buffer.Length);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RecordingObservationAudit : ILoginObservationAuditSink
    {
        private readonly object _gate = new();
        public List<LoginObservationEvent> Events { get; } = [];
        public TaskCompletionSource<LoginObservationEvent> FinalEvent { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public ValueTask AppendAsync(LoginObservationEvent observation,
            CancellationToken cancellationToken = default)
        {
            lock (_gate) Events.Add(observation);
            if (observation.Outcome != LoginObservationOutcome.SeedSent)
                FinalEvent.TrySetResult(observation);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ScriptedConnection(IEnumerable<byte[]> chunks, int maximumSend,
        bool timeoutWhenEmpty = false) : ITransportConnection
    {
        private readonly Queue<byte[]> _chunks = new(chunks);
        private readonly MemoryStream _sent = new();
        public byte[] SentBytes => _sent.ToArray();

        public ValueTask<int> ReceiveAsync(Memory<byte> buffer,
            CancellationToken cancellationToken)
        {
            if (_chunks.Count == 0)
            {
                return timeoutWhenEmpty
                    ? ValueTask.FromException<int>(new TimeoutException())
                    : ValueTask.FromResult(0);
            }
            byte[] chunk = _chunks.Dequeue();
            int count = Math.Min(chunk.Length, buffer.Length);
            chunk.AsSpan(0, count).CopyTo(buffer.Span);
            if (count < chunk.Length) _chunks.Enqueue(chunk[count..]);
            return ValueTask.FromResult(count);
        }

        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken)
        {
            int count = Math.Min(maximumSend, buffer.Length);
            _sent.Write(buffer.Span[..count]);
            return ValueTask.FromResult(count);
        }

        public ValueTask DisposeAsync()
        {
            _sent.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
