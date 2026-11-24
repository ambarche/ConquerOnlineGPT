using ClassicEvolution.Authentication;
using ClassicEvolution.Handoff;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed class PostgresAccountIntegrationTests
{
    private const string ConnectionVariable = "CLASSIC_EVOLUTION_GMTEST_DATABASE";
    private const string RestartRunVariable = "CLASSIC_EVOLUTION_ACCOUNT_RESTART_RUN_ID";
    private const string TestPassword = "integration-password-only";

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task AccountPersistsAcrossStoreRestartAndAuthenticates()
    {
        string connectionString = GetRequiredEnvironment(ConnectionVariable);
        string login = $"store-restart-{Guid.NewGuid():N}";
        var hasher = new Pbkdf2PasswordHasher();
        string accountId;

        await using (PostgresAccountStore writer = await PostgresAccountStore.OpenAsync(
            connectionString, "gmtest"))
        {
            accountId = await writer.CreateAsync(login, hasher.Hash(TestPassword));
        }

        await using PostgresAccountStore reader = await PostgresAccountStore.OpenAsync(
            connectionString, "gmtest");
        AccountCredential? persisted = await reader.FindByLoginAsync(login.ToUpperInvariant(),
            CancellationToken.None);
        Assert.NotNull(persisted);
        Assert.Equal(accountId, persisted.AccountId);
        Assert.True(hasher.Verify(TestPassword, persisted.PasswordHash));
        Assert.False(hasher.Verify("wrong-password", persisted.PasswordHash));
    }

    [Fact]
    [Trait("Category", "DatabaseRestartWrite")]
    public async Task WriteAccountBeforeDatabaseRestart()
    {
        string connectionString = GetRequiredEnvironment(ConnectionVariable);
        string login = GetRestartLogin();
        var hasher = new Pbkdf2PasswordHasher();
        await using PostgresAccountStore store = await PostgresAccountStore.OpenAsync(
            connectionString, "gmtest");
        string accountId = await store.CreateAsync(login, hasher.Hash(TestPassword));
        Assert.True(Guid.TryParse(accountId, out _));
    }

    [Fact]
    [Trait("Category", "DatabaseRestartRead")]
    public async Task ReadAndAuthenticateAccountAfterDatabaseRestart()
    {
        string connectionString = GetRequiredEnvironment(ConnectionVariable);
        string login = GetRestartLogin();
        var hasher = new Pbkdf2PasswordHasher();
        await using PostgresAccountStore store = await PostgresAccountStore.OpenAsync(
            connectionString, "gmtest");
        var handoff = new HandoffTicketStore();
        var audit = new RecordingAuditSink();
        var service = new AuthenticationService(store, hasher, audit, handoff,
            hasher.Hash("dummy-password-only"));

        AuthenticationResult result = await service.AuthenticateAsync(
            new AuthenticationRequest(login, TestPassword, "real-database-integration"));

        Assert.Equal(AuthenticationStatus.Authenticated, result.Status);
        Assert.NotNull(result.Ticket);
        Assert.True(handoff.TryConsume(result.Ticket!.Token, out HandoffGrant? grant));
        Assert.NotNull(grant);
        Assert.Equal(AuthenticationAuditReason.Success, Assert.Single(audit.Events).Reason);
    }

    private static string GetRestartLogin()
    {
        string runId = GetRequiredEnvironment(RestartRunVariable);
        if (runId.Length > 48 || !runId.All(char.IsAsciiLetterOrDigit))
            throw new InvalidOperationException($"{RestartRunVariable} is invalid.");
        return $"database-restart-{runId.ToLowerInvariant()}";
    }

    private static string GetRequiredEnvironment(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Required test environment {name} is missing.");

    private sealed class RecordingAuditSink : IAuthenticationAuditSink
    {
        public List<AuthenticationAuditEvent> Events { get; } = [];
        public ValueTask WriteAsync(AuthenticationAuditEvent auditEvent,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Events.Add(auditEvent);
            return ValueTask.CompletedTask;
        }
    }
}
