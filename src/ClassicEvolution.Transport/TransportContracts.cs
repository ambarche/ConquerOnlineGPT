namespace ClassicEvolution.Transport;

/// <summary>
/// Minimal duplex byte transport. A socket adapter may return partial sends and
/// arbitrary receive chunks. It must return zero from ReceiveAsync only at EOF.
/// </summary>
public interface ITransportConnection : IAsyncDisposable
{
    ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken);
    ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken);
}

/// <summary>
/// Consumes one transport chunk at a time. The memory remains valid only until
/// OnBytesAsync returns; a handler that needs it later must copy it.
/// Framing and crypto belong in the selected adapter, not in the transport.
/// </summary>
public interface IInboundByteHandler
{
    ValueTask OnBytesAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken);
    ValueTask OnCompletedAsync(CancellationToken cancellationToken);
}
