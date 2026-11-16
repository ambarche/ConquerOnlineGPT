using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicEvolution.Operations;

public sealed record RealmConfiguration(
    string RealmId,
    string Environment,
    bool IsPublic,
    bool AccessAllowlistRequired,
    string ResourceNamespace,
    string DatabaseCredentialReference,
    string AuditStore,
    string ConfigurationStore)
{
    public SecretReference DatabaseCredential =>
        SecretReference.Parse(DatabaseCredentialReference);
}

/// <summary>Strict current-phase loader: only an isolated, non-public GMTest realm is accepted.</summary>
public static class RealmConfigurationLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static RealmConfiguration Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("A configuration path is required.", nameof(path));
        return Parse(File.ReadAllText(path));
    }

    public static RealmConfiguration Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 64 * 1024)
            throw new InvalidDataException("Realm configuration must be nonempty and bounded.");
        RealmConfiguration? configuration;
        try
        {
            configuration = JsonSerializer.Deserialize<RealmConfiguration>(json, Options);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Realm configuration JSON is invalid.", exception);
        }
        return Validate(configuration ?? throw new InvalidDataException(
            "Realm configuration is required."));
    }

    public static RealmConfiguration Validate(RealmConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (!string.Equals(configuration.RealmId, "gmtest", StringComparison.Ordinal))
            throw new InvalidDataException("Only the gmtest realm is allowed in the current phase.");
        if (!string.Equals(configuration.Environment, "Development", StringComparison.Ordinal))
            throw new InvalidDataException("GMTest must use the Development environment.");
        if (configuration.IsPublic || !configuration.AccessAllowlistRequired)
            throw new InvalidDataException("GMTest must be private and require an access allowlist.");
        ValidateResource(configuration.ResourceNamespace, "classic-evolution-gmtest",
            nameof(configuration.ResourceNamespace));
        ValidateResource(configuration.AuditStore, "gmtest", nameof(configuration.AuditStore));
        ValidateResource(configuration.ConfigurationStore, "gmtest",
            nameof(configuration.ConfigurationStore));
        SecretReference credential = configuration.DatabaseCredential;
        if (!credential.Name.StartsWith("CLASSIC_EVOLUTION_GMTEST_", StringComparison.Ordinal))
            throw new InvalidDataException("GMTest credentials require the dedicated GMTest namespace.");
        return configuration;
    }

    private static void ValidateResource(string value, string requiredFragment, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128
            || !value.Contains(requiredFragment, StringComparison.OrdinalIgnoreCase)
            || value.Contains("main", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{name} is not isolated to GMTest.");
    }
}
