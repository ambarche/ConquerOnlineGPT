using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Gameplay.Items;
using ClassicEvolution.Items.Postgres;
using Npgsql;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed partial class BrowserLoginHttpTests
{
    [Theory]
    [InlineData(GmtestItemTemplate.ClassTypeA,GmtestItemTemplate.ClassTypeA,true)]
    [InlineData(GmtestItemTemplate.ClassTypeA,GmtestItemTemplate.ClassTypeB,false)]
    [InlineData(GmtestItemTemplate.ClassTypeA,GmtestItemTemplate.OtherClassTypeA,false)]
    [InlineData(GmtestItemTemplate.OtherClassTypeA,GmtestItemTemplate.ClassTypeA,false)]
    [InlineData(GmtestItemTemplate.OneHanded,GmtestItemTemplate.TwoHanded,false)]
    [InlineData(GmtestItemTemplate.TwoHanded,GmtestItemTemplate.OneHanded,false)]
    [InlineData(GmtestItemTemplate.OneHanded,GmtestItemTemplate.OneHanded,true)]
    [InlineData(GmtestItemTemplate.TwoHanded,GmtestItemTemplate.TwoHanded,true)]
    [InlineData(GmtestItemTemplate.TestAccessory,GmtestItemTemplate.OneHanded,false)]
    [InlineData(GmtestItemTemplate.Unclassified,GmtestItemTemplate.Unclassified,false)]
    public void CompositionCompatibilityUsesExplicitGroupsAndFailsClosed(GmtestItemTemplate target,
        GmtestItemTemplate donor, bool expected)
    {
        Assert.Equal(expected,CompositionCompatibility.Allows(GmtestItemCatalogue.GetCompositionMetadata(target),
            GmtestItemCatalogue.GetCompositionMetadata(donor)));
        Assert.False(CompositionCompatibility.Allows(new("", "type", null, EquipmentHandedness.None),
            new("", "type", null, EquipmentHandedness.None)));
        Assert.False(CompositionCompatibility.Allows(null,null));
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task CompositionProgressIsDurableAtomicAndReplaySafe()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12];
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string account=await accounts.CreateAsync("progress-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        Guid owner=(await characters.CreateAsync(account,"P"+suffix,PlayableClass.Trojan))!.Id;
        Guid target,first,second,spare,bad;
        Guid firstOperation=Guid.NewGuid();
        GmtestCompositionReceipt receipt;
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            Guid Create(GmtestItemTemplate template=GmtestItemTemplate.TestAccessory)
            {
                var drop=store.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),owner,GmtestMaps.TrainingGround,5,5,template))!;
                Assert.NotNull(store.TryPickup(owner,drop.ItemId,GmtestMaps.TrainingGround,16,(_,_)=>true));
                return drop.ItemId;
            }
            target=Create(); first=Create(); second=Create(); spare=Create(); bad=Create(GmtestItemTemplate.OneHanded);
            Assert.Equal(new GmtestCompositionProgress(0,0,0),store.ReadGmtestCompositionProgress(owner,target));
            Assert.Null(store.TryAccumulateGmtestComposition(owner,Guid.NewGuid(),new(target,0),[new(bad,0)],2));
            Assert.Null(store.TryAccumulateGmtestComposition(owner,Guid.NewGuid(),new(target,0),[new(first,0)],0));
            var results=await Task.WhenAll(
                Task.Run(()=>store.TryAccumulateGmtestComposition(owner,firstOperation,new(target,0),[new(first,0)],2)),
                Task.Run(()=>store.TryAccumulateGmtestComposition(owner,firstOperation,new(target,0),[new(first,0)],2)));
            receipt=Assert.IsType<GmtestCompositionReceipt>(results[0]);
            Assert.Equal(receipt,results[1]);
            Assert.Equal((0,1,2,1L),(receipt.Plus,receipt.Progress,receipt.Threshold,receipt.Revision));
            Assert.Null(store.ReadGmtestCompositionProgress(owner,first));
            Assert.Equal(4,store.ReadInventory(owner)!.Length);
        }
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            Assert.Equal(new GmtestCompositionProgress(0,1,2),store.ReadGmtestCompositionProgress(owner,target));
            Assert.Equal(receipt,store.TryAccumulateGmtestComposition(owner,firstOperation,new(target,0),[new(first,0)],2));
            Assert.Null(store.TryAccumulateGmtestComposition(owner,firstOperation,new(target,0),[new(first,0)],3));
            Assert.Null(store.TryAccumulateGmtestComposition(owner,Guid.NewGuid(),new(target,1),[new(second,0)],3));
            Assert.Null(store.TryAccumulateGmtestComposition(owner,Guid.NewGuid(),new(target,1),[new(second,0),new(spare,0)],2));
            Assert.Null(store.TryApplyGmtestComposition(owner,Guid.NewGuid(),new(target,1),[new(second,0)],1));
            Assert.Equal(4,store.ReadInventory(owner)!.Length);
            var complete=Assert.IsType<GmtestCompositionReceipt>(store.TryAccumulateGmtestComposition(
                owner,Guid.NewGuid(),new(target,1),[new(second,0)],2));
            Assert.Equal((1,0,0,2L),(complete.Plus,complete.Progress,complete.Threshold,complete.Revision));
            Assert.Null(store.ReadGmtestCompositionProgress(owner,second));
        }
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            Assert.Equal(new GmtestCompositionProgress(1,0,0),store.ReadGmtestCompositionProgress(owner,target));
            Assert.Equal(new ItemUpgrades(1,0),store.ReadGmtestUpgrades(owner,target));
            Assert.Equal(3,store.ReadInventory(owner)!.Length);
            Assert.Equal(receipt,store.TryAccumulateGmtestComposition(owner,firstOperation,new(target,0),[new(first,0)],2));
        }
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task CompositionRejectsIncompatiblePersistedTemplatesWithoutMutation()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12];
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string account=await accounts.CreateAsync("compat-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        Guid owner=(await characters.CreateAsync(account,"K"+suffix,PlayableClass.Trojan))!.Id;
        Guid classTarget,classMatch,classMismatch,typeMismatch,oneHand,twoHand,unknown,oneMatch;
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            Guid Create(GmtestItemTemplate template)
            {
                var intent=new TestDropIntent(Guid.NewGuid(),owner,GmtestMaps.TrainingGround,5,5,template);
                var drop=store.TryCreateDrop(intent)!;
                Assert.NotNull(drop);
                Assert.Equal(drop,store.TryCreateDrop(intent));
                Assert.Null(store.TryCreateDrop(intent with { Template=template==GmtestItemTemplate.OneHanded?
                    GmtestItemTemplate.TwoHanded:GmtestItemTemplate.OneHanded }));
                Assert.NotNull(store.TryPickup(owner,drop.ItemId,GmtestMaps.TrainingGround,16,(_,_)=>true));
                return drop.ItemId;
            }
            classTarget=Create(GmtestItemTemplate.ClassTypeA); classMatch=Create(GmtestItemTemplate.ClassTypeA);
            classMismatch=Create(GmtestItemTemplate.OtherClassTypeA); typeMismatch=Create(GmtestItemTemplate.ClassTypeB);
            oneHand=Create(GmtestItemTemplate.OneHanded); twoHand=Create(GmtestItemTemplate.TwoHanded);
            unknown=Create(GmtestItemTemplate.Unclassified); oneMatch=Create(GmtestItemTemplate.OneHanded);
        }
        // Reload from the authoritative row, never infer metadata from input IDs.
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            GmtestCompositionReceipt? Apply(Guid target, params Guid[] donors) =>
                store.TryApplyGmtestComposition(owner,Guid.NewGuid(),new(target,0),
                    donors.Select(id=>new GmtestCompositionInput(id,0)).ToArray(),1);
            Assert.Null(Apply(classTarget,classMatch,classMismatch));
            Assert.Null(Apply(classTarget,typeMismatch));
            Assert.Null(Apply(oneHand,twoHand));
            Assert.Null(Apply(twoHand,oneHand));
            Assert.Null(Apply(oneHand,unknown));
            Assert.Null(store.TryMoveEquipment(owner,oneHand,0,true,16));
            Assert.Equal(8,store.ReadInventory(owner)!.Length);
            Assert.All(store.ReadInventory(owner)!, item=>
            {
                Assert.Equal(0L,item.Revision);
                Assert.Equal(new ItemUpgrades(0,0),store.ReadGmtestUpgrades(owner,item.ItemId));
            });
            Assert.NotNull(Apply(classTarget,classMatch));
            Assert.NotNull(Apply(oneHand,oneMatch));
            Assert.Equal(6,store.ReadInventory(owner)!.Length);
            Assert.Equal(new ItemUpgrades(1,0),store.ReadGmtestUpgrades(owner,classTarget));
            Assert.Equal(new ItemUpgrades(1,0),store.ReadGmtestUpgrades(owner,oneHand));
            Assert.Null(store.ReadGmtestUpgrades(owner,classMatch));
            Assert.Null(store.ReadGmtestUpgrades(owner,oneMatch));
        }
    }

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
