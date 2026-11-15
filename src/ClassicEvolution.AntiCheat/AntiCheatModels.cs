namespace ClassicEvolution.AntiCheat;

/// <summary>
/// Assessment is supplied by a trusted host verification boundary, never copied
/// from a client flag. This policy does not authenticate or produce evidence.
/// </summary>
public enum EvidenceAssessment
{
    UntrustedReport,
    ConfirmedClear,
    ConfirmedViolation
}

/// <summary>EpisodeId remains stable for rechecks of one unresolved incident.</summary>
public sealed record AntiCheatObservation(
    string EvidenceId,
    string EpisodeId,
    EvidenceAssessment Assessment);

public sealed record AntiCheatEvidenceRecord(
    string EvidenceId,
    string EpisodeId,
    EvidenceAssessment Assessment,
    DateTimeOffset ObservedAtUtc);

/// <summary>
/// Serializable evidence checkpoint. Derived warning/ban fields are replayed,
/// rather than trusted from independently editable Boolean snapshot flags.
/// </summary>
public sealed record AntiCheatSnapshot(
    string AccountId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset LastOperationAtUtc,
    IReadOnlyList<AntiCheatEvidenceRecord> Evidence,
    int SchemaVersion = 1);

public enum AntiCheatDisposition
{
    Applied,
    IgnoredUntrusted,
    IgnoredDuplicate,
    NotApplicable,
    AlreadyBanned,
    RecheckRequested,
    Evaluated
}

public enum AntiCheatBanReason
{
    ConfirmedRepeat,
    ConfirmedPersistenceAtOrAfterDeadline
}

public sealed record AntiCheatStatus(
    string AccountId,
    bool WarningIssued,
    bool ActionsBlocked,
    bool RecheckRequired,
    bool IsBanned,
    DateTimeOffset? WarnedAtUtc,
    DateTimeOffset? RemovalDeadlineUtc,
    bool RemovalDeadlineReached,
    DateTimeOffset? BannedAtUtc,
    AntiCheatBanReason? BanReason);

/// <summary>
/// IssueWarning/IssueBan are one-operation effects. The host must atomically
/// persist the checkpoint and deliver effects idempotently before admitting play.
/// </summary>
public sealed record AntiCheatDecision(
    AntiCheatDisposition Disposition,
    bool IssueWarning,
    bool IssueBan,
    AntiCheatStatus Status);
