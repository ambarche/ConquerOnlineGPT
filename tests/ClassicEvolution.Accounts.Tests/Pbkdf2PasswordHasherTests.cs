using ClassicEvolution.Accounts;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed class Pbkdf2PasswordHasherTests
{
    [Fact]
    public void HashUsesRandomSaltAndVerifiesOnlyCorrectPassword()
    {
        var hasher = new Pbkdf2PasswordHasher();

        string first = hasher.Hash("test-password");
        string second = hasher.Hash("test-password");

        Assert.NotEqual(first, second);
        Assert.True(hasher.Verify("test-password", first));
        Assert.True(hasher.Verify("test-password", second));
        Assert.False(hasher.Verify("wrong-password", first));
    }

    [Theory]
    [InlineData("")]
    [InlineData("plaintext-password")]
    [InlineData("$cce-pbkdf2-sha256$v=1$i=1$AA==$AA==")]
    [InlineData("$cce-pbkdf2-sha256$v=1$i=600000$not-base64$not-base64")]
    public void MalformedOrUnsupportedHashFailsClosed(string encodedHash)
    {
        var hasher = new Pbkdf2PasswordHasher();
        Assert.False(hasher.Verify("test-password", encodedHash));
    }
}
