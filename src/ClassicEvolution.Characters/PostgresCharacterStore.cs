using System.Security.Cryptography;
using System.Text;
using ClassicEvolution.Gameplay;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Characters;

public sealed record GameCharacter(Guid Id, string Name, PlayableClass Class, int Level, long Experience = 0, int CompletedRebirths = 0, bool IsTaoistTraining = false);

/// <summary>Only writer of durable Character identity; strictly realm/account scoped.</summary>
public sealed partial class PostgresCharacterStore : IAsyncDisposable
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
    // Additive migration: retain the exact version-2 SQL/checksum.
    private const string ExperienceMigrationSql = """
        ALTER TABLE characters ADD COLUMN experience bigint NOT NULL DEFAULT 0
            CHECK (experience >= 0);
        CREATE TABLE gmtest_experience_grants (
            realm_id text NOT NULL,
            grant_id uuid NOT NULL,
            character_id uuid NOT NULL,
            amount bigint NOT NULL CHECK (amount BETWEEN 1 AND 100000),
            granted_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (realm_id, grant_id),
            FOREIGN KEY (realm_id, character_id)
                REFERENCES characters(realm_id, character_id) ON DELETE RESTRICT
        );
        """;
    private const string RebornStateSql = """
        ALTER TABLE characters ADD COLUMN completed_rebirths integer NOT NULL DEFAULT 0
            CHECK (completed_rebirths BETWEEN 0 AND 2);
        """;
    // GMTest character transition history, independent of not-yet-integrated skill/item effects.
    private const string RebornHistorySql = """
        CREATE TABLE gmtest_rebirth_history (
            realm_id text NOT NULL,
            character_id uuid NOT NULL,
            rebirth_number integer NOT NULL CHECK (rebirth_number BETWEEN 1 AND 2),
            previous_class varchar(32) NOT NULL,
            previous_level integer NOT NULL CHECK (previous_level >= 1),
            previous_experience bigint NOT NULL CHECK (previous_experience >= 0),
            chosen_class varchar(32) NOT NULL,
            completed_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (realm_id, character_id, rebirth_number),
            FOREIGN KEY (realm_id, character_id)
                REFERENCES characters(realm_id, character_id) ON DELETE RESTRICT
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
            foreach (var (version, sql) in new[] { (MigrationVersion, MigrationSql), (3, ExperienceMigrationSql), (9, RebornStateSql), (13, RebornHistorySql), (14, RebornSkillStateSql), (15, WorldPositionSql), (17, TaoistTrainingSql) })
            {
            string checksum = Convert.ToHexStringLower(
                SHA256.HashData(Encoding.UTF8.GetBytes(sql)));
            await using (var command = new NpgsqlCommand("""
                SELECT checksum FROM classic_evolution_schema_migrations WHERE version = $1
                """, connection, transaction))
            {
                command.Parameters.AddWithValue(NpgsqlDbType.Integer, version);
                object? actual = await command.ExecuteScalarAsync(cancellationToken);
                if (actual is string recorded)
                {
                    if (!string.Equals(recorded, checksum, StringComparison.Ordinal))
                        throw new InvalidDataException("Character migration checksum mismatch.");
                }
                else
                {
                    await using (var create = new NpgsqlCommand(sql, connection, transaction))
                        await create.ExecuteNonQueryAsync(cancellationToken);
                    await using var record = new NpgsqlCommand("""
                        INSERT INTO classic_evolution_schema_migrations
                            (version, checksum, applied_at_utc) VALUES ($1, $2, CURRENT_TIMESTAMP)
                        """, connection, transaction);
                    record.Parameters.AddWithValue(NpgsqlDbType.Integer, version);
                    record.Parameters.AddWithValue(NpgsqlDbType.Char, checksum);
                    await record.ExecuteNonQueryAsync(cancellationToken);
                }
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
        CancellationToken cancellationToken = default, bool taoistTraining = false)
    {
        Guid owner = ParseAccount(accountId);
        if (taoistTraining && (_realm != "gmtest" || playerClass != PlayableClass.WaterTaoist))
            throw new ArgumentException("Invalid initial Taoist training route.", nameof(taoistTraining));
        if (!Enum.IsDefined(playerClass))
            throw new ArgumentException("Invalid class.", nameof(playerClass));
        if (name is null || name.Length is < 3 or > 16 ||
            !name.All(c => char.IsAsciiLetterOrDigit(c)))
            throw new ArgumentException("Character name must be 3-16 ASCII letters or digits.", nameof(name));
        Guid id = Guid.CreateVersion7();
        await using NpgsqlCommand command = _source.CreateCommand("""
            INSERT INTO characters (realm_id, character_id, account_id, name,
                normalized_name, class_name, level, taoist_training)
            VALUES ($1, $2, $3, $4, $5, $6, 1, $7)
            ON CONFLICT DO NOTHING
            RETURNING character_id
            """);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, id);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
        command.Parameters.AddWithValue(NpgsqlDbType.Varchar, name);
        command.Parameters.AddWithValue(NpgsqlDbType.Varchar, name.ToLowerInvariant());
        command.Parameters.AddWithValue(NpgsqlDbType.Varchar, playerClass.ToString());
        command.Parameters.AddWithValue(NpgsqlDbType.Boolean, taoistTraining);
        object? inserted = await command.ExecuteScalarAsync(cancellationToken);
        return inserted is Guid ? new GameCharacter(id, name, playerClass, 1, IsTaoistTraining: taoistTraining) : null;
    }

    public async Task<GameCharacter?> GetForAccountAsync(
        string accountId, CancellationToken cancellationToken = default)
    {
        Guid owner = ParseAccount(accountId);
        await using NpgsqlCommand command = _source.CreateCommand("""
            SELECT character_id, name, class_name, level, experience, completed_rebirths, taoist_training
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
            SELECT character_id, name, class_name, level, experience, completed_rebirths, taoist_training
            FROM characters WHERE realm_id = $1 AND account_id = $2 AND character_id = $3
            """);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadCharacter(reader) : null;
    }

    // GMTest-only, called with server-owned kill identity and recipient. The
    // receipt and balance change share one transaction; repeat of the same grant
    // returns the durable balance without incrementing it again.
    public long? TryAwardGmtestExperience(Guid grantId, Guid characterId, long amount) =>
        TryAwardGmtestProgress(grantId, characterId, amount, [])?.Experience;

    // Thresholds are a bounded, explicit GMTest fixture indexed by current level
    // minus one. An absent next threshold retains EXP; it is not a level cap.
    public (int Level, long Experience)? TryAwardGmtestProgress(Guid grantId, Guid characterId,
        long amount, IReadOnlyList<long> thresholds)
    {
        try
        {
            using var connection = _source.OpenConnection();
            using var transaction = connection.BeginTransaction();
            var result = ApplyGmtestProgress(transaction, grantId, characterId, amount, thresholds);
            if (result is not { } value) return null;
            transaction.Commit();
            return (value.Level, value.Experience);
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
        catch (OverflowException) { return null; }
    }

    // Server composition uses the same realm database and transaction as Items.
    // This owner never commits an enlisted transaction; only the caller can.
    public (int Level, long Experience, bool Created)? ApplyGmtestProgress(NpgsqlTransaction transaction,
        Guid grantId, Guid characterId, long amount, IReadOnlyList<long> thresholds)
    {
        if (!GmtestLevelProgression.IsValid(thresholds) ||
            _realm != "gmtest" || grantId == Guid.Empty || characterId == Guid.Empty ||
            amount is < 1 or > 100000 || transaction.Connection is not NpgsqlConnection connection)
            return null;
        using (var insert = new NpgsqlCommand("""
            INSERT INTO gmtest_experience_grants (realm_id, grant_id, character_id, amount)
            VALUES ($1, $2, $3, $4) ON CONFLICT DO NOTHING
            """, connection, transaction) { CommandTimeout = 3 })
        {
            insert.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
            insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, grantId);
            insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            insert.Parameters.AddWithValue(NpgsqlDbType.Bigint, amount);
            if (insert.ExecuteNonQuery() == 1)
            {
                int level;
                long experience;
                using (var read = new NpgsqlCommand("""
                    SELECT level, experience FROM characters
                    WHERE realm_id = $1 AND character_id = $2 FOR NO KEY UPDATE
                    """, connection, transaction) { CommandTimeout = 3 })
                {
                    read.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
                    read.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
                    using var row = read.ExecuteReader();
                    if (!row.Read()) return null;
                    level = row.GetInt32(0);
                    experience = row.GetInt64(1);
                }
                (level, experience) = GmtestLevelProgression.Advance(level, experience, amount, thresholds);
                using var update = new NpgsqlCommand("""
                    UPDATE characters SET level = $3, experience = $4
                    WHERE realm_id = $1 AND character_id = $2
                    """, connection, transaction) { CommandTimeout = 3 };
                update.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
                update.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
                update.Parameters.AddWithValue(NpgsqlDbType.Integer, level);
                update.Parameters.AddWithValue(NpgsqlDbType.Bigint, experience);
                if (update.ExecuteNonQuery() != 1) return null;
                return (level, experience, true);
            }
        }
        using var existing = new NpgsqlCommand("""
            SELECT c.level, c.experience FROM gmtest_experience_grants g
            JOIN characters c ON c.realm_id = g.realm_id AND c.character_id = g.character_id
            WHERE g.realm_id = $1 AND g.grant_id = $2 AND g.character_id = $3 AND g.amount = $4
            """, connection, transaction) { CommandTimeout = 3 };
        existing.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
        existing.Parameters.AddWithValue(NpgsqlDbType.Uuid, grantId);
        existing.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
        existing.Parameters.AddWithValue(NpgsqlDbType.Bigint, amount);
        (int Level, long Experience) balance;
        using (var row = existing.ExecuteReader())
        {
            if (!row.Read()) return null;
            balance = (row.GetInt32(0), row.GetInt64(1));
        }
        return (balance.Level, balance.Experience, false);
    }

    // Isolated GMTest character-only transition. Not exposed by either client:
    // skills, item transformations, quests and stat awards require their owners.
    // The expected count fences stale/replayed requests across concurrent calls.
    public async Task<GameCharacter?> TryApplyGmtestRebirthAsync(
        string accountId, Guid characterId, int expectedRebirths, PlayableClass chosenClass,
        CancellationToken cancellationToken = default,
        Func<NpgsqlTransaction, Guid, bool>? applyEquipment = null,
        bool testSkillRetention = false)
    {
        if (_realm != "gmtest" || characterId == Guid.Empty ||
            expectedRebirths is < 0 or >= RebornPolicy.MaximumRebirths ||
            !Enum.IsDefined(chosenClass))
            return null;
        Guid owner = ParseAccount(accountId);
        await using var connection = await _source.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        GameCharacter? current;
        await using (var read = new NpgsqlCommand("""
            SELECT character_id, name, class_name, level, experience, completed_rebirths, taoist_training
            FROM characters WHERE realm_id = $1 AND account_id = $2 AND character_id = $3
            FOR NO KEY UPDATE
            """, connection, transaction))
        {
            read.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            await using var row = await read.ExecuteReaderAsync(cancellationToken);
            current = await row.ReadAsync(cancellationToken) ? ReadCharacter(row) : null;
        }
        if (current is null || current.IsTaoistTraining || current.CompletedRebirths != expectedRebirths ||
            !RebornPolicy.CanReborn(current.Class, current.Level, current.CompletedRebirths))
            return null;
        var plan = RebornPolicy.PrepareRebirth(current.Class, current.Level,
            current.CompletedRebirths, chosenClass);
        // Apply the bounded learned-skill snapshot under the same character lock.
        // Existing fixture state cannot be bypassed by restarting without the flag.
        if (!await ApplyGmtestRebornSkillsAsync(transaction, current, plan, testSkillRetention, cancellationToken))
            return null;
        const int resetLevel = 15; // Classic rebirth reference; GMTest slice only.
        await using (var history = new NpgsqlCommand("""
            INSERT INTO gmtest_rebirth_history
                (realm_id, character_id, rebirth_number, previous_class, previous_level,
                 previous_experience, chosen_class)
            VALUES ($1, $2, $3, $4, $5, $6, $7)
            """, connection, transaction))
        {
            history.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
            history.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            history.Parameters.AddWithValue(NpgsqlDbType.Integer, plan.CompletedRebirthsAfter);
            history.Parameters.AddWithValue(NpgsqlDbType.Varchar, current.Class.ToString());
            history.Parameters.AddWithValue(NpgsqlDbType.Integer, current.Level);
            history.Parameters.AddWithValue(NpgsqlDbType.Bigint, current.Experience);
            history.Parameters.AddWithValue(NpgsqlDbType.Varchar, plan.ChosenClass.ToString());
            if (await history.ExecuteNonQueryAsync(cancellationToken) != 1) return null;
        }
        await using (var update = new NpgsqlCommand("""
            UPDATE characters SET class_name = $4, level = $5, experience = 0, completed_rebirths = $6
            WHERE realm_id = $1 AND account_id = $2 AND character_id = $3
            """, connection, transaction))
        {
            update.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
            update.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
            update.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            update.Parameters.AddWithValue(NpgsqlDbType.Varchar, plan.ChosenClass.ToString());
            update.Parameters.AddWithValue(NpgsqlDbType.Integer, resetLevel);
            update.Parameters.AddWithValue(NpgsqlDbType.Integer, plan.CompletedRebirthsAfter);
            if (await update.ExecuteNonQueryAsync(cancellationToken) != 1) return null;
        }
        // Items owns its SQL and enlists in this transaction, never commits it.
        // A denied effect rolls back the character update and history as well.
        if (applyEquipment is not null && !applyEquipment(transaction, characterId)) return null;
        await transaction.CommitAsync(cancellationToken);
        return current with { Class = plan.ChosenClass, Level = resetLevel, Experience = 0,
            CompletedRebirths = plan.CompletedRebirthsAfter };
    }

    private static GameCharacter ReadCharacter(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetString(1),
            Enum.Parse<PlayableClass>(reader.GetString(2), ignoreCase: false), reader.GetInt32(3), reader.GetInt64(4), reader.GetInt32(5), reader.GetBoolean(6));

    private static Guid ParseAccount(string id) =>
        Guid.TryParseExact(id, "D", out Guid parsed) ? parsed :
            throw new ArgumentException("Invalid authenticated account.", nameof(id));

    public ValueTask DisposeAsync() => _source.DisposeAsync();
}
