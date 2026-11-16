namespace ClassicEvolution.Operations;

/// <summary>Reference to secret material. The secret itself must never be stored in game configuration.</summary>
public readonly record struct SecretReference
{
    private const string EnvironmentProvider = "env";

    private SecretReference(string provider, string name)
    {
        Provider = provider;
        Name = name;
    }

    public string Provider { get; }
    public string Name { get; }

    public static SecretReference Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 160)
            throw new ArgumentException("A bounded secret reference is required.", nameof(value));
        string[] parts = value.Split(':', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !string.Equals(parts[0], EnvironmentProvider,
                StringComparison.Ordinal) || !IsValidName(parts[1]))
            throw new ArgumentException("Only env:NAME secret references are allowed.", nameof(value));
        return new SecretReference(parts[0], parts[1]);
    }

    public override string ToString() => $"{Provider}:{Name}";

    private static bool IsValidName(string name) => name is { Length: >= 1 and <= 128 }
        && name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
}

public interface ISecretProvider
{
    ValueTask<string> GetRequiredAsync(SecretReference reference,
        CancellationToken cancellationToken = default);
}

public sealed class EnvironmentSecretProvider : ISecretProvider
{
    public ValueTask<string> GetRequiredAsync(SecretReference reference,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.Equals(reference.Provider, "env", StringComparison.Ordinal))
            throw new InvalidOperationException("The secret provider is not supported.");
        string? value = Environment.GetEnvironmentVariable(reference.Name);
        if (string.IsNullOrEmpty(value))
            throw new InvalidOperationException($"Required secret reference {reference} is unresolved.");
        return ValueTask.FromResult(value);
    }
}
