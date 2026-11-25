using System.Security.Cryptography;
using System.Text;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Economy;

// GMTest signed ledger. One immutable entry per grant or purchase request.
// Balance is derived from entries; no duplicate mutable wallet.
public sealed class PostgresSilverLedger : IAsyncDisposable
{
    private readonly NpgsqlDataSource _source;
    private const string Sql = """
        CREATE TABLE gmtest_silver_credits (
            realm_id text NOT NULL CHECK (realm_id = 'gmtest'),
            grant_id uuid NOT NULL,
            character_id uuid NOT NULL,
            amount bigint NOT NULL CHECK (amount BETWEEN 1 AND 100000),
            created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (realm_id, grant_id),
            FOREIGN KEY (realm_id,character_id) REFERENCES characters(realm_id,character_id) ON DELETE RESTRICT
        );
        CREATE INDEX gmtest_silver_owner ON gmtest_silver_credits(realm_id,character_id);
        """;
    // Additive migration: preserve the exact version-7 SQL and checksum.
    private const string DebitSql = """
        ALTER TABLE gmtest_silver_credits DROP CONSTRAINT gmtest_silver_credits_amount_check,
            ADD CONSTRAINT gmtest_silver_signed_amount CHECK (amount BETWEEN -100000 AND 100000 AND amount <> 0);
        """;
    private PostgresSilverLedger(NpgsqlDataSource source) => _source = source;
    public static async Task<PostgresSilverLedger> OpenAsync(string connectionString, string realm)
    {
        if (realm != "gmtest") throw new ArgumentException("GMTest only.");
        var source = NpgsqlDataSource.Create(connectionString);
        try
        {
            await using var connection = await source.OpenConnectionAsync();
            await using var tx = await connection.BeginTransactionAsync();
            await using (var gate = new NpgsqlCommand("SELECT pg_advisory_xact_lock(4343219001)", connection, tx))
                await gate.ExecuteNonQueryAsync();
            foreach (var (version, sql) in new[] { (7, Sql), (10, DebitSql) })
            {
            string checksum = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sql)));
            await using var check = new NpgsqlCommand("SELECT checksum FROM classic_evolution_schema_migrations WHERE version=$1", connection, tx);
            check.Parameters.AddWithValue(NpgsqlDbType.Integer, version);
            if (await check.ExecuteScalarAsync() is string old)
            {
                if (old != checksum) throw new InvalidDataException("Silver migration checksum mismatch.");
            }
            else
            {
                await using var ddl = new NpgsqlCommand(sql, connection, tx);
                await ddl.ExecuteNonQueryAsync();
                await using var record = new NpgsqlCommand("""
                    INSERT INTO classic_evolution_schema_migrations(version,checksum,applied_at_utc)
                    VALUES($2,$1,CURRENT_TIMESTAMP)
                    """, connection, tx);
                record.Parameters.AddWithValue(NpgsqlDbType.Char, checksum);
                record.Parameters.AddWithValue(NpgsqlDbType.Integer, version);
                await record.ExecuteNonQueryAsync();
            }
            }
            await tx.CommitAsync();
            return new(source);
        }
        catch { await source.DisposeAsync(); throw; }
    }

    public (long Balance, bool Created)? ApplyCredit(NpgsqlTransaction tx, Guid grant, Guid character, long amount) =>
        amount is >= 1 and <= 100000 ? ApplyEntry(tx, grant, character, amount) : null;

    // No separate wallet. The caller must settle the item in the same transaction.
    public (long Balance, bool Created)? ApplyDebit(NpgsqlTransaction tx, Guid request, Guid character, long amount) =>
        amount is >= 1 and <= 100000 ? ApplyEntry(tx, request, character, -amount) : null;

    private static (long Balance, bool Created)? ApplyEntry(NpgsqlTransaction tx, Guid grant, Guid character, long signedAmount)
    {
        if (grant == Guid.Empty || character == Guid.Empty || tx.Connection is not NpgsqlConnection connection) return null;
        // Same owner lock used by the existing item/character settlement paths.
        using (var gate = new NpgsqlCommand("""
            SELECT character_id FROM characters WHERE realm_id='gmtest' AND character_id=$1 FOR NO KEY UPDATE
            """, connection, tx) { CommandTimeout = 3 })
        {
            gate.Parameters.AddWithValue(NpgsqlDbType.Uuid, character);
            if (gate.ExecuteScalar() is not Guid) return null;
        }
        using var balance = new NpgsqlCommand("""
            SELECT COALESCE(sum(amount),0)::bigint FROM gmtest_silver_credits WHERE realm_id='gmtest' AND character_id=$1
            """, connection, tx) { CommandTimeout = 3 };
        balance.Parameters.AddWithValue(NpgsqlDbType.Uuid, character);
        using var match = new NpgsqlCommand("""
            SELECT character_id,amount FROM gmtest_silver_credits WHERE realm_id='gmtest' AND grant_id=$1
            """, connection, tx) { CommandTimeout = 3 };
        match.Parameters.AddWithValue(NpgsqlDbType.Uuid, grant);
        bool existing;
        using (var row = match.ExecuteReader())
        {
            existing = row.Read();
            if (existing && (row.GetGuid(0) != character || row.GetInt64(1) != signedAmount)) return null;
        }
        if (balance.ExecuteScalar() is not long before || before < 0) return null;
        if (existing) return (before, false);
        long after = checked(before + signedAmount);
        if (after < 0) return null;
        using var insert = new NpgsqlCommand("""
            INSERT INTO gmtest_silver_credits(realm_id,grant_id,character_id,amount)
            VALUES('gmtest',$1,$2,$3) ON CONFLICT DO NOTHING
            """, connection, tx) { CommandTimeout = 3 };
        insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, grant);
        insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, character);
        insert.Parameters.AddWithValue(NpgsqlDbType.Bigint, signedAmount);
        if (insert.ExecuteNonQuery() != 1) return null;
        return (after, true);
    }

    public long? ReadBalance(Guid character)
    {
        if (character == Guid.Empty) return null;
        try
        {
            using var cmd = _source.CreateCommand("""
                SELECT COALESCE(sum(amount),0)::bigint FROM gmtest_silver_credits WHERE realm_id='gmtest' AND character_id=$1
                """);
            cmd.CommandTimeout = 3;
            cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid, character);
            return cmd.ExecuteScalar() is long amount ? amount : null;
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
    }
    public ValueTask DisposeAsync() => _source.DisposeAsync();
}
