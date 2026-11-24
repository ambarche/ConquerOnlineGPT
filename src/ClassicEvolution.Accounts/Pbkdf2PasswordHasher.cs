using System.Security.Cryptography;
using ClassicEvolution.Authentication;

namespace ClassicEvolution.Accounts;

public sealed class Pbkdf2PasswordHasher : IPasswordVerifier
{
    private const string Algorithm = "cce-pbkdf2-sha256";
    private const int Iterations = 600_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        if (password.Length > 1024)
            throw new ArgumentOutOfRangeException(nameof(password));

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations,
            HashAlgorithmName.SHA256, HashSize);
        return $"${Algorithm}$v=1$i={Iterations}${Convert.ToBase64String(salt)}$" +
            Convert.ToBase64String(hash);
    }

    public bool Verify(string suppliedPassword, string encodedPasswordHash)
    {
        if (string.IsNullOrEmpty(suppliedPassword) || suppliedPassword.Length > 1024
            || string.IsNullOrEmpty(encodedPasswordHash))
            return false;

        string[] parts = encodedPasswordHash.Split('$', StringSplitOptions.None);
        if (parts.Length != 6 || parts[0].Length != 0
            || !string.Equals(parts[1], Algorithm, StringComparison.Ordinal)
            || !string.Equals(parts[2], "v=1", StringComparison.Ordinal)
            || !string.Equals(parts[3], $"i={Iterations}", StringComparison.Ordinal))
            return false;

        try
        {
            byte[] salt = Convert.FromBase64String(parts[4]);
            byte[] expected = Convert.FromBase64String(parts[5]);
            if (salt.Length != SaltSize || expected.Length != HashSize) return false;
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(suppliedPassword, salt, Iterations,
                HashAlgorithmName.SHA256, HashSize);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
