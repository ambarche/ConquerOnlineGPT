using ClassicEvolution.Gameplay;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Characters;

public sealed partial class PostgresCharacterStore
{
    // Additive migration: existing final-class characters are not rewritten.
    // WaterTaoist is only a storage sentinel when taoist_training is true.
    private const string TaoistTrainingSql = """
        ALTER TABLE characters ADD COLUMN taoist_training boolean NOT NULL DEFAULT false;
        ALTER TABLE characters ADD CONSTRAINT characters_taoist_training_state
            CHECK (NOT taoist_training OR (realm_id='gmtest' AND class_name='WaterTaoist' AND completed_rebirths=0));
        """;

    public async Task<GameCharacter?> TrySpecializeTaoistAsync(string accountId, Guid characterId,
        PlayableClass chosenClass, CancellationToken cancellationToken = default)
    {
        if (_realm != "gmtest" || characterId == Guid.Empty ||
            chosenClass is not (PlayableClass.WaterTaoist or PlayableClass.FireTaoist)) return null;
        Guid owner=ParseAccount(accountId);
        await using var connection=await _source.OpenConnectionAsync(cancellationToken);
        await using var transaction=await connection.BeginTransactionAsync(cancellationToken);
        GameCharacter? current;
        await using(var read=new NpgsqlCommand("""
            SELECT character_id, name, class_name, level, experience, completed_rebirths, taoist_training
            FROM characters WHERE realm_id=$1 AND account_id=$2 AND character_id=$3
            FOR NO KEY UPDATE
            """,connection,transaction))
        {
            read.Parameters.AddWithValue(NpgsqlDbType.Text,_realm);
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid,characterId);
            await using var row=await read.ExecuteReaderAsync(cancellationToken);
            current=await row.ReadAsync(cancellationToken)?ReadCharacter(row):null;
        }
        if(current is null || !current.IsTaoistTraining || current.CompletedRebirths!=0 ||
            !TaoistTrainingPolicy.CanSpecialize(current.Level)) return null;
        var specialization=TaoistTrainingPolicy.ChooseSpecialization(current.Level,chosenClass);
        await using(var update=new NpgsqlCommand("""
            UPDATE characters SET class_name=$4, taoist_training=false
            WHERE realm_id=$1 AND account_id=$2 AND character_id=$3 AND taoist_training
            """,connection,transaction))
        {
            update.Parameters.AddWithValue(NpgsqlDbType.Text,_realm);
            update.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
            update.Parameters.AddWithValue(NpgsqlDbType.Uuid,characterId);
            update.Parameters.AddWithValue(NpgsqlDbType.Varchar,specialization.ToString());
            if(await update.ExecuteNonQueryAsync(cancellationToken)!=1) return null;
        }
        await transaction.CommitAsync(cancellationToken);
        return current with { Class=specialization, IsTaoistTraining=false };
    }
}
