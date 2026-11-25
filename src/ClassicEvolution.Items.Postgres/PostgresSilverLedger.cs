using System.Security.Cryptography;
using System.Text;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Economy;

// GMTest credit-only ledger. One immutable source entry per kill grant.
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
            string checksum = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Sql)));
            await using var check = new NpgsqlCommand("SELECT checksum FROM classic_evolution_schema_migrations WHERE version=7", connection, tx);
            if (await check.ExecuteScalarAsync() is string old)
            {
                if (old != checksum) throw new InvalidDataException("Silver migration checksum mismatch.");
            }
            else
            {
                await using var ddl = new NpgsqlCommand(Sql, connection, tx);
                await ddl.ExecuteNonQueryAsync();
                await using var record = new NpgsqlCommand("""
                    INSERT INTO classic_evolution_schema_migrations(version,checksum,applied_at_utc)
                    VALUES(7,$1,CURRENT_TIMESTAMP)
                    """, connection, tx);
                record.Parameters.AddWithValue(NpgsqlDbType.Char, checksum);
                await record.ExecuteNonQueryAsync();
            }
            await tx.CommitAsync();
            return new(source);
        }
        catch { await source.DisposeAsync(); throw; }
    }

    public (long Balance, bool Created)? ApplyCredit(NpgsqlTransaction tx, Guid grant, Guid character, long amount)
    {
        if (grant == Guid.Empty || character == Guid.Empty || amount is < 1 or > 100000 ||
            tx.Connection is not NpgsqlConnection connection) return null;
        using var insert = new NpgsqlCommand("""
            INSERT INTO gmtest_silver_credits(realm_id,grant_id,character_id,amount)
            VALUES('gmtest',$1,$2,$3) ON CONFLICT DO NOTHING
            """, connection, tx) { CommandTimeout = 3 };
        insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, grant);
        insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, character);
        insert.Parameters.AddWithValue(NpgsqlDbType.Bigint, amount);
        bool created = insert.ExecuteNonQuery() == 1;
        using var match = new NpgsqlCommand("""
            SELECT EXISTS(SELECT 1 FROM gmtest_silver_credits WHERE realm_id='gmtest'
                AND grant_id=$1 AND character_id=$2 AND amount=$3)
            """, connection, tx) { CommandTimeout = 3 };
        match.Parameters.AddWithValue(NpgsqlDbType.Uuid, grant);
        match.Parameters.AddWithValue(NpgsqlDbType.Uuid, character);
        match.Parameters.AddWithValue(NpgsqlDbType.Bigint, amount);
        if (match.ExecuteScalar() is not true) return null;
        using var balance = new NpgsqlCommand("""
            SELECT COALESCE(sum(amount),0)::bigint FROM gmtest_silver_credits WHERE realm_id='gmtest' AND character_id=$1
            """, connection, tx) { CommandTimeout = 3 };
        balance.Parameters.AddWithValue(NpgsqlDbType.Uuid, character);
        return balance.ExecuteScalar() is long value ? (value, created) : null;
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
