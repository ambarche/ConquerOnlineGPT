using System.Buffers;

namespace ClassicEvolution.Transport;

/// <summary>
/// Owns one connection, serializes complete outbound writes and forwards inbound
/// chunks without assuming packet boundaries. Any I/O/handler failure faults the
/// pump; callers must create a new connection instead of attempting resync.
/// </summary>
public sealed class BoundedConnectionPump : IAsyncDisposable
{
    public const int DefaultReceiveBufferSize = 4096;
    public const int DefaultMaximumOutboundBytes = ushort.MaxValue + 8;
    private const int MaximumReceiveBufferSize = 1024 * 1024;

    private readonly ITransportConnection _connection;
    private readonly int _receiveBufferSize;
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private int _receiveStarted;
    private int _faulted;
    private int _disposed;

    public BoundedConnectionPump(ITransportConnection connection,
        int receiveBufferSize = DefaultReceiveBufferSize,
        int maximumOutboundBytes = DefaultMaximumOutboundBytes)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        if (receiveBufferSize is < 1 or > MaximumReceiveBufferSize)
            throw new ArgumentOutOfRangeException(nameof(receiveBufferSize));
        if (maximumOutboundBytes < 1)
            throw new ArgumentOutOfRangeException(nameof(maximumOutboundBytes));
        _receiveBufferSize = receiveBufferSize;
        MaximumOutboundBytes = maximumOutboundBytes;
    }

    public int MaximumOutboundBytes { get; }
    public bool IsFaulted => Volatile.Read(ref _faulted) != 0;

    public async ValueTask ReceiveUntilEofAsync(IInboundByteHandler handler,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ThrowIfUnavailable();
        if (Interlocked.Exchange(ref _receiveStarted, 1) != 0)
            throw new InvalidOperationException("The receive loop can only be started once.");

        byte[] buffer = ArrayPool<byte>.Shared.Rent(_receiveBufferSize);
        try
        {
            while (true)
            {
                int read = await _connection.ReceiveAsync(
                    buffer.AsMemory(0, _receiveBufferSize), cancellationToken).ConfigureAwait(false);
                if (read < 0 || read > _receiveBufferSize)
                    throw new IOException("The transport returned an invalid receive count.");
                if (read == 0)
                {
                    await handler.OnCompletedAsync(cancellationToken).ConfigureAwait(false);
                    return;
                }
                await handler.OnBytesAsync(buffer.AsMemory(0, read), cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch
        {
            Volatile.Write(ref _faulted, 1);
            throw;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    public async ValueTask SendAllAsync(ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken = default)
    {
        ThrowIfUnavailable();
        if (payload.Length > MaximumOutboundBytes)
            throw new InvalidDataException($"Outbound payload exceeds {MaximumOutboundBytes} bytes.");
        if (payload.IsEmpty) return;

        // Own the bytes before awaiting the serialization gate; caller mutation
        // cannot corrupt a queued frame.
        byte[] owned = payload.ToArray();
        await _sendGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfUnavailable();
            int sent = 0;
            while (sent < owned.Length)
            {
                int count = await _connection.SendAsync(owned.AsMemory(sent), cancellationToken)
                    .ConfigureAwait(false);
                if (count <= 0 || count > owned.Length - sent)
                    throw new IOException("The transport returned an invalid send count.");
                sent += count;
            }
        }
        catch
        {
            Volatile.Write(ref _faulted, 1);
            throw;
        }
        finally
        {
            Array.Clear(owned);
            _sendGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        await _sendGate.WaitAsync().ConfigureAwait(false);
        try { await _connection.DisposeAsync().ConfigureAwait(false); }
        finally
        {
            _sendGate.Release();
            _sendGate.Dispose();
        }
    }

    private void ThrowIfUnavailable()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (IsFaulted)
            throw new InvalidOperationException("The transport pump is faulted; reconnect before continuing.");
    }
}
