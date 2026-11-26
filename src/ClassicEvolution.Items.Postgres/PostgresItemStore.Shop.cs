using ClassicEvolution.Economy;
using ClassicEvolution.Gameplay.Items;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Items.Postgres;

public sealed record TestPurchaseReceipt(Guid RequestId, Guid ItemId, long Price);
public sealed record TestSaleReceipt(Guid RequestId, Guid ItemId, long Revision, long Price);

public sealed partial class PostgresItemStore
{
    private const string ShopPurchaseSql = """
        CREATE TABLE gmtest_shop_purchases (
            request_id uuid PRIMARY KEY,
            item_id uuid NOT NULL UNIQUE REFERENCES gmtest_ground_items(item_id) ON DELETE RESTRICT,
            character_id uuid NOT NULL,
            price bigint NOT NULL CHECK(price BETWEEN 1 AND 100000),
            created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
        );
        """;

    // Keep sold items as immutable provenance, never resurrect them as ground drops.
    private const string ShopSaleSql = """
        ALTER TABLE gmtest_ground_items ADD COLUMN sold_at_utc timestamptz,
            DROP CONSTRAINT gmtest_item_location,
            ADD CONSTRAINT gmtest_item_location CHECK (
                (sold_at_utc IS NULL AND (
                    (inventory_slot IS NULL AND equipment_slot IS NULL AND warehouse_slot IS NULL AND picked_at_utc IS NULL) OR
                    (inventory_slot IS NOT NULL AND inventory_slot BETWEEN 0 AND 15 AND equipment_slot IS NULL AND warehouse_slot IS NULL AND picked_at_utc IS NOT NULL) OR
                    (inventory_slot IS NULL AND equipment_slot IS NOT NULL AND equipment_slot='TestAccessory' AND warehouse_slot IS NULL AND picked_at_utc IS NOT NULL) OR
                    (inventory_slot IS NULL AND equipment_slot IS NULL AND warehouse_slot IS NOT NULL AND warehouse_slot BETWEEN 0 AND 15 AND picked_at_utc IS NOT NULL)
                )) OR
                (sold_at_utc IS NOT NULL AND inventory_slot IS NULL AND equipment_slot IS NULL AND warehouse_slot IS NULL AND picked_at_utc IS NOT NULL));
        CREATE TABLE gmtest_shop_sales (
            request_id uuid PRIMARY KEY,
            item_id uuid NOT NULL UNIQUE REFERENCES gmtest_ground_items(item_id) ON DELETE RESTRICT,
            character_id uuid NOT NULL,
            expected_revision bigint NOT NULL CHECK(expected_revision >= 0),
            price bigint NOT NULL CHECK(price BETWEEN 1 AND 100000),
            created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
        );
        """;

