using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Gameplay.Items;
using ClassicEvolution.Economy;
using ClassicEvolution.Items.Postgres;
using ClassicEvolution.Handoff;
using ClassicEvolution.World;
using Npgsql;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed partial class BrowserLoginHttpTests
{
    [Fact]
    public void CombinedMarketRetainedSkillsReuseVitalsCooldownAndMapFence()
    {
        using var twinBytes=new MemoryStream(BuildSpawnFloorFixture(null,972u));
        using var marketBytes=new MemoryStream(BuildSpawnFloorFixture(null,384u));
        var twin=DMapFloor.Read(twinBytes);
        var market=DMapFloor.Read(marketBytes);
        var entry=TwinCityWorldEntryLoader.ValidatePortalForGmtest(twin,430,380);
        var arrival=TwinCityWorldEntryLoader.ValidateMarketTravelForGmtest(twin,market);
        var positions=new Dictionary<Guid,CharacterWorldPosition>();
        var clock=new RespawnTestClock();
        var interval=TimeSpan.FromSeconds(2);
        var cooldown=TimeSpan.FromSeconds(4);
        WorldSessionRegistry Create(TimeSpan? revive)=>new(entry,twin,true,true,
            testKillExperience:7,settleCombined:(_,_)=>throw new InvalidOperationException("Nonlethal test must not settle rewards."),
            clock:clock,testAttackInterval:interval,testReviveDelay:revive,
            testSkillCooldown:cooldown,testRetainedCureHp:1,testStigmaDuration:TimeSpan.FromSeconds(5),
            readPosition:id=>positions.GetValueOrDefault(id),savePosition:(id,pos)=>positions[id]=pos,
            marketTravelCollision:market,enableMarketHunting:true,enableMarketTestGuide:true);
        Assert.Throws<ArgumentException>(()=>Create(null));
        var world=Create(interval);
        Guid id=Guid.NewGuid();
        Assert.True(world.TryEnter(id,Guid.NewGuid(),out var lease));
        var monster=Assert.Single(world.GetViewport(lease)!.Entities,e=>e.Kind==WorldEntityKind.Monster);
        Assert.Null(world.TryTestRetainedCure(lease,true)); // full HP
        Assert.Null(world.TryTestRetainedStigma(lease,false)); // unauthorized
        Assert.True(world.TryMove(lease,"south",out lease));
        clock.Advance(interval);
        Assert.NotNull(world.TickTestMonsterAi());
        Assert.Equal(2,world.GetViewport(lease)!.PlayerVitals!.Health);
        Assert.Null(world.TryTestRetainedCure(lease,false));
        Assert.Equal(3,world.TryTestRetainedCure(lease,true)!.Health);
        Assert.Null(world.TryTestRetainedStigma(lease,true)); // shared cooldown
        clock.Advance(cooldown);
        Assert.True(world.TryTestRetainedStigma(lease,true)!.TestStigmaActive);
        Assert.Null(world.TryTestRetainedStigma(lease,true));
        Assert.Equal(2,world.TryTestMonsterHit(lease,monster.Id)!.Damage);
        Assert.True(world.Leave(lease));
        positions[id]=new(arrival.MapId,arrival.X,arrival.Y);
        Assert.True(world.TryEnter(id,Guid.NewGuid(),out var marketLease));
        Assert.Null(world.GetViewport(marketLease)!.PlayerVitals);
        Assert.Null(world.TryTestRetainedStigma(lease,true)); // stale lease
        clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Null(world.TryTestRetainedStigma(marketLease,true));
        Assert.Null(world.TryTestRetainedCure(marketLease,true));
        Assert.Null(world.TryTestMonsterHit(marketLease,monster.Id));
        Assert.Null(world.TickTestMonsterAi());
        Assert.True(world.Leave(marketLease));
        positions[id]=new(entry.MapId,entry.X,entry.Y);
        Assert.True(world.TryEnter(id,Guid.NewGuid(),out var returned));
        Assert.False(world.GetViewport(returned)!.PlayerVitals!.TestStigmaActive);
        Assert.NotNull(world.TryTestRetainedStigma(returned,true));
    }

    [Theory]
    [InlineData(ScrollFamily.Meteor,false)]
    [InlineData(ScrollFamily.DragonBall,false)]
    [InlineData(ScrollFamily.Meteor,true)]
    [InlineData(ScrollFamily.DragonBall,true)]
    [Trait("Category","RealDatabase")]
    public async Task ScrollConversionPreservesExactlyTenUnitsAndRollsBackWhenInventoryFull(ScrollFamily family,bool market)
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        var hasher=new Pbkdf2PasswordHasher();
        string suffix=Guid.NewGuid().ToString("N")[..12];
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        string login="scroll-"+suffix, password=Guid.NewGuid().ToString("N");
        string account=await accounts.CreateAsync(login,hasher.Hash(password));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        var startingClass = market && family == ScrollFamily.Meteor ? PlayableClass.WaterTaoist : PlayableClass.Trojan;
        Guid owner=(await characters.CreateAsync(account,"S"+suffix,startingClass))!.Id;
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
        // Reuse the exact durable outputs of the transaction test in an
        // authenticated network scenario; no new item issuance path.
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct=deadline.Token;
        await using var wireItems=await PostgresItemStore.OpenAsync(connection,"gmtest");
        var tickets=new HandoffTicketStore();
        var auth=new AuthenticationService(accounts,hasher,new RecordingAuditSink(),tickets,hasher.Hash("scroll-dummy"));
        using var bytes=new MemoryStream(BuildSpawnFloorFixture(null,market?384u:9u));
        var floor=DMapFloor.Read(bytes);
        WorldEntryLocation entry;
        string? localRoot=Environment.GetEnvironmentVariable("GMTEST_MARKET_CLIENT_ROOT");
        if(market && !string.IsNullOrEmpty(localRoot))
            entry=TwinCityWorldEntryLoader.LoadVerifiedMarket5517Client(localRoot,out floor);
        else
            entry=market?TwinCityWorldEntryLoader.ValidateMarketForGmtest(floor):TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor,4,4);
        uint npcId=market?TwinCityWorldEntryLoader.MarketScrollNpcId:1u;
        WorldSessionRegistry CreateWorld()=>new(entry,floor,
            enableTestEntities:!market,enableTestCombat:!market,
            createTestDrop:market?null:wireItems.TryCreateDrop,enableMarketScrollNpc:market);
        var world=CreateWorld();
        int port=FindAvailablePort();
        await using var host=await BrowserLoginHost.StartAsync(port,auth,tickets,characters,worldRegistry:world,
            items:wireItems,testInventoryCapacity:16,testScrollConversion:true);
        using var http=new HttpClient {BaseAddress=new Uri($"http://127.0.0.1:{port}")};
        using var loginResult=await http.PostAsJsonAsync("/api/login",new{login,password},ct);
        Assert.Equal(HttpStatusCode.OK,loginResult.StatusCode);
        using var token=JsonDocument.Parse(await loginResult.Content.ReadAsStringAsync(ct));
        using var socket=await ConnectSocketAsync(port,ct);
        await SendTokenAsync(socket,token.RootElement.GetProperty("handoffToken").GetString()!,ct);
        using(var connected=await ReceiveJsonAsync(socket,ct))
            Assert.Equal("Connected",connected.RootElement.GetProperty("status").GetString());
        async Task<JsonElement> Command(object command,string status)
        {
            await SendJsonAsync(socket,command,ct);
            using var reply=await ReceiveJsonAsync(socket,ct);
            Assert.Equal(status,reply.RootElement.GetProperty("status").GetString());
            return reply.RootElement.Clone();
        }
        await Command(new{action="selectCharacter",characterId=owner},"CharacterSelected");
        var entered=await Command(new{action="enterWorld"},"WorldEntered");
        Assert.Equal(entry.MapId,entered.GetProperty("mapId").GetUInt32());
        if(market)
        {
            Assert.False(GmtestMaps.SupportsGroundItems(entry.MapId));
            await Command(new{action="interactNpc",entityId=npcId},"NpcInteractionDenied");
            await Command(new{action="interactNpc",entityId=1},"NpcInteractionDenied");
            await Command(new{action="attackMonster",entityId=2},"MonsterAttackDenied");
            Assert.Empty((await Command(new{action="listGroundDrops"},"GroundDrops")).GetProperty("drops").EnumerateArray());
        }
        var inv=await Command(new{action="listInventory"},"Inventory");
        Assert.True(inv.GetProperty("scrollConversionEnabled").GetBoolean());
        var inputs=unpacked.Select(id=>new{itemId=id,revision=0}).ToArray();
        var pack=new{action="convertScroll",operationId=Guid.NewGuid(),family=family.ToString(),direction="Pack",inputs};
        await Command(pack,"ScrollConversionDenied");
        await Command(new{action="move",direction="east"},"WorldMoved");
        var dialog=await Command(new{action="interactNpc",entityId=npcId},"NpcDialogue");
        Assert.True(dialog.GetProperty("scrollConversionAvailable").GetBoolean());
        if(market)
        {
            Assert.Equal("Millionaire Lee",dialog.GetProperty("title").GetString());
            await Command(new{action="interactNpc",entityId=1},"NpcInteractionDenied");
            await Command(pack,"ScrollConversionDenied");
            await Command(new{action="interactNpc",entityId=npcId},"NpcDialogue");
        }
        await Command(new{action="convertScroll",operationId=Guid.NewGuid(),family=family.ToString(),direction="Pack",inputs,vip=3},"ScrollConversionDenied");
        await Command(new{action="closeNpc"},"NpcClosed");
        await Command(pack,"ScrollConversionDenied");
        await Command(new{action="interactNpc",entityId=npcId},"NpcDialogue");
        await Command(new{action="move",direction="west"},"WorldMoved");
        await Command(pack,"ScrollConversionDenied");
        await Command(new{action="move",direction="east"},"WorldMoved");
        await Command(new{action="interactNpc",entityId=npcId},"NpcDialogue");
        var packed=await Command(pack,"ScrollConverted");
        Guid packedId=Assert.Single(packed.GetProperty("outputIds").EnumerateArray()).GetGuid();
        Assert.Equal(packedId,Assert.Single((await Command(pack,"ScrollConverted")).GetProperty("outputIds").EnumerateArray()).GetGuid());
        Assert.Equal(7,wireItems.ReadInventory(owner)!.Length);
        var unpack=new{action="convertScroll",operationId=Guid.NewGuid(),family=family.ToString(),direction="Unpack",
            inputs=new[]{new{itemId=packedId,revision=0}}};
        var restored=await Command(unpack,"ScrollConverted");
        Assert.Equal(10,restored.GetProperty("outputIds").GetArrayLength());
        Assert.Equal(16,wireItems.ReadInventory(owner)!.Length);
        Assert.Equal(10,wireItems.ReadInventory(owner)!.Count(i=>i.Template==rule.Input));
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);

        // Reuse the exact wire outputs and the existing Chrome probe. No
        // additional seed, transaction or gameplay path is introduced.
        if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN")))
        {
            var before=wireItems.ReadInventory(owner)!;
            var beforeUnits=before.Where(i=>i.Template==rule.Input).Select(i=>i.ItemId).ToArray();
            var unchanged=before.Where(i=>i.Template!=rule.Input).OrderBy(i=>i.ItemId).ToArray();
            var uiWorld=CreateWorld();
            int uiPort=FindAvailablePort();
            await using var uiHost=await BrowserLoginHost.StartAsync(uiPort,auth,tickets,characters,worldRegistry:uiWorld,
                items:wireItems,testInventoryCapacity:16,testScrollConversion:true);
            string workspace=Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")
                ?? throw new InvalidOperationException("Browser probe workspace required.");
            var start=new System.Diagnostics.ProcessStartInfo("node")
            {
                UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true
            };
            start.ArgumentList.Add(Path.Combine(workspace,"tests","ClassicEvolution.Accounts.Tests","npc-browser-probe.cjs"));
            start.Environment["CQ_SCROLL_URL"]=$"http://127.0.0.1:{uiPort}/login";
            start.Environment["CQ_SCROLL_LOGIN"]=login;
            start.Environment["CQ_SCROLL_PASSWORD"]=password;
            start.Environment["CQ_SCROLL_FAMILY"]=family.ToString();
            start.Environment["CQ_SCROLL_MARKET"]=market?"1":"0";
            using var browser=System.Diagnostics.Process.Start(start) ?? throw new InvalidOperationException("Browser probe did not start.");
            var stdout=browser.StandardOutput.ReadToEndAsync();
            var stderr=browser.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(75));
            try { await browser.WaitForExitAsync(timeout.Token); }
            finally { if(!browser.HasExited) browser.Kill(entireProcessTree:true); }
            string output=await stdout, errors=await stderr;
            Assert.True(browser.ExitCode==0,"Chrome scroll conversion probe failed: "+errors);
            Assert.Contains("SCROLL_CHROME_PASS "+family+(market?" Market":" Guide"),output);
            await using var reopened=await PostgresItemStore.OpenAsync(connection,"gmtest");
            var after=reopened.ReadInventory(owner)!;
            Assert.Equal(16,after.Length);
            Assert.Equal(10,after.Count(i=>i.Template==rule.Input));
            Assert.Empty(after.Select(i=>i.ItemId).Intersect(beforeUnits));
            Assert.Equal(unchanged,after.Where(i=>i.Template!=rule.Input).OrderBy(i=>i.ItemId).ToArray());
        }

        // Reuse the already verified Meteor inventory for a complete two-map
        // route, rather than introduce another item issuance or balance path.
        if(market && family==ScrollFamily.Meteor)
        {
            using var twinBytes=new MemoryStream(BuildSpawnFloorFixture(null,972u));
            using var marketBytes=new MemoryStream(BuildSpawnFloorFixture(null,384u));
            var twinFloor=DMapFloor.Read(twinBytes);
            var marketFloor=DMapFloor.Read(marketBytes);
            var twinEntry=TwinCityWorldEntryLoader.ValidatePortalForGmtest(twinFloor,430,380);
            if(!string.IsNullOrEmpty(localRoot))
            {
                twinEntry=TwinCityWorldEntryLoader.LoadVerified5517Client(localRoot,out twinFloor);
                _=TwinCityWorldEntryLoader.LoadVerifiedMarket5517Client(localRoot,out marketFloor);
            }
            var arrival=TwinCityWorldEntryLoader.ValidateMarketTravelForGmtest(twinFloor,marketFloor);
            static (string[] Steps,(int X,int Y) End) Route(DMapFloor floor,(int X,int Y) from,(int X,int Y) npc)
            {
                var queue=new Queue<(int X,int Y)>();
                var previous=new Dictionary<(int X,int Y),((int X,int Y) Parent,string Direction)>{{from,(from,"")}};
                queue.Enqueue(from);
                while(queue.TryDequeue(out var p))
                {
                    if(Math.Abs(p.X-npc.X)+Math.Abs(p.Y-npc.Y)<=1 && floor.Elevation(p.X,p.Y)==floor.Elevation(npc.X,npc.Y))
                    {
                        var end=p;
                        var steps=new List<string>();
                        while(p!=from){var prev=previous[p];steps.Add(prev.Direction);p=prev.Parent;}
                        steps.Reverse();
                        return (steps.ToArray(),end);
                    }
                    foreach(var (dx,dy,direction) in new (int,int,string)[]{(1,0,"east"),(-1,0,"west"),(0,1,"south"),(0,-1,"north")})
                    {
                        var next=(X:p.X+dx,Y:p.Y+dy);
                        if(floor.IsTileAccessible(next.X,next.Y) && floor.Elevation(next.X,next.Y)==floor.Elevation(p.X,p.Y)
                            && previous.TryAdd(next,(p,direction))) queue.Enqueue(next);
                    }
                }
                throw new InvalidDataException("No walkable NPC route.");
            }
            var conductress=Route(twinFloor,(twinEntry.X,twinEntry.Y),(435,440));
            var lee=Route(marketFloor,(arrival.X,arrival.Y),(182,183));
            var controller=Route(marketFloor,lee.End,(215,220));
            characters.SaveGmtestPosition(owner,new(1002,twinEntry.X,twinEntry.Y));
            WorldSessionRegistry TravelWorld()=>new(twinEntry,twinFloor,
                readPosition:characters.ReadGmtestPosition,savePosition:characters.SaveGmtestPosition,
                marketTravelCollision:marketFloor);
            var travelWorld=TravelWorld();
            // World-level stale-lease and wrong-map checks before the network/UI acceptance.
            Assert.True(travelWorld.TryEnter(owner,Guid.NewGuid(),out var initial));
            Assert.False(travelWorld.TryTravelNpc(initial,10050,out _));
            var current=initial!;
            foreach(string direction in conductress.Steps)
            {
                Assert.True(travelWorld.TryMove(current,direction,out var next));
                current=next!;
            }
            Assert.False(travelWorld.TryTravelNpc(current,45,out _));
            Assert.True(travelWorld.TryTravelNpc(current,10050,out var crossed));
            Assert.Equal(1036u,crossed!.MapId);
            Assert.NotEqual(current.LeaseId,crossed.LeaseId);
            Assert.False(travelWorld.TryMove(current,"east",out _));
            Assert.False(travelWorld.TryTravelNpc(current,10050,out _));
            Assert.Equal(new CharacterWorldPosition(1036,211,196),characters.ReadGmtestPosition(owner));
            // A fresh World owner simulates a restart. No duplicate writer.
            travelWorld=TravelWorld();
            Assert.True(travelWorld.TryEnter(owner,Guid.NewGuid(),out var resumed));
            Assert.Equal(1036u,resumed!.MapId);
            Assert.Equal(211,resumed.X); Assert.Equal(196,resumed.Y);
            // Use a new independent host/lease and the exact current inventory.
            characters.SaveGmtestPosition(owner,new(1002,twinEntry.X,twinEntry.Y));
            int travelPort=FindAvailablePort();
            await using var travelHost=await BrowserLoginHost.StartAsync(travelPort,auth,tickets,characters,
                worldRegistry:TravelWorld(),items:wireItems,testInventoryCapacity:16,testScrollConversion:true);
            using var travelDeadline=new CancellationTokenSource(TimeSpan.FromSeconds(90));
            var travelCt=travelDeadline.Token;
            using var travelHttp=new HttpClient{BaseAddress=new Uri($"http://127.0.0.1:{travelPort}")};
            using var travelLogin=await travelHttp.PostAsJsonAsync("/api/login",new{login,password},travelCt);
            Assert.Equal(HttpStatusCode.OK,travelLogin.StatusCode);
            using var travelToken=JsonDocument.Parse(await travelLogin.Content.ReadAsStringAsync(travelCt));
            using var travelSocket=await ConnectSocketAsync(travelPort,travelCt);
            await SendTokenAsync(travelSocket,travelToken.RootElement.GetProperty("handoffToken").GetString()!,travelCt);
            using(var connected=await ReceiveJsonAsync(travelSocket,travelCt))
                Assert.Equal("Connected",connected.RootElement.GetProperty("status").GetString());
            async Task<JsonElement> TravelCommand(object command,string status)
            {
                await SendJsonAsync(travelSocket,command,travelCt);
                using var reply=await ReceiveJsonAsync(travelSocket,travelCt);
                Assert.Equal(status,reply.RootElement.GetProperty("status").GetString());
                return reply.RootElement.Clone();
            }
            await TravelCommand(new{action="selectCharacter",characterId=owner},"CharacterSelected");
            Assert.Equal(1002u,(await TravelCommand(new{action="enterWorld"},"WorldEntered")).GetProperty("mapId").GetUInt32());
            await TravelCommand(new{action="travelNpc"},"Error");
            foreach(var direction in conductress.Steps) await TravelCommand(new{action="move",direction},"WorldMoved");
            Assert.Equal("Market",(await TravelCommand(new{action="interactNpc",entityId=10050},"NpcDialogue")).GetProperty("travelDestination").GetString());
            await TravelCommand(new{action="closeNpc"},"NpcClosed");
            await TravelCommand(new{action="travelNpc"},"Error");
            await TravelCommand(new{action="interactNpc",entityId=10050},"NpcDialogue");
            await TravelCommand(new{action="travelNpc",mapId=1036,x=1,y=1},"Error");
            await TravelCommand(new{action="interactNpc",entityId=10050},"NpcDialogue");
            await TravelCommand(new{action="move",direction="invalid"},"Error");
            await TravelCommand(new{action="travelNpc"},"Error");
            await TravelCommand(new{action="interactNpc",entityId=10050},"NpcDialogue");
            var marketEntry=await TravelCommand(new{action="travelNpc"},"WorldTraveled");
            Assert.Equal(1036u,marketEntry.GetProperty("mapId").GetUInt32());
            Assert.Equal(new CharacterWorldPosition(1036,211,196),characters.ReadGmtestPosition(owner));
            await TravelCommand(new{action="travelNpc"},"Error");
            await TravelCommand(new{action="interactNpc",entityId=10050},"NpcInteractionDenied");
            foreach(var direction in lee.Steps) await TravelCommand(new{action="move",direction},"WorldMoved");
            var leeDialog=await TravelCommand(new{action="interactNpc",entityId=5004},"NpcDialogue");
            Assert.True(leeDialog.GetProperty("scrollConversionAvailable").GetBoolean());
            await TravelCommand(new{action="travelNpc"},"Error");
            await TravelCommand(new{action="interactNpc",entityId=5004},"NpcDialogue");
            var travelBefore=wireItems.ReadInventory(owner)!;
            var travelPack=await TravelCommand(new{action="convertScroll",operationId=Guid.NewGuid(),family="Meteor",direction="Pack",
                inputs=travelBefore.Where(i=>i.Template==rule.Input).Select(i=>new{itemId=i.ItemId,revision=i.Revision}).ToArray()},"ScrollConverted");
            var travelScroll=Assert.Single(travelPack.GetProperty("outputIds").EnumerateArray()).GetGuid();
            await TravelCommand(new{action="convertScroll",operationId=Guid.NewGuid(),family="Meteor",direction="Unpack",
                inputs=new[]{new{itemId=travelScroll,revision=0}}},"ScrollConverted");
            Assert.Equal(16,wireItems.ReadInventory(owner)!.Length);
            foreach(var direction in controller.Steps) await TravelCommand(new{action="move",direction},"WorldMoved");
            var returnDialog=await TravelCommand(new{action="interactNpc",entityId=45},"NpcDialogue");
            Assert.Equal("Twin City",returnDialog.GetProperty("travelDestination").GetString());
            Assert.False(returnDialog.GetProperty("scrollConversionAvailable").GetBoolean());
            var returned=await TravelCommand(new{action="travelNpc"},"WorldTraveled");
            Assert.Equal(1002u,returned.GetProperty("mapId").GetUInt32());
            Assert.Equal(new CharacterWorldPosition(1002,429,378),characters.ReadGmtestPosition(owner));
            await travelSocket.CloseAsync(WebSocketCloseStatus.NormalClosure,"travel complete",travelCt);
            if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN")))
            {
                // The previous network-only travel test remains unchanged.
                // Free one fixture slot via the existing owner for a real kill drop.
                var filler=wireItems.ReadInventory(owner)!.First(i=>i.Template!=rule.Input);
                Assert.NotNull(wireItems.TryMoveWarehouse(owner,filler.ItemId,filler.Revision,true,16,16));
                var beforeHunt=wireItems.ReadInventory(owner)!;
                Assert.Equal(15,beforeHunt.Length);
                await using var huntSilver=await PostgresSilverLedger.OpenAsync(connection,"gmtest");
                characters.SaveGmtestPosition(owner,new(1002,twinEntry.X,twinEntry.Y));
                WorldSessionRegistry HuntWorld()=>new(twinEntry,twinFloor,
                    enableTestEntities:true,enableTestCombat:true,testKillExperience:7,
                    testRespawnDelay:TimeSpan.FromSeconds(2),testSkillCooldown:TimeSpan.FromSeconds(1),
                    settleCombined:(intent,amount)=>wireItems.TrySettleCombined(intent,tx=>
                        characters.ApplyGmtestProgress(tx,intent.GrantId,intent.CharacterId,amount,[10]),
                        tx=>huntSilver.ApplyCredit(tx,intent.GrantId,intent.CharacterId,11)),
                    readPosition:characters.ReadGmtestPosition,savePosition:characters.SaveGmtestPosition,
                    testJumpRadius:3,testJumpCooldown:TimeSpan.FromMilliseconds(100),
                    marketTravelCollision:marketFloor,enableMarketHunting:true,enableMarketTestGuide:true);
                var hunting=HuntWorld();
                // Market must reject an alive Twin City monster and any
                // pickup before calling the enabled combined item owner.
                characters.SaveGmtestPosition(owner,new(1036,211,196));
                Assert.True(hunting.TryEnter(owner,Guid.NewGuid(),out var marketLease));
                Assert.Null(hunting.TryTestMonsterHit(marketLease,2));
                Assert.Null(hunting.TryTestSkill(marketLease,2));
                Assert.Null(hunting.TryTestPickup(marketLease,Guid.NewGuid(),(_,_,_,_)=>throw new InvalidOperationException("Market must not invoke pickup")));
                Assert.True(hunting.Leave(marketLease));
                characters.SaveGmtestPosition(owner,new(1002,twinEntry.X,twinEntry.Y));
                Assert.True(hunting.TryEnter(owner,Guid.NewGuid(),out var huntEntry));
                var monster=Assert.Single(hunting.GetViewport(huntEntry)!.Entities,e=>e.Kind==WorldEntityKind.Monster);
                var guide=Assert.Single(hunting.GetViewport(huntEntry)!.Entities,e=>e.Id==1);
                var huntRoute=Route(twinFloor,(twinEntry.X,twinEntry.Y),(monster.X,monster.Y));
                Assert.True(hunting.Leave(huntEntry));
                var reverse=huntRoute.Steps.Reverse().Select(d=>d switch {"east"=>"west","west"=>"east","north"=>"south",_=>"north"}).ToArray();
                var secondHunt=Route(twinFloor,(429,378),(monster.X,monster.Y));
                var secondReturn=secondHunt.Steps.Reverse().Select(d=>d switch {"east"=>"west","west"=>"east","north"=>"south",_=>"north"}).ToArray();
                int huntPort=FindAvailablePort();
                await using var huntHost=await BrowserLoginHost.StartAsync(huntPort,auth,tickets,characters,
                    worldRegistry:hunting,items:wireItems,testInventoryCapacity:16,testScrollConversion:true,
                    silverLedger:huntSilver,testEquipment:true,testTrade:true,warehouseCapacity:3,
                    testShopPrice:5,testSellPrice:2,testCompositionThreshold:1,
                    testReborn:true,testNpcReborn:true,rebornEquipmentStore:wireItems,
                    rebornEquipmentCapacity:16,testRebornSkillRetention:true,enableTaoistTraining:true);
                string workspace=Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")??throw new InvalidOperationException("Browser probe workspace required.");
                var start=new System.Diagnostics.ProcessStartInfo("node"){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
                start.ArgumentList.Add(Path.Combine(workspace,"tests","ClassicEvolution.Accounts.Tests","npc-browser-probe.cjs"));
                start.Environment["CQ_SCROLL_URL"]=$"http://127.0.0.1:{huntPort}/login";
                start.Environment["CQ_SCROLL_LOGIN"]=login;
                start.Environment["CQ_SCROLL_PASSWORD"]=password;
                start.Environment["CQ_SCROLL_FAMILY"]="Meteor";
                start.Environment["CQ_SCROLL_MARKET"]="1";
                start.Environment["CQ_SCROLL_HUNT_EQUIPMENT"]="1";
                start.Environment["CQ_SCROLL_TRAVEL_ROUTES"]=JsonSerializer.Serialize(new
                {
                    toConductress=conductress.Steps,toLee=lee.Steps,toController=controller.Steps,
                    toMonster=huntRoute.Steps,fromMonster=reverse,
                    returnToMonster=secondHunt.Steps,fromSecondMonster=secondReturn
                });
                using var browser=System.Diagnostics.Process.Start(start)??throw new InvalidOperationException("Browser probe did not start.");
                var stdout=browser.StandardOutput.ReadToEndAsync();var stderr=browser.StandardError.ReadToEndAsync();
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(150));
                try{await browser.WaitForExitAsync(timeout.Token);}finally{if(!browser.HasExited)browser.Kill(entireProcessTree:true);}
                string output=await stdout,errors=await stderr;
                Assert.True(browser.ExitCode==0,"Chrome Market travel failed: "+errors);
                Assert.Contains("MARKET_HUNT_TRAVEL_CHROME_PASS",output);
                Assert.Equal(new CharacterWorldPosition(1002,429,378),characters.ReadGmtestPosition(owner));
                var progressed=Assert.IsType<GameCharacter>(await characters.SelectAsync(account,owner));
                Assert.Equal((2,4L),(progressed.Level,progressed.Experience));
                Assert.Equal(22L,huntSilver.ReadBalance(owner));
                await using var reopenedItems=await PostgresItemStore.OpenAsync(connection,"gmtest");
                var afterHunt=reopenedItems.ReadInventory(owner)!;
                Assert.Equal(16,afterHunt.Length);
                Assert.Equal(10,afterHunt.Count(i=>i.Template==rule.Input));
                var preserved=beforeHunt.Where(i=>i.Template!=rule.Input).Select(i=>i.ItemId).ToArray();
                Assert.All(preserved,id=>Assert.Contains(afterHunt,i=>i.ItemId==id));
                var secondLoot=Assert.Single(afterHunt,i=>i.Template!=rule.Input && !preserved.Contains(i.ItemId));
                var equipped=Assert.Single(reopenedItems.ReadEquipment(owner)!);
                Assert.True(equipped.Equipped);
                Assert.Equal(1L,equipped.Revision);
                Assert.NotEqual(secondLoot.ItemId,equipped.ItemId);
                Assert.DoesNotContain(equipped.ItemId,afterHunt.Select(i=>i.ItemId));
                Assert.Empty(afterHunt.Select(i=>i.ItemId).Intersect(beforeHunt.Where(i=>i.Template==rule.Input).Select(i=>i.ItemId)));

                // Reuse the same realm and second earned item for consented trade.
                string peerLogin="market-trade-"+suffix;
                string peerAccount=await accounts.CreateAsync(peerLogin,hasher.Hash(password));
                Guid peerId=(await characters.CreateAsync(peerAccount,"T"+suffix,PlayableClass.Archer))!.Id;
                characters.SaveGmtestPosition(peerId,new(1036,211,196));
                using var tradeDeadline=new CancellationTokenSource(TimeSpan.FromSeconds(60));
                var tradeCt=tradeDeadline.Token;
                using var huntHttp=new HttpClient{BaseAddress=new Uri($"http://127.0.0.1:{huntPort}")};
                async Task<JsonElement> TradeCommand(ClientWebSocket wire,object command,string status)
                {
                    await SendJsonAsync(wire,command,tradeCt);
                    using var reply=await ReceiveJsonAsync(wire,tradeCt);
                    Assert.Equal(status,reply.RootElement.GetProperty("status").GetString());
                    return reply.RootElement.Clone();
                }
                async Task<ClientWebSocket> OpenTradeSession(string loginName,Guid characterId,uint expectedMap)
                {
                    using var reply=await huntHttp.PostAsJsonAsync("/api/login",new{login=loginName,password},tradeCt);
                    Assert.Equal(HttpStatusCode.OK,reply.StatusCode);
                    using var token=JsonDocument.Parse(await reply.Content.ReadAsStringAsync(tradeCt));
                    var wire=await ConnectSocketAsync(huntPort,tradeCt);
                    try
                    {
                        await SendTokenAsync(wire,token.RootElement.GetProperty("handoffToken").GetString()!,tradeCt);
                        using var connected=await ReceiveJsonAsync(wire,tradeCt);
                        Assert.Equal("Connected",connected.RootElement.GetProperty("status").GetString());
                        await TradeCommand(wire,new{action="selectCharacter",characterId},"CharacterSelected");
                        Assert.Equal(expectedMap,(await TradeCommand(wire,new{action="enterWorld"},"WorldEntered")).GetProperty("mapId").GetUInt32());
                        return wire;
                    }
                    catch { wire.Dispose(); throw; }
                }
                using var firstSession=await OpenTradeSession(login,owner,1002);
                var purchase=new{action="buyTestToken",requestId=Guid.NewGuid()};
                await TradeCommand(firstSession,purchase,"ShopDenied");
                await TradeCommand(firstSession,new{action="listWarehouse"},"WarehouseDenied");
                await TradeCommand(firstSession,new{action="testJump",x=435,y=378},"Error");
                Assert.Equal(new CharacterWorldPosition(1002,429,378),characters.ReadGmtestPosition(owner));
                await TradeCommand(firstSession,new{action="testJump",x=430,y=378},"WorldJumped");
                Assert.Equal(new CharacterWorldPosition(1002,430,378),characters.ReadGmtestPosition(owner));
                var guideRoute=Route(twinFloor,(430,378),(guide.X,guide.Y));
                foreach(string direction in guideRoute.Steps)
                    await TradeCommand(firstSession,new{action="move",direction},"WorldMoved");
                var initialWarehouse=await TradeCommand(firstSession,new{action="listWarehouse"},"Warehouse");
                Assert.Equal(2,initialWarehouse.GetProperty("items").GetArrayLength());
                await TradeCommand(firstSession,purchase,"ShopDenied");
                Assert.Equal(22L,huntSilver.ReadBalance(owner));
                var deposit=new{action="depositWarehouse",itemId=secondLoot.ItemId,revision=secondLoot.Revision};
                var deposited=await TradeCommand(firstSession,deposit,"ItemDeposited");
                var depositReplay=await TradeCommand(firstSession,deposit,"ItemDeposited");
                Assert.Equal(deposited.GetProperty("item").GetProperty("revision").GetInt64(),
                    depositReplay.GetProperty("item").GetProperty("revision").GetInt64());
                var saleItem=afterHunt.First(i=>preserved.Contains(i.ItemId));
                await TradeCommand(firstSession,new{action="depositWarehouse",itemId=saleItem.ItemId,revision=saleItem.Revision},"WarehouseDenied");
                Assert.DoesNotContain(reopenedItems.ReadInventory(owner)!,i=>i.ItemId==secondLoot.ItemId);
                await firstSession.CloseAsync(WebSocketCloseStatus.NormalClosure,"reconnect to warehouse",tradeCt);

                using var hunter=await OpenTradeSession(login,owner,1002);
                var warehouse=await TradeCommand(hunter,new{action="listWarehouse"},"Warehouse");
                Assert.Equal(3,warehouse.GetProperty("items").GetArrayLength());
                var stored=Assert.Single(warehouse.GetProperty("items").EnumerateArray(),i=>i.GetProperty("id").GetGuid()==secondLoot.ItemId);
                var withdraw=new{action="withdrawWarehouse",itemId=secondLoot.ItemId,revision=stored.GetProperty("revision").GetInt64()};
                var bought=await TradeCommand(hunter,purchase,"ShopPurchased");
                Guid donorId=bought.GetProperty("itemId").GetGuid();
                Assert.Equal(donorId,(await TradeCommand(hunter,purchase,"ShopPurchased")).GetProperty("itemId").GetGuid());
                Assert.Equal(17L,huntSilver.ReadBalance(owner));
                await TradeCommand(hunter,withdraw,"WarehouseDenied");
                var sale=new{action="sellTestToken",itemId=saleItem.ItemId,revision=saleItem.Revision,requestId=Guid.NewGuid()};
                await TradeCommand(hunter,sale,"ShopSold");
                await TradeCommand(hunter,sale,"ShopSold");
                Assert.Equal(19L,huntSilver.ReadBalance(owner));
                var withdrawn=await TradeCommand(hunter,withdraw,"ItemWithdrawn");
                Assert.Equal(secondLoot.ItemId,withdrawn.GetProperty("item").GetProperty("id").GetGuid());
                var target=Assert.Single(reopenedItems.ReadInventory(owner)!,i=>i.ItemId==secondLoot.ItemId);
                var donor=Assert.Single(reopenedItems.ReadInventory(owner)!,i=>i.ItemId==donorId);
                var donors=new[]{new{itemId=donorId,revision=donor.Revision}};
                Guid operation=Guid.NewGuid();
                await TradeCommand(hunter,new{action="composeTestItem",operationId=operation,itemId=target.ItemId,
                    revision=target.Revision,donors,plus=9},"CompositionDenied");
                var compose=new{action="composeTestItem",operationId=operation,itemId=target.ItemId,revision=target.Revision,donors};
                var composed=await TradeCommand(hunter,compose,"ItemComposed");
                Assert.Equal(1,composed.GetProperty("plus").GetInt32());
                long composedRevision=composed.GetProperty("revision").GetInt64();
                Assert.Equal(composedRevision,(await TradeCommand(hunter,compose,"ItemComposed")).GetProperty("revision").GetInt64());
                Assert.DoesNotContain(reopenedItems.ReadInventory(owner)!,i=>i.ItemId==donorId);
                Assert.DoesNotContain(reopenedItems.ReadWarehouse(owner)!,i=>i.ItemId==target.ItemId);
                using var peer=await OpenTradeSession(peerLogin,peerId,1036);
                await TradeCommand(peer,new{action="testJump",x=212,y=196},"WorldJumped");
                Assert.Equal(new CharacterWorldPosition(1036,212,196),characters.ReadGmtestPosition(peerId));
                await TradeCommand(peer,new{action="listWarehouse"},"WarehouseDenied");
                var offer=new{action="offerTrade",recipientId=peerId,itemId=secondLoot.ItemId,revision=composedRevision};
                await TradeCommand(hunter,offer,"TradeDenied");
                await TradeCommand(peer,new{action="leaveWorld"},"WorldLeft");
                characters.SaveGmtestPosition(peerId,characters.ReadGmtestPosition(owner)!);
                await TradeCommand(peer,new{action="enterWorld"},"WorldEntered");
                await TradeCommand(peer,new{action="buyTestToken",requestId=Guid.NewGuid()},"ShopDenied");
                Assert.Equal(0L,huntSilver.ReadBalance(peerId));
                var offered=await TradeCommand(hunter,offer,"TradeOffered");
                Guid offerId=offered.GetProperty("offer").GetProperty("id").GetGuid();
                Assert.Empty(reopenedItems.ReadInventory(peerId)!);
                var accept=new{action="acceptTrade",senderId=owner,offerId};
                await TradeCommand(peer,accept,"TradeAccepted");
                await peer.CloseAsync(WebSocketCloseStatus.NormalClosure,"trade complete",tradeCt);
                using var reconnectedPeer=await OpenTradeSession(peerLogin,peerId,1002);
                var recipientInventory=await TradeCommand(reconnectedPeer,new{action="listInventory"},"Inventory");
                var received=Assert.Single(recipientInventory.GetProperty("items").EnumerateArray());
                Assert.Equal(secondLoot.ItemId,received.GetProperty("id").GetGuid());
                Assert.Equal(composedRevision+1,received.GetProperty("revision").GetInt64());
                Assert.Equal(1,received.GetProperty("plus").GetInt32());
                Assert.DoesNotContain(secondLoot.ItemId,reopenedItems.ReadInventory(owner)!.Select(i=>i.ItemId));
                Assert.Equal(equipped.ItemId,Assert.Single(reopenedItems.ReadEquipment(owner)!).ItemId);
                var reborn=new{action="executeTestReborn",expectedRebirths=0,chosenClass="Ninja"};
                await TradeCommand(hunter,new{action="interactNpc",entityId=1},"NpcDialogue");
                await TradeCommand(hunter,reborn,"RebornDenied");
                Assert.Equal(equipped.ItemId,Assert.Single(reopenedItems.ReadEquipment(owner)!).ItemId);
                // Reach the already-approved first Water Taoist prerequisite in the
                // disposable test database without grinding or enabling production rates.
                await using(var db=new NpgsqlConnection(connection))
                {
                    await db.OpenAsync(tradeCt);
                    await using var seed=new NpgsqlCommand("UPDATE characters SET level=110 WHERE realm_id='gmtest' AND character_id=$1",db);
                    seed.Parameters.AddWithValue(owner);
                    Assert.Equal(1,await seed.ExecuteNonQueryAsync(tradeCt));
                    await using var skills=new NpgsqlCommand("""
                        INSERT INTO gmtest_reborn_skill_state(realm_id,character_id,skill_name)
                        SELECT 'gmtest',$1,skill FROM unnest(ARRAY['Cure','HealingRain','Stigma']) AS skill
                        """,db);
                    skills.Parameters.AddWithValue(owner);
                    Assert.Equal(3,await skills.ExecuteNonQueryAsync(tradeCt));
                }
                await TradeCommand(hunter,new{action="interactNpc",entityId=1},"NpcDialogue");
                var rebornResult=await TradeCommand(hunter,reborn,"RebornCompleted");
                Assert.True(rebornResult.GetProperty("worldLeft").GetBoolean());
                Assert.Empty(reopenedItems.ReadEquipment(owner)!);
                var returnedEquipment=Assert.Single(reopenedItems.ReadInventory(owner)!,i=>i.ItemId==equipped.ItemId);
                Assert.Equal(equipped.Revision+1,returnedEquipment.Revision);
                await hunter.CloseAsync(WebSocketCloseStatus.NormalClosure,"reborn complete",tradeCt);
                using var rebornSession=await OpenTradeSession(login,owner,1002);
                var retained=await TradeCommand(rebornSession,new{action="listTestRebornSkills"},"RebornSkills");
                Assert.Equal(3,retained.GetProperty("skills").GetArrayLength());
                var retainedByName=retained.GetProperty("skills").EnumerateArray().ToDictionary(
                    skill=>skill.GetProperty("skill").GetString()!,skill=>skill.GetProperty("retained").GetBoolean());
                Assert.True(retainedByName["Cure"]);
                Assert.True(retainedByName["Stigma"]);
                Assert.False(retainedByName["HealingRain"]);
                var rebornCharacter=Assert.IsType<GameCharacter>(await characters.SelectAsync(account,owner));
                Assert.Equal((PlayableClass.Ninja,15,0L,1),
                    (rebornCharacter.Class,rebornCharacter.Level,rebornCharacter.Experience,rebornCharacter.CompletedRebirths));
                Assert.Equal(19L,huntSilver.ReadBalance(owner));
                await rebornSession.CloseAsync(WebSocketCloseStatus.NormalClosure,"integrated gameplay complete",tradeCt);
                await reconnectedPeer.CloseAsync(WebSocketCloseStatus.NormalClosure,"trade complete",tradeCt);
            }
        }
    }
}
