using ClassicEvolution.Economy;
using ClassicEvolution.Items.Postgres;
using ClassicEvolution.Gameplay.Items;
using System.Net.WebSockets;
using System.Data.Common;
using System.Text;
using System.Text.Json;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Handoff;
using ClassicEvolution.World;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class BrowserLoginHost : IAsyncDisposable
{
    private const long MaximumRequestBytes = 4096;
    private readonly WebApplication _application;

    private BrowserLoginHost(WebApplication application) => _application = application;

    public static async Task<BrowserLoginHost> StartAsync(int port,
        AuthenticationService authentication, HandoffTicketStore handoff,
        PostgresCharacterStore? characters = null,
        CancellationToken cancellationToken = default,
        WorldSessionRegistry? worldRegistry = null,
        byte[]? terrainPng = null, byte[]? characterPreviewPng = null, byte[]? walkAtlasPng = null, byte[]? pheasantPreviewPng = null, PostgresItemStore? items = null, int? testInventoryCapacity = null, bool testEquipment = false, PostgresSilverLedger? silverLedger = null, int? warehouseCapacity = null, bool testTrade = false, long? testShopPrice = null, long? testSellPrice = null, byte[]? jumpAtlasPng = null, bool testReborn = false, bool testNpcReborn = false, PostgresItemStore? rebornEquipmentStore = null, int? rebornEquipmentCapacity = null, bool testRebornSkillRetention = false, byte[]? expandedTerrainPng = null, bool enableTaoistTraining = false, bool testScrollConversion = false, int? testCompositionThreshold = null, string? requiredClientVersion = null)
    {
        if (requiredClientVersion is not null && (requiredClientVersion.Length != 7 || !requiredClientVersion.All(Uri.IsHexDigit)))
            throw new ArgumentException("The required client version must be a seven-digit hexadecimal release identifier.", nameof(requiredClientVersion));
        const string patchRequiredMessage = "Client update required. Restart the Launcher to update.";
        bool VersionAccepted(string? supplied) => requiredClientVersion is null || string.Equals(supplied, requiredClientVersion, StringComparison.Ordinal);
        ArgumentNullException.ThrowIfNull(authentication);
        ArgumentNullException.ThrowIfNull(handoff);
        if (testShopPrice.HasValue && (testShopPrice is < 1 or > 100000 || items is null || silverLedger is null || !testInventoryCapacity.HasValue))
            throw new ArgumentException("GMTest shop requires explicit price, items, Silver and inventory capacity.");
        if (testSellPrice.HasValue && (!testShopPrice.HasValue || testSellPrice is < 1 or > 100000 || testSellPrice > testShopPrice))
            throw new ArgumentException("GMTest sale requires an explicit fixture price no greater than purchase price.");
        if (enableTaoistTraining && characters is null)
            throw new ArgumentException("Taoist training requires Characters.");
        if (testReborn && (characters is null || !testNpcReborn &&
            (items is not null || silverLedger is not null)))
            throw new ArgumentException("GMTest Reborn requires Characters and a Test Guide when combined with items or Silver.");
        if (port is < 1024 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port));

        string origin = $"http://127.0.0.1:{port}";
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = [],
            EnvironmentName = Environments.Development
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(origin);
        builder.WebHost.ConfigureKestrel(options =>
            options.Limits.MaxRequestBodySize = MaximumRequestBytes);

        if (testRebornSkillRetention && !testNpcReborn)
            throw new ArgumentException("Skill retention requires explicit NPC Reborn fixture.");
        if ((rebornEquipmentStore is not null) != rebornEquipmentCapacity.HasValue ||
            rebornEquipmentCapacity is int capacity && (!testNpcReborn || capacity is < 1 or > 16))
            throw new ArgumentException("Reborn equipment effect requires explicit NPC fixture and bounded inventory capacity.");
        if (testNpcReborn && testEquipment && (items is null ||
            !ReferenceEquals(items, rebornEquipmentStore) || !testInventoryCapacity.HasValue ||
            testInventoryCapacity != rebornEquipmentCapacity))
            throw new ArgumentException("Combined NPC Reborn and equipment require the same item store and inventory capacity.");
        var world = worldRegistry ?? new WorldSessionRegistry();
        if (testCompositionThreshold is int threshold && (threshold is < 1 or > 15 ||
            !world.MarketHuntingFixture || !world.SupportsTestGuide || items is null || !testInventoryCapacity.HasValue))
            throw new ArgumentException("GMTest composition requires the Market hunting Test Guide, inventory and a bounded test threshold.");
        if (testScrollConversion && (items is null || testInventoryCapacity is < 10 or > 16 || !testInventoryCapacity.HasValue || !world.SupportsTestScrollConversion))
            throw new ArgumentException("GMTest scroll conversion requires inventory of 10 to 16 slots and an authorized NPC.");
        if (world.MarketScrollFixture && (!testScrollConversion ||
            (!world.MarketHuntingFixture &&
                (testEquipment || testTrade || warehouseCapacity.HasValue || testShopPrice.HasValue || testReborn || enableTaoistTraining)) ||
            ((warehouseCapacity.HasValue || testShopPrice.HasValue) && !world.SupportsTestGuide) ||
            terrainPng is not null || (silverLedger is not null) != world.MarketHuntingFixture))
            throw new ArgumentException("Market requires its bounded scroll or hunting fixture.");
        if (testNpcReborn && (!testReborn || !world.SupportsTestGuide))
            throw new ArgumentException("NPC Reborn requires a world with Test Guide.");
        if (terrainPng is not null && !world.MovementEnabled)
            throw new ArgumentException("Terrain requires a verified World view.");
        if (expandedTerrainPng is not null && (terrainPng is null || expandedTerrainPng.Length != 6487467 ||
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(expandedTerrainPng)) !=
                "966EB8F58F4506F642A69C21FBA37BBED6A06D406D2EBC2BE5EB1652CC30FBF1"))
            throw new ArgumentException("Expanded terrain requires verified base terrain and exact expanded image.");
        if (characterPreviewPng is not null && terrainPng is null)
            throw new ArgumentException("Character preview requires terrain.");
        if (walkAtlasPng is not null && characterPreviewPng is null)
            throw new ArgumentException("Walk preview requires character preview.");
        if (jumpAtlasPng is not null && (characterPreviewPng is null || worldRegistry?.TestJumpEnabled != true ||
            jumpAtlasPng.Length != 83022 ||
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(jumpAtlasPng)) !=
                "0C3D93BD710F0E513148FC17A0E60C76C7C8C84F10EA184186E129C249707DB6"))
            throw new ArgumentException("Jump preview requires verified atlas, character preview and enabled test jump.");
        if (pheasantPreviewPng is not null && terrainPng is null)
            throw new ArgumentException("Pheasant preview requires terrain.");
        WebApplication application = builder.Build();
        application.Use(async (context, next) =>
        {
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers["Content-Security-Policy"] =
                "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; " +
                "connect-src 'self'; img-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'";
            await next();
        });

        application.MapGet("/", () => Results.Redirect("/login"));
        string page = LoginPage.Replace("GMTest Market Scroll Conversion (Test Guide)", world.MarketScrollFixture ? "GMTest Market Scroll Conversion" : "GMTest Market Scroll Conversion (Test Guide)").Replace("data-reborn=\"off\"", testReborn ? "data-reborn=\"on\"" : "data-reborn=\"off\"")
            .Replace("data-npc-reborn=\"off\"", testNpcReborn ? "data-npc-reborn=\"on\"" : "data-npc-reborn=\"off\"")
            .Replace("data-items=\"off\"", items is not null ? "data-items=\"on\"" : "data-items=\"off\"")
            .Replace("data-inventory=\"off\"", items is not null && testInventoryCapacity.HasValue ? "data-inventory=\"on\"" : "data-inventory=\"off\"")
            .Replace("data-equipment=\"off\"", items is not null && testEquipment && testInventoryCapacity.HasValue ? "data-equipment=\"on\"" : "data-equipment=\"off\"")
            .Replace("data-silver=\"off\"", silverLedger is not null ? "data-silver=\"on\"" : "data-silver=\"off\"")
            .Replace("data-skill=\"off\"", world.TestSkillEnabled ? "data-skill=\"on\"" : "data-skill=\"off\"")
            .Replace("data-warehouse=\"off\"", items is not null && testInventoryCapacity.HasValue && warehouseCapacity.HasValue ? "data-warehouse=\"on\"" : "data-warehouse=\"off\"")
            .Replace("data-trade=\"off\"", items is not null && testInventoryCapacity.HasValue && testTrade ? "data-trade=\"on\"" : "data-trade=\"off\"")
            .Replace("data-composition=\"off\"", testCompositionThreshold.HasValue ? "data-composition=\"on\"" : "data-composition=\"off\"")
            .Replace("data-shop-price=\"off\"", testShopPrice is long price ? "data-shop-price=\""+price.ToString(System.Globalization.CultureInfo.InvariantCulture)+"\"" : "data-shop-price=\"off\"")
            .Replace("data-sell-price=\"off\"", testSellPrice is long sellPrice ? "data-sell-price=\""+sellPrice.ToString(System.Globalization.CultureInfo.InvariantCulture)+"\"" : "data-sell-price=\"off\"");
        page = page.Replace("__CCE_RELEASE_VERSION__", requiredClientVersion ?? string.Empty, StringComparison.Ordinal);
        application.MapGet("/login", () => Results.Content(page, "text/html; charset=utf-8"));
        application.MapGet("/gmtest/terrain.png", () => terrainPng is null
            ? (IResult)Results.NotFound() : Results.File(terrainPng, "image/png"));
        application.MapGet("/gmtest/terrain-expanded.png", () => expandedTerrainPng is null
            ? (IResult)Results.NotFound() : Results.File(expandedTerrainPng, "image/png"));
        application.MapGet("/gmtest/character.png", () => characterPreviewPng is null
            ? (IResult)Results.NotFound() : Results.File(characterPreviewPng, "image/png"));
        application.MapGet("/gmtest/walk.png", () => walkAtlasPng is null
            ? (IResult)Results.NotFound() : Results.File(walkAtlasPng, "image/png"));
        application.MapGet("/gmtest/jump.png", () => jumpAtlasPng is null
            ? (IResult)Results.NotFound() : Results.File(jumpAtlasPng, "image/png"));
        application.MapGet("/gmtest/pheasant.png", () => pheasantPreviewPng is null
            ? (IResult)Results.NotFound() : Results.File(pheasantPreviewPng, "image/png"));
        application.MapPost("/api/login", async (HttpContext context) =>
        {
            string suppliedOrigin = context.Request.Headers.Origin.ToString();
            if (!string.IsNullOrEmpty(suppliedOrigin)
                && !string.Equals(suppliedOrigin, origin, StringComparison.Ordinal))
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (context.Request.ContentLength is > MaximumRequestBytes)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            if (!context.Request.HasJsonContentType())
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);

            BrowserCredentials? credentials;
            try
            {
                credentials = await context.Request.ReadFromJsonAsync<BrowserCredentials>(
                    cancellationToken: context.RequestAborted);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { message = "Invalid login request." });
            }
            catch (BadHttpRequestException)
            {
                return Results.BadRequest(new { message = "Invalid login request." });
            }
            if (credentials is null)
                return Results.BadRequest(new { message = "Invalid login request." });

            if (!VersionAccepted(credentials.ClientVersion))
                return Results.Json(new { message = patchRequiredMessage }, statusCode: StatusCodes.Status426UpgradeRequired);

            AuthenticationResult result = await authentication.AuthenticateAsync(
                new AuthenticationRequest(credentials.Login ?? string.Empty,
                    credentials.Password ?? string.Empty, "browser-loopback"),
                context.RequestAborted);

            if (result.Status == AuthenticationStatus.TemporarilyUnavailable)
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            if (!result.IsAuthenticated || result.Ticket is null)
                return Results.Json(new { message = "Invalid username or password." },
                    statusCode: StatusCodes.Status401Unauthorized);

            // The existing Handoff owns this expiring one-use ticket. No World session here.
            return Results.Json(new
            {
                status = "Authenticated",
                handoffToken = result.Ticket.Token,
                expiresAtUtc = result.Ticket.ExpiresAtUtc,
                world = "not-implemented"
            });
        });


        application.UseWebSockets();
        application.MapGet("/session", async (HttpContext context) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            // Browsers send Origin; reject absent/foreign origins instead of treating
            // cross-site websocket access as same-origin by default.
            if (!string.Equals(context.Request.Headers.Origin.ToString(),
                origin, StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
            byte[] buffer = new byte[512];
            WebSocketReceiveResult first;
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(
                context.RequestAborted))
            {
                deadline.CancelAfter(TimeSpan.FromSeconds(5));
                try
                {
                    first = await socket.ReceiveAsync(new ArraySegment<byte>(buffer),
                        deadline.Token);
                }
                catch (OperationCanceledException)
                {
                    if (socket.State == WebSocketState.Open)
                        await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,
                            "Authentication required.", CancellationToken.None);
                    return;
                }
            }

            string? token = null;
            string? clientVersion = null;
            if (first.MessageType == WebSocketMessageType.Text && first.EndOfMessage)
            {
                try
                {
                    using JsonDocument message = JsonDocument.Parse(
                        Encoding.UTF8.GetString(buffer, 0, first.Count));
                    if (message.RootElement.ValueKind == JsonValueKind.Object
                        && message.RootElement.TryGetProperty("handoffToken", out var field)
                        && field.ValueKind == JsonValueKind.String)
                        token = field.GetString();
                    if (message.RootElement.ValueKind == JsonValueKind.Object &&
                        message.RootElement.TryGetProperty("clientVersion", out var versionField) &&
                        versionField.ValueKind == JsonValueKind.String)
                        clientVersion = versionField.GetString();
                }
                catch (JsonException)
                {
                    // Invalid payload is rejected uniformly without logging secrets.
                }
            }

            if (!VersionAccepted(clientVersion))
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,
                    patchRequiredMessage, context.RequestAborted);
                return;
            }

            HandoffGrant? grant = null;
            if (string.IsNullOrWhiteSpace(token)
                || token.Length > 256
                || !handoff.TryConsume(token, out grant)
                || grant is null)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,
                    "Authentication required.", context.RequestAborted);
                return;
            }

            // Account identity comes solely from consumed Handoff, never client input.
            // No character selection here creates a World lease or playable session.
            var session = new BrowserTransportSession(Guid.NewGuid(), grant.AccountId);
            Guid? selectedCharacterId = null;
            WorldEntry? activeWorld = null;
            Guid? rebornGuideLease = null;
            Guid? scrollGuideLease = null;
            Guid? travelGuideLease = null;
            uint travelNpcId = 0;
            // Keep the original authentication limit; only the opt-in authenticated
            // fixture needs room for ten explicit item IDs and revisions.
            if (testScrollConversion) buffer = new byte[2048];
            string ready = JsonSerializer.Serialize(new
            {
                status = "Connected",
                sessionId = session.Id,
                world = "not-implemented",
                taoistTrainingEnabled = enableTaoistTraining
            });
            await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(ready)),
                WebSocketMessageType.Text, true, context.RequestAborted);

            try
            {
            while (socket.State == WebSocketState.Open
                && !context.RequestAborted.IsCancellationRequested)
            {
                WebSocketReceiveResult received;
                try
                {
                    received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer),
                        context.RequestAborted);
                }
                catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
                {
                    break;
                }
                catch (WebSocketException)
                {
                    break;
                }

                if (received.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,
                        "Session ended.", CancellationToken.None);
                    break;
                }
                if (characters is not null && received.MessageType == WebSocketMessageType.Text
                    && received.EndOfMessage)
                {
                    string response;
                    try
                    {
                        using JsonDocument json = JsonDocument.Parse(
                            Encoding.UTF8.GetString(buffer, 0, received.Count));
                        JsonElement root = json.RootElement;
                        string? action = root.ValueKind == JsonValueKind.Object
                            && root.TryGetProperty("action", out var requested)
                            && requested.ValueKind == JsonValueKind.String
                            ? requested.GetString() : null;
                        GameCharacter? character;
                        if (action is "move" or "testJump" or "enterWorld" or "leaveWorld" or "selectCharacter" or "executeTestReborn" or "revive" or "attackMonster" or "useTestSkill")
                        { scrollGuideLease=null; travelGuideLease=null; travelNpcId=0; }
                        switch (action)
                        {
                            case "listCharacters":
                                character = await characters.GetForAccountAsync(
                                    session.AccountId, context.RequestAborted);
                                response = JsonSerializer.Serialize(new
                                    { status = "CharacterList", character = ToBrowserCharacter(character) });
                                break;
                            case "createCharacter":
                                string? name = root.TryGetProperty("name", out var n)
                                    && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                                string? className = root.TryGetProperty("className", out var c)
                                    && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
                                bool training = enableTaoistTraining && className == "Taoist";
                                var selectedClass = PlayableClass.WaterTaoist; // Storage sentinel, not a granted final class.
                                if (!training && (className is null || !Enum.GetNames<PlayableClass>().Contains(className) ||
                                    !Enum.TryParse<PlayableClass>(className, false, out selectedClass) ||
                                    enableTaoistTraining && selectedClass is (PlayableClass.WaterTaoist or PlayableClass.FireTaoist)))
                                {
                                    response = JsonSerializer.Serialize(new
                                        { status = "Error", message = "Invalid class." });
                                    break;
                                }
                                try
                                {
                                    character = await characters.CreateAsync(
                                        session.AccountId, name, selectedClass, context.RequestAborted, taoistTraining: training);
                                    response = character is null
                                        ? JsonSerializer.Serialize(new { status = "Error",
                                            message = "Character name or account slot already in use." })
                                        : JsonSerializer.Serialize(new
                                            { status = "CharacterCreated", character = ToBrowserCharacter(character) });
                                }
                                catch (ArgumentException)
                                {
                                    response = JsonSerializer.Serialize(new { status = "Error",
                                        message = "Name must be 3-16 letters or digits." });
                                }
                                break;
                            case "specializeTaoist":
                                if (selectedCharacterId is not Guid trainingId || activeWorld is not null ||
                                    !root.TryGetProperty("chosenClass", out var specializationField) ||
                                    specializationField.ValueKind != JsonValueKind.String ||
                                    specializationField.GetString() is not ("WaterTaoist" or "FireTaoist") ||
                                    !Enum.TryParse<PlayableClass>(specializationField.GetString(), out var specialization))
                                {
                                    response = JsonSerializer.Serialize(new { status = "Error", message = "Select a training Taoist outside the world." });
                                    break;
                                }
                                var specialized = await ExecuteTaoistSpecializationAsync(world, characters,
                                    session.AccountId, trainingId, specialization, context.RequestAborted);
                                response = specialized is null
                                    ? JsonSerializer.Serialize(new { status = "Error", message = "Taoist specialization requires level 40 and an unadvanced training Taoist." })
                                    : JsonSerializer.Serialize(new { status = "TaoistSpecialized", character = ToBrowserCharacter(specialized) });
                                break;
                            case "selectCharacter":
                                rebornGuideLease = null;
                                string? id = root.TryGetProperty("characterId", out var idField)
                                    && idField.ValueKind == JsonValueKind.String
                                    ? idField.GetString() : null;
                                character = Guid.TryParse(id, out Guid characterId)
                                    ? await characters.SelectAsync(session.AccountId,
                                        characterId, context.RequestAborted)
                                    : null;
                                if (character is not null)
                                    selectedCharacterId = character.Id;
                                response = character is null
                                    ? JsonSerializer.Serialize(new { status = "Error",
                                        message = "Character not found for this account." })
                                    : JsonSerializer.Serialize(new
                                        { status = "CharacterSelected", character = ToBrowserCharacter(character),
                                            world = "not-entered" });
                                break;
                            case "enterWorld":
                                rebornGuideLease = null;
                                if (selectedCharacterId is not Guid selectedId)
                                {
                                    response = JsonSerializer.Serialize(new { status = "Error",
                                        message = "Select a character first." });
                                    break;
                                }
                                // Check durable account ownership even if the character
                                // selection preceded this entry request.
                                character = await characters.SelectAsync(session.AccountId,
                                    selectedId, context.RequestAborted);
                                if (character is null)
                                {
                                    response = JsonSerializer.Serialize(new { status = "Error",
                                        message = "Character is unavailable." });
                                    break;
                                }
                                if (world.IsCurrent(activeWorld))
                                {
                                    response = JsonSerializer.Serialize(new { status = "WorldEntered",
                                        scene = activeWorld!.Scene, x = activeWorld.X, y = activeWorld.Y,
                                        mapId = activeWorld.MapId,
                                        character = ToBrowserCharacter(character),
                                        retainedStigmaEnabled = world.TestRetainedStigmaEnabled && await characters.CanUseGmtestRetainedSkillAsync(session.AccountId, character.Id, GmtestWaterSkill.Stigma, context.RequestAborted),
                                        retainedStarOfAccuracyEnabled = world.TestRetainedStarOfAccuracyEnabled && await characters.CanUseGmtestRetainedSkillAsync(session.AccountId, character.Id, GmtestWaterSkill.StarOfAccuracy, context.RequestAborted),
                                        retainedMagicShieldEnabled = world.TestRetainedMagicShieldEnabled && await characters.CanUseGmtestRetainedSkillAsync(session.AccountId, character.Id, GmtestWaterSkill.MagicShield, context.RequestAborted),
                                        retainedCureEnabled = world.TestRetainedCureEnabled && await characters.CanUseGmtestRetainedCureAsync(session.AccountId, character.Id, context.RequestAborted),
                                        mode = activeWorld.Mode, movementEnabled = world.MovementEnabled, jumpEnabled = world.TestJumpEnabled,
                                        viewport = ToBrowserViewport(world.GetViewport(activeWorld)) });
                                    break;
                                }
                                if (!world.TryEnter(character.Id, session.Id, out var entered, character.Name))
                                {
                                    response = JsonSerializer.Serialize(new { status = "Error",
                                        message = "Character is already in a session." });
                                    break;
                                }
                                activeWorld = entered;
                                // Re-read after obtaining the lease: another session may have
                                // completed a character transition between selection and entry.
                                if (testReborn)
                                {
                                    character = await characters.SelectAsync(session.AccountId, selectedId, context.RequestAborted);
                                    if (character is null)
                                    {
                                        world.Leave(activeWorld);
                                        activeWorld = null;
                                        response = JsonSerializer.Serialize(new { status = "Error", message = "Character is unavailable." });
                                        break;
                                    }
                                }
                                response = JsonSerializer.Serialize(new { status = "WorldEntered",
                                    scene = entered!.Scene, x = entered.X, y = entered.Y,
                                    mapId = entered.MapId,
                                    character = ToBrowserCharacter(character),
                                    retainedStigmaEnabled = world.TestRetainedStigmaEnabled && await characters.CanUseGmtestRetainedSkillAsync(session.AccountId, character.Id, GmtestWaterSkill.Stigma, context.RequestAborted),
                                    retainedStarOfAccuracyEnabled = world.TestRetainedStarOfAccuracyEnabled && await characters.CanUseGmtestRetainedSkillAsync(session.AccountId, character.Id, GmtestWaterSkill.StarOfAccuracy, context.RequestAborted),
                                    retainedMagicShieldEnabled = world.TestRetainedMagicShieldEnabled && await characters.CanUseGmtestRetainedSkillAsync(session.AccountId, character.Id, GmtestWaterSkill.MagicShield, context.RequestAborted),
                                    retainedCureEnabled = world.TestRetainedCureEnabled && await characters.CanUseGmtestRetainedCureAsync(session.AccountId, character.Id, context.RequestAborted),
                                    mode = entered.Mode, movementEnabled = world.MovementEnabled, jumpEnabled = world.TestJumpEnabled,
                                    viewport = ToBrowserViewport(world.GetViewport(entered)) });
                                break;
                            case "move":
                                rebornGuideLease = null;
                                string? direction = root.TryGetProperty("direction", out var d)
                                    && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
                                if (world.TryMove(activeWorld, direction, out var moved) && moved is not null)
                                {
                                    activeWorld = moved;
                                    response = JsonSerializer.Serialize(new { status = "WorldMoved",
                                        scene = moved.Scene, mapId = moved.MapId, x = moved.X, y = moved.Y,
                                        viewport = ToBrowserViewport(world.GetViewport(moved)) });
                                }
                                else
                                    response = JsonSerializer.Serialize(new
                                        { status = "Error", message = "Movement unavailable or blocked." });
                                break;
                            case "testJump":
                                rebornGuideLease = null;
                                if (root.TryGetProperty("x", out var jx) && jx.ValueKind == JsonValueKind.Number && jx.TryGetInt32(out int targetX) &&
                                    root.TryGetProperty("y", out var jy) && jy.ValueKind == JsonValueKind.Number && jy.TryGetInt32(out int targetY) &&
                                    world.TryTestJump(activeWorld,targetX,targetY,out var jumped) && jumped is not null)
                                {
                                    activeWorld=jumped;
                                    response=JsonSerializer.Serialize(new { status="WorldJumped",
                                        scene=jumped.Scene,mapId=jumped.MapId,x=jumped.X,y=jumped.Y,
                                        viewport=ToBrowserViewport(world.GetViewport(jumped)) });
                                }
                                else response=JsonSerializer.Serialize(new { status="Error",message="Test jump unavailable or blocked." });
                                break;
                            case "interactNpc":
                                uint targetId = root.TryGetProperty("entityId", out var targetField)
                                    && targetField.ValueKind == JsonValueKind.Number
                                    && targetField.TryGetUInt32(out uint parsedTarget) ? parsedTarget : 0;
                                var dialogue = world.GetTestNpcDialogue(activeWorld, targetId);
                                rebornGuideLease = testNpcReborn && targetId == 1 && dialogue is not null &&
                                    activeWorld?.CharacterId == selectedCharacterId ? activeWorld?.LeaseId : null;
                                scrollGuideLease = testScrollConversion && targetId == world.ScrollNpcId && dialogue is not null &&
                                    activeWorld?.CharacterId == selectedCharacterId ? activeWorld?.LeaseId : null;
                                string? travelDestination=dialogue is not null && activeWorld?.CharacterId==selectedCharacterId
                                    ? world.TravelDestination(targetId) : null;
                                travelGuideLease=travelDestination is not null?activeWorld?.LeaseId:null;
                                travelNpcId=travelGuideLease.HasValue?targetId:0;
                                response = dialogue is null
                                    ? JsonSerializer.Serialize(new { status = "NpcInteractionDenied",
                                        message = "NPC unavailable. Move next to a test NPC." })
                                    : JsonSerializer.Serialize(new { status = "NpcDialogue",
                                        entityId = dialogue.EntityId, title = dialogue.Title,
                                        text = rebornGuideLease.HasValue ? "Choose a new class to perform a Test Reborn. Successful Reborn returns you to character selection." : dialogue.Text,
                                        rebornAvailable = rebornGuideLease.HasValue, scrollConversionAvailable = scrollGuideLease.HasValue, travelDestination });
                                break;
                            case "useTestRetainedStigma":
                                bool stigmaAuthorized = world.TestRetainedStigmaEnabled && activeWorld is not null &&
                                    selectedCharacterId == activeWorld.CharacterId && world.IsCurrent(activeWorld) &&
                                    await characters.CanUseGmtestRetainedSkillAsync(session.AccountId,
                                        activeWorld.CharacterId,GmtestWaterSkill.Stigma,context.RequestAborted);
                                var stigma = world.TryTestRetainedStigma(activeWorld,stigmaAuthorized);
                                response = stigma is null
                                    ? JsonSerializer.Serialize(new {status="RetainedStigmaDenied",message="Retained Stigma unavailable."})
                                    : JsonSerializer.Serialize(new {status="RetainedStigmaApplied",x=activeWorld!.X,
                                        y=activeWorld.Y,viewport=ToBrowserViewport(world.GetViewport(activeWorld))});
                                break;
                            case "useTestRetainedStarOfAccuracy":
                                bool accuracyAuthorized = world.TestRetainedStarOfAccuracyEnabled && activeWorld is not null &&
                                    selectedCharacterId == activeWorld.CharacterId && world.IsCurrent(activeWorld) &&
                                    await characters.CanUseGmtestRetainedSkillAsync(session.AccountId,
                                        activeWorld.CharacterId,GmtestWaterSkill.StarOfAccuracy,context.RequestAborted);
                                var accuracy = world.TryTestRetainedStarOfAccuracy(activeWorld,accuracyAuthorized);
                                response = accuracy is null
                                    ? JsonSerializer.Serialize(new {status="RetainedStarOfAccuracyDenied",message="Retained Star of Accuracy unavailable."})
                                    : JsonSerializer.Serialize(new {status="RetainedStarOfAccuracyApplied",x=activeWorld!.X,
                                        y=activeWorld.Y,viewport=ToBrowserViewport(world.GetViewport(activeWorld))});
                                break;
                            case "useTestRetainedMagicShield":
                                bool shieldAuthorized = world.TestRetainedMagicShieldEnabled && activeWorld is not null &&
                                    selectedCharacterId == activeWorld.CharacterId && world.IsCurrent(activeWorld) &&
                                    await characters.CanUseGmtestRetainedSkillAsync(session.AccountId,
                                        activeWorld.CharacterId, GmtestWaterSkill.MagicShield, context.RequestAborted);
                                var shield = world.TryTestRetainedMagicShield(activeWorld, shieldAuthorized);
                                response = shield is null
                                    ? JsonSerializer.Serialize(new { status = "RetainedMagicShieldDenied", message = "Retained Magic Shield unavailable." })
                                    : JsonSerializer.Serialize(new { status = "RetainedMagicShieldApplied", x = activeWorld!.X,
                                        y = activeWorld.Y, viewport = ToBrowserViewport(world.GetViewport(activeWorld)) });
                                break;
                            case "useTestRetainedCure":
                                // Do not accept a client-supplied character, skill grant, amount or target.
                                bool cureAuthorized = world.TestRetainedCureEnabled && activeWorld is not null &&
                                    selectedCharacterId == activeWorld.CharacterId && world.IsCurrent(activeWorld) &&
                                    await characters.CanUseGmtestRetainedCureAsync(session.AccountId,
                                        activeWorld.CharacterId, context.RequestAborted);
                                var cure = world.TryTestRetainedCure(activeWorld, cureAuthorized);
                                response = cure is null
                                    ? JsonSerializer.Serialize(new { status = "RetainedCureDenied", message = "Retained Cure unavailable." })
                                    : JsonSerializer.Serialize(new { status = "RetainedCureApplied", x = activeWorld!.X,
                                        y = activeWorld.Y, viewport = ToBrowserViewport(world.GetViewport(activeWorld)) });
                                break;
                            case "useTestSkill":
                            case "attackMonster":
                                uint monsterId = root.TryGetProperty("entityId", out var monsterField)
                                    && monsterField.ValueKind == JsonValueKind.Number
                                    && monsterField.TryGetUInt32(out uint parsedMonster) ? parsedMonster : 0;
                                var hit = action == "useTestSkill" ? world.TryTestSkill(activeWorld, monsterId) : world.TryTestMonsterHit(activeWorld, monsterId);
                                response = hit is { Drop: { } combinedDrop, TotalExperience: long combinedTotal, ExperienceAwarded: long combinedAward }
                                    ? JsonSerializer.Serialize(new { status = "MonsterHit", entityId = hit.EntityId,
                                        damage = hit.Damage, health = hit.Health, maxHealth = hit.MaxHealth,
                                        defeated = hit.Defeated, x = activeWorld!.X, y = activeWorld.Y,
                                        experienceAwarded = combinedAward, totalExperience = combinedTotal, level = hit.Level, silver = hit.Silver,
                                        drop = ProjectDrop(combinedDrop, activeWorld.CharacterId),
                                        viewport = ToBrowserViewport(world.GetViewport(activeWorld)) })
                                    : hit is { Drop: { } drop }
                                    ? JsonSerializer.Serialize(new { status = "MonsterHit", entityId = hit.EntityId,
                                        damage = hit.Damage, health = hit.Health, maxHealth = hit.MaxHealth,
                                        defeated = hit.Defeated, x = activeWorld!.X, y = activeWorld.Y,
                                        drop = ProjectDrop(drop, activeWorld.CharacterId),
                                        viewport = ToBrowserViewport(world.GetViewport(activeWorld)) })
                                    : hit is { TotalExperience: long total, ExperienceAwarded: long award }
                                    ? JsonSerializer.Serialize(new { status = "MonsterHit", entityId = hit.EntityId,
                                        damage = hit.Damage, health = hit.Health, maxHealth = hit.MaxHealth,
                                        defeated = hit.Defeated, x = activeWorld!.X, y = activeWorld.Y,
                                        experienceAwarded = award, totalExperience = total, level = hit.Level,
                                        viewport = ToBrowserViewport(world.GetViewport(activeWorld)) })
                                    : hit is null
                                    ? JsonSerializer.Serialize(new { status = "MonsterAttackDenied",
                                        message = action == "useTestSkill"
                                             ? "Test skill unavailable. Check range, target and cooldown."
                                             : "Monster unavailable. Move next to a living test monster." })
                                    : JsonSerializer.Serialize(new { status = "MonsterHit", entityId = hit.EntityId,
                                        damage = hit.Damage, health = hit.Health, maxHealth = hit.MaxHealth,
                                        defeated = hit.Defeated, x = activeWorld!.X, y = activeWorld.Y,
                                        viewport = ToBrowserViewport(world.GetViewport(activeWorld)) });
                                break;
                            case "readSilver":
                                long? balance = silverLedger is not null && activeWorld is not null && world.IsCurrent(activeWorld)
                                    ? silverLedger.ReadBalance(activeWorld.CharacterId) : null;
                                response = balance is long value
                                    ? JsonSerializer.Serialize(new { status = "SilverBalance", silver = value })
                                    : JsonSerializer.Serialize(new { status = "SilverDenied" });
                                break;
                            case "listTestRebornSkills":
                                var learnedSkills = testRebornSkillRetention && selectedCharacterId is Guid skillCharacterId
                                    ? await characters.ReadGmtestRebornSkillsAsync(session.AccountId, skillCharacterId, context.RequestAborted)
                                    : null;
                                response = learnedSkills is null
                                    ? JsonSerializer.Serialize(new { status = "RebornSkillsDenied" })
                                    : JsonSerializer.Serialize(new { status = "RebornSkills", skills = learnedSkills.Select(skill =>
                                        new { skill = skill.Skill, retained = skill.Retained }) });
                                break;
                            case "rebornEligibility":
                                var candidate = selectedCharacterId is Guid rebornId
                                    ? await characters.SelectAsync(session.AccountId, rebornId, context.RequestAborted) : null;
                                if (candidate is null || candidate.IsTaoistTraining)
                                {
                                    response = JsonSerializer.Serialize(new { status = "RebornDenied" });
                                    break;
                                }
                                var minimum = RebornPolicy.GetMinimumLevel(candidate.Class, candidate.CompletedRebirths);
                                bool eligible = RebornPolicy.CanReborn(candidate.Class, candidate.Level, candidate.CompletedRebirths);
                                string[] availableRebornClasses = testRebornSkillRetention
                                    ? Enum.GetValues<PlayableClass>().Where(chosen => GmtestRebornSkillPolicy.Supports(candidate.Class, chosen, candidate.CompletedRebirths)).Select(chosen => chosen.ToString()).ToArray()
                                    : Enum.GetNames<PlayableClass>();
                                eligible &= availableRebornClasses.Length > 0;
                                RebornPlan? plan = null;
                                if (root.TryGetProperty("chosenClass",out var choice))
                                {
                                    string? chosenName = choice.ValueKind == JsonValueKind.String ? choice.GetString() : null;
                                    if (chosenName is null || !Enum.GetNames<PlayableClass>().Contains(chosenName) ||
                                        !Enum.TryParse<PlayableClass>(chosenName,out var chosen))
                                    {
                                        response = JsonSerializer.Serialize(new { status = "RebornDenied" });
                                        break;
                                    }
                                    if (eligible && availableRebornClasses.Contains(chosenName)) plan=RebornPolicy.PrepareRebirth(candidate.Class,candidate.Level,candidate.CompletedRebirths,chosen);
                                }
                                response = JsonSerializer.Serialize(new { status = "RebornEligibility",
                                    level = candidate.Level, completedRebirths = candidate.CompletedRebirths,
                                    minimumLevel = minimum, eligible,
                                    availableClasses = availableRebornClasses,
                                    skillRetentionFixture = testRebornSkillRetention,
                                    plan = plan is null ? null : new { chosenClass = plan.ChosenClass.ToString(),
                                        completedRebirthsAfter = plan.CompletedRebirthsAfter },
                                    mutationEnabled = testReborn && (!testNpcReborn || (rebornGuideLease.HasValue &&
                                        activeWorld is not null && activeWorld.LeaseId == rebornGuideLease && activeWorld.CharacterId == candidate.Id &&
                                        world.GetTestNpcDialogue(activeWorld, 1) is not null)), npcRequired = testNpcReborn });
                                break;
                            case "executeTestReborn":
                                if (!testReborn || selectedCharacterId is not Guid transitionId ||
                                    (testNpcReborn ? !rebornGuideLease.HasValue || activeWorld is null ||
                                        activeWorld.LeaseId != rebornGuideLease || activeWorld.CharacterId != transitionId : activeWorld is not null) ||
                                    !root.TryGetProperty("expectedRebirths", out var expectedField) ||
                                    expectedField.ValueKind != JsonValueKind.Number || !expectedField.TryGetInt32(out int expectedRebirths) ||
                                    !root.TryGetProperty("chosenClass", out var chosenField) ||
                                    chosenField.ValueKind != JsonValueKind.String ||
                                    !Enum.GetNames<PlayableClass>().Contains(chosenField.GetString() ?? "") ||
                                    !Enum.TryParse<PlayableClass>(chosenField.GetString(), out var transitionClass))
                                {
                                    response = JsonSerializer.Serialize(new { status = "RebornDenied" });
                                    break;
                                }
                                rebornGuideLease = null;
                                var transformed = await ExecuteRebornAsync(world, characters, session.AccountId,
                                    transitionId, expectedRebirths, transitionClass, context.RequestAborted,
                                    testNpcReborn ? activeWorld : null, rebornEquipmentStore, rebornEquipmentCapacity, testRebornSkillRetention);
                                if (transformed is not null && testNpcReborn) activeWorld = null;
                                response = transformed is null
                                    ? JsonSerializer.Serialize(new { status = "RebornDenied" })
                                    : JsonSerializer.Serialize(new { status = "RebornCompleted",
                                        character = ToBrowserCharacter(transformed), completedRebirths = transformed.CompletedRebirths,
                                        worldLeft = testNpcReborn, testEquipmentEffect = rebornEquipmentCapacity.HasValue });
                                break;
                            case "listGroundDrops":
                                var dropView = world.GetViewport(activeWorld);
                                var drops = items is null || dropView is null || activeWorld is null ? null :
                                    !GmtestMaps.SupportsGroundItems(activeWorld.MapId) ? Array.Empty<TestGroundItem>() :
                                    items.ReadGround(activeWorld.MapId, dropView.OriginX, dropView.OriginY, dropView.Size);
                                response = drops is null
                                    ? JsonSerializer.Serialize(new { status = "GroundDropsDenied" })
                                    : JsonSerializer.Serialize(new { status = "GroundDrops",
                                        drops = drops.Select(d => ProjectDrop(d, activeWorld!.CharacterId)) });
                                break;
                            case "pickupItem":
                                Guid itemId = root.TryGetProperty("itemId", out var itemField) &&
                                    itemField.ValueKind == JsonValueKind.String && itemField.TryGetGuid(out Guid parsedItem)
                                    ? parsedItem : Guid.Empty;
                                var picked = items is not null && testInventoryCapacity is int capacity
                                    ? world.TryTestPickup(activeWorld, itemId, (owner, item, map, reachable) =>
                                        items.TryPickup(owner, item, map, capacity, reachable)) : null;
                                response = picked is null
                                    ? JsonSerializer.Serialize(new { status = "PickupDenied", message = "Item unavailable, out of reach, or inventory full." })
                                    : JsonSerializer.Serialize(new { status = "ItemPickedUp", item = ProjectInventoryItem(picked) });
                                break;
                            case "travelNpc":
                                bool authorizedTravel=activeWorld is not null && activeWorld.LeaseId==travelGuideLease &&
                                    activeWorld.CharacterId==selectedCharacterId && root.EnumerateObject().Count()==1;
                                uint routeNpc=travelNpcId;
                                travelGuideLease=null; travelNpcId=0; scrollGuideLease=null; rebornGuideLease=null;
                                if(authorizedTravel && world.TryTravelNpc(activeWorld,routeNpc,out var traveled) && traveled is not null)
                                {
                                    activeWorld=traveled;
                                    response=JsonSerializer.Serialize(new { status="WorldTraveled",scene=traveled.Scene,mapId=traveled.MapId,
                                        x=traveled.X,y=traveled.Y,viewport=ToBrowserViewport(world.GetViewport(traveled)) });
                                }
                                else response=JsonSerializer.Serialize(new { status="Error",message="Travel unavailable. Open the travel NPC dialogue nearby." });
                                break;
                            case "closeNpc":
                                travelGuideLease=null; travelNpcId=0;
                                scrollGuideLease = null;
                                response = JsonSerializer.Serialize(new { status = "NpcClosed" });
                                break;
                            case "convertScroll":
                                ScrollConversionReceipt? converted = null;
                                if (testScrollConversion && items is not null && testInventoryCapacity is int scrollCapacity &&
                                    activeWorld is not null && activeWorld.LeaseId == scrollGuideLease &&
                                    activeWorld.CharacterId == selectedCharacterId &&
                                    ReadScrollRequest(root) is { } request)
                                {
                                    // The existing World lock revalidates living lease and proximity.
                                    // The configured NPC is the only scroll authority for this fixture.
                                    converted = world.TryTestStorageOperation(activeWorld,null,true,owner =>
                                        items.TryConvertGmtestScroll(owner,request.Operation,request.Family,request.Direction,
                                            request.Inputs,scrollCapacity,new ScrollAccess(VipLevel.None,ScrollAccessRoute.MarketNpc,true,false)), scrollConversion:true);
                                }
                                response = converted is null
                                    ? JsonSerializer.Serialize(new { status = "ScrollConversionDenied" })
                                    : JsonSerializer.Serialize(new { status = "ScrollConverted", operationId = converted.OperationId,
                                        outputIds = converted.OutputIds });
                                break;
                            case "listInventory":
                                var inventory = items is not null && testInventoryCapacity.HasValue &&
                                    activeWorld is not null && world.IsCurrent(activeWorld)
                                    ? items.ReadInventory(activeWorld.CharacterId) : null;
                                response = inventory is null
                                    ? JsonSerializer.Serialize(new { status = "InventoryDenied" })
                                    : JsonSerializer.Serialize(new { status = "Inventory", capacity = testInventoryCapacity, scrollConversionEnabled = testScrollConversion, compositionEnabled = testCompositionThreshold.HasValue,
                                        items = inventory.Select(ProjectInventoryItem) });
                                break;
                            case "composeTestItem":
                                var composition = items is not null && testCompositionThreshold is int compositionThreshold &&
                                    ReadCompositionRequest(root) is { } compositionRequest
                                    ? world.TryTestStorageOperation(activeWorld, null, true, owner =>
                                        items.TryAccumulateGmtestComposition(owner, compositionRequest.Operation,
                                            compositionRequest.Target, compositionRequest.Donors, compositionThreshold)) : null;
                                response = composition is null
                                    ? JsonSerializer.Serialize(new { status = "CompositionDenied" })
                                    : JsonSerializer.Serialize(new { status = "ItemComposed", operationId = composition.OperationId,
                                        itemId = composition.TargetId, revision = composition.Revision, plus = composition.Plus,
                                        progress = composition.Progress, threshold = composition.Threshold });
                                break;
                            case "equipItem":
                            case "unequipItem":
                                bool equip = action == "equipItem";
                                Guid equipmentId = root.TryGetProperty("itemId", out var equipmentField) &&
                                    equipmentField.ValueKind == JsonValueKind.String && equipmentField.TryGetGuid(out Guid parsedEquipment)
                                    ? parsedEquipment : Guid.Empty;
                                long expectedRevision = root.TryGetProperty("revision", out var revisionField) &&
                                    revisionField.ValueKind == JsonValueKind.Number && revisionField.TryGetInt64(out long parsedRevision)
                                    ? parsedRevision : -1;
                                var movedEquipment = testEquipment && items is not null && testInventoryCapacity is int equipCapacity
                                    ? world.TryTestEquipmentMove(activeWorld, equipmentId, (owner, item) =>
                                        items.TryMoveEquipment(owner, item, expectedRevision, equip, equipCapacity)) : null;
                                response = movedEquipment is null
                                    ? JsonSerializer.Serialize(new { status = "EquipmentDenied" })
                                    : JsonSerializer.Serialize(new { status = equip ? "ItemEquipped" : "ItemUnequipped",
                                        item = ProjectEquipment(movedEquipment) });
                                break;
                            case "listEquipment":
                                var equipment = testEquipment && items is not null && activeWorld is not null && world.IsCurrent(activeWorld)
                                    ? items.ReadEquipment(activeWorld.CharacterId) : null;
                                response = equipment is null
                                    ? JsonSerializer.Serialize(new { status = "EquipmentDenied" })
                                    : JsonSerializer.Serialize(new { status = "Equipment", items = equipment.Select(ProjectEquipment) });
                                break;
                            case "shopInfo":
                                response = testShopPrice.HasValue && activeWorld is not null && world.IsCurrent(activeWorld)
                                    ? JsonSerializer.Serialize(new { status="ShopInfo", buyPrice=testShopPrice, sellPrice=testSellPrice })
                                    : JsonSerializer.Serialize(new { status="ShopDenied" });
                                break;
                            case "buyTestToken":
                                var purchase = items is not null && silverLedger is not null && testInventoryCapacity is int shopCapacity &&
                                    testShopPrice is long shopPrice && activeWorld is not null
                                    ? world.TryTestStorageOperation(activeWorld,null,true,owner =>
                                        items.TryPurchaseTestToken(new TestDropIntent(ReadGuid(root,"requestId"),owner,activeWorld.MapId,activeWorld.X,activeWorld.Y),
                                            shopCapacity,shopPrice,silverLedger)) : null;
                                response = purchase is null
                                    ? JsonSerializer.Serialize(new { status = "ShopDenied" })
                                    : JsonSerializer.Serialize(new { status = "ShopPurchased", itemId=purchase.ItemId });
                                break;
                            case "sellTestToken":
                                var sale = items is not null && silverLedger is not null && testSellPrice is long salePrice
                                    ? world.TryTestStorageOperation(activeWorld,null,true,owner =>
                                        items.TrySellTestToken(owner,ReadGuid(root,"itemId"),ReadRevision(root),ReadGuid(root,"requestId"),salePrice,silverLedger)) : null;
                                response = sale is null
                                    ? JsonSerializer.Serialize(new { status = "SaleDenied" })
                                    : JsonSerializer.Serialize(new { status = "ShopSold", itemId=sale.ItemId });
                                break;
                            case "depositWarehouse":
                            case "withdrawWarehouse":
                                bool deposit = action == "depositWarehouse";
                                var stored = items is not null && testInventoryCapacity is int invCapacity &&
                                    warehouseCapacity is int whCapacity
                                    ? world.TryTestStorageOperation(activeWorld, null, true, owner =>
                                        items.TryMoveWarehouse(owner, ReadGuid(root,"itemId"), ReadRevision(root),
                                            deposit, invCapacity, whCapacity)) : null;
                                response = stored is null
                                    ? JsonSerializer.Serialize(new { status = "WarehouseDenied" })
                                    : JsonSerializer.Serialize(new { status = deposit ? "ItemDeposited" : "ItemWithdrawn",
                                        item = ProjectWarehouse(stored) });
                                break;
                            case "listWarehouse":
                                var storedItems = items is not null && warehouseCapacity.HasValue &&
                                    activeWorld is not null && world.IsCurrent(activeWorld)
                                    ? world.MarketHuntingFixture
                                        ? world.TryTestStorageOperation(activeWorld, null, true, items.ReadWarehouse)
                                        : items.ReadWarehouse(activeWorld.CharacterId)
                                    : null;
                                response = storedItems is null ? JsonSerializer.Serialize(new { status = "WarehouseDenied" })
                                    : JsonSerializer.Serialize(new { status = "Warehouse", items = storedItems.Select(ProjectWarehouse) });
                                break;
                            case "offerTrade":
                                Guid peer = ReadGuid(root,"recipientId");
                                var offer = testTrade && items is not null && peer != Guid.Empty
                                    ? world.TryTestStorageOperation(activeWorld, peer, false, owner =>
                                        items.TryOffer(owner,peer,ReadGuid(root,"itemId"),ReadRevision(root))) : null;
                                response = offer is null ? JsonSerializer.Serialize(new { status = "TradeDenied" })
                                    : JsonSerializer.Serialize(new { status = "TradeOffered", offer = ProjectTrade(offer) });
                                break;
                            case "acceptTrade":
                                Guid sender = ReadGuid(root,"senderId");
                                var accepted = testTrade && items is not null && testInventoryCapacity is int tradeCapacity && sender != Guid.Empty
                                    ? world.TryTestStorageOperation(activeWorld,sender,false,owner =>
                                        items.TryAccept(owner,sender,ReadGuid(root,"offerId"),tradeCapacity)) : null;
                                response = accepted is null ? JsonSerializer.Serialize(new { status = "TradeDenied" })
                                    : JsonSerializer.Serialize(new { status = "TradeAccepted", offer = ProjectTrade(accepted) });
                                break;
                            case "cancelTrade":
                                bool cancelled = testTrade && items is not null &&
                                    world.TryTestStorageOperation(activeWorld,null,false,owner =>
                                        items.CancelOffer(owner,ReadGuid(root,"offerId")) ? new object() : null) is not null;
                                response = JsonSerializer.Serialize(new { status = cancelled ? "TradeCancelled" : "TradeDenied" });
                                break;
                            case "listTradeOffers":
                                var offers = testTrade && items is not null && activeWorld is not null && world.IsCurrent(activeWorld)
                                    ? items.ReadOffers(activeWorld.CharacterId) : null;
                                response = offers is null ? JsonSerializer.Serialize(new { status = "TradeDenied" })
                                    : JsonSerializer.Serialize(new { status = "TradeOffers", offers = offers.Select(ProjectTrade) });
                                break;
                            case "revive":
                                Guid deathId = root.TryGetProperty("deathId", out var deathField) &&
                                    deathField.ValueKind == JsonValueKind.String &&
                                    deathField.TryGetGuid(out Guid parsedDeath) ? parsedDeath : Guid.Empty;
                                if (world.TryTestRevive(activeWorld, deathId, out var revived) && revived is not null)
                                {
                                    activeWorld = revived;
                                    response = JsonSerializer.Serialize(new { status = "PlayerRevived",
                                        scene = revived.Scene, x = revived.X, y = revived.Y,
                                        mapId = revived.MapId, viewport = ToBrowserViewport(world.GetViewport(revived)) });
                                }
                                else response = JsonSerializer.Serialize(new { status = "ReviveDenied",
                                    message = "Revive unavailable. Wait until your character is ready." });
                                break;
                            case "worldView":
                                // Request/response only, no unsolicited concurrent socket writes.
                                // The browser permits one outstanding view request per session.
                                var view = world.GetViewport(activeWorld);
                                response = JsonSerializer.Serialize(new
                                {
                                    status = "WorldView", viewport = ToBrowserViewport(view), mapId=activeWorld?.MapId,
                                    x = activeWorld?.X, y = activeWorld?.Y
                                });
                                break;
                            case "leaveWorld":
                                rebornGuideLease = null;
                                bool wasTwinCity = activeWorld?.MapId == GameMapIndex.TwinCityMapId;
                                bool left = world.Leave(activeWorld);
                                activeWorld = null;
                                response = JsonSerializer.Serialize(new
                                    { status = left ? "WorldLeft" : "Error",
                                        message = left
                                            ? (wasTwinCity ? "Left Twin City GMTest entry." : "Left GMTest sandbox.")
                                            : "No active world session." });
                                break;
                            default:
                                response = JsonSerializer.Serialize(new
                                    { status = "Error", message = "Unsupported command." });
                                break;
                        }
                    }
                    catch (JsonException)
                    {
                        response = JsonSerializer.Serialize(new
                            { status = "Error", message = "Invalid request." });
                    }
                    catch (Exception error) when (error is DbException or TimeoutException)
                    {
                        // A storage operation can fail after commit. Reconnect reads
                        // durable state instead of retrying a possibly applied action.
                        await socket.CloseOutputAsync(WebSocketCloseStatus.InternalServerError,
                            "Character storage unavailable. Reconnect to continue.", context.RequestAborted);
                        break;
                    }
                    await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(response)),
                        WebSocketMessageType.Text, true, context.RequestAborted);
                    continue;
                }
                // Reject unsupported or incomplete frames.
                await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,
                    "Game commands are not available.", CancellationToken.None);
                break;
            }
            }
            finally
            {
                // Lease release is fenced: a stale transport cannot evict a newer session.
                world.Leave(activeWorld);
            }
        });

        try
        {
            await application.StartAsync(cancellationToken);
            return new BrowserLoginHost(application);
        }
        catch
        {
            await application.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _application.StopAsync();
        await _application.DisposeAsync();
    }

    private static object? ToBrowserViewport(WorldViewport? view)
    {
        if (view is null) return null;
        var projection = new { originX = view.OriginX, originY = view.OriginY,
            size = view.Size, rows = view.Rows,
            peers = view.Peers.Select(p => new { id = p.CharacterId, name = p.Name, x = p.X, y = p.Y }),
            peersTruncated = view.PeersTruncated,
            entities = view.Entities.Select(e => e.Response is { } cue
                ? (object)new { id = e.Id, kind = "monster", name = e.Name, x = e.X, y = e.Y,
                    health = e.Health, maxHealth = e.MaxHealth,
                    response = new { sequence = cue.Sequence, targetX = cue.TargetX, targetY = cue.TargetY } }
                : new { id = e.Id, kind = e.Kind == WorldEntityKind.Npc ? "npc" : "monster",
                    name = e.Name, x = e.X, y = e.Y, health = e.Health, maxHealth = e.MaxHealth }),
            entitiesTruncated = view.EntitiesTruncated,
            portal = view.Portal is { } portal ? new { x = portal.X, y = portal.Y,
                destinationMapId = portal.DestinationMapId, destinationScene = portal.DestinationScene } : null };
        return view.PlayerVitals is { } vitals
            ? (object)new { projection.originX, projection.originY, projection.size, projection.rows,
                projection.peers, projection.peersTruncated, projection.entities, projection.entitiesTruncated, projection.portal,
                playerVitals = vitals.DeathId is Guid deathId
                    ? (object)new { health = vitals.Health, maxHealth = vitals.MaxHealth, defeated = vitals.Defeated,
                        deathId, reviveReady = vitals.ReviveReady, testMagicShieldActive = vitals.TestMagicShieldActive, testStigmaActive = vitals.TestStigmaActive, testStarOfAccuracyActive = vitals.TestStarOfAccuracyActive }
                    : new { health = vitals.Health, maxHealth = vitals.MaxHealth, defeated = vitals.Defeated, testMagicShieldActive = vitals.TestMagicShieldActive, testStigmaActive = vitals.TestStigmaActive, testStarOfAccuracyActive = vitals.TestStarOfAccuracyActive } }
            : projection;
    }

    private static Task<GameCharacter?> ExecuteTaoistSpecializationAsync(WorldSessionRegistry world,
        PostgresCharacterStore characters, string accountId, Guid characterId, PlayableClass chosenClass,
        CancellationToken cancellationToken) =>
        world.TryRunOutOfWorldAsync(characterId, () =>
            characters.TrySpecializeTaoistAsync(accountId, characterId, chosenClass, cancellationToken));

    private static Task<GameCharacter?> ExecuteRebornAsync(WorldSessionRegistry world,
        PostgresCharacterStore characters, string accountId, Guid characterId, int expectedRebirths,
        PlayableClass chosenClass, CancellationToken cancellationToken, WorldEntry? npcLease = null,
        PostgresItemStore? equipmentStore = null, int? equipmentCapacity = null, bool testSkillRetention = false)
    {
        Task<GameCharacter?> Apply() => characters.TryApplyGmtestRebirthAsync(
            accountId, characterId, expectedRebirths, chosenClass, cancellationToken,
            equipmentStore is not null && equipmentCapacity is int capacity
                ? (tx,id) => equipmentStore.ApplyGmtestRebornEquipment(tx,id,capacity) : null, testSkillRetention);
        return npcLease is null ? world.TryRunOutOfWorldAsync(characterId, Apply) :
            world.TryRunAtTestGuideAsync(npcLease, Apply);
    }

    private static (Guid Operation,ScrollFamily Family,ScrollDirection Direction,ScrollConversionInput[] Inputs)?
        ReadScrollRequest(JsonElement root)
    {
        if (root.EnumerateObject().Any(p=>p.Name is not ("action" or "operationId" or "family" or "direction" or "inputs")) ||
            root.EnumerateObject().GroupBy(p=>p.Name).Any(g=>g.Count()!=1) ||
            ReadGuid(root,"operationId")==Guid.Empty ||
            !root.TryGetProperty("family",out var familyField) || familyField.ValueKind!=JsonValueKind.String ||
            !Enum.GetNames<ScrollFamily>().Contains(familyField.GetString()) ||
            !Enum.TryParse<ScrollFamily>(familyField.GetString(),out var family) ||
            !root.TryGetProperty("direction",out var directionField) || directionField.ValueKind!=JsonValueKind.String ||
            !Enum.GetNames<ScrollDirection>().Contains(directionField.GetString()) ||
            !Enum.TryParse<ScrollDirection>(directionField.GetString(),out var direction) ||
            !root.TryGetProperty("inputs",out var inputField) || inputField.ValueKind!=JsonValueKind.Array ||
            ScrollConversionPolicy.Recipe(family,direction) is not { } recipe ||
            inputField.GetArrayLength()!=recipe.InputCount) return null;
        var inputs=new List<ScrollConversionInput>();
        foreach(var input in inputField.EnumerateArray())
        {
            if(input.ValueKind!=JsonValueKind.Object || input.EnumerateObject().Count()!=2 ||
                input.EnumerateObject().Any(p=>p.Name is not ("itemId" or "revision"))) return null;
            Guid id=ReadGuid(input,"itemId");
            long revision=ReadRevision(input);
            if(id==Guid.Empty || revision<0) return null;
            inputs.Add(new(id,revision));
        }
        return (ReadGuid(root,"operationId"),family,direction,inputs.ToArray());
    }

    private static (Guid Operation, GmtestCompositionInput Target, GmtestCompositionInput[] Donors)?
        ReadCompositionRequest(JsonElement root)
    {
        if (root.EnumerateObject().Count() != 5 ||
            root.EnumerateObject().Any(p => p.Name is not ("action" or "operationId" or "itemId" or "revision" or "donors")) ||
            root.EnumerateObject().Select(p => p.Name).Distinct().Count() != 5 ||
            !root.TryGetProperty("donors", out var donorField) || donorField.ValueKind != JsonValueKind.Array ||
            donorField.GetArrayLength() is < 1 or > 15)
            return null;
        var donors = new List<GmtestCompositionInput>();
        foreach (var donor in donorField.EnumerateArray())
        {
            if (donor.ValueKind != JsonValueKind.Object || donor.EnumerateObject().Count() != 2 ||
                donor.EnumerateObject().Any(p => p.Name is not ("itemId" or "revision")))
                return null;
            donors.Add(new(ReadGuid(donor, "itemId"), ReadRevision(donor)));
        }
        return (ReadGuid(root, "operationId"), new(ReadGuid(root, "itemId"), ReadRevision(root)), donors.ToArray());
    }

    private static Guid ReadGuid(JsonElement root,string property) =>
        root.TryGetProperty(property,out var field) && field.ValueKind==JsonValueKind.String &&
        field.TryGetGuid(out Guid id) ? id : Guid.Empty;

    private static long ReadRevision(JsonElement root) =>
        root.TryGetProperty("revision",out var field) && field.ValueKind==JsonValueKind.Number &&
        field.TryGetInt64(out long revision) ? revision : -1;

    private static object ProjectWarehouse(TestWarehouseItem item) => new
    {
        id=item.ItemId,name=GmtestItemCatalogue.Describe(item.Template).Name,
        templateKey=(int)item.Template,itemType=GmtestItemCatalogue.Describe(item.Template).Type,
        revision=item.Revision,deposited=item.Deposited,slot=item.Slot,
        plus=item.Plus,minusMagnitude=item.MinusMagnitude,
        compositionProgress=item.CompositionProgress,compositionThreshold=item.CompositionThreshold
    };

    private static object ProjectTrade(TestTradeOffer offer) => new
    {
        id=offer.OfferId,itemId=offer.ItemId,senderId=offer.SenderId,recipientId=offer.RecipientId,
        revision=offer.ExpectedRevision,state=offer.State,resultSlot=offer.ResultSlot,
        itemAvailable=offer.ItemAvailable,plus=offer.Plus,minusMagnitude=offer.MinusMagnitude,
        templateKey=offer.Template is { } template ? (int?)template : null,
        name=offer.Template is { } named ? GmtestItemCatalogue.Describe(named).Name : null,
        itemType=offer.Template is { } typed ? GmtestItemCatalogue.Describe(typed).Type : null,
        compositionProgress=offer.CompositionProgress,compositionThreshold=offer.CompositionThreshold
    };

    private static object ProjectInventoryItem(TestInventoryItem item) =>
        new { id = item.ItemId, name = GmtestItemCatalogue.Describe(item.Template).Name,
            templateKey=(int)item.Template,itemType=GmtestItemCatalogue.Describe(item.Template).Type,
            slot = item.Slot, revision = item.Revision,
            plus = item.Plus, minusMagnitude = item.MinusMagnitude,
            compositionProgress = item.CompositionProgress, compositionThreshold = item.CompositionThreshold };

    private static object ProjectEquipment(TestEquipmentMove item) => new
    {
        // The existing equipment transaction only permits template 0.
        id = item.ItemId, name = GmtestItemCatalogue.Describe(GmtestItemTemplate.TestAccessory).Name,
        templateKey=(int)GmtestItemTemplate.TestAccessory,itemType=GmtestItemCatalogue.Describe(GmtestItemTemplate.TestAccessory).Type,
        revision = item.Revision, equipped = item.Equipped,
        equipmentSlot = item.Equipped ? "TestAccessory" : null, inventorySlot = item.InventorySlot,
        plus=item.Plus,minusMagnitude=item.MinusMagnitude,
        compositionProgress=item.CompositionProgress,compositionThreshold=item.CompositionThreshold
    };

    private static object ProjectDrop(TestGroundItem drop, Guid viewer) => new
    {
        id = drop.ItemId, name = GmtestItemCatalogue.Describe(drop.Intent.Template).Name,
        templateKey=(int)drop.Intent.Template,itemType=GmtestItemCatalogue.Describe(drop.Intent.Template).Type,
        x = drop.Intent.X, y = drop.Intent.Y,
        reservedForYou = drop.Intent.CharacterId == viewer
    };

    private static object? ToBrowserCharacter(GameCharacter? value) =>
        value is null ? null : new
        {
            id = value.Id,
            name = value.Name,
            @class = value.IsTaoistTraining ? -1 : (int)value.Class,
            taoistTraining = value.IsTaoistTraining,
            level = value.Level,
            experience = value.Experience
        };

    private sealed record BrowserCredentials(string? Login, string? Password, string? ClientVersion);
    private sealed record BrowserTransportSession(Guid Id, string AccountId);

    private const string LoginPage = """
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>Classic Evolution — Development Login</title>
          <style>
            body { font: 16px system-ui, sans-serif; background: #141824; color: #f0f3f8; margin: 0; }
            main { max-width: 660px; margin: 4vh auto; padding: 24px; background: #252b3a; border-radius: 12px; }
            label { display: block; margin-top: 16px; }
            input { width: 100%; box-sizing: border-box; padding: 12px; margin-top: 6px; }
            button { margin-top: 20px; padding: 12px 20px; cursor: pointer; }
            #status { min-height: 2em; }
            small { color: #b6c0d0; }
            #world-view { margin: 16px 0; }
            #terrain-map { display: block; width: 100%; height: auto; border: 1px solid #64748b; border-radius: 5px; }
            #terrain-map[hidden] { display: none; }
            #world-map { display: block; width: 100%; max-width: 504px; height: auto; background: #111827; border: 1px solid #64748b; border-radius: 5px; touch-action: manipulation; }
            #map-legend { display: flex; flex-wrap: wrap; gap: 12px; font-size: 13px; margin: 10px 0; }
            .swatch { display: inline-block; width: 12px; height: 12px; margin-right: 5px; border: 1px solid #8996a8; }
            #movement button { margin: 4px 3px; padding: 10px 14px; }
            #world-map:focus-visible { outline: 2px solid #f8c86a; }
            #item-panel { margin: 16px 0; padding: 14px; border: 1px solid #536176; border-radius: 7px; background: #1b2230; }
            #item-panel h2 { margin: 0; font-size: 19px; color: #f8c86a; }
            #item-panel h3 { font-size: 14px; margin: 14px 0 6px; }
            #item-panel button { margin: 0; padding: 7px 12px; font-size: 13px; }
            #item-panel button:disabled { cursor: default; opacity: .55; }
            #item-panel ul { list-style: none; padding: 0; margin: 0; }
            #item-panel li { display: flex; align-items: center; justify-content: space-between; gap: 8px; padding: 7px 8px; border: 1px solid #394558; border-radius: 4px; margin: 4px 0; }
            #item-panel .item-heading { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
            #item-status { min-height: 1.4em; margin: 8px 0; font-size: 13px; color: #d8e1ee; }
            #item-panel small { display: block; font-size: 12px; }
            [hidden] { display: none !important; }
            #sign-out, #debug-toggle { display: none; }
            body[data-screen="character"] #sign-out, body[data-screen="world"] #sign-out,
            body[data-screen="world"] #debug-toggle { display: inline-block; }
            body:not([data-screen="login"]) #login-form, body:not([data-screen="login"]) #login-heading { display: none; }
            body[data-screen="world"] main { max-width: none; margin: 0; min-height: 100vh; box-sizing: border-box; padding: 12px clamp(12px,2vw,28px); border-radius: 0; background: #151b27; }
            body[data-screen="world"] h1 { font-size: 18px; margin: 0; }
            body[data-screen="world"] #status { min-height: 1.3em; margin: 6px 0; font-size: 13px; }
            body[data-screen="world"] #select-character, body[data-screen="world"] #login-footer { display: none; }
            body[data-screen="world"] #character-description, body[data-screen="world"] #world-scene,
            body[data-screen="world"] #player-vitals { display: inline-block; margin: 4px 12px 4px 0; font-size: 14px; }
            body[data-screen="world"] #world-view { margin: 8px 0; }
            body[data-screen="world"] #world-view > h2 { font-size: 15px; margin: 6px 0; color: #d8e1ee; }
            body[data-screen="world"] #terrain-map { width: min(100%, max(280px, calc((100vh - 210px) * 1.5))); margin: 0 auto; cursor: crosshair; }
            body[data-screen="world"] button { margin-top: 6px; padding: 8px 12px; }
            body[data-screen="world"] #terrain-status { font-size: 12px; color: #b6c0d0; text-align: center; }
            body[data-screen="world"][data-debug="off"][data-terrain="on"] #collision-details,
            body[data-screen="world"][data-debug="off"][data-terrain="on"] #movement,
            body[data-screen="world"][data-debug="off"][data-terrain="on"] #npc-targets,
            body[data-screen="world"][data-debug="off"][data-terrain="on"] #monster-targets button[data-monster-id],
            body[data-screen="world"][data-debug="off"] #world-peers,
            body[data-screen="world"][data-debug="off"] #world-entities,
            body[data-screen="world"][data-debug="off"] #terrain-status,
            body[data-screen="world"][data-debug="off"] #debug-help { display: none; }
            #world-help { display: none; }
            body[data-screen="world"] #world-help { display: block; margin: 8px 0; font-size: 13px; }
            body[data-screen="world"] #npc-dialogue { border: 1px solid #64748b; padding: 12px; background: #252b3a; }
            body[data-screen="world"] #combat-result { min-height: 1.3em; margin: 6px 0; }
          </style>
        </head>
        <body data-screen="login" data-debug="off" data-terrain="off">
        <main>
          <h1>Classic Evolution</h1>
          <p id="login-heading">Development Login</p>
          <button id="sign-out" type="button">Sign out</button>
          <button id="debug-toggle" type="button" aria-pressed="false">Show diagnostics</button>
          <form id="login-form">
            <label>Username<input name="login" autocomplete="username" maxlength="128" required></label>
            <label>Password<input name="password" type="password" autocomplete="current-password" maxlength="1024" required></label>
            <button type="submit">Sign in</button>
          </form>
          <p id="status" role="status" aria-live="polite"></p>
          <section id="character-panel" hidden>
            <form id="create-character">
              <label>Character name<input name="name" minlength="3" maxlength="16" pattern="[A-Za-z0-9]+" required></label>
              <label>Class<select name="className">
                <option>Trojan</option><option>Warrior</option><option>Archer</option>
                <option>WaterTaoist</option><option>FireTaoist</option><option>Ninja</option>
              </select></label>
              <button type="submit">Create Character</button>
            </form>
            <div id="character-details" hidden>
              <p id="character-description"></p>
              <button id="select-character" type="button">Select Character</button>
              <section id="taoist-training-panel" hidden>
                <p>Choose your Taoist specialization at level 40.</p>
                <label>Specialization<select id="taoist-choice"><option value="WaterTaoist">Water Taoist</option><option value="FireTaoist">Fire Taoist</option></select></label>
                <button id="taoist-specialize" type="button">Confirm Specialization</button>
              </section>
              <button id="enter-world" type="button" hidden>Enter GMTest Sandbox</button>
              <button id="leave-world" type="button" hidden>Leave Sandbox</button>
              <section id="reborn-panel" data-reborn="off" data-npc-reborn="off" hidden aria-label="GMTest Reborn">
                <h2>GMTest Reborn</h2>
                <p id="reborn-status" role="status" aria-live="polite"></p>
                <label>New class<select id="reborn-class" disabled></select></label>
                <label><input id="reborn-confirm" type="checkbox" disabled> I confirm the test character reset to level 15 and zero EXP.</label>
                <button id="reborn-execute" type="button" disabled>Confirm Test Reborn</button>
                <button id="reborn-refresh" type="button">Refresh Eligibility</button>
                <small>Test Reborn resets class, level and EXP. Enabled fixtures may return equipment to inventory and retain eligible learned skills. No production stat or quest effects.</small>
              </section>
              <p id="world-scene" role="status"></p>
              <p id="player-vitals" role="status" hidden></p>
              <button id="revive-player" type="button" hidden disabled>Revive</button>
               <button id="retained-cure" type="button" hidden disabled>Use Retained Cure</button>
               <button id="retained-shield" type="button" hidden disabled>Use Retained Magic Shield</button>
               <p id="retained-shield-state" role="status" hidden></p>
               <button id="retained-stigma" type="button" hidden disabled>Use Retained Stigma</button>
               <p id="retained-stigma-state" role="status" hidden></p>
              <section id="world-view" hidden>
                <h2>Twin City — World View</h2>
                <canvas id="terrain-map" width="768" height="512" tabindex="0" hidden aria-label="Local Twin City terrain and server-confirmed positions"></canvas>
                <p id="terrain-status" hidden>Local terrain preview — character markers only.</p>
                <details id="collision-details" open><summary>Collision view (debug)</summary>
                <canvas id="world-map" width="504" height="504" tabindex="0" aria-label="Twin City collision map and your character"></canvas>
                <div id="map-legend">
                  <span><i class="swatch" style="background:#48614e"></i>Open tile</span>
                  <span><i class="swatch" style="background:#554354"></i>Blocked tile</span>
                  <span><i class="swatch" style="background:#f8c86a"></i>Your character</span>
                  <span><i class="swatch" style="background:#70bfff"></i>Other character</span>
                </div>
                </details>
                <p id="world-peers">Nearby characters: none</p>
                <p id="world-entities">Nearby NPCs and monsters: none</p>
                <div id="npc-targets" aria-label="Nearby NPCs"></div>
                <div id="monster-targets" data-skill="off" aria-label="Nearby test monsters"></div>
                <p id="combat-result" role="status"></p>
                <p id="silver-balance" data-silver="off" role="status" aria-live="polite" hidden></p>
                <section id="item-panel" data-items="off" data-inventory="off" data-equipment="off" data-warehouse="off" data-trade="off" data-composition="off" data-shop-price="off" data-sell-price="off" data-state="idle" hidden aria-label="GMTest items">
                  <div class="item-heading"><h2>Items</h2><button id="refresh-items" type="button">Refresh</button></div>
                  <p id="item-status" role="status" aria-live="polite"></p>
                  <h3>Nearby ground items</h3><ul id="ground-items"></ul>
                  <div id="inventory-section" hidden><h3 id="inventory-heading">Inventory</h3><ul id="inventory-items"></ul></div>
                  <div id="equipment-section" hidden><h3>Equipment</h3><ul id="equipment-items"></ul></div>
                  <div id="warehouse-section" hidden><h3>Warehouse</h3><small>Move next to the Test Guide to deposit or withdraw.</small><ul id="warehouse-items"></ul></div>
                  <div id="trade-section" hidden><h3>Trade</h3>
                    <label>Trade recipient<select id="trade-recipient"><option value="">Choose a nearby player</option></select></label>
                    <small>Free GMTest item transfers only. Choose a nearby player and offer an inventory item. Refresh to check new offers.</small>
                    <ul id="trade-offers"></ul>
                  </div>
                  <div id="shop-section" hidden><h3>Test Shop</h3><small>Move next to the Test Guide to buy a GMTest token.</small><button id="buy-test-token" type="button">Buy</button></div>
                  <div id="composition-section" hidden><h3>Test Composition</h3>
                    <label>Donor to consume <select id="composition-donor"></select></label>
                    <small>At the Test Guide, choose a donor and select Compose on a different inventory item.</small>
                  </div>
                  <small>GMTest items only. Item ownership and location are confirmed by the server. No equipment stat effects.</small>
                </section>
                <section id="npc-dialogue" hidden aria-label="NPC dialogue">
                  <h2 id="npc-title"></h2>
                  <p id="npc-text"></p>
                  <div id="scroll-conversion" hidden>
                    <p>GMTest Market Scroll Conversion (Test Guide)</p>
                    <small>Pack the first ten matching inventory items, or unpack the first matching scroll. Inventory only.</small>
                    <button type="button" data-scroll-family="Meteor" data-scroll-direction="Pack">Pack Meteors</button>
                    <button type="button" data-scroll-family="Meteor" data-scroll-direction="Unpack">Unpack Meteor Scroll</button>
                    <button type="button" data-scroll-family="DragonBall" data-scroll-direction="Pack">Pack DragonBalls</button>
                    <button type="button" data-scroll-family="DragonBall" data-scroll-direction="Unpack">Unpack DragonBall Scroll</button>
                  </div>
                  <button id="npc-travel" type="button" hidden>Travel</button>
                  <button id="npc-close" type="button">Close</button>
                </section>
                <small id="world-help">Click terrain to walk. Hold Ctrl and click terrain to jump when enabled. Click a monster to attack or a guide to talk.</small>
                <button type="button" id="jump-target" aria-pressed="false" hidden>Choose jump tile</button>
                <small id="debug-help">Server-confirmed position only. Development collision view, not original terrain art.</small>
              </section>
              <div id="movement" hidden aria-label="GMTest movement">
                <button type="button" data-direction="north">North</button>
                <button type="button" data-direction="west">West</button>
                <button type="button" data-direction="east">East</button>
                <button type="button" data-direction="south">South</button>
              </div>
            </div>
          </section>
          <small id="login-footer">Private GMTest only. Collision-map view and test steps. Local terrain art requires an opt-in verified image. Optional local C3 idle and walk previews. Production equipment, Old Jump and production combat are not available. Optional test-monster hits are not gameplay balance.</small>
        </main>
        <script>
          const clientVersion = '__CCE_RELEASE_VERSION__';
          const form = document.getElementById('login-form');
          const status = document.getElementById('status');
          let gameConnection;
          let currentCharacter;
          const screen = document.body.dataset;
          const collisionDetails = document.getElementById('collision-details');
          const debugToggle = document.getElementById('debug-toggle');
          function setScreen(value) {
            screen.screen = value;
            if(value !== 'world') setTerrainAvailable(false);
          }
          function setTerrainAvailable(available) {
            const next = available ? 'on' : 'off';
            if(screen.terrain === next) return;
            screen.terrain = next;
            collisionDetails.open = !available || screen.debug === 'on';
          }
          function setDiagnostics(enabled) {
            screen.debug=enabled?'on':'off';
            debugToggle.setAttribute('aria-pressed',String(enabled));
            debugToggle.textContent=enabled?'Hide diagnostics':'Show diagnostics';
            collisionDetails.open=enabled || screen.terrain==='off';
          }
          debugToggle.addEventListener('click',()=>setDiagnostics(screen.debug!=='on'));
          document.getElementById('sign-out').addEventListener('click',()=>{
            gameConnection?.close();
          });
          const movement = document.getElementById('movement');
          const worldView = document.getElementById('world-view');
          const worldMap = document.getElementById('world-map');
          const ctx = worldMap.getContext('2d');
          const peerList = document.getElementById('world-peers');
          const entityList = document.getElementById('world-entities');
          const npcTargets = document.getElementById('npc-targets');
          const npcDialogue = document.getElementById('npc-dialogue');
          const npcTitle = document.getElementById('npc-title');
          const npcText = document.getElementById('npc-text');
          const npcTravel = document.getElementById('npc-travel');
          const monsterTargets=document.getElementById('monster-targets');
          const combatResult=document.getElementById('combat-result');
          const silverBalance=document.getElementById('silver-balance');
          const silverEnabled=silverBalance.dataset.silver==='on';
          let silverPending=false, silverRefreshAgain=false;
          function clearSilver() {
            silverPending=false; silverRefreshAgain=false;
            silverBalance.hidden=true; silverBalance.textContent='';
          }
          function refreshSilver() {
            if(!silverEnabled || !visibleWorld || gameConnection?.readyState!==WebSocket.OPEN) return;
            if(silverPending) { silverRefreshAgain=true; return; }
            silverPending=true;
            silverBalance.hidden=false;
            silverBalance.textContent='Silver: loading...';
            gameConnection.send(JSON.stringify({action:'readSilver'}));
          }
          function receiveSilver(result) {
            if(result.status!=='SilverBalance' && result.status!=='SilverDenied') return false;
            if(!visibleWorld || !silverPending) return true;
            silverPending=false;
            silverBalance.textContent=result.status==='SilverBalance' && Number.isSafeInteger(result.silver) && result.silver>=0
              ? 'Silver: '+result.silver : 'Silver unavailable.';
            if(silverRefreshAgain) { silverRefreshAgain=false; refreshSilver(); }
            return true;
          }
          const itemPanel=document.getElementById('item-panel');
          const itemStatus=document.getElementById('item-status');
          const groundItems=document.getElementById('ground-items');
          const inventoryItems=document.getElementById('inventory-items');
          const equipmentItems=document.getElementById('equipment-items');
          const warehouseItems=document.getElementById('warehouse-items');
          const warehouseEnabled=itemPanel.dataset.warehouse==='on';
          const tradeEnabled=itemPanel.dataset.trade==='on';
          const compositionEnabled=itemPanel.dataset.composition==='on';
          const compositionDonor=document.getElementById('composition-donor');
          function renderCompositionDonors(items) {
            const selected=compositionDonor.value;
            compositionDonor.replaceChildren(new Option('Choose an inventory item',''));
            if(!compositionEnabled) return;
            for(const item of items) compositionDonor.add(new Option(item.name+' (slot '+(item.slot+1)+')',item.id));
            if(items.some(item=>item.id===selected)) compositionDonor.value=selected;
          }
          compositionDonor.addEventListener('change',itemBusy);
          const shopPrice=Number(itemPanel.dataset.shopPrice);
          const shopEnabled=Number.isSafeInteger(shopPrice) && shopPrice>0;
          const sellPrice=Number(itemPanel.dataset.sellPrice);
          const sellEnabled=shopEnabled && Number.isSafeInteger(sellPrice) && sellPrice>0;
          function shopRequestId() {
            const bytes=crypto.getRandomValues(new Uint8Array(16));
            bytes[6]=(bytes[6]&15)|64; bytes[8]=(bytes[8]&63)|128;
            const hex=Array.from(bytes,b=>b.toString(16).padStart(2,'0')).join('');
            return hex.slice(0,8)+'-'+hex.slice(8,12)+'-'+hex.slice(12,16)+'-'+hex.slice(16,20)+'-'+hex.slice(20);
          }
          const shopButton=document.getElementById('buy-test-token');
          if(shopEnabled) shopButton.textContent='Buy GMTest token ('+shopPrice+' Silver)';
          shopButton.addEventListener('click',()=>{
            if(shopEnabled && !shopButton.disabled) requestItem({action:'buyTestToken',requestId:shopRequestId()});
          });
          const tradeOffers=document.getElementById('trade-offers');
          const tradeRecipient=document.getElementById('trade-recipient');
          let tradePeerKey='';
          function renderTradePeers(peers) {
            if(!tradeEnabled) return;
            const key=JSON.stringify(peers.map(p=>[p.id,p.name]));
            if(key===tradePeerKey) return;
            tradePeerKey=key;
            const selected=tradeRecipient.value;
            const placeholder=document.createElement('option');
            placeholder.value=''; placeholder.textContent='Choose a nearby player';
            tradeRecipient.replaceChildren(placeholder,...peers.map(p=>{
              const option=document.createElement('option');
              option.value=p.id; option.textContent=p.name; return option;
            }));
            if(peers.some(p=>p.id===selected)) tradeRecipient.value=selected;
            itemBusy();
          }
          tradeRecipient.addEventListener('change',itemBusy);
          function renderTradeOffers(rows, unavailable) {
            tradeOffers.replaceChildren();
            if(!Array.isArray(rows) || !rows.length) {
              const li=document.createElement('li');
              li.textContent=unavailable?'Trade offers unavailable.':'No pending offers.';
              tradeOffers.append(li); return;
            }
            for(const offer of rows) {
              if(!currentCharacter || offer.state!=='Pending' || typeof offer.id!=='string' || typeof offer.itemId!=='string') continue;
              const outgoing=offer.senderId===currentCharacter.id;
              const incoming=offer.recipientId===currentCharacter.id;
              if(!outgoing && !incoming) continue;
              const other=outgoing?offer.recipientId:offer.senderId;
              const peer=(visibleWorld?.view.peers||[]).find(p=>p.id===other);
              const li=document.createElement('li');
              li.dataset.offerId=offer.id; li.dataset.itemId=offer.itemId;
              const label=document.createElement('span');
              label.textContent=(outgoing?'Outgoing offer to ':'Incoming offer from ')+(peer?.name||'another player')+' — '+(typeof offer.name==='string'?offer.name:'GMTest item');
              const detail=document.createElement('small'); detail.textContent='Item '+offer.itemId+
                (offer.itemAvailable===false?' · Item changed — offer unavailable':upgradeText(offer));
              label.append(detail);
              const button=document.createElement('button'); button.type='button';
              button.dataset.itemAction=outgoing?'cancelTrade':'acceptTrade';
              button.dataset.offerId=offer.id; button.dataset.senderId=offer.senderId;
              button.dataset.allowed=outgoing || offer.itemAvailable!==false?'yes':'no'; button.textContent=outgoing?'Cancel':'Accept';
              li.append(label,button); tradeOffers.append(li);
            }
            itemBusy();
          }
          const itemEnabled=itemPanel.dataset.items==='on';
          const inventoryEnabled=itemPanel.dataset.inventory==='on';
          const equipmentEnabled=itemPanel.dataset.equipment==='on';
          let itemPending=null, itemQueue=[], itemRefreshAgain=false;
          const scrollPanel=document.getElementById('scroll-conversion');
          let scrollRows=[];
          function scrollInputs(button) {
            const meteor=button.dataset.scrollFamily==='Meteor', pack=button.dataset.scrollDirection==='Pack';
            const key=meteor?(pack?7:8):(pack?9:10);
            return scrollRows.filter(i=>i.templateKey===key).sort((a,b)=>a.slot-b.slot).slice(0,pack?10:1)
              .map(i=>({itemId:i.id,revision:i.revision}));
          }
          function updateScrollButtons() {
            scrollPanel.querySelectorAll('button').forEach(b=>b.disabled=scrollPanel.hidden || itemPending!==null ||
              scrollInputs(b).length!==(b.dataset.scrollDirection==='Pack'?10:1));
          }
          scrollPanel.addEventListener('click',event=>{
            const b=event.target.closest('button[data-scroll-family]');
            if(!b || b.disabled || scrollPanel.hidden) return;
            requestItem({action:'convertScroll',operationId:shopRequestId(),family:b.dataset.scrollFamily,
              direction:b.dataset.scrollDirection,inputs:scrollInputs(b)});
          });
          function itemBusy() {
            itemPanel.dataset.state=itemPending===null?'idle':'busy';
            itemPanel.querySelectorAll('button[data-item-action]').forEach(b=>b.disabled=itemPending!==null || b.dataset.allowed!=='yes' ||
              (b.dataset.itemAction==='offerTrade' && !tradeRecipient.value) ||
              (b.dataset.itemAction==='composeTestItem' && (!compositionDonor.value || compositionDonor.value===b.dataset.itemId)));
            updateScrollButtons();
            tradeRecipient.disabled=itemPending!==null;
            compositionDonor.disabled=itemPending!==null;
            shopButton.disabled=itemPending!==null || !shopEnabled;
            document.getElementById('refresh-items').disabled=itemPending!==null;
          }
          function clearItems() {
            itemPending=null; itemQueue=[]; itemRefreshAgain=false;
            scrollRows=[]; scrollPanel.hidden=true;
            renderCompositionDonors([]);
            itemPanel.hidden=true; itemStatus.textContent='';
            groundItems.replaceChildren(); inventoryItems.replaceChildren(); equipmentItems.replaceChildren(); warehouseItems.replaceChildren(); tradeOffers.replaceChildren();
            renderTradePeers([]); tradeRecipient.value='';
            document.getElementById('inventory-heading').textContent='Inventory';
            itemBusy();
          }
          function requestItem(command) {
            if(!itemEnabled || !visibleWorld || itemPending!==null ||
                gameConnection?.readyState!==WebSocket.OPEN) return false;
            itemPending=command.action; itemBusy();
            gameConnection.send(JSON.stringify(command)); return true;
          }
          function nextItemRead() {
            if(itemPending!==null || !visibleWorld) return;
            if(itemQueue.length) { requestItem({action:itemQueue.shift()}); return; }
            if(itemRefreshAgain) { itemRefreshAgain=false; refreshItems(); }
          }
          function refreshItems() {
            if(!itemEnabled || !visibleWorld || gameConnection?.readyState!==WebSocket.OPEN) return;
            if(itemPending!==null) { itemRefreshAgain=true; return; }
            itemPanel.hidden=false;
            document.getElementById('inventory-section').hidden=!inventoryEnabled;
            document.getElementById('equipment-section').hidden=!equipmentEnabled;
            document.getElementById('warehouse-section').hidden=!warehouseEnabled;
            document.getElementById('trade-section').hidden=!tradeEnabled;
            document.getElementById('shop-section').hidden=!shopEnabled;
            document.getElementById('composition-section').hidden=!compositionEnabled;
            itemQueue=['listGroundDrops',...(inventoryEnabled?['listInventory']:[]),...(equipmentEnabled?['listEquipment']:[]),...(warehouseEnabled?['listWarehouse']:[]),...(tradeEnabled?['listTradeOffers']:[])];
            nextItemRead();
          }
          function upgradeText(item) {
            let text='';
            if(Number.isInteger(item.plus) && Number.isInteger(item.minusMagnitude)) {
              text+=' · Plus +'+item.plus+' · Minus '+(item.minusMagnitude===0?'0':'-'+item.minusMagnitude);
              if(Number.isInteger(item.compositionProgress) && Number.isInteger(item.compositionThreshold) && item.compositionThreshold>0)
                text+=' · Composition '+item.compositionProgress+'/'+item.compositionThreshold;
            }
            return text;
          }
          function renderItems(list, rows, kind, emptyText) {
            list.replaceChildren();
            if(!Array.isArray(rows) || !rows.length) {
              const li=document.createElement('li'); li.textContent=emptyText; list.append(li); return;
            }
            for(const item of rows) {
              if(typeof item.id!=='string' || typeof item.name!=='string') continue;
              const li=document.createElement('li'); li.dataset.itemId=item.id;
              const label=document.createElement('span');
              const name=document.createElement('strong'); name.textContent=item.name;
              const detail=document.createElement('small'); label.append(name,detail);
              let action=null, caption='', allowed=true;
              if(kind==='ground') {
                detail.textContent='('+item.x+', '+item.y+') · '+(item.reservedForYou?'Reserved for you':'Reserved for another player');
                if(inventoryEnabled) { action='pickupItem'; caption='Pick up'; allowed=item.reservedForYou===true; }
              } else if(kind==='inventory') {
                detail.textContent='Slot '+(item.slot+1);
                if(equipmentEnabled) { action='equipItem'; caption='Equip'; }
              } else if(kind==='warehouse') {
                detail.textContent='Stored slot '+(item.slot+1);
                action='withdrawWarehouse'; caption='Withdraw';
              } else {
                detail.textContent=item.equipmentSlot==='TestAccessory'?'Test accessory':String(item.equipmentSlot);
                action='unequipItem'; caption='Unequip';
              }
              if(kind!=='ground') detail.textContent+=upgradeText(item);
              li.append(label);
              const controls=document.createElement('span');
              function addAction(command,text) {
                const button=document.createElement('button'); button.type='button';
                button.dataset.itemAction=command; button.dataset.itemId=item.id;
                button.dataset.allowed=allowed?'yes':'no'; button.textContent=text;
                if(kind!=='ground') button.dataset.revision=String(item.revision);
                controls.append(button);
              }
              if(action) addAction(action,caption);
              if(kind==='inventory' && warehouseEnabled) addAction('depositWarehouse','Deposit');
              if(kind==='inventory' && tradeEnabled) addAction('offerTrade','Offer');
              if(kind==='inventory' && sellEnabled) addAction('sellTestToken','Sell ('+sellPrice+' Silver)');
              if(kind==='inventory' && compositionEnabled) addAction('composeTestItem','Compose');
              li.append(controls);
              list.append(li);
            }
            itemBusy();
          }
          itemPanel.addEventListener('click',event=>{
            const button=event.target.closest('button[data-item-action]');
            if(!button || button.disabled) return;
            const action=button.dataset.itemAction;
            if(action==='acceptTrade' || action==='cancelTrade') {
              if(!tradeEnabled || !button.dataset.offerId) return;
              requestItem({action,offerId:button.dataset.offerId,...(action==='acceptTrade'?{senderId:button.dataset.senderId}:{})});
              return;
            }
            const command={action,itemId:button.dataset.itemId};
            if(action==='sellTestToken') {
              if(!sellEnabled) return;
              command.requestId=shopRequestId();
            }
            if(action==='offerTrade') {
              if(!tradeEnabled || !tradeRecipient.value) return;
              command.recipientId=tradeRecipient.value;
            }
            if(action==='composeTestItem') {
              const donor=scrollRows.find(item=>item.id===compositionDonor.value);
              if(!compositionEnabled || !donor || donor.id===command.itemId ||
                !Number.isSafeInteger(donor.revision) || donor.revision<0) return;
              command.operationId=shopRequestId();
              command.donors=[{itemId:donor.id,revision:donor.revision}];
            }
            if(command.action!=='pickupItem') {
              const revision=Number(button.dataset.revision);
              if(!Number.isSafeInteger(revision) || revision<0) return;
              command.revision=revision;
            }
            requestItem(command);
          });
          document.getElementById('refresh-items').addEventListener('click',refreshItems);
          function receiveItems(result) {
            const expected={
              GroundDrops:'listGroundDrops',GroundDropsDenied:'listGroundDrops',
              Inventory:'listInventory',InventoryDenied:'listInventory',
              Equipment:'listEquipment',
              ItemPickedUp:'pickupItem',PickupDenied:'pickupItem',
              ItemEquipped:'equipItem',ItemUnequipped:'unequipItem',
              Warehouse:'listWarehouse',ItemDeposited:'depositWarehouse',ItemWithdrawn:'withdrawWarehouse',
              TradeOffers:'listTradeOffers',TradeOffered:'offerTrade',TradeAccepted:'acceptTrade',TradeCancelled:'cancelTrade',
              ShopPurchased:'buyTestToken',ShopDenied:'buyTestToken',ShopSold:'sellTestToken',SaleDenied:'sellTestToken',
              ItemComposed:'composeTestItem',CompositionDenied:'composeTestItem',
              ScrollConverted:'convertScroll',ScrollConversionDenied:'convertScroll'
            };
            let action=expected[result.status];
            if(result.status==='EquipmentDenied' && ['listEquipment','equipItem','unequipItem'].includes(itemPending)) action=itemPending;
            if(result.status==='WarehouseDenied' && ['listWarehouse','depositWarehouse','withdrawWarehouse'].includes(itemPending)) action=itemPending;
            if(result.status==='TradeDenied' && ['listTradeOffers','offerTrade','acceptTrade','cancelTrade'].includes(itemPending)) action=itemPending;
            if(!action) return false;
            if(!visibleWorld || itemPending!==action) return true;
            itemPending=null;
            if(action==='listGroundDrops') renderItems(groundItems,result.drops,'ground',result.status==='GroundDrops'?'No nearby drops.':'Ground items unavailable.');
            else if(action==='listInventory') {
              document.getElementById('inventory-heading').textContent=result.status==='Inventory'?
                'Inventory ('+result.items.length+'/'+result.capacity+')':'Inventory';
              scrollRows=result.status==='Inventory' && Array.isArray(result.items)?result.items:[];
              renderCompositionDonors(scrollRows);
              renderItems(inventoryItems,result.items,'inventory',result.status==='Inventory'?'Inventory empty.':'Inventory unavailable.');
            } else if(action==='listEquipment') renderItems(equipmentItems,result.items,'equipment',result.status==='Equipment'?'No equipped item.':'Equipment unavailable.');
            else if(action==='listWarehouse') renderItems(warehouseItems,result.items,'warehouse',result.status==='Warehouse'?
              'Warehouse empty.':'Move next to the Test Guide and refresh the warehouse.');
            else if(action==='listTradeOffers') renderTradeOffers(result.offers,result.status!=='TradeOffers');
            else {
              if(action==='buyTestToken' || action==='sellTestToken') refreshSilver();
              const notices={ScrollConverted:'Scroll conversion completed.',ScrollConversionDenied:'Scroll conversion denied: check dialogue, materials and inventory space.',ShopSold:'Item sold.',SaleDenied:'Sale denied: check Guide proximity, ownership, revision and pending offers.',ShopPurchased:'Item purchased.',ShopDenied:'Purchase denied: check Guide proximity, Silver and inventory capacity.',
                TradeOffered:'Trade offer created.',TradeAccepted:'Trade accepted.',TradeCancelled:'Trade offer cancelled.',
                TradeDenied:'Trade denied: check nearby players, item revision and capacity.',
                ItemDeposited:'Item deposited.',ItemWithdrawn:'Item withdrawn.',
                ItemComposed:'Composition applied.',
                CompositionDenied:'Composition denied: check Guide proximity, item compatibility and revisions.',
                WarehouseDenied:'Warehouse change denied: check Guide proximity, item revision and capacity.',
                ItemPickedUp:'Item picked up.',ItemEquipped:'Item equipped.',ItemUnequipped:'Item unequipped.',
                PickupDenied:'Pickup denied: item unavailable, out of reach, or inventory full.',
                EquipmentDenied:'Equipment change denied: item or slot unavailable, inventory full, or stale revision.'};
              itemStatus.textContent=notices[result.status]||'Item operation denied.';
              itemQueue=[]; itemRefreshAgain=false; refreshItems();
            }
            itemBusy(); nextItemRead(); return true;
          }
          let attackPending=null;
          let monsterTargetKey='';
          const skillEnabled=monsterTargets.dataset.skill==='on';
          let pendingSkill=false;
          function requestAttack(id, useSkill=false) {
            if((useSkill && !skillEnabled) || !visibleWorld || attackPending!==null || movePending ||
                gameConnection?.readyState!==WebSocket.OPEN) return;
            if(!(visibleWorld.view.entities || []).some(e=>e.kind==='monster' && e.id===id && e.health>0)) return;
            closeNpc();
            attackPending=id; pendingSkill=useSkill;
            gameConnection.send(JSON.stringify({action:useSkill?'useTestSkill':'attackMonster',entityId:id}));
          }
          monsterTargets.addEventListener('click',event=>{
            const skill=event.target.closest('button[data-skill-target]');
            if(skill && !skill.disabled) { requestAttack(Number(skill.dataset.skillTarget),true); return; }
            const button=event.target.closest('button[data-monster-id]');
            if(button && !button.disabled) requestAttack(Number(button.dataset.monsterId));
          });
          let npcPending = null;
          let npcTargetKey = '';
          function closeNpc() {
            npcPending=null;
            if((!scrollPanel.hidden || !npcTravel.hidden) && gameConnection?.readyState===WebSocket.OPEN)
              gameConnection.send(JSON.stringify({action:'closeNpc'}));
            scrollPanel.hidden=true; npcTravel.hidden=true; updateScrollButtons();
            if(rebornNpcMode && rebornAtGuide && rebornPending!=='execute') { clearReborn(); }
            npcDialogue.hidden=true;
            npcTitle.textContent='';
            npcText.textContent='';
          }
          document.getElementById('npc-close').addEventListener('click',closeNpc);
          npcTravel.addEventListener('click',()=>{
            if(npcTravel.hidden || movePending || gameConnection?.readyState!==WebSocket.OPEN) return;
            npcTravel.hidden=true; closeNpc(); setMovePending(true);
            gameConnection.send(JSON.stringify({action:'travelNpc'}));
          });
          function requestNpc(id) {
            if(!visibleWorld || npcPending!==null || movePending || (rebornNpcMode && rebornPending) ||
                gameConnection?.readyState!==WebSocket.OPEN) return;
            if(!(visibleWorld.view.entities || []).some(e=>e.kind==='npc' && e.id===id)) return;
            closeNpc();
            npcPending=id;
            gameConnection.send(JSON.stringify({action:'interactNpc',entityId:id}));
          }
          npcTargets.addEventListener('click',event=>{
            const button=event.target.closest('button[data-npc-id]');
            if(button) requestNpc(Number(button.dataset.npcId));
          });
          let visibleWorld = null;
          let viewPending = false;
          const terrainMap = document.getElementById('terrain-map');
          const terrainStatus = document.getElementById('terrain-status');
          const terrainCtx = terrainMap.getContext('2d');
          const terrainImage = new Image();
          const characterImage = new Image();
          const walkImage = new Image();
          const jumpImage = new Image();
          let jumpRequested=false;
          const pheasantImage = new Image();
          let pheasantRequested = false;
          let walkRequested = false;
          const presentation = new Map();
          const monsterPresentation = new Map();
          const monsterResponseMs=700; // procedural visual cue only, not attack cadence
          let walkRaf = 0;
          const walkPreviewMs = 500; // presentation only; no server speed or gameplay rule
          let characterRequested = false;
          let terrainRequested = false;
          function projectTerrain(x, y) {
            // Bounded 5517 map-1002 crop. 32x16 isometric projection; origin
            // in original PUZZLE2 image (14080,5888), extent 26368x17920.
            return [(32*(x-y)+13184-14080)/2, (16*(x+y-971)+8960-5888)/2];
          }
          function terrainActors() {
            const actors=(visibleWorld.view.peers || []).map(p=>({id:p.id,x:p.x,y:p.y,color:'#70bfff',name:p.name}));
            actors.push({id:'self',x:visibleWorld.x,y:visibleWorld.y,color:'#f8c86a',name:currentCharacter?.name || 'You'});
            return actors;
          }
          function motionProgress(state,now) {
            return state?.start!=null ? Math.min(1,Math.max(0,(now-state.start)/walkPreviewMs)) : 1;
          }
          function motionAnchor(state,now) {
            const t=motionProgress(state,now);
            return [state.fromX+(state.x-state.fromX)*t,state.fromY+(state.y-state.fromY)*t];
          }
          function updatePresentation(resultStatus) {
            const now=performance.now(), actors=terrainActors(), ids=new Set(actors.map(a=>a.id));
            for(const id of presentation.keys()) if(!ids.has(id)) presentation.delete(id);
            for(const actor of actors) {
              const prev=presentation.get(actor.id);
              if(!prev) presentation.set(actor.id,{x:actor.x,y:actor.y,fromX:actor.x,fromY:actor.y,start:null});
              else if(prev.x!==actor.x || prev.y!==actor.y) {
                const jump=actor.id==='self' && resultStatus==='WorldJumped';
                const adjacent=Math.abs(actor.x-prev.x)+Math.abs(actor.y-prev.y)===1;
                const animate=jump || adjacent;
                const [fromX,fromY]=animate?motionAnchor(prev,now):[actor.x,actor.y];
                presentation.set(actor.id,{x:actor.x,y:actor.y,fromX,fromY,start:animate?now:null,jump});
              }
            }
          }
          function updateMonsterPresentation(entities) {
            const ids=new Set(entities.map(e=>e.id)), now=performance.now();
            for(const id of monsterPresentation.keys()) if(!ids.has(id)) monsterPresentation.delete(id);
            for(const e of entities) {
              const cue=e.response;
              if(e.kind!=='monster' || e.health<=0 || !cue || !Number.isInteger(cue.sequence) ||
                !Number.isInteger(cue.targetX) || !Number.isInteger(cue.targetY)) {
                if(e.kind==='monster') monsterPresentation.set(e.id,{sequence:0,start:null});
                continue;
              }
              const old=monsterPresentation.get(e.id);
              // Initial/re-entry snapshots establish a baseline, never replay an old response.
              if(!old || cue.sequence!==old.sequence) {
                monsterPresentation.set(e.id,{sequence:cue.sequence,start:old&&cue.sequence>old.sequence?now:null,
                  targetX:cue.targetX,targetY:cue.targetY});
              }
            }
          }
          function drawEntity(context, entity, px, py, showName, offsetX=0, offsetY=0) {
            context.save();
            const pheasantReady=showName && entity.kind==='monster' && entity.name==='Pheasant (Test)' &&
              pheasantImage.complete && pheasantImage.naturalWidth===128 && pheasantImage.naturalHeight===160;
            if(pheasantReady && entity.health>0) {
              context.drawImage(pheasantImage,px-32+offsetX,py-79+offsetY,64,80);
            } else {
            context.fillStyle=entity.kind==='npc'?'#b49aff':entity.health===0?'#68717e':'#e77567';
            context.strokeStyle='#101820'; context.lineWidth=2;
            context.beginPath();
            if(entity.kind==='npc') context.rect(px-6,py-6,12,12);
            else { context.moveTo(px,py-8); context.lineTo(px+8,py+6); context.lineTo(px-8,py+6); context.closePath(); }
            context.fill(); context.stroke();
            }
            if(showName) {
              context.font='12px sans-serif'; context.textAlign='center';
              context.lineWidth=3; context.strokeText(entity.name,px,py-(pheasantReady&&entity.health>0?60:12));
              context.fillStyle='#ffffff'; context.fillText(entity.name,px,py-(pheasantReady&&entity.health>0?60:12));
            }
            if(entity.kind==='monster' && Number.isInteger(entity.health) && entity.maxHealth>0) {
              context.fillStyle='#101820'; context.fillRect(px-11,py+10,22,5);
              context.fillStyle='#e77567'; context.fillRect(px-10,py+11,20*entity.health/entity.maxHealth,3);
            }
            context.restore();
          }
          function drawTerrain() {
            if (!visibleWorld || !terrainImage.complete || terrainImage.naturalWidth !== 1536 || terrainImage.naturalHeight !== 1024) return;
            const [x,y] = projectTerrain(visibleWorld.x, visibleWorld.y);
            if (x < 0 || y < 0 || x >= 768 || y >= 512) { terrainMap.hidden=true; terrainStatus.hidden=true; setTerrainAvailable(false); return; }
            terrainCtx.drawImage(terrainImage,0,0,768,512);
            const modelReady=characterImage.complete && characterImage.naturalWidth===128 && characterImage.naturalHeight===160;
            const walkReady=modelReady && walkImage.complete && walkImage.naturalWidth===640 && walkImage.naturalHeight===640;
            const jumpReady=modelReady && jumpImage.complete && jumpImage.naturalWidth===800 && jumpImage.naturalHeight===768;
            terrainStatus.textContent=walkReady ? 'Local C3 walk preview — same test body, presentation timing only.' : modelReady ? 'Local C3 fixed-pose preview — same test body for all characters.' : 'Local terrain preview — character markers only.';
            terrainMap.dataset.characterPreview=walkReady?'c3-walk':modelReady?'c3-fixed-pose':'markers';
            let active=false;
            const now=performance.now();
            function marker(actor) {
              const {color,name}=actor, state=presentation.get(actor.id);
              const progress=motionProgress(state,now);
              const moving=progress<1, jumping=moving && state?.jump===true;
              const frame=moving?Math.min(19,Math.floor(progress*20)):-1;
              if(moving) active=true;
              const [mx,my]=moving?motionAnchor(state,now):[actor.x,actor.y];
              const [px,py] = projectTerrain(mx,my);
              if(actor.id==='self') {
                terrainMap.dataset.walkFrame=String(jumping?-1:frame);
                terrainMap.dataset.jumpFrame=String(jumping?frame:-1);
                terrainMap.dataset.visualX=String(mx); terrainMap.dataset.visualY=String(my);
              }
              terrainCtx.strokeStyle='#101820'; terrainCtx.lineWidth=3;
              terrainCtx.fillStyle=color; terrainCtx.beginPath(); terrainCtx.arc(px,py,6,0,Math.PI*2); terrainCtx.fill(); terrainCtx.stroke();
              if(jumping && jumpReady) terrainCtx.drawImage(jumpImage,(frame%5)*160,Math.floor(frame/5)*192,160,192,px-40,py-85,80,96);
              else if(frame>=0 && !jumping && walkReady) terrainCtx.drawImage(walkImage,(frame%5)*128,Math.floor(frame/5)*160,128,160,px-32,py-79,64,80);
              else if(modelReady) terrainCtx.drawImage(characterImage,px-32,py-79,64,80);
              terrainCtx.font='12px sans-serif'; terrainCtx.textAlign='center'; terrainCtx.strokeStyle='#101820'; terrainCtx.lineWidth=3;
              terrainCtx.strokeText(name,px,py-(modelReady?84:12)); terrainCtx.fillStyle='#ffffff'; terrainCtx.fillText(name,px,py-(modelReady?84:12));
            }
            let responseFrame=-1, responseSequence=0;
            for(const entity of visibleWorld.view.entities || []) {
              const [ex,ey]=projectTerrain(entity.x,entity.y);
              const state=monsterPresentation.get(entity.id);
              let ox=0,oy=0;
              if(entity.name==='Pheasant (Test)' && entity.health>0 && state) {
                responseSequence=state.sequence;
                const t=state.start===null?1:Math.min(1,Math.max(0,(now-state.start)/monsterResponseMs));
                if(t<1) {
                  active=true;
                  responseFrame=Math.min(19,Math.floor(t*20));
                  const [tx,ty]=projectTerrain(state.targetX,state.targetY);
                  const amount=Math.sin(Math.PI*t)*0.6;
                  ox=(tx-ex)*amount; oy=(ty-ey)*amount;
                  // Same-tile hits still show a short presentation-only bob.
                  if(tx===ex && ty===ey) oy=-8*Math.sin(Math.PI*t);
                }
              }
              drawEntity(terrainCtx,entity,ex,ey,true,ox,oy);
            }
            terrainMap.dataset.pheasantResponseSequence=String(responseSequence);
            terrainMap.dataset.pheasantResponseFrame=String(responseFrame);
            const actors=terrainActors();
            actors.sort((a,b)=>(a.x+a.y)-(b.x+b.y));
            for(const actor of actors) marker(actor);
            terrainMap.dataset.animating=active?'true':'false';
            if(active && !walkRaf) walkRaf=requestAnimationFrame(()=>{walkRaf=0;drawTerrain();});
            terrainMap.dataset.playerX=String(x); terrainMap.dataset.playerY=String(y);
            terrainMap.hidden=false; terrainStatus.hidden=false;
            setTerrainAvailable(true);
          }
          terrainImage.onload=drawTerrain;
          characterImage.onload=drawTerrain;
          walkImage.onload=drawTerrain;
          jumpImage.onload=drawTerrain;
          pheasantImage.onload=drawTerrain;
          let stigmaAvailable=false, stigmaPending=false;
          const stigmaButton=document.getElementById('retained-stigma');
          const stigmaState=document.getElementById('retained-stigma-state');
          function renderStigma() {
            const v=visibleWorld?.view.playerVitals;
            stigmaButton.hidden=!stigmaAvailable || !v;
            stigmaState.hidden=stigmaButton.hidden;
            stigmaState.textContent=stigmaButton.hidden?'':v.testStigmaActive===true?'Stigma: Active':'Stigma: Inactive';
            stigmaButton.disabled=stigmaButton.hidden || stigmaPending || shieldPending || curePending || !v || v.defeated || v.testStigmaActive===true;
          }
          stigmaButton.addEventListener('click',()=>{
            if(stigmaButton.disabled || gameConnection?.readyState!==WebSocket.OPEN) return;
            stigmaPending=true; renderCure(); renderShield(); renderStigma();
            gameConnection.send(JSON.stringify({action:'useTestRetainedStigma'}));
          });
          let shieldAvailable=false, shieldPending=false;
          const shieldButton=document.getElementById('retained-shield');
          const shieldState=document.getElementById('retained-shield-state');
          function renderShield() {
            const v=visibleWorld?.view.playerVitals;
            shieldButton.hidden=!shieldAvailable || !v;
            shieldState.hidden=shieldButton.hidden;
            shieldState.textContent=shieldButton.hidden?'':v.testMagicShieldActive===true?'Magic Shield: Active':'Magic Shield: Inactive';
            shieldButton.disabled=shieldButton.hidden || shieldPending || curePending || stigmaPending || !v || v.defeated || v.testMagicShieldActive===true;
          }
          shieldButton.addEventListener('click',()=>{
            if(shieldButton.disabled || gameConnection?.readyState!==WebSocket.OPEN) return;
            shieldPending=true; renderCure(); renderShield(); renderStigma();
            gameConnection.send(JSON.stringify({action:'useTestRetainedMagicShield'}));
          });
          let cureAvailable=false, curePending=false;
          const cureButton=document.getElementById('retained-cure');
          function renderCure() {
            const v=visibleWorld?.view.playerVitals;
            cureButton.hidden=!cureAvailable || !v;
            cureButton.disabled=cureButton.hidden || curePending || shieldPending || stigmaPending || !v || v.defeated || v.health>=v.maxHealth;
          }
          cureButton.addEventListener('click',()=>{
            if(cureButton.disabled || gameConnection?.readyState!==WebSocket.OPEN) return;
            curePending=true; renderCure(); renderShield(); renderStigma();
            gameConnection.send(JSON.stringify({action:'useTestRetainedCure'}));
          });
          let revivePending = false;
          const reviveButton = document.getElementById('revive-player');
          reviveButton.addEventListener('click', () => {
            const v = visibleWorld?.view.playerVitals;
            if(revivePending || !v?.reviveReady || !v.deathId || gameConnection?.readyState !== WebSocket.OPEN) return;
            revivePending = true; reviveButton.disabled = true;
            gameConnection.send(JSON.stringify({ action: 'revive', deathId: v.deathId }));
          });
          function clearWorld() {
            stopPointerRoute();
            jumpButton.hidden=true; setJumpTargeting(false);
            clearItems(); clearSilver();
            revivePending=false; reviveButton.hidden=true; reviveButton.disabled=true;
            document.getElementById('player-vitals').hidden = true;
            visibleWorld = null;
            cureAvailable=false; curePending=false; shieldAvailable=false; shieldPending=false; stigmaAvailable=false; stigmaPending=false; renderCure(); renderShield(); renderStigma();
            closeNpc();
            npcTargetKey=''; npcTargets.replaceChildren();
            attackPending=null; pendingSkill=false; monsterTargetKey=''; monsterTargets.replaceChildren(); combatResult.textContent='';
            presentation.clear();
            monsterPresentation.clear();
            delete terrainMap.dataset.pheasantResponseSequence;
            delete terrainMap.dataset.pheasantResponseFrame;
            if(walkRaf) cancelAnimationFrame(walkRaf);
            walkRaf=0;
            delete terrainMap.dataset.walkFrame; delete terrainMap.dataset.jumpFrame; delete terrainMap.dataset.visualX; delete terrainMap.dataset.visualY; delete terrainMap.dataset.animating;
            terrainMap.hidden=true; terrainStatus.hidden=true;
            terrainCtx.clearRect(0,0,768,512);
            delete terrainMap.dataset.playerX; delete terrainMap.dataset.playerY; delete terrainMap.dataset.characterPreview;
            viewPending = false;
            peerList.textContent = 'Nearby characters: none';
            entityList.textContent = 'Nearby NPCs and monsters: none';
            worldView.hidden = true;
            setTerrainAvailable(false);
            if(screen.screen==='world') setScreen('character');
            ctx.clearRect(0, 0, worldMap.width, worldMap.height);
            delete worldMap.dataset.mapId;
            delete worldMap.dataset.playerX;
            delete worldMap.dataset.playerY;
          }
          function drawWorld(result) {
            const v = result.viewport;
            if (!v || v.size !== 21 || !Array.isArray(v.rows) || v.rows.length !== v.size ||
                v.rows.some(row => typeof row !== 'string' || row.length !== v.size) ||
                !Number.isInteger(v.originX) || !Number.isInteger(v.originY) ||
                !Number.isInteger(result.x) || !Number.isInteger(result.y)) {
              clearWorld(); return;
            }
            const px = result.x - v.originX, py = result.y - v.originY;
            if (px < 0 || py < 0 || px >= v.size || py >= v.size || v.rows[py][px] !== '.') {
              clearWorld(); return;
            }
            if(visibleWorld && (visibleWorld.x!==result.x || visibleWorld.y!==result.y)) closeNpc();
            visibleWorld = { x: result.x, y: result.y, view: v };
            renderCure(); renderShield(); renderStigma();
            const vitals = document.getElementById('player-vitals');
            vitals.hidden = !v.playerVitals;
            reviveButton.hidden = !v.playerVitals?.deathId;
            reviveButton.disabled = revivePending || v.playerVitals?.reviveReady !== true;
            if(v.playerVitals) {
              vitals.textContent = 'HP '+v.playerVitals.health+'/'+v.playerVitals.maxHealth+
                (v.playerVitals.defeated?' — Defeated.':'');
            }
            if(result.status==='WorldTraveled' || result.status==='PlayerRevived') presentation.clear();
            updatePresentation(result.status);
            updateMonsterPresentation(Array.isArray(v.entities)?v.entities:[]);
            const cell = worldMap.width / v.size;
            ctx.fillStyle = '#111827';
            ctx.fillRect(0, 0, worldMap.width, worldMap.height);
            for (let y = 0; y < v.size; y++) {
              for (let x = 0; x < v.size; x++) {
                const tile = v.rows[y][x];
                if (tile === ' ') continue;
                ctx.fillStyle = tile === '.' ? ((x + y) % 2 ? '#48614e' : '#405747') : '#554354';
                ctx.fillRect(x * cell, y * cell, cell - 1, cell - 1);
              }
            }
            if (v.portal) {
              const portalX=v.portal.x-v.originX, portalY=v.portal.y-v.originY;
              if(portalX>=0 && portalX<v.size && portalY>=0 && portalY<v.size) {
                ctx.strokeStyle='#e5b6ff'; ctx.lineWidth=3;
                ctx.strokeRect(portalX*cell+2,portalY*cell+2,cell-5,cell-5);
              }
            }
            const cx = (px + 0.5) * cell, cy = (py + 0.5) * cell;
            ctx.fillStyle = '#101820';
            ctx.beginPath(); ctx.arc(cx, cy, cell * 0.43, 0, 2 * Math.PI); ctx.fill();
            ctx.fillStyle = '#f8c86a';
            ctx.beginPath(); ctx.arc(cx, cy, cell * 0.33, 0, 2 * Math.PI); ctx.fill();
            const peers = Array.isArray(v.peers) ? v.peers.filter(p =>
              p && typeof p.name === 'string' && Number.isInteger(p.x) && Number.isInteger(p.y) &&
              p.x >= v.originX && p.x < v.originX + v.size &&
              p.y >= v.originY && p.y < v.originY + v.size) : [];
            // A blue ring remains visible even when two characters share a tile.
            for (const peer of peers) {
              const x = (peer.x - v.originX + 0.5) * cell;
              const y = (peer.y - v.originY + 0.5) * cell;
              ctx.strokeStyle = '#70bfff'; ctx.lineWidth = 3;
              ctx.beginPath(); ctx.arc(x, y, cell * 0.43, 0, 2 * Math.PI); ctx.stroke();
            }
            peerList.textContent = 'Nearby characters: ' +
              (peers.length ? peers.map(p => p.name + ' (' + p.x + ', ' + p.y + ')').join(' · ') : 'none') +
              (v.peersTruncated ? ' · Additional characters outside this display limit.' : '');
            renderTradePeers(peers);
            const entities=Array.isArray(v.entities)?v.entities:[];
            for(const entity of entities) {
              drawEntity(ctx,entity,(entity.x-v.originX+0.5)*cell,(entity.y-v.originY+0.5)*cell,false);
            }
            entityList.textContent='Nearby NPCs and monsters: '+
              (entities.length?entities.map(e=>e.name+' ['+e.kind+'] ('+e.x+', '+e.y+')'+(e.health===null||e.health===undefined?'':' HP '+e.health+'/'+e.maxHealth)).join(' · '):'none')+
              (v.entitiesTruncated?' · Additional entities outside this display limit.':'')+
              (v.portal ? ' · Walk onto the outlined portal to '+v.portal.destinationScene+'.' : '');
            const npcs=entities.filter(e=>e.kind==='npc');
            const key=JSON.stringify(npcs);
            if(key!==npcTargetKey) {
              npcTargetKey=key;
              npcTargets.replaceChildren(...npcs.map(e=>{
                const button=document.createElement('button');
                button.type='button'; button.dataset.npcId=String(e.id);
                button.textContent='Talk to '+e.name; return button;
              }));
            }
            const monsters=entities.filter(e=>e.kind==='monster' && Number.isInteger(e.health));
            const monsterKey=JSON.stringify(monsters);
            if(monsterKey!==monsterTargetKey) {
              monsterTargetKey=monsterKey;
              monsterTargets.replaceChildren(...monsters.flatMap(e=>{
                const button=document.createElement('button');
                button.type='button'; button.dataset.monsterId=String(e.id);
                button.disabled=e.health===0;
                button.textContent=(e.health===0?'Defeated: ':'Attack ')+e.name+' (HP '+e.health+'/'+e.maxHealth+')';
                if(!skillEnabled) return [button];
                const skill=document.createElement('button');
                skill.type='button'; skill.dataset.skillTarget=String(e.id);
                skill.disabled=e.health===0; skill.textContent='Use Test Skill on '+e.name;
                return [button,skill];
              }));
            }
            if(Number.isInteger(result.mapId)) worldMap.dataset.mapId = String(result.mapId);
            worldMap.dataset.playerX = String(result.x);
            worldMap.dataset.playerY = String(result.y);
            worldView.hidden = false;
            if(screen.screen!=='world') {
              setScreen('world');
              setDiagnostics(false);
            }
            if (!terrainRequested) { terrainRequested=true; terrainImage.src='/gmtest/terrain.png'; }
            if (!characterRequested) { characterRequested=true; characterImage.src='/gmtest/character.png'; }
            if (!walkRequested) { walkRequested=true; walkImage.src='/gmtest/walk.png'; }
            if (!jumpRequested && (result.jumpEnabled===true || !jumpButton.hidden)) { jumpRequested=true; jumpImage.src='/gmtest/jump.png'; }
            if (!pheasantRequested && (v.entities || []).some(e=>e.name==='Pheasant (Test)')) { pheasantRequested=true; pheasantImage.src='/gmtest/pheasant.png'; }
            drawTerrain();
          }
          let movePending = false;
          let pointerRoute=null;
          let pointerRouteTimer=0;
          function stopPointerRoute(){ pointerRoute=null; clearTimeout(pointerRouteTimer); pointerRouteTimer=0; }
          // Same bounded visible-tile BFS as Windows WalkInput.FindWalkPath.
          // Only one server-authoritative cardinal request is in flight.
          const walkDeltas={north:[0,-1],south:[0,1],west:[-1,0],east:[1,0]};
          function walkPath(x,y){
            const v=visibleWorld?.view;
            if(!v) return [];
            const tile=(a,b)=>v.rows[b-v.originY]?.[a-v.originX];
            const startX=visibleWorld.x,startY=visibleWorld.y;
            if(x===startX && y===startY || tile(x,y)!=='.') return [];
            const queue=[[startX,startY,[]]], seen=new Set([startX+','+startY]);
            for(let i=0;i<queue.length;i++){
              const [a,b,steps]=queue[i]; if(steps.length>=40) continue;
              for(const [direction,[dx,dy]] of Object.entries(walkDeltas)){
                const nx=a+dx,ny=b+dy,key=nx+','+ny;
                if(tile(nx,ny)!=='.' || seen.has(key)) continue;
                seen.add(key); const path=[...steps,direction];
                if(nx===x && ny===y) return path;
                if(seen.size>=441) return [];
                queue.push([nx,ny,path]);
              }
            }
            return [];
          }
          function advancePointerRoute(){
            const route=pointerRoute;
            if(!route || movePending) return;
            if(!visibleWorld || visibleWorld.view.playerVitals?.defeated || worldMap.dataset.mapId!==route.map || movement.hidden){stopPointerRoute();return;}
            // Match the existing Windows preview cadence: do not restart a step's
            // visual motion before it reaches the authoritative endpoint.
            const state=presentation.get('self');
            const remaining=!terrainMap.hidden && state?.start!=null ? Math.max(0,walkPreviewMs-(performance.now()-state.start)) : 0;
            if(remaining>0){ clearTimeout(pointerRouteTimer); pointerRouteTimer=setTimeout(()=>{pointerRouteTimer=0;if(pointerRoute===route)advancePointerRoute();},Math.ceil(remaining)); return; }
            if(!route.steps.length){stopPointerRoute(); status.textContent='Destination reached.'; return;}
            const direction=route.steps.shift(),[dx,dy]=walkDeltas[direction];
            route.expected=[visibleWorld.x+dx,visibleWorld.y+dy];
            requestMove(direction,true);
            if(!movePending) stopPointerRoute();
          }
          function requestWalkTo(x,y){
            if(!visibleWorld || movePending || visibleWorld.view.playerVitals?.defeated) return;
            stopPointerRoute();
            const dx=x-visibleWorld.x,dy=y-visibleWorld.y;
            if(Math.abs(dx)+Math.abs(dy)===1){
              pointerRoute={map:worldMap.dataset.mapId,steps:[dx===1?'east':dx===-1?'west':dy===1?'south':'north'],expected:null};
              // Keep the existing adjacent-click status used by diagnostics.
              if(terrainMap.hidden || motionProgress(presentation.get('self'),performance.now())>=1){stopPointerRoute();requestMove(dx===1?'east':dx===-1?'west':dy===1?'south':'north');}
              else advancePointerRoute();
              return;
            }
            if(!dx&&!dy) return;
            const steps=walkPath(x,y);
            if(!steps.length){status.textContent='No visible path.';return;}
            pointerRoute={map:worldMap.dataset.mapId,steps,expected:null};
            advancePointerRoute();
          }
          const jumpButton = document.getElementById('jump-target');
          let jumpTargeting = false;
          function setJumpTargeting(active) {
            jumpTargeting = active;
            jumpButton.setAttribute('aria-pressed', String(active));
            jumpButton.textContent = active ? 'Cancel jump' : 'Choose jump tile';
          }
          jumpButton.addEventListener('click', () => {
            if (!jumpButton.disabled && visibleWorld) {
              setJumpTargeting(!jumpTargeting);
              if (jumpTargeting) status.textContent = 'Choose a destination tile.';
            }
          });
          function setMovePending(pending) {
            movePending = pending;
            movement.querySelectorAll('button').forEach(button => button.disabled = pending);
            jumpButton.disabled = pending;
          }
          function requestMove(direction,routeStep=false) {
            if(!routeStep) stopPointerRoute();
            if (!direction || movement.hidden || movePending || (rebornNpcMode && rebornPending) || gameConnection?.readyState !== WebSocket.OPEN) return;
            setJumpTargeting(false);
            closeNpc();
            setMovePending(true);
            gameConnection.send(JSON.stringify({ action: 'move', direction }));
          }
          function requestJump(x,y) {
            stopPointerRoute();
            if (jumpButton.hidden || movePending || (rebornNpcMode && rebornPending) ||
                gameConnection?.readyState !== WebSocket.OPEN) return;
            setJumpTargeting(false);
            closeNpc();
            setMovePending(true);
            gameConnection.send(JSON.stringify({ action: 'testJump', x, y }));
          }
          // Private GMTest presentation refresh, not a gameplay tick or speed rule.
          setInterval(() => {
            if (!visibleWorld || viewPending || movePending || gameConnection?.readyState !== WebSocket.OPEN) return;
            viewPending = true;
            gameConnection.send(JSON.stringify({ action: 'worldView' }));
          }, 500);
          movement.addEventListener('click', event => requestMove(event.target.dataset.direction));
          worldMap.addEventListener('keydown', event => {
            const direction = {ArrowUp:'north',ArrowDown:'south',ArrowLeft:'west',ArrowRight:'east'}[event.key];
            if (direction) { event.preventDefault(); requestMove(direction); }
          });
          terrainMap.addEventListener('keydown', event => {
            const direction = {ArrowUp:'north',ArrowDown:'south',ArrowLeft:'west',ArrowRight:'east'}[event.key];
            if (direction) { event.preventDefault(); requestMove(direction); }
          });
          terrainMap.addEventListener('click',event=>{
            if(!visibleWorld) return;
            const rect=terrainMap.getBoundingClientRect();
            const px=(event.clientX-rect.left)*terrainMap.width/rect.width;
            const py=(event.clientY-rect.top)*terrainMap.height/rect.height;
            const [cx,cy]=projectTerrain(visibleWorld.x,visibleWorld.y);
            const dx=Math.round(((px-cx)/16+(py-cy)/8)/2);
            const dy=Math.round(((py-cy)/8-(px-cx)/16)/2);
            const tx=visibleWorld.x+dx,ty=visibleWorld.y+dy,v=visibleWorld.view;
            const tile=v.rows[ty-v.originY]?.[tx-v.originX];
            if(event.ctrlKey || jumpTargeting) {
              if(tile===undefined || tile===' '){status.textContent='Jump target outside visible collision area.';return;}
              requestJump(tx,ty); return;
            }
            const target=(v.entities || []).find(e=>(e.kind==='npc' || e.kind==='monster' && e.health>0) && e.x===tx && e.y===ty);
            if(target) { if(target.kind==='npc') requestNpc(target.id); else requestAttack(target.id); return; }
            if(tile===undefined || tile===' '){status.textContent='Walk target outside visible collision area.';return;}
            requestWalkTo(tx,ty);
          });
          worldMap.addEventListener('click', event => {
            if (!visibleWorld) return;
            const rect = worldMap.getBoundingClientRect(), v = visibleWorld.view;
            const x = v.originX + Math.floor((event.clientX - rect.left) / rect.width * v.size);
            const y = v.originY + Math.floor((event.clientY - rect.top) / rect.height * v.size);
            if (event.ctrlKey || jumpTargeting) { requestJump(x,y); return; }
            const npc=(v.entities || []).find(e=>e.kind==='npc' && e.x===x && e.y===y);
            if(npc) { requestNpc(npc.id); return; }
            const monster=(v.entities || []).find(e=>e.kind==='monster' && e.health>0 && e.x===x && e.y===y);
            if(monster) { requestAttack(monster.id); return; }
            requestWalkTo(x,y);
          });
          const panel = document.getElementById('character-panel');
          const createCharacter = document.getElementById('create-character');
          const details = document.getElementById('character-details');
          const rebornPanel=document.getElementById('reborn-panel');
          const rebornStatus=document.getElementById('reborn-status');
          const rebornClass=document.getElementById('reborn-class');
          const rebornConfirm=document.getElementById('reborn-confirm');
          const rebornExecute=document.getElementById('reborn-execute');
          const rebornRefresh=document.getElementById('reborn-refresh');
          const rebornEnabled=rebornPanel.dataset.reborn==='on';
          const rebornNpcMode=rebornPanel.dataset.npcReborn==='on';
          let rebornPending=null, rebornState=null, rebornSelected=false, rebornOutside=false, rebornAtGuide=false;
          const canShowReborn=()=>rebornEnabled && rebornSelected && (rebornNpcMode ? rebornAtGuide && !rebornOutside : rebornOutside);
          function renderReborn() {
            const available=canShowReborn();
            rebornPanel.hidden=!available;
            const ready=available && !rebornPending && rebornState?.eligible===true;
            rebornClass.disabled=!ready;
            rebornConfirm.disabled=!ready;
            rebornExecute.disabled=!ready || !rebornConfirm.checked || !rebornState?.availableClasses.includes(rebornClass.value);
            rebornRefresh.disabled=!available || Boolean(rebornPending);
            if(rebornEnabled) {
              document.getElementById('select-character').disabled=Boolean(rebornPending) || (rebornSelected && !rebornOutside);
              document.getElementById('enter-world').disabled=Boolean(rebornPending);
              if(rebornNpcMode) document.getElementById('leave-world').disabled=Boolean(rebornPending);
            }
          }
          function clearReborn(resetSelection=false) {
            rebornPending=null; rebornState=null; rebornOutside=false; rebornAtGuide=false;
            if(resetSelection) rebornSelected=false;
            rebornConfirm.checked=false; rebornClass.replaceChildren(); rebornStatus.textContent='';
            renderReborn();
          }
          function refreshReborn() {
            if(!canShowReborn() || rebornPending ||
                gameConnection?.readyState!==WebSocket.OPEN) return;
            rebornState=null; rebornConfirm.checked=false; rebornClass.replaceChildren();
            rebornPending='eligibility'; rebornStatus.textContent='Checking eligibility...'; renderReborn();
            gameConnection.send(JSON.stringify({action:'rebornEligibility'}));
          }
          function receiveReborn(result) {
            if(!['RebornEligibility','RebornDenied','RebornCompleted'].includes(result.status)) return false;
            if(!rebornPending || !canShowReborn()) return true;
            const pending=rebornPending;
            rebornPending=null; rebornState=null; rebornConfirm.checked=false; rebornClass.replaceChildren();
            if(result.status==='RebornEligibility' && pending==='eligibility' && result.mutationEnabled===true &&
                Number.isInteger(result.completedRebirths) && result.completedRebirths>=0 && result.completedRebirths<=2 &&
                Array.isArray(result.availableClasses)) {
              rebornState=result;
              for(const choice of result.availableClasses) {
                const option=document.createElement('option'); option.value=choice;
                option.textContent=choice.replace('Taoist',' Taoist'); rebornClass.append(option);
              }
              rebornStatus.textContent='Reborn: '+result.completedRebirths+'/2 — '+
                (result.eligible?'Eligible':result.minimumLevel===null?'Maximum reached':'Requires level '+result.minimumLevel);
            } else if(result.status==='RebornCompleted' && pending==='execute' &&
                result.character?.id===currentCharacter?.id) {
              showCharacter(result.character);
              if(rebornNpcMode && result.worldLeft===true) {
                clearWorld(); movement.hidden=true; setMovePending(false); clearReborn(); rebornOutside=true;
                document.getElementById('enter-world').hidden=false;
                document.getElementById('leave-world').hidden=true;
                document.getElementById('world-scene').textContent='';
                status.textContent='Test Reborn completed. Enter the GMTest world.';
              } else rebornStatus.textContent='Test Reborn completed. Refresh eligibility before another request.';
            } else {
              rebornStatus.textContent='Reborn denied or unavailable. Refresh eligibility.';
            }
            renderReborn(); return true;
          }
          rebornRefresh.addEventListener('click',refreshReborn);
          rebornClass.addEventListener('change',()=>{rebornConfirm.checked=false;renderReborn();});
          rebornConfirm.addEventListener('change',renderReborn);
          rebornExecute.addEventListener('click',()=>{
            if(rebornExecute.disabled || gameConnection?.readyState!==WebSocket.OPEN) return;
            const request={action:'executeTestReborn',expectedRebirths:rebornState.completedRebirths,chosenClass:rebornClass.value};
            rebornPending='execute'; rebornState=null; rebornConfirm.checked=false;
            rebornStatus.textContent='Submitting test Reborn...'; renderReborn();
            gameConnection.send(JSON.stringify(request));
          });
          const taoistPanel=document.getElementById('taoist-training-panel');
          const taoistButton=document.getElementById('taoist-specialize');
          let taoistSelected=false;
          let taoistPending=false;
          function renderTaoist() {
            taoistPanel.hidden=!(taoistSelected && currentCharacter?.taoistTraining && document.getElementById('leave-world').hidden);
            taoistButton.disabled=taoistPending || taoistPanel.hidden || currentCharacter.level<40;
          }
          taoistButton.addEventListener('click',()=>{
            if(taoistButton.disabled || gameConnection?.readyState!==WebSocket.OPEN) return;
            taoistPending=true; renderTaoist();
            gameConnection.send(JSON.stringify({action:'specializeTaoist',chosenClass:document.getElementById('taoist-choice').value}));
          });
          function showCharacter(character) {
            currentCharacter = character;
            panel.hidden = false;
            if(screen.screen!=='world') setScreen('character');
            createCharacter.hidden = Boolean(character);
            details.hidden = !character;
            if (character) document.getElementById('character-description').textContent =
              character.name + ' — ' + (character.taoistTraining?'Taoist (Training)':['Trojan', 'Warrior', 'Archer', 'Water Taoist', 'Fire Taoist', 'Ninja'][character.class]) + ' — Level ' + character.level + ' — EXP ' + (character.experience ?? 0);
            renderTaoist();
          }
          createCharacter.addEventListener('submit', (event) => {
            event.preventDefault();
            if (gameConnection?.readyState !== WebSocket.OPEN) return;
            const data = new FormData(createCharacter);
            gameConnection.send(JSON.stringify({ action: 'createCharacter',
              name: data.get('name'), className: data.get('className') }));
          });
          document.getElementById('select-character').addEventListener('click', () => {
            if (gameConnection?.readyState === WebSocket.OPEN && currentCharacter && !rebornPending &&
                (!rebornEnabled || document.getElementById('leave-world').hidden))
              gameConnection.send(JSON.stringify({ action: 'selectCharacter',
                characterId: currentCharacter.id }));
          });
          document.getElementById('enter-world').addEventListener('click', () => {
            if (gameConnection?.readyState === WebSocket.OPEN && !rebornPending) {
              clearReborn();
              gameConnection.send(JSON.stringify({ action: 'enterWorld' }));
            }
          });
          document.getElementById('leave-world').addEventListener('click', () => {
            if (gameConnection?.readyState === WebSocket.OPEN && !(rebornNpcMode && rebornPending))
              gameConnection.send(JSON.stringify({ action: 'leaveWorld' }));
          });
          form.addEventListener('submit', async (event) => {
            event.preventDefault();
            status.textContent = 'Verifying account...';
            const fields = new FormData(form);
            try {
              const response = await fetch('/api/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ login: fields.get('login'), password: fields.get('password'), clientVersion }),
                credentials: 'omit', cache: 'no-store'
              });
              if (response.ok) {
                const ticket = await response.json();
                gameConnection?.close();
                status.textContent = 'Account authenticated. Connecting to game session...';
                const scheme = location.protocol === 'https:' ? 'wss:' : 'ws:';
                const socket = new WebSocket(scheme + '//' + location.host + '/session');
                gameConnection = socket;
                clearReborn(true);
                clearWorld();
                movement.hidden = true;
                setMovePending(false);
                socket.addEventListener('open', () => {
                  socket.send(JSON.stringify({ handoffToken: ticket.handoffToken, clientVersion }));
                });
                socket.addEventListener('message', (message) => {
                  if (gameConnection !== socket) return;
                  const result = JSON.parse(message.data);
                  if (receiveItems(result) || receiveSilver(result) || receiveReborn(result)) return;
                  if (result.status === 'Connected') {
                    taoistSelected=false; taoistPending=false;
                    const classes=createCharacter.elements.className;
                    classes.replaceChildren();
                    for(const name of (result.taoistTrainingEnabled===true?['Trojan','Warrior','Archer','Taoist','Ninja']:['Trojan','Warrior','Archer','WaterTaoist','FireTaoist','Ninja'])) {
                      const option=document.createElement('option');option.value=name;option.textContent=name.replace('Taoist',' Taoist').trim();classes.append(option);
                    }
                    status.textContent = 'Account connected. Loading character...';
                    socket.send(JSON.stringify({ action: 'listCharacters' }));
                  } else if (result.status === 'CharacterList' || result.status === 'CharacterCreated') {
                    showCharacter(result.character);
                    status.textContent = result.character ? 'Character ready to select.' : 'Create your character.';
                  } else if (result.status === 'CharacterSelected') {
                    taoistSelected=true;
                    showCharacter(result.character);
                    rebornSelected=true; rebornOutside=true; refreshReborn();
                    status.textContent = 'Character selected. Enter the GMTest world.';
                    document.getElementById('enter-world').hidden = false;
                  } else if (result.status === 'TaoistSpecialized') {
                    taoistPending=false; showCharacter(result.character); refreshReborn(); status.textContent='Taoist specialization completed.';
                  } else if (result.status === 'WorldEntered') {
                    clearReborn();
                    document.getElementById('enter-world').hidden = true;
                    document.getElementById('leave-world').hidden = false;
                    renderTaoist();
                    document.getElementById('world-scene').textContent =
                      result.scene + ' (' + result.x + ', ' + result.y +
                      ').';
                    movement.hidden = result.movementEnabled !== true;
                    cureAvailable=result.retainedCureEnabled===true; curePending=false;
                    shieldAvailable=result.retainedMagicShieldEnabled===true; shieldPending=false;
                    stigmaAvailable=result.retainedStigmaEnabled===true; stigmaPending=false;
                    drawWorld(result);
                    jumpButton.hidden = !visibleWorld || result.jumpEnabled !== true;
                    setMovePending(false);
                    if(result.character) showCharacter(result.character);
                    refreshItems(); refreshSilver();
                    status.textContent = result.mapId === 1002 ? 'Entered Twin City GMTest.' :
                      result.mapId === 1036 ? 'Entered Market GMTest.' :
                      result.mode === 'gmtest-training-ground' ? 'Entered Training Ground.' : 'Entered GMTest sandbox.';
                  } else if (result.status === 'RetainedStigmaApplied' || result.status === 'RetainedStigmaDenied') {
                    if(stigmaPending && visibleWorld) {
                      stigmaPending=false;
                      if(result.status==='RetainedStigmaApplied') drawWorld(result);
                      renderCure(); renderShield(); renderStigma();
                      status.textContent=result.status==='RetainedStigmaApplied'?'Retained Stigma applied.':result.message;
                    }
                  } else if (result.status === 'RetainedMagicShieldApplied' || result.status === 'RetainedMagicShieldDenied') {
                    if(shieldPending && visibleWorld) {
                      shieldPending=false;
                      if(result.status==='RetainedMagicShieldApplied') drawWorld(result);
                      renderCure(); renderShield(); renderStigma();
                      status.textContent=result.status==='RetainedMagicShieldApplied'?'Retained Magic Shield applied.':result.message;
                    }
                  } else if (result.status === 'RetainedCureApplied' || result.status === 'RetainedCureDenied') {
                    if(curePending && visibleWorld) {
                      curePending=false;
                      if(result.status==='RetainedCureApplied') drawWorld(result);
                      renderCure(); renderShield(); renderStigma(); status.textContent=result.status==='RetainedCureApplied'?'Retained Cure applied.':result.message;
                    }
                  } else if (result.status === 'PlayerRevived') {
                    revivePending=false;
                    document.getElementById('world-scene').textContent =
                      result.scene + ' (' + result.x + ', ' + result.y + ').';
                    drawWorld(result);
                    status.textContent = 'Revived.';
                  } else if (result.status === 'ReviveDenied') {
                    revivePending=false;
                    status.textContent = result.message;
                  } else if (result.status === 'WorldMoved' || result.status === 'WorldJumped' || result.status === 'WorldTraveled') {
                    document.getElementById('world-scene').textContent =
                      result.scene + ' (' + result.x + ', ' + result.y + ').';
                    drawWorld(result);
                    setMovePending(false);
                    status.textContent = result.status === 'WorldTraveled' ? 'Travel completed.' : result.status === 'WorldJumped' ? 'Jumped.' : 'Moved.';
                    refreshItems();
                    if(pointerRoute){
                      const expected=pointerRoute.expected;
                      if(result.status!=='WorldMoved' || String(result.mapId)!==pointerRoute.map || !expected || result.x!==expected[0] || result.y!==expected[1]) stopPointerRoute();
                      else advancePointerRoute();
                    }
                  } else if (result.status === 'MonsterHit') {
                    if(visibleWorld && attackPending===result.entityId) {
                      const usedSkill=pendingSkill;
                      attackPending=null; pendingSkill=false;
                      drawWorld(result);
                      if(Number.isSafeInteger(result.totalExperience) && currentCharacter)
                        showCharacter({...currentCharacter, experience: result.totalExperience, level: result.level ?? currentCharacter.level});
                      if(result.defeated) { refreshItems(); refreshSilver(); }
                      combatResult.textContent=result.defeated ? 'Test Monster defeated.'+
                        (result.experienceAwarded ? ' EXP +'+result.experienceAwarded+'.' : '') :
                        (usedSkill?'Test skill hit: ':'Hit: ')+result.damage+' damage. HP '+result.health+'/'+result.maxHealth+'.';
                    }
                  } else if (result.status === 'MonsterAttackDenied') {
                    if(attackPending!==null) {
                      attackPending=null; pendingSkill=false;
                      combatResult.textContent=result.message;
                    }
                  } else if (result.status === 'NpcDialogue') {
                    if(visibleWorld && npcPending===result.entityId) {
                      npcPending=null;
                      npcTitle.textContent=result.title;
                      npcText.textContent=result.text;
                      npcDialogue.hidden=false;
                      scrollPanel.hidden=result.scrollConversionAvailable!==true; updateScrollButtons();
                      npcTravel.hidden=typeof result.travelDestination!=='string';
                      npcTravel.textContent=npcTravel.hidden?'Travel':'Travel to '+result.travelDestination;
                      if(rebornNpcMode && result.rebornAvailable===true) { rebornAtGuide=true; refreshReborn(); }
                    }
                  } else if (result.status === 'NpcInteractionDenied') {
                    if(npcPending!==null) {
                      closeNpc();
                      status.textContent=result.message;
                    }
                  } else if (result.status === 'WorldView') {
                    viewPending = false;
                    if (visibleWorld) drawWorld(result);
                  } else if (result.status === 'WorldLeft') {
                    clearWorld();
                    movement.hidden = true;
                    setMovePending(false);
                    document.getElementById('enter-world').hidden = false;
                    document.getElementById('leave-world').hidden = true;
                    document.getElementById('world-scene').textContent = '';
                    clearReborn(); rebornOutside=true; refreshReborn();
                    if(currentCharacter?.taoistTraining) { taoistSelected=false; socket.send(JSON.stringify({action:'selectCharacter',characterId:currentCharacter.id})); }
                    renderTaoist(); status.textContent = result.message;
                  } else if (result.status === 'Error') {
                    stopPointerRoute();
                    taoistPending=false; renderTaoist();
                    if(curePending || shieldPending || stigmaPending) { curePending=false; shieldPending=false; stigmaPending=false; renderCure(); renderShield(); renderStigma(); }
                    if(rebornPending) { rebornPending=null; rebornState=null; rebornStatus.textContent='Reborn request interrupted. Refresh eligibility.'; renderReborn(); }
                    else if(rebornEnabled && rebornSelected && !rebornOutside && document.getElementById('leave-world').hidden) { rebornOutside=true; refreshReborn(); }
                    if(itemPending!==null) { itemPending=null; itemQueue=[]; itemRefreshAgain=false; itemStatus.textContent='Item request interrupted. Refresh to retry.'; itemBusy(); }
                    setMovePending(false);
                    status.textContent = result.message;
                  }
                });
                socket.addEventListener('close', () => {
                  if (gameConnection === socket) {
                    clearReborn(true);
                    clearWorld();
                    movement.hidden = true;
                    setMovePending(false);
                    panel.hidden = true;
                    currentCharacter = null; taoistSelected=false; taoistPending=false; renderTaoist();
                    setScreen('login');
                    status.textContent = 'Game session disconnected.';
                  }
                });
                socket.addEventListener('error', () => {
                  if (gameConnection === socket) status.textContent = 'Cannot establish game session.';
                });
              } else if (response.status === 426) {
                status.textContent = 'Client update required. Refresh this page or restart the Launcher.';
              } else if (response.status === 401) {
                status.textContent = 'Invalid username or password.';
              } else {
                status.textContent = 'Login temporarily unavailable.';
              }
            } catch {
              status.textContent = 'Cannot connect to the local server.';
            }
            form.elements.password.value = '';
          });
        </script>
        </body>
        </html>
        """;
}
