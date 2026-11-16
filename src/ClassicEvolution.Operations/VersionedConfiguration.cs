using System.Collections.ObjectModel;

namespace ClassicEvolution.Operations;

public enum ConfigurationReloadMode
{
    SafeLive,
    RestartRequired
}

public sealed record IntegerSettingDefinition(string Key, int Minimum, int Maximum,
    ConfigurationReloadMode ReloadMode);

public sealed record ConfigurationChange(string Key, int? OldValue, int NewValue,
    ConfigurationReloadMode ReloadMode);

public sealed record ConfigurationSnapshot(long Version, DateTimeOffset ActivatedAtUtc,
    IReadOnlyDictionary<string, int> Values);

public sealed record ConfigurationPreview(long BaseVersion,
    IReadOnlyList<ConfigurationChange> Changes, IReadOnlyDictionary<string, int> ProposedValues)
{
    public bool RequiresRestart => Changes.Any(change =>
        change.ReloadMode == ConfigurationReloadMode.RestartRequired);
}

public sealed record ConfigurationAuditEvent(long FromVersion, long ToVersion,
    string ActorId, string Reason, DateTimeOffset OccurredAtUtc,
    IReadOnlyList<ConfigurationChange> Changes);

public interface IConfigurationAuditSink
{
    ValueTask AppendAsync(ConfigurationAuditEvent auditEvent,
        CancellationToken cancellationToken = default);
}

/// <summary>Thread-safe immutable snapshots with validation, optimistic activation and rollback.</summary>
public sealed class VersionedConfigurationManager
{
    private readonly object _gate = new();
    private readonly IReadOnlyDictionary<string, IntegerSettingDefinition> _definitions;
    private readonly List<ConfigurationSnapshot> _history = [];
    private readonly IConfigurationAuditSink _audit;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _activationGate = new(1, 1);
    private ConfigurationSnapshot _current;

    public VersionedConfigurationManager(IEnumerable<IntegerSettingDefinition> definitions,
        IReadOnlyDictionary<string, int> initialValues, IConfigurationAuditSink audit,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        _definitions = definitions.ToDictionary(definition => definition.Key,
            StringComparer.Ordinal);
        if (_definitions.Count == 0)
            throw new ArgumentException("At least one setting definition is required.",
                nameof(definitions));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _timeProvider = timeProvider ?? TimeProvider.System;
        IReadOnlyDictionary<string, int> validated = ValidateComplete(initialValues);
        _current = new(1, _timeProvider.GetUtcNow().ToUniversalTime(), validated);
        _history.Add(_current);
    }

    public ConfigurationSnapshot Current
    {
        get { lock (_gate) return _current; }
    }

    public IReadOnlyList<ConfigurationSnapshot> History
    {
        get { lock (_gate) return _history.ToArray(); }
    }

    public ConfigurationPreview Preview(long expectedVersion,
        IReadOnlyDictionary<string, int> proposedChanges)
    {
        ArgumentNullException.ThrowIfNull(proposedChanges);
        lock (_gate)
        {
            if (_current.Version != expectedVersion)
                throw new InvalidOperationException("The configuration version is stale.");
            var proposed = _current.Values.ToDictionary(pair => pair.Key, pair => pair.Value,
                StringComparer.Ordinal);
            var changes = new List<ConfigurationChange>();
            foreach ((string key, int value) in proposedChanges)
            {
                IntegerSettingDefinition definition = GetDefinition(key);
                ValidateValue(definition, value);
                int? old = proposed.TryGetValue(key, out int oldValue) ? oldValue : null;
                if (old == value) continue;
                proposed[key] = value;
                changes.Add(new(key, old, value, definition.ReloadMode));
            }
            return new(_current.Version, changes.AsReadOnly(), ReadOnly(proposed));
        }
    }

    public async ValueTask<ConfigurationSnapshot> ActivateAsync(ConfigurationPreview preview,
        string actorId, string reason, bool allowRestartRequired = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ValidateAuditText(actorId, 128, nameof(actorId));
        ValidateAuditText(reason, 512, nameof(reason));
        await _activationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ConfigurationSnapshot next;
            ConfigurationAuditEvent auditEvent;
            lock (_gate)
            {
                if (_current.Version != preview.BaseVersion)
                    throw new InvalidOperationException("The configuration preview is stale.");
                if (preview.RequiresRestart && !allowRestartRequired)
                    throw new InvalidOperationException("The configuration requires an explicit restart activation.");
                if (preview.Changes.Count == 0) return _current;
                IReadOnlyDictionary<string, int> validated = ValidateComplete(preview.ProposedValues);
                DateTimeOffset now = _timeProvider.GetUtcNow().ToUniversalTime();
                next = new(_current.Version + 1, now, validated);
                auditEvent = new(_current.Version, next.Version, actorId, reason, now,
                    preview.Changes.ToArray());
            }

            // Fail closed before publishing the new immutable snapshot.
            await _audit.AppendAsync(auditEvent, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                _current = next;
                _history.Add(next);
                return next;
            }
        }
        finally
        {
            _activationGate.Release();
        }
    }

    public ConfigurationPreview PreviewRollback(long expectedVersion, long targetVersion)
    {
        lock (_gate)
        {
            if (_current.Version != expectedVersion)
                throw new InvalidOperationException("The configuration version is stale.");
            ConfigurationSnapshot target = _history.SingleOrDefault(snapshot =>
                snapshot.Version == targetVersion) ?? throw new ArgumentException(
                "The rollback target does not exist.", nameof(targetVersion));
            var changes = target.Values.Where(pair => _current.Values[pair.Key] != pair.Value)
                .Select(pair => new ConfigurationChange(pair.Key, _current.Values[pair.Key],
                    pair.Value, GetDefinition(pair.Key).ReloadMode)).ToArray();
            return new(_current.Version, changes, target.Values);
        }
    }

    private IReadOnlyDictionary<string, int> ValidateComplete(
        IReadOnlyDictionary<string, int> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != _definitions.Count || values.Keys.Any(key => !_definitions.ContainsKey(key)))
            throw new ArgumentException("Every registered setting must have exactly one value.",
                nameof(values));
        foreach ((string key, int value) in values) ValidateValue(GetDefinition(key), value);
        return ReadOnly(values);
    }

    private IntegerSettingDefinition GetDefinition(string key) =>
        _definitions.TryGetValue(key, out IntegerSettingDefinition? definition)
            ? definition
            : throw new ArgumentException("The setting is not registered.", nameof(key));

    private static void ValidateValue(IntegerSettingDefinition definition, int value)
    {
        if (string.IsNullOrWhiteSpace(definition.Key) || definition.Key.Length > 128
            || definition.Minimum > definition.Maximum)
            throw new ArgumentException("The setting definition is invalid.");
        if (value < definition.Minimum || value > definition.Maximum)
            throw new ArgumentOutOfRangeException(definition.Key,
                $"Value must be between {definition.Minimum} and {definition.Maximum}.");
    }

    private static IReadOnlyDictionary<string, int> ReadOnly(
        IReadOnlyDictionary<string, int> values) => new ReadOnlyDictionary<string, int>(
            values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));

    private static void ValidateAuditText(string value, int maximum, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum || value.Any(char.IsControl))
            throw new ArgumentException("A bounded printable value is required.", name);
    }
}
