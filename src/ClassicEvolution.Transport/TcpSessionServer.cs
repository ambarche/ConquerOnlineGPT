using System.Net;
using System.Net.Sockets;

namespace ClassicEvolution.Transport;

public sealed record TcpServerOptions
{
    public int Backlog { get; init; } = 128;
    public int MaximumConcurrentConnections { get; init; } = 128;
    public int MaximumConnectionsPerAddress { get; init; } = 8;
    public TimeSpan GracefulShutdownTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TransportIoLimits IoLimits { get; init; } = new();

    public void Validate()
    {
        if (Backlog is < 1 or > 65_535) throw new ArgumentOutOfRangeException(nameof(Backlog));
        if (MaximumConcurrentConnections is < 1 or > 100_000)
            throw new ArgumentOutOfRangeException(nameof(MaximumConcurrentConnections));
        if (MaximumConnectionsPerAddress is < 1
            || MaximumConnectionsPerAddress > MaximumConcurrentConnections)
            throw new ArgumentOutOfRangeException(nameof(MaximumConnectionsPerAddress));
        if (GracefulShutdownTimeout <= TimeSpan.Zero
            || GracefulShutdownTimeout > TimeSpan.FromMinutes(2))
            throw new ArgumentOutOfRangeException(nameof(GracefulShutdownTimeout));
        ArgumentNullException.ThrowIfNull(IoLimits);
        IoLimits.Validate();
    }
}

public sealed record TransportSessionContext(long SessionId, string RemoteAddress,
    DateTimeOffset ConnectedAtUtc);

public interface ITransportSessionHandler
{
    ValueTask HandleAsync(TransportSessionContext context, ITransportConnection connection,
        CancellationToken cancellationToken);
}

public enum TransportSessionOutcome
{
    Started,
    Completed,
    RejectedOverload,
    TimedOut,
    LimitExceeded,
    Cancelled,
    Faulted
}

public sealed record TransportSessionEvent(DateTimeOffset OccurredAtUtc, long? SessionId,
    string RemoteAddress, TransportSessionOutcome Outcome, string? DetailCode = null);

public interface ITransportSessionAuditSink
{
    ValueTask AppendAsync(TransportSessionEvent sessionEvent,
        CancellationToken cancellationToken = default);
}

public sealed class NullTransportSessionAuditSink : ITransportSessionAuditSink
{
    public static NullTransportSessionAuditSink Instance { get; } = new();
    private NullTransportSessionAuditSink() { }
    public ValueTask AppendAsync(TransportSessionEvent sessionEvent,
        CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
}

/// <summary>
/// Bounded TCP accept/session host. It owns accepted sockets, rejects overload,
/// cancels active sessions on shutdown and deliberately knows no Conquer packets.
/// </summary>
public sealed class TcpSessionServer : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly IPEndPoint _bindEndpoint;
    private readonly TcpServerOptions _options;
    private readonly ITransportSessionHandler _handler;
    private readonly ITransportSessionAuditSink _audit;
    private readonly TimeProvider _timeProvider;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly Dictionary<long, SessionState> _sessions = [];
    private readonly Dictionary<string, int> _addressCounts = new(StringComparer.Ordinal);
    private Socket? _listener;
    private Task? _acceptLoop;
    private long _nextSessionId;
    private long _acceptedConnections;
    private long _rejectedConnections;
    private int _started;
    private int _stopped;

