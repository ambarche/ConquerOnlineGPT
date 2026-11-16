using ClassicEvolution.Handoff;

namespace ClassicEvolution.Authentication;

/// <summary>
/// Protocol-neutral credential boundary. It returns the same public result for
/// all account/credential policy failures and never places passwords or hashes in
/// audit events. A real password packet decoder belongs in the selected adapter.
/// </summary>
public sealed class AuthenticationService
{
    private const int MaximumLoginLength = 128;
    private const int MaximumPasswordLength = 1024;
    private const int MaximumSourceLength = 128;
    private readonly IAccountCredentialStore _accounts;
    private readonly IPasswordVerifier _passwords;
    private readonly IAuthenticationAuditSink _audit;
    private readonly HandoffTicketStore _handoff;
    private readonly TimeProvider _timeProvider;
    private readonly string _dummyPasswordHash;

    public AuthenticationService(IAccountCredentialStore accounts, IPasswordVerifier passwords,
        IAuthenticationAuditSink audit, HandoffTicketStore handoff, string dummyPasswordHash,
        TimeProvider? timeProvider = null)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _passwords = passwords ?? throw new ArgumentNullException(nameof(passwords));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _handoff = handoff ?? throw new ArgumentNullException(nameof(handoff));
        if (string.IsNullOrWhiteSpace(dummyPasswordHash))
            throw new ArgumentException("A valid fixed dummy password hash is required.",
                nameof(dummyPasswordHash));
        _dummyPasswordHash = dummyPasswordHash;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async ValueTask<AuthenticationResult> AuthenticateAsync(AuthenticationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string source = NormalizeSource(request.Source);
        string login = NormalizeLogin(request.Login);
        if (login.Length == 0 || string.IsNullOrEmpty(request.Password)
            || request.Password.Length > MaximumPasswordLength)
        {
            await AuditAsync(source, login, null, AuthenticationAuditReason.InvalidInput,
                cancellationToken).ConfigureAwait(false);
            return new(AuthenticationStatus.InvalidCredentials);
        }

        AccountCredential? account;
        bool passwordMatches;
        try
        {
            account = await _accounts.FindByLoginAsync(login, cancellationToken).ConfigureAwait(false);
            passwordMatches = _passwords.Verify(request.Password,
                account?.PasswordHash ?? _dummyPasswordHash);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            await TryAuditDependencyFailureAsync(source, login, null, cancellationToken)
                .ConfigureAwait(false);
            return new(AuthenticationStatus.TemporarilyUnavailable);
        }

        AuthenticationAuditReason? rejected = GetRejection(account, passwordMatches,
            _timeProvider.GetUtcNow());
        if (rejected.HasValue)
        {
            await AuditAsync(source, login, account?.AccountId, rejected.Value, cancellationToken)
                .ConfigureAwait(false);
            return new(AuthenticationStatus.InvalidCredentials);
        }

        HandoffTicket? ticket = null;
        try
        {
            ticket = _handoff.Issue(account!.AccountId);
            await AuditAsync(source, login, account.AccountId, AuthenticationAuditReason.Success,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (ticket is not null)
                _handoff.TryConsume(ticket.Token, out _);
            if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
                throw;
            await TryAuditDependencyFailureAsync(source, login, account!.AccountId,
                cancellationToken).ConfigureAwait(false);
            return new(AuthenticationStatus.TemporarilyUnavailable);
        }

        return new(AuthenticationStatus.Authenticated, ticket!);
    }

    private static AuthenticationAuditReason? GetRejection(AccountCredential? account,
        bool passwordMatches, DateTimeOffset now)
    {
        if (account is null) return AuthenticationAuditReason.AccountNotFound;
        if (!passwordMatches) return AuthenticationAuditReason.PasswordMismatch;
        if (!account.IsEnabled) return AuthenticationAuditReason.AccountDisabled;
        if (account.LockedUntilUtc is { } lockedUntil && now < lockedUntil)
            return AuthenticationAuditReason.AccountLocked;
        return null;
    }

    private ValueTask AuditAsync(string source, string login, string? accountId,
        AuthenticationAuditReason reason, CancellationToken cancellationToken) =>
        _audit.WriteAsync(new AuthenticationAuditEvent(
            _timeProvider.GetUtcNow().ToUniversalTime(), source, login, accountId, reason),
            cancellationToken);

    private async ValueTask TryAuditDependencyFailureAsync(string source, string login,
        string? accountId, CancellationToken cancellationToken)
    {
        try
        {
            await AuditAsync(source, login, accountId, AuthenticationAuditReason.DependencyFailure,
                cancellationToken).ConfigureAwait(false);
        }
        catch when (!cancellationToken.IsCancellationRequested)
        {
            // The operation is already fail-closed; no credential or ticket is returned.
        }
    }

    private static string NormalizeLogin(string? login)
    {
        string normalized = login?.Trim() ?? string.Empty;
        return normalized.Length <= MaximumLoginLength ? normalized : string.Empty;
    }

    private static string NormalizeSource(string? source)
    {
        string normalized = source?.Trim() ?? string.Empty;
        if (normalized.Length == 0) return "unknown";
        return normalized.Length <= MaximumSourceLength
            ? normalized
            : normalized[..MaximumSourceLength];
    }
}
