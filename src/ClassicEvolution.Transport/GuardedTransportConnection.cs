namespace ClassicEvolution.Transport;

public sealed record TransportIoLimits
{
    public int MaximumOperationBytes { get; init; } = 64 * 1024;
    public long MaximumInboundBytes { get; init; } = 8 * 1024 * 1024;
    public long MaximumOutboundBytes { get; init; } = 8 * 1024 * 1024;
    public TimeSpan ReceiveTimeout { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan SendTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public void Validate()
    {
        if (MaximumOperationBytes is < 1 or > 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(MaximumOperationBytes));
        if (MaximumInboundBytes < MaximumOperationBytes)
            throw new ArgumentOutOfRangeException(nameof(MaximumInboundBytes));
        if (MaximumOutboundBytes < MaximumOperationBytes)
            throw new ArgumentOutOfRangeException(nameof(MaximumOutboundBytes));
        if (ReceiveTimeout <= TimeSpan.Zero || ReceiveTimeout > TimeSpan.FromMinutes(10))
            throw new ArgumentOutOfRangeException(nameof(ReceiveTimeout));
        if (SendTimeout <= TimeSpan.Zero || SendTimeout > TimeSpan.FromMinutes(10))
            throw new ArgumentOutOfRangeException(nameof(SendTimeout));
    }
}

/// <summary>
/// Adds per-operation timeouts and byte budgets without assuming a packet format.
/// Version adapters remain responsible for frame length/count/state validation.
/// </summary>
public sealed class GuardedTransportConnection : ITransportConnection
{
    private readonly ITransportConnection _inner;
    private readonly TransportIoLimits _limits;
    private long _inboundBytes;
    private long _outboundBytes;
    private int _disposed;

    public GuardedTransportConnection(ITransportConnection inner, TransportIoLimits limits)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _limits = limits ?? throw new ArgumentNullException(nameof(limits));
        _limits.Validate();
    }

    public long InboundBytes => Interlocked.Read(ref _inboundBytes);
    public long OutboundBytes => Interlocked.Read(ref _outboundBytes);

    public async ValueTask<int> ReceiveAsync(Memory<byte> buffer,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ValidateOperationSize(buffer.Length);
        int count = await WithTimeoutAsync(
            token => _inner.ReceiveAsync(buffer, token), _limits.ReceiveTimeout,
            cancellationToken).ConfigureAwait(false);
        if (count > 0 && Interlocked.Add(ref _inboundBytes, count) > _limits.MaximumInboundBytes)
            throw new InvalidDataException("The inbound session byte budget was exceeded.");
        return count;
    }

    public async ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ValidateOperationSize(buffer.Length);
        ReserveOutbound(buffer.Length);
        try
        {
            int count = await WithTimeoutAsync(
                token => _inner.SendAsync(buffer, token), _limits.SendTimeout,
                cancellationToken).ConfigureAwait(false);
            if (count < 0 || count > buffer.Length)
                throw new InvalidDataException("The transport returned an invalid send count.");
            Interlocked.Add(ref _outboundBytes, count - buffer.Length);
            return count;
        }
        catch
        {
            Interlocked.Add(ref _outboundBytes, -buffer.Length);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        await _inner.DisposeAsync().ConfigureAwait(false);
    }

    private void ValidateOperationSize(int length)
    {
        if (length < 1 || length > _limits.MaximumOperationBytes)
            throw new InvalidDataException(
                $"Transport operation must contain 1..{_limits.MaximumOperationBytes} bytes.");
    }

    private void ReserveOutbound(int length)
    {
        while (true)
        {
            long current = Interlocked.Read(ref _outboundBytes);
            if (current > _limits.MaximumOutboundBytes - length)
                throw new InvalidDataException("The outbound session byte budget was exceeded.");
            if (Interlocked.CompareExchange(ref _outboundBytes, current + length, current)
                == current)
                return;
        }
    }

    private static async ValueTask<int> WithTimeoutAsync(
        Func<CancellationToken, ValueTask<int>> operation, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            return await operation(timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested
            && timeoutSource.IsCancellationRequested)
        {
            throw new TimeoutException("The transport I/O deadline expired.", exception);
        }
    }

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
}
