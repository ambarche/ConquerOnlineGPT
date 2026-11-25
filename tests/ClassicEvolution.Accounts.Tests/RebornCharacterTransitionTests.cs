using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay;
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
}
