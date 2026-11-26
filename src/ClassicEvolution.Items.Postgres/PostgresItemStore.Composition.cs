using ClassicEvolution.Gameplay;
using ClassicEvolution.Gameplay.Items;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Items.Postgres;

public sealed record GmtestCompositionInput(Guid ItemId, long ExpectedRevision);
public sealed record GmtestCompositionReceipt(Guid OperationId, Guid TargetId, long Revision, int Plus,
    int Progress = 0, int Threshold = 0);
public sealed record GmtestCompositionProgress(int Plus, int Progress, int Threshold);

public sealed partial class PostgresItemStore
{
    private const string CompositionSql = """
        ALTER TABLE gmtest_ground_items ADD COLUMN plus integer NOT NULL DEFAULT 0 CHECK (plus BETWEEN 0 AND 9),
            ADD COLUMN damage_reduction_magnitude integer NOT NULL DEFAULT 0 CHECK (damage_reduction_magnitude BETWEEN 0 AND 5),
            ADD COLUMN consumed_at_utc timestamptz,
            DROP CONSTRAINT gmtest_item_location,
            ADD CONSTRAINT gmtest_item_location CHECK (
                (sold_at_utc IS NULL AND consumed_at_utc IS NULL AND (
                    (inventory_slot IS NULL AND equipment_slot IS NULL AND warehouse_slot IS NULL AND picked_at_utc IS NULL) OR
                    (inventory_slot IS NOT NULL AND inventory_slot BETWEEN 0 AND 15 AND equipment_slot IS NULL AND warehouse_slot IS NULL AND picked_at_utc IS NOT NULL) OR
                    (inventory_slot IS NULL AND equipment_slot='TestAccessory' AND equipment_slot IS NOT NULL AND warehouse_slot IS NULL AND picked_at_utc IS NOT NULL) OR
                    (inventory_slot IS NULL AND equipment_slot IS NULL AND warehouse_slot IS NOT NULL AND warehouse_slot BETWEEN 0 AND 15 AND picked_at_utc IS NOT NULL)
                )) OR
                (((sold_at_utc IS NOT NULL AND consumed_at_utc IS NULL) OR
                  (sold_at_utc IS NULL AND consumed_at_utc IS NOT NULL)) AND
                    inventory_slot IS NULL AND equipment_slot IS NULL AND warehouse_slot IS NULL AND picked_at_utc IS NOT NULL));
        CREATE TABLE gmtest_composition_receipts (
            operation_id uuid PRIMARY KEY,
            character_id uuid NOT NULL,
            target_id uuid NOT NULL REFERENCES gmtest_ground_items(item_id) ON DELETE RESTRICT,
            expected_revision bigint NOT NULL CHECK(expected_revision >= 0),
            previous_plus integer NOT NULL CHECK(previous_plus BETWEEN 0 AND 8),
            result_plus integer NOT NULL CHECK(result_plus BETWEEN 1 AND 9 AND result_plus > previous_plus),
            donor_ids uuid[] NOT NULL,
            donor_revisions bigint[] NOT NULL,
            occurred_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
            CHECK(cardinality(donor_ids) BETWEEN 1 AND 15 AND cardinality(donor_ids)=cardinality(donor_revisions))
        );
        CREATE TABLE gmtest_composition_consumed (
            item_id uuid PRIMARY KEY REFERENCES gmtest_ground_items(item_id) ON DELETE RESTRICT,
            operation_id uuid NOT NULL REFERENCES gmtest_composition_receipts(operation_id) ON DELETE RESTRICT,
            expected_revision bigint NOT NULL CHECK(expected_revision >= 0)
        );
        """;

    private const string CompositionCatalogueSql = """
        ALTER TABLE gmtest_ground_items ADD COLUMN template_key integer NOT NULL DEFAULT 0
            CHECK(template_key BETWEEN 0 AND 6);
        """;

