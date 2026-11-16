using ClassicEvolution.Handoff;

namespace ClassicEvolution.Authentication;

public sealed record AuthenticationRequest(string Login, string Password, string Source);

public sealed record AccountCredential(
    string AccountId,
    string PasswordHash,
    bool IsEnabled = true,
    DateTimeOffset? LockedUntilUtc = null);

public enum AuthenticationStatus
{
    Authenticated,
    InvalidCredentials,
    TemporarilyUnavailable
}

public sealed record AuthenticationResult(AuthenticationStatus Status, HandoffTicket? Ticket = null)
{
    public bool IsAuthenticated => Status == AuthenticationStatus.Authenticated;
}

public enum AuthenticationAuditReason
{
    Success,
    InvalidInput,
    AccountNotFound,
    PasswordMismatch,
    AccountDisabled,
    AccountLocked,
    DependencyFailure
}

public sealed record AuthenticationAuditEvent(
    DateTimeOffset OccurredAtUtc,
    string Source,
    string Login,
    string? AccountId,
    AuthenticationAuditReason Reason);

public interface IAccountCredentialStore
{
    ValueTask<AccountCredential?> FindByLoginAsync(string normalizedLogin,
        CancellationToken cancellationToken);
}

public interface IPasswordVerifier
{
    bool Verify(string suppliedPassword, string encodedPasswordHash);
}

public interface IAuthenticationAuditSink
{
    ValueTask WriteAsync(AuthenticationAuditEvent auditEvent,
        CancellationToken cancellationToken);
}
