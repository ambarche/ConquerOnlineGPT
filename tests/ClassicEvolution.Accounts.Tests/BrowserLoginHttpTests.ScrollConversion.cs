using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Gameplay.Items;
using ClassicEvolution.Items.Postgres;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed partial class BrowserLoginHttpTests
{
    [Theory]
    [InlineData(ScrollFamily.Meteor)]
    [InlineData(ScrollFamily.DragonBall)]
    [Trait("Category","RealDatabase")]
    public async Task ScrollConversionPreservesExactlyTenUnitsAndRollsBackWhenInventoryFull(ScrollFamily family)
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        var hasher=new Pbkdf2PasswordHasher();
        string suffix=Guid.NewGuid().ToString("N")[..12];
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string account=await accounts.CreateAsync("scroll-"+suffix,hasher.Hash(Guid.NewGuid().ToString("N")));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        Guid owner=(await characters.CreateAsync(account,"S"+suffix,PlayableClass.Trojan))!.Id;
        var rule=ScrollConversionPolicy.Recipe(family,ScrollDirection.Pack)!.Value;
        var npc=new ScrollAccess(VipLevel.None,ScrollAccessRoute.MarketNpc,true,false);
        var vip=new ScrollAccess(VipLevel.Level1,ScrollAccessRoute.VipRightClick,false,false);
        Guid packOperation=Guid.NewGuid(), unpackOperation=Guid.NewGuid();
        ScrollConversionInput[] units;
        Guid scroll;
        Guid[] unpacked;
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            Guid Create(GmtestItemTemplate template)
            {
                var item=store.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),owner,GmtestMaps.TrainingGround,5,5,template));
                Assert.NotNull(item);
                Assert.NotNull(store.TryPickup(owner,item.ItemId,GmtestMaps.TrainingGround,16,(_,_)=>true));
                return item.ItemId;
            }
            units=Enumerable.Range(0,10).Select(_=>new ScrollConversionInput(Create(rule.Input),0)).ToArray();
            Assert.All(store.ReadInventory(owner)!,i=>Assert.Equal(rule.Input,i.Template));
            Assert.Null(store.TryConvertGmtestScroll(owner,packOperation,family,ScrollDirection.Pack,units[..9],16,npc));
            Assert.Null(store.TryConvertGmtestScroll(owner,packOperation,family,ScrollDirection.Pack,
                units[..9].Append(units[0]).ToArray(),16,npc));
            Assert.Null(store.TryConvertGmtestScroll(owner,packOperation,family,ScrollDirection.Pack,units,16,
                npc with { CurrentMarketDialogue=false }));
            Assert.Null(store.TryConvertGmtestScroll(owner,packOperation,family,ScrollDirection.Pack,units,16,
                vip with { Vip=VipLevel.None }));
            Assert.Null(store.TryConvertGmtestScroll(owner,packOperation,family,ScrollDirection.Pack,units,16,
                vip with { AutoHuntActive=true }));
            Assert.Null(store.TryConvertGmtestScroll(owner,packOperation,family==ScrollFamily.Meteor?ScrollFamily.DragonBall:ScrollFamily.Meteor,
                ScrollDirection.Pack,units,16,npc));
            Assert.Equal(10,store.ReadInventory(owner)!.Length);
            var results=await Task.WhenAll(
                Task.Run(()=>store.TryConvertGmtestScroll(owner,packOperation,family,ScrollDirection.Pack,units,16,npc)),
                Task.Run(()=>store.TryConvertGmtestScroll(owner,packOperation,family,ScrollDirection.Pack,units.Reverse().ToArray(),16,npc)));
            scroll=Assert.Single(Assert.IsType<ScrollConversionReceipt>(results[0]).OutputIds);
            Assert.Equal(scroll,Assert.Single(Assert.IsType<ScrollConversionReceipt>(results[1]).OutputIds));
            Assert.Equal(rule.Output,Assert.Single(store.ReadInventory(owner)!).Template);
            Assert.Null(store.TryConvertGmtestScroll(owner,Guid.NewGuid(),family,ScrollDirection.Pack,units,16,npc));
            foreach(var input in units)
                Assert.Null(store.TryPickup(owner,input.ItemId,GmtestMaps.TrainingGround,16,(_,_)=>true));
            Guid[] fillers=Enumerable.Range(0,7).Select(_=>Create(GmtestItemTemplate.TestAccessory)).ToArray();
            Assert.Null(store.TryConvertGmtestScroll(owner,unpackOperation,family,ScrollDirection.Unpack,[new(scroll,0)],16,vip));
            Assert.Equal(8,store.ReadInventory(owner)!.Length);
            Assert.Contains(store.ReadInventory(owner)!,i=>i.ItemId==scroll && i.Revision==0 && i.Template==rule.Output);
            Assert.NotNull(store.TryMoveWarehouse(owner,fillers[0],0,true,16,16));
            unpacked=Assert.IsType<ScrollConversionReceipt>(store.TryConvertGmtestScroll(owner,unpackOperation,
                family,ScrollDirection.Unpack,[new(scroll,0)],16,vip)).OutputIds.ToArray();
            Assert.Equal(10,unpacked.Distinct().Count());
            Assert.DoesNotContain(scroll,unpacked);
            Assert.Empty(units.Select(u=>u.ItemId).Intersect(unpacked));
        }
        await using(var reopened=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            var inventory=reopened.ReadInventory(owner)!;
            Assert.Equal(16,inventory.Length);
            Assert.Equal(10,inventory.Count(i=>i.Template==rule.Input));
            Assert.Equal(unpacked.Order(),inventory.Where(i=>i.Template==rule.Input).Select(i=>i.ItemId).Order());
            Assert.Equal(unpacked,Assert.IsType<ScrollConversionReceipt>(reopened.TryConvertGmtestScroll(owner,unpackOperation,
                family,ScrollDirection.Unpack,[new(scroll,0)],16,vip)).OutputIds.ToArray());
            Assert.Null(reopened.TryConvertGmtestScroll(owner,Guid.NewGuid(),family,ScrollDirection.Unpack,[new(scroll,0)],16,vip));
        }
    }
}
