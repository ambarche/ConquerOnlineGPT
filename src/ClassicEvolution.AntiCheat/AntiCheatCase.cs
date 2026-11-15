namespace ClassicEvolution.AntiCheat;

/// <summary>
/// Single-caller, per-account enforcement policy. All times come from the host's
/// trusted UTC clock. No role, VIP, rank, process scanner or punishment adapter is
/// part of this API. Deadline expiry alone is not proof of continuing cheating.
/// </summary>
public sealed class AntiCheatCase
{
    public static readonly TimeSpan RemovalPeriod = TimeSpan.FromMinutes(5);
    public const int MaximumEvidenceRecords = 4096;
    private const int MaximumIdentifierLength = 128;

    private readonly string _accountId;
    private readonly DateTimeOffset _createdAtUtc;
    private readonly List<AntiCheatEvidenceRecord> _history = [];
    private readonly Dictionary<string, AntiCheatEvidenceRecord> _byId = new(StringComparer.Ordinal);
    private DateTimeOffset _lastOperationAtUtc;
    private string? _firstEpisodeId;
    private DateTimeOffset? _warnedAtUtc;
    private DateTimeOffset? _bannedAtUtc;
    private AntiCheatBanReason? _banReason;
    private bool _cheatActive;
    private bool _requiresRecheck;

    public AntiCheatCase(string accountId, DateTimeOffset createdAtUtc)
    {
        ValidateIdentifier(accountId, nameof(accountId));
        ValidateUtc(createdAtUtc, nameof(createdAtUtc));
        _accountId = accountId;
        _createdAtUtc = createdAtUtc;
        _lastOperationAtUtc = createdAtUtc;
    }

    public AntiCheatStatus Current => CreateStatus();

    public AntiCheatDecision Observe(AntiCheatObservation observation, DateTimeOffset atUtc)
    {
        ArgumentNullException.ThrowIfNull(observation);
        ValidateIdentifier(observation.EvidenceId, nameof(observation.EvidenceId));
        ValidateIdentifier(observation.EpisodeId, nameof(observation.EpisodeId));
        if (!Enum.IsDefined(observation.Assessment))
            throw new ArgumentOutOfRangeException(nameof(observation));
        ValidateOperationTime(atUtc);

        if (observation.Assessment == EvidenceAssessment.UntrustedReport)
        {
            _lastOperationAtUtc = atUtc;
            return Decision(AntiCheatDisposition.IgnoredUntrusted);
        }

        if (_byId.TryGetValue(observation.EvidenceId, out var previous))
        {
            if (previous.EpisodeId != observation.EpisodeId || previous.Assessment != observation.Assessment)
                throw new InvalidDataException("An evidence identifier cannot be reused for different evidence.");
            _lastOperationAtUtc = atUtc;
            return Decision(AntiCheatDisposition.IgnoredDuplicate);
        }

        if (_bannedAtUtc is not null)
        {
            _lastOperationAtUtc = atUtc;
            return Decision(AntiCheatDisposition.AlreadyBanned);
        }

        if (observation.Assessment == EvidenceAssessment.ConfirmedClear &&
            (_warnedAtUtc is null || observation.EpisodeId != _firstEpisodeId))
        {
            _lastOperationAtUtc = atUtc;
            return Decision(AntiCheatDisposition.NotApplicable);
        }

        // Reserve the final checkpoint slot for a terminal ban so a long stream
        // of pre-deadline checks cannot exhaust the ability to record a sanction.
        bool wouldBan = observation.Assessment == EvidenceAssessment.ConfirmedViolation &&
            _warnedAtUtc is not null &&
            (observation.EpisodeId != _firstEpisodeId || !_cheatActive ||
             atUtc >= _warnedAtUtc.Value + RemovalPeriod);
        int allowedRecords = wouldBan ? MaximumEvidenceRecords : MaximumEvidenceRecords - 1;
        if (_history.Count >= allowedRecords)
            throw new InvalidDataException("Evidence checkpoint is full; no history was dropped or enforcement reset.");
        if (_warnedAtUtc is null && atUtc > DateTimeOffset.MaxValue - RemovalPeriod)
            throw new ArgumentOutOfRangeException(nameof(atUtc), "The removal deadline cannot be represented.");

        var record = new AntiCheatEvidenceRecord(observation.EvidenceId, observation.EpisodeId,
            observation.Assessment, atUtc);
        _history.Add(record);
        _byId.Add(record.EvidenceId, record);
        _lastOperationAtUtc = atUtc;

        bool issueWarning = false;
        bool issueBan = false;
        if (observation.Assessment == EvidenceAssessment.ConfirmedClear)
        {
            _cheatActive = false;
            _requiresRecheck = false;
        }
        else if (_warnedAtUtc is null)
        {
            _firstEpisodeId = observation.EpisodeId;
            _warnedAtUtc = atUtc;
            _cheatActive = true;
            _requiresRecheck = true;
            issueWarning = true;
        }
        else
        {
            AntiCheatBanReason? reason = null;
            if (observation.EpisodeId != _firstEpisodeId || !_cheatActive)
                reason = AntiCheatBanReason.ConfirmedRepeat;
            else if (atUtc >= _warnedAtUtc.Value + RemovalPeriod)
                reason = AntiCheatBanReason.ConfirmedPersistenceAtOrAfterDeadline;

            _cheatActive = true;
            if (reason is not null)
            {
                _bannedAtUtc = atUtc;
                _banReason = reason;
                _requiresRecheck = false;
                issueBan = true;
            }
            else _requiresRecheck = true;
        }

        return Decision(AntiCheatDisposition.Applied, issueWarning, issueBan);
    }

