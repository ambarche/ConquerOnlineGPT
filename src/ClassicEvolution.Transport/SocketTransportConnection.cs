using System.Net.Sockets;

namespace ClassicEvolution.Transport;

/// <summary>
/// Thin ownership adapter for an already-connected stream socket. It deliberately
/// exposes only bytes: client framing, encryption and authentication remain in a
/// separately validated protocol adapter.
/// </summary>
public sealed class SocketTransportConnection : ITransportConnection
{
    private readonly Socket _socket;
    private int _disposed;

    public SocketTransportConnection(Socket socket)
    {
        ArgumentNullException.ThrowIfNull(socket);
        if (socket.SocketType != SocketType.Stream)
            throw new ArgumentException("A stream socket is required.", nameof(socket));
        if (!socket.Connected)
            throw new ArgumentException("The socket must already be connected.", nameof(socket));
        _socket = socket;
    }

    public ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (buffer.IsEmpty)
            throw new ArgumentException("A nonempty receive buffer is required.", nameof(buffer));
        return _socket.ReceiveAsync(buffer, SocketFlags.None, cancellationToken);
    }

    public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        return _socket.SendAsync(buffer, SocketFlags.None, cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return ValueTask.CompletedTask;

        try
        {
            _socket.Shutdown(SocketShutdown.Both);
        }
        catch (SocketException)
        {
            // A reset or already-closed peer is an ordinary connection teardown.
        }
        catch (ObjectDisposedException)
        {
            // External disposal is tolerated; this adapter still becomes disposed.
        }
        finally
        {
            _socket.Dispose();
        }

        return ValueTask.CompletedTask;
    }

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
}
