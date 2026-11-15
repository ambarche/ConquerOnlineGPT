using System.Text.Json;
using System.Text.Json.Nodes;
using ClassicEvolution.Core;
using Xunit;

namespace ClassicEvolution.Core.Tests;

public sealed class SettingsLoaderTests
{
    private const string ValidJson = """
        {
          "gameplayProfile": "classic-5165",
          "candidateClientVersion": null,
          "oldJumpStyle": "5065-style-pending-validation",
          "clientCompatibilityVerified": false
        }
        """;

    [Fact]
    public void ValidSettingsRoundTripKeepsClassicGameplayAndUndecidedClient()
    {
        var expected = new ProjectSettings();
        using var config = new TemporaryConfig(JsonSerializer.Serialize(expected));

        var actual = SettingsLoader.Load(config.Path);

        Assert.Equal(expected, actual);
        Assert.Equal("classic-5165", actual.GameplayProfile);
        Assert.Null(actual.CandidateClientVersion);
        Assert.Equal("5065-style-pending-validation", actual.OldJumpStyle);
        Assert.False(actual.ClientCompatibilityVerified);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5165)]
    [InlineData(5518)]
    [InlineData(65535)]
    public void CandidateClientVersionCanBeRecordedWithoutVerifyingCompatibility(int version)
    {
        using var config = new TemporaryConfig(JsonSerializer.Serialize(new ProjectSettings
        {
            CandidateClientVersion = version
        }));

        var actual = SettingsLoader.Load(config.Path);

        Assert.Equal(version, actual.CandidateClientVersion);
        Assert.Equal("classic-5165", actual.GameplayProfile);
        Assert.False(actual.ClientCompatibilityVerified);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(65536)]
    public void RejectsCandidateClientVersionsOutsidePositiveUnsignedSixteenBitRange(int version)
    {
        using var config = new TemporaryConfig(JsonSerializer.Serialize(new ProjectSettings
        {
            CandidateClientVersion = version
        }));

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Theory]
    [InlineData("classic-5518")]
    [InlineData("5165")]
    [InlineData("CLASSIC-5165")]
    public void RejectsUnsupportedGameplayProfiles(string profile)
    {
        using var config = new TemporaryConfig(JsonSerializer.Serialize(new ProjectSettings
        {
            GameplayProfile = profile
        }));

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Fact]
    public void RejectsUnsupportedVerificationClaim()
    {
        using var config = new TemporaryConfig(JsonSerializer.Serialize(new ProjectSettings
        {
            CandidateClientVersion = 5518,
            ClientCompatibilityVerified = true
        }));

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Theory]
    [InlineData("5065")]
    [InlineData("5165")]
    [InlineData("5065-style-verified")]
    public void RejectsUnsupportedOldJumpValues(string oldJumpStyle)
    {
        using var config = new TemporaryConfig(JsonSerializer.Serialize(new ProjectSettings
        {
            OldJumpStyle = oldJumpStyle
        }));

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void RejectsMalformedOrInvalidRootConfiguration(string json)
    {
        using var config = new TemporaryConfig(json);

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Theory]
    [InlineData("gameplayProfile")]
    [InlineData("candidateClientVersion")]
    [InlineData("oldJumpStyle")]
    [InlineData("clientCompatibilityVerified")]
    public void EveryFieldMustBePresentIncludingExplicitUndecidedClient(string field)
    {
        var json = JsonNode.Parse(ValidJson)!.AsObject();
        json.Remove(field);
        using var config = new TemporaryConfig(json.ToJsonString());

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Theory]
    [InlineData("gameplayProfile")]
    [InlineData("oldJumpStyle")]
    [InlineData("clientCompatibilityVerified")]
    public void OnlyTheCandidateClientVersionMayBeNull(string field)
    {
        var json = JsonNode.Parse(ValidJson)!.AsObject();
        json[field] = null;
        using var config = new TemporaryConfig(json.ToJsonString());

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Theory]
    [InlineData("gameplayProfile", "5165")]
    [InlineData("candidateClientVersion", "\"5518\"")]
    [InlineData("oldJumpStyle", "false")]
    [InlineData("clientCompatibilityVerified", "\"false\"")]
    public void RejectsWrongFieldTypes(string field, string wrongValue)
    {
        var json = JsonNode.Parse(ValidJson)!.AsObject();
        json[field] = JsonNode.Parse(wrongValue);
        using var config = new TemporaryConfig(json.ToJsonString());

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Theory]
    [InlineData("protocolVersion")]
    [InlineData("unexpected")]
    public void RejectsUnknownPropertiesIncludingRetiredProtocolVersion(string field)
    {
        var json = JsonNode.Parse(ValidJson)!.AsObject();
        json[field] = 5165;
        using var config = new TemporaryConfig(json.ToJsonString());

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Fact]
    public void RejectsThePreviousStrictProtocolSchema()
    {
        using var config = new TemporaryConfig("""
            {"protocolVersion":5165,"oldJumpStyle":"5065-style-pending-validation","clientCompatibilityVerified":false}
            """);

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Theory]
    [InlineData("\"gameplayProfile\":\"classic-5165\"")]
    [InlineData("\"candidateClientVersion\":5518")]
    public void RejectsDuplicateProperties(string duplicateProperty)
    {
        using var config = new TemporaryConfig("{" + duplicateProperty + "," + ValidJson.Trim()[1..]);

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(config.Path));
    }

    [Fact]
    public void ReportsMissingFilesAsInvalidConfiguration()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"classic-evolution-missing-{Guid.NewGuid():N}.json");

        Assert.Throws<InvalidDataException>(() => SettingsLoader.Load(path));
    }

    private sealed class TemporaryConfig : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"classic-evolution-config-{Guid.NewGuid():N}.json");

        public TemporaryConfig(string json) => File.WriteAllText(Path, json);

        public void Dispose() => File.Delete(Path);
    }
}