    /// <summary>
    /// Call on client/session restart or reconnect for this account. It preserves
    /// the warning and original deadline, including after a previous clean check.
    /// </summary>
    public AntiCheatDecision RequireRecheck(DateTimeOffset atUtc)
    {
        ValidateOperationTime(atUtc);
        _lastOperationAtUtc = atUtc;
        if (_warnedAtUtc is not null && _bannedAtUtc is null) _requiresRecheck = true;
        return Decision(AntiCheatDisposition.RecheckRequested);
    }

    /// <summary>Advances the trusted clock without inventing a violation.</summary>
    public AntiCheatDecision Evaluate(DateTimeOffset atUtc)
    {
        ValidateOperationTime(atUtc);
        _lastOperationAtUtc = atUtc;
        return Decision(AntiCheatDisposition.Evaluated);
    }

    public AntiCheatSnapshot CaptureSnapshot() => new(_accountId, _createdAtUtc,
        _lastOperationAtUtc, Array.AsReadOnly(_history.ToArray()));

    /// <summary>
    /// Replay a canonical checkpoint, then require fresh verified evidence for a
    /// previously warned account. Storage authenticity is the host's responsibility.
    /// </summary>
    public static AntiCheatCase Restore(AntiCheatSnapshot snapshot, DateTimeOffset atUtc)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        try
        {
            if (snapshot.SchemaVersion != 1)
                throw new InvalidDataException("Unsupported anti-cheat checkpoint schema.");
            ArgumentNullException.ThrowIfNull(snapshot.Evidence);
            if (snapshot.Evidence.Count > MaximumEvidenceRecords)
                throw new InvalidDataException("Anti-cheat checkpoint exceeds its evidence bound.");
            var restored = new AntiCheatCase(snapshot.AccountId, snapshot.CreatedAtUtc);
            ValidateUtc(snapshot.LastOperationAtUtc, nameof(snapshot.LastOperationAtUtc));
            if (snapshot.LastOperationAtUtc < snapshot.CreatedAtUtc)
                throw new InvalidDataException("Checkpoint time precedes its creation.");
            foreach (var record in snapshot.Evidence)
            {
                if (record is null || record.Assessment == EvidenceAssessment.UntrustedReport ||
                    record.ObservedAtUtc > snapshot.LastOperationAtUtc)
                    throw new InvalidDataException("Checkpoint contains invalid evidence.");
                var result = restored.Observe(new(record.EvidenceId, record.EpisodeId, record.Assessment),
                    record.ObservedAtUtc);
                if (result.Disposition != AntiCheatDisposition.Applied)
                    throw new InvalidDataException("Checkpoint is not a canonical applied-evidence history.");
            }
            restored._lastOperationAtUtc = snapshot.LastOperationAtUtc;
            restored.RequireRecheck(atUtc);
            return restored;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            throw new InvalidDataException("Invalid anti-cheat checkpoint or restore clock.", error);
        }
    }

    private AntiCheatDecision Decision(AntiCheatDisposition disposition,
        bool issueWarning = false, bool issueBan = false) =>
        new(disposition, issueWarning, issueBan, CreateStatus());

    private AntiCheatStatus CreateStatus() => new(_accountId, _warnedAtUtc is not null,
        _bannedAtUtc is not null || _cheatActive || _requiresRecheck,
        _requiresRecheck, _bannedAtUtc is not null, _warnedAtUtc,
        _warnedAtUtc + RemovalPeriod,
        _warnedAtUtc is not null && _cheatActive && _bannedAtUtc is null &&
            _lastOperationAtUtc >= _warnedAtUtc.Value + RemovalPeriod,
        _bannedAtUtc, _banReason);

    private void ValidateOperationTime(DateTimeOffset atUtc)
    {
        ValidateUtc(atUtc, nameof(atUtc));
        if (atUtc < _lastOperationAtUtc)
            throw new InvalidOperationException("Trusted anti-cheat clock cannot move backwards.");
    }

    private static void ValidateUtc(DateTimeOffset value, string name)
    {
        if (value.Offset != TimeSpan.Zero)
            throw new ArgumentException("Anti-cheat timestamps must use UTC offset zero.", name);
    }

    private static void ValidateIdentifier(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaximumIdentifierLength)
            throw new ArgumentException("A stable nonempty identifier of at most 128 characters is required.", name);
    }
}
