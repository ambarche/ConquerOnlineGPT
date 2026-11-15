using System.Text.Json;
using ClassicEvolution.AntiCheat;
using Xunit;

namespace ClassicEvolution.AntiCheat.Tests;

public sealed class AntiCheatCaseTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 15, 0, 0, 0, TimeSpan.Zero);
    private static AntiCheatObservation Violation(string id = "finding-1", string episode = "episode-1") =>
        new(id, episode, EvidenceAssessment.ConfirmedViolation);
    private static AntiCheatObservation Clear(string id = "clear-1", string episode = "episode-1") =>
        new(id, episode, EvidenceAssessment.ConfirmedClear);

    [Fact]
    public void FirstConfirmedViolationWarnsOnceAndImmediatelyBlocksActions()
    {
        var policy = new AntiCheatCase("account-1", Start);
        Assert.False(policy.Current.ActionsBlocked);
        var first = policy.Observe(Violation(), Start);
        Assert.True(first.IssueWarning);
        Assert.False(first.IssueBan);
        Assert.True(first.Status.ActionsBlocked);
        Assert.True(first.Status.RecheckRequired);
        Assert.Equal(Start.AddMinutes(5), first.Status.RemovalDeadlineUtc);
        var recheck = policy.Observe(Violation("finding-2"), Start.AddMinutes(1));
        Assert.False(recheck.IssueWarning);
        Assert.False(recheck.IssueBan);
        Assert.Single(policy.CaptureSnapshot().Evidence, e => e.EvidenceId == "finding-1");
    }

    [Theory]
    [InlineData(299999, false)]
    [InlineData(300000, true)]
    [InlineData(300001, true)]
    public void ConfirmedPersistenceBansAtExactFiveMinuteBoundary(int milliseconds, bool shouldBan)
    {
        var policy = Warned();
        var result = policy.Observe(Violation("fresh-check"), Start.AddMilliseconds(milliseconds));
        Assert.Equal(shouldBan, result.IssueBan);
        Assert.Equal(shouldBan, result.Status.IsBanned);
        Assert.False(result.IssueWarning);
        if (shouldBan) Assert.Equal(AntiCheatBanReason.ConfirmedPersistenceAtOrAfterDeadline, result.Status.BanReason);
    }

    [Fact]
    public void MissingEvidenceOrDeadlineExpiryNeverFabricatesABan()
    {
        var policy = Warned();
        var result = policy.Evaluate(Start.AddHours(1));
        Assert.False(result.IssueBan);
        Assert.False(result.Status.IsBanned);
        Assert.True(result.Status.ActionsBlocked);
        Assert.True(result.Status.RecheckRequired);
        Assert.True(result.Status.RemovalDeadlineReached);
    }

    [Fact]
    public void UntrustedClaimsCannotWarnBanOrClearAnExistingBlock()
    {
        var clean = new AntiCheatCase("account-1", Start);
        var report = new AntiCheatObservation("client-claim", "episode-1", EvidenceAssessment.UntrustedReport);
        var result = clean.Observe(report, Start);
        Assert.Equal(AntiCheatDisposition.IgnoredUntrusted, result.Disposition);
        Assert.False(result.Status.WarningIssued);
        Assert.Empty(clean.CaptureSnapshot().Evidence);
        var warned = Warned();
        result = warned.Observe(report, Start.AddMinutes(6));
        Assert.False(result.Status.IsBanned);
        Assert.True(result.Status.ActionsBlocked);
    }

    [Fact]
    public void SeparateConfirmedEpisodeBansImmediatelyWithoutSecondWarning()
    {
        var policy = Warned();
        var result = policy.Observe(Violation("finding-2", "episode-2"), Start.AddSeconds(1));
        Assert.True(result.IssueBan);
        Assert.False(result.IssueWarning);
        Assert.Equal(AntiCheatBanReason.ConfirmedRepeat, result.Status.BanReason);
    }

    [Theory]
    [InlineData("episode-1")]
    [InlineData("episode-2")]
    public void ConfirmedViolationAfterVerifiedRemovalIsARepeatEvenIfEpisodeIdIsReused(string episode)
    {
        var policy = Warned();
        var clear = policy.Observe(Clear(), Start.AddMinutes(1));
        Assert.False(clear.Status.ActionsBlocked);
        Assert.True(clear.Status.WarningIssued);
        var result = policy.Observe(Violation("repeat", episode), Start.AddMinutes(2));
        Assert.True(result.IssueBan);
        Assert.Equal(AntiCheatBanReason.ConfirmedRepeat, result.Status.BanReason);
    }

    [Fact]
    public void DuplicateEvidenceCannotIssueWarningAgainOrPretendToBeFreshDeadlineProof()
    {
        var policy = Warned();
        var result = policy.Observe(Violation(), Start.AddMinutes(10));
        Assert.Equal(AntiCheatDisposition.IgnoredDuplicate, result.Disposition);
        Assert.False(result.IssueWarning);
        Assert.False(result.IssueBan);
        Assert.Single(policy.CaptureSnapshot().Evidence);
    }

    [Fact]
    public void EvidenceIdCannotBeReusedWithDifferentAssessmentOrEpisode()
    {
        var policy = Warned();
        Assert.Throws<InvalidDataException>(() => policy.Observe(Clear("finding-1"), Start));
        Assert.Throws<InvalidDataException>(() => policy.Observe(Violation("finding-1", "episode-2"), Start));
        Assert.True(policy.Current.ActionsBlocked);
        Assert.False(policy.Current.IsBanned);
    }

    [Fact]
    public void ClearFromAnUnrelatedEpisodeCannotUnblockTheAccount()
    {
        var policy = Warned();
        var result = policy.Observe(Clear(episode: "unrelated"), Start.AddMinutes(1));
        Assert.Equal(AntiCheatDisposition.NotApplicable, result.Disposition);
        Assert.True(result.Status.ActionsBlocked);
        Assert.Single(policy.CaptureSnapshot().Evidence);
    }

    [Fact]
    public void VerifiedLateClearDoesNotPretendThatMissingDeadlineEvidenceProvedCheating()
    {
        var policy = Warned();
        policy.Evaluate(Start.AddMinutes(6));
        var result = policy.Observe(Clear(), Start.AddMinutes(7));
        Assert.False(result.Status.IsBanned);
        Assert.False(result.Status.ActionsBlocked);
        Assert.True(result.Status.WarningIssued);
        Assert.Equal(Start.AddMinutes(5), result.Status.RemovalDeadlineUtc);
    }

    [Fact]
    public void ClientReconnectRequiresFreshCheckWithoutResettingDeadline()
    {
        var policy = Warned();
        policy.Observe(Clear(), Start.AddMinutes(1));
        var restart = policy.RequireRecheck(Start.AddMinutes(2));
        Assert.True(restart.Status.ActionsBlocked);
        Assert.True(restart.Status.RecheckRequired);
        Assert.Equal(Start.AddMinutes(5), restart.Status.RemovalDeadlineUtc);
        var oldClear = policy.Observe(Clear(), Start.AddMinutes(3));
        Assert.Equal(AntiCheatDisposition.IgnoredDuplicate, oldClear.Disposition);
        Assert.True(oldClear.Status.ActionsBlocked);
        var freshClear = policy.Observe(Clear("fresh-clear"), Start.AddMinutes(3));
        Assert.False(freshClear.Status.ActionsBlocked);
    }

    [Fact]
    public void RestartOfUnresolvedCaseRetainsDeadlineAndBansOnlyOnFreshConfirmedPersistence()
    {
        var policy = Warned();
        var restored = AntiCheatCase.Restore(policy.CaptureSnapshot(), Start.AddMinutes(6));
        Assert.Equal(Start.AddMinutes(5), restored.Current.RemovalDeadlineUtc);
        Assert.False(restored.Current.IsBanned);
        Assert.True(restored.Current.ActionsBlocked);
        Assert.False(restored.Observe(Violation(), Start.AddMinutes(6)).IssueBan);
        Assert.True(restored.Observe(Violation("fresh-after-restart"), Start.AddMinutes(6)).IssueBan);
    }

    [Fact]
    public void JsonCheckpointRoundTripKeepsWarningHistoryAcrossClearAndRestart()
    {
        var policy = Warned();
        policy.Observe(Clear(), Start.AddMinutes(1));
        policy.RequireRecheck(Start.AddMinutes(2));
        policy.Observe(Clear("clear-after-client-restart"), Start.AddMinutes(2));
        var json = JsonSerializer.Serialize(policy.CaptureSnapshot());
        var checkpoint = JsonSerializer.Deserialize<AntiCheatSnapshot>(json)!;
        var restored = AntiCheatCase.Restore(checkpoint, Start.AddMinutes(3));
        Assert.True(restored.Current.WarningIssued);
        Assert.True(restored.Current.ActionsBlocked);
        Assert.Equal(Start.AddMinutes(5), restored.Current.RemovalDeadlineUtc);
        Assert.True(restored.Observe(Violation("repeat-after-server-restart"), Start.AddMinutes(3)).IssueBan);
    }

    [Fact]
    public void BannedCaseStaysBannedAfterRestartAndDoesNotEmitAnotherBan()
    {
        var policy = Warned();
        policy.Observe(Violation("repeat", "episode-2"), Start.AddMinutes(1));
        var restored = AntiCheatCase.Restore(policy.CaptureSnapshot(), Start.AddMinutes(2));
        Assert.True(restored.Current.IsBanned);
        Assert.True(restored.Current.ActionsBlocked);
        var result = restored.Observe(Clear("new-clear"), Start.AddMinutes(2));
        Assert.False(result.IssueBan);
        Assert.Equal(AntiCheatDisposition.AlreadyBanned, result.Disposition);
    }

    [Fact]
    public void SnapshotCannotMutateAggregateEvidenceThroughItsList()
    {
        var policy = Warned();
        var snapshot = policy.CaptureSnapshot();
        Assert.Throws<NotSupportedException>(() => ((IList<AntiCheatEvidenceRecord>)snapshot.Evidence).Clear());
        Assert.Single(policy.CaptureSnapshot().Evidence);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("untrusted")]
    [InlineData("future")]
    [InlineData("backwards")]
    [InlineData("bad-schema")]
    [InlineData("unrelated-clear")]
    public void MalformedCheckpointsAreRejectedWithoutLosingWarningHistory(string corruption)
    {
        var original = Warned().CaptureSnapshot();
        var record = original.Evidence[0];
        var bad = corruption switch
        {
            "duplicate" => original with { Evidence = new[] { record, record } },
            "untrusted" => original with { Evidence = new[] { record with { Assessment = EvidenceAssessment.UntrustedReport } } },
            "future" => original with { Evidence = new[] { record with { ObservedAtUtc = Start.AddDays(1) } } },
            "backwards" => original with { LastOperationAtUtc = Start.AddTicks(-1) },
            "bad-schema" => original with { SchemaVersion = 2 },
            _ => original with { Evidence = new[] { record, new AntiCheatEvidenceRecord("clear", "other", EvidenceAssessment.ConfirmedClear, Start) } }
        };
        Assert.Throws<InvalidDataException>(() => AntiCheatCase.Restore(bad, Start.AddDays(2)));
    }

    [Fact]
    public void ClockRollbackOrNonUtcTimestampIsRejectedWithoutChangingTheCase()
    {
        var policy = Warned();
        policy.Evaluate(Start.AddMinutes(1));
        Assert.Throws<InvalidOperationException>(() => policy.Observe(Clear(), Start));
        Assert.Throws<ArgumentException>(() => policy.Evaluate(Start.AddHours(2).ToOffset(TimeSpan.FromHours(1))));
        Assert.True(policy.Current.ActionsBlocked);
        Assert.Single(policy.CaptureSnapshot().Evidence);
    }

    [Fact]
    public void EvidenceBoundNeverDropsHistoryOrResetsTheWarning()
    {
        var policy = Warned();
        for (int i = 1; i < AntiCheatCase.MaximumEvidenceRecords - 1; i++)
            policy.Observe(Violation($"check-{i}"), Start);
        Assert.Throws<InvalidDataException>(() => policy.Observe(Clear(), Start));
        Assert.True(policy.Current.ActionsBlocked);
        Assert.Equal(Start, policy.Current.WarnedAtUtc);
        Assert.Equal(AntiCheatCase.MaximumEvidenceRecords - 1, policy.CaptureSnapshot().Evidence.Count);
        var restored = AntiCheatCase.Restore(policy.CaptureSnapshot(), Start);
        Assert.Equal(Start.AddMinutes(5), restored.Current.RemovalDeadlineUtc);
        Assert.True(restored.Observe(Violation("terminal", "repeat-episode"), Start).IssueBan);
        Assert.Equal(AntiCheatCase.MaximumEvidenceRecords, restored.CaptureSnapshot().Evidence.Count);
        Assert.True(AntiCheatCase.Restore(restored.CaptureSnapshot(), Start).Current.IsBanned);
    }

    private static AntiCheatCase Warned()
    {
        var policy = new AntiCheatCase("account-1", Start);
        policy.Observe(Violation(), Start);
        return policy;
    }
}
