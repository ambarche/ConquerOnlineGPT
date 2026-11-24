using System.Security.Cryptography;
using System.Text;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Accounts;

internal static class PostgresAccountMigrations
{
    private const long MigrationLockId = 4_343_219_001;
    private const int MigrationVersion = 1;
    private const string MigrationSql = """
        CREATE TABLE accounts (
            realm_id text NOT NULL,
            account_id uuid NOT NULL,
            normalized_login varchar(128) NOT NULL,
            password_hash varchar(512) NOT NULL,
            is_enabled boolean NOT NULL DEFAULT TRUE,
            locked_until_utc timestamptz NULL,
            created_at_utc timestamptz NOT NULL,
            CONSTRAINT accounts_primary_key PRIMARY KEY (realm_id, account_id),
            CONSTRAINT accounts_login_unique UNIQUE (realm_id, normalized_login),
            CONSTRAINT accounts_realm_not_blank CHECK (length(btrim(realm_id)) > 0),
            CONSTRAINT accounts_login_normalized CHECK (
                normalized_login = lower(btrim(normalized_login))
                AND length(normalized_login) > 0),
            CONSTRAINT accounts_password_hash_not_blank CHECK (
                length(btrim(password_hash)) > 0)
        );
        """;

    public static async Task ApplyAsync(NpgsqlDataSource dataSource,
        CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = await dataSource.OpenConnectionAsync(
            cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            cancellationToken).ConfigureAwait(false);

        await ExecuteAsync(connection, transaction,
            $"SELECT pg_advisory_xact_lock({MigrationLockId})", cancellationToken)
            .ConfigureAwait(false);
        await ExecuteAsync(connection, transaction, """
            CREATE TABLE IF NOT EXISTS classic_evolution_schema_migrations (
                version integer PRIMARY KEY,
                checksum char(64) NOT NULL,
                applied_at_utc timestamptz NOT NULL
            )
            """, cancellationToken).ConfigureAwait(false);

        string checksum = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(MigrationSql)));
        await using var existingCommand = new NpgsqlCommand("""
            SELECT checksum
            FROM classic_evolution_schema_migrations
            WHERE version = $1
            """, connection, transaction);
        existingCommand.Parameters.AddWithValue(NpgsqlDbType.Integer, MigrationVersion);
        object? existing = await existingCommand.ExecuteScalarAsync(cancellationToken)
            .ConfigureAwait(false);
        if (existing is string existingChecksum)
        {
            if (!string.Equals(existingChecksum, checksum, StringComparison.Ordinal))
                throw new InvalidDataException(
                    $"Account migration {MigrationVersion} checksum mismatch.");
        }
        else
        {
            await ExecuteAsync(connection, transaction, MigrationSql, cancellationToken)
                .ConfigureAwait(false);
            await using var recordCommand = new NpgsqlCommand("""
                INSERT INTO classic_evolution_schema_migrations
                    (version, checksum, applied_at_utc)
                VALUES ($1, $2, CURRENT_TIMESTAMP)
                """, connection, transaction);
            recordCommand.Parameters.AddWithValue(NpgsqlDbType.Integer, MigrationVersion);
            recordCommand.Parameters.AddWithValue(NpgsqlDbType.Char, checksum);
            await recordCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
