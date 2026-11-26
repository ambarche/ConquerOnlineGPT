using System.Security.Cryptography;
using System.Text;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Gameplay.Items;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Items.Postgres;

// The single item materialization owner; no writes from World or protocol.
public sealed partial class PostgresItemStore : IAsyncDisposable
{
    private readonly NpgsqlDataSource _source;
    private readonly UpgradeStageLimits _upgradeStage;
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
    private const string PickupSql = """
        ALTER TABLE gmtest_ground_items ADD COLUMN inventory_slot integer,
            ADD COLUMN picked_at_utc timestamptz,
            ADD CONSTRAINT gmtest_item_location CHECK (
                (inventory_slot IS NULL AND picked_at_utc IS NULL) OR
                (inventory_slot IS NOT NULL AND inventory_slot BETWEEN 0 AND 15 AND picked_at_utc IS NOT NULL));
        CREATE UNIQUE INDEX gmtest_inventory_unique_slot ON gmtest_ground_items
            (realm_id, character_id, inventory_slot) WHERE inventory_slot IS NOT NULL;
        """;
    private const string EquipmentSql = """
        ALTER TABLE gmtest_ground_items ADD COLUMN equipment_slot text,
            ADD COLUMN revision bigint NOT NULL DEFAULT 0 CHECK (revision >= 0),
            DROP CONSTRAINT gmtest_item_location,
            ADD CONSTRAINT gmtest_item_location CHECK (
                (inventory_slot IS NULL AND equipment_slot IS NULL AND picked_at_utc IS NULL) OR
                (inventory_slot IS NOT NULL AND inventory_slot BETWEEN 0 AND 15 AND
                    equipment_slot IS NULL AND picked_at_utc IS NOT NULL) OR
                (inventory_slot IS NULL AND equipment_slot IS NOT NULL AND
                    equipment_slot = 'TestAccessory' AND picked_at_utc IS NOT NULL));
        CREATE UNIQUE INDEX gmtest_equipment_unique_slot ON gmtest_ground_items
            (realm_id, character_id, equipment_slot) WHERE equipment_slot IS NOT NULL;
        CREATE TABLE gmtest_equipment_moves (
            item_id uuid NOT NULL REFERENCES gmtest_ground_items(item_id) ON DELETE RESTRICT,
            expected_revision bigint NOT NULL CHECK (expected_revision >= 0),
            equipped boolean NOT NULL,
            inventory_slot integer,
            occurred_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (item_id, expected_revision),
            CHECK ((equipped AND inventory_slot IS NULL) OR
                (NOT equipped AND inventory_slot IS NOT NULL AND inventory_slot BETWEEN 0 AND 15))
        );
        """;
    private const string TrainingGroundSql = """
        ALTER TABLE gmtest_ground_items DROP CONSTRAINT gmtest_ground_items_map_id_check,
            ADD CONSTRAINT gmtest_ground_items_map_id_check CHECK (map_id IN (1002, 32001));
        """;
    private PostgresItemStore(NpgsqlDataSource source, UpgradeStageLimits upgradeStage)
    {
        _source = source;
        _upgradeStage = upgradeStage;
    }

