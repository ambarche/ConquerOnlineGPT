using System.Text.Json.Serialization;

namespace ClassicEvolution.Core;

/// <summary>
/// Development constraints for the fresh server. These values do not prove client compatibility.
/// </summary>
public sealed record ProjectSettings
{
    public const string SupportedGameplayProfile = "classic-5165";
    public const string PendingOldJumpStyle = "5065-style-pending-validation";

    [JsonPropertyName("gameplayProfile")]
    [JsonRequired]
    public string GameplayProfile { get; init; } = SupportedGameplayProfile;

    /// <summary>
    /// An optional client version under investigation, not a selected or implemented adapter.
    /// A null value records that the client decision is still open.
    /// </summary>
    [JsonPropertyName("candidateClientVersion")]
    [JsonRequired]
    public int? CandidateClientVersion { get; init; }

    [JsonPropertyName("oldJumpStyle")]
    [JsonRequired]
    public string OldJumpStyle { get; init; } = PendingOldJumpStyle;

    [JsonPropertyName("clientCompatibilityVerified")]
    [JsonRequired]
    public bool ClientCompatibilityVerified { get; init; }

    /// <summary>Rejects settings that exceed the currently supported development scope.</summary>
    public void Validate()
    {
        if (!string.Equals(GameplayProfile, SupportedGameplayProfile, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The gameplay profile must remain 'classic-5165'.");
        }

        if (CandidateClientVersion is < 1 or > ushort.MaxValue)
        {
            throw new InvalidDataException("A candidate client version must be null or an integer from 1 to 65535.");
        }

        if (!string.Equals(OldJumpStyle, PendingOldJumpStyle, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Old Jump must remain '5065-style-pending-validation' until its behavior is validated.");
        }

        if (ClientCompatibilityVerified)
        {
            throw new InvalidDataException(
                "Client compatibility has not been verified; a configuration value cannot establish compatibility.");
        }
    }
}
