using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Gameplay.Items;
using ClassicEvolution.Items.Postgres;
using Npgsql;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed class ItemCompositionTransactionTests
{
    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task CompositionConsumesOnlyOwnedInventoryOnceAndPreservesTargetAcrossRestart()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12];
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string account=await accounts.CreateAsync("comp-a-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        string foreignAccount=await accounts.CreateAsync("comp-b-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        Guid owner=(await characters.CreateAsync(account,"C"+suffix,PlayableClass.Trojan))!.Id;
        Guid foreign=(await characters.CreateAsync(foreignAccount,"F"+suffix,PlayableClass.Warrior))!.Id;
        Guid targetId, donorA, donorB, spare;
        Guid operation=Guid.NewGuid();
        GmtestCompositionReceipt receipt;
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            Guid Create(Guid character)
            {
                var drop=store.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),character,GmtestMaps.TrainingGround,5,5))!;
                Assert.NotNull(store.TryPickup(character,drop.ItemId,GmtestMaps.TrainingGround,16,(_,_)=>true));
                return drop.ItemId;
            }
            targetId=Create(owner); donorA=Create(owner); donorB=Create(owner); spare=Create(owner);
            Guid other=Create(foreign);
            var target=new GmtestCompositionInput(targetId,0);
            GmtestCompositionInput[] donors=[new(donorA,0),new(donorB,0)];
            Assert.Null(store.TryApplyGmtestComposition(owner,operation,target,donors,10));
            Assert.Null(store.TryApplyGmtestComposition(owner,operation,target,donors,0));
            Assert.Null(store.TryApplyGmtestComposition(owner,operation,target,[target],1));
            Assert.Null(store.TryApplyGmtestComposition(owner,operation,target,[donors[0],donors[0]],1));
            Assert.Null(store.TryApplyGmtestComposition(owner,operation,target,[donors[0],new(other,0)],1));
            Assert.Null(store.TryApplyGmtestComposition(owner,operation,target,[new(donorA,1)],1));
            Assert.Null(store.TryApplyGmtestComposition(foreign,operation,target,donors,1));
            var offer=store.TryOffer(owner,foreign,donorA,0)!;
            Assert.NotNull(offer);
            Assert.Null(store.TryApplyGmtestComposition(owner,operation,target,donors,1));
            Assert.Equal(4,store.ReadInventory(owner)!.Length);
            Assert.Equal(new ItemUpgrades(0,0),store.ReadGmtestUpgrades(owner,targetId));
            Assert.True(store.CancelOffer(owner,offer.OfferId));
            // Deliberate test-only approved outcome; not a production recipe/rate.
            var results=await Task.WhenAll(
                Task.Run(()=>store.TryApplyGmtestComposition(owner,operation,target,donors,9)),
                Task.Run(()=>store.TryApplyGmtestComposition(owner,operation,target,donors.Reverse().ToArray(),9)));
            receipt=Assert.IsType<GmtestCompositionReceipt>(results[0]);
            Assert.Equal(receipt,results[1]);
            Assert.Equal((targetId,1L,9),(receipt.TargetId,receipt.Revision,receipt.Plus));
            Assert.Null(store.TryApplyGmtestComposition(owner,operation,target,[donors[0]],9));
            Assert.Null(store.TryApplyGmtestComposition(owner,Guid.NewGuid(),target,donors,9));
            Assert.Null(store.TryApplyGmtestComposition(owner,Guid.NewGuid(),new(targetId,1),[new(spare,0)],9));
            Assert.Null(store.ReadGmtestUpgrades(owner,donorA));
            Assert.Null(store.TryPickup(owner,donorA,GmtestMaps.TrainingGround,16,(_,_)=>true));
            Assert.Null(store.TryMoveEquipment(owner,donorA,1,true,16));
            Assert.Null(store.TryMoveWarehouse(owner,donorA,1,true,16,16));
            Assert.Null(store.TryOffer(owner,foreign,donorA,1));
            Assert.Equal(new[]{targetId,spare}.Order(),store.ReadInventory(owner)!.Select(i=>i.ItemId).Order());
            Assert.NotNull(store.TryMoveEquipment(owner,targetId,1,true,16));
            Assert.Equal(new ItemUpgrades(9,0),store.ReadGmtestUpgrades(owner,targetId));
        }
        await using(var reopened=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            Assert.Equal(new ItemUpgrades(9,0),reopened.ReadGmtestUpgrades(owner,targetId));
            var equipped=Assert.Single(reopened.ReadEquipment(owner)!);
            Assert.Equal((targetId,2L),(equipped.ItemId,equipped.Revision));
            Assert.Null(reopened.ReadGmtestUpgrades(foreign,targetId));
            Assert.Equal(spare,Assert.Single(reopened.ReadInventory(owner)!).ItemId);
            Assert.Equal(receipt,reopened.TryApplyGmtestComposition(owner,operation,new(targetId,0),[new(donorA,0),new(donorB,0)],9));
        }
        await using var db=new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var count=new NpgsqlCommand("SELECT count(*) FROM gmtest_composition_consumed WHERE operation_id=$1",db);
        count.Parameters.AddWithValue(operation);
        Assert.Equal(2L,(long)(await count.ExecuteScalarAsync())!);
    }
}