    public static async Task<PostgresItemStore> OpenAsync(string connectionString, string realm,
        UpgradeStageLimits? upgradeStage = null)
    {
        if (realm != "gmtest") throw new ArgumentException("GMTest only.");
        var source = NpgsqlDataSource.Create(connectionString);
        try
        {
            await using var connection = await source.OpenConnectionAsync();
            await using var tx = await connection.BeginTransactionAsync();
            await using (var gate = new NpgsqlCommand("SELECT pg_advisory_xact_lock(4343219001)", connection, tx))
                await gate.ExecuteNonQueryAsync();
            foreach (var (version, sql) in new[] { (4, Sql), (5, PickupSql), (6, EquipmentSql), (8, StorageTradeSql), (11, ShopPurchaseSql), (12, ShopSaleSql), (16, TrainingGroundSql), (18, CompositionSql), (19, CompositionCatalogueSql), (20, ScrollConversionSql), (21, CompositionProgressSql), (22, EventPlusStoneSql), (23, DiscreteMinusSql) })
            {
            string checksum = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sql)));
            await using var check = new NpgsqlCommand(
                "SELECT checksum FROM classic_evolution_schema_migrations WHERE version = $1", connection, tx);
            check.Parameters.AddWithValue(NpgsqlDbType.Integer, version);
            var recorded = await check.ExecuteScalarAsync();
            if (recorded is string value)
            {
                if (value != checksum) throw new InvalidDataException("Item migration checksum mismatch.");
            }
            else
            {
                await using var create = new NpgsqlCommand(sql, connection, tx);
                await create.ExecuteNonQueryAsync();
                await using var migration = new NpgsqlCommand("""
                    INSERT INTO classic_evolution_schema_migrations (version, checksum, applied_at_utc)
                    VALUES ($2, $1, CURRENT_TIMESTAMP)
                    """, connection, tx);
                migration.Parameters.AddWithValue(NpgsqlDbType.Char, checksum);
                migration.Parameters.AddWithValue(NpgsqlDbType.Integer, version);
                await migration.ExecuteNonQueryAsync();
            }
            }
            await tx.CommitAsync();
            return new(source, upgradeStage ?? UpgradeStageLimits.CurrentEnvelope);
        }
        catch { await source.DisposeAsync(); throw; }
    }

    public TestGroundItem? TryCreateDrop(TestDropIntent intent)
    {
        try
        {
            using var connection = _source.OpenConnection();
            using var tx = connection.BeginTransaction();
            var result = ApplyDrop(tx, intent);
            if (result is not { } value) return null;
            tx.Commit();
            return value.Item;
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
    }

    // One unit of work: Characters owns progress SQL, Items owns item SQL.
    // If only one receipt already exists, fail closed and roll back the new half.
    public TestCombinedReward? TrySettleCombined(TestDropIntent intent,
        Func<NpgsqlTransaction, (int Level, long Experience, bool Created)?> applyProgress,
        Func<NpgsqlTransaction, (long Balance, bool Created)?>? applySilver = null)
    {
        if (!GmtestItemCatalogue.AllowsOrdinaryDrop(intent.Template)) return null;
        try
        {
            using var connection = _source.OpenConnection();
            using var tx = connection.BeginTransaction();
            var progress = applyProgress(tx);
            if (progress is not { } p) return null;
            var drop = ApplyDrop(tx, intent);
            if (drop is not { } d || p.Created != d.Created) return null;
            long? silver = null;
            if (applySilver is not null)
            {
                var credit = applySilver(tx);
                if (credit is not { } c || c.Created != p.Created) return null;
                silver = c.Balance;
            }
            tx.Commit();
            return new TestCombinedReward(p.Level, p.Experience, d.Item, silver);
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
        catch (OverflowException) { return null; }
    }

    private static (TestGroundItem Item, bool Created)? ApplyDrop(NpgsqlTransaction tx, TestDropIntent intent)
    {
        if (intent.GrantId == Guid.Empty || intent.CharacterId == Guid.Empty ||
            !GmtestMaps.SupportsGroundItems(intent.MapId) || intent.X < 0 || intent.Y < 0 ||
            !GmtestItemCatalogue.AllowsOrdinaryDrop(intent.Template) ||
            tx.Connection is not NpgsqlConnection connection) return null;
        using var insert = new NpgsqlCommand("""
            INSERT INTO gmtest_ground_items (realm_id,item_id,grant_id,character_id,origin_character_id,map_id,x,y,template_key)
            VALUES ('gmtest',$1,$2,$3,$3,$4,$5,$6,$7) ON CONFLICT (realm_id,grant_id) DO NOTHING
            """, connection, tx) { CommandTimeout = 3 };
        insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, Guid.CreateVersion7());
        insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.GrantId);
        insert.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.CharacterId);
        insert.Parameters.AddWithValue(NpgsqlDbType.Integer, (int)intent.MapId);
        insert.Parameters.AddWithValue(NpgsqlDbType.Integer, intent.X);
        insert.Parameters.AddWithValue(NpgsqlDbType.Integer, intent.Y);
        insert.Parameters.AddWithValue(NpgsqlDbType.Integer, (int)intent.Template);
        bool created = insert.ExecuteNonQuery() == 1;
        using var read = new NpgsqlCommand("""
            SELECT item_id FROM gmtest_ground_items WHERE realm_id='gmtest'
              AND grant_id=$1 AND origin_character_id=$2 AND map_id=$3 AND x=$4 AND y=$5 AND template_key=$6
            """, connection, tx) { CommandTimeout = 3 };
        read.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.GrantId);
        read.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.CharacterId);
        read.Parameters.AddWithValue(NpgsqlDbType.Integer, (int)intent.MapId);
        read.Parameters.AddWithValue(NpgsqlDbType.Integer, intent.X);
        read.Parameters.AddWithValue(NpgsqlDbType.Integer, intent.Y);
        read.Parameters.AddWithValue(NpgsqlDbType.Integer, (int)intent.Template);
        if (read.ExecuteScalar() is not Guid itemId) return null;
        return (new TestGroundItem(itemId, intent), created);
    }

    public TestGroundItem[]? ReadGround(uint mapId, int x, int y, int size)
    {
        if (!GmtestMaps.SupportsGroundItems(mapId) || size is < 1 or > 21) return null;
        try
        {
            using var command = _source.CreateCommand("""
                SELECT item_id,grant_id,character_id,map_id,x,y,template_key FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND picked_at_utc IS NULL AND map_id=$1 AND x >= $2 AND x < $2+$4 AND y >= $3 AND y < $3+$4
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
                reader.GetGuid(2), (uint)reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), (GmtestItemTemplate)reader.GetInt32(6))));
            return rows.ToArray();
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
    }

    // The original row is the item, creation receipt and ground provenance.
    // A non-null slot changes its sole logical location to Inventory. Pickup is
    // a one-way operation in this fixture; the item ID is its idempotency key.
    public TestInventoryItem? TryPickup(Guid characterId, Guid itemId, uint mapId,
        int capacity, Func<int, int, bool> canReach)
    {
        if (characterId == Guid.Empty || itemId == Guid.Empty || !GmtestMaps.SupportsGroundItems(mapId) ||
            capacity is < 1 or > 16) return null;
        try
        {
            using var connection = _source.OpenConnection();
            using var tx = connection.BeginTransaction();
            // Serialize slot allocation per character, including concurrent distinct items.
            using (var gate = new NpgsqlCommand("""
                SELECT character_id FROM characters WHERE realm_id='gmtest' AND character_id=$1
                FOR NO KEY UPDATE
                """, connection, tx) { CommandTimeout = 3 })
            {
                gate.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
                if (gate.ExecuteScalar() is not Guid) return null;
            }
            int x, y;
            int? previousSlot;
            bool equipped;
            long revision;
            GmtestItemTemplate template;
            int plus, minus, progress, threshold;
            using (var read = new NpgsqlCommand("""
                SELECT x,y,inventory_slot,equipment_slot,revision,warehouse_slot,template_key,
                    plus,damage_reduction_magnitude,composition_progress,composition_threshold FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND map_id=$3 AND sold_at_utc IS NULL AND consumed_at_utc IS NULL
                FOR UPDATE
                """, connection, tx) { CommandTimeout = 3 })
            {
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid, itemId);
                read.Parameters.AddWithValue(NpgsqlDbType.Integer, (int)mapId);
                using var row = read.ExecuteReader();
                if (!row.Read()) return null;
                x = row.GetInt32(0); y = row.GetInt32(1);
                previousSlot = row.IsDBNull(2) ? null : row.GetInt32(2);
                equipped = !row.IsDBNull(3) || !row.IsDBNull(5);
                revision = row.GetInt64(4);
                template = (GmtestItemTemplate)row.GetInt32(6);
                plus = row.GetInt32(7); minus = row.GetInt32(8);
                progress = row.GetInt32(9); threshold = row.GetInt32(10);
            }
            if (equipped) return null;
            if (previousSlot is int prior) { tx.Commit(); return new(itemId, prior, revision, template, plus, minus, progress, threshold); }
            if (!canReach(x, y)) return null;
            int slot;
            using (var free = new NpgsqlCommand("""
                SELECT s FROM generate_series(0,$2-1) AS s
                WHERE NOT EXISTS (SELECT 1 FROM gmtest_ground_items i
                    WHERE i.realm_id='gmtest' AND i.character_id=$1 AND i.inventory_slot=s)
                ORDER BY s LIMIT 1
                """, connection, tx) { CommandTimeout = 3 })
            {
                free.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
                free.Parameters.AddWithValue(NpgsqlDbType.Integer, capacity);
                if (free.ExecuteScalar() is not int available) return null;
                slot = available;
            }
            using var update = new NpgsqlCommand("""
                UPDATE gmtest_ground_items SET inventory_slot=$3,picked_at_utc=CURRENT_TIMESTAMP
                WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND picked_at_utc IS NULL
                """, connection, tx) { CommandTimeout = 3 };
            update.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            update.Parameters.AddWithValue(NpgsqlDbType.Uuid, itemId);
            update.Parameters.AddWithValue(NpgsqlDbType.Integer, slot);
            if (update.ExecuteNonQuery() != 1) return null;
            tx.Commit();
            return new(itemId, slot, revision, template, plus, minus, progress, threshold);
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
    }

    public TestInventoryItem[]? ReadInventory(Guid characterId)
    {
        if (characterId == Guid.Empty) return null;
        try
        {
            using var command = _source.CreateCommand("""
                SELECT item_id,inventory_slot,revision,template_key,
                    plus,damage_reduction_magnitude,composition_progress,composition_threshold FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND character_id=$1 AND inventory_slot IS NOT NULL
                ORDER BY inventory_slot
                """);
            command.CommandTimeout = 3;
            command.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            using var reader = command.ExecuteReader();
            var result = new List<TestInventoryItem>();
            while (reader.Read()) result.Add(new(reader.GetGuid(0), reader.GetInt32(1), reader.GetInt64(2),
                (GmtestItemTemplate)reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6), reader.GetInt32(7)));
            return result.ToArray();
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
    }

    // Synthetic slot only; no swaps or combat stats. Revision fences stale moves.
    public TestEquipmentMove? TryMoveEquipment(Guid characterId, Guid itemId, long expectedRevision,
        bool equip, int capacity)
    {
        if (characterId == Guid.Empty || itemId == Guid.Empty || expectedRevision < 0 ||
            expectedRevision == long.MaxValue || capacity is < 1 or > 16) return null;
        try
        {
            using var connection = _source.OpenConnection();
            using var tx = connection.BeginTransaction();
            using (var gate = new NpgsqlCommand("""
                SELECT character_id FROM characters WHERE realm_id='gmtest' AND character_id=$1 FOR NO KEY UPDATE
                """, connection, tx) { CommandTimeout = 3 })
            {
                gate.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
                if (gate.ExecuteScalar() is not Guid) return null;
            }
            var result=ApplyEquipmentMove(tx,characterId,itemId,expectedRevision,equip,capacity);
            if(result is null) return null;
            tx.Commit();
            return result;
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
    }

    // Enlisted item-owner effect. The caller owns commit/rollback. This only
    // relocates the synthetic TestAccessory; no historical gear downgrade policy.
    public bool ApplyGmtestRebornEquipment(NpgsqlTransaction tx, Guid characterId, int capacity)
    {
        if(characterId==Guid.Empty || capacity is <1 or >16 ||
            tx.Connection is not NpgsqlConnection connection ||
            !LockOwners(connection,tx,characterId,characterId)) return false;
        Guid itemId;
        long revision;
        using(var read=new NpgsqlCommand("""
            SELECT item_id,revision FROM gmtest_ground_items
            WHERE realm_id='gmtest' AND character_id=$1 AND equipment_slot='TestAccessory' AND sold_at_utc IS NULL AND consumed_at_utc IS NULL
            FOR UPDATE
            """,connection,tx){CommandTimeout=3})
        {
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid,characterId);
            using var row=read.ExecuteReader();
            if(!row.Read()) return true;
            itemId=row.GetGuid(0); revision=row.GetInt64(1);
        }
        return revision<long.MaxValue && ApplyEquipmentMove(tx,characterId,itemId,revision,false,capacity) is not null;
    }

    private static TestEquipmentMove? ApplyEquipmentMove(NpgsqlTransaction tx, Guid characterId,
        Guid itemId,long expectedRevision,bool equip,int capacity)
    {
        if(tx.Connection is not NpgsqlConnection connection) return null;
        long revision;
        bool currentlyEquipped;
        int plus, minus, progress, threshold;
        using (var read = new NpgsqlCommand("""
            SELECT revision,equipment_slot,plus,damage_reduction_magnitude,composition_progress,composition_threshold FROM gmtest_ground_items
            WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND picked_at_utc IS NOT NULL AND warehouse_slot IS NULL AND sold_at_utc IS NULL AND consumed_at_utc IS NULL AND template_key=0
            FOR UPDATE
            """, connection, tx) { CommandTimeout = 3 })
        {
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid, itemId);
            using var row = read.ExecuteReader();
            if (!row.Read()) return null;
            revision = row.GetInt64(0);
            currentlyEquipped = !row.IsDBNull(1);
            plus=row.GetInt32(2); minus=row.GetInt32(3); progress=row.GetInt32(4); threshold=row.GetInt32(5);
        }
        if (revision != expectedRevision)
        {
            if (revision != expectedRevision + 1) return null;
            using var replay = new NpgsqlCommand("""
                SELECT equipped,inventory_slot FROM gmtest_equipment_moves
                WHERE item_id=$1 AND expected_revision=$2
                """, connection, tx) { CommandTimeout = 3 };
            replay.Parameters.AddWithValue(NpgsqlDbType.Uuid, itemId);
            replay.Parameters.AddWithValue(NpgsqlDbType.Bigint, expectedRevision);
            using var row = replay.ExecuteReader();
            if (!row.Read() || row.GetBoolean(0) != equip) return null;
            return new(itemId, revision, equip, row.IsDBNull(1) ? null : row.GetInt32(1), plus, minus, progress, threshold);
        }
        if (currentlyEquipped == equip) return null;
        int? slot = null;
        if (equip)
        {
            using var occupied = new NpgsqlCommand("""
                SELECT EXISTS (SELECT 1 FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND character_id=$1 AND equipment_slot='TestAccessory')
                """, connection, tx) { CommandTimeout = 3 };
            occupied.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            if (occupied.ExecuteScalar() is not false) return null;
        }
        else
        {
            using var free = new NpgsqlCommand("""
                SELECT s FROM generate_series(0,$2-1) AS s
                WHERE NOT EXISTS (SELECT 1 FROM gmtest_ground_items i
                    WHERE i.realm_id='gmtest' AND i.character_id=$1 AND i.inventory_slot=s)
                ORDER BY s LIMIT 1
                """, connection, tx) { CommandTimeout = 3 };
            free.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            free.Parameters.AddWithValue(NpgsqlDbType.Integer, capacity);
            if (free.ExecuteScalar() is not int available) return null;
            slot = available;
        }
        using var update = new NpgsqlCommand("""
            UPDATE gmtest_ground_items SET inventory_slot=$3,equipment_slot=$4,revision=revision+1
            WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND revision=$5
            """, connection, tx) { CommandTimeout = 3 };
        update.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
        update.Parameters.AddWithValue(NpgsqlDbType.Uuid, itemId);
        update.Parameters.AddWithValue(NpgsqlDbType.Integer, (object?)slot ?? DBNull.Value);
        update.Parameters.AddWithValue(NpgsqlDbType.Text, equip ? "TestAccessory" : (object)DBNull.Value);
        update.Parameters.AddWithValue(NpgsqlDbType.Bigint, expectedRevision);
        if (update.ExecuteNonQuery() != 1) return null;
        using var receipt = new NpgsqlCommand("""
            INSERT INTO gmtest_equipment_moves(item_id,expected_revision,equipped,inventory_slot)
            VALUES ($1,$2,$3,$4)
            """, connection, tx) { CommandTimeout = 3 };
        receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid, itemId);
        receipt.Parameters.AddWithValue(NpgsqlDbType.Bigint, expectedRevision);
        receipt.Parameters.AddWithValue(NpgsqlDbType.Boolean, equip);
        receipt.Parameters.AddWithValue(NpgsqlDbType.Integer, (object?)slot ?? DBNull.Value);
        receipt.ExecuteNonQuery();
        return new(itemId, revision + 1, equip, slot, plus, minus, progress, threshold);
    }

    public TestEquipmentMove[]? ReadEquipment(Guid characterId)
    {
        if (characterId == Guid.Empty) return null;
        try
        {
            using var command = _source.CreateCommand("""
                SELECT item_id,revision,plus,damage_reduction_magnitude,composition_progress,composition_threshold FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND character_id=$1 AND equipment_slot='TestAccessory'
                """);
            command.CommandTimeout = 3;
            command.Parameters.AddWithValue(NpgsqlDbType.Uuid, characterId);
            using var reader = command.ExecuteReader();
            var items = new List<TestEquipmentMove>();
            while (reader.Read()) items.Add(new(reader.GetGuid(0), reader.GetInt64(1), true, null,
                reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5)));
            return items.ToArray();
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
    }

    public ValueTask DisposeAsync() => _source.DisposeAsync();
}
