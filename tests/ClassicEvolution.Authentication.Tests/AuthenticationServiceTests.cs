using ClassicEvolution.Authentication;
using ClassicEvolution.Handoff;
using Xunit;

namespace ClassicEvolution.Authentication.Tests;

public sealed class AuthenticationServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ValidCredentialsIssueOneUseHandoffAndSuccessAudit()
    {
        TestContext context = Create(new AccountCredential("account-1", "hash:secret"));

        AuthenticationResult result = await context.Service.AuthenticateAsync(
            new AuthenticationRequest(" Player ", "secret", "auth-loopback"));

        Assert.True(result.IsAuthenticated);
        Assert.NotNull(result.Ticket);
        Assert.True(context.Handoff.TryConsume(result.Ticket!.Token, out HandoffGrant? grant));
        Assert.Equal("account-1", grant!.AccountId);
        Assert.False(context.Handoff.TryConsume(result.Ticket.Token, out _));
        AuthenticationAuditEvent audit = Assert.Single(context.Audit.Events);
        Assert.Equal(AuthenticationAuditReason.Success, audit.Reason);
        Assert.Equal("Player", audit.Login);
    }

    [Fact]
    public async Task UnknownAccountAndWrongPasswordHaveSamePublicResult()
    {
        TestContext missing = Create(null);
        TestContext wrong = Create(new AccountCredential("account", "hash:right"));

        AuthenticationResult missingResult = await missing.Service.AuthenticateAsync(
            new AuthenticationRequest("missing", "guess", "test"));
        AuthenticationResult wrongResult = await wrong.Service.AuthenticateAsync(
            new AuthenticationRequest("player", "wrong", "test"));

        Assert.Equal(AuthenticationStatus.InvalidCredentials, missingResult.Status);
        Assert.Equal(AuthenticationStatus.InvalidCredentials, wrongResult.Status);
        Assert.Null(missingResult.Ticket);
        Assert.Null(wrongResult.Ticket);
        Assert.Equal("dummy-hash", Assert.Single(missing.Passwords.Hashes));
    }

    [Theory]
    [InlineData(false, 0, AuthenticationAuditReason.AccountDisabled)]
    [InlineData(true, 60, AuthenticationAuditReason.AccountLocked)]
    public async Task DisabledOrLockedAccountFailsWithoutTicket(bool enabled, int lockedMinutes,
        AuthenticationAuditReason reason)
    {
        DateTimeOffset? locked = lockedMinutes == 0 ? null : Now.AddMinutes(lockedMinutes);
        TestContext context = Create(new AccountCredential("account", "hash:secret", enabled, locked));

        AuthenticationResult result = await context.Service.AuthenticateAsync(
            new AuthenticationRequest("player", "secret", "test"));

        Assert.Equal(AuthenticationStatus.InvalidCredentials, result.Status);
        Assert.Equal(0, context.Handoff.OutstandingCount);
        Assert.Equal(reason, Assert.Single(context.Audit.Events).Reason);
    }

    [Theory]
    [InlineData("", "secret")]
    [InlineData("player", "")]
    public async Task InvalidInputIsRejectedBeforeCredentialLookup(string login, string password)
    {
        TestContext context = Create(new AccountCredential("account", "hash:secret"));
        AuthenticationResult result = await context.Service.AuthenticateAsync(
            new AuthenticationRequest(login, password, "test"));
        Assert.Equal(AuthenticationStatus.InvalidCredentials, result.Status);
        Assert.Equal(0, context.Accounts.LookupCount);
        Assert.Equal(AuthenticationAuditReason.InvalidInput, Assert.Single(context.Audit.Events).Reason);
    }

    [Fact]
    public async Task AuditEventNeverContainsPasswordOrEncodedHash()
    {
        const string secret = "unique-plain-secret";
        const string hash = "unique-encoded-hash";
        TestContext context = Create(new AccountCredential("account", hash));
        context.Passwords.ExpectedPassword = secret;

        await context.Service.AuthenticateAsync(
            new AuthenticationRequest("player", secret, "test-source"));

        string serialized = System.Text.Json.JsonSerializer.Serialize(context.Audit.Events);
        Assert.DoesNotContain(secret, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain(hash, serialized, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CredentialStoreFailureReturnsUnavailableAndDoesNotIssueTicket()
    {
        TestContext context = Create(null);
        context.Accounts.Failure = new IOException("synthetic store failure");

        AuthenticationResult result = await context.Service.AuthenticateAsync(
            new AuthenticationRequest("player", "secret", "test"));

        Assert.Equal(AuthenticationStatus.TemporarilyUnavailable, result.Status);
        Assert.Equal(0, context.Handoff.OutstandingCount);
        Assert.Equal(AuthenticationAuditReason.DependencyFailure,
            Assert.Single(context.Audit.Events).Reason);
    }

    [Fact]
    public async Task AuditFailureRevokesNewTicketAndFailsClosed()
    {
        TestContext context = Create(new AccountCredential("account", "hash:secret"));
        context.Audit.Failure = new IOException("synthetic audit failure");

        AuthenticationResult result = await context.Service.AuthenticateAsync(
            new AuthenticationRequest("player", "secret", "test"));

        Assert.Equal(AuthenticationStatus.TemporarilyUnavailable, result.Status);
        Assert.Null(result.Ticket);
        Assert.Equal(0, context.Handoff.OutstandingCount);
    }

    [Fact]
    public async Task CancellationDuringSuccessAuditRevokesNewTicket()
    {
        TestContext context = Create(new AccountCredential("account", "hash:secret"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        context.Audit.Failure = new OperationCanceledException(cancellation.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            context.Service.AuthenticateAsync(
                new AuthenticationRequest("player", "secret", "test"), cancellation.Token)
                .AsTask());

        Assert.Equal(0, context.Handoff.OutstandingCount);
    }

    private static TestContext Create(AccountCredential? account)
    {
        var accounts = new FakeAccountStore(account);
        var passwords = new FakePasswordVerifier();
        var audit = new RecordingAuditSink();
        var handoff = new HandoffTicketStore(tokenSource: new FixedTokenSource());
        var service = new AuthenticationService(accounts, passwords, audit, handoff,
            "dummy-hash", new FixedTimeProvider(Now));
        return new(service, accounts, passwords, audit, handoff);
    }

    private sealed record TestContext(AuthenticationService Service, FakeAccountStore Accounts,
        FakePasswordVerifier Passwords, RecordingAuditSink Audit, HandoffTicketStore Handoff);

    private sealed class FakeAccountStore(AccountCredential? account) : IAccountCredentialStore
    {
        public int LookupCount { get; private set; }
        public Exception? Failure { get; set; }
        public ValueTask<AccountCredential?> FindByLoginAsync(string normalizedLogin,
            CancellationToken cancellationToken)
        {
            LookupCount++;
            if (Failure is not null) throw Failure;
            return ValueTask.FromResult(account);
        }
    }

    private sealed class FakePasswordVerifier : IPasswordVerifier
    {
        public string ExpectedPassword { get; set; } = "secret";
        public List<string> Hashes { get; } = [];
        public bool Verify(string suppliedPassword, string encodedPasswordHash)
        {
            Hashes.Add(encodedPasswordHash);
            return suppliedPassword == ExpectedPassword && encodedPasswordHash == "hash:secret";
        }
    }

    private sealed class RecordingAuditSink : IAuthenticationAuditSink
    {
        public List<AuthenticationAuditEvent> Events { get; } = [];
        public Exception? Failure { get; set; }
        public ValueTask WriteAsync(AuthenticationAuditEvent auditEvent,
            CancellationToken cancellationToken)
        {
            if (Failure is not null) throw Failure;
            Events.Add(auditEvent);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FixedTokenSource : IHandoffTokenSource
    {
        private int _counter;
        public string CreateToken() => $"test-token-{Interlocked.Increment(ref _counter)}";
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
