using ClassicEvolution.Operations;
using Xunit;

namespace ClassicEvolution.Operations.Tests;

public sealed class VersionedConfigurationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 12, 0, 0,
        TimeSpan.Zero);

    [Fact]
    public async Task SafePreviewActivationCreatesImmutableAuditedVersion()
    {
        var audit = new RecordingConfigurationAuditSink();
        VersionedConfigurationManager manager = Create(audit);
        ConfigurationPreview preview = manager.Preview(1,
            new Dictionary<string, int> { ["network.maxConnections"] = 64 });

        ConfigurationSnapshot activated = await manager.ActivateAsync(preview,
            "owner-1", "GMTest load adjustment");

        Assert.Equal(2, activated.Version);
        Assert.Equal(64, activated.Values["network.maxConnections"]);
        Assert.Equal(32, manager.History[0].Values["network.maxConnections"]);
        ConfigurationAuditEvent recorded = Assert.Single(audit.Events);
        Assert.Equal((1, 2), (recorded.FromVersion, recorded.ToVersion));
    }

    [Fact]
    public void OutOfRangeUnknownAndStaleChangesAreRejected()
    {
        VersionedConfigurationManager manager = Create(new RecordingConfigurationAuditSink());
        Assert.Throws<ArgumentOutOfRangeException>(() => manager.Preview(1,
            new Dictionary<string, int> { ["network.maxConnections"] = 0 }));
        Assert.Throws<ArgumentException>(() => manager.Preview(1,
            new Dictionary<string, int> { ["unknown"] = 1 }));
        Assert.Throws<InvalidOperationException>(() => manager.Preview(99,
            new Dictionary<string, int>()));
    }

    [Fact]
    public async Task RestartRequiredChangeNeedsExplicitActivation()
    {
        VersionedConfigurationManager manager = Create(new RecordingConfigurationAuditSink());
        ConfigurationPreview preview = manager.Preview(1,
            new Dictionary<string, int> { ["network.listenPort"] = 6000 });
        Assert.True(preview.RequiresRestart);
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.ActivateAsync(preview,
            "owner", "port change").AsTask());

        ConfigurationSnapshot result = await manager.ActivateAsync(preview, "owner",
            "approved restart", allowRestartRequired: true);
        Assert.Equal(6000, result.Values["network.listenPort"]);
    }

    [Fact]
    public async Task RollbackCreatesANewVersionWithoutDeletingHistory()
    {
        VersionedConfigurationManager manager = Create(new RecordingConfigurationAuditSink());
        ConfigurationPreview change = manager.Preview(1,
            new Dictionary<string, int> { ["network.maxConnections"] = 64 });
        await manager.ActivateAsync(change, "owner", "increase");
        ConfigurationPreview rollback = manager.PreviewRollback(2, 1);

        ConfigurationSnapshot result = await manager.ActivateAsync(rollback, "owner", "rollback");

        Assert.Equal(3, result.Version);
        Assert.Equal(32, result.Values["network.maxConnections"]);
        Assert.Equal([1L, 2L, 3L], manager.History.Select(item => item.Version));
    }

    [Fact]
    public async Task AuditFailureKeepsCurrentConfigurationUnchanged()
    {
        var audit = new RecordingConfigurationAuditSink { Failure = new IOException("audit down") };
        VersionedConfigurationManager manager = Create(audit);
        ConfigurationPreview preview = manager.Preview(1,
            new Dictionary<string, int> { ["network.maxConnections"] = 64 });

        await Assert.ThrowsAsync<IOException>(() => manager.ActivateAsync(preview,
            "owner", "must fail closed").AsTask());
        Assert.Equal(1, manager.Current.Version);
        Assert.Equal(32, manager.Current.Values["network.maxConnections"]);
    }

    private static VersionedConfigurationManager Create(IConfigurationAuditSink audit) => new(
        [
            new("network.maxConnections", 1, 512, ConfigurationReloadMode.SafeLive),
            new("network.listenPort", 1024, 65535, ConfigurationReloadMode.RestartRequired)
        ],
        new Dictionary<string, int>
        {
            ["network.maxConnections"] = 32,
            ["network.listenPort"] = 5816
        }, audit, new FixedTimeProvider(Now));

    private sealed class RecordingConfigurationAuditSink : IConfigurationAuditSink
    {
        public List<ConfigurationAuditEvent> Events { get; } = [];
        public Exception? Failure { get; set; }
        public ValueTask AppendAsync(ConfigurationAuditEvent auditEvent,
            CancellationToken cancellationToken = default)
        {
            if (Failure is not null) throw Failure;
            Events.Add(auditEvent);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
