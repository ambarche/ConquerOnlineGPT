using ClassicEvolution.Gameplay.Items;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Items.Postgres;

public sealed record ScrollConversionInput(Guid ItemId, long ExpectedRevision);
public sealed record ScrollConversionReceipt(Guid OperationId, ScrollFamily Family, ScrollDirection Direction,
    IReadOnlyList<Guid> OutputIds);

public sealed partial class PostgresItemStore
{
    // Existing item owner, existing inventory slots and terminal consumed state.
    // Preserve earlier checksummed migrations and original item identities.
    private const string ScrollConversionSql = """
        ALTER TABLE gmtest_ground_items DROP CONSTRAINT gmtest_ground_items_template_key_check,
            ADD CONSTRAINT gmtest_ground_items_template_key_check CHECK(template_key BETWEEN 0 AND 10);
        CREATE TABLE gmtest_scroll_receipts (
            operation_id uuid PRIMARY KEY,
            character_id uuid NOT NULL,
            family integer NOT NULL CHECK(family BETWEEN 0 AND 1),
            direction integer NOT NULL CHECK(direction BETWEEN 0 AND 1),
            input_ids uuid[] NOT NULL,
            input_revisions bigint[] NOT NULL,
            output_ids uuid[] NOT NULL,
            occurred_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            CHECK(cardinality(input_ids)=cardinality(input_revisions)),
            CHECK((direction=0 AND cardinality(input_ids)=10 AND cardinality(output_ids)=1) OR
                  (direction=1 AND cardinality(input_ids)=1 AND cardinality(output_ids)=10)),
            UNIQUE(operation_id,character_id)
        );
        CREATE TABLE gmtest_scroll_lineage (
            item_id uuid PRIMARY KEY REFERENCES gmtest_ground_items(item_id) ON DELETE RESTRICT,
            operation_id uuid NOT NULL REFERENCES gmtest_scroll_receipts(operation_id) ON DELETE RESTRICT
        );
        """;

