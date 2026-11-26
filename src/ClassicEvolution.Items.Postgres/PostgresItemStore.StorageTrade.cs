using ClassicEvolution.Gameplay.Items;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Items.Postgres;

public sealed partial class PostgresItemStore
{
    private const string StorageTradeSql = """
        ALTER TABLE gmtest_ground_items ADD COLUMN origin_character_id uuid,
            ADD COLUMN warehouse_slot integer;
        UPDATE gmtest_ground_items SET origin_character_id=character_id;
        ALTER TABLE gmtest_ground_items ALTER COLUMN origin_character_id SET NOT NULL,
            ADD FOREIGN KEY (realm_id,origin_character_id) REFERENCES characters(realm_id,character_id) ON DELETE RESTRICT,
            DROP CONSTRAINT gmtest_item_location,
            ADD CONSTRAINT gmtest_item_location CHECK (
                (inventory_slot IS NULL AND equipment_slot IS NULL AND warehouse_slot IS NULL AND picked_at_utc IS NULL) OR
                (inventory_slot IS NOT NULL AND inventory_slot BETWEEN 0 AND 15 AND equipment_slot IS NULL AND warehouse_slot IS NULL AND picked_at_utc IS NOT NULL) OR
                (inventory_slot IS NULL AND equipment_slot IS NOT NULL AND equipment_slot='TestAccessory' AND warehouse_slot IS NULL AND picked_at_utc IS NOT NULL) OR
                (inventory_slot IS NULL AND equipment_slot IS NULL AND warehouse_slot IS NOT NULL AND warehouse_slot BETWEEN 0 AND 15 AND picked_at_utc IS NOT NULL));
        CREATE UNIQUE INDEX gmtest_warehouse_unique_slot ON gmtest_ground_items(realm_id,character_id,warehouse_slot) WHERE warehouse_slot IS NOT NULL;
        CREATE TABLE gmtest_warehouse_moves (
            item_id uuid NOT NULL REFERENCES gmtest_ground_items(item_id) ON DELETE RESTRICT,
            expected_revision bigint NOT NULL CHECK(expected_revision >= 0),
            character_id uuid NOT NULL,
            deposited boolean NOT NULL,
            slot integer NOT NULL CHECK(slot BETWEEN 0 AND 15),
            occurred_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY(item_id,expected_revision)
        );
        CREATE TABLE gmtest_trade_offers (
            offer_id uuid PRIMARY KEY,
            item_id uuid NOT NULL REFERENCES gmtest_ground_items(item_id) ON DELETE RESTRICT,
            expected_revision bigint NOT NULL CHECK(expected_revision >= 0),
            sender_id uuid NOT NULL,
            recipient_id uuid NOT NULL CHECK(recipient_id <> sender_id),
            state text NOT NULL CHECK(state IN ('Pending','Accepted','Cancelled')),
            result_slot integer CHECK(result_slot BETWEEN 0 AND 15),
            created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            settled_at_utc timestamptz,
            CHECK ((state='Pending' AND result_slot IS NULL AND settled_at_utc IS NULL) OR
                   (state='Accepted' AND result_slot IS NOT NULL AND settled_at_utc IS NOT NULL) OR
                   (state='Cancelled' AND result_slot IS NULL AND settled_at_utc IS NOT NULL))
        );
        CREATE UNIQUE INDEX gmtest_trade_one_pending ON gmtest_trade_offers(item_id) WHERE state='Pending';
        """;

