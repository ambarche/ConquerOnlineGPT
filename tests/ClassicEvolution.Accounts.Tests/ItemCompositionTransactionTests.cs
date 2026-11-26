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
    [Fact]
    public void ExistingFixtureCatalogueHasDistinctEnglishNamesAndTypes()
    {
        var descriptors=Enum.GetValues<GmtestItemTemplate>().Select(GmtestItemCatalogue.Describe).ToArray();
        Assert.Equal(12,descriptors.Length);
        Assert.Equal(12,descriptors.Select(x=>x.Name).Distinct().Count());
        Assert.All(descriptors,d=>Assert.StartsWith("GMTest ",d.Name));
        Assert.Equal(("GMTest Event Plus Stone","Material"),GmtestItemCatalogue.Describe(GmtestItemTemplate.EventPlusStoneFixture));
        Assert.Equal(("GMTest DragonBall Scroll","Scroll"),GmtestItemCatalogue.Describe(GmtestItemTemplate.DragonBallScroll));
        Assert.Equal(("Unknown GMTest Item","Unknown"),GmtestItemCatalogue.Describe((GmtestItemTemplate)999));
    }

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
    public async Task CompositionUsesServerStageSnapshotAndPreservesReplayUnderLowerCap()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12];
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string account=await accounts.CreateAsync("stage-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        Guid owner=(await characters.CreateAsync(account,"U"+suffix,PlayableClass.Trojan))!.Id;
        Guid target, first, second, spare;
        Guid completedOperation=Guid.NewGuid();
        GmtestCompositionReceipt completed;
        // Lower values are isolated test fixtures only, not approved Evolution rows.
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest",new UpgradeStageLimits(2,1,1)))
        {
            Guid Create()
            {
                var drop=store.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),owner,GmtestMaps.TrainingGround,5,5))!;
                Assert.NotNull(store.TryPickup(owner,drop.ItemId,GmtestMaps.TrainingGround,16,(_,_)=>true));
                return drop.ItemId;
            }
            target=Create(); first=Create(); second=Create(); spare=Create();
            Assert.Null(store.TryApplyGmtestComposition(owner,Guid.NewGuid(),new(target,0),[new(first,0)],2));
            Assert.Equal(4,store.ReadInventory(owner)!.Length);
            Assert.NotNull(store.TryAccumulateGmtestComposition(owner,Guid.NewGuid(),new(target,0),[new(first,0)],2));
            completed=Assert.IsType<GmtestCompositionReceipt>(store.TryAccumulateGmtestComposition(
                owner,completedOperation,new(target,1),[new(second,0)],2));
            Assert.Equal((1,0,2L),(completed.Plus,completed.Progress,completed.Revision));
            Assert.Null(store.TryAccumulateGmtestComposition(owner,Guid.NewGuid(),new(target,2),[new(spare,0)],1));
            Assert.Equal(2,store.ReadInventory(owner)!.Length);
        }
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest",new UpgradeStageLimits(3,0,0)))
        {
            Assert.Equal(new ItemUpgrades(1,0),store.ReadGmtestUpgrades(owner,target));
            Assert.Equal(completed,store.TryAccumulateGmtestComposition(owner,completedOperation,new(target,1),[new(second,0)],2));
            Assert.Null(store.TryApplyGmtestComposition(owner,Guid.NewGuid(),new(spare,0),[new(target,2)],1));
            Assert.Equal(2,store.ReadInventory(owner)!.Length);
        }
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task MinusTiersAreEnforcedInPersistedItemsWithoutChangingPlus()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12];
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string account=await accounts.CreateAsync("minus-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        Guid owner=(await characters.CreateAsync(account,"M"+suffix,PlayableClass.Trojan))!.Id;
        Guid target;
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            Guid Create()
            {
                var drop=store.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),owner,GmtestMaps.TrainingGround,5,5))!;
                Assert.NotNull(store.TryPickup(owner,drop.ItemId,GmtestMaps.TrainingGround,16,(_,_)=>true));
                return drop.ItemId;
            }
            target=Create();
            Guid donor=Create();
            Assert.Equal(new ItemUpgrades(0,0),store.ReadGmtestUpgrades(owner,target));
            Assert.NotNull(store.TryApplyGmtestComposition(owner,Guid.NewGuid(),new(target,0),[new(donor,0)],1));
            await using var db=new NpgsqlConnection(connection);
            await db.OpenAsync();
            // Isolated SQL fixture only: test storage invariants, not reward issuance.
            await using var change=new NpgsqlCommand("""
                UPDATE gmtest_ground_items SET damage_reduction_magnitude=$1 WHERE item_id=$2
                """,db);
            change.Parameters.AddWithValue(0);
            change.Parameters.AddWithValue(target);
            foreach(int magnitude in new[]{0,1,3,5})
            {
                change.Parameters[0].Value=magnitude;
                Assert.Equal(1,await change.ExecuteNonQueryAsync());
                Assert.Equal(new ItemUpgrades(1,magnitude),store.ReadGmtestUpgrades(owner,target));
            }
            foreach(int magnitude in new[]{2,4,6,7,-1})
            {
                change.Parameters[0].Value=magnitude;
                var rejected=await Assert.ThrowsAsync<PostgresException>(async()=>{await change.ExecuteNonQueryAsync();});
                Assert.Equal(PostgresErrorCodes.CheckViolation,rejected.SqlState);
                Assert.Equal(new ItemUpgrades(1,5),store.ReadGmtestUpgrades(owner,target));
            }
        }
        await using(var reopened=await PostgresItemStore.OpenAsync(connection,"gmtest"))
            Assert.Equal(new ItemUpgrades(1,5),reopened.ReadGmtestUpgrades(owner,target));
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task EventStoneFixtureCannotBeHuntedAndUsesExistingCompositionAndTrade()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12];
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string account=await accounts.CreateAsync("stone-a-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        string other=await accounts.CreateAsync("stone-b-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        Guid owner=(await characters.CreateAsync(account,"S"+suffix,PlayableClass.Trojan))!.Id;
        Guid recipient=(await characters.CreateAsync(other,"T"+suffix,PlayableClass.Warrior))!.Id;
        Guid stone=Guid.NewGuid(), reward=Guid.NewGuid(), target, donor;
        Guid operation=Guid.NewGuid();
        GmtestCompositionReceipt receipt;
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            var forbidden=new TestDropIntent(reward,owner,GmtestMaps.TrainingGround,5,5,GmtestItemTemplate.EventPlusStoneFixture);
            Assert.False(GmtestItemCatalogue.AllowsOrdinaryDrop(forbidden.Template));
            Assert.Null(store.TryCreateDrop(forbidden));
            bool progressCalled=false;
            Assert.Null(store.TrySettleCombined(forbidden,_=>{progressCalled=true;return (1,1L,true);}));
            Assert.False(progressCalled);
            Assert.Empty(store.ReadInventory(owner)!);

            // Isolated test data ONLY: stand in for a future approved event grant.
            // This is not a runtime issuer or event eligibility assertion.
            await using(var db=new NpgsqlConnection(connection))
            {
                await db.OpenAsync();
                await using var insert=new NpgsqlCommand("""
                    INSERT INTO gmtest_ground_items
                        (realm_id,item_id,grant_id,character_id,origin_character_id,map_id,x,y,
                         template_key,inventory_slot,picked_at_utc,event_reward_id)
                    VALUES('gmtest',$1,$2,$3,$3,32001,5,5,11,0,CURRENT_TIMESTAMP,$4)
                    """,db);
                insert.Parameters.AddWithValue(stone);
                insert.Parameters.AddWithValue(reward);
                insert.Parameters.AddWithValue(owner);
                insert.Parameters.AddWithValue(NpgsqlTypes.NpgsqlDbType.Uuid,DBNull.Value);
                var missing=await Assert.ThrowsAsync<PostgresException>(async()=>{await insert.ExecuteNonQueryAsync();});
                Assert.Equal(PostgresErrorCodes.CheckViolation,missing.SqlState);
                insert.Parameters[3].Value=reward;
                Assert.Equal(1,await insert.ExecuteNonQueryAsync());
            }
            Assert.Null(store.TryCreateDrop(forbidden));
            Assert.Null(store.TryMoveEquipment(owner,stone,0,true,16));
            var offer=Assert.IsType<TestTradeOffer>(store.TryOffer(owner,recipient,stone,0));
            Assert.Equal(GmtestItemTemplate.EventPlusStoneFixture,offer.Template);
            Assert.Equal(GmtestItemTemplate.EventPlusStoneFixture,Assert.Single(store.ReadOffers(recipient)!).Template);
            Assert.NotNull(store.TryAccept(recipient,owner,offer.OfferId,16));
            Assert.Empty(store.ReadInventory(owner)!);
            Guid Create()
            {
                var drop=store.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),recipient,GmtestMaps.TrainingGround,5,5))!;
                Assert.NotNull(store.TryPickup(recipient,drop.ItemId,GmtestMaps.TrainingGround,16,(_,_)=>true));
                return drop.ItemId;
            }
            target=Create();donor=Create();
            Assert.Null(store.TryAccumulateGmtestComposition(owner,Guid.NewGuid(),new(target,0),[new(stone,1)],2));
            Assert.Null(store.TryAccumulateGmtestComposition(recipient,Guid.NewGuid(),new(stone,1),[new(donor,0)],2));
            Assert.Null(store.TryApplyGmtestComposition(recipient,Guid.NewGuid(),new(target,0),[new(stone,1)],1));
            var pending=Assert.IsType<TestTradeOffer>(store.TryOffer(recipient,owner,stone,1));
            Assert.Null(store.TryAccumulateGmtestComposition(recipient,operation,new(target,0),[new(stone,1)],2));
            Assert.True(store.CancelOffer(recipient,pending.OfferId));
            receipt=Assert.IsType<GmtestCompositionReceipt>(store.TryAccumulateGmtestComposition(
                recipient,operation,new(target,0),[new(stone,1)],2));
            Assert.Equal((0,1,2,1L),(receipt.Plus,receipt.Progress,receipt.Threshold,receipt.Revision));
            Assert.Null(store.ReadGmtestUpgrades(recipient,stone));
        }
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            Assert.Equal(receipt,store.TryAccumulateGmtestComposition(recipient,operation,new(target,0),[new(stone,1)],2));
            Assert.Equal(new GmtestCompositionProgress(0,1,2),store.ReadGmtestCompositionProgress(recipient,target));
            var completed=Assert.IsType<GmtestCompositionReceipt>(store.TryAccumulateGmtestComposition(
                recipient,Guid.NewGuid(),new(target,1),[new(donor,0)],2));
            Assert.Equal((1,0,0,2L),(completed.Plus,completed.Progress,completed.Threshold,completed.Revision));
            Assert.Single(store.ReadInventory(recipient)!);
        }
        await using var verify=new NpgsqlConnection(connection);
        await verify.OpenAsync();
        await using var check=new NpgsqlCommand("""
            SELECT event_reward_id FROM gmtest_ground_items
            WHERE item_id=$1 AND consumed_at_utc IS NOT NULL
            """,verify);
        check.Parameters.AddWithValue(stone);
        Assert.Equal(reward,(Guid)(await check.ExecuteScalarAsync())!);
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
