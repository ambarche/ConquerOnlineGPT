using ClassicEvolution.Gameplay;
using Npgsql;
using NpgsqlTypes;

namespace ClassicEvolution.Characters;

public sealed record GmtestRebornSkillState(string Skill, bool? Retained);

public sealed partial class PostgresCharacterStore
{
    // Test-only learned-state snapshot. A null decision means learned before
    // first rebirth; false remains as audit metadata, never an active skill.
    private const string RebornSkillStateSql = """
        CREATE TABLE gmtest_reborn_skill_state (
            realm_id text NOT NULL CHECK (realm_id = 'gmtest'),
            character_id uuid NOT NULL,
            skill_name text NOT NULL CHECK (skill_name IN
                ('Cure','StarOfAccuracy','MagicShield','Stigma','Meditation','HealingRain')),
            retained boolean,
            PRIMARY KEY (realm_id, character_id, skill_name),
            FOREIGN KEY (realm_id, character_id)
                REFERENCES characters(realm_id, character_id) ON DELETE RESTRICT
        );
        """;

    public async Task<GmtestRebornSkillState[]?> ReadGmtestRebornSkillsAsync(string accountId,
        Guid characterId, CancellationToken cancellationToken = default)
    {
        if (_realm != "gmtest" || characterId == Guid.Empty) return null;
        Guid owner = ParseAccount(accountId);
        await using var cmd = _source.CreateCommand("""
            SELECT s.skill_name,s.retained FROM characters c
            LEFT JOIN gmtest_reborn_skill_state s ON s.realm_id=c.realm_id AND s.character_id=c.character_id
            WHERE c.realm_id=$1 AND c.account_id=$2 AND c.character_id=$3 ORDER BY s.skill_name
            """);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Text,_realm);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,characterId);
        await using var reader=await cmd.ExecuteReaderAsync(cancellationToken);
        if(!await reader.ReadAsync(cancellationToken)) return null;
        var states=new List<GmtestRebornSkillState>();
        do
        {
            if(!reader.IsDBNull(0))
                states.Add(new(reader.GetString(0),reader.IsDBNull(1)?null:reader.GetBoolean(1)));
        } while(await reader.ReadAsync(cancellationToken));
        return states.ToArray();
    }

    // The server supplies the authenticated owner and the current world character.
    // A learned or denied snapshot is not a cast authorization.
    public Task<bool> CanUseGmtestRetainedCureAsync(string accountId, Guid characterId,
        CancellationToken cancellationToken = default) =>
        CanUseGmtestRetainedSkillAsync(accountId, characterId, GmtestWaterSkill.Cure, cancellationToken);

    public async Task<bool> CanUseGmtestRetainedSkillAsync(string accountId, Guid characterId,
        GmtestWaterSkill skill, CancellationToken cancellationToken = default)
    {
        if (_realm != "gmtest" || characterId == Guid.Empty ||
            skill is not (GmtestWaterSkill.Cure or GmtestWaterSkill.MagicShield or GmtestWaterSkill.Stigma or GmtestWaterSkill.StarOfAccuracy)) return false;
        Guid owner = ParseAccount(accountId);
        await using var cmd = _source.CreateCommand("""
            SELECT EXISTS (
                SELECT 1 FROM characters c
                JOIN gmtest_reborn_skill_state s ON s.realm_id=c.realm_id AND s.character_id=c.character_id
                JOIN gmtest_rebirth_history h ON h.realm_id=c.realm_id AND h.character_id=c.character_id
                WHERE c.realm_id=$1 AND c.account_id=$2 AND c.character_id=$3
                AND c.class_name='Ninja' AND c.completed_rebirths=1
                AND s.skill_name=$4 AND s.retained IS TRUE
                AND h.rebirth_number=1 AND h.previous_class='WaterTaoist' AND h.chosen_class='Ninja'
            )
            """);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Text,_realm);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,owner);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Uuid,characterId);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Text,skill.ToString());
        return await cmd.ExecuteScalarAsync(cancellationToken) is true;
    }

    private async Task<bool> ApplyGmtestRebornSkillsAsync(NpgsqlTransaction tx, GameCharacter current,
        RebornPlan plan,bool enabled,CancellationToken ct)
    {
        var learned=new List<GmtestWaterSkill>();
        bool decided=false;
        var connection=tx.Connection!;
        await using(var read=new NpgsqlCommand("""
            SELECT skill_name,retained FROM gmtest_reborn_skill_state
            WHERE realm_id=$1 AND character_id=$2 ORDER BY skill_name FOR UPDATE
            """,connection,tx))
        {
            read.Parameters.AddWithValue(NpgsqlDbType.Text,_realm);
            read.Parameters.AddWithValue(NpgsqlDbType.Uuid,current.Id);
            await using var reader=await read.ExecuteReaderAsync(ct);
            while(await reader.ReadAsync(ct))
            {
                if(!Enum.TryParse<GmtestWaterSkill>(reader.GetString(0),out var skill) || !Enum.IsDefined(skill))
                    return false;
                learned.Add(skill);
                decided |= !reader.IsDBNull(1);
            }
        }
        if(!enabled) return learned.Count==0;
        if(decided) return false;
        var retained=GmtestRebornSkillPolicy.Retain(current.Class,plan.ChosenClass,current.CompletedRebirths,learned);
        if(retained is null) return false;
        foreach(var skill in learned)
        {
            await using var update=new NpgsqlCommand("""
                UPDATE gmtest_reborn_skill_state SET retained=$4
                WHERE realm_id=$1 AND character_id=$2 AND skill_name=$3 AND retained IS NULL
                """,connection,tx);
            update.Parameters.AddWithValue(NpgsqlDbType.Text,_realm);
            update.Parameters.AddWithValue(NpgsqlDbType.Uuid,current.Id);
            update.Parameters.AddWithValue(NpgsqlDbType.Text,skill.ToString());
            update.Parameters.AddWithValue(NpgsqlDbType.Boolean,retained.Contains(skill));
            if(await update.ExecuteNonQueryAsync(ct)!=1) return false;
        }
        return true;
    }
}
