using ClassicEvolution.Operations;
using Xunit;

namespace ClassicEvolution.Operations.Tests;

public sealed class RealmAndSecretsTests
{
    private const string ValidJson = """
        {
          "realmId": "gmtest",
          "environment": "Development",
          "isPublic": false,
          "accessAllowlistRequired": true,
          "resourceNamespace": "classic-evolution-gmtest",
          "databaseCredentialReference": "env:CLASSIC_EVOLUTION_GMTEST_DATABASE",
          "auditStore": "gmtest-audit",
          "configurationStore": "gmtest-configuration"
        }
        """;

    [Fact]
    public void ValidPrivateGmTestConfigurationUsesSecretReferenceOnly()
    {
        RealmConfiguration configuration = RealmConfigurationLoader.Parse(ValidJson);
        Assert.Equal("gmtest", configuration.RealmId);
        Assert.False(configuration.IsPublic);
        Assert.True(configuration.AccessAllowlistRequired);
        Assert.Equal("env:CLASSIC_EVOLUTION_GMTEST_DATABASE",
            configuration.DatabaseCredential.ToString());
    }

    [Theory]
    [InlineData("\"realmId\": \"gmtest\"", "\"realmId\": \"main\"")]
    [InlineData("\"isPublic\": false", "\"isPublic\": true")]
    [InlineData("\"accessAllowlistRequired\": true", "\"accessAllowlistRequired\": false")]
    [InlineData("env:CLASSIC_EVOLUTION_GMTEST_DATABASE", "plaintext-password")]
    public void MainPublicUnrestrictedOrInlineCredentialConfigurationIsRejected(
        string original, string replacement)
    {
        Assert.ThrowsAny<Exception>(() =>
            RealmConfigurationLoader.Parse(ValidJson.Replace(original, replacement,
                StringComparison.Ordinal)));
    }

    [Fact]
    public void UnknownRealmFieldIsRejected()
    {
        string json = ValidJson.Replace("\n}", ",\n  \"unexpected\": true\n}",
            StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => RealmConfigurationLoader.Parse(json));
    }

    [Theory]
    [InlineData("secret")]
    [InlineData("file:/tmp/secret")]
    [InlineData("env:")]
    [InlineData("env:BAD-NAME")]
    public void SecretReferenceRejectsInlineOrUnsupportedValues(string value)
    {
        Assert.Throws<ArgumentException>(() => SecretReference.Parse(value));
    }
}
