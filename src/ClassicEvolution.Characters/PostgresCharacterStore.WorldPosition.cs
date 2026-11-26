using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Characters;

public sealed record CharacterWorldPosition(uint MapId, int X, int Y);

public sealed partial class PostgresCharacterStore
{
    private const string WorldPositionSql = """
        CREATE TABLE gmtest_character_positions (
            realm_id text NOT NULL CHECK (realm_id = 'gmtest'),
            character_id uuid NOT NULL,
            map_id bigint NOT NULL CHECK (map_id BETWEEN 1 AND 4294967295),
            tile_x integer NOT NULL CHECK (tile_x BETWEEN 0 AND 65535),
            tile_y integer NOT NULL CHECK (tile_y BETWEEN 0 AND 65535),
            PRIMARY KEY (realm_id, character_id),
            FOREIGN KEY (realm_id, character_id)
                REFERENCES characters(realm_id, character_id) ON DELETE RESTRICT
        );
        """;

    public CharacterWorldPosition? ReadGmtestPosition(Guid characterId)
    {
        if (_realm != "gmtest" || characterId == Guid.Empty)
            throw new ArgumentException("GMTest character required.");
        using var command = _source.CreateCommand("""
            SELECT map_id, tile_x, tile_y
            FROM gmtest_character_positions
            WHERE realm_id = $1 AND character_id = $2
            """);
        command.CommandTimeout = 3;
        command.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new((uint)reader.GetInt64(0), reader.GetInt32(1), reader.GetInt32(2)) : null;
    }

    public void SaveGmtestPosition(Guid characterId, CharacterWorldPosition position)
    {
        if (_realm != "gmtest" || characterId == Guid.Empty || position.MapId == 0 ||
            position.X is < 0 or > ushort.MaxValue || position.Y is < 0 or > ushort.MaxValue)
            throw new ArgumentException("Invalid GMTest position.");
        using var command = _source.CreateCommand("""
            INSERT INTO gmtest_character_positions (realm_id, character_id, map_id, tile_x, tile_y)
            VALUES ($1, $2, $3, $4, $5)
            ON CONFLICT (realm_id, character_id) DO UPDATE
            SET map_id = EXCLUDED.map_id, tile_x = EXCLUDED.tile_x, tile_y = EXCLUDED.tile_y
            """);
        command.CommandTimeout = 3;
        command.Parameters.AddWithValue(NpgsqlDbType.Text, _realm);
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
        command.Parameters.AddWithValue(NpgsqlDbType.Bigint, (long)position.MapId);
        command.Parameters.AddWithValue(NpgsqlDbType.Integer, position.X);
        command.Parameters.AddWithValue(NpgsqlDbType.Integer, position.Y);
        command.ExecuteNonQuery();
    }
}