    private static bool LockOwners(NpgsqlConnection c, NpgsqlTransaction tx, Guid a, Guid b)
    {
        using var cmd = new NpgsqlCommand("""
            SELECT character_id FROM characters WHERE realm_id='gmtest' AND character_id IN ($1,$2)
            ORDER BY character_id FOR NO KEY UPDATE
            """, c, tx) { CommandTimeout = 3 };
        cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,a);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,b);
        using var row = cmd.ExecuteReader();
        int count=0; while(row.Read()) count++;
        return count == (a==b ? 1 : 2);
    }
    private static int? FreeSlot(NpgsqlConnection c,NpgsqlTransaction tx,Guid owner,int capacity,bool warehouse)
    {
        string column = warehouse ? "warehouse_slot" : "inventory_slot";
        using var cmd = new NpgsqlCommand($"""
            SELECT s FROM generate_series(0,$2-1) AS s
            WHERE NOT EXISTS (SELECT 1 FROM gmtest_ground_items WHERE realm_id='gmtest' AND character_id=$1 AND {column}=s)
            ORDER BY s LIMIT 1
            """,c,tx) { CommandTimeout=3 };
        cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Integer,capacity);
        return cmd.ExecuteScalar() is int slot ? slot : null;
    }

    public TestWarehouseItem? TryMoveWarehouse(Guid owner,Guid item,long expected,bool deposit,int inventoryCapacity,int warehouseCapacity)
    {
        if(owner==Guid.Empty || item==Guid.Empty || expected<0 || expected==long.MaxValue ||
            inventoryCapacity is <1 or >16 || warehouseCapacity is <1 or >16) return null;
        try
        {
            using var c=_source.OpenConnection();
            using var tx=c.BeginTransaction();
            if(!LockOwners(c,tx,owner,owner)) return null;
            long revision; bool inInventory,inWarehouse;
            int plus,minus,progress,threshold;
            GmtestItemTemplate template;
            using(var read=new NpgsqlCommand("""
                SELECT revision,inventory_slot,warehouse_slot,plus,damage_reduction_magnitude,composition_progress,composition_threshold,template_key FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND sold_at_utc IS NULL AND consumed_at_utc IS NULL FOR UPDATE
                """,c,tx){CommandTimeout=3})
            {
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
                using var row=read.ExecuteReader();
                if(!row.Read()) return null;
                revision=row.GetInt64(0);inInventory=!row.IsDBNull(1);inWarehouse=!row.IsDBNull(2);
                plus=row.GetInt32(3);minus=row.GetInt32(4);progress=row.GetInt32(5);threshold=row.GetInt32(6);
                template=(GmtestItemTemplate)row.GetInt32(7);
            }
            if(revision!=expected)
            {
                if(revision!=expected+1) return null;
                using var replay=new NpgsqlCommand("""
                    SELECT slot FROM gmtest_warehouse_moves WHERE item_id=$1 AND expected_revision=$2
                    AND character_id=$3 AND deposited=$4
                    """,c,tx){CommandTimeout=3};
                replay.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
                replay.Parameters.AddWithValue(NpgsqlDbType.Bigint,expected);
                replay.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
                replay.Parameters.AddWithValue(NpgsqlDbType.Boolean,deposit);
                return replay.ExecuteScalar() is int oldSlot ? new(item,revision,deposit,oldSlot,plus,minus,progress,threshold,template) : null;
            }
            if(deposit ? !inInventory : !inWarehouse) return null;
            if(FreeSlot(c,tx,owner,deposit?warehouseCapacity:inventoryCapacity,deposit) is not int slot) return null;
            using var move=new NpgsqlCommand("""
                UPDATE gmtest_ground_items SET inventory_slot=$3,warehouse_slot=$4,revision=revision+1
                WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND revision=$5
                """,c,tx){CommandTimeout=3};
            move.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
            move.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
            move.Parameters.AddWithValue(NpgsqlDbType.Integer,deposit?(object)DBNull.Value:slot);
            move.Parameters.AddWithValue(NpgsqlDbType.Integer,deposit?(object)slot:DBNull.Value);
            move.Parameters.AddWithValue(NpgsqlDbType.Bigint,expected);
            if(move.ExecuteNonQuery()!=1) return null;
            using var receipt=new NpgsqlCommand("""
                INSERT INTO gmtest_warehouse_moves(item_id,expected_revision,character_id,deposited,slot)
                VALUES($1,$2,$3,$4,$5)
                """,c,tx){CommandTimeout=3};
            receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Bigint,expected);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Boolean,deposit);
            receipt.Parameters.AddWithValue(NpgsqlDbType.Integer,slot);
            receipt.ExecuteNonQuery();tx.Commit();
            return new(item,revision+1,deposit,slot,plus,minus,progress,threshold,template);
        }
        catch(NpgsqlException){return null;} catch(TimeoutException){return null;}
    }

    public TestWarehouseItem[]? ReadWarehouse(Guid owner)
    {
        if(owner==Guid.Empty)return null;
        try
        {
            using var cmd=_source.CreateCommand("""
                SELECT item_id,revision,warehouse_slot,plus,damage_reduction_magnitude,composition_progress,composition_threshold,template_key FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND character_id=$1 AND warehouse_slot IS NOT NULL ORDER BY warehouse_slot
                """);
            cmd.CommandTimeout=3;cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
            using var row=cmd.ExecuteReader();var result=new List<TestWarehouseItem>();
            while(row.Read())result.Add(new(row.GetGuid(0),row.GetInt64(1),true,row.GetInt32(2),
                row.GetInt32(3),row.GetInt32(4),row.GetInt32(5),row.GetInt32(6),(GmtestItemTemplate)row.GetInt32(7)));
            return result.ToArray();
        }
        catch(NpgsqlException){return null;}catch(TimeoutException){return null;}
    }

    // A single free test-token transfer. No production trade permissions,
    // consideration, escrow, price or currency transfer are implied.
    public TestTradeOffer? TryOffer(Guid sender,Guid recipient,Guid item,long revision)
    {
        if(sender==Guid.Empty||recipient==Guid.Empty||sender==recipient||item==Guid.Empty||revision<0||revision==long.MaxValue)return null;
        try
        {
            using var c=_source.OpenConnection();using var tx=c.BeginTransaction();
            if(!LockOwners(c,tx,sender,recipient))return null;
            int plus,minus,progress,threshold;
            GmtestItemTemplate template;
            using(var check=new NpgsqlCommand("""
                SELECT plus,damage_reduction_magnitude,composition_progress,composition_threshold,template_key
                FROM gmtest_ground_items WHERE realm_id='gmtest'
                  AND character_id=$1 AND item_id=$2 AND revision=$3 AND inventory_slot IS NOT NULL
                  AND sold_at_utc IS NULL AND consumed_at_utc IS NULL FOR UPDATE
                """,c,tx){CommandTimeout=3})
            {
                check.Parameters.AddWithValue(NpgsqlDbType.Uuid,sender);
                check.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
                check.Parameters.AddWithValue(NpgsqlDbType.Bigint,revision);
                using var row=check.ExecuteReader();
                if(!row.Read())return null;
                plus=row.GetInt32(0);minus=row.GetInt32(1);progress=row.GetInt32(2);threshold=row.GetInt32(3);
                template=(GmtestItemTemplate)row.GetInt32(4);
            }
            Guid offer=Guid.NewGuid();
            using var insert=new NpgsqlCommand("""
                INSERT INTO gmtest_trade_offers(offer_id,item_id,expected_revision,sender_id,recipient_id,state)
                VALUES($1,$2,$3,$4,$5,'Pending') ON CONFLICT DO NOTHING
                """,c,tx){CommandTimeout=3};
            insert.Parameters.AddWithValue(NpgsqlDbType.Uuid,offer);
            insert.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
            insert.Parameters.AddWithValue(NpgsqlDbType.Bigint,revision);
            insert.Parameters.AddWithValue(NpgsqlDbType.Uuid,sender);
            insert.Parameters.AddWithValue(NpgsqlDbType.Uuid,recipient);
            if(insert.ExecuteNonQuery()!=1)
            {
                using var existing=new NpgsqlCommand("""
                    SELECT offer_id FROM gmtest_trade_offers WHERE item_id=$1 AND sender_id=$2
                      AND recipient_id=$3 AND expected_revision=$4 AND state='Pending'
                    """,c,tx){CommandTimeout=3};
                existing.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
                existing.Parameters.AddWithValue(NpgsqlDbType.Uuid,sender);
                existing.Parameters.AddWithValue(NpgsqlDbType.Uuid,recipient);
                existing.Parameters.AddWithValue(NpgsqlDbType.Bigint,revision);
                if(existing.ExecuteScalar() is not Guid existingId)return null;
                offer=existingId;
            }
            tx.Commit();return new(offer,item,sender,recipient,revision,"Pending",null,true,plus,minus,progress,threshold,template);
        }
        catch(NpgsqlException){return null;}catch(TimeoutException){return null;}
    }

    public TestTradeOffer? TryAccept(Guid recipient,Guid sender,Guid offer,int capacity)
    {
        if(recipient==Guid.Empty||sender==Guid.Empty||recipient==sender||offer==Guid.Empty||capacity is <1 or >16)return null;
        try
        {
            using var c=_source.OpenConnection();using var tx=c.BeginTransaction();
            if(!LockOwners(c,tx,sender,recipient))return null;
            Guid item;long revision;string state;int? previousSlot;
            using(var read=new NpgsqlCommand("""
                SELECT item_id,expected_revision,state,result_slot FROM gmtest_trade_offers
                WHERE offer_id=$1 AND sender_id=$2 AND recipient_id=$3 FOR UPDATE
                """,c,tx){CommandTimeout=3})
            {
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid,offer);
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid,sender);
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid,recipient);
                using var row=read.ExecuteReader();if(!row.Read())return null;
                item=row.GetGuid(0);revision=row.GetInt64(1);state=row.GetString(2);previousSlot=row.IsDBNull(3)?null:row.GetInt32(3);
            }
            if(state=="Accepted")return new(offer,item,sender,recipient,revision,"Accepted",previousSlot);
            if(state!="Pending"||FreeSlot(c,tx,recipient,capacity,false) is not int slot)return null;
            using var move=new NpgsqlCommand("""
                UPDATE gmtest_ground_items SET character_id=$4,inventory_slot=$5,revision=revision+1
                WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND revision=$3 AND inventory_slot IS NOT NULL
                """,c,tx){CommandTimeout=3};
            move.Parameters.AddWithValue(NpgsqlDbType.Uuid,sender);
            move.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
            move.Parameters.AddWithValue(NpgsqlDbType.Bigint,revision);
            move.Parameters.AddWithValue(NpgsqlDbType.Uuid,recipient);
            move.Parameters.AddWithValue(NpgsqlDbType.Integer,slot);
            if(move.ExecuteNonQuery()!=1)return null;
            using var done=new NpgsqlCommand("""
                UPDATE gmtest_trade_offers SET state='Accepted',result_slot=$2,settled_at_utc=CURRENT_TIMESTAMP
                WHERE offer_id=$1 AND state='Pending'
                """,c,tx){CommandTimeout=3};
            done.Parameters.AddWithValue(NpgsqlDbType.Uuid,offer);
            done.Parameters.AddWithValue(NpgsqlDbType.Integer,slot);
            if(done.ExecuteNonQuery()!=1)return null;
            tx.Commit();return new(offer,item,sender,recipient,revision,"Accepted",slot);
        }
        catch(NpgsqlException){return null;}catch(TimeoutException){return null;}
    }

    public bool CancelOffer(Guid sender,Guid offer)
    {
        if(sender==Guid.Empty||offer==Guid.Empty)return false;
        try
        {
            using var cmd=_source.CreateCommand("""
                UPDATE gmtest_trade_offers SET state='Cancelled',settled_at_utc=COALESCE(settled_at_utc,CURRENT_TIMESTAMP)
                WHERE offer_id=$1 AND sender_id=$2 AND state IN ('Pending','Cancelled')
                """);
            cmd.CommandTimeout=3;cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,offer);
            cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,sender);
            return cmd.ExecuteNonQuery()==1;
        }
        catch(NpgsqlException){return false;}catch(TimeoutException){return false;}
    }

    public TestTradeOffer[]? ReadOffers(Guid owner)
    {
        if(owner==Guid.Empty)return null;
        try
        {
            using var cmd=_source.CreateCommand("""
                SELECT o.offer_id,o.item_id,o.sender_id,o.recipient_id,o.expected_revision,o.state,o.result_slot,
                    i.item_id IS NOT NULL,i.plus,i.damage_reduction_magnitude,i.composition_progress,i.composition_threshold,i.template_key
                FROM gmtest_trade_offers o
                LEFT JOIN gmtest_ground_items i ON i.item_id=o.item_id AND i.realm_id='gmtest'
                  AND i.character_id=o.sender_id AND i.revision=o.expected_revision
                  AND i.inventory_slot IS NOT NULL AND i.sold_at_utc IS NULL AND i.consumed_at_utc IS NULL
                WHERE o.state='Pending' AND (o.sender_id=$1 OR o.recipient_id=$1)
                ORDER BY o.created_at_utc DESC LIMIT 16
                """);
            cmd.CommandTimeout=3;cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
            using var row=cmd.ExecuteReader();var result=new List<TestTradeOffer>();
            while(row.Read())result.Add(new(row.GetGuid(0),row.GetGuid(1),row.GetGuid(2),row.GetGuid(3),
                row.GetInt64(4),row.GetString(5),row.IsDBNull(6)?null:row.GetInt32(6),row.GetBoolean(7),
                row.IsDBNull(8)?null:row.GetInt32(8),row.IsDBNull(9)?null:row.GetInt32(9),
                row.IsDBNull(10)?null:row.GetInt32(10),row.IsDBNull(11)?null:row.GetInt32(11),
                row.IsDBNull(12)?null:(GmtestItemTemplate)row.GetInt32(12)));
            return result.ToArray();
        }
        catch(NpgsqlException){return null;}catch(TimeoutException){return null;}
    }
}
