using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Gameplay.Items;
using ClassicEvolution.Items.Postgres;
using Npgsql;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed class BrowserLoginHttpTestsRebornCharacterTransitionTests
{
    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task RebirthIsOwnerScopedAtomicAndDurableWithReplayFence()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix = Guid.NewGuid().ToString("N")[..12];
        var hasher = new Pbkdf2PasswordHasher();
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        string owner = await accounts.CreateAsync("rb-a-" + suffix, hasher.Hash("rb-test-fixture-only"));
        string foreign = await accounts.CreateAsync("rb-b-" + suffix, hasher.Hash("rb-test-fixture-only"));
        Guid id;
        async Task SeedLevel(int level, long experience)
        {
            await using var db = new NpgsqlConnection(connection);
            await db.OpenAsync();
            await using var cmd = new NpgsqlCommand(
                "UPDATE characters SET level=$1, experience=$2 WHERE realm_id='gmtest' AND character_id=$3", db);
            cmd.Parameters.AddWithValue(level);
            cmd.Parameters.AddWithValue(experience);
            cmd.Parameters.AddWithValue(id);
            Assert.Equal(1, await cmd.ExecuteNonQueryAsync());
        }
        await using (var store = await PostgresCharacterStore.OpenAsync(connection, "gmtest"))
        {
            id = (await store.CreateAsync(owner, "R" + suffix, PlayableClass.WaterTaoist))!.Id;
            await SeedLevel(109, 10);
            Assert.Null(await store.TryApplyGmtestRebirthAsync(owner, id, 0, PlayableClass.Ninja));
            await SeedLevel(110, 123);
            Assert.Null(await store.TryApplyGmtestRebirthAsync(foreign, id, 0, PlayableClass.Ninja));
            Assert.Null(await store.TryApplyGmtestRebirthAsync(owner, id, 0, (PlayableClass)999));
            var results = await Task.WhenAll(
                store.TryApplyGmtestRebirthAsync(owner, id, 0, PlayableClass.Ninja),
                store.TryApplyGmtestRebirthAsync(owner, id, 0, PlayableClass.Ninja));
            var first = Assert.Single(results, x => x is not null)!;
            Assert.Equal((id, PlayableClass.Ninja, 15, 0L, 1),
                (first.Id, first.Class, first.Level, first.Experience, first.CompletedRebirths));
            Assert.Null(await store.TryApplyGmtestRebirthAsync(owner, id, 0, PlayableClass.Ninja));
        }
        await using (var store = await PostgresCharacterStore.OpenAsync(connection, "gmtest"))
        {
            var first = (await store.SelectAsync(owner, id))!;
            Assert.Equal((PlayableClass.Ninja, 15, 0L, 1),
                (first.Class, first.Level, first.Experience, first.CompletedRebirths));
            await SeedLevel(129, 25);
            Assert.Null(await store.TryApplyGmtestRebirthAsync(owner, id, 1, PlayableClass.FireTaoist));
            await SeedLevel(130, 456);
            var second = (await store.TryApplyGmtestRebirthAsync(owner, id, 1, PlayableClass.FireTaoist))!;
            Assert.Equal((id, PlayableClass.FireTaoist, 15, 0L, 2),
                (second.Id, second.Class, second.Level, second.Experience, second.CompletedRebirths));
            Assert.Null(await store.TryApplyGmtestRebirthAsync(owner, id, 1, PlayableClass.FireTaoist));
            await SeedLevel(130, 0);
            Assert.Null(await store.TryApplyGmtestRebirthAsync(owner, id, 2, PlayableClass.Trojan));
        }
        await using (var store = await PostgresCharacterStore.OpenAsync(connection, "gmtest"))
        {
            var final = (await store.SelectAsync(owner, id))!;
            Assert.Equal((PlayableClass.FireTaoist, 130, 0L, 2),
                (final.Class, final.Level, final.Experience, final.CompletedRebirths));
        }
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var history = new NpgsqlCommand("""
            SELECT rebirth_number, previous_class, previous_level, previous_experience, chosen_class
            FROM gmtest_rebirth_history
            WHERE realm_id='gmtest' AND character_id=$1 ORDER BY rebirth_number
            """, db);
        history.Parameters.AddWithValue(id);
        await using var rows = await history.ExecuteReaderAsync();
        Assert.True(await rows.ReadAsync());
        Assert.Equal((1, "WaterTaoist", 110, 123L, "Ninja"),
            (rows.GetInt32(0), rows.GetString(1), rows.GetInt32(2), rows.GetInt64(3), rows.GetString(4)));
        Assert.True(await rows.ReadAsync());
        Assert.Equal((2, "Ninja", 130, 456L, "FireTaoist"),
            (rows.GetInt32(0), rows.GetString(1), rows.GetInt32(2), rows.GetInt64(3), rows.GetString(4)));
        Assert.False(await rows.ReadAsync());
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task RebornEquipmentEffectIsAtomicAndPreservesItemIdentity()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12];
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string owner=await accounts.CreateAsync("rb-eq-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        await using var items=await PostgresItemStore.OpenAsync(connection,"gmtest");
        Guid id=(await characters.CreateAsync(owner,"E"+suffix,PlayableClass.WaterTaoist))!.Id;
        await using(var db=new NpgsqlConnection(connection))
        {
            await db.OpenAsync();
            await using var seed=new NpgsqlCommand("UPDATE characters SET level=110,experience=7 WHERE realm_id='gmtest' AND character_id=$1",db);
            seed.Parameters.AddWithValue(id);
            Assert.Equal(1,await seed.ExecuteNonQueryAsync());
        }
        var token=items.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),id,1002,4,4))!;
        Assert.NotNull(token);
        Assert.NotNull(items.TryPickup(id,token.ItemId,1002,1,(_,_)=>true));
        var equipped=items.TryMoveEquipment(id,token.ItemId,0,true,1)!;
        Assert.Equal(1,equipped.Revision);
        var blocker=items.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),id,1002,4,4))!;
        Assert.NotNull(items.TryPickup(id,blocker.ItemId,1002,1,(_,_)=>true));
        Task<GameCharacter?> Reborn(Func<NpgsqlTransaction,Guid,bool> effect)=>
            characters.TryApplyGmtestRebirthAsync(owner,id,0,PlayableClass.Ninja,applyEquipment:effect);
        async Task AssertUnchanged()
        {
            var current=(await characters.SelectAsync(owner,id))!;
            Assert.Equal((PlayableClass.WaterTaoist,110,7L,0),(current.Class,current.Level,current.Experience,current.CompletedRebirths));
            Assert.Equal(equipped,Assert.Single(items.ReadEquipment(id)!));
            await using var db=new NpgsqlConnection(connection);
            await db.OpenAsync();
            await using var check=new NpgsqlCommand("SELECT count(*) FROM gmtest_rebirth_history WHERE realm_id='gmtest' AND character_id=$1",db);
            check.Parameters.AddWithValue(id);
            Assert.Equal(0L,(long)(await check.ExecuteScalarAsync())!);
        }
        Assert.Null(await Reborn((tx,c)=>items.ApplyGmtestRebornEquipment(tx,c,1)));
        await AssertUnchanged();
        Assert.Equal(blocker.ItemId,Assert.Single(items.ReadInventory(id)!).ItemId);
        // An injected failure after the actual item move must roll back both owners.
        Assert.Null(await Reborn((tx,c)=>{Assert.True(items.ApplyGmtestRebornEquipment(tx,c,2));return false;}));
        await AssertUnchanged();
        Assert.Equal(blocker.ItemId,Assert.Single(items.ReadInventory(id)!).ItemId);
        var transformed=(await Reborn((tx,c)=>items.ApplyGmtestRebornEquipment(tx,c,2)))!;
        Assert.Equal((id,PlayableClass.Ninja,15,0L,1),(transformed.Id,transformed.Class,transformed.Level,transformed.Experience,transformed.CompletedRebirths));
        Assert.Empty(items.ReadEquipment(id)!);
        var inventory=items.ReadInventory(id)!;
        Assert.Equal(2,inventory.Length);
        Assert.Equal(new TestInventoryItem(token.ItemId,1,2),inventory[1]);
        Assert.Equal(blocker.ItemId,inventory[0].ItemId);
        Assert.Null(await Reborn((tx,c)=>items.ApplyGmtestRebornEquipment(tx,c,2)));
        await using var reopened=await PostgresItemStore.OpenAsync(connection,"gmtest");
        Assert.Equal(inventory,reopened.ReadInventory(id)!);
        Assert.Empty(reopened.ReadEquipment(id)!);
        var durable=(await characters.SelectAsync(owner,id))!;
        Assert.Equal(transformed,durable);
    }

    [Fact]
    public void GmtestSkillPolicyRetainsOnlyLearnedSupportedSkills()
    {
        var learned = new[] { GmtestWaterSkill.Cure, GmtestWaterSkill.HealingRain,
            GmtestWaterSkill.Stigma, GmtestWaterSkill.Cure };
        Assert.Equal(new[] { GmtestWaterSkill.Cure, GmtestWaterSkill.Stigma },
            GmtestRebornSkillPolicy.Retain(PlayableClass.WaterTaoist,PlayableClass.Ninja,0,learned));
        Assert.Empty(GmtestRebornSkillPolicy.Retain(PlayableClass.WaterTaoist,PlayableClass.Ninja,0,[])!);
        Assert.Null(GmtestRebornSkillPolicy.Retain(PlayableClass.WaterTaoist,PlayableClass.Ninja,1,learned));
        Assert.Null(GmtestRebornSkillPolicy.Retain(PlayableClass.WaterTaoist,PlayableClass.Trojan,0,learned));
        Assert.Null(GmtestRebornSkillPolicy.Retain(PlayableClass.FireTaoist,PlayableClass.Ninja,0,learned));
        Assert.Null(GmtestRebornSkillPolicy.Retain(PlayableClass.WaterTaoist,PlayableClass.Ninja,0,[(GmtestWaterSkill)999]));
        Assert.Equal(5,GmtestRebornSkillPolicy.Retain(PlayableClass.WaterTaoist,PlayableClass.Ninja,0,
            Enum.GetValues<GmtestWaterSkill>())!.Length);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task RebornSkillSnapshotIsAtomicOwnerScopedAndCannotBeBypassed()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12];
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string owner=await accounts.CreateAsync("rb-sk-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        string foreign=await accounts.CreateAsync("rb-sf-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        Guid id=(await characters.CreateAsync(owner,"S"+suffix,PlayableClass.WaterTaoist))!.Id;
        await using(var db=new NpgsqlConnection(connection))
        {
            await db.OpenAsync();
            await using var seed=new NpgsqlCommand("UPDATE characters SET level=110,experience=7 WHERE realm_id='gmtest' AND character_id=$1",db);
            seed.Parameters.AddWithValue(id);
            Assert.Equal(1,await seed.ExecuteNonQueryAsync());
            await using var skills=new NpgsqlCommand("""
                INSERT INTO gmtest_reborn_skill_state(realm_id,character_id,skill_name)
                SELECT 'gmtest',$1,skill FROM unnest(ARRAY['Cure','HealingRain','Stigma']) AS skill
                """,db);
            skills.Parameters.AddWithValue(id);
            Assert.Equal(3,await skills.ExecuteNonQueryAsync());
        }
        var before=(await characters.ReadGmtestRebornSkillsAsync(owner,id))!;
        Assert.Equal(3,before.Length);
        Assert.All(before,state=>Assert.Null(state.Retained));
        Assert.Null(await characters.ReadGmtestRebornSkillsAsync(foreign,id));
        Assert.Null(await characters.TryApplyGmtestRebirthAsync(owner,id,0,PlayableClass.Ninja));
        Assert.Null(await characters.TryApplyGmtestRebirthAsync(owner,id,0,PlayableClass.Trojan,testSkillRetention:true));
        Assert.Null(await characters.TryApplyGmtestRebirthAsync(foreign,id,0,PlayableClass.Ninja,testSkillRetention:true));
        Assert.Null(await characters.TryApplyGmtestRebirthAsync(owner,id,0,PlayableClass.Ninja,
            applyEquipment:(_,_)=>false,testSkillRetention:true));
        Assert.Equal(before,await characters.ReadGmtestRebornSkillsAsync(owner,id));
        var unchanged=(await characters.SelectAsync(owner,id))!;
        Assert.Equal((PlayableClass.WaterTaoist,110,7L,0),(unchanged.Class,unchanged.Level,unchanged.Experience,unchanged.CompletedRebirths));
        var results=await Task.WhenAll(
            characters.TryApplyGmtestRebirthAsync(owner,id,0,PlayableClass.Ninja,testSkillRetention:true),
            characters.TryApplyGmtestRebirthAsync(owner,id,0,PlayableClass.Ninja,testSkillRetention:true));
        var transformed=Assert.Single(results,x=>x is not null)!;
        Assert.Equal((id,PlayableClass.Ninja,15,0L,1),(transformed.Id,transformed.Class,transformed.Level,transformed.Experience,transformed.CompletedRebirths));
        GmtestRebornSkillState[] expected=[new("Cure",true),new("HealingRain",false),new("Stigma",true)];
        Assert.Equal(expected,await characters.ReadGmtestRebornSkillsAsync(owner,id));
        Assert.Null(await characters.TryApplyGmtestRebirthAsync(owner,id,0,PlayableClass.Ninja,testSkillRetention:true));
        await using var reopened=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        Assert.Equal(expected,await reopened.ReadGmtestRebornSkillsAsync(owner,id));
        Assert.Equal(transformed,await reopened.SelectAsync(owner,id));
        await using var verify=new NpgsqlConnection(connection);
        await verify.OpenAsync();
        await using var count=new NpgsqlCommand("SELECT count(*) FROM gmtest_rebirth_history WHERE realm_id='gmtest' AND character_id=$1",verify);
        count.Parameters.AddWithValue(id);
        Assert.Equal(1L,(long)(await count.ExecuteScalarAsync())!);
        await using var seedSecond=new NpgsqlCommand("UPDATE characters SET level=130 WHERE realm_id='gmtest' AND character_id=$1",verify);
        seedSecond.Parameters.AddWithValue(id);
        Assert.Equal(1,await seedSecond.ExecuteNonQueryAsync());
        Assert.Null(await reopened.TryApplyGmtestRebirthAsync(owner,id,1,PlayableClass.Trojan,testSkillRetention:true));
        Assert.Null(await reopened.TryApplyGmtestRebirthAsync(owner,id,1,PlayableClass.Trojan));
        Assert.Equal(expected,await reopened.ReadGmtestRebornSkillsAsync(owner,id));
    }
}
