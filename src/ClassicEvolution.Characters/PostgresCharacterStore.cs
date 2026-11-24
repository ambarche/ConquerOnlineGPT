using System.Security.Cryptography;
using System.Text;
using ClassicEvolution.Gameplay;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Characters;

public sealed record GameCharacter(Guid Id, string Name, PlayableClass Class, int Level);

/// <summary>Only writer of durable Character identity; strictly realm/account scoped.</summary>
public sealed class PostgresCharacterStore : IAsyncDisposable
{
    private const int MigrationVersion = 2;
    private const long MigrationLockId = 4_343_219_001;
    private const string MigrationSql = """
        CREATE TABLE characters (
            realm_id text NOT NULL,
            character_id uuid NOT NULL,
            account_id uuid NOT NULL,
            name varchar(16) NOT NULL,
            normalized_name varchar(16) NOT NULL,
            class_name varchar(32) NOT NULL,
            level integer NOT NULL DEFAULT 1,
            created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            CONSTRAINT characters_pk PRIMARY KEY (realm_id, character_id),
            CONSTRAINT characters_one_per_account UNIQUE (realm_id, account_id),
            CONSTRAINT characters_unique_name UNIQUE (realm_id, normalized_name),
            CONSTRAINT characters_account_fk FOREIGN KEY (realm_id, account_id)
                REFERENCES accounts(realm_id, account_id) ON DELETE RESTRICT,
            CONSTRAINT characters_level_positive CHECK (level >= 1),
            CONSTRAINT characters_name_normalized CHECK (normalized_name = lower(name))
        );
        """;
    private readonly NpgsqlDataSource _source;
    private readonly string _realm;

    private PostgresCharacterStore(NpgsqlDataSource source, string realm)
    {
        _source = source;
        _realm = realm;
    }

    public static async Task<PostgresCharacterStore> OpenAsync(
        string connectionString, string realm, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Database connection is required.", nameof(connectionString));
        if (string.IsNullOrWhiteSpace(realm) || realm.Length > 64 ||
            !realm.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new ArgumentException("Invalid realm.", nameof(realm));

        NpgsqlDataSource source = NpgsqlDataSource.Create(connectionString);
        try
        {
            await using NpgsqlConnection connection = await source.OpenConnectionAsync(cancellationToken);
            await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);
            await using (var command = new NpgsqlCommand(
                $"SELECT pg_advisory_xact_lock({MigrationLockId})", connection, transaction))
                await command.ExecuteNonQueryAsync(cancellationToken);
            string checksum = Convert.ToHexStringLower(
                SHA256.HashData(Encoding.UTF8.GetBytes(MigrationSql)));
            await using (var command = new NpgsqlCommand("""
                SELECT checksum FROM classic_evolution_schema_migrations WHERE version = $1
                """, connection, transaction))
            {
                command.Parameters.AddWithValue(NpgsqlDbType.Integer, MigrationVersion);
                object? actual = await command.ExecuteScalarAsync(cancellationToken);
                if (actual is string recorded)
                {
                    if (!string.Equals(recorded, checksum, StringComparison.Ordinal))
                        throw new InvalidDataException("Character migration checksum mismatch.");
                }
                else
                {
                    await using (var create = new NpgsqlCommand(MigrationSql, connection, transaction))
                        await create.ExecuteNonQueryAsync(cancellationToken);
                    await using var record = new NpgsqlCommand("""
                        INSERT INTO classic_evolution_schema_migrations
                            (version, checksum, applied_at_utc) VALUES ($1, $2, CURRENT_TIMESTAMP)
                        """, connection, transaction);
                    record.Parameters.AddWithValue(NpgsqlDbType.Integer, MigrationVersion);
                    record.Parameters.AddWithValue(NpgsqlDbType.Char, checksum);
                    await record.ExecuteNonQueryAsync(cancellationToken);
                }
            }
            await transaction.CommitAsync(cancellationToken);
            return new PostgresCharacterStore(source, realm);
        }
        catch
        {
            await source.DisposeAsync();
            throw;
        }
    }

    public async Task<GameCharacter?> CreateAsync(
        string accountId, string? name, PlayableClass playerClass,
        CancellationToken cancellationToken = default)
    {
        Guid owner = ParseAccount(accountId);
        if (!Enum.IsDefined(playerClass))
            throw new ArgumentException("Invalid class.", nameof(playerClass));
        if (name is null || name.Length is < 3 or > 16 ||
            !name.All(c => char.IsAsciiLetterOrDigit(c)))
            throw new ArgumentException("Character name must be 3-16 ASCII letters or digits.", nameof(name));
        Guid id = Guid.CreateVersion7();
        await using NpgsqlCommand command = _source.CreateCommand("""
            INSERT INTO characters (realm_id, character_id, account_id, name,
                normalized_name, class_name, level)
            VALUES ($1, $2, $3, $4, $5, $6, 1)
            ON CONFLICT DO NOTHING
            RETURNING character_id
            """);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, id);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
        command.Parameters.AddWithValue(NpgsqlDbType.Varchar, name);
        command.Parameters.AddWithValue(NpgsqlDbType.Varchar, name.ToLowerInvariant());
        command.Parameters.AddWithValue(NpgsqlDbType.Varchar, playerClass.ToString());
        object? inserted = await command.ExecuteScalarAsync(cancellationToken);
        return inserted is Guid ? new GameCharacter(id, name, playerClass, 1) : null;
    }

    public async Task<GameCharacter?> GetForAccountAsync(
        string accountId, CancellationToken cancellationToken = default)
    {
        Guid owner = ParseAccount(accountId);
        await using NpgsqlCommand command = _source.CreateCommand("""
            SELECT character_id, name, class_name, level
            FROM characters WHERE realm_id = $1 AND account_id = $2
            """);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadCharacter(reader) : null;
    }

    public async Task<GameCharacter?> SelectAsync(
        string accountId, Guid characterId, CancellationToken cancellationToken = default)
    {
        Guid owner = ParseAccount(accountId);
        await using NpgsqlCommand command = _source.CreateCommand("""
            SELECT character_id, name, class_name, level
            FROM characters WHERE realm_id = $1 AND account_id = $2 AND character_id = $3
            """);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadCharacter(reader) : null;
    }

    private static GameCharacter ReadCharacter(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetString(1),
            Enum.Parse<PlayableClass>(reader.GetString(2), ignoreCase: false), reader.GetInt32(3));

    private static Guid ParseAccount(string id) =>
        Guid.TryParseExact(id, "D", out Guid parsed) ? parsed :
            throw new ArgumentException("Invalid authenticated account.", nameof(id));

    public ValueTask DisposeAsync() => _source.DisposeAsync();
}