    public TcpSessionServer(IPEndPoint bindEndpoint, TcpServerOptions options,
        ITransportSessionHandler handler, ITransportSessionAuditSink? audit = null,
        TimeProvider? timeProvider = null)
    {
        _bindEndpoint = bindEndpoint ?? throw new ArgumentNullException(nameof(bindEndpoint));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _options.Validate();
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
        _audit = audit ?? NullTransportSessionAuditSink.Instance;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public IPEndPoint LocalEndPoint => _listener?.LocalEndPoint as IPEndPoint
        ?? throw new InvalidOperationException("The server is not started.");
    public long AcceptedConnections => Interlocked.Read(ref _acceptedConnections);
    public long RejectedConnections => Interlocked.Read(ref _rejectedConnections);
    public int ActiveSessions { get { lock (_gate) return _sessions.Count; } }

    public ValueTask StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _started, 1, 0) != 0)
            throw new InvalidOperationException("The TCP server can only be started once.");
        var listener = new Socket(_bindEndpoint.AddressFamily, SocketType.Stream,
            ProtocolType.Tcp);
        try
        {
            listener.Bind(_bindEndpoint);
            listener.Listen(_options.Backlog);
            _listener = listener;
            _acceptLoop = AcceptLoopAsync();
            return ValueTask.CompletedTask;
        }
        catch
        {
            listener.Dispose();
            Interlocked.Exchange(ref _stopped, 1);
            throw;
        }
    }

    public async ValueTask StopAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0) return;
        _shutdown.Cancel();
        _listener?.Dispose();

        if (_acceptLoop is not null)
        {
            try { await _acceptLoop.ConfigureAwait(false); }
            catch (OperationCanceledException) when (_shutdown.IsCancellationRequested) { }
            catch (ObjectDisposedException) when (_shutdown.IsCancellationRequested) { }
        }

        Task[] active;
        lock (_gate) active = _sessions.Values.Select(session => session.Task).ToArray();
        if (active.Length == 0) return;
        Task all = Task.WhenAll(active);
        try
        {
            await all.WaitAsync(_options.GracefulShutdownTimeout, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            SessionState[] remaining;
            lock (_gate) remaining = _sessions.Values.ToArray();
            foreach (SessionState session in remaining) session.Socket.Dispose();
            await all.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _shutdown.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        Socket listener = _listener!;
        while (!_shutdown.IsCancellationRequested)
        {
            Socket socket;
            try
            {
                socket = await listener.AcceptAsync(_shutdown.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_shutdown.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (_shutdown.IsCancellationRequested) { break; }

            string address = GetRemoteAddress(socket);
            if (!TryCreateSession(socket, address, out SessionState? state))
            {
                Interlocked.Increment(ref _rejectedConnections);
                socket.Dispose();
                await _audit.AppendAsync(new(_timeProvider.GetUtcNow().ToUniversalTime(), null,
                    address, TransportSessionOutcome.RejectedOverload), _shutdown.Token)
                    .ConfigureAwait(false);
                continue;
            }

            Interlocked.Increment(ref _acceptedConnections);
            state!.Start.TrySetResult();
        }
    }

    private bool TryCreateSession(Socket socket, string address, out SessionState? state)
    {
        lock (_gate)
        {
            _addressCounts.TryGetValue(address, out int addressCount);
            if (_sessions.Count >= _options.MaximumConcurrentConnections
                || addressCount >= _options.MaximumConnectionsPerAddress)
            {
                state = null;
                return false;
            }

            long id = ++_nextSessionId;
            state = new SessionState(id, address, socket);
            state.Task = RunAfterStartAsync(state);
            _sessions.Add(id, state);
            _addressCounts[address] = addressCount + 1;
            return true;
        }
    }

    private async Task RunAfterStartAsync(SessionState state)
    {
        await state.Start.Task.ConfigureAwait(false);
        DateTimeOffset connectedAt = _timeProvider.GetUtcNow().ToUniversalTime();
        var context = new TransportSessionContext(state.Id, state.Address, connectedAt);
        try
        {
            await _audit.AppendAsync(new(connectedAt, state.Id, state.Address,
                TransportSessionOutcome.Started), _shutdown.Token).ConfigureAwait(false);
            await using var connection = new GuardedTransportConnection(
                new SocketTransportConnection(state.Socket), _options.IoLimits);
            await _handler.HandleAsync(context, connection, _shutdown.Token).ConfigureAwait(false);
            await AuditFinalAsync(state, TransportSessionOutcome.Completed).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            await AuditFinalAsync(state, TransportSessionOutcome.TimedOut).ConfigureAwait(false);
        }
        catch (InvalidDataException exception)
        {
            await AuditFinalAsync(state, TransportSessionOutcome.LimitExceeded,
                exception.GetType().Name).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
        {
            await AuditFinalAsync(state, TransportSessionOutcome.Cancelled).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await AuditFinalAsync(state, TransportSessionOutcome.Faulted,
                exception.GetType().Name).ConfigureAwait(false);
        }
        finally
        {
            state.Socket.Dispose();
            lock (_gate)
            {
                _sessions.Remove(state.Id);
                if (_addressCounts[state.Address] == 1) _addressCounts.Remove(state.Address);
                else _addressCounts[state.Address]--;
            }
        }
    }

    private ValueTask AuditFinalAsync(SessionState state, TransportSessionOutcome outcome,
        string? detailCode = null) => _audit.AppendAsync(new(
            _timeProvider.GetUtcNow().ToUniversalTime(), state.Id, state.Address, outcome,
            detailCode), CancellationToken.None);

    private static string GetRemoteAddress(Socket socket) =>
        (socket.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "unknown";

    private sealed class SessionState(long id, string address, Socket socket)
    {
        public long Id { get; } = id;
        public string Address { get; } = address;
        public Socket Socket { get; } = socket;
        public TaskCompletionSource Start { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Task { get; set; } = Task.CompletedTask;
    }
}
