using ClassicEvolution.Operations;
using Xunit;

namespace ClassicEvolution.Operations.Tests;

public sealed class RbacAndAdminCommandTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DefaultDenyAndRealmIsolationAreEnforced()
    {
        var role = new RoleDefinition("support", "gmtest", [AdminPermissions.PlayersMute]);
        var authorizer = new RbacAuthorizer([role], new FixedTimeProvider(Now));
        StaffIdentity noRoles = Identity([]);
        StaffIdentity wrongRealm = Identity([new("support", "main")]);

        Assert.Equal(AuthorizationReason.NoMatchingGrant,
            authorizer.Authorize(noRoles, AdminPermissions.PlayersMute, "gmtest").Reason);
        Assert.Equal(AuthorizationReason.NoMatchingGrant,
            authorizer.Authorize(wrongRealm, AdminPermissions.PlayersMute, "gmtest").Reason);
    }

    [Fact]
    public void ExactCustomPermissionIsAllowedButUnassignedPermissionIsDenied()
    {
        var role = new RoleDefinition("custom-pm", "gmtest",
            [AdminPermissions.PlayersMute, AdminPermissions.LogsSupportView]);
        var authorizer = new RbacAuthorizer([role], new FixedTimeProvider(Now));
        StaffIdentity identity = Identity([new("custom-pm", "gmtest")]);

        Assert.True(authorizer.Authorize(identity, AdminPermissions.PlayersMute, "gmtest").Allowed);
        Assert.False(authorizer.Authorize(identity, AdminPermissions.MonstersSpawn, "gmtest").Allowed);
    }

    [Fact]
    public void SuspendedExpiredAndUnknownPermissionAreDenied()
    {
        RoleDefinition owner = BuiltInRoles.Owner("gmtest");
        var authorizer = new RbacAuthorizer([owner], new FixedTimeProvider(Now));
        StaffIdentity suspended = Identity([new("owner", "gmtest")]) with { IsSuspended = true };
        StaffIdentity expired = Identity([new("owner", "gmtest", Now)]);

        Assert.Equal(AuthorizationReason.Suspended,
            authorizer.Authorize(suspended, AdminPermissions.EventsStart, "gmtest").Reason);
        Assert.Equal(AuthorizationReason.NoMatchingGrant,
            authorizer.Authorize(expired, AdminPermissions.EventsStart, "gmtest").Reason);
        Assert.Equal(AuthorizationReason.UnknownPermission,
            authorizer.Authorize(Identity([new("owner", "gmtest")]), "unknown", "gmtest").Reason);
    }

    [Fact]
    public async Task AllowedCommandExecutesOnceAndWritesAcceptedAndSuccessAudit()
    {
        var audit = new RecordingAdminAuditSink();
        AuditedAdminCommandExecutor executor = CreateExecutor(audit,
            new RoleDefinition("operator", "gmtest", [AdminPermissions.EventsStart]));
        StaffIdentity identity = Identity([new("operator", "gmtest")]);
        AdminCommandRequest request = Request(AdminPermissions.EventsStart, "correlation-1");
        int executions = 0;

        AdminCommandResult first = await executor.ExecuteAsync(identity, request, _ =>
        {
            executions++;
            return ValueTask.CompletedTask;
        });
        AdminCommandResult duplicate = await executor.ExecuteAsync(identity, request, _ =>
        {
            executions++;
            return ValueTask.CompletedTask;
        });

        Assert.Equal(AdminCommandOutcome.Succeeded, first.Outcome);
        Assert.Equal(AdminCommandOutcome.Duplicate, duplicate.Outcome);
        Assert.Equal(1, executions);
        Assert.Equal([AdminCommandOutcome.Accepted, AdminCommandOutcome.Succeeded,
            AdminCommandOutcome.Duplicate], audit.Events.Select(item => item.Outcome));
    }

    [Fact]
    public async Task DeniedCommandNeverExecutesAndIsAudited()
    {
        var audit = new RecordingAdminAuditSink();
        AuditedAdminCommandExecutor executor = CreateExecutor(audit,
            new RoleDefinition("support", "gmtest", [AdminPermissions.PlayersMute]));
        bool executed = false;

        AdminCommandResult result = await executor.ExecuteAsync(
            Identity([new("support", "gmtest")]),
            Request(AdminPermissions.ServicesRestart, "denied-1"), _ =>
            {
                executed = true;
                return ValueTask.CompletedTask;
            });

        Assert.Equal(AdminCommandOutcome.Denied, result.Outcome);
        Assert.False(executed);
        Assert.Equal(AdminCommandOutcome.Denied, Assert.Single(audit.Events).Outcome);
    }

    [Fact]
    public async Task ActionFailureIsAuditedAndRethrown()
    {
        var audit = new RecordingAdminAuditSink();
        AuditedAdminCommandExecutor executor = CreateExecutor(audit,
            new RoleDefinition("operator", "gmtest", [AdminPermissions.EventsStart]));

        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(
            Identity([new("operator", "gmtest")]),
            Request(AdminPermissions.EventsStart, "failure-1"),
            _ => throw new InvalidOperationException("synthetic failure")).AsTask());

        Assert.Equal([AdminCommandOutcome.Accepted, AdminCommandOutcome.Failed],
            audit.Events.Select(item => item.Outcome));
    }

    [Fact]
    public async Task AuditFailureBeforeActionFailsClosedAndAllowsRetry()
    {
        var audit = new RecordingAdminAuditSink { FailNext = true };
        AuditedAdminCommandExecutor executor = CreateExecutor(audit,
            new RoleDefinition("operator", "gmtest", [AdminPermissions.EventsStart]));
        StaffIdentity identity = Identity([new("operator", "gmtest")]);
        AdminCommandRequest request = Request(AdminPermissions.EventsStart, "audit-retry");
        int executions = 0;

        await Assert.ThrowsAsync<IOException>(() => executor.ExecuteAsync(identity, request, _ =>
        {
            executions++;
            return ValueTask.CompletedTask;
        }).AsTask());
        AdminCommandResult retry = await executor.ExecuteAsync(identity, request, _ =>
        {
            executions++;
            return ValueTask.CompletedTask;
        });

        Assert.Equal(1, executions);
        Assert.Equal(AdminCommandOutcome.Succeeded, retry.Outcome);
    }

    private static AuditedAdminCommandExecutor CreateExecutor(RecordingAdminAuditSink audit,
        params RoleDefinition[] roles) => new(new RbacAuthorizer(roles,
        new FixedTimeProvider(Now)), audit, new FixedTimeProvider(Now));

    private static StaffIdentity Identity(IReadOnlyList<RoleAssignment> assignments) =>
        new("staff-1", false, assignments);

    private static AdminCommandRequest Request(string permission, string correlation) =>
        new("test-command", permission, "gmtest", correlation, "automated test");

    private sealed class RecordingAdminAuditSink : IAdminAuditSink
    {
        public List<AdminAuditEvent> Events { get; } = [];
        public bool FailNext { get; set; }
        public ValueTask AppendAsync(AdminAuditEvent auditEvent,
            CancellationToken cancellationToken = default)
        {
            if (FailNext)
            {
                FailNext = false;
                throw new IOException("synthetic audit failure");
            }
            Events.Add(auditEvent);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
