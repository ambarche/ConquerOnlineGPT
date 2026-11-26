using System.Buffers;
using System.Security.Cryptography;
using ClassicEvolution.Transport;

namespace ClassicEvolution.Protocol5517;

public enum LoginObservationOutcome
{
    SeedSent,
    NoClientResponse,
    ClientBytesObserved,
    ObservationLimitReached
}

/// <summary>
/// Sanitized evidence only. It deliberately contains no seed, payload, username,
/// password, token, hash, key or packet bytes.
/// </summary>
public sealed record LoginObservationEvent(
    DateTimeOffset OccurredAtUtc,
    long SessionId,
    string RemoteAddress,
    LoginObservationOutcome Outcome,
    int ObservedByteCount,
    string CompletionReason);

public interface ILoginObservationAuditSink
{
    ValueTask AppendAsync(LoginObservationEvent observation,
        CancellationToken cancellationToken = default);
}

public sealed class NullLoginObservationAuditSink : ILoginObservationAuditSink
{
    public static NullLoginObservationAuditSink Instance { get; } = new();
    private NullLoginObservationAuditSink() { }

    public ValueTask AppendAsync(LoginObservationEvent observation,
        CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
}

/// <summary>
/// Phase 6 evidence probe. It sends only the statically confirmed seed message,
/// counts (but never stores or logs) the client's reply bytes and then closes.
/// This is not an authentication implementation and cannot establish compatibility.
/// </summary>
public sealed class LoginObservationSessionHandler : ITransportSessionHandler
{
    public const int DefaultMaximumObservedBytes = 4096;
    private const int ReceiveBufferSize = 512;
    public static readonly TimeSpan DefaultMaximumObservationDuration = TimeSpan.FromSeconds(15);

    private readonly ILoginObservationAuditSink _audit;
    private readonly int _maximumObservedBytes;
    private readonly Func<uint> _seedFactory;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _maximumObservationDuration;

    public LoginObservationSessionHandler(
        ILoginObservationAuditSink? audit = null,
        int maximumObservedBytes = DefaultMaximumObservedBytes,
        Func<uint>? seedFactory = null,
        TimeProvider? timeProvider = null,
        TimeSpan? maximumObservationDuration = null)
    {
        if (maximumObservedBytes is < 1 or > 64 * 1024)
            throw new ArgumentOutOfRangeException(nameof(maximumObservedBytes));
        _audit = audit ?? NullLoginObservationAuditSink.Instance;
        _maximumObservedBytes = maximumObservedBytes;
        _seedFactory = seedFactory ?? CreateSeed;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _maximumObservationDuration = maximumObservationDuration ?? DefaultMaximumObservationDuration;
        if (_maximumObservationDuration <= TimeSpan.Zero || _maximumObservationDuration > TimeSpan.FromMinutes(1))
            throw new ArgumentOutOfRangeException(nameof(maximumObservationDuration));
    }

    public async ValueTask HandleAsync(TransportSessionContext context,
        ITransportConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(connection);

        byte[] seedPacket = LoginSeedPacket5517.Encode(_seedFactory());
        try
        {
            await SendAllAsync(connection, seedPacket, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Array.Clear(seedPacket);
        }

        await AppendAsync(context, LoginObservationOutcome.SeedSent, 0, "seed_sent",
            cancellationToken).ConfigureAwait(false);

        int observed = 0;
        using var deadline = new CancellationTokenSource(_maximumObservationDuration, _timeProvider);
        using var receiveCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, deadline.Token);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(ReceiveBufferSize);
        try
        {
            while (observed < _maximumObservedBytes)
            {
                int requested = Math.Min(ReceiveBufferSize, _maximumObservedBytes - observed);
                int read;
                try
                {
                    receiveCancellation.Token.ThrowIfCancellationRequested();
                    read = await connection.ReceiveAsync(buffer.AsMemory(0, requested),
                        receiveCancellation.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested
                    && deadline.IsCancellationRequested)
                {
                    await AppendFinalAsync(context, observed, "observation_deadline",
                        cancellationToken).ConfigureAwait(false);
                    return;
                }
                catch (TimeoutException)
                {
                    await AppendFinalAsync(context, observed, "receive_timeout",
                        cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (read < 0 || read > requested)
                    throw new IOException("The transport returned an invalid receive count.");
                if (read == 0)
                {
                    await AppendFinalAsync(context, observed, "client_eof", cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }

                observed += read;
                CryptographicOperations.ZeroMemory(buffer.AsSpan(0, read));
            }

            await AppendAsync(context, LoginObservationOutcome.ObservationLimitReached,
                observed, "observation_limit", cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private ValueTask AppendFinalAsync(TransportSessionContext context, int observed,
        string reason, CancellationToken cancellationToken) => AppendAsync(context,
            observed == 0
                ? LoginObservationOutcome.NoClientResponse
                : LoginObservationOutcome.ClientBytesObserved,
            observed, reason, cancellationToken);

    private ValueTask AppendAsync(TransportSessionContext context,
        LoginObservationOutcome outcome, int observed, string reason,
        CancellationToken cancellationToken) => _audit.AppendAsync(new(
            _timeProvider.GetUtcNow().ToUniversalTime(), context.SessionId,
            context.RemoteAddress, outcome, observed, reason), cancellationToken);

    private static async ValueTask SendAllAsync(ITransportConnection connection,
        ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        int sent = 0;
        while (sent < payload.Length)
        {
            int count = await connection.SendAsync(payload[sent..], cancellationToken)
                .ConfigureAwait(false);
            if (count <= 0 || count > payload.Length - sent)
                throw new IOException("The transport returned an invalid send count.");
            sent += count;
        }
    }

    private static uint CreateSeed() =>
        (uint)RandomNumberGenerator.GetInt32(1, int.MaxValue);
}