    // Command-testable private inventory conversion. Access must originate from
    // server-owned entitlement/dialogue, never raw client fields. No stacks,
    // fees, cooldown, bank fallback, auto-hunt or production item IDs invented.
    public ScrollConversionReceipt? TryConvertGmtestScroll(Guid owner, Guid operation,
        ScrollFamily family, ScrollDirection direction, IReadOnlyList<ScrollConversionInput> inputs,
        int capacity, ScrollAccess access)
    {
        var recipe=ScrollConversionPolicy.Recipe(family,direction);
        if(owner==Guid.Empty || operation==Guid.Empty || capacity is <1 or >16 ||
            recipe is not { } rule || inputs.Count!=rule.InputCount || !ScrollConversionPolicy.Allows(access)) return null;
        var ordered=inputs.OrderBy(x=>x.ItemId).ToArray();
        if(ordered.Any(x=>x.ItemId==Guid.Empty || x.ExpectedRevision<0 || x.ExpectedRevision==long.MaxValue) ||
            ordered.Select(x=>x.ItemId).Distinct().Count()!=ordered.Length) return null;
        Guid[] ids=ordered.Select(x=>x.ItemId).ToArray();
        long[] revisions=ordered.Select(x=>x.ExpectedRevision).ToArray();
        try
        {
            using var c=_source.OpenConnection();
            using var tx=c.BeginTransaction();
            if(!LockOwners(c,tx,owner,owner)) return null;
            using(var replay=new NpgsqlCommand("""
                SELECT character_id,family,direction,input_ids,input_revisions,output_ids
                FROM gmtest_scroll_receipts WHERE operation_id=$1
                """,c,tx){CommandTimeout=3})
            {
                replay.Parameters.AddWithValue(NpgsqlDbType.Uuid,operation);
                using var row=replay.ExecuteReader();
                if(row.Read())
                    return row.GetGuid(0)==owner && row.GetInt32(1)==(int)family &&
                        row.GetInt32(2)==(int)direction && row.GetFieldValue<Guid[]>(3).SequenceEqual(ids) &&
                        row.GetFieldValue<long[]>(4).SequenceEqual(revisions)
                        ? new(operation,family,direction,row.GetFieldValue<Guid[]>(5)) : null;
            }
            int map=0,x=0,y=0;
            foreach(var input in ordered)
            {
                using var read=new NpgsqlCommand("""
                    SELECT map_id,x,y FROM gmtest_ground_items i
                    WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND revision=$3
                      AND inventory_slot BETWEEN 0 AND $4-1 AND template_key=$5
                      AND sold_at_utc IS NULL AND consumed_at_utc IS NULL AND plus=0 AND damage_reduction_magnitude=0
                      AND NOT EXISTS(SELECT 1 FROM gmtest_trade_offers o WHERE o.item_id=i.item_id AND o.state='Pending')
                    FOR UPDATE
                    """,c,tx){CommandTimeout=3};
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid,input.ItemId);
                read.Parameters.AddWithValue(NpgsqlDbType.Bigint,input.ExpectedRevision);
                read.Parameters.AddWithValue(NpgsqlDbType.Integer,capacity);
                read.Parameters.AddWithValue(NpgsqlDbType.Integer,(int)rule.Input);
                using var row=read.ExecuteReader();
                if(!row.Read()) return null;
                if(map==0){map=row.GetInt32(0);x=row.GetInt32(1);y=row.GetInt32(2);}
            }
            // Retire inputs first, freeing their slots inside this transaction.
            // Any lack of output capacity rolls the entire transaction back.
            foreach(var input in ordered)
            {
                using var consume=new NpgsqlCommand("""
                    UPDATE gmtest_ground_items SET inventory_slot=NULL,consumed_at_utc=CURRENT_TIMESTAMP,revision=revision+1
                    WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND revision=$3
                      AND inventory_slot IS NOT NULL AND sold_at_utc IS NULL AND consumed_at_utc IS NULL
                    """,c,tx){CommandTimeout=3};
                consume.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
                consume.Parameters.AddWithValue(NpgsqlDbType.Uuid,input.ItemId);
                consume.Parameters.AddWithValue(NpgsqlDbType.Bigint,input.ExpectedRevision);
                if(consume.ExecuteNonQuery()!=1) return null;
            }
            var outputs=new Guid[rule.OutputCount];
            for(int i=0;i<outputs.Length;i++)
            {
                if(FreeSlot(c,tx,owner,capacity,false) is not int slot) return null;
                // Output provenance uses a source row's map/coordinates; it is
                // materialized directly in inventory, never exposed as ground loot.
                var drop=ApplyDrop(tx,new TestDropIntent(Guid.CreateVersion7(),owner,(uint)map,x,y,rule.Output));
                if(drop is not { Created:true } created) return null;
                outputs[i]=created.Item.ItemId;
                using var place=new NpgsqlCommand("""
                    UPDATE gmtest_ground_items SET inventory_slot=$2,picked_at_utc=CURRENT_TIMESTAMP
                    WHERE item_id=$1 AND picked_at_utc IS NULL
                    """,c,tx){CommandTimeout=3};
                place.Parameters.AddWithValue(NpgsqlDbType.Uuid,outputs[i]);
                place.Parameters.AddWithValue(NpgsqlDbType.Integer,slot);
                if(place.ExecuteNonQuery()!=1) return null;
            }
            using(var receipt=new NpgsqlCommand("""
                INSERT INTO gmtest_scroll_receipts(operation_id,character_id,family,direction,input_ids,input_revisions,output_ids)
                VALUES($1,$2,$3,$4,$5,$6,$7)
                """,c,tx){CommandTimeout=3})
            {
                receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid,operation);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Integer,(int)family);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Integer,(int)direction);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Array|NpgsqlDbType.Uuid,ids);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Array|NpgsqlDbType.Bigint,revisions);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Array|NpgsqlDbType.Uuid,outputs);
                if(receipt.ExecuteNonQuery()!=1) return null;
            }
            foreach(Guid id in ids)
            {
                using var lineage=new NpgsqlCommand("""
                    INSERT INTO gmtest_scroll_lineage(item_id,operation_id) VALUES($1,$2)
                    """,c,tx){CommandTimeout=3};
                lineage.Parameters.AddWithValue(NpgsqlDbType.Uuid,id);
                lineage.Parameters.AddWithValue(NpgsqlDbType.Uuid,operation);
                if(lineage.ExecuteNonQuery()!=1) return null;
            }
            tx.Commit();
            return new(operation,family,direction,outputs);
        }
        catch(NpgsqlException){return null;}
        catch(TimeoutException){return null;}
    }
}
