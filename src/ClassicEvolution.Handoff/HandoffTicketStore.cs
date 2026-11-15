using System.Security.Cryptography;

namespace ClassicEvolution.Handoff;

public interface IHandoffTokenSource
{
    string CreateToken();
}

public sealed class CryptographicHandoffTokenSource : IHandoffTokenSource
{
    public string CreateToken()
    {
        string token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        return token.TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}

public sealed record HandoffTicket(
    string Token,
    string AccountId,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc);

public sealed record HandoffGrant(
    string AccountId,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Thread-safe, single-process auth-to-game ticket store. Tickets are opaque,
/// case-sensitive, expiring and consumed at most once. Restart intentionally
/// invalidates every outstanding ticket; distributed storage is not implemented.
/// </summary>
public sealed class HandoffTicketStore
{
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromSeconds(30);
    private const int MaximumIdentifierLength = 128;
    private const int MaximumTokenLength = 256;
    private readonly object _gate = new();
    private readonly Dictionary<string, HandoffTicket> _tickets = new(StringComparer.Ordinal);
    private readonly TimeProvider _timeProvider;
    private readonly IHandoffTokenSource _tokenSource;

    public HandoffTicketStore(TimeProvider? timeProvider = null, TimeSpan? lifetime = null,
        int maximumOutstanding = 4096, IHandoffTokenSource? tokenSource = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        Lifetime = lifetime ?? DefaultLifetime;
        if (Lifetime <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(lifetime));
        if (maximumOutstanding < 1)
            throw new ArgumentOutOfRangeException(nameof(maximumOutstanding));
        MaximumOutstanding = maximumOutstanding;
        _tokenSource = tokenSource ?? new CryptographicHandoffTokenSource();
    }

    public TimeSpan Lifetime { get; }
    public int MaximumOutstanding { get; }

    public int OutstandingCount
    {
        get
        {
            lock (_gate)
            {
                PruneExpired(GetUtcNow());
                return _tickets.Count;
            }
        }
    }

    public HandoffTicket Issue(string accountId)
    {
        ValidateIdentifier(accountId, nameof(accountId));
        DateTimeOffset now = GetUtcNow();
        if (now > DateTimeOffset.MaxValue - Lifetime)
            throw new InvalidOperationException("The handoff expiry cannot be represented.");
        lock (_gate)
        {
            PruneExpired(now);
            if (_tickets.Count >= MaximumOutstanding)
                throw new InvalidOperationException("The outstanding handoff-ticket limit has been reached.");
            for (int attempt = 0; attempt < 8; attempt++)
            {
                string token = _tokenSource.CreateToken();
                ValidateToken(token);
                var ticket = new HandoffTicket(token, accountId, now, now + Lifetime);
                if (_tickets.TryAdd(token, ticket)) return ticket;
            }
            throw new InvalidOperationException("The handoff token source repeatedly produced collisions.");
        }
    }

    public bool TryConsume(string token, out HandoffGrant? grant)
    {
        ValidateToken(token);
        DateTimeOffset now = GetUtcNow();
        lock (_gate)
        {
            if (!_tickets.Remove(token, out HandoffTicket? ticket) || now >= ticket.ExpiresAtUtc)
            {
                grant = null;
                return false;
            }
            grant = new HandoffGrant(ticket.AccountId, ticket.IssuedAtUtc, ticket.ExpiresAtUtc);
            return true;
        }
    }

    public int RevokeAllForAccount(string accountId)
    {
        ValidateIdentifier(accountId, nameof(accountId));
        lock (_gate)
        {
            string[] tokens = _tickets.Values
                .Where(t => string.Equals(t.AccountId, accountId, StringComparison.Ordinal))
                .Select(t => t.Token).ToArray();
            foreach (string token in tokens) _tickets.Remove(token);
            return tokens.Length;
        }
    }

    private DateTimeOffset GetUtcNow() => _timeProvider.GetUtcNow().ToUniversalTime();

    private void PruneExpired(DateTimeOffset now)
    {
        string[] expired = _tickets.Values.Where(t => now >= t.ExpiresAtUtc)
            .Select(t => t.Token).ToArray();
        foreach (string token in expired) _tickets.Remove(token);
    }

    private static void ValidateIdentifier(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaximumIdentifierLength)
            throw new ArgumentException("A stable nonempty identifier of at most 128 characters is required.", name);
    }

    private static void ValidateToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaximumTokenLength)
            throw new ArgumentException("A nonempty handoff token of at most 256 characters is required.", nameof(value));
    }
}
