namespace ClassicEvolution.Protocol5165;

/// <summary>
/// Bounded incremental decoder for offline, already decrypted game streams.
/// A malformed frame faults the stream; there is no speculative resynchronization.
/// One instance per stream, single caller. No auth, crypto, or dispatch is implemented.
/// Recursive calls from a frame callback are rejected. Successful Complete seals the stream;
/// further Complete calls are harmless, but no more input may be appended.
/// </summary>
public sealed class CandidateGameStreamDecoder
{
    private readonly CandidateGameFrameReader _reader;
    private readonly byte[] _pending;
    private int _count;
    private bool _faulted;
    private bool _appending;
    private bool _completed;

    public CandidateGameStreamDecoder(int maximumDeclaredLength = 4096)
    {
        _reader = new CandidateGameFrameReader(maximumDeclaredLength);
        _pending = new byte[maximumDeclaredLength + CandidateGameFrameReader.TrailerLength];
    }

    public int PendingByteCount => _count;
    public bool IsFaulted => _faulted;

    // Caller drains each yielded frame before further input, so output count is not retained internally.
    public void Append(ReadOnlySpan<byte> input, Action<CandidateGameFrame> onFrame)
    {
        ArgumentNullException.ThrowIfNull(onFrame);
        if (_appending) throw new InvalidOperationException("Recursive decoder calls are not supported.");
        if (_faulted) throw new InvalidOperationException("Decoder is faulted; create a new decoder.");
        if (_completed) throw new InvalidOperationException("Decoder is complete; create a new decoder.");
        _appending = true;
        try
        {
            while (!input.IsEmpty)
            {
                // Read the length first; reject oversized headers without buffering their claimed bodies.
                int target = _count < 2 ? 2 :
                    System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(_pending) +
                    CandidateGameFrameReader.TrailerLength;
                int copied = Math.Min(target - _count, input.Length);
                input[..copied].CopyTo(_pending.AsSpan(_count));
                _count += copied;
                input = input[copied..];
                var status = _reader.Read(_pending.AsSpan(0, _count), out var frame, out _, out var error);
                if (status == FrameReadStatus.InvalidData)
                {
                    _faulted = true;
                    throw new InvalidDataException(error);
                }
                if (status != FrameReadStatus.Complete) continue;
                _count = 0;
                try { onFrame(frame!); }
                catch { _faulted = true; throw; }
            }
        }
        finally { _appending = false; }
    }

    public void Complete()
    {
        if (_appending) throw new InvalidOperationException("Recursive decoder calls are not supported.");
        if (_faulted) throw new InvalidOperationException("Decoder is faulted; create a new decoder.");
        if (_count == 0)
        {
            _completed = true;
            return;
        }
        _faulted = true;
        throw new InvalidDataException($"Truncated stream: {_count} pending bytes.");
    }
}
