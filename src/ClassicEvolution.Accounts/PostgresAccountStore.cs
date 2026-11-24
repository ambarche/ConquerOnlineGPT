using ClassicEvolution.Authentication;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Accounts;

public sealed class PostgresAccountStore : IAccountCredentialStore, IAsyncDisposable
{
    private const int MaximumLoginLength = 128;
    private const int MaximumPasswordHashLength = 512;
    private readonly NpgsqlDataSource _dataSource;
    private readonly string _realmId;

    private PostgresAccountStore(NpgsqlDataSource dataSource, string realmId)
    {
        _dataSource = dataSource;
        _realmId = realmId;
    }

    public static async Task<PostgresAccountStore> OpenAsync(string connectionString,
        string realmId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("A database connection string is required.",
                nameof(connectionString));
        ValidateRealmId(realmId);

        NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionString);
        try
        {
            await PostgresAccountMigrations.ApplyAsync(dataSource, cancellationToken)
                .ConfigureAwait(false);
            return new PostgresAccountStore(dataSource, realmId);
        }
        catch
        {
            await dataSource.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask<AccountCredential?> FindByLoginAsync(string normalizedLogin,
        CancellationToken cancellationToken)
    {
        string login = NormalizeLogin(normalizedLogin);
        if (login.Length == 0) return null;

        await using NpgsqlCommand command = _dataSource.CreateCommand("""
            SELECT account_id, password_hash, is_enabled, locked_until_utc
            FROM accounts
            WHERE realm_id = $1 AND normalized_login = $2
            """);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, _realmId);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, login);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken)
            .ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) return null;
        return new AccountCredential(
            reader.GetGuid(0).ToString("D"),
            reader.GetString(1),
            reader.GetBoolean(2),
            reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3));
    }

    public async Task<string> CreateAsync(string login, string passwordHash,
        CancellationToken cancellationToken = default)
    {
        string normalizedLogin = NormalizeLogin(login);
        if (normalizedLogin.Length == 0)
            throw new ArgumentException("A bounded account login is required.", nameof(login));
        if (string.IsNullOrWhiteSpace(passwordHash)
            || passwordHash.Length > MaximumPasswordHashLength)
            throw new ArgumentException("A bounded encoded password hash is required.",
                nameof(passwordHash));

        Guid accountId = Guid.CreateVersion7();
        await using NpgsqlCommand command = _dataSource.CreateCommand("""
            INSERT INTO accounts
                (realm_id, account_id, normalized_login, password_hash,
                 is_enabled, locked_until_utc, created_at_utc)
            VALUES ($1, $2, $3, $4, TRUE, NULL, CURRENT_TIMESTAMP)
            """);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, _realmId);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, accountId);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, normalizedLogin);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, passwordHash);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return accountId.ToString("D");
    }

    public ValueTask DisposeAsync() => _dataSource.DisposeAsync();

    private static string NormalizeLogin(string? login)
    {
        string normalized = login?.Trim().ToLowerInvariant() ?? string.Empty;
        return normalized.Length is > 0 and <= MaximumLoginLength ? normalized : string.Empty;
    }

    private static void ValidateRealmId(string realmId)
    {
        if (string.IsNullOrWhiteSpace(realmId) || realmId.Length > 64
            || !realmId.All(character => char.IsAsciiLetterOrDigit(character)
                || character is '-' or '_'))
            throw new ArgumentException("A bounded realm identifier is required.",
                nameof(realmId));
    }
}