    // One synthetic token only; caller supplies the trusted fixture price.
    public TestPurchaseReceipt? TryPurchaseTestToken(TestDropIntent intent, int capacity,
        long price, PostgresSilverLedger silver)
    {
        if (intent.GrantId == Guid.Empty || intent.CharacterId == Guid.Empty ||
            !GmtestMaps.SupportsGroundItems(intent.MapId) || intent.X < 0 || intent.Y < 0 ||
            intent.Template != GmtestItemTemplate.TestAccessory ||
            capacity is < 1 or > 16 || price is < 1 or > 100000) return null;
        try
        {
            using var c = _source.OpenConnection();
            using var tx = c.BeginTransaction();
            Guid owner = intent.CharacterId;
            if (!LockOwners(c, tx, owner, owner)) return null;
            using (var read = new NpgsqlCommand("""
                SELECT item_id,character_id,price FROM gmtest_shop_purchases WHERE request_id=$1
                """, c, tx) { CommandTimeout = 3 })
            {
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.GrantId);
                using var row = read.ExecuteReader();
                if (row.Read())
                    return row.GetGuid(1) == owner && row.GetInt64(2) == price
                        ? new(intent.GrantId, row.GetGuid(0), price) : null;
            }
            if (FreeSlot(c, tx, owner, capacity, false) is not int slot) return null;
            var debit = silver.ApplyDebit(tx, intent.GrantId, owner, price);
            if (debit is not { Created: true }) return null;
            var drop = ApplyDrop(tx, intent);
            if (drop is not { Created: true } created) return null;
            Guid item = created.Item.ItemId;
            using var move = new NpgsqlCommand("""
                UPDATE gmtest_ground_items SET inventory_slot=$3,picked_at_utc=CURRENT_TIMESTAMP
                WHERE item_id=$1 AND character_id=$2 AND picked_at_utc IS NULL
                """, c, tx) { CommandTimeout = 3 };
            move.Parameters.AddWithValue(NpgsqlDbType.Uuid, item);
            move.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
            move.Parameters.AddWithValue(NpgsqlDbType.Integer, slot);
            if (move.ExecuteNonQuery() != 1) return null;
            using var receipt = new NpgsqlCommand("""
                INSERT INTO gmtest_shop_purchases(request_id,item_id,character_id,price)
                VALUES($1,$2,$3,$4)
                """, c, tx) { CommandTimeout = 3 };
            receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid, intent.GrantId);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid, item);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Bigint, price);
            if (receipt.ExecuteNonQuery() != 1) return null;
            tx.Commit();
            return new(intent.GrantId, item, price);
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
        catch (OverflowException) { return null; }
    }

    public TestSaleReceipt? TrySellTestToken(Guid owner, Guid item, long expectedRevision,
        Guid request, long price, PostgresSilverLedger silver)
    {
        if (owner == Guid.Empty || item == Guid.Empty || request == Guid.Empty ||
            expectedRevision < 0 || expectedRevision == long.MaxValue || price is < 1 or > 100000) return null;
        try
        {
            using var c = _source.OpenConnection();
            using var tx = c.BeginTransaction();
            if (!LockOwners(c, tx, owner, owner)) return null;
            using (var read = new NpgsqlCommand("""
                SELECT item_id,character_id,expected_revision,price FROM gmtest_shop_sales WHERE request_id=$1
                """, c, tx) { CommandTimeout = 3 })
            {
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid, request);
                using var row = read.ExecuteReader();
                if (row.Read())
                    return row.GetGuid(0) == item && row.GetGuid(1) == owner &&
                        row.GetInt64(2) == expectedRevision && row.GetInt64(3) == price
                        ? new(request, item, expectedRevision + 1, price) : null;
            }
            // An open trade offer must be cancelled first. The shared owner lock
            // serializes sale with existing inventory, equipment and trade mutations.
            using var move = new NpgsqlCommand("""
                UPDATE gmtest_ground_items i SET inventory_slot=NULL,sold_at_utc=CURRENT_TIMESTAMP,revision=revision+1
                WHERE i.realm_id='gmtest' AND i.item_id=$1 AND i.character_id=$2 AND i.revision=$3
                  AND i.inventory_slot IS NOT NULL AND i.sold_at_utc IS NULL AND i.consumed_at_utc IS NULL AND i.template_key=0
                  AND NOT EXISTS (SELECT 1 FROM gmtest_trade_offers o WHERE o.item_id=i.item_id AND o.state='Pending')
                """, c, tx) { CommandTimeout = 3 };
            move.Parameters.AddWithValue(NpgsqlDbType.Uuid, item);
            move.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
            move.Parameters.AddWithValue(NpgsqlDbType.Bigint, expectedRevision);
            if (move.ExecuteNonQuery() != 1) return null;
            var credit = silver.ApplyCredit(tx, request, owner, price);
            if (credit is not { Created: true }) return null;
            using var receipt = new NpgsqlCommand("""
                INSERT INTO gmtest_shop_sales(request_id,item_id,character_id,expected_revision,price)
                VALUES($1,$2,$3,$4,$5)
                """, c, tx) { CommandTimeout = 3 };
            receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid, request);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid, item);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid, owner);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Bigint, expectedRevision);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Bigint, price);
            if (receipt.ExecuteNonQuery() != 1) return null;
            tx.Commit();
            return new(request, item, expectedRevision + 1, price);
        }
        catch (NpgsqlException) { return null; }
        catch (TimeoutException) { return null; }
        catch (OverflowException) { return null; }
    }

}