    // Additive migration: existing migration checksums and legacy receipts stay intact.
    private const string CompositionProgressSql = """
        ALTER TABLE gmtest_ground_items ADD COLUMN composition_progress integer NOT NULL DEFAULT 0,
            ADD COLUMN composition_threshold integer NOT NULL DEFAULT 0,
            ADD CONSTRAINT gmtest_item_composition_progress CHECK (
                (composition_progress=0 AND composition_threshold=0) OR
                (plus<9 AND composition_progress>0 AND composition_threshold>composition_progress));
        DO $migration$
        DECLARE old_check text;
        BEGIN
            SELECT conname INTO STRICT old_check FROM pg_constraint
            WHERE conrelid='gmtest_composition_receipts'::regclass AND contype='c'
              AND conkey @> ARRAY[(SELECT attnum FROM pg_attribute
                WHERE attrelid='gmtest_composition_receipts'::regclass AND attname='result_plus')];
            EXECUTE format('ALTER TABLE gmtest_composition_receipts DROP CONSTRAINT %I',old_check);
        END;
        $migration$;
        ALTER TABLE gmtest_composition_receipts
            ADD COLUMN previous_progress integer NOT NULL DEFAULT 0,
            ADD COLUMN result_progress integer NOT NULL DEFAULT 0,
            ADD COLUMN progress_threshold integer NOT NULL DEFAULT 0,
            ADD CONSTRAINT gmtest_composition_receipt_progress CHECK (
                result_plus BETWEEN 0 AND 9 AND (
                    (progress_threshold=0 AND previous_progress=0 AND result_progress=0 AND result_plus>previous_plus) OR
                    (progress_threshold>0 AND previous_progress>=0 AND previous_progress<progress_threshold AND (
                        (result_plus=previous_plus AND result_progress>previous_progress AND result_progress<progress_threshold) OR
                        (result_plus=previous_plus+1 AND result_progress=0)
                    ))
                ));
        """;

    // Reserved material-only template. No runtime event issuer is enabled.
    // The settlement ID is a provenance placeholder, not proof of event eligibility.
    // Only the isolated database regression seeds it until an approved event owner exists.
    private const string EventPlusStoneSql = """
        ALTER TABLE gmtest_ground_items
            DROP CONSTRAINT gmtest_ground_items_template_key_check,
            ADD CONSTRAINT gmtest_ground_items_template_key_check CHECK(template_key BETWEEN 0 AND 11),
            ADD COLUMN event_reward_id uuid,
            ADD CONSTRAINT gmtest_item_event_stone CHECK (
                (template_key<>11 AND event_reward_id IS NULL) OR
                (template_key=11 AND event_reward_id IS NOT NULL AND event_reward_id=grant_id
                    AND event_reward_id<>'00000000-0000-0000-0000-000000000000'::uuid
                    AND picked_at_utc IS NOT NULL AND equipment_slot IS NULL AND sold_at_utc IS NULL
                    AND plus=0 AND damage_reduction_magnitude=0 AND composition_progress=0));
        """;

    // D-072: enforce active tiers on persisted items. Do not rewrite legacy
    // rows; validation must fail atomically if a previous invalid tier exists.
    private const string DiscreteMinusSql = """
        ALTER TABLE gmtest_ground_items
            ADD CONSTRAINT gmtest_item_active_minus_tier CHECK (damage_reduction_magnitude IN (0,1,3,5));
        """;

    // Private transaction fixture only. Catalogue metadata is resolved from the
    // persisted template key, not the command. Trusted caller supplies the explicit
    // outcome; no production recipe, chance, costs or client mutation implied.
    public GmtestCompositionReceipt? TryApplyGmtestComposition(Guid owner, Guid operation,
        GmtestCompositionInput target, IReadOnlyList<GmtestCompositionInput> donors, int resultPlus) =>
        ApplyGmtestComposition(owner, operation, target, donors, resultPlus, 0);

    // Test-only policy: each compatible equipment donor or provenance-bound
    // stone fixture contributes one fixture point. The trusted caller provides
    // the threshold; no client-provided points, real event issuance or production
    // recipe is enabled. Exact fit only, pending approved overflow semantics.
    public GmtestCompositionReceipt? TryAccumulateGmtestComposition(Guid owner, Guid operation,
        GmtestCompositionInput target, IReadOnlyList<GmtestCompositionInput> donors, int fixtureThreshold) =>
        fixtureThreshold > 0 ? ApplyGmtestComposition(owner, operation, target, donors, null, fixtureThreshold) : null;

