using OpenConquer.Client.UI.Hud.Rendering;
using OpenConquer.Client.World;
using OpenConquer.Client.UI.Hud.ActionButtons;
using OpenConquer.Rendering.OpenGL;
using OpenConquer.Platform.Geometry;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using OpenConquer.Client.Startup.Catalog;
using OpenConquer.Client.Startup.LoginFlow;
using OpenConquer.Client.UI.Login;
using OpenConquer.Client.UI.Login.Account;
using OpenConquer.Client.UI.Login.Controls;
using OpenConquer.Client.UI.Login.Credentials;
using OpenConquer.Client.UI.Login.Stage;
using OpenConquer.Client.UI.Login.Status;
using OpenConquer.Content;
using OpenConquer.Content.Login;
using OpenConquer.Platform.Windowing.Desktop;
using OpenConquer.Rendering.Presentation;

int checks = 0;
void Check(bool ok, string label)
{
    if (!ok) throw new InvalidOperationException(label);
    Console.WriteLine("PASS " + label);
    checks++;
}
try
{
    Check(args.Length is 2 or 3 && !NetworkInterface.GetAllNetworkInterfaces()
        .Where(nic => nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(nic => nic.GetIPProperties().UnicastAddresses)
        .Any(a => a.Address.AddressFamily == AddressFamily.InterNetwork), "network-disabled guest");
    string contentRoot = args[1];
    var authority = LoginCatalogAuthority.LoadEmbedded() ?? throw new InvalidOperationException("Missing embedded authority");
    var catalog = SignedLoginCatalog.Read(File.ReadAllBytes(Path.Combine(args[0], "realms.json")),
        File.ReadAllBytes(Path.Combine(args[0], "realms.sig")), authority, DateTimeOffset.UtcNow)
        ?? throw new InvalidOperationException("Signed catalog rejected");
    var content = PackagedClientContentSource.Open(contentRoot);
    var errors = LoginErrorMessages.Load(content, LoginErrorEncoding.ForCurrentHost());
    var layout = LoginStageLayout.Create(new LogicalRenderSize(1024, 768));
    using var screen = new LoginScreen(layout, new LoginAccountHistory(Path.Combine(Path.GetTempPath(), "CCE-LoginRetryFixture")), "5517", _ => { });
    await using var attempts = new LoginAttemptCoordinator(contentRoot, content: content);
    screen.Selection.ReplaceCatalog(catalog.View);
    Check(screen.Selection.SelectRegionSlot(catalog.View.Regions.ToList().FindIndex(r => r.Id == "local")) &&
        screen.Selection.SelectedRegion is { } region &&
        screen.Selection.SelectServerSlot(region.Servers.ToList().FindIndex(s => s.Id == "albetros")),
        "signed realm selected");
    for (int i = 0; i < 200 && screen.IsOpeningPlaying; i++) screen.Advance(TimeSpan.FromMilliseconds(250));
    Check(!screen.IsOpeningPlaying, "login opening completed");
    Check(screen.Credentials.ReplaceAccount("ChatFixtureA"), "sandbox identity selected");

    var field = LoginCredentialLayout.Create(layout).PasswordField;
    screen.PointerPressed(true, field.X+3, field.Y+3, false);
    screen.PointerReleased(true, field.X+3, field.Y+3);
    string credential = Environment.GetEnvironmentVariable("CCE_CHAT_FIXTURE_PASSWORD") ?? throw new InvalidOperationException("Fixture credential missing");
    foreach (char c in credential) screen.TextEntered(c);
    var loading = new LoginLoadingSequence();
    bool started = false;
    screen.LoginRequested += () =>
    {
        screen.BeginLoading(); loading.Start();
        for (int i=0;i<20&&!loading.ReadyForAuthentication;i++) loading.Advance(TimeSpan.FromMilliseconds(100));
        screen.DispatchPendingLogin();
        started = attempts.TryStart(screen, catalog);
    };
    screen.KeyPressed(new DesktopKeyEvent(DesktopKey.Enter, DesktopKeyModifiers.None, false), () => null, _ => {});
    Check(started,"actual login UI submits fixture");
    using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25)))
    {
        while (attempts.Status != LoginAttemptStatus.CharacterReceived)
        {
            attempts.Update(catalog);
            screen.ApplyFeedback(attempts.Feedback,errors);
            await Task.Delay(25,timeout.Token);
        }
    }
    Check(attempts.TryTakeAdmittedWorld(out var game,out var entry) && game != null && entry != null,"authenticated world admitted");
    if (game is null || entry is null) throw new InvalidOperationException("missing world");
    Check(entry.Character.EntityId==10000101 && entry.MapId==1002,"Twin City fixture identity");
    bool originalScenario = args.Length == 3 && args[2] == "--original";
    bool deathScenario = args.Length == 3 && args[2] == "--death";
    bool restarted = args.Length == 3 && (args[2] == "--after-restart" || deathScenario || originalScenario);
    using var peerScreen = new LoginScreen(layout,new LoginAccountHistory(Path.Combine(Path.GetTempPath(),"CCE-AddFriendPeer")),"5517",_=>{});
    await using var peerAttempts = new LoginAttemptCoordinator(contentRoot,content:content);
    OpenConquer.Networking.Game.Handshake.GameServerHandshakeSession? peerGame = null;
    if (!restarted)
    {
        peerScreen.Selection.ReplaceCatalog(catalog.View);
        Check(peerScreen.Selection.SelectRegionSlot(catalog.View.Regions.ToList().FindIndex(r=>r.Id=="local")) &&
            peerScreen.Selection.SelectedRegion is {} pr &&
            peerScreen.Selection.SelectServerSlot(pr.Servers.ToList().FindIndex(s=>s.Id=="albetros")), "peer signed realm selected");
        for(int i=0;i<200 && peerScreen.IsOpeningPlaying;i++) peerScreen.Advance(TimeSpan.FromMilliseconds(250));
        Check(peerScreen.Credentials.ReplaceAccount("ChatFixtureB"),"peer fixture identity selected");
        peerScreen.PointerPressed(true,field.X+3,field.Y+3,false);
        peerScreen.PointerReleased(true,field.X+3,field.Y+3);
        foreach(char c in credential) peerScreen.TextEntered(c);
        var peerLoading=new LoginLoadingSequence();
        bool peerStarted=false;
        peerScreen.LoginRequested+=()=>
        {
            peerScreen.BeginLoading();peerLoading.Start();
            for(int i=0;i<20&&!peerLoading.ReadyForAuthentication;i++)peerLoading.Advance(TimeSpan.FromMilliseconds(100));
            peerScreen.DispatchPendingLogin();peerStarted=peerAttempts.TryStart(peerScreen,catalog);
        };
        peerScreen.KeyPressed(new DesktopKeyEvent(DesktopKey.Enter,DesktopKeyModifiers.None,false),()=>null,_=>{});
        Check(peerStarted,"peer authentication submitted");
        using var pt=new CancellationTokenSource(TimeSpan.FromSeconds(25));
        while(peerAttempts.Status!=LoginAttemptStatus.CharacterReceived)
        {
            peerAttempts.Update(catalog);peerScreen.ApplyFeedback(peerAttempts.Feedback,errors);
            await Task.Delay(25,pt.Token);
        }
        if(!peerAttempts.TryTakeAdmittedWorld(out peerGame,out var peerEntry)||peerGame is null||peerEntry is null)
            throw new InvalidOperationException("Peer world missing");
        Check(peerEntry.Character.EntityId==10000102&&peerEntry.MapId==1002,"peer authenticated in Twin City");
    }
    await using var peerLease=peerGame;
    using var peerStop=new CancellationTokenSource();
    var peerState=new ClientFriendState();
    var receivedOffer=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var receivedFriend=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    Task peerReader = peerGame is null ? Task.CompletedTask : Task.Run(async () =>
    {
        try
        {
            while(!peerStop.IsCancellationRequested)
            {
                using var frame=await peerGame.ReadWorldFrameAsync(peerStop.Token);
                if(frame is null) throw new EndOfStreamException();
                if(frame.PacketType!=1019)continue;
                byte[] body=frame.Packet.ToArray();
                if(!peerState.Apply(body,10000102))throw new InvalidDataException("Invalid friend reply");
                if(body[8]==10 && peerState.Offer is {Id:10000101,Name:"ChatAlice"})
                {
                    receivedOffer.TrySetResult();
                    await peerGame.SendWorldGameplayAsync(ClientFriendState.Request(10000101,"ForgedName"),peerStop.Token);
                }
                if(peerState.Friends.Any(f=>f.Id==10000101&&f.Name=="ChatAlice"))receivedFriend.TrySetResult();
            }
        }
        catch(OperationCanceledException) when(peerStop.IsCancellationRequested){}
        catch(Exception e){receivedOffer.TrySetException(e);receivedFriend.TrySetException(e);}
    });
    var originalArtwork = MainHudChatArtwork.Load(null!);
    Check(originalArtwork.FamilyImages.Count == MainHudChatArtwork.FamilyNames.Length, "all original Family assets decoded");
    Check(originalArtwork.NpcImages.TryGetValue("DialogTask",out var panel) && panel.Width==1024 && panel.Height==256 &&
        originalArtwork.NpcImages.ContainsKey("CloseBtnS"), "original NPC artwork decoded from embedded pinned assets");
    Check(FamilyPanelView.OriginY(600)==50 && FamilyPanelView.OriginY(768)==150 &&
        FamilyPanelView.FamilyButton(600)==new ChatHudRect(684,493,62,20) &&
        FamilyPanelView.FamilyButton(768)==new ChatHudRect(694,658,62,20),
        "original GUI.ini and GUI800X600.ini geometry");
    bool unsupported = false;
    try { _=ClientFamilyState.Request((ClientFamilyAction)21); } catch(ArgumentException){ unsupported=true; }
    Check(unsupported,"action 21 explicitly refused; reference handler empty");
    using var window = new DesktopWindow(new PixelSize(1024,768),DesktopWindowMode.Fixed,TimeSpan.FromMilliseconds(33));
    var clock=System.Diagnostics.Stopwatch.StartNew();
    var client=new ClientWorld(game,entry,content,new LogicalRenderSize(1024,768),()=>{},0,0,TimeProvider.System);
    OpenGLGraphicsDevice? device=null;
    OpenGLRenderer? fallback=null;
    Exception? failure=null;
    int phase=0, frames=0;
    long invalidJumpAt=0;
    long deathSeenAt=-1;
    T Read<T>(string name) where T:class => (T)(typeof(ClientWorld).GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.GetValue(client) ?? throw new InvalidOperationException("Missing "+name));
    window.OpenGLContextReady += context =>
    {
        device=new OpenGLGraphicsDevice(context.GetProcAddress);
        var fb=window.FramebufferSize;
        fallback=device.CreateRenderer(new LogicalRenderSize(1024,768),fb.Width,fb.Height);
        Console.WriteLine("PASS real GL context initialized");
    };
    window.OpenGLContextReleasing += () => { client.ReleaseGraphics();fallback?.Dispose();device?.Dispose(); };
    window.Rendering += _ =>
    {
        try
        {
            if(clock.Elapsed.TotalSeconds>75) throw new TimeoutException("world phase "+phase+" presentable="+client.IsPresentable);
            if(!client.IsActive) throw new InvalidOperationException("world closed before phase "+phase);
            client.DrainIngress((uint)clock.ElapsedMilliseconds);
            client.CompleteLoad();
            client.RefreshAppearance(device);
            if(!client.IsPresentable)
            {
                client.PrepareFirstTextures(window,device!,fallback!);
                return;
            }
            var renderer=client.GetRenderer(window,device,fallback!);
            client.PrepareFrame(device!,renderer);
            renderer.BeginFrame();client.DrawFrame(renderer,window);renderer.EndFrame();
            frames++;
            var state=Read<WorldInboundState>("_inbound");
            var services=Read<WorldServicesView>("_services");
            void Click(int x,int y)
            {
                var v=renderer.Viewport;
                var pt=new PixelPoint(v.OffsetX+(int)((x+0.5)*v.ScaleX), v.HostHeight-v.OffsetY-(int)((v.LogicalHeight-y-0.5)*v.ScaleY)-1);
                client.HandlePointerMoved(pt);client.HandlePointerPressed(pt);client.HandlePointerReleased(pt);
            }
            if(originalScenario)
            {
                var scene=Read<OpenConquer.Rendering.World.WorldMapScene>("_scene");
                var remote=Read<WorldRemoteRolePresentation>("_remoteRolePresentation");
                var readFrame=typeof(OpenGLRenderer).GetMethod("ReadFrameTopLeftRgba",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                    ?? throw new InvalidOperationException("Readback unavailable");
                byte[] ReadPixels() => (byte[])readFrame.Invoke(renderer,null)!;
                void SaveBmp(string name,byte[] rgba)
                {
                    using var stream=File.Create(Path.Combine(@"C:\ChatEvidence",name));
                    using var bw=new BinaryWriter(stream);
                    bw.Write((ushort)0x4D42);bw.Write(54+1024*768*4);bw.Write(0);bw.Write(54);
                    bw.Write(40);bw.Write(1024);bw.Write(-768);bw.Write((ushort)1);bw.Write((ushort)32);
                    bw.Write(0);bw.Write(1024*768*4);bw.Write(0);bw.Write(0);bw.Write(0);bw.Write(0);
                    for(int i=0;i<rgba.Length;i+=4){bw.Write(rgba[i+2]);bw.Write(rgba[i+1]);bw.Write(rgba[i]);bw.Write((byte)255);}
                }
                if(phase==0)
                {
                    var mob=state.Monsters.Values.FirstOrDefault(m=>m.PackedAppearance%1000==104 && m.Life>0 &&
                        remote.GetActionFrameCount(m.EntityId,110)>1 && remote.GetActionFrameCount(m.EntityId,111)>1);
                    if(mob is null)return;
                    Check(state.RemoteRoles.GetPlayback(mob.EntityId)?.IsProjected==true,"server-spawned original monster registered and projected");
                    var renderers=(Dictionary<WorldRoleAppearance,WorldRoleRenderer>)typeof(WorldRemoteRolePresentation).GetField("_renderers",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(remote)!;
                    var parts=renderers[WorldRoleAppearance.From(mob)];
                    var matrices=scene.HeroMatrices;
                    byte[] Render(ushort action,int f)
                    {
                        renderer.BeginFrame();
                        parts.Draw(renderer,matrices.Main,matrices.Shadow,action,f);
                        byte[] result=ReadPixels();
                        renderer.EndFrame();
                        return result;
                    }
                    var idle=Render(0,0);
                    var walk1=Render(110,0);
                    var walk2=Render(110,(int)parts.GetActionFrameCount(110)/2);
                    int Visible(byte[] frame){int count=0;for(int i=0;i<frame.Length;i+=4)if(frame[i]!=0||frame[i+1]!=0||frame[i+2]!=0)count++;return count;}
                    Check(Visible(idle)>30 && Visible(walk1)>30 && Visible(walk2)>30,"original monster mesh rasterized on real OpenGL color buffer");
                    Check(!walk1.AsSpan().SequenceEqual(walk2),"original walk clip produces distinct GPU frames");
                    SaveBmp("MonsterIdle.bmp",idle);SaveBmp("MonsterWalkFrame.bmp",walk2);
                    renderer.BeginFrame();client.DrawFrame(renderer,window);SaveBmp("OriginalWorld.bmp",ReadPixels());renderer.EndFrame();
                    Check(state.Npcs.TryGetValue(1211,out var npc) && scene.TryProjectGroundTile(npc.X,npc.Y,out int _,out int _),"real ClanOfficer visible");
                    if(!scene.TryProjectGroundTile(npc!.X,npc.Y,out int nx,out int ny))throw new InvalidOperationException("NPC projection missing");
                    Click(nx,ny-14);
                    phase=1;
                }
                else if(phase==1 && state.NpcDialogReady)
                {
                    Check(state.NpcDialog.Count>0,"real server NPC dialogue received");
                    renderer.BeginFrame();client.DrawFrame(renderer,window);var pixels=ReadPixels();renderer.EndFrame();
                    SaveBmp("OriginalNpcDialog.bmp",pixels);
                    Check(state.NpcDialogRequested,"original NPC panel remains open during rendering");
                    Click(522,18);
                    Check(!state.NpcDialogRequested,"original NPC close hitbox consumes actual pointer input");
                    phase=9;window.RequestClose();
                }
                return;
            }
            if(deathScenario)
            {
                if(phase==0)
                {
                    Check(state.HeroName=="ChatAlice","death fixture authenticated");
                    phase=20;
                }
                if(phase==20 && state.HeroAttributes.CurrentLife==0)
                {
                    deathSeenAt=clock.ElapsedMilliseconds;
                    Check(true,"real monster damage killed authenticated fixture");
                    Click(512,389);
                    Check(state.HeroAttributes.CurrentLife==0,"early revive input does not restore health");
                    phase=21;
                }
                if(phase==21 && clock.ElapsedMilliseconds-deathSeenAt>=21000)
                {
                    Check(state.HeroAttributes.CurrentLife==0,"server still dead before explicit revive");
                    Click(512,389);
                    phase=22;
                }
                if(phase==22 && state.HeroAttributes.CurrentLife>0)
                {
                    Check(true,"actual revive button restored server-authoritative life");
                    phase=9;window.RequestClose();
                }
                return;
            }
            if(phase==0)
            {
                Check(frames>0 && client.HasScene,"actual ClientWorld rendered");
                Check(state.HeroName=="ChatAlice","authoritative PlayerInfo hero name");
                if (restarted)
                {
                    Check(state.X==407 && state.Y==389,"accepted jump position persisted after restart");
                    phase=1;
                }
                else
                {
                    Check(state.X==406 && state.Y==389,"authoritative starting position");
                    game.SendWorldGroundJumpAsync(entry.Character.EntityId,407,389,406,389,entry.MapId,(uint)clock.ElapsedMilliseconds).GetAwaiter().GetResult();
                    phase=10;
                }
            }
            if(phase==10 && state.X==407 && state.Y==389)
            {
                Check(true,"accepted 5517 jump received in graphical world");
                game.SendWorldGroundJumpAsync(entry.Character.EntityId,425,389,407,389,entry.MapId,(uint)clock.ElapsedMilliseconds).GetAwaiter().GetResult();
                invalidJumpAt=clock.ElapsedMilliseconds;
                phase=11;
            }
            if(phase==11 && clock.ElapsedMilliseconds-invalidJumpAt>=1000)
            {
                Check(state.X==407 && state.Y==389,"out-of-range jump did not change client position");
                phase=1;
            }
            if(phase==1 && restarted && state.Friends.Friends.Any(f=>f.Id==10000102&&f.Name=="ChatBob"))
            {
                Check(true,"persisted friendship rehydrated after realm and MySQL restart");
                phase=3;
            }
            if(phase==1 && !restarted && state.RemoteRoles.Contains(10000102))
            {
                Check(!state.Friends.Friends.Any(f=>f.Id==10000102),"no preexisting friendship");
                int top=ChatHudLayout.OriginY(768),left=ChatHudLayout.OriginX;
                var mode=ChatHudLayout.Mode;
                Click(left+mode.X+4,top+mode.Y+4);
                var menu=ChatHudLayout.Menu(8);
                Click(left+menu.X+5,top+menu.Y+ChatHudLayout.MenuRowHeight+5);
                foreach(char c in "ChatBob")client.HandleTextEntered(c);
                Check(services.Recipient=="ChatBob","Whisper recipient selected through actual HUD input");
                var add=ChatHudLayout.AddRecipient;
                Click(left+add.X+4,top+add.Y+4);
                phase=2;
            }
            else if(phase==2 && receivedOffer.Task.IsCompleted && receivedFriend.Task.IsCompleted &&
                state.Friends.Friends.Any(f=>f.Id==10000102&&f.Name=="ChatBob"))
            {
                receivedOffer.Task.GetAwaiter().GetResult();
                receivedFriend.Task.GetAwaiter().GetResult();
                Check(true,"Add Friend graphical request reached authenticated peer with canonical sender");
                Check(true,"reciprocal action 10 committed and both clients received canonical friendship");
                phase=3;
            }
            else if(phase==3)
            {
                var bounds=MainHudActionButtonLayout.Create(new LogicalRenderSize(1024,768)).GetBounds(MainHudActionButtonId.Main3OrganiseBtn);
                Click(bounds.X+10,bounds.Y+10);
                Check(services.IsModalPanelOpen,"original Organise opens modal");
                phase=4;
            }
            else if(phase==4)
            {
                var b=FamilyPanelView.FamilyButton(768);
                Click(b.X+5,b.Y+5);
                phase=5;
            }
            else if(phase==5 && state.Family.IsLeader && state.Family.Members.Count==(restarted?1:2))
            {
                Check(state.Family.Name=="FixtureFamily" && state.Family.Level==1 && state.Family.MemberCount==(restarted?1u:2u),"original Family Info state from authenticated server");
                Click(150,FamilyPanelView.OriginY(768)+380);
                phase=6;
            }
            else if(phase==6 && state.Family.IsLeader && state.Family.Members.Count==(restarted?1:2))
            {
                if(restarted)
                {
                    Check(state.Family.Members[0].Name=="ChatAlice","Family kick remains persisted after restart");
                    Click(365,FamilyPanelView.OriginY(768)+10);
                    Check(!services.IsModalPanelOpen,"original Close button closes modal");
                    phase=9;window.RequestClose();
                }
                else
                {
                    Check(state.Family.Members.Any(m=>m.Name=="ChatBob"&&m.Rank==10),"original Members tab has real roster");
                    Click(45,FamilyPanelView.OriginY(768)+355); // disabled transfer button
                    Check(state.Family.IsLeader && state.Family.Members.Count==2,"unsupported transfer UI leaves membership unchanged");
                    Click(30,FamilyPanelView.OriginY(768)+168+24+5);
                    phase=7;
                }
            }
            else if(phase==7)
            {
                Click(90,FamilyPanelView.OriginY(768)+354);
                phase=8;
            }
            else if(phase==8 && state.Family.IsLeader && state.Family.Members.Count==1)
            {
                Check(state.Family.Members[0].Name=="ChatAlice","original Expel control removed selected member");
                Click(365,FamilyPanelView.OriginY(768)+10);
                Check(!services.IsModalPanelOpen,"original Close button closes modal");
                phase=9;window.RequestClose();
            }
        }
        catch(Exception e){failure=e;window.RequestClose();}
    };
    try {window.Run();}
    finally {await client.DisposeAsync();peerStop.Cancel();await peerReader;}
    if(failure!=null) throw failure;
    Check(phase==9,"authenticated graphical scenario completed");
    Console.WriteLine($"FINAL CHAT GRAPHICAL TOTAL {checks} PASS");
    return 0;
}
catch(Exception e)
{
    Console.Error.WriteLine("GRAPHICAL FAIL "+e.GetType().Name+": "+e.Message);
    return 1;
}
