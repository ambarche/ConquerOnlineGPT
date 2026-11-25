using System.Security.Cryptography;
using System.Text;
using ClassicEvolution.Gameplay.Items;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Items.Postgres;

// The single item materialization owner; no writes from World or protocol.
public sealed class PostgresItemStore : IAsyncDisposable
{
    private readonly NpgsqlDataSource _source;
    private const string Sql = """
        CREATE TABLE gmtest_ground_items (
            realm_id text NOT NULL CHECK (realm_id = 'gmtest'),
            item_id uuid PRIMARY KEY,
            grant_id uuid NOT NULL,
            character_id uuid NOT NULL,
            map_id integer NOT NULL CHECK (map_id = 1002),
            x integer NOT NULL CHECK (x >= 0),
            y integer NOT NULL CHECK (y >= 0),
            created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            UNIQUE (realm_id, grant_id),
            FOREIGN KEY (realm_id, character_id)
                REFERENCES characters(realm_id, character_id) ON DELETE RESTRICT
        );
        """;
    private PostgresItemStore(NpgsqlDataSource source) => _source = source;

    public static async Task<PostgresItemStore> OpenAsync(string connectionString, string realm)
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
            await using var check = new NpgsqlCommand(
                "SELECT checksum FROM classic_evolution_schema_migrations WHERE version = 4", connection, tx);
            var recorded = await check.ExecuteScalarAsync();
            if (recorded is string value)
            {
                if (value != checksum) throw new InvalidDataException("Item migration checksum mismatch.");
            }
            else
            {
                await using var create = new NpgsqlCommand(Sql, connection, tx);
                await create.ExecuteNonQueryAsync();
                await using var migration = new NpgsqlCommand("""
                    INSERT INTO classic_evolution_schema_migrations (version, checksum, applied_at_utc)
                    VALUES (4, $1, CURRENT_TIMESTAMP)
                    """, connection, tx);
                migration.Parameters.AddWithValue(NpgsqlDbType.Char, checksum);
                await migration.ExecuteNonQueryAsync();
            }
            await tx.CommitAsync();
            return new(source);
        }
        catch { await source.DisposeAsync(); throw; }
    }

    public TestGroundItem? TryCreateDrop(TestDropIntent intent)
    {
        if (intent.GrantId == Guid.Empty || intent.CharacterId == Guid.Empty ||
            intent.MapId != 1002 || intent.X < 0 || intent.Y < 0) return null;
        try
        {
            using var connection = _source.OpenConnection();
            using var tx = connection.BeginTransaction();
            using var insert = new NpgsqlCommand("""
                INSERT INTO gmtest_ground_items (realm_id,item_id,grant_id,character_id,map_id,x,y)
                VALUES ('gmtest',$1,$2,$3,$4,$5,$6) ON CONFLICT (realm_id,grant_id) DO NOTHING
                """, connection, tx) { CommandTimeout = 3 };
            insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, Guid.CreateVersion7());
            insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.GrantId);
            insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.CharacterId);
            insert.Parameters.AddWithValue(NpgsqlDbType.Integer, (int)intent.MapId);
            insert.Parameters.AddWithValue(NpgsqlDbType.Integer, intent.X);
            insert.Parameters.AddWithValue(NpgsqlDbType.Integer, intent.Y);
            insert.ExecuteNonQuery();
            using var read = new NpgsqlCommand("""
                SELECT item_id FROM gmtest_ground_items WHERE realm_id='gmtest'
                  AND grant_id=$1 AND character_id=$2 AND map_id=$3 AND x=$4 AND y=$5
                """, connection, tx) { CommandTimeout = 3 };
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.GrantId);
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.CharacterId);
            read.Parameters.AddWithValue(NpgsqlDbType.Integer, (int)intent.MapId);
            read.Parameters.AddWithValue(NpgsqlDbType.Integer, intent.X);
            read.Parameters.AddWithValue(NpgsqlDbType.Integer, intent.Y);
            if (read.ExecuteScalar() is not Guid itemId) return null;
            tx.Commit();
            return new(itemId, intent);
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
    }

    public TestGroundItem[]? ReadGround(uint mapId, int x, int y, int size)
    {
        if (mapId != 1002 || size is < 1 or > 21) return null;
        try
        {
            using var command = _source.CreateCommand("""
                SELECT item_id,grant_id,character_id,map_id,x,y FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND map_id=$1 AND x >= $2 AND x < $2+$4 AND y >= $3 AND y < $3+$4
                ORDER BY item_id DESC LIMIT 16
                """);
            command.CommandTimeout = 3;
            command.Parameters.AddWithValue(NpgsqlDbType.Integer, (int)mapId);
            command.Parameters.AddWithValue(NpgsqlDbType.Integer, x);
            command.Parameters.AddWithValue(NpgsqlDbType.Integer, y);
            command.Parameters.AddWithValue(NpgsqlDbType.Integer, size);
            using var reader = command.ExecuteReader();
            var rows = new List<TestGroundItem>();
            while (reader.Read()) rows.Add(new(reader.GetGuid(0), new(reader.GetGuid(1),
                reader.GetGuid(2), (uint)reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5))));
            return rows.ToArray();
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
    }

    public ValueTask DisposeAsync() => _source.DisposeAsync();
}