    private GmtestCompositionReceipt? ApplyGmtestComposition(Guid owner, Guid operation,
        GmtestCompositionInput target, IReadOnlyList<GmtestCompositionInput> donors, int? fixtureResultPlus,
        int threshold)
    {
        static bool Valid(GmtestCompositionInput input) =>
            input.ItemId != Guid.Empty && input.ExpectedRevision >= 0 && input.ExpectedRevision < long.MaxValue;
        if (owner == Guid.Empty || operation == Guid.Empty || !Valid(target) ||
            donors.Count is < 1 or > 15 ||
            (threshold == 0 && fixtureResultPlus is not (>= 1 and <= ItemUpgrades.MaximumPlus))) return null;
        var ordered = donors.OrderBy(d => d.ItemId).ToArray();
        if (ordered.Any(d => !Valid(d) || d.ItemId == target.ItemId) ||
            ordered.Select(d => d.ItemId).Distinct().Count() != ordered.Length) return null;
        Guid[] ids = ordered.Select(d => d.ItemId).ToArray();
        long[] revisions = ordered.Select(d => d.ExpectedRevision).ToArray();
        try
        {
            using var c = _source.OpenConnection();
            using var tx = c.BeginTransaction();
            if (!LockOwners(c, tx, owner, owner)) return null;
            using (var replay = new NpgsqlCommand("""
                SELECT character_id,target_id,expected_revision,result_plus,donor_ids,donor_revisions,
                    result_progress,progress_threshold
                FROM gmtest_composition_receipts WHERE operation_id=$1
                """, c, tx) { CommandTimeout=3 })
            {
                replay.Parameters.AddWithValue(NpgsqlDbType.Uuid, operation);
                using var row = replay.ExecuteReader();
                if (row.Read())
                    return row.GetGuid(0)==owner && row.GetGuid(1)==target.ItemId &&
                        row.GetInt64(2)==target.ExpectedRevision && row.GetInt32(7)==threshold &&
                        (threshold>0 || row.GetInt32(3)==fixtureResultPlus) &&
                        row.GetFieldValue<Guid[]>(4).SequenceEqual(ids) && row.GetFieldValue<long[]>(5).SequenceEqual(revisions)
                        ? new(operation,target.ItemId,target.ExpectedRevision+1,row.GetInt32(3),row.GetInt32(6),
                            row.GetInt32(6)>0 ? threshold : 0) : null;
            }
            (int Plus, CompositionMetadata? Metadata, int Progress, int Threshold, bool EventStone)? ReadOwnedInventory(GmtestCompositionInput input)
            {
                using var read = new NpgsqlCommand("""
                    SELECT plus,template_key,composition_progress,composition_threshold,event_reward_id FROM gmtest_ground_items i
                    WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND revision=$3
                      AND inventory_slot IS NOT NULL AND sold_at_utc IS NULL AND consumed_at_utc IS NULL
                      AND NOT EXISTS (SELECT 1 FROM gmtest_trade_offers o WHERE o.item_id=i.item_id AND o.state='Pending')
                    FOR UPDATE
                    """,c,tx){CommandTimeout=3};
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
                read.Parameters.AddWithValue(NpgsqlDbType.Uuid,input.ItemId);
                read.Parameters.AddWithValue(NpgsqlDbType.Bigint,input.ExpectedRevision);
                using var row=read.ExecuteReader();
                return row.Read() ? (row.GetInt32(0), GmtestItemCatalogue.GetCompositionMetadata((GmtestItemTemplate)row.GetInt32(1)),
                    row.GetInt32(2),row.GetInt32(3),
                    row.GetInt32(1)==(int)GmtestItemTemplate.EventPlusStoneFixture && !row.IsDBNull(4)) : null;
            }
            if (ReadOwnedInventory(target) is not { } current || current.Metadata is null || current.Plus>=_upgradeStage.PlusCap) return null;
            int previous=current.Plus;
            int resultPlus, resultProgress=0;
            if (threshold==0)
            {
                // Historical direct-outcome fixture must not overwrite unfinished progress.
                if (current.Progress!=0 || fixtureResultPlus is not int requested || requested<=previous) return null;
                resultPlus=requested;
            }
            else
            {
                if (current.Progress>0 && current.Threshold!=threshold) return null;
                long total=(long)current.Progress+ordered.Length;
                if(total>threshold) return null;
                resultPlus=total==threshold ? previous+1 : previous;
                resultProgress=total==threshold ? 0 : (int)total;
            }
            if (!_upgradeStage.AllowsPlus(resultPlus)) return null;
            foreach (var donor in ordered)
                if (ReadOwnedInventory(donor) is not { } input ||
                    !(threshold>0 && input.EventStone || CompositionCompatibility.Allows(current.Metadata,input.Metadata))) return null;
            using (var receipt = new NpgsqlCommand("""
                INSERT INTO gmtest_composition_receipts
                    (operation_id,character_id,target_id,expected_revision,previous_plus,result_plus,donor_ids,donor_revisions,
                     previous_progress,result_progress,progress_threshold)
                VALUES($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11)
                """,c,tx){CommandTimeout=3})
            {
                receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid,operation);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Uuid,target.ItemId);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Bigint,target.ExpectedRevision);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Integer,previous);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Integer,resultPlus);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Array|NpgsqlDbType.Uuid,ids);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Array|NpgsqlDbType.Bigint,revisions);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Integer,current.Progress);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Integer,resultProgress);
                receipt.Parameters.AddWithValue(NpgsqlDbType.Integer,threshold);
                if(receipt.ExecuteNonQuery()!=1) return null;
            }
            foreach (var donor in ordered)
            {
                using var consume = new NpgsqlCommand("""
                    UPDATE gmtest_ground_items SET inventory_slot=NULL,consumed_at_utc=CURRENT_TIMESTAMP,revision=revision+1
                    WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND revision=$3
                      AND inventory_slot IS NOT NULL AND sold_at_utc IS NULL AND consumed_at_utc IS NULL
                    """,c,tx){CommandTimeout=3};
                consume.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
                consume.Parameters.AddWithValue(NpgsqlDbType.Uuid,donor.ItemId);
                consume.Parameters.AddWithValue(NpgsqlDbType.Bigint,donor.ExpectedRevision);
                if(consume.ExecuteNonQuery()!=1) return null;
                using var audit = new NpgsqlCommand("""
                    INSERT INTO gmtest_composition_consumed(item_id,operation_id,expected_revision) VALUES($1,$2,$3)
                    """,c,tx){CommandTimeout=3};
                audit.Parameters.AddWithValue(NpgsqlDbType.Uuid,donor.ItemId);
                audit.Parameters.AddWithValue(NpgsqlDbType.Uuid,operation);
                audit.Parameters.AddWithValue(NpgsqlDbType.Bigint,donor.ExpectedRevision);
                if(audit.ExecuteNonQuery()!=1) return null;
            }
            using var upgrade = new NpgsqlCommand("""
                UPDATE gmtest_ground_items SET plus=$4,revision=revision+1,
                    composition_progress=$5,composition_threshold=$6
                WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND revision=$3
                  AND inventory_slot IS NOT NULL AND sold_at_utc IS NULL AND consumed_at_utc IS NULL
                """,c,tx){CommandTimeout=3};
            upgrade.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
            upgrade.Parameters.AddWithValue(NpgsqlDbType.Uuid,target.ItemId);
            upgrade.Parameters.AddWithValue(NpgsqlDbType.Bigint,target.ExpectedRevision);
            upgrade.Parameters.AddWithValue(NpgsqlDbType.Integer,resultPlus);
            upgrade.Parameters.AddWithValue(NpgsqlDbType.Integer,resultProgress);
            upgrade.Parameters.AddWithValue(NpgsqlDbType.Integer,resultProgress>0 ? threshold : 0);
            if(upgrade.ExecuteNonQuery()!=1) return null;
            tx.Commit();
            return new(operation,target.ItemId,target.ExpectedRevision+1,resultPlus,resultProgress,
                resultProgress>0 ? threshold : 0);
        }
        catch(NpgsqlException){return null;}
        catch(TimeoutException){return null;}
    }

    public GmtestCompositionProgress? ReadGmtestCompositionProgress(Guid owner, Guid item)
    {
        if(owner==Guid.Empty || item==Guid.Empty) return null;
        try
        {
            using var cmd=_source.CreateCommand("""
                SELECT plus,composition_progress,composition_threshold FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND picked_at_utc IS NOT NULL
                  AND sold_at_utc IS NULL AND consumed_at_utc IS NULL
                """);
            cmd.CommandTimeout=3;
            cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
            cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
            using var row=cmd.ExecuteReader();
            return row.Read()?new(row.GetInt32(0),row.GetInt32(1),row.GetInt32(2)):null;
        }
        catch(NpgsqlException){return null;}
        catch(TimeoutException){return null;}
    }

    public ItemUpgrades? ReadGmtestUpgrades(Guid owner, Guid item)
    {
        if(owner==Guid.Empty || item==Guid.Empty) return null;
        try
        {
            using var cmd=_source.CreateCommand("""
                SELECT plus,damage_reduction_magnitude FROM gmtest_ground_items
                WHERE realm_id='gmtest' AND character_id=$1 AND item_id=$2 AND picked_at_utc IS NOT NULL
                  AND sold_at_utc IS NULL AND consumed_at_utc IS NULL
                """);
            cmd.CommandTimeout=3;
            cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
            cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,item);
            using var row=cmd.ExecuteReader();
            return row.Read()?new ItemUpgrades(row.GetInt32(0),row.GetInt32(1)):null;
        }
        catch(NpgsqlException){return null;}
        catch(TimeoutException){return null;}
    }
}
