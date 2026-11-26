using ClassicEvolution.Economy;
using Npgsql;
using System.Security.Cryptography;
using ClassicEvolution.Items.Postgres;
using ClassicEvolution.Gameplay.Items;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Net.Sockets;
using System.Text.Json;
using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Handoff;
using ClassicEvolution.World;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed partial class BrowserLoginHttpTests
{
    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task LoopbackHttpLoginUsesRealPostgresAndRejectsWrongPasswords()
    {
        string connection = Environment.GetEnvironmentVariable(
            "CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL is required.");
        string login = "browser-login-" + Guid.NewGuid().ToString("N");
        const string password = "browser-test-password-only";
        await using PostgresAccountStore store = await PostgresAccountStore.OpenAsync(
            connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        await store.CreateAsync(login, hasher.Hash(password));

        var handoff = new HandoffTicketStore();
        var audit = new RecordingAuditSink();
        var service = new AuthenticationService(store, hasher, audit, handoff,
            hasher.Hash("dummy-browser-test-password"));

        int port = FindAvailablePort();
        await using BrowserLoginHost host = await BrowserLoginHost.StartAsync(port, service, handoff);
        using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
        using HttpResponseMessage page = await client.GetAsync("/login");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("Development Login", await page.Content.ReadAsStringAsync());

        using var wrong = new HttpRequestMessage(HttpMethod.Post, "/api/login")
        {
            Content = JsonContent.Create(new { login, password = "incorrect" })
        };
        wrong.Headers.TryAddWithoutValidation("Origin", $"http://127.0.0.1:{port}");
        using HttpResponseMessage denied = await client.SendAsync(wrong);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.Equal(0, handoff.OutstandingCount);

        using var crossSite = new HttpRequestMessage(HttpMethod.Post, "/api/login")
        {
            Content = JsonContent.Create(new { login, password })
        };
        crossSite.Headers.TryAddWithoutValidation("Origin", "http://untrusted.invalid");
        using HttpResponseMessage forbidden = await client.SendAsync(crossSite);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var correct = new HttpRequestMessage(HttpMethod.Post, "/api/login")
        {
            Content = JsonContent.Create(new { login, password })
        };
        correct.Headers.TryAddWithoutValidation("Origin", $"http://127.0.0.1:{port}");
        using HttpResponseMessage accepted = await client.SendAsync(correct);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        using JsonDocument response = JsonDocument.Parse(
            await accepted.Content.ReadAsStringAsync());
        Assert.Equal("Authenticated", response.RootElement.GetProperty("status").GetString());
        Assert.Equal("not-implemented", response.RootElement.GetProperty("world").GetString());
        string token = response.RootElement.GetProperty("handoffToken").GetString()!;
        Assert.True(handoff.TryConsume(token, out var grant));
        Assert.NotNull(grant);
        Assert.False(handoff.TryConsume(token, out _));
        Assert.Equal(2, audit.Events.Count); // Wrong password + correct password.
    }


    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task BrowserWebSocketSessionConsumesRealAccountHandoffAndRejectsReplay()
    {
        string connection = Environment.GetEnvironmentVariable(
            "CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL is required.");
        string login = "browser-session-" + Guid.NewGuid().ToString("N");
        const string password = "browser-session-test-only";
        await using PostgresAccountStore store = await PostgresAccountStore.OpenAsync(
            connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        await store.CreateAsync(login, hasher.Hash(password));

        var handoff = new HandoffTicketStore();
        var service = new AuthenticationService(store, hasher,
            new RecordingAuditSink(), handoff,
            hasher.Hash("dummy-browser-session-password"));
        int port = FindAvailablePort();
        await using BrowserLoginHost host = await BrowserLoginHost.StartAsync(
            port, service, handoff);

        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
        using HttpResponseMessage loginResponse = await http.PostAsJsonAsync(
            "/api/login", new { login, password });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        using JsonDocument loginJson = JsonDocument.Parse(
            await loginResponse.Content.ReadAsStringAsync());
        string token = loginJson.RootElement.GetProperty("handoffToken").GetString()!;
        Assert.Equal(1, handoff.OutstandingCount);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using (ClientWebSocket socket = await ConnectSocketAsync(port, timeout.Token))
        {
            await SendTokenAsync(socket, token, timeout.Token);
            byte[] bytes = new byte[1024];
            WebSocketReceiveResult received = await socket.ReceiveAsync(
                new ArraySegment<byte>(bytes), timeout.Token);
            Assert.Equal(WebSocketMessageType.Text, received.MessageType);
            Assert.True(received.EndOfMessage);
            using JsonDocument session = JsonDocument.Parse(
                Encoding.UTF8.GetString(bytes, 0, received.Count));
            Assert.Equal("Connected", session.RootElement.GetProperty("status").GetString());
            Assert.Equal("not-implemented", session.RootElement.GetProperty("world").GetString());
            Assert.True(Guid.TryParse(
                session.RootElement.GetProperty("sessionId").GetString(), out _));
            Assert.Equal(0, handoff.OutstandingCount);

            using ClientWebSocket replay = await ConnectSocketAsync(port, timeout.Token);
            await SendTokenAsync(replay, token, timeout.Token);
            WebSocketReceiveResult rejected = await replay.ReceiveAsync(
                new ArraySegment<byte>(bytes), timeout.Token);
            Assert.Equal(WebSocketMessageType.Close, rejected.MessageType);
            Assert.Equal(WebSocketCloseStatus.PolicyViolation, rejected.CloseStatus);

            // Malformed initial messages must be denied without crashing the host.
            using ClientWebSocket malformed = await ConnectSocketAsync(port, timeout.Token);
            byte[] malformedBytes = Encoding.UTF8.GetBytes("[]");
            await malformed.SendAsync(new ArraySegment<byte>(malformedBytes),
                WebSocketMessageType.Text, true, timeout.Token);
            WebSocketReceiveResult malformedResult = await malformed.ReceiveAsync(
                new ArraySegment<byte>(bytes), timeout.Token);
            Assert.Equal(WebSocketMessageType.Close, malformedResult.MessageType);
            Assert.Equal(WebSocketCloseStatus.PolicyViolation, malformedResult.CloseStatus);

            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure,
                "Test complete", timeout.Token);
        }
    }


    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task CharacterCreationSelectionOwnershipAndRestartUseRealPostgresWebSocket()
    {
        string connection = Environment.GetEnvironmentVariable(
            "CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL is required.");
        string login = "character-owner-" + Guid.NewGuid().ToString("N");
        string otherLogin = "character-other-" + Guid.NewGuid().ToString("N");
        string name = "C" + Guid.NewGuid().ToString("N")[..12];
        const string password = "character-test-password-only";
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        string accountId = await accounts.CreateAsync(login, hasher.Hash(password));
        string otherAccount = await accounts.CreateAsync(otherLogin, hasher.Hash(password));
        Guid characterId;
        await using (var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest"))
        {
            var handoff = new HandoffTicketStore();
            var auth = new AuthenticationService(accounts, hasher,
                new RecordingAuditSink(), handoff, hasher.Hash("dummy-character-password"));
            int port = FindAvailablePort();
            await using var host = await BrowserLoginHost.StartAsync(
                port, auth, handoff, characters);
            using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            using var loggedIn = await http.PostAsJsonAsync(
                "/api/login", new { login, password });
            Assert.Equal(HttpStatusCode.OK, loggedIn.StatusCode);
            using JsonDocument loginJson = JsonDocument.Parse(
                await loggedIn.Content.ReadAsStringAsync());
            string token = loginJson.RootElement.GetProperty("handoffToken").GetString()!;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            using var socket = await ConnectSocketAsync(port, timeout.Token);
            await SendTokenAsync(socket, token, timeout.Token);
            Assert.Equal("Connected", (await ReceiveJsonAsync(socket, timeout.Token))
                .RootElement.GetProperty("status").GetString());

            await SendJsonAsync(socket, new { action = "listCharacters" }, timeout.Token);
            using (JsonDocument listed = await ReceiveJsonAsync(socket, timeout.Token))
            {
                Assert.Equal("CharacterList", listed.RootElement.GetProperty("status").GetString());
                Assert.Equal(JsonValueKind.Null, listed.RootElement.GetProperty("character").ValueKind);
            }

            await SendJsonAsync(socket, new {
                action = "createCharacter", name, className = "Trojan" }, timeout.Token);
            using (JsonDocument created = await ReceiveJsonAsync(socket, timeout.Token))
            {
                Assert.Equal("CharacterCreated", created.RootElement.GetProperty("status").GetString());
                characterId = created.RootElement.GetProperty("character")
                    .GetProperty("id").GetGuid();
                Assert.Equal(name, created.RootElement.GetProperty("character")
                    .GetProperty("name").GetString());
            }

            await SendJsonAsync(socket, new {
                action = "createCharacter", name = name + "X", className = "Archer"
            }, timeout.Token);
            using (JsonDocument duplicate = await ReceiveJsonAsync(socket, timeout.Token))
                Assert.Equal("Error", duplicate.RootElement.GetProperty("status").GetString());

            await SendJsonAsync(socket, new {
                action = "selectCharacter", characterId }, timeout.Token);
            using (JsonDocument selected = await ReceiveJsonAsync(socket, timeout.Token))
            {
                Assert.Equal("CharacterSelected", selected.RootElement.GetProperty("status").GetString());
                Assert.Equal("not-entered",
                    selected.RootElement.GetProperty("world").GetString());
            }

            await SendJsonAsync(socket, new { action = "enterWorld" }, timeout.Token);
            using (JsonDocument entered = await ReceiveJsonAsync(socket, timeout.Token))
            {
                Assert.Equal("WorldEntered", entered.RootElement.GetProperty("status").GetString());
                Assert.Equal(WorldSessionRegistry.TestScene,
                    entered.RootElement.GetProperty("scene").GetString());
                Assert.Equal("static-gmtest-sandbox", entered.RootElement.GetProperty("mode").GetString());
                Assert.Equal(0, entered.RootElement.GetProperty("x").GetInt32());
            }
            await SendJsonAsync(socket, new { action = "enterWorld" }, timeout.Token);
            using (JsonDocument repeated = await ReceiveJsonAsync(socket, timeout.Token))
                Assert.Equal("WorldEntered", repeated.RootElement.GetProperty("status").GetString());

            await SendJsonAsync(socket, new { action = "leaveWorld" }, timeout.Token);
            using (JsonDocument left = await ReceiveJsonAsync(socket, timeout.Token))
                Assert.Equal("WorldLeft", left.RootElement.GetProperty("status").GetString());

            Assert.Null(await characters.SelectAsync(otherAccount, characterId));
            Assert.NotNull(await characters.SelectAsync(accountId, characterId));
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure,
                "Test complete", timeout.Token);
        }
        await using var reopened = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        GameCharacter? durable = await reopened.SelectAsync(accountId, characterId);
        Assert.NotNull(durable);
        Assert.Equal(name, durable.Name);
        Assert.Equal(ClassicEvolution.Gameplay.PlayableClass.Trojan, durable.Class);
        Assert.Null(await reopened.GetForAccountAsync(otherAccount));
    }


    [Fact]
    public void WorldSessionRegistryRejectsDuplicatePresenceAndStaleRelease()
    {
        var registry = new WorldSessionRegistry();
        Guid character = Guid.CreateVersion7();
        Guid transportA = Guid.CreateVersion7();
        Guid transportB = Guid.CreateVersion7();
        Assert.True(registry.TryEnter(character, transportA, out var first));
        Assert.NotNull(first);
        Assert.Equal(WorldSessionRegistry.TestScene, first.Scene);
        Assert.False(registry.TryEnter(character, transportB, out _));
        Assert.True(registry.IsCurrent(first));
        Assert.True(registry.Leave(first));
        Assert.False(registry.IsCurrent(first));
        Assert.True(registry.TryEnter(character, transportB, out var second));
        Assert.NotNull(second);
        Assert.NotEqual(first.LeaseId, second.LeaseId);
        Assert.False(registry.Leave(first));
        Assert.True(registry.IsCurrent(second));
        Assert.True(registry.Leave(second));
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task WorldEntryRequiresSelectionAndReleasesOnSocketDisconnect()
    {
        string connection = Environment.GetEnvironmentVariable(
            "CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL is required.");
        string login = "world-entry-" + Guid.NewGuid().ToString("N");
        const string password = "world-entry-test-only";
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        string account = await accounts.CreateAsync(login, hasher.Hash(password));
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        var character = await characters.CreateAsync(account,
            "W" + Guid.NewGuid().ToString("N")[..11], ClassicEvolution.Gameplay.PlayableClass.Warrior);
        Assert.NotNull(character);
        var handoff = new HandoffTicketStore();
        var auth = new AuthenticationService(accounts, hasher, new RecordingAuditSink(),
            handoff, hasher.Hash("world-entry-dummy"));
        int port = FindAvailablePort();
        await using var host = await BrowserLoginHost.StartAsync(port, auth, handoff, characters);
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        async Task<ClientWebSocket> NewSessionAsync()
        {
            using var response = await http.PostAsJsonAsync("/api/login",
                new { login, password }, deadline.Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using JsonDocument json = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(deadline.Token));
            var socket = await ConnectSocketAsync(port, deadline.Token);
            await SendTokenAsync(socket,
                json.RootElement.GetProperty("handoffToken").GetString()!, deadline.Token);
            using var connected = await ReceiveJsonAsync(socket, deadline.Token);
            Assert.Equal("Connected", connected.RootElement.GetProperty("status").GetString());
            // Transfer ownership to caller: the socket must not be disposed here.
            return socket;
        }

        using var first = await NewSessionAsync();
        await SendJsonAsync(first, new { action = "enterWorld" }, deadline.Token);
        using (var denied = await ReceiveJsonAsync(first, deadline.Token))
            Assert.Equal("Error", denied.RootElement.GetProperty("status").GetString());

        await SendJsonAsync(first, new { action = "selectCharacter",
            characterId = character.Id }, deadline.Token);
        using (var selected = await ReceiveJsonAsync(first, deadline.Token))
            Assert.Equal("CharacterSelected", selected.RootElement.GetProperty("status").GetString());
        await SendJsonAsync(first, new { action = "enterWorld" }, deadline.Token);
        using (var entered = await ReceiveJsonAsync(first, deadline.Token))
            Assert.Equal("WorldEntered", entered.RootElement.GetProperty("status").GetString());

        using var second = await NewSessionAsync();
        await SendJsonAsync(second, new { action = "selectCharacter",
            characterId = character.Id }, deadline.Token);
        using (var selected = await ReceiveJsonAsync(second, deadline.Token))
            Assert.Equal("CharacterSelected", selected.RootElement.GetProperty("status").GetString());
        await SendJsonAsync(second, new { action = "enterWorld" }, deadline.Token);
        using (var duplicate = await ReceiveJsonAsync(second, deadline.Token))
        {
            Assert.Equal("Error", duplicate.RootElement.GetProperty("status").GetString());
            Assert.Equal("Character is already in a session.",
                duplicate.RootElement.GetProperty("message").GetString());
        }

        await first.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test leave", deadline.Token);
        // An acknowledged websocket close is handled before release. Retry entry
        // only after the first handler's finally has released the lease.
        bool joined = false;
        for (int i = 0; i < 20 && !joined; i++)
        {
            await SendJsonAsync(second, new { action = "enterWorld" }, deadline.Token);
            using var result = await ReceiveJsonAsync(second, deadline.Token);
            joined = result.RootElement.GetProperty("status").GetString() == "WorldEntered";
            if (!joined) await Task.Delay(25, deadline.Token);
        }
        Assert.True(joined);
        await second.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test leave", deadline.Token);
    }

    [Fact]
    public void TwinCityIndexParsesKnownMapAndFailsClosedWithoutGeometry()
    {
        static byte[] CreateIndex(uint id, string path)
        {
            using var output = new MemoryStream();
            using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write(1u);
                writer.Write(id);
                byte[] bytes = Encoding.ASCII.GetBytes(path);
                writer.Write(checked((uint)bytes.Length));
                writer.Write(bytes);
                writer.Write(256u);
            }
            return output.ToArray();
        }

        byte[] valid = CreateIndex(1002, "map/map/newplain.DMap");
        using (var input = new MemoryStream(valid))
        {
            var catalog = GameMapIndex.Read(input);
            var twin = GameMapIndex.RequireTwinCity(catalog);
            Assert.Equal(GameMapIndex.TwinCityMapId, twin.MapId);
            Assert.Equal("map/map/newplain.DMap", twin.RelativePath);
            Assert.Equal(256u, twin.PuzzleSize);
            Assert.False(GameMapIndex.HasVerifiedCollisionData);
        }

        using (var foreign = new MemoryStream(CreateIndex(1002, "map/map/newplain.7z")))
            Assert.Throws<InvalidDataException>(() =>
                GameMapIndex.RequireTwinCity(GameMapIndex.Read(foreign)));
        using (var clientIndex = new MemoryStream(CreateIndex(1002, "map/map/newplain.7z")))
        {
            var clientTwin = GameMapIndex.RequireTwinCity5517(GameMapIndex.Read(clientIndex));
            Assert.Equal(1002u, clientTwin.MapId);
            Assert.Equal("map/map/newplain.7z", clientTwin.RelativePath);
        }
        using (var wrongClient = new MemoryStream(CreateIndex(1002, "map/map/newplain.DMap")))
            Assert.Throws<InvalidDataException>(() =>
                GameMapIndex.RequireTwinCity5517(GameMapIndex.Read(wrongClient)));

        using (var traversal = new MemoryStream(CreateIndex(1002, "map/../newplain.DMap")))
            Assert.Throws<InvalidDataException>(() => GameMapIndex.Read(traversal));

        using (var truncated = new MemoryStream(valid[..^1]))
            Assert.Throws<InvalidDataException>(() => GameMapIndex.Read(truncated));

        using (var extra = new MemoryStream([.. valid, 0]))
            Assert.Throws<InvalidDataException>(() => GameMapIndex.Read(extra));
    }

    [Fact]
    public void DMapFloorReadsBaseCollisionAndRejectsCorruptChecksums()
    {
        static byte[] BuildFloor()
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write((ulong)1003);
                writer.Write(new byte[260]);
                writer.Write(2u); // width
                writer.Write(2u); // height
                for (int y = 0; y < 2; y++)
                {
                    uint checksum = 0;
                    for (int x = 0; x < 2; x++)
                    {
                        ushort blocked = (ushort)(x == 1 && y == 0 ? 1 : 0);
                        ushort surface = 0;
                        short elevation = 0;
                        writer.Write(blocked);
                        writer.Write(surface);
                        writer.Write(elevation);
                        checksum = unchecked(checksum + (uint)(
                            blocked * (surface + y + 1) +
                            (elevation + 2) * (surface + x + 1)));
                    }
                    writer.Write(checksum);
                }
                writer.Write(0u); // passageway count
            }
            return stream.ToArray();
        }
        byte[] dmap = BuildFloor();
        byte[] version1004 = (byte[])dmap.Clone();
        BitConverter.GetBytes(1004UL).CopyTo(version1004, 0);
        using (var physicalVersion = new MemoryStream(version1004))
        {
            var floor1004 = DMapFloor.Read(physicalVersion);
            Assert.Equal(2, floor1004.Width);
            Assert.False(floor1004.IsTileAccessible(1, 0));
        }
        using (var input = new MemoryStream(dmap))
        {
            var floor = DMapFloor.Read(input);
            Assert.Equal(2, floor.Width);
            Assert.Equal(2, floor.Height);
            Assert.True(floor.IsTileAccessible(0, 0));
            Assert.False(floor.IsTileAccessible(1, 0));
            Assert.True(floor.IsTileAccessible(0, 1));
            Assert.False(floor.IsTileAccessible(-1, 0));
            Assert.False(floor.IsTileAccessible(2, 0));
            Assert.Equal((short)0, floor.Elevation(0, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => floor.Elevation(2, 0));
        }

        byte[] modified = (byte[])dmap.Clone();
        modified[288] ^= 0x01; // change the first row checksum
        using (var corrupt = new MemoryStream(modified))
            Assert.Throws<InvalidDataException>(() => DMapFloor.Read(corrupt));

        using (var truncated = new MemoryStream(dmap[..^3]))
            Assert.Throws<InvalidDataException>(() => DMapFloor.Read(truncated));

        byte[] large = (byte[])dmap.Clone();
        // width is at offset 268; reject unreasonable dimensions before allocating.
        BitConverter.GetBytes(999999u).CopyTo(large, 268);
        using (var oversized = new MemoryStream(large))
            Assert.Throws<InvalidDataException>(() => DMapFloor.Read(oversized));
    }


    [Fact]
    public void TwinCityAssetPairRequiresMatchingHashesIndexMappingAndFloorChecksums()
    {
        static byte[] BuildIndex(uint mapId)
        {
            using var output = new MemoryStream();
            using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write(1u);
                writer.Write(mapId);
                byte[] path = Encoding.ASCII.GetBytes("map/map/newplain.DMap");
                writer.Write((uint)path.Length);
                writer.Write(path);
                writer.Write(256u);
            }
            return output.ToArray();
        }

        static byte[] BuildDMap()
        {
            using var output = new MemoryStream();
            using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write(1003UL);
                writer.Write(new byte[260]);
                writer.Write(1u);
                writer.Write(1u);
                writer.Write((ushort)0); // passable
                writer.Write((ushort)0); // surface
                writer.Write((short)0);  // elevation
                writer.Write(2u);        // documented checksum for (0,0)
                writer.Write(0u);        // no passageways
            }
            return output.ToArray();
        }

        static TwinCityAssetEvidence VerifyFixture(byte[] index, byte[] dmap)
        {
            using var indexStream = new MemoryStream(index);
            using var dmapStream = new MemoryStream(dmap);
            return TwinCityAssetAttestation.VerifyExpectedBytes(
                indexStream, dmapStream, index.Length,
                Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(index)),
                dmap.Length,
                Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(dmap)));
        }

        byte[] indexBytes = BuildIndex(1002);
        byte[] dmapBytes = BuildDMap();
        TwinCityAssetEvidence fixture = VerifyFixture(indexBytes, dmapBytes);
        Assert.Equal(1002u, fixture.MapId);
        Assert.Equal("map/map/newplain.DMap", fixture.MapPath);
        Assert.Equal(1, fixture.Width);
        Assert.Equal(1, fixture.Height);
        Assert.True(fixture.BaseFloorChecksumsVerified);
        Assert.False(fixture.OverlayCollisionVerified);
        Assert.False(fixture.ReadyForWorldEntry);

        using (var index = new MemoryStream(indexBytes))
        using (var dmap = new MemoryStream(dmapBytes))
            Assert.Throws<InvalidDataException>(() =>
                TwinCityAssetAttestation.VerifyImpulseSource(index, dmap));

        byte[] badChecksum = (byte[])dmapBytes.Clone();
        badChecksum[282] ^= 0x01; // checksum at 8 + 260 + 8 + 6
        Assert.Throws<InvalidDataException>(() => VerifyFixture(indexBytes, badChecksum));

        Assert.Throws<InvalidDataException>(() => VerifyFixture(BuildIndex(2001), dmapBytes));

        using (var index = new MemoryStream(indexBytes))
        using (var dmap = new MemoryStream(dmapBytes))
            Assert.Throws<InvalidDataException>(() =>
                TwinCityAssetAttestation.VerifyExpectedBytes(
                    index, dmap, indexBytes.Length, new string('0', 64),
                    dmapBytes.Length,
                    Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(dmapBytes))));
    }


    [Fact]
    public void DMapSceneOverlayComposesWalkabilityAndRejectsInvalidLayersOrScenes()
    {
        static void FixedPath(BinaryWriter writer, string value, int width)
        {
            byte[] path = Encoding.ASCII.GetBytes(value);
            Assert.True(path.Length < width);
            writer.Write(path);
            writer.Write(new byte[width - path.Length]);
        }

        static byte[] BuildMap()
        {
            using var output = new MemoryStream();
            using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write(1004UL);
                writer.Write(new byte[260]);
                writer.Write(4u);
                writer.Write(4u);
                for (int y = 0; y < 4; y++)
                {
                    uint checksum = 0;
                    for (int x = 0; x < 4; x++)
                    {
                        writer.Write((ushort)1); // blocked base tile
                        writer.Write((ushort)0);
                        writer.Write((short)0);
                        checksum += (uint)((y + 1) + 2 * (x + 1));
                    }
                    writer.Write(checksum);
                }
                writer.Write(0u); // passageways
                writer.Write(2u); // layer count
                writer.Write(4u); // cover layer
                writer.Write(new byte[416]);
                writer.Write(1u); // scene layer
                FixedPath(writer, "map/Scene/fixture.scene", 260);
                writer.Write(3u); // origin X
                writer.Write(3u); // origin Y
                writer.Write(1u); // auxiliary count
                foreach (uint field in new uint[] { 0, 4, 20, 20, 1, 8 })
                    writer.Write(field);
                FixedPath(writer, "map/puzzle/skybg-move.pul", 260);
            }
            return output.ToArray();
        }

        static byte[] BuildScene()
        {
            using var output = new MemoryStream();
            using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write(1u); // scene part count
                writer.Write(new byte[332]); // visual scene header
                writer.Write(2u); // width
                writer.Write(2u); // height
                writer.Write(0u); // thickness
                writer.Write(0);  // part start X
                writer.Write(0);  // part start Y
                writer.Write(0u); // visual offset
                foreach (uint flag in new uint[] { 1, 0, 0, 1 })
                {
                    writer.Write(flag);
                    writer.Write(0); // scene surface
                    writer.Write(0); // scene elevation
                }
            }
            return output.ToArray();
        }

        byte[] dmap = BuildMap();
        byte[] scene = BuildScene();
        using (var input = new MemoryStream(dmap))
        {
            DMapFloor floor = DMapFloor.Read(input);
            DMapLayerIndex layers = DMapOverlayReader.ReadIndex(input);
            Assert.Single(layers.Scenes);
            Assert.Equal(1, layers.Covers);
            Assert.Equal(1, layers.AuxiliaryRecords);
            Assert.False(floor.IsTileAccessible(1, 1));
            DMapCollisionEvidence evidence = DMapOverlayReader.ApplyScenes(
                floor, layers, path =>
                {
                    Assert.Equal("map/Scene/fixture.scene", path);
                    return new MemoryStream(scene);
                });
            Assert.True(floor.IsTileAccessible(1, 1));
            Assert.False(floor.IsTileAccessible(2, 1));
            Assert.False(floor.IsTileAccessible(1, 2));
            Assert.True(floor.IsTileAccessible(2, 2));
            Assert.Equal(4, evidence.SceneTileCount);
            Assert.Equal(2, evidence.BecamePassable);
            Assert.Equal(0, evidence.BecameBlocked);
            Assert.False(evidence.ReadyForWorldEntry);
        }

        byte[] invalidScene = (byte[])scene.Clone();
        BitConverter.GetBytes(2u).CopyTo(invalidScene, 360);
        using (var input = new MemoryStream(dmap))
        {
            DMapFloor floor = DMapFloor.Read(input);
            var layers = DMapOverlayReader.ReadIndex(input);
            Assert.Throws<InvalidDataException>(() =>
                DMapOverlayReader.ApplyScenes(floor, layers,
                    _ => new MemoryStream(invalidScene)));
            Assert.False(floor.IsTileAccessible(1, 1)); // no partial mutation
        }

        using (var input = new MemoryStream(dmap))
        {
            DMapFloor floor = DMapFloor.Read(input);
            var layers = DMapOverlayReader.ReadIndex(input);
            Assert.Throws<InvalidDataException>(() =>
                DMapOverlayReader.ApplyScenes(floor, layers,
                    _ => new MemoryStream(scene[..^1])));
            Assert.False(floor.IsTileAccessible(1, 1));
        }

        byte[] invalidLayer = (byte[])dmap.Clone();
        BitConverter.GetBytes(99u).CopyTo(invalidLayer, 396);
        using (var input = new MemoryStream(invalidLayer))
        {
            _ = DMapFloor.Read(input);
            Assert.Throws<InvalidDataException>(() => DMapOverlayReader.ReadIndex(input));
        }

        using (var input = new MemoryStream(dmap[..^1]))
        {
            _ = DMapFloor.Read(input);
            Assert.Throws<InvalidDataException>(() => DMapOverlayReader.ReadIndex(input));
        }
    }


    [Fact]
    public void TwinCityGmtestSpawnValidationRejectsBlockedAndUnboundedTiles()
    {
        using var clear = new MemoryStream(BuildSpawnFloorFixture(null));
        DMapFloor verifiedFixture = DMapFloor.Read(clear);
        WorldEntryLocation location =
            TwinCityWorldEntryLoader.ValidatePortalForGmtest(verifiedFixture, 4, 4);
        Assert.Equal(1002u, location.MapId);
        Assert.Equal("Twin City", location.Scene);
        Assert.Equal("static-twin-city-gmtest", location.Mode);
        Assert.Equal(4, location.X);
        Assert.Equal(4, location.Y);

        var registry = new WorldSessionRegistry(location);
        Guid character = Guid.CreateVersion7(), transport = Guid.CreateVersion7();
        Assert.True(registry.TryEnter(character, transport, out WorldEntry? entered));
        Assert.NotNull(entered);
        Assert.Equal(1002u, entered.MapId);
        Assert.Equal("static-twin-city-gmtest", entered.Mode);
        Assert.Equal(4, entered.X);
        Assert.Equal(4, entered.Y);
        Assert.False(registry.TryEnter(character, Guid.CreateVersion7(), out _));
        Assert.True(registry.Leave(entered));

        using var blocked = new MemoryStream(BuildSpawnFloorFixture((6, 6)));
        var obstacle = DMapFloor.Read(blocked);
        Assert.Throws<InvalidDataException>(() =>
            TwinCityWorldEntryLoader.ValidatePortalForGmtest(obstacle, 4, 4));
        Assert.Throws<InvalidDataException>(() =>
            TwinCityWorldEntryLoader.ValidatePortalForGmtest(verifiedFixture, 1, 1));
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task BrowserSelectedCharacterEntersConfiguredTwinCityGmtestStaticWorld()
    {
        string connection = Environment.GetEnvironmentVariable(
            "CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real PostgreSQL is required.");
        string login = "twin-city-gmtest-" + Guid.NewGuid().ToString("N");
        string characterName = "T" + Guid.NewGuid().ToString("N")[..12];
        const string password = "twin-city-test-only";
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        await accounts.CreateAsync(login, hasher.Hash(password));
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        var handoff = new HandoffTicketStore();
        var authentication = new AuthenticationService(accounts, hasher,
            new RecordingAuditSink(), handoff, hasher.Hash("dummy-spawn-password"));

        // A synthetic floor exercises the end-to-end adapter, not the physical
        // Windows map loading gate (pinned real assets are not in GitHub).
        using var gridBytes = new MemoryStream(BuildSpawnFloorFixture((8, 4)));
        DMapFloor grid = DMapFloor.Read(gridBytes);
        WorldEntryLocation testLocation =
            TwinCityWorldEntryLoader.ValidatePortalForGmtest(grid, 4, 4);
        var world = new WorldSessionRegistry(testLocation, grid);

        int port = FindAvailablePort();
        await using var host = await BrowserLoginHost.StartAsync(
            port, authentication, handoff, characters, worldRegistry: world);
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
        using var missingTerrain = await http.GetAsync("/gmtest/terrain.png");
        Assert.Equal(HttpStatusCode.NotFound, missingTerrain.StatusCode);
        using var missingCharacter = await http.GetAsync("/gmtest/character.png");
        Assert.Equal(HttpStatusCode.NotFound, missingCharacter.StatusCode);
        using var missingWalk = await http.GetAsync("/gmtest/walk.png");
        Assert.Equal(HttpStatusCode.NotFound, missingWalk.StatusCode);
        using var missingPheasant = await http.GetAsync("/gmtest/pheasant.png");
        Assert.Equal(HttpStatusCode.NotFound, missingPheasant.StatusCode);
        using var loggedIn = await http.PostAsJsonAsync("/api/login", new { login, password });
        Assert.Equal(HttpStatusCode.OK, loggedIn.StatusCode);
        using JsonDocument credentials = JsonDocument.Parse(
            await loggedIn.Content.ReadAsStringAsync());
        string token = credentials.RootElement.GetProperty("handoffToken").GetString()!;

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var socket = await ConnectSocketAsync(port, timeout.Token);
        await SendTokenAsync(socket, token, timeout.Token);
        using (JsonDocument connected = await ReceiveJsonAsync(socket, timeout.Token))
            Assert.Equal("Connected", connected.RootElement.GetProperty("status").GetString());

        await SendJsonAsync(socket, new
            { action = "createCharacter", name = characterName, className = "Trojan" }, timeout.Token);
        Guid characterId;
        using (JsonDocument created = await ReceiveJsonAsync(socket, timeout.Token))
        {
            Assert.Equal("CharacterCreated", created.RootElement.GetProperty("status").GetString());
            characterId = created.RootElement.GetProperty("character").GetProperty("id").GetGuid();
        }
        await SendJsonAsync(socket, new { action = "selectCharacter", characterId }, timeout.Token);
        using (JsonDocument selected = await ReceiveJsonAsync(socket, timeout.Token))
            Assert.Equal("CharacterSelected", selected.RootElement.GetProperty("status").GetString());

        await SendJsonAsync(socket, new { action = "enterWorld" }, timeout.Token);
        using (JsonDocument entered = await ReceiveJsonAsync(socket, timeout.Token))
        {
            Assert.Equal("WorldEntered", entered.RootElement.GetProperty("status").GetString());
            Assert.Equal(1002u, entered.RootElement.GetProperty("mapId").GetUInt32());
            Assert.Equal("Twin City", entered.RootElement.GetProperty("scene").GetString());
            Assert.Equal("static-twin-city-gmtest", entered.RootElement.GetProperty("mode").GetString());
            Assert.Equal(4, entered.RootElement.GetProperty("x").GetInt32());
            Assert.Equal(4, entered.RootElement.GetProperty("y").GetInt32());
            Assert.True(entered.RootElement.GetProperty("movementEnabled").GetBoolean());
            AssertViewport(entered.RootElement, 4, 4, 8, 4);
        }
        for (int expectedX = 5; expectedX <= 7; expectedX++)
        {
            await SendJsonAsync(socket, new { action = "move", direction = "east" }, timeout.Token);
            using var moved = await ReceiveJsonAsync(socket, timeout.Token);
            Assert.Equal("WorldMoved", moved.RootElement.GetProperty("status").GetString());
            Assert.Equal(expectedX, moved.RootElement.GetProperty("x").GetInt32());
            Assert.Equal(4, moved.RootElement.GetProperty("y").GetInt32());
            AssertViewport(moved.RootElement, expectedX, 4, 8, 4);
        }
        await SendJsonAsync(socket, new { action = "move", direction = "east" }, timeout.Token);
        using (var blocked = await ReceiveJsonAsync(socket, timeout.Token))
            Assert.Equal("Error", blocked.RootElement.GetProperty("status").GetString());
        await SendJsonAsync(socket, new { action = "move", direction = "teleport", x = 0, y = 0 }, timeout.Token);
        using (var invalid = await ReceiveJsonAsync(socket, timeout.Token))
            Assert.Equal("Error", invalid.RootElement.GetProperty("status").GetString());
        await SendJsonAsync(socket, new { action = "enterWorld" }, timeout.Token);
        using (JsonDocument repeated = await ReceiveJsonAsync(socket, timeout.Token))
        {
            Assert.Equal("WorldEntered", repeated.RootElement.GetProperty("status").GetString());
            Assert.Equal(7, repeated.RootElement.GetProperty("x").GetInt32());
            AssertViewport(repeated.RootElement, 7, 4, 8, 4);
        }
        await SendJsonAsync(socket, new { action = "leaveWorld" }, timeout.Token);
        using (JsonDocument left = await ReceiveJsonAsync(socket, timeout.Token))
            Assert.Equal("WorldLeft", left.RootElement.GetProperty("status").GetString());
        await SendJsonAsync(socket, new { action = "move", direction = "west" }, timeout.Token);
        using (var afterLeave = await ReceiveJsonAsync(socket, timeout.Token))
            Assert.Equal("Error", afterLeave.RootElement.GetProperty("status").GetString());
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure,
            "GMTest complete", timeout.Token);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task TwoAuthenticatedBrowserSessionsSeeActivePeersAndSharedTestEntities()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real PostgreSQL is required.");
        const string password = "visibility-test-only";
        var hasher = new Pbkdf2PasswordHasher();
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        var handoff = new HandoffTicketStore();
        var authentication = new AuthenticationService(accounts, hasher,
            new RecordingAuditSink(), handoff, hasher.Hash("dummy-visibility-password"));
        using var bytes = new MemoryStream(BuildSpawnFloorFixture((8, 4)));
        var floor = DMapFloor.Read(bytes);
        var world = new WorldSessionRegistry(TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4), floor,
            enableTestEntities: true, enableTestCombat: true, testJumpRadius:3, testJumpCooldown:TimeSpan.FromSeconds(5));
        int port = FindAvailablePort();
        await using var host = await BrowserLoginHost.StartAsync(port, authentication, handoff, characters, worldRegistry: world);
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = deadline.Token;
        async Task<(ClientWebSocket Socket, string Name, Guid Id)> CreateAsync()
        {
            string suffix = Guid.NewGuid().ToString("N")[..12];
            string login = "visibility-" + suffix, name = "V" + suffix;
            await accounts.CreateAsync(login, hasher.Hash(password));
            using var result = await http.PostAsJsonAsync("/api/login", new { login, password }, ct);
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            using var credentials = JsonDocument.Parse(await result.Content.ReadAsStringAsync(ct));
            var socket = await ConnectSocketAsync(port, ct);
            try
            {
                await SendTokenAsync(socket, credentials.RootElement.GetProperty("handoffToken").GetString()!, ct);
                using var connected = await ReceiveJsonAsync(socket, ct);
                Assert.Equal("Connected", connected.RootElement.GetProperty("status").GetString());
                await SendJsonAsync(socket, new { action = "createCharacter", name, className = "Trojan" }, ct);
                using var created = await ReceiveJsonAsync(socket, ct);
                Assert.Equal("CharacterCreated", created.RootElement.GetProperty("status").GetString());
                Guid id = created.RootElement.GetProperty("character").GetProperty("id").GetGuid();
                await SendJsonAsync(socket, new { action = "selectCharacter", characterId = id }, ct);
                using var selected = await ReceiveJsonAsync(socket, ct);
                Assert.Equal("CharacterSelected", selected.RootElement.GetProperty("status").GetString());
                return (socket, name, id);
            }
            catch { socket.Dispose(); throw; }
        }
        async Task<JsonDocument> Command(ClientWebSocket s, object cmd)
        {
            await SendJsonAsync(s, cmd, ct);
            return await ReceiveJsonAsync(s, ct);
        }
        static void Peer(JsonDocument doc, Guid id, string name, int x, int y)
        {
            var peer = Assert.Single(doc.RootElement.GetProperty("viewport").GetProperty("peers").EnumerateArray());
            Assert.Equal(id, peer.GetProperty("id").GetGuid());
            Assert.Equal(name, peer.GetProperty("name").GetString());
            Assert.Equal(x, peer.GetProperty("x").GetInt32());
            Assert.Equal(y, peer.GetProperty("y").GetInt32());
            Assert.Equal(4, peer.EnumerateObject().Count());
        }
        static void Entities(JsonDocument doc)
        {
            var viewport = doc.RootElement.GetProperty("viewport");
            Assert.False(viewport.GetProperty("entitiesTruncated").GetBoolean());
            var entities = viewport.GetProperty("entities").EnumerateArray().ToArray();
            Assert.Equal(2, entities.Length);
            Assert.Equal(1u, entities[0].GetProperty("id").GetUInt32());
            Assert.Equal("npc", entities[0].GetProperty("kind").GetString());
            Assert.Equal("Test Guide", entities[0].GetProperty("name").GetString());
            Assert.Equal(6, entities[0].GetProperty("x").GetInt32());
            Assert.Equal(4, entities[0].GetProperty("y").GetInt32());
            Assert.Equal(2u, entities[1].GetProperty("id").GetUInt32());
            Assert.Equal("monster", entities[1].GetProperty("kind").GetString());
            Assert.Equal(4, entities[1].GetProperty("x").GetInt32());
            Assert.Equal(6, entities[1].GetProperty("y").GetInt32());
            Assert.All(entities, e => Assert.Equal(7, e.EnumerateObject().Count()));
            Assert.Equal(JsonValueKind.Null, entities[0].GetProperty("health").ValueKind);
            Assert.Equal(3, entities[1].GetProperty("maxHealth").GetInt32());
        }
        static void Denied(JsonDocument doc)
        {
            Assert.Equal("NpcInteractionDenied", doc.RootElement.GetProperty("status").GetString());
            Assert.False(doc.RootElement.TryGetProperty("text", out _));
        }
        static void Dialogue(JsonDocument doc)
        {
            Assert.Equal("NpcDialogue", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal(1u, doc.RootElement.GetProperty("entityId").GetUInt32());
            Assert.Equal("Test Guide", doc.RootElement.GetProperty("title").GetString());
            Assert.Contains("Welcome to Twin City!", doc.RootElement.GetProperty("text").GetString()!);
        }
        var a = await CreateAsync();
        using var first = a.Socket;
        var b = await CreateAsync();
        using var second = b.Socket;
        using (var before = await Command(first, new { action = "worldView" }))
            Assert.Equal(JsonValueKind.Null, before.RootElement.GetProperty("viewport").ValueKind);
        using (var before = await Command(first, new { action = "interactNpc", entityId = 1 })) Denied(before);
        using (var before = await Command(first, new { action = "attackMonster", entityId = 2 }))
            Assert.Equal("MonsterAttackDenied", before.RootElement.GetProperty("status").GetString());
        using (var entry = await Command(first, new { action = "enterWorld" }))
        {
            Assert.Empty(entry.RootElement.GetProperty("viewport").GetProperty("peers").EnumerateArray());
            Entities(entry);
        }
        using (var entry = await Command(second, new { action = "enterWorld" }))
        {
            Peer(entry, a.Id, a.Name, 4, 4);
            Entities(entry);
        }
        using (var view = await Command(first, new { action = "worldView" }))
            Peer(view, b.Id, b.Name, 4, 4);
        using (var far = await Command(first, new { action = "interactNpc", entityId = 1, x = 6, y = 4 })) Denied(far);
        using (var moved = await Command(second, new { action = "move", direction = "east" }))
            Assert.Equal("WorldMoved", moved.RootElement.GetProperty("status").GetString());
        using (var reply = await Command(second, new { action = "interactNpc", entityId = 1 })) Dialogue(reply);
        using (var reply = await Command(first, new { action = "interactNpc", entityId = 1, characterId = b.Id })) Denied(reply);
        using (var reply = await Command(second, new { action = "interactNpc", entityId = 2 })) Denied(reply);
        using (var reply = await Command(second, new { action = "interactNpc", entityId = 999 })) Denied(reply);
        using (var reply = await Command(second, new { action = "interactNpc", entityId = "1" })) Denied(reply);
        using (var view = await Command(first, new { action = "worldView" }))
        {
            Peer(view, b.Id, b.Name, 5, 4);
            Entities(view);
        }
        using (var moved = await Command(first, new { action = "move", direction = "south" }))
            Assert.Equal("WorldMoved", moved.RootElement.GetProperty("status").GetString());
        using (var view = await Command(second, new { action = "worldView" }))
            Peer(view, a.Id, a.Name, 4, 5);
        using (var denied = await Command(second, new { action = "attackMonster", entityId = 2, x = 4, y = 5, characterId = a.Id }))
            Assert.Equal("MonsterAttackDenied", denied.RootElement.GetProperty("status").GetString());
        using (var denied = await Command(first, new { action = "attackMonster", entityId = 1 }))
            Assert.Equal("MonsterAttackDenied", denied.RootElement.GetProperty("status").GetString());
        for (int hp = 2; hp >= 0; hp--)
        {
            using var hit = await Command(first, new { action = "attackMonster", entityId = 2, damage = 9999 });
            Assert.Equal("MonsterHit", hit.RootElement.GetProperty("status").GetString());
            Assert.Equal(1, hit.RootElement.GetProperty("damage").GetInt32());
            Assert.Equal(hp, hit.RootElement.GetProperty("health").GetInt32());
            Assert.Equal(hp == 0, hit.RootElement.GetProperty("defeated").GetBoolean());
            using var observed = await Command(second, new { action = "worldView" });
            var monster = observed.RootElement.GetProperty("viewport").GetProperty("entities").EnumerateArray().Single(e => e.GetProperty("id").GetUInt32() == 2);
            Assert.Equal(hp, monster.GetProperty("health").GetInt32());
        }
        using (var denied = await Command(first, new { action = "attackMonster", entityId = 2 }))
            Assert.Equal("MonsterAttackDenied", denied.RootElement.GetProperty("status").GetString());
        using (var left = await Command(second, new { action = "leaveWorld" }))
            Assert.Equal("WorldLeft", left.RootElement.GetProperty("status").GetString());
        using (var reply = await Command(second, new { action = "interactNpc", entityId = 1 })) Denied(reply);
        using (var view = await Command(first, new { action = "worldView" }))
        {
            Assert.Empty(view.RootElement.GetProperty("viewport").GetProperty("peers").EnumerateArray());
            Entities(view);
        }
        using (var entry = await Command(second, new { action = "enterWorld" }))
            Peer(entry, a.Id, a.Name, 4, 5);
        using (var denied = await Command(first,new { action="testJump",x="6",y=5 }))
            Assert.Equal("Error",denied.RootElement.GetProperty("status").GetString());
        using (var jump = await Command(first,new { action="testJump",x=6,y=5 }))
        {
            Assert.Equal("WorldJumped",jump.RootElement.GetProperty("status").GetString());
            Assert.Equal(6,jump.RootElement.GetProperty("x").GetInt32());
        }
        using (var seen = await Command(second,new { action="worldView" }))
            Peer(seen,a.Id,a.Name,6,5);
        using (var denied = await Command(first,new { action="testJump",x=4,y=5 }))
            Assert.Equal("Error",denied.RootElement.GetProperty("status").GetString());
        using (var seen = await Command(second,new { action="worldView" }))
            Peer(seen,a.Id,a.Name,6,5);
        await second.CloseAsync(WebSocketCloseStatus.NormalClosure, "GMTest complete", ct);
        bool removed = false;
        for (int i = 0; i < 30 && !removed; i++)
        {
            using var view = await Command(first, new { action = "worldView" });
            removed = view.RootElement.GetProperty("viewport").GetProperty("peers").GetArrayLength() == 0;
            if (!removed) await Task.Delay(50, ct);
        }
        Assert.True(removed);
        await first.CloseAsync(WebSocketCloseStatus.NormalClosure, "GMTest complete", ct);

        // The CI runner additionally executes the served UI in real Chrome.
        // Local test invocations without Chrome retain the protocol checks above.
        string? chrome = Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN");
        if (!string.IsNullOrEmpty(chrome))
        {
            string workspace = Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")
                ?? throw new InvalidOperationException("Browser probe workspace required.");
            string evidence = Environment.GetEnvironmentVariable("RUNNER_TEMP")
                ?? throw new InvalidOperationException("Browser probe evidence path required.");
            // Fresh isolated World fixture for the UI scenario; no reset of the defeated monster.
            int browserPort = FindAvailablePort();
            await using var browserItems = await PostgresItemStore.OpenAsync(connection, "gmtest");
            await using var browserSilver = await PostgresSilverLedger.OpenAsync(connection, "gmtest");
            var browserWorld = new WorldSessionRegistry(TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4), floor,
                enableTestEntities: true, enableTestCombat: true, testKillExperience:7,
                testSkillCooldown:TimeSpan.FromSeconds(5),
                settleCombined:(intent,amount)=>browserItems.TrySettleCombined(intent,tx=>
                    characters.ApplyGmtestProgress(tx,intent.GrantId,intent.CharacterId,amount,[]),
                    tx=>browserSilver.ApplyCredit(tx,intent.GrantId,intent.CharacterId,11)));
            await using var browserHost = await BrowserLoginHost.StartAsync(browserPort, authentication, handoff, characters,
                worldRegistry: browserWorld, items: browserItems, testInventoryCapacity: 1, testEquipment: true, silverLedger:browserSilver, warehouseCapacity:1, testTrade:true, testShopPrice:5, testSellPrice:2);
            string suffix = Guid.NewGuid().ToString("N")[..12];
            string browserLogin = "npc-browser-" + suffix, browserPassword = Guid.NewGuid().ToString("N");
            await accounts.CreateAsync(browserLogin, hasher.Hash(browserPassword));
            string tradeLogin = "trade-browser-" + suffix, tradePassword = Guid.NewGuid().ToString("N");
            await accounts.CreateAsync(tradeLogin, hasher.Hash(tradePassword));
            var start = new ProcessStartInfo("node")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
            };
            start.ArgumentList.Add(Path.Combine(workspace, "tests", "ClassicEvolution.Accounts.Tests", "npc-browser-probe.cjs"));
            start.Environment["CQ_NPC_URL"] = $"http://127.0.0.1:{browserPort}/login";
            start.Environment["CQ_NPC_LOGIN"] = browserLogin;
            start.Environment["CQ_NPC_PASSWORD"] = browserPassword;
            start.Environment["CQ_NPC_NAME"] = "N" + suffix;
            start.Environment["CQ_TRADE_LOGIN"] = tradeLogin;
            start.Environment["CQ_TRADE_PASSWORD"] = tradePassword;
            start.Environment["CQ_TRADE_NAME"] = "T" + suffix;
            start.Environment["CQ_TRADE_SCREENSHOT"] = Path.Combine(evidence, "trade-proof.png");
            start.Environment["CQ_NPC_SCREENSHOT"] = Path.Combine(evidence, "npc-dialogue-proof.png");
            start.Environment["CQ_COMBAT_SCREENSHOT"] = Path.Combine(evidence, "monster-combat-proof.png");
            start.Environment["CQ_ITEMS_SCREENSHOT"] = Path.Combine(evidence, "item-equipment-proof.png");
            start.Environment["CQ_WAREHOUSE_SCREENSHOT"] = Path.Combine(evidence, "warehouse-proof.png");
            using var browser = Process.Start(start) ?? throw new InvalidOperationException("Browser probe did not start.");
            var stdout = browser.StandardOutput.ReadToEndAsync();
            var stderr = browser.StandardError.ReadToEndAsync();
            using var browserTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(75));
            try { await browser.WaitForExitAsync(browserTimeout.Token); }
            finally { if (!browser.HasExited) browser.Kill(entireProcessTree: true); }
            string output = await stdout;
            string errors = await stderr;
            Assert.True(browser.ExitCode == 0, "Chrome NPC probe failed: " + errors);
            Assert.Contains("NPC_CHROME_PASS", output);
            Assert.Contains("GAMEPLAY_SHELL_CHROME_PASS", output);
            Assert.Contains("COMBAT_CHROME_PASS", output);
            Assert.Contains("ITEMS_CHROME_PASS", output);
            Assert.Contains("SILVER_CHROME_PASS", output);
            Assert.Contains("SKILL_CHROME_PASS", output);
            Assert.Contains("WAREHOUSE_CHROME_PASS", output);
            Assert.Contains("TRADE_CHROME_PASS", output);
            Assert.Contains("SHOP_CHROME_PASS", output);
            Assert.Contains("SALE_CHROME_PASS", output);
            Assert.True(File.Exists(start.Environment["CQ_TRADE_SCREENSHOT"]));
            Assert.True(File.Exists(start.Environment["CQ_WAREHOUSE_SCREENSHOT"]));
            Assert.True(File.Exists(start.Environment["CQ_ITEMS_SCREENSHOT"]));
            // Browser proof additionally verifies server-confirmed re-entry; the existing DB tests cover durable reopen.
            Assert.True(File.Exists(start.Environment["CQ_COMBAT_SCREENSHOT"]));
            Assert.True(File.Exists(start.Environment["CQ_NPC_SCREENSHOT"]));
        }
    }

    private static void AssertViewport(JsonElement root, int x, int y, int blockedX, int blockedY)
    {
        JsonElement v = root.GetProperty("viewport");
        int ox = v.GetProperty("originX").GetInt32(), oy = v.GetProperty("originY").GetInt32();
        Assert.Equal(21, v.GetProperty("size").GetInt32());
        var rows = v.GetProperty("rows").EnumerateArray().Select(r => r.GetString()!).ToArray();
        Assert.Equal(21, rows.Length);
        Assert.All(rows, row => Assert.Equal(21, row.Length));
        Assert.Equal('.', rows[y - oy][x - ox]);
        Assert.Equal('#', rows[blockedY - oy][blockedX - ox]);
        Assert.Equal(' ', rows[0][0]); // fixture outside map
    }

    [Fact]
    public void TestJumpIsOptInFencedCollisionCheckedAndMonotonic()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture((8,4)));
        var floor=DMapFloor.Read(bytes);
        var entry=TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor,4,4);
        var clock=new RespawnTestClock();
        var disabled=new WorldSessionRegistry(entry,floor);
        Guid character=Guid.NewGuid(), transport=Guid.NewGuid();
        Assert.True(disabled.TryEnter(character,transport,out var off));
        Assert.False(disabled.TryTestJump(off,6,4,out _));
        Assert.Throws<ArgumentException>(()=>new WorldSessionRegistry(entry,floor,testJumpRadius:3));
        var world=new WorldSessionRegistry(entry,floor,clock:clock,testJumpRadius:3,testJumpCooldown:TimeSpan.FromSeconds(1));
        Assert.True(world.TryEnter(character,transport,out var lease));
        Assert.False(world.TryTestJump(null,6,4,out _));
        Assert.False(world.TryTestJump(lease,4,4,out _));
        Assert.False(world.TryTestJump(lease,int.MaxValue,4,out _));
        Assert.False(world.TryTestJump(lease,8,4,out _));
        Assert.True(world.TryTestJump(lease,6,4,out var jumped));
        Assert.Equal(6,jumped!.X);
        Assert.False(world.TryTestJump(lease,7,4,out _));
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(world.TryTestJump(lease,8,4,out _)); // blocked landing
        Assert.False(world.TryTestJump(lease,9,4,out _)); // blocked corridor
        Assert.True(world.TryTestJump(lease,7,5,out var diagonal));
        Assert.Equal((7,5),(diagonal!.X,diagonal.Y));
        Assert.True(world.Leave(lease));
        Assert.True(world.TryEnter(character,Guid.NewGuid(),out var next));
        Assert.False(world.TryTestJump(lease,6,4,out _));
        Assert.False(world.TryTestJump(next,6,4,out _)); // reconnect cannot bypass cooldown
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(world.TryTestJump(next,6,4,out _));
    }

    [Fact]
    public void WorldMovementIsFencedAndRejectsBlockedOutOfBoundsAndSandboxSteps()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture((8, 4)));
        var floor = DMapFloor.Read(bytes);
        var registry = new WorldSessionRegistry(
            TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4), floor);
        Guid character = Guid.NewGuid(), transport = Guid.NewGuid();
        Assert.False(registry.TryMove(null, "east", out _));
        Assert.Null(registry.GetViewport(null));
        Assert.True(registry.TryEnter(character, transport, out var lease));
        Assert.False(registry.TryMove(lease, "northeast", out _));
        for (int x = 5; x <= 7; x++)
        {
            Assert.True(registry.TryMove(lease, "east", out var moved));
            Assert.Equal(x, moved!.X);
        }
        Assert.False(registry.TryMove(lease, "east", out _));
        for (int y = 3; y >= 0; y--)
        {
            Assert.True(registry.TryMove(lease, "north", out var moved));
            Assert.Equal(y, moved!.Y);
        }
        Assert.False(registry.TryMove(lease, "north", out _));
        Assert.True(registry.Leave(lease));
        Assert.True(registry.TryEnter(character, Guid.NewGuid(), out var next));
        Assert.False(registry.TryMove(lease, "west", out _));
        Assert.Null(registry.GetViewport(lease));
        Assert.NotNull(registry.GetViewport(next));
        Assert.True(registry.TryMove(next, "west", out var fresh));
        Assert.Equal(3, fresh!.X);
        var sandbox = new WorldSessionRegistry();
        Assert.True(sandbox.TryEnter(character, transport, out var sandboxLease));
        Assert.False(sandbox.TryMove(sandboxLease, "east", out _));
        Assert.Null(sandbox.GetViewport(sandboxLease));
    }

    [Fact]
    public void TestEntitiesAreOptInCollisionValidatedAndFenced()
    {
        // Validate the entry on a clean floor, then use a separate synthetic
        // collision fixture to exercise the entity-specific blocked-tile gate.
        using var clear = new MemoryStream(BuildSpawnFloorFixture(null));
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(DMapFloor.Read(clear), 4, 4);
        using var bytes = new MemoryStream(BuildSpawnFloorFixture((6, 4)));
        var floor = DMapFloor.Read(bytes);
        var disabled = new WorldSessionRegistry(entry, floor);
        Assert.True(disabled.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var noEntities));
        Assert.Empty(disabled.GetViewport(noEntities)!.Entities);
        Assert.Throws<ArgumentException>(() => new WorldSessionRegistry(enableTestEntities: true));
        Assert.Throws<ArgumentException>(() => new WorldSessionRegistry(entry, floor, enablePheasantPreview: true));
        var enabled = new WorldSessionRegistry(entry, floor, enableTestEntities: true);
        Assert.Null(enabled.GetViewport(null));
        Assert.True(enabled.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var lease));
        var entities = enabled.GetViewport(lease)!.Entities;
        Assert.Equal(2, entities.Length);
        Assert.Equal(2, entities.Select(e => e.Id).Distinct().Count());
        Assert.Equal(2, entities.Select(e => (e.X, e.Y)).Distinct().Count());
        Assert.All(entities, e => {
            Assert.Equal(entry.MapId, e.MapId);
            Assert.True(floor.IsTileAccessible(e.X, e.Y));
            Assert.NotEqual((6, 4), (e.X, e.Y));
        });
        Assert.True(enabled.Leave(lease));
        Assert.Null(enabled.GetViewport(lease));
    }

    [Fact]
    public void TestEntitiesOutsideViewportAreNotSent()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null, 40));
        var floor = DMapFloor.Read(bytes);
        var world = new WorldSessionRegistry(TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4), floor,
            enableTestEntities: true);
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var lease));
        Assert.Equal(2, world.GetViewport(lease)!.Entities.Length);
        for (int x = 4; x < 24; x++) Assert.True(world.TryMove(lease, "east", out _));
        Assert.Empty(world.GetViewport(lease)!.Entities);
    }

    [Fact]
    public void TestNpcDialogueUsesCurrentFencedPositionAndRejectsNonNpcTargets()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
        var floor = DMapFloor.Read(bytes);
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4);
        var world = new WorldSessionRegistry(entry, floor, enableTestEntities: true);
        var character = Guid.NewGuid();
        Assert.Null(world.GetTestNpcDialogue(null, 1));
        Assert.True(world.TryEnter(character, Guid.NewGuid(), out var lease));
        Assert.Null(world.GetTestNpcDialogue(lease, 1));
        Assert.True(world.TryMove(lease, "east", out var moved));
        var dialogue = world.GetTestNpcDialogue(lease, 1);
        Assert.NotNull(dialogue);
        Assert.Equal(1u, dialogue.EntityId);
        Assert.Null(world.GetTestNpcDialogue(moved, 2));
        Assert.Null(world.GetTestNpcDialogue(moved, 999));
        Assert.True(world.TryMove(lease, "west", out _));
        Assert.Null(world.GetTestNpcDialogue(moved, 1));
        Assert.True(world.Leave(lease));
        Assert.True(world.TryEnter(character, Guid.NewGuid(), out var next));
        Assert.True(world.TryMove(next, "east", out _));
        Assert.Null(world.GetTestNpcDialogue(lease, 1));
        Assert.NotNull(world.GetTestNpcDialogue(next, 1));
        var disabled = new WorldSessionRegistry(entry, floor);
        Assert.True(disabled.TryEnter(character, Guid.NewGuid(), out var off));
        Assert.True(disabled.TryMove(off, "east", out _));
        Assert.Null(disabled.GetTestNpcDialogue(off, 1));
    }

    [Fact]
    public void TestMonsterHitsAreOptInFencedAndSharedWithoutNegativeHealth()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
        var floor = DMapFloor.Read(bytes);
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4);
        Assert.Throws<ArgumentException>(() => new WorldSessionRegistry(entry, floor, enableTestCombat: true));
        var disabled = new WorldSessionRegistry(entry, floor, enableTestEntities: true);
        Assert.True(disabled.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var off));
        Assert.True(disabled.TryMove(off, "south", out _));
        Assert.Null(disabled.TryTestMonsterHit(off, 2));
        var world = new WorldSessionRegistry(entry, floor, enableTestEntities: true, enableTestCombat: true);
        Guid id = Guid.NewGuid();
        Assert.True(world.TryEnter(id, Guid.NewGuid(), out var lease));
        Assert.Null(world.TryTestMonsterHit(lease, 2));
        Assert.True(world.TryMove(lease, "south", out _));
        Assert.Null(world.TryTestMonsterHit(lease, 999));
        Assert.True(world.Leave(lease));
        Assert.True(world.TryEnter(id, Guid.NewGuid(), out var next));
        Assert.True(world.TryMove(next, "south", out _));
        Assert.Null(world.TryTestMonsterHit(lease, 2));
        var hits = new System.Collections.Concurrent.ConcurrentBag<GmtestMonsterHit>();
        Parallel.For(0, 12, _ =>
        {
            if (world.TryTestMonsterHit(next, 2) is { } hit) hits.Add(hit);
        });
        Assert.Equal(3, hits.Count);
        Assert.Single(hits, h => h.Defeated);
        Assert.Equal(new[] { 0, 1, 2 }, hits.Select(h => h.Health).OrderBy(h => h).ToArray());
        Assert.Null(world.TryTestMonsterHit(next, 2));
    }

    [Fact]
    public void PheasantResponseIsOptInSharedBoundedAndNeverEmittedAfterDeath()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
        var floor = DMapFloor.Read(bytes);
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4);
        Assert.Throws<ArgumentException>(() => new WorldSessionRegistry(entry, floor,
            enableTestEntities: true, enableTestCombat: true, enablePheasantResponse: true));
        var off = new WorldSessionRegistry(entry, floor, true, true, true);
        Assert.True(off.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var disabled));
        Assert.True(off.TryMove(disabled, "south", out _));
        Assert.NotNull(off.TryTestMonsterHit(disabled, 2));
        Assert.Null(off.GetViewport(disabled)!.Entities.Single(e => e.Id == 2).Response);
        var world = new WorldSessionRegistry(entry, floor, true, true, true, true);
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var a));
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var b));
        WorldEntity Monster(WorldEntry? lease) => world.GetViewport(lease)!.Entities.Single(e => e.Id == 2);
        Assert.Null(world.TryTestMonsterHit(a, 2));
        Assert.Null(Monster(b).Response);
        Assert.True(world.TryMove(a, "south", out var moved));
        Assert.NotNull(world.TryTestMonsterHit(a, 2));
        Assert.Equal(new GmtestMonsterResponse(1, moved!.X, moved.Y), Monster(b).Response);
        Assert.Equal(Monster(a), Monster(b));
        Assert.Null(world.TryTestMonsterHit(b, 2));
        Assert.Equal(1, Monster(b).Response!.Sequence);
        Assert.True(world.TryMove(b, "south", out var movedB));
        Assert.NotNull(world.TryTestMonsterHit(b, 2));
        Assert.Equal(new GmtestMonsterResponse(2, movedB!.X, movedB.Y), Monster(a).Response);
        Assert.True(world.TryTestMonsterHit(a, 2)!.Defeated);
        Assert.Null(Monster(b).Response);
        Assert.Equal(0, Monster(a).Health);
        Assert.Null(world.TryTestMonsterHit(a, 2));
        Assert.Null(Monster(a).Response);
    }

    [Fact]
    public void TestMonsterRespawnIsOptInTimedSharedAndFencesOldTarget()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
        var floor = DMapFloor.Read(bytes);
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4);
        var clock = new RespawnTestClock();
        var delay = TimeSpan.FromSeconds(5);
        Assert.Throws<ArgumentException>(() => new WorldSessionRegistry(entry, floor,
            enableTestEntities: true, testRespawnDelay: delay));
        Assert.Throws<ArgumentException>(() => new WorldSessionRegistry(entry, floor,
            true, true, testRespawnDelay: TimeSpan.Zero));
        var world = new WorldSessionRegistry(entry, floor, true, true, true, true, delay, clock);
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var a));
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var b));
        Assert.True(world.TryMove(a, "south", out _));
        Assert.True(world.TryMove(b, "south", out _));
        WorldEntity Monster(WorldEntry? lease) => Assert.Single(world.GetViewport(lease)!.Entities,
            e => e.Kind == WorldEntityKind.Monster);
        var initial = Monster(a);
        for (int i = 0; i < 3; i++) Assert.NotNull(world.TryTestMonsterHit(a, initial.Id));
        Assert.Equal(0, Monster(b).Health);
        clock.Advance(TimeSpan.FromMilliseconds(4999));
        Assert.Null(world.TryTestMonsterHit(b, initial.Id));
        Assert.Equal(initial.Id, Monster(a).Id);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        var views = new System.Collections.Concurrent.ConcurrentBag<WorldEntity>();
        Parallel.For(0, 12, i => views.Add(Monster(i % 2 == 0 ? a : b)));
        Assert.All(views, e => {
            Assert.Equal(initial.Id + 1, e.Id);
            Assert.Equal(initial.MaxHealth, e.Health);
            Assert.Equal((initial.X, initial.Y), (e.X, e.Y));
            Assert.Null(e.Response);
        });
        Assert.Null(world.TryTestMonsterHit(a, initial.Id));
        Assert.Equal(initial.MaxHealth, Monster(b).Health);
        Assert.NotNull(world.TryTestMonsterHit(b, initial.Id + 1));
        Assert.Equal(2, Monster(a).Health);
        Assert.Equal(1, Monster(a).Response!.Sequence);
        Assert.True(world.Leave(a));
        Assert.Null(world.TryTestMonsterHit(a, initial.Id + 1));
        Assert.NotNull(world.TryTestMonsterHit(b, initial.Id + 1));
        Assert.True(world.TryTestMonsterHit(b, initial.Id + 1)!.Defeated);
        clock.Advance(delay);
        Assert.Equal(initial.Id + 2, Monster(b).Id);
        Assert.Equal(initial.MaxHealth, Monster(b).Health);
        var disabled = new WorldSessionRegistry(entry, floor, true, true, clock: clock);
        Assert.True(disabled.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var c));
        Assert.True(disabled.TryMove(c, "south", out _));
        for (int i = 0; i < 3; i++) Assert.NotNull(disabled.TryTestMonsterHit(c, 2));
        clock.Advance(delay);
        Assert.Equal(0, Assert.Single(disabled.GetViewport(c)!.Entities,
            e => e.Kind == WorldEntityKind.Monster).Health);
    }

    [Fact]
    public void TestMonsterAiIsClockDrivenFencedAndCannotDamageDefeatedOrDistantPlayers()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
        var floor = DMapFloor.Read(bytes);
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4);
        var clock = new RespawnTestClock();
        var interval = TimeSpan.FromSeconds(2);
        Assert.Throws<ArgumentException>(() => new WorldSessionRegistry(entry, floor,
            testAttackInterval: interval));
        var off = new WorldSessionRegistry(entry, floor, true, true, clock: clock);
        Assert.True(off.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var disabled));
        Assert.Null(off.GetViewport(disabled)!.PlayerVitals);
        Assert.Null(off.TickTestMonsterAi());

        var world = new WorldSessionRegistry(entry, floor, true, true,
            clock: clock, testAttackInterval: interval);
        Guid id = Guid.NewGuid();
        Assert.True(world.TryEnter(id, Guid.NewGuid(), out var a));
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var b));
        GmtestPlayerVitals Vitals(WorldEntry? lease) => world.GetViewport(lease)!.PlayerVitals!;
        clock.Advance(interval);
        Assert.Null(world.TickTestMonsterAi()); // both distant
        Assert.True(world.TryMove(a, "south", out _));
        Assert.Equal(3, Vitals(a).Health);
        clock.Advance(TimeSpan.FromMilliseconds(1999));
        Assert.Null(world.TickTestMonsterAi());
        clock.Advance(TimeSpan.FromMilliseconds(1));
        var hits = new System.Collections.Concurrent.ConcurrentBag<GmtestMonsterAttack>();
        Parallel.For(0, 12, _ => { if (world.TickTestMonsterAi() is { } hit) hits.Add(hit); });
        Assert.Single(hits);
        Assert.Equal(2, Vitals(a).Health);
        clock.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(1, world.TickTestMonsterAi()!.Health);
        Assert.Null(world.TickTestMonsterAi()); // no catch-up burst
        clock.Advance(interval);
        Assert.True(world.TickTestMonsterAi()!.Defeated);
        Assert.Equal(new GmtestPlayerVitals(0, 3, true), Vitals(a));
        Assert.Equal(3, Vitals(b).Health);
        Assert.False(world.TryMove(a, "north", out _));
        Assert.Null(world.TryTestMonsterHit(a, 2));
        clock.Advance(interval);
        Assert.Null(world.TickTestMonsterAi());
        Assert.True(world.Leave(a));
        Assert.True(world.TryEnter(id, Guid.NewGuid(), out var reentered));
        Assert.Equal(0, Vitals(reentered).Health);
        Assert.Null(world.GetViewport(a));
        Assert.False(world.TryMove(reentered, "south", out _));
        Assert.True(world.TryMove(b, "south", out _));
        for (int i = 0; i < 3; i++) Assert.NotNull(world.TryTestMonsterHit(b, 2));
        clock.Advance(interval);
        Assert.Null(world.TickTestMonsterAi()); // dead monster cannot attack
        Assert.Equal(3, Vitals(b).Health);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task RetainedStarOfAccuracyConvertsOnlyValidBasicMissesUntilExpiry()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12], password=Guid.NewGuid().ToString("N");
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        async Task<(string Login,string Owner,Guid Id)> Create(string prefix,bool learn)
        {
            string login=prefix+suffix;
            string owner=await accounts.CreateAsync(login,hasher.Hash(password));
            Guid id=(await characters.CreateAsync(owner,prefix.Replace("-","")+suffix[..8],
                ClassicEvolution.Gameplay.PlayableClass.WaterTaoist))!.Id;
            await using var db=new NpgsqlConnection(connection);
            await db.OpenAsync();
            await using var seed=new NpgsqlCommand("UPDATE characters SET level=110 WHERE realm_id='gmtest' AND character_id=$1",db);
            seed.Parameters.AddWithValue(id);
            Assert.Equal(1,await seed.ExecuteNonQueryAsync());
            if(learn)
            {
                await using var skills=new NpgsqlCommand("INSERT INTO gmtest_reborn_skill_state(realm_id,character_id,skill_name) VALUES('gmtest',$1,'Cure'),('gmtest',$1,'StarOfAccuracy')",db);
                skills.Parameters.AddWithValue(id);
                Assert.Equal(2,await skills.ExecuteNonQueryAsync());
            }
            Assert.False(await characters.CanUseGmtestRetainedSkillAsync(owner,id,ClassicEvolution.Gameplay.GmtestWaterSkill.StarOfAccuracy));
            Assert.NotNull(await characters.TryApplyGmtestRebirthAsync(owner,id,0,
                ClassicEvolution.Gameplay.PlayableClass.Ninja,testSkillRetention:true));
            return (login,owner,id);
        }
        var a=await Create("ac-a-",true);
        var b=await Create("ac-b-",false);
        Assert.True(await characters.CanUseGmtestRetainedSkillAsync(a.Owner,a.Id,ClassicEvolution.Gameplay.GmtestWaterSkill.StarOfAccuracy));
        Assert.False(await characters.CanUseGmtestRetainedSkillAsync(b.Owner,a.Id,ClassicEvolution.Gameplay.GmtestWaterSkill.StarOfAccuracy));
        Assert.False(await characters.CanUseGmtestRetainedSkillAsync(b.Owner,b.Id,ClassicEvolution.Gameplay.GmtestWaterSkill.StarOfAccuracy));
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct=deadline.Token;
        using var bytes=new MemoryStream(BuildSpawnFloorFixture(null));
        var floor=DMapFloor.Read(bytes);
        var clock=new RespawnTestClock();
        var interval=TimeSpan.FromSeconds(2);
        var cooldown=TimeSpan.FromSeconds(4);
        var entry=TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor,4,4);
        Assert.Throws<ArgumentException>(()=>new WorldSessionRegistry(entry,floor,true,true,testStarOfAccuracyDuration:TimeSpan.FromSeconds(5)));
        var world=new WorldSessionRegistry(entry,floor,true,true,clock:clock,
            testRespawnDelay:interval,testAttackInterval:interval,testSkillCooldown:cooldown,testRetainedCureHp:1,testStarOfAccuracyDuration:TimeSpan.FromSeconds(5));
        var handoff=new HandoffTicketStore();
        var auth=new AuthenticationService(accounts,hasher,new RecordingAuditSink(),handoff,hasher.Hash("dummy-cure"));
        int port=FindAvailablePort();
        await using var host=await BrowserLoginHost.StartAsync(port,auth,handoff,characters,worldRegistry:world);
        async Task<JsonElement> Command(ClientWebSocket socket,object value,string status)
        {
            await SendJsonAsync(socket,value,ct);
            using var reply=await ReceiveJsonAsync(socket,ct);
            Assert.Equal(status,reply.RootElement.GetProperty("status").GetString());
            return reply.RootElement.Clone();
        }
        async Task<ClientWebSocket> Login(string login,Guid id)
        {
            using var http=new HttpClient{BaseAddress=new Uri($"http://127.0.0.1:{port}")};
            using var reply=await http.PostAsJsonAsync("/api/login",new {login,password},ct);
            Assert.Equal(HttpStatusCode.OK,reply.StatusCode);
            using var token=JsonDocument.Parse(await reply.Content.ReadAsStringAsync(ct));
            var socket=await ConnectSocketAsync(port,ct);
            try
            {
                await SendTokenAsync(socket,token.RootElement.GetProperty("handoffToken").GetString()!,ct);
                using var ready=await ReceiveJsonAsync(socket,ct);
                Assert.Equal("Connected",ready.RootElement.GetProperty("status").GetString());
                await Command(socket,new {action="selectCharacter",characterId=id},"CharacterSelected");
                return socket;
            }
            catch {socket.Dispose();throw;}
        }
        static int Hp(JsonElement reply)=>reply.GetProperty("viewport").GetProperty("playerVitals").GetProperty("health").GetInt32();
        static bool Active(JsonElement reply)=>reply.GetProperty("viewport").GetProperty("playerVitals").GetProperty("testStarOfAccuracyActive").GetBoolean();
        var accuracy=new {action="useTestRetainedStarOfAccuracy",characterId=a.Id,targetId=b.Id,damage=999,duration=999,authorized=true};
        using var good=await Login(a.Login,a.Id);
        using var bad=await Login(b.Login,b.Id);
        using var duplicate=await Login(a.Login,a.Id);
        await Command(good,accuracy,"RetainedStarOfAccuracyDenied");
        Assert.True((await Command(good,new {action="enterWorld"},"WorldEntered")).GetProperty("retainedStarOfAccuracyEnabled").GetBoolean());
        Assert.False((await Command(bad,new {action="enterWorld"},"WorldEntered")).GetProperty("retainedStarOfAccuracyEnabled").GetBoolean());
        await Command(bad,accuracy,"RetainedStarOfAccuracyDenied");
        await Command(duplicate,new {action="enterWorld"},"Error");
        await Command(duplicate,accuracy,"RetainedStarOfAccuracyDenied");
        await Command(bad,new {action="move",direction="south"},"WorldMoved");
        var normal=await Command(bad,new {action="attackMonster",entityId=2,damage=999},"MonsterHit");
        Assert.Equal(0,normal.GetProperty("damage").GetInt32());
        Assert.Equal(3,normal.GetProperty("health").GetInt32());
        await Command(bad,new {action="leaveWorld"},"WorldLeft");
        Assert.True(Active(await Command(good,accuracy,"RetainedStarOfAccuracyApplied")));
        await Command(good,accuracy,"RetainedStarOfAccuracyDenied");
        await Command(good,new {action="attackMonster",entityId=2},"MonsterAttackDenied");
        await Command(good,new {action="move",direction="south"},"WorldMoved");
        var boosted=await Command(good,new {action="attackMonster",entityId=2,damage=999},"MonsterHit");
        Assert.Equal(1,boosted.GetProperty("damage").GetInt32());
        Assert.Equal(2,boosted.GetProperty("health").GetInt32());
        Assert.False(boosted.GetProperty("defeated").GetBoolean());
        await Command(good,new {action="attackMonster",entityId=999},"MonsterAttackDenied");
        await Command(good,new {action="leaveWorld"},"WorldLeft");
        await good.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        using var reconnect=await Login(a.Login,a.Id);
        Assert.True(Active(await Command(reconnect,new {action="enterWorld"},"WorldEntered")));
        await Command(reconnect,accuracy,"RetainedStarOfAccuracyDenied");
        clock.Advance(TimeSpan.FromSeconds(5));
        Assert.False(Active(await Command(reconnect,new {action="worldView"},"WorldView")));
        await Command(reconnect,new {action="move",direction="south"},"WorldMoved");
        var expired=await Command(reconnect,new {action="attackMonster",entityId=2,damage=999},"MonsterHit");
        Assert.Equal(0,expired.GetProperty("damage").GetInt32());
        Assert.Equal(2,expired.GetProperty("health").GetInt32());
        var skill=await Command(reconnect,new {action="useTestSkill",entityId=2},"MonsterHit");
        Assert.Equal(1,skill.GetProperty("damage").GetInt32());
        Assert.Equal(1,skill.GetProperty("health").GetInt32());
        await Command(reconnect,accuracy,"RetainedStarOfAccuracyDenied");
        clock.Advance(cooldown);
        clock.Advance(interval); world.TickTestMonsterAi();
        Assert.Equal(2,Hp(await Command(reconnect,new {action="worldView"},"WorldView")));
        Assert.True(Active(await Command(reconnect,accuracy,"RetainedStarOfAccuracyApplied")));
        await Command(reconnect,new {action="useTestRetainedCure"},"RetainedCureDenied");
        clock.Advance(interval); world.TickTestMonsterAi();
        clock.Advance(interval); world.TickTestMonsterAi();
        var dead=await Command(reconnect,new {action="worldView"},"WorldView");
        Assert.Equal(0,Hp(dead)); Assert.False(Active(dead));
        await Command(reconnect,accuracy,"RetainedStarOfAccuracyDenied");
        await reconnect.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        await bad.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        await duplicate.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);

    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task RetainedStigmaUsesDurableAuthorizationAndBoundedDamageUntilExpiry()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12], password=Guid.NewGuid().ToString("N");
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        async Task<(string Login,string Owner,Guid Id)> Create(string prefix,bool learn)
        {
            string login=prefix+suffix;
            string owner=await accounts.CreateAsync(login,hasher.Hash(password));
            Guid id=(await characters.CreateAsync(owner,prefix.Replace("-","")+suffix[..8],
                ClassicEvolution.Gameplay.PlayableClass.WaterTaoist))!.Id;
            await using var db=new NpgsqlConnection(connection);
            await db.OpenAsync();
            await using var seed=new NpgsqlCommand("UPDATE characters SET level=110 WHERE realm_id='gmtest' AND character_id=$1",db);
            seed.Parameters.AddWithValue(id);
            Assert.Equal(1,await seed.ExecuteNonQueryAsync());
            if(learn)
            {
                await using var skills=new NpgsqlCommand("INSERT INTO gmtest_reborn_skill_state(realm_id,character_id,skill_name) VALUES('gmtest',$1,'Cure'),('gmtest',$1,'Stigma')",db);
                skills.Parameters.AddWithValue(id);
                Assert.Equal(2,await skills.ExecuteNonQueryAsync());
            }
            Assert.False(await characters.CanUseGmtestRetainedSkillAsync(owner,id,ClassicEvolution.Gameplay.GmtestWaterSkill.Stigma));
            Assert.NotNull(await characters.TryApplyGmtestRebirthAsync(owner,id,0,
                ClassicEvolution.Gameplay.PlayableClass.Ninja,testSkillRetention:true));
            return (login,owner,id);
        }
        var a=await Create("st-a-",true);
        var b=await Create("st-b-",false);
        Assert.True(await characters.CanUseGmtestRetainedSkillAsync(a.Owner,a.Id,ClassicEvolution.Gameplay.GmtestWaterSkill.Stigma));
        Assert.False(await characters.CanUseGmtestRetainedSkillAsync(b.Owner,a.Id,ClassicEvolution.Gameplay.GmtestWaterSkill.Stigma));
        Assert.False(await characters.CanUseGmtestRetainedSkillAsync(b.Owner,b.Id,ClassicEvolution.Gameplay.GmtestWaterSkill.Stigma));
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct=deadline.Token;
        using var bytes=new MemoryStream(BuildSpawnFloorFixture(null));
        var floor=DMapFloor.Read(bytes);
        var clock=new RespawnTestClock();
        var interval=TimeSpan.FromSeconds(2);
        var cooldown=TimeSpan.FromSeconds(4);
        var entry=TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor,4,4);
        Assert.Throws<ArgumentException>(()=>new WorldSessionRegistry(entry,floor,true,true,testStigmaDuration:TimeSpan.FromSeconds(5)));
        var world=new WorldSessionRegistry(entry,floor,true,true,clock:clock,
            testRespawnDelay:interval,testAttackInterval:interval,testSkillCooldown:cooldown,testRetainedCureHp:1,testStigmaDuration:TimeSpan.FromSeconds(5));
        var handoff=new HandoffTicketStore();
        var auth=new AuthenticationService(accounts,hasher,new RecordingAuditSink(),handoff,hasher.Hash("dummy-cure"));
        int port=FindAvailablePort();
        await using var host=await BrowserLoginHost.StartAsync(port,auth,handoff,characters,worldRegistry:world);
        async Task<JsonElement> Command(ClientWebSocket socket,object value,string status)
        {
            await SendJsonAsync(socket,value,ct);
            using var reply=await ReceiveJsonAsync(socket,ct);
            Assert.Equal(status,reply.RootElement.GetProperty("status").GetString());
            return reply.RootElement.Clone();
        }
        async Task<ClientWebSocket> Login(string login,Guid id)
        {
            using var http=new HttpClient{BaseAddress=new Uri($"http://127.0.0.1:{port}")};
            using var reply=await http.PostAsJsonAsync("/api/login",new {login,password},ct);
            Assert.Equal(HttpStatusCode.OK,reply.StatusCode);
            using var token=JsonDocument.Parse(await reply.Content.ReadAsStringAsync(ct));
            var socket=await ConnectSocketAsync(port,ct);
            try
            {
                await SendTokenAsync(socket,token.RootElement.GetProperty("handoffToken").GetString()!,ct);
                using var ready=await ReceiveJsonAsync(socket,ct);
                Assert.Equal("Connected",ready.RootElement.GetProperty("status").GetString());
                await Command(socket,new {action="selectCharacter",characterId=id},"CharacterSelected");
                return socket;
            }
            catch {socket.Dispose();throw;}
        }
        static int Hp(JsonElement reply)=>reply.GetProperty("viewport").GetProperty("playerVitals").GetProperty("health").GetInt32();
        static bool Active(JsonElement reply)=>reply.GetProperty("viewport").GetProperty("playerVitals").GetProperty("testStigmaActive").GetBoolean();
        var stigma=new {action="useTestRetainedStigma",characterId=a.Id,targetId=b.Id,damage=999,duration=999,authorized=true};
        using var good=await Login(a.Login,a.Id);
        using var bad=await Login(b.Login,b.Id);
        using var duplicate=await Login(a.Login,a.Id);
        await Command(good,stigma,"RetainedStigmaDenied");
        Assert.True((await Command(good,new {action="enterWorld"},"WorldEntered")).GetProperty("retainedStigmaEnabled").GetBoolean());
        Assert.False((await Command(bad,new {action="enterWorld"},"WorldEntered")).GetProperty("retainedStigmaEnabled").GetBoolean());
        await Command(bad,stigma,"RetainedStigmaDenied");
        await Command(duplicate,new {action="enterWorld"},"Error");
        await Command(duplicate,stigma,"RetainedStigmaDenied");
        await Command(bad,new {action="move",direction="south"},"WorldMoved");
        var normal=await Command(bad,new {action="attackMonster",entityId=2,damage=999},"MonsterHit");
        Assert.Equal(1,normal.GetProperty("damage").GetInt32());
        Assert.Equal(2,normal.GetProperty("health").GetInt32());
        await Command(bad,new {action="leaveWorld"},"WorldLeft");
        Assert.True(Active(await Command(good,stigma,"RetainedStigmaApplied")));
        await Command(good,stigma,"RetainedStigmaDenied");
        await Command(good,new {action="attackMonster",entityId=2},"MonsterAttackDenied");
        await Command(good,new {action="move",direction="south"},"WorldMoved");
        var boosted=await Command(good,new {action="attackMonster",entityId=2,damage=999},"MonsterHit");
        Assert.Equal(2,boosted.GetProperty("damage").GetInt32());
        Assert.True(boosted.GetProperty("defeated").GetBoolean());
        await Command(good,new {action="attackMonster",entityId=2},"MonsterAttackDenied");
        await Command(good,new {action="leaveWorld"},"WorldLeft");
        await good.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        using var reconnect=await Login(a.Login,a.Id);
        Assert.True(Active(await Command(reconnect,new {action="enterWorld"},"WorldEntered")));
        await Command(reconnect,stigma,"RetainedStigmaDenied");
        clock.Advance(TimeSpan.FromSeconds(5));
        Assert.False(Active(await Command(reconnect,new {action="worldView"},"WorldView")));
        await Command(reconnect,new {action="move",direction="south"},"WorldMoved");
        var expired=await Command(reconnect,new {action="attackMonster",entityId=3,damage=999},"MonsterHit");
        Assert.Equal(1,expired.GetProperty("damage").GetInt32());
        Assert.Equal(2,expired.GetProperty("health").GetInt32());
        clock.Advance(interval); world.TickTestMonsterAi();
        Assert.Equal(2,Hp(await Command(reconnect,new {action="worldView"},"WorldView")));
        Assert.True(Active(await Command(reconnect,stigma,"RetainedStigmaApplied")));
        await Command(reconnect,new {action="useTestRetainedCure"},"RetainedCureDenied");
        clock.Advance(interval); world.TickTestMonsterAi();
        clock.Advance(interval); world.TickTestMonsterAi();
        var dead=await Command(reconnect,new {action="worldView"},"WorldView");
        Assert.Equal(0,Hp(dead)); Assert.False(Active(dead));
        await Command(reconnect,stigma,"RetainedStigmaDenied");
        await reconnect.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        await bad.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        await duplicate.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);

        if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN")))
        {
            var eligibleUi=await Create("st-c-",true);
            var unlearnedUi=await Create("st-d-",false);
            var uiClock=new RespawnTestClock();
            var uiWorld=new WorldSessionRegistry(entry,floor,true,true,clock:uiClock,
                testAttackInterval:interval,testSkillCooldown:cooldown,testStigmaDuration:TimeSpan.FromSeconds(5));
            int uiPort=FindAvailablePort();
            await using var uiHost=await BrowserLoginHost.StartAsync(uiPort,auth,handoff,characters,worldRegistry:uiWorld);
            string workspace=Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")
                ?? throw new InvalidOperationException("Browser probe workspace required.");
            var start=new ProcessStartInfo("node")
            {
                UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true
            };
            start.ArgumentList.Add(Path.Combine(workspace,"tests","ClassicEvolution.Accounts.Tests","npc-browser-probe.cjs"));
            start.Environment["CQ_STIGMA_URL"]=$"http://127.0.0.1:{uiPort}/login";
            start.Environment["CQ_STIGMA_LOGIN"]=eligibleUi.Login;
            start.Environment["CQ_STIGMA_UNLEARNED_LOGIN"]=unlearnedUi.Login;
            start.Environment["CQ_STIGMA_PASSWORD"]=password;
            using var browser=Process.Start(start) ?? throw new InvalidOperationException("Browser probe did not start.");
            var stdout=browser.StandardOutput.ReadToEndAsync();
            var stderr=browser.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(75));
            try { await browser.WaitForExitAsync(timeout.Token); }
            finally { if(!browser.HasExited) browser.Kill(entireProcessTree:true); }
            string output=await stdout, errors=await stderr;
            Assert.True(browser.ExitCode==0,"Chrome retained Stigma probe failed: "+errors);
            Assert.Contains("RETAINED_STIGMA_CHROME_PASS",output);
        }
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task RetainedMagicShieldUsesDurableAuthorizationAndExpiresOrAbsorbsOneHit()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12], password=Guid.NewGuid().ToString("N");
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        async Task<(string Login,string Owner,Guid Id)> Create(string prefix,bool learn)
        {
            string login=prefix+suffix;
            string owner=await accounts.CreateAsync(login,hasher.Hash(password));
            Guid id=(await characters.CreateAsync(owner,prefix.Replace("-","")+suffix[..8],
                ClassicEvolution.Gameplay.PlayableClass.WaterTaoist))!.Id;
            await using var db=new NpgsqlConnection(connection);
            await db.OpenAsync();
            await using var seed=new NpgsqlCommand("UPDATE characters SET level=110 WHERE realm_id='gmtest' AND character_id=$1",db);
            seed.Parameters.AddWithValue(id);
            Assert.Equal(1,await seed.ExecuteNonQueryAsync());
            if(learn)
            {
                await using var skills=new NpgsqlCommand("INSERT INTO gmtest_reborn_skill_state(realm_id,character_id,skill_name) VALUES('gmtest',$1,'Cure'),('gmtest',$1,'MagicShield')",db);
                skills.Parameters.AddWithValue(id);
                Assert.Equal(2,await skills.ExecuteNonQueryAsync());
            }
            Assert.False(await characters.CanUseGmtestRetainedSkillAsync(owner,id,ClassicEvolution.Gameplay.GmtestWaterSkill.MagicShield));
            Assert.NotNull(await characters.TryApplyGmtestRebirthAsync(owner,id,0,
                ClassicEvolution.Gameplay.PlayableClass.Ninja,testSkillRetention:true));
            return (login,owner,id);
        }
        var a=await Create("rc-a-",true);
        var b=await Create("rc-b-",false);
        Assert.True(await characters.CanUseGmtestRetainedSkillAsync(a.Owner,a.Id,ClassicEvolution.Gameplay.GmtestWaterSkill.MagicShield));
        Assert.False(await characters.CanUseGmtestRetainedSkillAsync(b.Owner,a.Id,ClassicEvolution.Gameplay.GmtestWaterSkill.MagicShield));
        Assert.False(await characters.CanUseGmtestRetainedSkillAsync(b.Owner,b.Id,ClassicEvolution.Gameplay.GmtestWaterSkill.MagicShield));
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct=deadline.Token;
        using var bytes=new MemoryStream(BuildSpawnFloorFixture(null));
        var floor=DMapFloor.Read(bytes);
        var clock=new RespawnTestClock();
        var interval=TimeSpan.FromSeconds(2);
        var cooldown=TimeSpan.FromSeconds(4);
        var entry=TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor,4,4);
        Assert.Throws<ArgumentException>(()=>new WorldSessionRegistry(entry,floor,true,true,testMagicShieldDuration:TimeSpan.FromSeconds(5)));
        var world=new WorldSessionRegistry(entry,floor,true,true,clock:clock,
            testAttackInterval:interval,testSkillCooldown:cooldown,testRetainedCureHp:1,testMagicShieldDuration:TimeSpan.FromSeconds(5));
        var handoff=new HandoffTicketStore();
        var auth=new AuthenticationService(accounts,hasher,new RecordingAuditSink(),handoff,hasher.Hash("dummy-cure"));
        int port=FindAvailablePort();
        await using var host=await BrowserLoginHost.StartAsync(port,auth,handoff,characters,worldRegistry:world);
        async Task<JsonElement> Command(ClientWebSocket socket,object value,string status)
        {
            await SendJsonAsync(socket,value,ct);
            using var reply=await ReceiveJsonAsync(socket,ct);
            Assert.Equal(status,reply.RootElement.GetProperty("status").GetString());
            return reply.RootElement.Clone();
        }
        async Task<ClientWebSocket> Login(string login,Guid id)
        {
            using var http=new HttpClient{BaseAddress=new Uri($"http://127.0.0.1:{port}")};
            using var reply=await http.PostAsJsonAsync("/api/login",new {login,password},ct);
            Assert.Equal(HttpStatusCode.OK,reply.StatusCode);
            using var token=JsonDocument.Parse(await reply.Content.ReadAsStringAsync(ct));
            var socket=await ConnectSocketAsync(port,ct);
            try
            {
                await SendTokenAsync(socket,token.RootElement.GetProperty("handoffToken").GetString()!,ct);
                using var ready=await ReceiveJsonAsync(socket,ct);
                Assert.Equal("Connected",ready.RootElement.GetProperty("status").GetString());
                await Command(socket,new {action="selectCharacter",characterId=id},"CharacterSelected");
                return socket;
            }
            catch {socket.Dispose();throw;}
        }
        static int Hp(JsonElement reply)=>reply.GetProperty("viewport").GetProperty("playerVitals").GetProperty("health").GetInt32();
        static bool Active(JsonElement reply)=>reply.GetProperty("viewport").GetProperty("playerVitals").GetProperty("testMagicShieldActive").GetBoolean();
        var shield=new {action="useTestRetainedMagicShield",characterId=a.Id,targetId=b.Id,duration=999,authorized=true};
        using var good=await Login(a.Login,a.Id);
        using var bad=await Login(b.Login,b.Id);
        using var duplicate=await Login(a.Login,a.Id);
        await Command(good,shield,"RetainedMagicShieldDenied");
        Assert.True((await Command(good,new {action="enterWorld"},"WorldEntered")).GetProperty("retainedMagicShieldEnabled").GetBoolean());
        Assert.False((await Command(bad,new {action="enterWorld"},"WorldEntered")).GetProperty("retainedMagicShieldEnabled").GetBoolean());
        await Command(bad,shield,"RetainedMagicShieldDenied");
        await Command(duplicate,new {action="enterWorld"},"Error");
        await Command(duplicate,shield,"RetainedMagicShieldDenied");
        Assert.True(Active(await Command(good,shield,"RetainedMagicShieldApplied")));
        await Command(good,shield,"RetainedMagicShieldDenied");
        await Command(good,new {action="move",direction="south"},"WorldMoved");
        clock.Advance(interval);
        Assert.Equal(0,world.TickTestMonsterAi()!.Damage);
        var absorbed=await Command(good,new {action="worldView"},"WorldView");
        Assert.Equal(3,Hp(absorbed)); Assert.False(Active(absorbed));
        await Command(good,shield,"RetainedMagicShieldDenied");
        clock.Advance(interval);
        Assert.Equal(1,world.TickTestMonsterAi()!.Damage);
        Assert.Equal(2,Hp(await Command(good,new {action="worldView"},"WorldView")));
        Assert.True(Active(await Command(good,shield,"RetainedMagicShieldApplied")));
        await Command(good,new {action="useTestRetainedCure"},"RetainedCureDenied");
        await Command(good,new {action="leaveWorld"},"WorldLeft");
        await good.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        using var reconnect=await Login(a.Login,a.Id);
        Assert.True(Active(await Command(reconnect,new {action="enterWorld"},"WorldEntered")));
        await Command(reconnect,shield,"RetainedMagicShieldDenied");
        clock.Advance(TimeSpan.FromSeconds(5));
        var expired=await Command(reconnect,new {action="worldView"},"WorldView");
        Assert.False(Active(expired)); Assert.Equal(2,Hp(expired));
        await Command(reconnect,new {action="move",direction="south"},"WorldMoved");
        Assert.Equal(1,world.TickTestMonsterAi()!.Damage);
        Assert.Equal(1,Hp(await Command(reconnect,new {action="worldView"},"WorldView")));
        clock.Advance(interval);
        Assert.True(world.TickTestMonsterAi()!.Defeated);
        await Command(reconnect,shield,"RetainedMagicShieldDenied");
        await reconnect.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        await bad.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        await duplicate.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);

        if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN")))
        {
            var eligibleUi=await Create("rs-c-",true);
            var unlearnedUi=await Create("rs-d-",false);
            string workspace=Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")
                ?? throw new InvalidOperationException("Browser probe workspace required.");
            var start=new ProcessStartInfo("node")
            {
                UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true
            };
            start.ArgumentList.Add(Path.Combine(workspace,"tests","ClassicEvolution.Accounts.Tests","npc-browser-probe.cjs"));
            start.Environment["CQ_SHIELD_URL"]=$"http://127.0.0.1:{port}/login";
            start.Environment["CQ_SHIELD_LOGIN"]=eligibleUi.Login;
            start.Environment["CQ_SHIELD_UNLEARNED_LOGIN"]=unlearnedUi.Login;
            start.Environment["CQ_SHIELD_PASSWORD"]=password;
            using var browser=Process.Start(start) ?? throw new InvalidOperationException("Chrome probe did not start.");
            var stdout=browser.StandardOutput.ReadToEndAsync();
            var stderr=browser.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(75));
            try
            {
                // Wait for the actual UI movement before advancing time. Otherwise
                // startup time could expire the shield before the controlled hit.
                bool uiAbsorbed=false;
                while(!browser.HasExited && !uiAbsorbed)
                {
                    // A real hit is possible only for the newly entered adjacent character.
                    // Advance in small increments, below the five-second shield duration.
                    clock.Advance(TimeSpan.FromMilliseconds(100));
                    var hit=world.TickTestMonsterAi();
                    if(hit is not null)
                    {
                        Assert.Equal(0,hit.Damage);
                        uiAbsorbed=true;
                    }
                    if(!uiAbsorbed) await Task.Delay(100,timeout.Token);
                }
                await browser.WaitForExitAsync(timeout.Token);
                Assert.True(uiAbsorbed,"Chrome character never absorbed a hit.");
            }
            finally { if(!browser.HasExited) browser.Kill(entireProcessTree:true); }
            string output=await stdout, errors=await stderr;
            Assert.True(browser.ExitCode==0,"Chrome retained Shield probe failed: "+errors);
            Assert.Contains("RETAINED_SHIELD_CHROME_PASS",output);
        }
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task RetainedCureRequiresDurableSkillAndCurrentLeaseAndRespectsVitalsAndCooldown()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12], password=Guid.NewGuid().ToString("N");
        var hasher=new Pbkdf2PasswordHasher();
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        async Task<(string Login,string Owner,Guid Id)> Create(string prefix,bool learn)
        {
            string login=prefix+suffix;
            string owner=await accounts.CreateAsync(login,hasher.Hash(password));
            Guid id=(await characters.CreateAsync(owner,prefix.Replace("-","")+suffix[..8],
                ClassicEvolution.Gameplay.PlayableClass.WaterTaoist))!.Id;
            await using var db=new NpgsqlConnection(connection);
            await db.OpenAsync();
            await using var seed=new NpgsqlCommand("UPDATE characters SET level=110 WHERE realm_id='gmtest' AND character_id=$1",db);
            seed.Parameters.AddWithValue(id);
            Assert.Equal(1,await seed.ExecuteNonQueryAsync());
            if(learn)
            {
                await using var skills=new NpgsqlCommand("INSERT INTO gmtest_reborn_skill_state(realm_id,character_id,skill_name) VALUES('gmtest',$1,'Cure')",db);
                skills.Parameters.AddWithValue(id);
                Assert.Equal(1,await skills.ExecuteNonQueryAsync());
            }
            Assert.False(await characters.CanUseGmtestRetainedCureAsync(owner,id));
            Assert.NotNull(await characters.TryApplyGmtestRebirthAsync(owner,id,0,
                ClassicEvolution.Gameplay.PlayableClass.Ninja,testSkillRetention:true));
            return (login,owner,id);
        }
        var a=await Create("rc-a-",true);
        var b=await Create("rc-b-",false);
        Assert.True(await characters.CanUseGmtestRetainedCureAsync(a.Owner,a.Id));
        Assert.False(await characters.CanUseGmtestRetainedCureAsync(b.Owner,a.Id));
        Assert.False(await characters.CanUseGmtestRetainedCureAsync(b.Owner,b.Id));
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct=deadline.Token;
        using var bytes=new MemoryStream(BuildSpawnFloorFixture(null));
        var floor=DMapFloor.Read(bytes);
        var clock=new RespawnTestClock();
        var interval=TimeSpan.FromSeconds(2);
        var cooldown=TimeSpan.FromSeconds(4);
        var entry=TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor,4,4);
        Assert.Throws<ArgumentException>(()=>new WorldSessionRegistry(entry,floor,true,true,testRetainedCureHp:1));
        var world=new WorldSessionRegistry(entry,floor,true,true,clock:clock,
            testAttackInterval:interval,testSkillCooldown:cooldown,testRetainedCureHp:1);
        var handoff=new HandoffTicketStore();
        var auth=new AuthenticationService(accounts,hasher,new RecordingAuditSink(),handoff,hasher.Hash("dummy-cure"));
        int port=FindAvailablePort();
        await using var host=await BrowserLoginHost.StartAsync(port,auth,handoff,characters,worldRegistry:world);
        async Task<JsonElement> Command(ClientWebSocket socket,object value,string status)
        {
            await SendJsonAsync(socket,value,ct);
            using var reply=await ReceiveJsonAsync(socket,ct);
            Assert.Equal(status,reply.RootElement.GetProperty("status").GetString());
            return reply.RootElement.Clone();
        }
        async Task<ClientWebSocket> Login(string login,Guid id)
        {
            using var http=new HttpClient{BaseAddress=new Uri($"http://127.0.0.1:{port}")};
            using var reply=await http.PostAsJsonAsync("/api/login",new {login,password},ct);
            Assert.Equal(HttpStatusCode.OK,reply.StatusCode);
            using var token=JsonDocument.Parse(await reply.Content.ReadAsStringAsync(ct));
            var socket=await ConnectSocketAsync(port,ct);
            try
            {
                await SendTokenAsync(socket,token.RootElement.GetProperty("handoffToken").GetString()!,ct);
                using var ready=await ReceiveJsonAsync(socket,ct);
                Assert.Equal("Connected",ready.RootElement.GetProperty("status").GetString());
                await Command(socket,new {action="selectCharacter",characterId=id},"CharacterSelected");
                return socket;
            }
            catch {socket.Dispose();throw;}
        }
        static int Hp(JsonElement reply)=>reply.GetProperty("viewport").GetProperty("playerVitals").GetProperty("health").GetInt32();
        var cure=new {action="useTestRetainedCure",characterId=a.Id,targetId=b.Id,amount=999,authorized=true};
        using var good=await Login(a.Login,a.Id);
        using var bad=await Login(b.Login,b.Id);
        using var duplicate=await Login(a.Login,a.Id);
        await Command(good,cure,"RetainedCureDenied");
        var entryReply=await Command(good,new {action="enterWorld"},"WorldEntered");
        Assert.Equal(3,Hp(entryReply));
        Assert.True(entryReply.GetProperty("retainedCureEnabled").GetBoolean());
        await Command(good,cure,"RetainedCureDenied"); // full health
        await Command(duplicate,new {action="enterWorld"},"Error");
        await Command(duplicate,cure,"RetainedCureDenied");
        Assert.False((await Command(bad,new {action="enterWorld"},"WorldEntered")).GetProperty("retainedCureEnabled").GetBoolean());
        await Command(bad,new {action="move",direction="south"},"WorldMoved");
        clock.Advance(interval);
        world.TickTestMonsterAi();
        Assert.Equal(2,Hp(await Command(bad,new {action="worldView"},"WorldView")));
        await Command(bad,cure,"RetainedCureDenied"); // forged owner/target/amount
        Assert.Equal(2,Hp(await Command(bad,new {action="worldView"},"WorldView")));
        await Command(bad,new {action="leaveWorld"},"WorldLeft");
        await Command(good,new {action="move",direction="south"},"WorldMoved");
        clock.Advance(interval); world.TickTestMonsterAi();
        Assert.Equal(2,Hp(await Command(good,new {action="worldView"},"WorldView")));
        Assert.Equal(3,Hp(await Command(good,cure,"RetainedCureApplied")));
        clock.Advance(interval); world.TickTestMonsterAi();
        Assert.Equal(2,Hp(await Command(good,new {action="worldView"},"WorldView")));
        await Command(good,cure,"RetainedCureDenied");
        await Command(good,new {action="leaveWorld"},"WorldLeft");
        await Command(good,cure,"RetainedCureDenied");
        await good.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        using var reconnect=await Login(a.Login,a.Id);
        Assert.Equal(2,Hp(await Command(reconnect,new {action="enterWorld"},"WorldEntered")));
        await Command(reconnect,cure,"RetainedCureDenied"); // reconnect does not reset cooldown
        await Command(reconnect,new {action="move",direction="south"},"WorldMoved");
        clock.Advance(interval); world.TickTestMonsterAi();
        Assert.Equal(1,Hp(await Command(reconnect,new {action="worldView"},"WorldView")));
        Assert.Equal(2,Hp(await Command(reconnect,cure,"RetainedCureApplied")));
        clock.Advance(interval); world.TickTestMonsterAi();
        clock.Advance(interval); world.TickTestMonsterAi();
        Assert.Equal(0,Hp(await Command(reconnect,new {action="worldView"},"WorldView")));
        await Command(reconnect,cure,"RetainedCureDenied"); // no resurrection
        await reconnect.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        await bad.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        await duplicate.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);

        if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN")))
        {
            var eligibleUi=await Create("rc-c-",true);
            var unlearnedUi=await Create("rc-d-",false);
            string workspace=Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")
                ?? throw new InvalidOperationException("Browser probe workspace required.");
            var start=new ProcessStartInfo("node")
            {
                UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true
            };
            start.ArgumentList.Add(Path.Combine(workspace,"tests","ClassicEvolution.Accounts.Tests","npc-browser-probe.cjs"));
            start.Environment["CQ_CURE_URL"]=$"http://127.0.0.1:{port}/login";
            start.Environment["CQ_CURE_LOGIN"]=eligibleUi.Login;
            start.Environment["CQ_CURE_UNLEARNED_LOGIN"]=unlearnedUi.Login;
            start.Environment["CQ_CURE_PASSWORD"]=password;
            using var browser=Process.Start(start) ?? throw new InvalidOperationException("Chrome probe did not start.");
            var stdout=browser.StandardOutput.ReadToEndAsync();
            var stderr=browser.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(75));
            try
            {
                // Only one deterministic AI hit: stop advancing once the player approaches.
                bool injured=false;
                while(!browser.HasExited && !injured)
                {
                    clock.Advance(interval);
                    injured=world.TickTestMonsterAi() is not null;
                    if(!injured) await Task.Delay(100,timeout.Token);
                }
                await browser.WaitForExitAsync(timeout.Token);
                Assert.True(injured,"Chrome character never reached the monster.");
            }
            finally { if(!browser.HasExited) browser.Kill(entireProcessTree:true); }
            string output=await stdout, errors=await stderr;
            Assert.True(browser.ExitCode==0,"Chrome retained Cure probe failed: "+errors);
            Assert.Contains("RETAINED_CURE_CHROME_PASS",output);
        }
    }

    [Fact]
    public void TestReviveRequiresCurrentDeathDeadlineAndLeaseAndRestoresSafeEntryOnce()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
        var floor = DMapFloor.Read(bytes);
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4);
        var clock = new RespawnTestClock();
        var interval = TimeSpan.FromSeconds(1);
        var delay = TimeSpan.FromSeconds(2);
        Assert.Throws<ArgumentException>(() => new WorldSessionRegistry(entry, floor, true, true,
            clock: clock, testReviveDelay: delay));
        var world = new WorldSessionRegistry(entry, floor, true, true,
            clock: clock, testAttackInterval: interval, testReviveDelay: delay);
        Guid id = Guid.NewGuid();
        Assert.True(world.TryEnter(id, Guid.NewGuid(), out var a));
        Assert.False(world.TryTestRevive(a, Guid.NewGuid(), out _));
        Assert.True(world.TryMove(a, "south", out _));
        for (int i = 0; i < 3; i++) { clock.Advance(interval); Assert.NotNull(world.TickTestMonsterAi()); }
        var death = world.GetViewport(a)!.PlayerVitals!;
        Assert.Equal(0, death.Health);
        Assert.NotNull(death.DeathId);
        Assert.False(death.ReviveReady);
        Assert.False(world.TryTestRevive(a, death.DeathId!.Value, out _));
        Assert.True(world.Leave(a));
        Assert.True(world.TryEnter(id, Guid.NewGuid(), out var b));
        clock.Advance(delay);
        Assert.True(world.GetViewport(b)!.PlayerVitals!.ReviveReady);
        Assert.False(world.TryTestRevive(a, death.DeathId.Value, out _));
        Assert.False(world.TryTestRevive(b, Guid.NewGuid(), out _));
        var results = new System.Collections.Concurrent.ConcurrentBag<WorldEntry>();
        Parallel.For(0, 12, _ => { if (world.TryTestRevive(b, death.DeathId.Value, out var revived))
            results.Add(revived!); });
        var next = Assert.Single(results);
        Assert.NotEqual(b!.LeaseId, next.LeaseId);
        Assert.Equal((entry.X, entry.Y), (next.X, next.Y));
        Assert.Equal(new GmtestPlayerVitals(3, 3, false), world.GetViewport(next)!.PlayerVitals);
        Assert.False(world.TryMove(b, "south", out _));
        Assert.False(world.Leave(b));
        Assert.False(world.TryTestRevive(next, death.DeathId.Value, out _));
        clock.Advance(interval);
        Assert.Null(world.TickTestMonsterAi());
        Assert.True(world.TryMove(next, "south", out _));
        for (int i = 0; i < 3; i++) { clock.Advance(interval); Assert.NotNull(world.TickTestMonsterAi()); }
        var second = world.GetViewport(next)!.PlayerVitals!;
        Assert.NotEqual(death.DeathId, second.DeathId);
        clock.Advance(delay);
        Assert.False(world.TryTestRevive(next, death.DeathId.Value, out _));
        Assert.True(world.TryTestRevive(next, second.DeathId!.Value, out _));
    }

    [Fact]
    public void TestMonsterChaseRoutesAroundCollisionRespectsSanctuaryAndReturnsHome()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture((4, 8), size: 13));
        var floor = DMapFloor.Read(bytes);
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4);
        var clock = new RespawnTestClock();
        var interval = TimeSpan.FromSeconds(1);
        Assert.Throws<ArgumentException>(() => new WorldSessionRegistry(entry, floor, true, true,
            clock: clock, testChaseRadius: 5));
        var world = new WorldSessionRegistry(entry, floor, true, true,
            testRespawnDelay: interval, clock: clock, testAttackInterval: interval,
            testReviveDelay: interval, testChaseRadius: 5);
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var a));
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var b));
        WorldEntity Monster() => Assert.Single(world.GetViewport(b)!.Entities, e => e.Kind == WorldEntityKind.Monster);
        var home = Monster();
        Assert.Equal((4, 6), (home.X, home.Y));
        clock.Advance(interval);
        Assert.Null(world.TickTestMonsterAi());
        Assert.Equal(home, Monster());
        foreach (var direction in new[] { "east", "south", "south", "south", "south", "south", "south", "west" })
            Assert.True(world.TryMove(a, direction, out _));
        clock.Advance(interval);
        Assert.Null(world.TickTestMonsterAi());
        var moved = Monster();
        Assert.Equal((5, 6), (moved.X, moved.Y)); // route around blocked (4, 8)
        Assert.Null(world.TickTestMonsterAi());
        Assert.Equal(moved, Monster());
        Assert.True(world.Leave(a));
        clock.Advance(interval);
        Assert.Null(world.TickTestMonsterAi());
        Assert.Equal(home, Monster());
        Assert.Equal(3, world.GetViewport(b)!.PlayerVitals!.Health);
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var c));
        foreach (var direction in new[] { "east", "south", "south", "south", "south", "south", "south", "west" })
            Assert.True(world.TryMove(c, direction, out _));
        for (int i = 0; i < 5; i++)
        {
            clock.Advance(interval);
            Assert.Null(world.TickTestMonsterAi());
            var m = Monster();
            Assert.True(floor.IsTileAccessible(m.X, m.Y));
            Assert.True(Math.Abs(m.X - entry.X) + Math.Abs(m.Y - entry.Y) > 1);
            Assert.True(Math.Abs(m.X - home.X) + Math.Abs(m.Y - home.Y) <= 5);
        }
        var near = Monster();
        Assert.Equal(1, Math.Abs(near.X - 4) + Math.Abs(near.Y - 10));
        for (int i = 0; i < 3; i++) Assert.NotNull(world.TryTestMonsterHit(c, near.Id));
        clock.Advance(interval);
        Assert.Null(world.TickTestMonsterAi());
        Assert.Equal((home.X, home.Y), (Monster().X, Monster().Y));
        Assert.Equal(home.Id + 1, Monster().Id);
        Assert.Equal(3, Monster().Health);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task GmtestExperienceReceiptIsAtomicIdempotentAndDurable()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL is required.");
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        string account = await accounts.CreateAsync("exp-" + Guid.NewGuid().ToString("N"), hasher.Hash("fixture-only"));
        string other = await accounts.CreateAsync("exp-" + Guid.NewGuid().ToString("N"), hasher.Hash("fixture-only"));
        Guid id;
        Guid grant = Guid.NewGuid();
        await using (var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest"))
        {
            var a = (await characters.CreateAsync(account, "E" + Guid.NewGuid().ToString("N")[..12],
                ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
            var b = (await characters.CreateAsync(other, "E" + Guid.NewGuid().ToString("N")[..12],
                ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
            id = a.Id;
            var results = await Task.WhenAll(Enumerable.Range(0, 8)
                .Select(_ => Task.Run(() => characters.TryAwardGmtestExperience(grant, a.Id, 7))));
            Assert.All(results, value => Assert.Equal(7L, value));
            Assert.Null(characters.TryAwardGmtestExperience(grant, b.Id, 7));
            Assert.Null(characters.TryAwardGmtestExperience(grant, a.Id, 8));
            Assert.Equal(0L, (await characters.GetForAccountAsync(other))!.Experience);
            Assert.Equal(14L, characters.TryAwardGmtestExperience(Guid.NewGuid(), a.Id, 7));
        }
        await using var reopened = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        var persisted = (await reopened.SelectAsync(account, id))!;
        Assert.Equal(14L, persisted.Experience);
        Assert.Equal(1, persisted.Level);
        Assert.Equal(14L, reopened.TryAwardGmtestExperience(grant, id, 7));
    }

    [Fact]
    public void GmtestKillExperienceReservesRecipientRetriesAndRotatesGrant()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
        var floor = DMapFloor.Read(bytes);
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4);
        var clock = new RespawnTestClock();
        var receipts = new List<(Guid Grant, Guid Recipient, long Amount)>();
        bool available = false;
        var world = new WorldSessionRegistry(entry, floor, true, true,
            testRespawnDelay: TimeSpan.FromSeconds(1), clock: clock, testKillExperience: 7,
            settleTestExperience: (grant, recipient, amount) =>
            {
                receipts.Add((grant, recipient, amount));
                return available ? (1, 7L) : null;
            });
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var a));
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var b));
        Assert.True(world.TryMove(a, "south", out _));
        Assert.True(world.TryMove(b, "south", out _));
        Assert.Null(world.TryTestMonsterHit(a, 2)!.ExperienceAwarded);
        Assert.Null(world.TryTestMonsterHit(b, 2)!.ExperienceAwarded);
        Assert.Empty(receipts);
        Assert.Null(world.TryTestMonsterHit(a, 2));
        Assert.Single(receipts);
        Assert.Null(world.TryTestMonsterHit(b, 2));
        Assert.Single(receipts);
        available = true;
        var kill = world.TryTestMonsterHit(a, 2)!;
        Assert.True(kill.Defeated);
        Assert.Equal(7L, kill.TotalExperience);
        Assert.Equal(receipts[0], receipts[1]);
        Assert.Null(world.TryTestMonsterHit(a, 2));
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.NotNull(world.TryTestMonsterHit(b, 3));
        Assert.NotNull(world.TryTestMonsterHit(b, 3));
        Assert.True(world.TryTestMonsterHit(b, 3)!.Defeated);
        Assert.NotEqual(receipts[0].Grant, receipts[2].Grant);
        Assert.NotEqual(receipts[0].Recipient, receipts[2].Recipient);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task GmtestLevelThresholdsConsumeExpAtomicallyAndPreserveRemainder()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL is required.");
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        string account = await accounts.CreateAsync("level-" + Guid.NewGuid().ToString("N"), hasher.Hash("fixture-only"));
        Guid id;
        Guid first = Guid.NewGuid();
        long[] thresholds = [120, 180];
        await using (var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest"))
        {
            var a = (await characters.CreateAsync(account, "L" + Guid.NewGuid().ToString("N")[..12],
                ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
            id = a.Id;
            Assert.Equal((1, 119L), characters.TryAwardGmtestProgress(Guid.NewGuid(), id, 119, thresholds));
            var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
                Task.Run(() => characters.TryAwardGmtestProgress(first, id, 1, thresholds))));
            Assert.All(results, value => Assert.Equal((2, 0L), value));
            Assert.Null(characters.TryAwardGmtestProgress(first, id, 2, thresholds));
            Assert.Equal((3, 25L), characters.TryAwardGmtestProgress(Guid.NewGuid(), id, 205, thresholds));
            Assert.Equal((3, 25L), characters.TryAwardGmtestProgress(first, id, 1, thresholds));
            Assert.Equal((3, 125L), characters.TryAwardGmtestProgress(Guid.NewGuid(), id, 100, thresholds));
        }
        await using var reopened = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        var persisted = (await reopened.SelectAsync(account, id))!;
        Assert.Equal(3, persisted.Level);
        Assert.Equal(125L, persisted.Experience);
        var b = (await reopened.CreateAsync(await accounts.CreateAsync("level-" + Guid.NewGuid().ToString("N"),
            hasher.Hash("fixture-only")), "L" + Guid.NewGuid().ToString("N")[..12],
            ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        Assert.Equal((3, 1L), reopened.TryAwardGmtestProgress(Guid.NewGuid(), b.Id, 301, thresholds));
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task GroundDropGrantIsUniqueReservedAndDurable()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        string account = await accounts.CreateAsync("drop-" + Guid.NewGuid().ToString("N"), hasher.Hash("fixture-only"));
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        var a = (await characters.CreateAsync(account, "D" + Guid.NewGuid().ToString("N")[..12],
            ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        var intent = new TestDropIntent(Guid.NewGuid(), a.Id, 1002, 430, 382);
        Guid id;
        await using (var store = await PostgresItemStore.OpenAsync(connection, "gmtest"))
        {
            var results = await Task.WhenAll(Enumerable.Range(0, 8)
                .Select(_ => Task.Run(() => store.TryCreateDrop(intent))));
            id = Assert.IsType<TestGroundItem>(results[0]).ItemId;
            Assert.All(results, item => Assert.Equal(id, item!.ItemId));
            Assert.Null(store.TryCreateDrop(intent with { CharacterId = Guid.NewGuid() }));
            Assert.Null(store.TryCreateDrop(intent with { X = 431 }));
            Assert.Equal(intent, Assert.Single(store.ReadGround(1002, 430, 382, 1)!, i => i.ItemId == id).Intent);
        }
        await using var reopened = await PostgresItemStore.OpenAsync(connection, "gmtest");
        Assert.Equal(id, reopened.TryCreateDrop(intent)!.ItemId);
        Assert.Contains(reopened.ReadGround(1002, 430, 382, 1)!, i => i.ItemId == id);
        Assert.DoesNotContain(reopened.ReadGround(1002, 431, 382, 1)!, i => i.ItemId == id);
    }

    [Fact]
    public void GroundDropIsOnlyCreatedOnLethalHitAndFencesRetryRecipient()
    {
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
        var floor = DMapFloor.Read(bytes);
        var entry = TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4);
        var clock = new RespawnTestClock();
        var calls = new List<TestDropIntent>();
        bool available = false;
        var world = new WorldSessionRegistry(entry, floor, true, true,
            testRespawnDelay: TimeSpan.FromSeconds(1), clock: clock,
            createTestDrop: intent =>
            {
                calls.Add(intent);
                return available ? new TestGroundItem(Guid.NewGuid(), intent) : null;
            });
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var a));
        Assert.True(world.TryEnter(Guid.NewGuid(), Guid.NewGuid(), out var b));
        Assert.True(world.TryMove(a, "south", out _));
        Assert.True(world.TryMove(b, "south", out _));
        Assert.Null(world.TryTestMonsterHit(a, 2)!.Drop);
        Assert.Null(world.TryTestMonsterHit(b, 2)!.Drop);
        Assert.Empty(calls);
        Assert.Null(world.TryTestMonsterHit(a, 2));
        Assert.Null(world.TryTestMonsterHit(b, 2));
        Assert.Single(calls);
        available = true;
        var hit = world.TryTestMonsterHit(a, 2)!;
        Assert.True(hit.Defeated);
        Assert.Equal(calls[0], calls[1]);
        Assert.Equal(a!.CharacterId, hit.Drop!.Intent.CharacterId);
        Assert.Null(world.TryTestMonsterHit(a, 2));
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.NotNull(world.TryTestMonsterHit(b, 3));
        Assert.NotNull(world.TryTestMonsterHit(b, 3));
        Assert.NotNull(world.TryTestMonsterHit(b, 3)!.Drop);
        Assert.NotEqual(calls[0].GrantId, calls[2].GrantId);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task PickupPreservesIdentityAndSerializesSlotsWithDurableReplay()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        string account = await accounts.CreateAsync("pick-" + Guid.NewGuid().ToString("N"), hasher.Hash("fixture-only"));
        string other = await accounts.CreateAsync("pick-" + Guid.NewGuid().ToString("N"), hasher.Hash("fixture-only"));
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        var a = (await characters.CreateAsync(account, "P" + Guid.NewGuid().ToString("N")[..12],
            ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        var b = (await characters.CreateAsync(other, "P" + Guid.NewGuid().ToString("N")[..12],
            ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        Guid winnerId;
        await using (var store = await PostgresItemStore.OpenAsync(connection, "gmtest"))
        {
            var drops = Enumerable.Range(0, 2).Select(_ => store.TryCreateDrop(
                new TestDropIntent(Guid.NewGuid(), a.Id, 1002, 430, 382))!).ToArray();
            Assert.Null(store.TryPickup(b.Id, drops[0].ItemId, 1002, 1, (_, _) => true));
            Assert.Null(store.TryPickup(a.Id, drops[0].ItemId, 1002, 1, (_, _) => false));
            var results = await Task.WhenAll(drops.Select(d => Task.Run(() =>
                store.TryPickup(a.Id, d.ItemId, 1002, 1, (_, _) => true))));
            var winner = Assert.Single(results.OfType<TestInventoryItem>());
            winnerId = winner.ItemId;
            Assert.Equal(0, winner.Slot);
            var replays = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
                store.TryPickup(a.Id, winnerId, 1002, 1, (_, _) => false))));
            Assert.All(replays, result => Assert.Equal(winner, result));
            Assert.Equal(winnerId, Assert.Single(store.ReadInventory(a.Id)!).ItemId);
            Assert.Empty(store.ReadInventory(b.Id)!);
            Assert.DoesNotContain(store.ReadGround(1002, 430, 382, 1)!, d => d.ItemId == winnerId);
            var original = drops.Single(d => d.ItemId == winnerId);
            Assert.Equal(winnerId, store.TryCreateDrop(original.Intent)!.ItemId);
            Assert.Equal(winnerId, Assert.Single(store.ReadInventory(a.Id)!).ItemId);
        }
        await using var reopened = await PostgresItemStore.OpenAsync(connection, "gmtest");
        Assert.Equal(winnerId, Assert.Single(reopened.ReadInventory(a.Id)!).ItemId);
        Assert.DoesNotContain(reopened.ReadGround(1002, 430, 382, 1)!, d => d.ItemId == winnerId);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task CombinedRewardCommitsBothOrRollsBackAndReplaysOnce()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        string account = await accounts.CreateAsync("both-" + Guid.NewGuid().ToString("N"), hasher.Hash("fixture-only"));
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        var a = (await characters.CreateAsync(account, "B" + Guid.NewGuid().ToString("N")[..12],
            ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        await using var store = await PostgresItemStore.OpenAsync(connection, "gmtest");
        var intent = new TestDropIntent(Guid.NewGuid(), a.Id, 1002, 430, 382);
        TestCombinedReward? Settle(TestDropIntent d) => store.TrySettleCombined(d, tx =>
            characters.ApplyGmtestProgress(tx, d.GrantId, d.CharacterId, 130, [120]));
        // The EXP update precedes item creation. Invalid map forces rollback.
        Assert.Null(Settle(intent with { MapId = 0 }));
        Assert.Equal(0L, (await characters.SelectAsync(account, a.Id))!.Experience);
        Assert.Equal(1, (await characters.SelectAsync(account, a.Id))!.Level);
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Settle(intent))));
        var first = Assert.IsType<TestCombinedReward>(results[0]);
        Assert.Equal(2, first.Level);
        Assert.Equal(10L, first.Experience);
        Assert.All(results, x => Assert.Equal(first, x));
        Assert.Equal(10L, (await characters.SelectAsync(account, a.Id))!.Experience);
        Assert.Null(Settle(intent with { X = 431 }));
        var itemOnly = intent with { GrantId = Guid.NewGuid() };
        Assert.NotNull(store.TryCreateDrop(itemOnly));
        Assert.Null(Settle(itemOnly)); // existing item without EXP receipt
        Assert.Equal(10L, (await characters.SelectAsync(account, a.Id))!.Experience);
        var expOnly = intent with { GrantId = Guid.NewGuid() };
        Assert.Equal(11L, characters.TryAwardGmtestExperience(expOnly.GrantId, a.Id, 1));
        Assert.Null(store.TrySettleCombined(expOnly, tx =>
            characters.ApplyGmtestProgress(tx, expOnly.GrantId, a.Id, 1, [])));
        Assert.DoesNotContain(store.ReadGround(1002, 430, 382, 1)!, d => d.Intent.GrantId == expOnly.GrantId);
        Assert.Equal(11L, (await characters.SelectAsync(account, a.Id))!.Experience);
        await using var reopened = await PostgresItemStore.OpenAsync(connection, "gmtest");
        var replay = reopened.TrySettleCombined(intent, tx =>
            characters.ApplyGmtestProgress(tx, intent.GrantId, a.Id, 130, [120]));
        Assert.Equal(first.Drop.ItemId, replay!.Drop.ItemId);
        Assert.Equal(11L, replay.Experience);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task EquipmentMovesAreExclusiveRevisionFencedAndDurable()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        var hasher = new Pbkdf2PasswordHasher();
        string account = await accounts.CreateAsync("equip-" + Guid.NewGuid().ToString("N"), hasher.Hash("fixture-only"));
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        var a = (await characters.CreateAsync(account, "Q" + Guid.NewGuid().ToString("N")[..12],
            ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        Guid equippedId;
        await using (var store = await PostgresItemStore.OpenAsync(connection, "gmtest"))
        {
            var ids = Enumerable.Range(0, 2).Select(_ => store.TryCreateDrop(
                new TestDropIntent(Guid.NewGuid(), a.Id, 1002, 430, 382))!.ItemId).ToArray();
            Assert.Null(store.TryMoveEquipment(a.Id, ids[0], 0, true, 2));
            foreach (Guid id in ids) Assert.NotNull(store.TryPickup(a.Id, id, 1002, 2, (_, _) => true));
            var attempts = await Task.WhenAll(ids.Select(id => Task.Run(() => store.TryMoveEquipment(a.Id, id, 0, true, 2))));
            var winner = Assert.Single(attempts.OfType<TestEquipmentMove>());
            equippedId = winner.ItemId;
            Assert.Equal(1L, winner.Revision);
            Assert.Equal(winner, store.TryMoveEquipment(a.Id, equippedId, 0, true, 2));
            Assert.Null(store.TryPickup(a.Id, equippedId, 1002, 2, (_, _) => true));
            Assert.DoesNotContain(store.ReadGround(1002, 430, 382, 1)!, d => d.ItemId == equippedId);
            Assert.Null(store.TryMoveEquipment(Guid.NewGuid(), equippedId, 1, false, 2));
            Assert.Equal(winner, Assert.Single(store.ReadEquipment(a.Id)!));
            var third = store.TryCreateDrop(new TestDropIntent(Guid.NewGuid(), a.Id, 1002, 430, 382))!;
            Assert.NotNull(store.TryPickup(a.Id, third.ItemId, 1002, 2, (_, _) => true));
            Assert.Null(store.TryMoveEquipment(a.Id, equippedId, 1, false, 2));
            Assert.Equal(winner, Assert.Single(store.ReadEquipment(a.Id)!));
            var removed = store.TryMoveEquipment(a.Id, equippedId, 1, false, 3)!;
            Assert.Equal(2L, removed.Revision);
            Assert.False(removed.Equipped);
            Assert.Null(store.TryMoveEquipment(a.Id, equippedId, 0, true, 3));
            Assert.Equal(removed, store.TryMoveEquipment(a.Id, equippedId, 1, false, 3));
            Assert.Equal(3L, store.TryMoveEquipment(a.Id, equippedId, 2, true, 3)!.Revision);
        }
        await using var reopened = await PostgresItemStore.OpenAsync(connection, "gmtest");
        Assert.Equal(equippedId, Assert.Single(reopened.ReadEquipment(a.Id)!).ItemId);
        Assert.Equal(2, reopened.ReadInventory(a.Id)!.Length);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task EquipmentWebSocketPreservesV5ItemAcrossHostRestarts()
    {
        string baseConnection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        // Each run owns a fresh schema in the test database. Never downgrade or
        // modify the shared fixture's migration history. CI DB is disposable.
        string schema = "equip_wire_" + Guid.NewGuid().ToString("N");
        await using (var root = new NpgsqlConnection(baseConnection))
        {
            await root.OpenAsync();
            await using var create = new NpgsqlCommand("CREATE SCHEMA " + schema, root);
            await create.ExecuteNonQueryAsync();
        }
        string connection = new NpgsqlConnectionStringBuilder(baseConnection) { SearchPath = schema }.ConnectionString;
        string suffix = Guid.NewGuid().ToString("N")[..12];
        string loginA = "equip-a-" + suffix, loginB = "equip-b-" + suffix;
        const string password = "equipment-integration-fixture";
        var hasher = new Pbkdf2PasswordHasher();
        Guid aId, bId, firstId = Guid.NewGuid(), secondId = Guid.Empty;
        // Exact historical migrations from main 1203659fc867, applied only
        // inside this independent schema as an upgrade fixture.
        const string v4 = """
            CREATE TABLE gmtest_ground_items (
                realm_id text NOT NULL CHECK (realm_id = 'gmtest'),
                item_id uuid PRIMARY KEY,
                grant_id uuid NOT NULL,
                character_id uuid NOT NULL,
                map_id integer NOT NULL CHECK (map_id = 1002),
                x integer NOT NULL CHECK (x >= 0),
                y integer NOT NULL CHECK (y >= 0),
                created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
                UNIQUE (realm_id, grant_id),
                FOREIGN KEY (realm_id, character_id)
                    REFERENCES characters(realm_id, character_id) ON DELETE RESTRICT
            );
            """;
        const string v5 = """
            ALTER TABLE gmtest_ground_items ADD COLUMN inventory_slot integer,
                ADD COLUMN picked_at_utc timestamptz,
                ADD CONSTRAINT gmtest_item_location CHECK (
                    (inventory_slot IS NULL AND picked_at_utc IS NULL) OR
                    (inventory_slot IS NOT NULL AND inventory_slot BETWEEN 0 AND 15 AND picked_at_utc IS NOT NULL));
            CREATE UNIQUE INDEX gmtest_inventory_unique_slot ON gmtest_ground_items
                (realm_id, character_id, inventory_slot) WHERE inventory_slot IS NOT NULL;
            """;
        await using (var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest"))
        await using (var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest"))
        {
            string a = await accounts.CreateAsync(loginA, hasher.Hash(password));
            string b = await accounts.CreateAsync(loginB, hasher.Hash(password));
            aId = (await characters.CreateAsync(a, "A" + suffix, ClassicEvolution.Gameplay.PlayableClass.Trojan))!.Id;
            bId = (await characters.CreateAsync(b, "B" + suffix, ClassicEvolution.Gameplay.PlayableClass.Trojan))!.Id;
            await using var db = new NpgsqlConnection(connection);
            await db.OpenAsync();
            await using var tx = await db.BeginTransactionAsync();
            foreach (var (version, sql) in new[] { (4, v4), (5, v5) })
            {
                await using var ddl = new NpgsqlCommand(sql, db, tx);
                await ddl.ExecuteNonQueryAsync();
                await using var record = new NpgsqlCommand("""
                    INSERT INTO classic_evolution_schema_migrations(version,checksum,applied_at_utc)
                    VALUES ($1,$2,CURRENT_TIMESTAMP)
                    """, db, tx);
                record.Parameters.AddWithValue(version);
                record.Parameters.AddWithValue(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sql))));
                await record.ExecuteNonQueryAsync();
            }
            await using var seed = new NpgsqlCommand("""
                INSERT INTO gmtest_ground_items(realm_id,item_id,grant_id,character_id,map_id,x,y,inventory_slot,picked_at_utc)
                VALUES ('gmtest',$1,$2,$3,1002,4,6,0,CURRENT_TIMESTAMP)
                """, db, tx);
            seed.Parameters.AddWithValue(firstId);
            seed.Parameters.AddWithValue(Guid.NewGuid());
            seed.Parameters.AddWithValue(aId);
            await seed.ExecuteNonQueryAsync();
            await tx.CommitAsync();
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct = deadline.Token;
        async Task<JsonElement> Command(ClientWebSocket socket, object cmd, string expected)
        {
            await SendJsonAsync(socket, cmd, ct);
            using var reply = await ReceiveJsonAsync(socket, ct);
            Assert.Equal(expected, reply.RootElement.GetProperty("status").GetString());
            return reply.RootElement.Clone();
        }
        async Task<ClientWebSocket> Enter(int port, string login, Guid id)
        {
            using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            using var result = await http.PostAsJsonAsync("/api/login", new { login, password }, ct);
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            using var credentials = JsonDocument.Parse(await result.Content.ReadAsStringAsync(ct));
            var socket = await ConnectSocketAsync(port, ct);
            try
            {
                await SendTokenAsync(socket, credentials.RootElement.GetProperty("handoffToken").GetString()!, ct);
                using var connected = await ReceiveJsonAsync(socket, ct);
                Assert.Equal("Connected", connected.RootElement.GetProperty("status").GetString());
                await Command(socket, new { action = "selectCharacter", characterId = id }, "CharacterSelected");
                await Command(socket, new { action = "enterWorld" }, "WorldEntered");
                return socket;
            }
            catch { socket.Dispose(); throw; }
        }
        Task<JsonElement> Move(ClientWebSocket s, Guid id, long revision, bool equip, string status) =>
            Command(s, new { action = equip ? "equipItem" : "unequipItem", itemId = id, revision,
                slot = "WeaponR", characterId = aId }, status);
        async Task<JsonElement[]> List(ClientWebSocket socket, string action, string status) =>
            (await Command(socket, new { action, characterId = aId }, status)).GetProperty("items").EnumerateArray().ToArray();
        async Task Phase(int capacity, Func<ClientWebSocket, ClientWebSocket, Task> scenario)
        {
            await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
            await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
            await using var items = await PostgresItemStore.OpenAsync(connection, "gmtest");
            var handoff = new HandoffTicketStore();
            var auth = new AuthenticationService(accounts, hasher, new RecordingAuditSink(), handoff,
                hasher.Hash("dummy-equipment-fixture"));
            using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
            var floor = DMapFloor.Read(bytes);
            var world = new WorldSessionRegistry(TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor, 4, 4), floor,
                enableTestEntities: true, enableTestCombat: true, createTestDrop: items.TryCreateDrop);
            int port = FindAvailablePort();
            await using var host = await BrowserLoginHost.StartAsync(port, auth, handoff, characters,
                worldRegistry: world, items: items, testInventoryCapacity: capacity, testEquipment: true, warehouseCapacity: 2, testTrade: true);
            using var a = await Enter(port, loginA, aId);
            using var b = await Enter(port, loginB, bId);
            await scenario(a, b);
            await a.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);
            await b.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);
        }

        await Phase(1, async (a, b) =>
        {
            var inventory = Assert.Single(await List(a, "listInventory", "Inventory"));
            Assert.Equal(firstId, inventory.GetProperty("id").GetGuid());
            Assert.Equal(0L, inventory.GetProperty("revision").GetInt64());
            Assert.Equal(0, inventory.GetProperty("plus").GetInt32());
            Assert.Equal(0, inventory.GetProperty("minusMagnitude").GetInt32());
            Assert.Equal(0, inventory.GetProperty("compositionProgress").GetInt32());
            Assert.Equal(0, inventory.GetProperty("compositionThreshold").GetInt32());
            await Move(b, firstId, 0, true, "EquipmentDenied");
            var equip = (await Move(a, firstId, 0, true, "ItemEquipped")).GetProperty("item");
            Assert.Equal(firstId, equip.GetProperty("id").GetGuid());
            Assert.Equal("TestAccessory", equip.GetProperty("equipmentSlot").GetString());
            Assert.Equal(1L, equip.GetProperty("revision").GetInt64());
            Assert.Empty(await List(a, "listInventory", "Inventory"));
            Assert.Empty(await List(b, "listEquipment", "Equipment"));
            Assert.Equal(1L, (await Move(a, firstId, 0, true, "ItemEquipped")).GetProperty("item").GetProperty("revision").GetInt64());
            await Command(a, new { action = "pickupItem", itemId = firstId }, "PickupDenied");
            Assert.Empty((await Command(b, new { action = "listGroundDrops" }, "GroundDrops")).GetProperty("drops").EnumerateArray());
            await Command(a, new { action = "move", direction = "south" }, "WorldMoved");
            await Command(a, new { action = "attackMonster", entityId = 2 }, "MonsterHit");
            await Command(a, new { action = "attackMonster", entityId = 2 }, "MonsterHit");
            var killed = await Command(a, new { action = "attackMonster", entityId = 2 }, "MonsterHit");
            secondId = killed.GetProperty("drop").GetProperty("id").GetGuid();
            Assert.NotEqual(firstId, secondId);
            await Move(a, secondId, 0, true, "EquipmentDenied");
            await Command(a, new { action = "pickupItem", itemId = secondId }, "ItemPickedUp");
            await Move(a, secondId, 0, true, "EquipmentDenied");
            await Move(a, firstId, 1, false, "EquipmentDenied");
            Assert.Equal(firstId, Assert.Single(await List(a, "listEquipment", "Equipment")).GetProperty("id").GetGuid());
            Assert.Equal(secondId, Assert.Single(await List(a, "listInventory", "Inventory")).GetProperty("id").GetGuid());
            await Command(a, new { action = "leaveWorld" }, "WorldLeft");
            await Move(a, firstId, 1, false, "EquipmentDenied");
        });
        await Phase(2, async (a, b) =>
        {
            Assert.Equal(firstId, Assert.Single(await List(a, "listEquipment", "Equipment")).GetProperty("id").GetGuid());
            Assert.Equal(secondId, Assert.Single(await List(a, "listInventory", "Inventory")).GetProperty("id").GetGuid());
            var removed = (await Move(a, firstId, 1, false, "ItemUnequipped")).GetProperty("item");
            Assert.Equal(firstId, removed.GetProperty("id").GetGuid());
            Assert.Equal(2L, removed.GetProperty("revision").GetInt64());
            Assert.Equal(1, removed.GetProperty("inventorySlot").GetInt32());
            await Move(a, firstId, 1, false, "ItemUnequipped");
            await Move(a, firstId, 0, true, "EquipmentDenied");
            Assert.Empty(await List(a, "listEquipment", "Equipment"));
            Assert.Empty(await List(b, "listInventory", "Inventory"));
        });
        await Phase(2, async (a, b) =>
        {
            Assert.Empty(await List(a, "listEquipment", "Equipment"));
            var inventory = await List(a, "listInventory", "Inventory");
            Assert.Equal(2, inventory.Length);
            Assert.Equal(2L, inventory.Single(x => x.GetProperty("id").GetGuid() == firstId).GetProperty("revision").GetInt64());
            Assert.Contains(inventory, x => x.GetProperty("id").GetGuid() == secondId);
            Assert.Empty(await List(b, "listEquipment", "Equipment"));
        });
        // Adapt the same authenticated inventory scenario to read back a real
        // Composition transaction, then restart the host. No new client command.
        await using(var items=await PostgresItemStore.OpenAsync(connection,"gmtest"))
        {
            var extra=items.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),aId,1002,4,6))!;
            Assert.NotNull(items.TryPickup(aId,extra.ItemId,1002,3,(_,_)=>true));
            Assert.NotNull(items.TryApplyGmtestComposition(aId,Guid.NewGuid(),new(firstId,2),[new(extra.ItemId,0)],1));
            var partial=Assert.IsType<GmtestCompositionReceipt>(items.TryAccumulateGmtestComposition(
                aId,Guid.NewGuid(),new(firstId,3),[new(secondId,0)],2));
            Assert.Equal((1,1,2,4L),(partial.Plus,partial.Progress,partial.Threshold,partial.Revision));
            // Minus acquisition is not implemented. Seed only the approved
            // legal magnitude in this disposable schema to exercise wire readback.
            await using var db=new NpgsqlConnection(connection);
            await db.OpenAsync();
            await using var setMinus=new NpgsqlCommand(
                "UPDATE gmtest_ground_items SET damage_reduction_magnitude=3 WHERE item_id=$1",db);
            setMinus.Parameters.AddWithValue(firstId);
            Assert.Equal(1,await setMinus.ExecuteNonQueryAsync());
        }
        await Phase(2,async(a,b)=>
        {
            var item=Assert.Single(await List(a,"listInventory","Inventory"));
            Assert.Equal(firstId,item.GetProperty("id").GetGuid());
            Assert.Equal(4L,item.GetProperty("revision").GetInt64());
            Assert.Equal(1,item.GetProperty("plus").GetInt32());
            Assert.Equal(3,item.GetProperty("minusMagnitude").GetInt32());
            Assert.Equal(1,item.GetProperty("compositionProgress").GetInt32());
            Assert.Equal(2,item.GetProperty("compositionThreshold").GetInt32());
            Assert.Empty(await List(b,"listInventory","Inventory"));
            AssertUpgraded((await Move(a,firstId,4,true,"ItemEquipped")).GetProperty("item"),5);
            AssertUpgraded((await Move(a,firstId,4,true,"ItemEquipped")).GetProperty("item"),5);
            Assert.Empty(await List(a,"listInventory","Inventory"));
        });
        void AssertUpgraded(JsonElement item,long revision)
        {
            Assert.Equal(firstId,item.GetProperty("id").GetGuid());
            Assert.Equal(revision,item.GetProperty("revision").GetInt64());
            Assert.Equal(1,item.GetProperty("plus").GetInt32());
            Assert.Equal(3,item.GetProperty("minusMagnitude").GetInt32());
            Assert.Equal(1,item.GetProperty("compositionProgress").GetInt32());
            Assert.Equal(2,item.GetProperty("compositionThreshold").GetInt32());
            Assert.Equal(0,item.GetProperty("templateKey").GetInt32());
            Assert.Equal(TestGroundItem.Name,item.GetProperty("name").GetString());
            Assert.Equal("Equipment",item.GetProperty("itemType").GetString());
        }
        await Phase(2,async(a,b)=>
        {
            AssertUpgraded(Assert.Single(await List(a,"listEquipment","Equipment")),5);
            Assert.Empty(await List(b,"listEquipment","Equipment"));
            AssertUpgraded((await Move(a,firstId,5,false,"ItemUnequipped")).GetProperty("item"),6);
            Assert.Empty(await List(a,"listEquipment","Equipment"));
            await Command(a,new{action="move",direction="east"},"WorldMoved");
            var deposit=new{action="depositWarehouse",itemId=firstId,revision=6};
            AssertUpgraded((await Command(a,deposit,"ItemDeposited")).GetProperty("item"),7);
            AssertUpgraded((await Command(a,deposit,"ItemDeposited")).GetProperty("item"),7);
            Assert.Empty(await List(a,"listInventory","Inventory"));
            Assert.Empty(await List(b,"listWarehouse","Warehouse"));
        });
        await Phase(2,async(a,b)=>
        {
            AssertUpgraded(Assert.Single(await List(a,"listWarehouse","Warehouse")),7);
            Assert.Empty(await List(b,"listWarehouse","Warehouse"));
            await Command(a,new{action="move",direction="east"},"WorldMoved");
            var withdraw=new{action="withdrawWarehouse",itemId=firstId,revision=7};
            AssertUpgraded((await Command(a,withdraw,"ItemWithdrawn")).GetProperty("item"),8);
            AssertUpgraded((await Command(a,withdraw,"ItemWithdrawn")).GetProperty("item"),8);
            Assert.Empty(await List(a,"listWarehouse","Warehouse"));
            AssertUpgraded(Assert.Single(await List(a,"listInventory","Inventory")),8);
            var pending=(await Command(a,new{action="offerTrade",recipientId=bId,itemId=firstId,revision=8},"TradeOffered")).GetProperty("offer");
            Guid staleId=pending.GetProperty("id").GetGuid();
            void AssertPreview(JsonElement offer,long revision)
            {
                Assert.Equal(firstId,offer.GetProperty("itemId").GetGuid());
                Assert.Equal(revision,offer.GetProperty("revision").GetInt64());
                Assert.True(offer.GetProperty("itemAvailable").GetBoolean());
                Assert.Equal(1,offer.GetProperty("plus").GetInt32());
                Assert.Equal(3,offer.GetProperty("minusMagnitude").GetInt32());
                Assert.Equal(1,offer.GetProperty("compositionProgress").GetInt32());
                Assert.Equal(2,offer.GetProperty("compositionThreshold").GetInt32());
            }
            AssertPreview(pending,8);
            var incoming=Assert.Single((await Command(b,new{action="listTradeOffers"},"TradeOffers")).GetProperty("offers").EnumerateArray());
            AssertPreview(incoming,8);
            Assert.Empty(await List(b,"listInventory","Inventory"));
            // Existing equip path changes the offered revision; a stale offer
            // must not reveal a later revision or transfer the item.
            AssertUpgraded((await Move(a,firstId,8,true,"ItemEquipped")).GetProperty("item"),9);
            var stale=Assert.Single((await Command(b,new{action="listTradeOffers"},"TradeOffers")).GetProperty("offers").EnumerateArray());
            Assert.False(stale.GetProperty("itemAvailable").GetBoolean());
            Assert.Equal(JsonValueKind.Null,stale.GetProperty("plus").ValueKind);
            Assert.Equal(JsonValueKind.Null,stale.GetProperty("compositionProgress").ValueKind);
            Assert.Equal(JsonValueKind.Null,stale.GetProperty("templateKey").ValueKind);
            Assert.Equal(JsonValueKind.Null,stale.GetProperty("name").ValueKind);
            Assert.Equal(JsonValueKind.Null,stale.GetProperty("itemType").ValueKind);
            await Command(b,new{action="acceptTrade",senderId=aId,offerId=staleId},"TradeDenied");
            await Command(a,new{action="cancelTrade",offerId=staleId},"TradeCancelled");
            AssertUpgraded((await Move(a,firstId,9,false,"ItemUnequipped")).GetProperty("item"),10);
            pending=(await Command(a,new{action="offerTrade",recipientId=bId,itemId=firstId,revision=10},"TradeOffered")).GetProperty("offer");
            AssertPreview(pending,10);
            Guid offerId=pending.GetProperty("id").GetGuid();
            AssertPreview(Assert.Single((await Command(b,new{action="listTradeOffers"},"TradeOffers")).GetProperty("offers").EnumerateArray()),10);
            await Command(b,new{action="acceptTrade",senderId=aId,offerId},"TradeAccepted");
            await Command(b,new{action="acceptTrade",senderId=aId,offerId},"TradeAccepted");
            Assert.Empty(await List(a,"listInventory","Inventory"));
            AssertUpgraded(Assert.Single(await List(b,"listInventory","Inventory")),11);
        });
        await Phase(2,async(a,b)=>
        {
            Assert.Empty(await List(a,"listInventory","Inventory"));
            Assert.Empty(await List(a,"listEquipment","Equipment"));
            Assert.Empty(await List(a,"listWarehouse","Warehouse"));
            AssertUpgraded(Assert.Single(await List(b,"listInventory","Inventory")),11);
            Assert.Empty((await Command(b,new{action="listTradeOffers"},"TradeOffers")).GetProperty("offers").EnumerateArray());
        });
        // Existing non-default scroll template through the same authenticated
        // location/transfer path. This is an isolated fixture, not new loot.
        Guid scroll;
        await using(var store=await PostgresItemStore.OpenAsync(connection,"gmtest"))
            scroll=store.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),aId,1002,4,4,GmtestItemTemplate.MeteorScroll))!.ItemId;
        void AssertScroll(JsonElement item,string idField="id")
        {
            Assert.Equal(scroll,item.GetProperty(idField).GetGuid());
            Assert.Equal((int)GmtestItemTemplate.MeteorScroll,item.GetProperty("templateKey").GetInt32());
            Assert.Equal("GMTest Meteor Scroll",item.GetProperty("name").GetString());
            Assert.Equal("Scroll",item.GetProperty("itemType").GetString());
        }
        await Phase(2,async(a,b)=>
        {
            var ground=(await Command(a,new{action="listGroundDrops"},"GroundDrops")).GetProperty("drops").EnumerateArray();
            AssertScroll(Assert.Single(ground.Where(x=>x.GetProperty("id").GetGuid()==scroll)));
            AssertScroll((await Command(a,new{action="pickupItem",itemId=scroll},"ItemPickedUp")).GetProperty("item"));
            AssertScroll(Assert.Single(await List(a,"listInventory","Inventory")));
            await Move(a,scroll,0,true,"EquipmentDenied");
            await Command(a,new{action="move",direction="east"},"WorldMoved");
            AssertScroll((await Command(a,new{action="depositWarehouse",itemId=scroll,revision=0},"ItemDeposited")).GetProperty("item"));
            AssertScroll(Assert.Single(await List(a,"listWarehouse","Warehouse")));
        });
        await Phase(2,async(a,b)=>
        {
            AssertScroll(Assert.Single(await List(a,"listWarehouse","Warehouse")));
            await Command(a,new{action="move",direction="east"},"WorldMoved");
            AssertScroll((await Command(a,new{action="withdrawWarehouse",itemId=scroll,revision=1},"ItemWithdrawn")).GetProperty("item"));
            var offered=(await Command(a,new{action="offerTrade",recipientId=bId,itemId=scroll,revision=2},"TradeOffered")).GetProperty("offer");
            AssertScroll(offered,"itemId");
            AssertScroll(Assert.Single((await Command(b,new{action="listTradeOffers"},"TradeOffers")).GetProperty("offers").EnumerateArray()),"itemId");
            await Command(b,new{action="acceptTrade",senderId=aId,offerId=offered.GetProperty("id").GetGuid()},"TradeAccepted");
            Assert.Empty(await List(a,"listInventory","Inventory"));
        });
        await Phase(2,async(a,b)=>
        {
            var received=await List(b,"listInventory","Inventory");
            Assert.Equal(2,received.Length);
            AssertScroll(Assert.Single(received.Where(x=>x.GetProperty("id").GetGuid()==scroll)));
            AssertUpgraded(Assert.Single(received.Where(x=>x.GetProperty("id").GetGuid()==firstId)),11);
            Assert.Empty(await List(a,"listInventory","Inventory"));
        });
        await using var verify = new NpgsqlConnection(connection);
        await verify.OpenAsync();
        await using var migration = new NpgsqlCommand("SELECT count(*) FROM classic_evolution_schema_migrations WHERE version=6", verify);
        Assert.Equal(1L, (long)(await migration.ExecuteScalarAsync())!);
        await using var receipts = new NpgsqlCommand("SELECT count(*) FROM gmtest_equipment_moves", verify);
        Assert.Equal(6L, (long)(await receipts.ExecuteScalarAsync())!);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task SilverSkillWarehouseTradeAndRebornUseAuthenticatedNetworkAndDurableState()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix=Guid.NewGuid().ToString("N")[..12], loginA="slices-a-"+suffix, loginB="slices-b-"+suffix;
        const string password="slices-fixture-only";
        var hasher=new Pbkdf2PasswordHasher();
        Guid aId,bId,itemId=Guid.Empty,offerId=Guid.Empty;
        await using(var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest"))
        await using(var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest"))
        {
            string a=await accounts.CreateAsync(loginA,hasher.Hash(password)), b=await accounts.CreateAsync(loginB,hasher.Hash(password));
            aId=(await characters.CreateAsync(a,"A"+suffix,ClassicEvolution.Gameplay.PlayableClass.Trojan))!.Id;
            bId=(await characters.CreateAsync(b,"B"+suffix,ClassicEvolution.Gameplay.PlayableClass.WaterTaoist))!.Id;
        }
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(60));var ct=deadline.Token;
        async Task<JsonElement> Command(ClientWebSocket socket,object cmd,string status)
        {
            await SendJsonAsync(socket,cmd,ct);using var reply=await ReceiveJsonAsync(socket,ct);
            Assert.Equal(status,reply.RootElement.GetProperty("status").GetString());
            return reply.RootElement.Clone();
        }
        async Task<ClientWebSocket> Enter(int port,string login,Guid id)
        {
            using var http=new HttpClient{BaseAddress=new Uri($"http://127.0.0.1:{port}")};
            using var result=await http.PostAsJsonAsync("/api/login",new{login,password},ct);
            Assert.Equal(HttpStatusCode.OK,result.StatusCode);
            using var credentials=JsonDocument.Parse(await result.Content.ReadAsStringAsync(ct));
            var socket=await ConnectSocketAsync(port,ct);
            try
            {
                await SendTokenAsync(socket,credentials.RootElement.GetProperty("handoffToken").GetString()!,ct);
                using var connected=await ReceiveJsonAsync(socket,ct);
                Assert.Equal("Connected",connected.RootElement.GetProperty("status").GetString());
                await Command(socket,new{action="selectCharacter",characterId=id},"CharacterSelected");
                await Command(socket,new{action="enterWorld"},"WorldEntered");return socket;
            }
            catch{socket.Dispose();throw;}
        }
        async Task Phase(Func<ClientWebSocket,ClientWebSocket,RespawnTestClock,Task> scenario)
        {
            await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
            await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
            await using var items=await PostgresItemStore.OpenAsync(connection,"gmtest");
            await using var silver=await PostgresSilverLedger.OpenAsync(connection,"gmtest");
            var handoff=new HandoffTicketStore();var auth=new AuthenticationService(accounts,hasher,new RecordingAuditSink(),handoff,hasher.Hash("dummy-slices"));
            using var bytes=new MemoryStream(BuildSpawnFloorFixture(null));var floor=DMapFloor.Read(bytes);var clock=new RespawnTestClock();
            var world=new WorldSessionRegistry(TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor,4,4),floor,
                enableTestEntities:true,enableTestCombat:true,clock:clock,testSkillCooldown:TimeSpan.FromSeconds(2),
                testKillExperience:7,settleCombined:(intent,amount)=>items.TrySettleCombined(intent,tx=>
                    characters.ApplyGmtestProgress(tx,intent.GrantId,intent.CharacterId,amount,[]),
                    tx=>silver.ApplyCredit(tx,intent.GrantId,intent.CharacterId,11)));
            int port=FindAvailablePort();
            await using var host=await BrowserLoginHost.StartAsync(port,auth,handoff,characters,worldRegistry:world,
                items:items,testInventoryCapacity:1,testEquipment:true,silverLedger:silver,warehouseCapacity:1,testTrade:true,
                testReborn:true,testNpcReborn:true,rebornEquipmentStore:items,rebornEquipmentCapacity:1);
            using var a=await Enter(port,loginA,aId);using var b=await Enter(port,loginB,bId);
            await scenario(a,b,clock);
            await a.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
            await b.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        }
        async Task<long> Silver(ClientWebSocket socket)=>
            (await Command(socket,new{action="readSilver",characterId=aId},"SilverBalance")).GetProperty("silver").GetInt64();
        async Task<JsonElement[]> Items(ClientWebSocket socket,string action,string status)=>
            (await Command(socket,new{action,characterId=aId},status)).GetProperty("items").EnumerateArray().ToArray();
        await Phase(async(a,b,clock)=>
        {
            Assert.Equal(0L,await Silver(a));Assert.Equal(0L,await Silver(b));
            var reborn=await Command(a,new{action="rebornEligibility",level=130,completedRebirths=0,characterId=bId},"RebornEligibility");
            Assert.False(reborn.GetProperty("eligible").GetBoolean());Assert.Equal(120,reborn.GetProperty("minimumLevel").GetInt32());
            Assert.False(reborn.GetProperty("mutationEnabled").GetBoolean());Assert.Equal(6,reborn.GetProperty("availableClasses").GetArrayLength());
            Assert.Equal(110,(await Command(b,new{action="rebornEligibility"},"RebornEligibility")).GetProperty("minimumLevel").GetInt32());
            await Command(a,new{action="useTestSkill",entityId=2},"MonsterAttackDenied");
            await Command(a,new{action="move",direction="south"},"WorldMoved");
            var hit=await Command(a,new{action="useTestSkill",entityId=2,damage=99999},"MonsterHit");
            Assert.Equal(2,hit.GetProperty("health").GetInt32());
            await Command(a,new{action="useTestSkill",entityId=2},"MonsterAttackDenied");
            clock.Advance(TimeSpan.FromSeconds(2));
            await Command(a,new{action="useTestSkill",entityId=2},"MonsterHit");
            clock.Advance(TimeSpan.FromSeconds(2));
            var killed=await Command(a,new{action="useTestSkill",entityId=2,silver=999999},"MonsterHit");
            Assert.Equal(11L,killed.GetProperty("silver").GetInt64());Assert.Equal(7L,killed.GetProperty("totalExperience").GetInt64());
            itemId=killed.GetProperty("drop").GetProperty("id").GetGuid();
            await Command(a,new{action="attackMonster",entityId=2},"MonsterAttackDenied");
            Assert.Equal(11L,await Silver(a));Assert.Equal(0L,await Silver(b));
            await Command(a,new{action="pickupItem",itemId},"ItemPickedUp");
            await Command(a,new{action="depositWarehouse",itemId,revision=0},"WarehouseDenied");
            await Command(a,new{action="move",direction="north"},"WorldMoved");
            await Command(a,new{action="move",direction="east"},"WorldMoved");
            var deposit=(await Command(a,new{action="depositWarehouse",itemId,revision=0},"ItemDeposited")).GetProperty("item");
            Assert.Equal(1L,deposit.GetProperty("revision").GetInt64());
            Assert.Empty(await Items(a,"listInventory","Inventory"));
            Assert.Equal(itemId,Assert.Single(await Items(a,"listWarehouse","Warehouse")).GetProperty("id").GetGuid());
            Assert.Empty(await Items(b,"listWarehouse","Warehouse"));
            await Command(a,new{action="equipItem",itemId,revision=1},"EquipmentDenied");
            await Command(a,new{action="pickupItem",itemId},"PickupDenied");
            await Command(a,new{action="offerTrade",recipientId=bId,itemId,revision=1},"TradeDenied");
        });
        await Phase(async(a,b,clock)=>
        {
            Assert.Equal(11L,await Silver(a));Assert.Equal(itemId,Assert.Single(await Items(a,"listWarehouse","Warehouse")).GetProperty("id").GetGuid());
            await Command(a,new{action="move",direction="east"},"WorldMoved");
            var withdrawn=(await Command(a,new{action="withdrawWarehouse",itemId,revision=1},"ItemWithdrawn")).GetProperty("item");
            Assert.Equal(2L,withdrawn.GetProperty("revision").GetInt64());
            await Command(a,new{action="withdrawWarehouse",itemId,revision=1},"ItemWithdrawn");
            await Command(a,new{action="depositWarehouse",itemId,revision=0},"WarehouseDenied");
            var offer=(await Command(a,new{action="offerTrade",recipientId=bId,itemId,revision=2},"TradeOffered")).GetProperty("offer");
            offerId=offer.GetProperty("id").GetGuid();
            var repeat=(await Command(a,new{action="offerTrade",recipientId=bId,itemId,revision=2},"TradeOffered")).GetProperty("offer");
            Assert.Equal(offerId,repeat.GetProperty("id").GetGuid());
            await Command(a,new{action="acceptTrade",senderId=bId,offerId},"TradeDenied");
            var listed=await Command(b,new{action="listTradeOffers"},"TradeOffers");
            Assert.Equal(offerId,Assert.Single(listed.GetProperty("offers").EnumerateArray()).GetProperty("id").GetGuid());
            await Command(b,new{action="acceptTrade",senderId=aId,offerId},"TradeAccepted");
            await Command(b,new{action="acceptTrade",senderId=aId,offerId},"TradeAccepted");
            Assert.Empty(await Items(a,"listInventory","Inventory"));
            Assert.Equal(itemId,Assert.Single(await Items(b,"listInventory","Inventory")).GetProperty("id").GetGuid());
            await Command(a,new{action="cancelTrade",offerId},"TradeDenied");
            Assert.Equal(11L,await Silver(a));Assert.Equal(0L,await Silver(b));
        });
        await Phase(async(a,b,clock)=>
        {
            Assert.Empty(await Items(a,"listInventory","Inventory"));Assert.Empty(await Items(a,"listWarehouse","Warehouse"));
            var item=Assert.Single(await Items(b,"listInventory","Inventory"));
            Assert.Equal(itemId,item.GetProperty("id").GetGuid());Assert.Equal(3L,item.GetProperty("revision").GetInt64());
            Assert.Equal(11L,await Silver(a));Assert.Equal(0L,await Silver(b));
            Assert.Empty((await Command(b,new{action="listTradeOffers"},"TradeOffers")).GetProperty("offers").EnumerateArray());
        });
        // Seed only these disposable test characters, never a production Reborn mutation.
        await using(var db=new NpgsqlConnection(connection))
        {
            await db.OpenAsync(ct);
            await using var update=new NpgsqlCommand("UPDATE characters SET level=110 WHERE realm_id='gmtest' AND character_id=$1",db);
            update.Parameters.AddWithValue(bId);Assert.Equal(1,await update.ExecuteNonQueryAsync(ct));
        }
        await Phase(async(a,b,clock)=>
        {
            foreach(string choice in Enum.GetNames<ClassicEvolution.Gameplay.PlayableClass>())
            {
                var reborn=await Command(b,new{action="rebornEligibility",chosenClass=choice},"RebornEligibility");
                Assert.True(reborn.GetProperty("eligible").GetBoolean());
                Assert.Equal(choice,reborn.GetProperty("plan").GetProperty("chosenClass").GetString());
                Assert.Equal(1,reborn.GetProperty("plan").GetProperty("completedRebirthsAfter").GetInt32());
                Assert.Equal(0,reborn.GetProperty("completedRebirths").GetInt32());
                Assert.False(reborn.GetProperty("mutationEnabled").GetBoolean());
            }
            await Command(b,new{action="rebornEligibility",chosenClass="999"},"RebornDenied");
            await Command(b,new{action="executeTestReborn",expectedRebirths=0,chosenClass="Ninja"},"RebornDenied");
            await Command(b,new{action="equipItem",itemId,revision=3},"ItemEquipped");
            await Command(b,new{action="move",direction="south"},"WorldMoved");
            for (int hit = 0; hit < 3; hit++)
                await Command(b,new{action="attackMonster",entityId=2},"MonsterHit");
            Assert.Equal(11L,await Silver(b));
            await Command(b,new{action="move",direction="north"},"WorldMoved");
            await Command(b,new{action="move",direction="east"},"WorldMoved");
            await Command(b,new{action="interactNpc",entityId=1},"NpcDialogue");
            var first = await Command(b,new{action="executeTestReborn",expectedRebirths=0,chosenClass="Ninja"},"RebornCompleted");
            Assert.Equal(1,first.GetProperty("completedRebirths").GetInt32());
            Assert.True(first.GetProperty("worldLeft").GetBoolean());
            await Command(b,new{action="enterWorld"},"WorldEntered");
            Assert.Empty(await Items(b,"listEquipment","Equipment"));
            Assert.Equal(itemId,Assert.Single(await Items(b,"listInventory","Inventory")).GetProperty("id").GetGuid());
            Assert.Equal(11L,await Silver(b));
        });
        await using(var db=new NpgsqlConnection(connection))
        {
            await db.OpenAsync(ct);
            await using var update=new NpgsqlCommand("UPDATE characters SET level=130,completed_rebirths=2 WHERE realm_id='gmtest' AND character_id=$1",db);
            update.Parameters.AddWithValue(aId);Assert.Equal(1,await update.ExecuteNonQueryAsync(ct));
            update.Parameters[0].Value=bId;
            update.CommandText="UPDATE characters SET level=130 WHERE realm_id='gmtest' AND character_id=$1 AND completed_rebirths=1";
            Assert.Equal(1,await update.ExecuteNonQueryAsync(ct));
        }
        await Phase(async(a,b,clock)=>
        {
            var reborn=await Command(a,new{action="rebornEligibility",completedRebirths=0},"RebornEligibility");
            Assert.Equal(2,reborn.GetProperty("completedRebirths").GetInt32());
            Assert.False(reborn.GetProperty("eligible").GetBoolean());Assert.Equal(JsonValueKind.Null,reborn.GetProperty("minimumLevel").ValueKind);
            await Command(b,new{action="move",direction="east"},"WorldMoved");
            await Command(b,new{action="interactNpc",entityId=1},"NpcDialogue");
            var second = await Command(b,new{action="executeTestReborn",expectedRebirths=1,chosenClass="Archer"},"RebornCompleted");
            Assert.Equal(2,second.GetProperty("completedRebirths").GetInt32());
            await Command(b,new{action="enterWorld"},"WorldEntered");
            await Command(b,new{action="move",direction="east"},"WorldMoved");
            await Command(b,new{action="interactNpc",entityId=1},"NpcDialogue");
            await Command(b,new{action="executeTestReborn",expectedRebirths=2,chosenClass="Trojan"},"RebornDenied");
            Assert.Equal(11L,await Silver(b));
        });
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task SilverCreditSharesKillTransactionAndIsIdempotent()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        var hasher=new Pbkdf2PasswordHasher();
        string account=await accounts.CreateAsync("silver-"+Guid.NewGuid().ToString("N"),hasher.Hash("fixture-only"));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        var a=(await characters.CreateAsync(account,"S"+Guid.NewGuid().ToString("N")[..12],ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        await using var items=await PostgresItemStore.OpenAsync(connection,"gmtest");
        await using var silver=await PostgresSilverLedger.OpenAsync(connection,"gmtest");
        var intent=new TestDropIntent(Guid.NewGuid(),a.Id,1002,4,6);
        TestCombinedReward? Settle(long amount)=>items.TrySettleCombined(intent,tx=>
            characters.ApplyGmtestProgress(tx,intent.GrantId,a.Id,7,[]),tx=>silver.ApplyCredit(tx,intent.GrantId,a.Id,amount));
        Assert.Null(Settle(0));Assert.Equal(0L,silver.ReadBalance(a.Id));Assert.Equal(0L,(await characters.SelectAsync(account,a.Id))!.Experience);
        Assert.DoesNotContain(items.ReadGround(1002,4,6,1)!,x=>x.Intent.GrantId==intent.GrantId);
        var results=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>Task.Run(()=>Settle(11))));
        var first=Assert.IsType<TestCombinedReward>(results[0]);Assert.Equal(11L,first.Silver);
        Assert.All(results,x=>Assert.Equal(first,x));Assert.Null(Settle(12));Assert.Equal(11L,silver.ReadBalance(a.Id));
        Assert.Equal(7L,(await characters.SelectAsync(account,a.Id))!.Experience);
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task ShopSaleRetiresItemAndCreditsExactlyOnce()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        var hasher=new Pbkdf2PasswordHasher();
        string aAccount=await accounts.CreateAsync("sale-"+Guid.NewGuid().ToString("N"),hasher.Hash("fixture-only"));
        string bAccount=await accounts.CreateAsync("sale-"+Guid.NewGuid().ToString("N"),hasher.Hash("fixture-only"));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        var a=(await characters.CreateAsync(aAccount,"S"+Guid.NewGuid().ToString("N")[..12],ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        var b=(await characters.CreateAsync(bAccount,"S"+Guid.NewGuid().ToString("N")[..12],ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        await using var items=await PostgresItemStore.OpenAsync(connection,"gmtest");
        await using var silver=await PostgresSilverLedger.OpenAsync(connection,"gmtest");
        var intent=new TestDropIntent(Guid.NewGuid(),a.Id,1002,4,4);
        var item=items.TryCreateDrop(intent)!.ItemId;
        Assert.NotNull(items.TryPickup(a.Id,item,1002,1,(_,_)=>true));
        Guid request=Guid.NewGuid();
        Assert.Null(items.TrySellTestToken(b.Id,item,0,request,2,silver));
        Assert.Null(items.TrySellTestToken(a.Id,item,1,request,2,silver));
        var offer=items.TryOffer(a.Id,b.Id,item,0)!;
        Assert.Null(items.TrySellTestToken(a.Id,item,0,request,2,silver));
        Assert.True(items.CancelOffer(a.Id,offer.OfferId));
        Assert.NotNull(items.TryMoveWarehouse(a.Id,item,0,true,1,1));
        Assert.Null(items.TrySellTestToken(a.Id,item,1,request,2,silver));
        Assert.NotNull(items.TryMoveWarehouse(a.Id,item,1,false,1,1));
        Assert.NotNull(items.TryMoveEquipment(a.Id,item,2,true,1));
        Assert.Null(items.TrySellTestToken(a.Id,item,3,request,2,silver));
        Assert.NotNull(items.TryMoveEquipment(a.Id,item,3,false,1));
        Assert.Equal(0L,silver.ReadBalance(a.Id));
        var results=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>Task.Run(()=>items.TrySellTestToken(a.Id,item,4,request,2,silver))));
        var receipt=Assert.IsType<TestSaleReceipt>(results[0]);
        Assert.All(results,x=>Assert.Equal(receipt,x));
        Assert.Equal(5L,receipt.Revision);
        Assert.Equal(2L,silver.ReadBalance(a.Id));
        Assert.Empty(items.ReadInventory(a.Id)!);
        Assert.Empty(items.ReadEquipment(a.Id)!);
        Assert.Empty(items.ReadWarehouse(a.Id)!);
        Assert.Null(items.TrySellTestToken(a.Id,item,4,Guid.NewGuid(),2,silver));
        Assert.Null(items.TrySellTestToken(a.Id,item,4,request,3,silver));
        Assert.Null(items.TrySellTestToken(b.Id,item,4,request,2,silver));
        Assert.Null(items.TryPickup(a.Id,item,1002,1,(_,_)=>true));
        Assert.Null(items.TryMoveEquipment(a.Id,item,5,true,1));
        Assert.Null(items.TryMoveWarehouse(a.Id,item,5,true,1,1));
        Assert.Null(items.TryOffer(a.Id,b.Id,item,5));
        Assert.Equal(item,items.TryCreateDrop(intent)!.ItemId);
        Assert.DoesNotContain(items.ReadGround(1002,4,4,1)!,x=>x.ItemId==item);
        await using var reopenedItems=await PostgresItemStore.OpenAsync(connection,"gmtest");
        await using var reopenedSilver=await PostgresSilverLedger.OpenAsync(connection,"gmtest");
        Assert.Equal(receipt,reopenedItems.TrySellTestToken(a.Id,item,4,request,2,reopenedSilver));
        Assert.Empty(reopenedItems.ReadInventory(a.Id)!);
        Assert.Equal(2L,reopenedSilver.ReadBalance(a.Id));
        Assert.Equal(0L,reopenedSilver.ReadBalance(b.Id));
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task ShopPurchaseIsAtomicAndReplaySafe()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        var hasher=new Pbkdf2PasswordHasher();
        string aAccount=await accounts.CreateAsync("shop-"+Guid.NewGuid().ToString("N"),hasher.Hash("fixture-only"));
        string bAccount=await accounts.CreateAsync("shop-"+Guid.NewGuid().ToString("N"),hasher.Hash("fixture-only"));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        var a=(await characters.CreateAsync(aAccount,"B"+Guid.NewGuid().ToString("N")[..12],ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        var b=(await characters.CreateAsync(bAccount,"B"+Guid.NewGuid().ToString("N")[..12],ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        await using var items=await PostgresItemStore.OpenAsync(connection,"gmtest");
        await using var silver=await PostgresSilverLedger.OpenAsync(connection,"gmtest");
        TestDropIntent Intent(Guid owner)=>new(Guid.NewGuid(),owner,1002,4,4);
        var purchase=Intent(a.Id);
        Assert.Null(items.TryPurchaseTestToken(purchase,1,5,silver));
        Assert.Empty(items.ReadInventory(a.Id)!);
        Assert.Equal(0L,silver.ReadBalance(a.Id));
        var reward=Intent(a.Id);
        Assert.NotNull(items.TrySettleCombined(reward,tx=>
            characters.ApplyGmtestProgress(tx,reward.GrantId,a.Id,7,[]),
            tx=>silver.ApplyCredit(tx,reward.GrantId,a.Id,11)));
        // Existing drop grant cannot be reused as a purchase; debit rolls back.
        Assert.Null(items.TryPurchaseTestToken(reward,1,5,silver));
        Assert.Equal(11L,silver.ReadBalance(a.Id));
        var occupied=items.TryCreateDrop(Intent(a.Id))!;
        Assert.NotNull(items.TryPickup(a.Id,occupied.ItemId,1002,1,(_,_)=>true));
        Assert.Null(items.TryPurchaseTestToken(purchase,1,5,silver));
        Assert.Equal(11L,silver.ReadBalance(a.Id));
        Assert.NotNull(items.TryMoveWarehouse(a.Id,occupied.ItemId,0,true,1,1));
        var results=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>Task.Run(()=>items.TryPurchaseTestToken(purchase,1,5,silver))));
        var receipt=Assert.IsType<TestPurchaseReceipt>(results[0]);
        Assert.All(results,x=>Assert.Equal(receipt,x));
        Assert.Equal(6L,silver.ReadBalance(a.Id));
        Assert.Equal(receipt.ItemId,Assert.Single(items.ReadInventory(a.Id)!).ItemId);
        Assert.Null(items.TryPurchaseTestToken(purchase,1,6,silver));
        Assert.Null(items.TryPurchaseTestToken(purchase with { CharacterId=b.Id },1,5,silver));
        Assert.Null(items.TryPurchaseTestToken(Intent(a.Id),1,5,silver));
        Assert.Equal(6L,silver.ReadBalance(a.Id));
        Assert.Equal(0L,silver.ReadBalance(b.Id));
        Assert.Empty(items.ReadInventory(b.Id)!);
        Assert.DoesNotContain(items.ReadGround(1002,4,4,1)!,x=>x.ItemId==receipt.ItemId);
        await using var reopenedItems=await PostgresItemStore.OpenAsync(connection,"gmtest");
        await using var reopenedSilver=await PostgresSilverLedger.OpenAsync(connection,"gmtest");
        Assert.Equal(receipt,reopenedItems.TryPurchaseTestToken(purchase,1,5,reopenedSilver));
        Assert.Equal(receipt.ItemId,Assert.Single(reopenedItems.ReadInventory(a.Id)!).ItemId);
        Assert.Equal(6L,reopenedSilver.ReadBalance(a.Id));
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task WarehouseAndTradePreserveOriginRejectFullCapacityAndSerializeAcceptance()
    {
        string connection=Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        await using var accounts=await PostgresAccountStore.OpenAsync(connection,"gmtest");
        var hasher=new Pbkdf2PasswordHasher();
        string aAccount=await accounts.CreateAsync("trade-"+Guid.NewGuid().ToString("N"),hasher.Hash("fixture-only"));
        string bAccount=await accounts.CreateAsync("trade-"+Guid.NewGuid().ToString("N"),hasher.Hash("fixture-only"));
        await using var characters=await PostgresCharacterStore.OpenAsync(connection,"gmtest");
        var a=(await characters.CreateAsync(aAccount,"U"+Guid.NewGuid().ToString("N")[..12],ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        var b=(await characters.CreateAsync(bAccount,"U"+Guid.NewGuid().ToString("N")[..12],ClassicEvolution.Gameplay.PlayableClass.Trojan))!;
        await using var items=await PostgresItemStore.OpenAsync(connection,"gmtest");
        var intent=new TestDropIntent(Guid.NewGuid(),a.Id,1002,4,6);
        var token=items.TryCreateDrop(intent)!;
        var blocker=items.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),b.Id,1002,4,6))!;
        Assert.NotNull(items.TryPickup(a.Id,token.ItemId,1002,1,(_,_)=>true));
        Assert.NotNull(items.TryPickup(b.Id,blocker.ItemId,1002,1,(_,_)=>true));
        var cancelled=items.TryOffer(a.Id,b.Id,token.ItemId,0)!;
        Assert.False(items.CancelOffer(b.Id,cancelled.OfferId));
        Assert.True(items.CancelOffer(a.Id,cancelled.OfferId));
        Assert.True(items.CancelOffer(a.Id,cancelled.OfferId));
        Assert.Null(items.TryAccept(b.Id,a.Id,cancelled.OfferId,1));
        var offer=items.TryOffer(a.Id,b.Id,token.ItemId,0)!;
        Assert.Null(items.TryAccept(b.Id,a.Id,offer.OfferId,1));
        Assert.Equal(token.ItemId,Assert.Single(items.ReadInventory(a.Id)!).ItemId);
        Assert.NotNull(items.TryMoveWarehouse(b.Id,blocker.ItemId,0,true,1,1));
        Assert.Null(items.TryMoveWarehouse(a.Id,blocker.ItemId,1,false,1,1));
        var result=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>Task.Run(()=>items.TryAccept(b.Id,a.Id,offer.OfferId,1))));
        var accepted=Assert.IsType<TestTradeOffer>(result[0]);
        Assert.All(result,x=>Assert.Equal(accepted,x));
        Assert.Empty(items.ReadInventory(a.Id)!);
        Assert.Equal(token.ItemId,Assert.Single(items.ReadInventory(b.Id)!).ItemId);
        Assert.Null(items.TryMoveWarehouse(b.Id,blocker.ItemId,1,false,1,1));
        Assert.Equal(blocker.ItemId,Assert.Single(items.ReadWarehouse(b.Id)!).ItemId);
        Assert.Equal(token.ItemId,items.TryCreateDrop(intent)!.ItemId);
        Assert.DoesNotContain(items.ReadGround(1002,4,6,1)!,x=>x.ItemId==token.ItemId);
    }

    private sealed class RespawnTestClock : TimeProvider
    {
        private long _timestamp;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Interlocked.Read(ref _timestamp);
        public void Advance(TimeSpan elapsed) => Interlocked.Add(ref _timestamp, elapsed.Ticks);
    }

    private static byte[] BuildSpawnFloorFixture((int X, int Y)? blocked, uint size = 9)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(1004UL);
            writer.Write(new byte[260]);
            writer.Write(size);
            writer.Write(size);
            for (int y = 0; y < size; y++)
            {
                uint checksum = 0;
                for (int x = 0; x < size; x++)
                {
                    ushort invalid = blocked is { } point
                        && point.X == x && point.Y == y ? (ushort)1 : (ushort)0;
                    writer.Write(invalid);
                    writer.Write((ushort)0);
                    writer.Write((short)0);
                    checksum += (uint)(invalid * (y + 1) + 2 * (x + 1));
                }
                writer.Write(checksum);
            }
            writer.Write(0u); // no portals
        }
        return stream.ToArray();
    }


    [Fact]
    public void Pinned5517MapIndexExcludesOnlyItsObservedAmbiguous1067()
    {
        static byte[] MakeIndex(params (uint Id, string Path, uint Puzzle)[] entries)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write((uint)entries.Length);
                foreach (var entry in entries)
                {
                    writer.Write(entry.Id);
                    byte[] path = Encoding.ASCII.GetBytes(entry.Path);
                    writer.Write((uint)path.Length);
                    writer.Write(path);
                    writer.Write(entry.Puzzle);
                }
            }
            return stream.ToArray();
        }

        var twin = (1002u, "map/map/newplain.7z", 256u);
        var first1067 = (1067u, "map/map/qiling-z.7z", 256u);
        var second1067 = (1067u, "map/map/09Christmas02.7z", 128u);
        byte[] physicalPattern = MakeIndex(twin, first1067, second1067);
        using (var tolerant = new MemoryStream(physicalPattern))
        {
            var index = GameMapIndex.Read5517Client(tolerant);
            Assert.Single(index);
            Assert.False(index.ContainsKey(1067));
            Assert.Equal(1002u, GameMapIndex.RequireTwinCity5517(index).MapId);
        }
        using (var strict = new MemoryStream(physicalPattern))
            Assert.Throws<InvalidDataException>(() => GameMapIndex.Read(strict));

        using (var wrongOrder = new MemoryStream(MakeIndex(twin, second1067, first1067)))
            Assert.Throws<InvalidDataException>(() => GameMapIndex.Read5517Client(wrongOrder));
        using (var wrongAlias = new MemoryStream(MakeIndex(twin, first1067,
            (1067u, "map/map/surprise.7z", 128u))))
            Assert.Throws<InvalidDataException>(() => GameMapIndex.Read5517Client(wrongAlias));
        using (var triple = new MemoryStream(MakeIndex(twin, first1067,
            second1067, first1067)))
            Assert.Throws<InvalidDataException>(() => GameMapIndex.Read5517Client(triple));
        using (var duplicateTwin = new MemoryStream(MakeIndex(twin, twin)))
            Assert.Throws<InvalidDataException>(() => GameMapIndex.Read5517Client(duplicateTwin));
    }

    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task GmtestRebornNetworkGateRejectsDisabledAndActiveWorldAndPersists()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix = Guid.NewGuid().ToString("N")[..12], login = "rb-net-" + suffix;
        const string password = "rb-network-fixture-only";
        var hasher = new Pbkdf2PasswordHasher();
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        string owner = await accounts.CreateAsync(login, hasher.Hash(password));
        Guid id = (await characters.CreateAsync(owner, "R" + suffix,
            ClassicEvolution.Gameplay.PlayableClass.WaterTaoist))!.Id;
        await using (var db = new NpgsqlConnection(connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand(
                "UPDATE characters SET level=110, experience=7 WHERE realm_id='gmtest' AND character_id=$1", db);
            seed.Parameters.AddWithValue(id);
            Assert.Equal(1, await seed.ExecuteNonQueryAsync());
        }
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct = deadline.Token;
        async Task<JsonElement> Command(ClientWebSocket socket, object value, string status)
        {
            await SendJsonAsync(socket, value, ct);
            using var result = await ReceiveJsonAsync(socket, ct);
            Assert.Equal(status, result.RootElement.GetProperty("status").GetString());
            return result.RootElement.Clone();
        }
        async Task<ClientWebSocket> Login(int port)
        {
            using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            using var reply = await http.PostAsJsonAsync("/api/login", new { login, password }, ct);
            Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
            using var credentials = JsonDocument.Parse(await reply.Content.ReadAsStringAsync(ct));
            var socket = await ConnectSocketAsync(port, ct);
            try
            {
                await SendTokenAsync(socket, credentials.RootElement.GetProperty("handoffToken").GetString()!, ct);
                using var connected = await ReceiveJsonAsync(socket, ct);
                Assert.Equal("Connected", connected.RootElement.GetProperty("status").GetString());
                return socket;
            }
            catch { socket.Dispose(); throw; }
        }
        var request = new { action = "executeTestReborn", expectedRebirths = 0, chosenClass = "Ninja" };
        var handoff = new HandoffTicketStore();
        var auth = new AuthenticationService(accounts, hasher, new RecordingAuditSink(), handoff, hasher.Hash("dummy-rb-network"));
        int port = FindAvailablePort();
        await using (var host = await BrowserLoginHost.StartAsync(port, auth, handoff, characters))
        {
            using var socket = await Login(port);
            await Command(socket, new { action = "selectCharacter", characterId = id }, "CharacterSelected");
            Assert.False((await Command(socket, new { action = "rebornEligibility" }, "RebornEligibility"))
                .GetProperty("mutationEnabled").GetBoolean());
            await Command(socket, request, "RebornDenied");
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);
        }
        port = FindAvailablePort();
        await using (var host = await BrowserLoginHost.StartAsync(port, auth, handoff, characters, testReborn: true))
        {
            using var a = await Login(port);
            using var b = await Login(port);
            await Command(a, request, "RebornDenied");
            await Command(a, new { action = "selectCharacter", characterId = id }, "CharacterSelected");
            await Command(b, new { action = "selectCharacter", characterId = id }, "CharacterSelected");
            Assert.True((await Command(a, new { action = "rebornEligibility" }, "RebornEligibility"))
                .GetProperty("mutationEnabled").GetBoolean());
            await Command(a, new { action = "enterWorld" }, "WorldEntered");
            await Command(a, request, "RebornDenied");
            await Command(b, request, "RebornDenied");
            await Command(a, new { action = "leaveWorld" }, "WorldLeft");
            await Command(b, new { action = "executeTestReborn", expectedRebirths = 0, chosenClass = "999" }, "RebornDenied");
            var completed = await Command(b, request, "RebornCompleted");
            Assert.Equal(1, completed.GetProperty("completedRebirths").GetInt32());
            Assert.Equal(15, completed.GetProperty("character").GetProperty("level").GetInt32());
            Assert.Equal(id, completed.GetProperty("character").GetProperty("id").GetGuid());
            await Command(a, request, "RebornDenied");
            var entered = await Command(a, new { action = "enterWorld" }, "WorldEntered");
            Assert.Equal(15, entered.GetProperty("character").GetProperty("level").GetInt32());
            Assert.Equal((int)ClassicEvolution.Gameplay.PlayableClass.Ninja,
                entered.GetProperty("character").GetProperty("class").GetInt32());
            await Command(a, new { action = "leaveWorld" }, "WorldLeft");
            await a.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);
            await b.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);
            using var reconnect = await Login(port);
            var selected = await Command(reconnect, new { action = "selectCharacter", characterId = id }, "CharacterSelected");
            Assert.Equal(15, selected.GetProperty("character").GetProperty("level").GetInt32());
            Assert.Equal(1, (await Command(reconnect, new { action = "rebornEligibility" }, "RebornEligibility"))
                .GetProperty("completedRebirths").GetInt32());
            await reconnect.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);

            // Exercise the served player UI against a separate disposable eligible character.
            string? chrome = Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN");
            if (!string.IsNullOrEmpty(chrome))
            {
                string workspace = Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")
                    ?? throw new InvalidOperationException("Browser probe workspace required.");
                string browserLogin = "rb-ui-" + suffix, browserPassword = Guid.NewGuid().ToString("N");
                string browserOwner = await accounts.CreateAsync(browserLogin, hasher.Hash(browserPassword));
                Guid browserId = (await characters.CreateAsync(browserOwner, "U" + suffix,
                    ClassicEvolution.Gameplay.PlayableClass.WaterTaoist))!.Id;
                await using (var db = new NpgsqlConnection(connection))
                {
                    await db.OpenAsync();
                    await using var seed = new NpgsqlCommand(
                        "UPDATE characters SET level=110, experience=7 WHERE realm_id='gmtest' AND character_id=$1", db);
                    seed.Parameters.AddWithValue(browserId);
                    Assert.Equal(1, await seed.ExecuteNonQueryAsync());
                }
                var start = new ProcessStartInfo("node")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
                };
                start.ArgumentList.Add(Path.Combine(workspace, "tests", "ClassicEvolution.Accounts.Tests", "npc-browser-probe.cjs"));
                start.Environment["CQ_REBORN_URL"] = $"http://127.0.0.1:{port}/login";
                start.Environment["CQ_REBORN_LOGIN"] = browserLogin;
                start.Environment["CQ_REBORN_PASSWORD"] = browserPassword;
                using var browser = Process.Start(start) ?? throw new InvalidOperationException("Browser probe did not start.");
                var stdout = browser.StandardOutput.ReadToEndAsync();
                var stderr = browser.StandardError.ReadToEndAsync();
                using var browserTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                try { await browser.WaitForExitAsync(browserTimeout.Token); }
                finally { if (!browser.HasExited) browser.Kill(entireProcessTree: true); }
                string output = await stdout, errors = await stderr;
                Assert.True(browser.ExitCode == 0, "Chrome Reborn probe failed: " + errors);
                Assert.Contains("REBORN_CHROME_PASS", output);
                var durable = (await characters.SelectAsync(browserOwner, browserId))!;
                Assert.Equal((ClassicEvolution.Gameplay.PlayableClass.Ninja, 15, 0L, 1),
                    (durable.Class, durable.Level, durable.Experience, durable.CompletedRebirths));
            }
        }
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(true,true)]
    [Trait("Category", "RealDatabase")]
    public async Task NpcRebornRequiresCurrentGuideDialogueAndReturnsToSelection(bool equipmentEffect,bool skillEffect)
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix = Guid.NewGuid().ToString("N")[..12], login = "rb-npc-" + suffix;
        string password = Guid.NewGuid().ToString("N");
        var hasher = new Pbkdf2PasswordHasher();
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest");
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest");
        string owner = await accounts.CreateAsync(login, hasher.Hash(password));
        Guid id = (await characters.CreateAsync(owner, "G" + suffix,
            ClassicEvolution.Gameplay.PlayableClass.WaterTaoist))!.Id;
        await using (var db = new NpgsqlConnection(connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand(
                "UPDATE characters SET level=110, experience=7 WHERE realm_id='gmtest' AND character_id=$1", db);
            seed.Parameters.AddWithValue(id);
            Assert.Equal(1, await seed.ExecuteNonQueryAsync());
            if(skillEffect)
            {
                await using var skills=new NpgsqlCommand("INSERT INTO gmtest_reborn_skill_state(realm_id,character_id,skill_name) SELECT 'gmtest',$1,skill FROM unnest(ARRAY['Cure','Stigma','HealingRain']) AS skill",db);
                skills.Parameters.AddWithValue(id);
                Assert.Equal(3,await skills.ExecuteNonQueryAsync());
            }
        }
        await using var equipmentStore = equipmentEffect ? await PostgresItemStore.OpenAsync(connection,"gmtest") : null;
        Guid equippedId=Guid.Empty, blockerId=Guid.Empty;
        if(equipmentStore is not null)
        {
            equippedId=equipmentStore.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),id,1002,4,4))!.ItemId;
            Assert.NotNull(equipmentStore.TryPickup(id,equippedId,1002,1,(_,_)=>true));
            Assert.NotNull(equipmentStore.TryMoveEquipment(id,equippedId,0,true,1));
            blockerId=equipmentStore.TryCreateDrop(new TestDropIntent(Guid.NewGuid(),id,1002,4,4))!.ItemId;
            Assert.NotNull(equipmentStore.TryPickup(id,blockerId,1002,1,(_,_)=>true));
        }
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct = deadline.Token;
        using var bytes = new MemoryStream(BuildSpawnFloorFixture(null));
        var floor = DMapFloor.Read(bytes);
        var world = new WorldSessionRegistry(TwinCityWorldEntryLoader.ValidatePortalForGmtest(floor,4,4),floor,
            enableTestEntities:true);
        var handoff = new HandoffTicketStore();
        var auth = new AuthenticationService(accounts,hasher,new RecordingAuditSink(),handoff,hasher.Hash("dummy-npc-reborn"));
        int port = FindAvailablePort();
        await using var host = await BrowserLoginHost.StartAsync(port,auth,handoff,characters,
            worldRegistry:world,testReborn:true,testNpcReborn:true,
            rebornEquipmentStore:equipmentStore,rebornEquipmentCapacity:equipmentEffect?1:null,testRebornSkillRetention:skillEffect);
        async Task<JsonElement> Command(ClientWebSocket socket,object request,string status)
        {
            await SendJsonAsync(socket,request,ct);
            using var reply=await ReceiveJsonAsync(socket,ct);
            Assert.Equal(status,reply.RootElement.GetProperty("status").GetString());
            return reply.RootElement.Clone();
        }
        async Task<ClientWebSocket> Login()
        {
            using var http=new HttpClient{BaseAddress=new Uri($"http://127.0.0.1:{port}")};
            using var reply=await http.PostAsJsonAsync("/api/login",new {login,password},ct);
            Assert.Equal(HttpStatusCode.OK,reply.StatusCode);
            using var token=JsonDocument.Parse(await reply.Content.ReadAsStringAsync(ct));
            var socket=await ConnectSocketAsync(port,ct);
            try
            {
                await SendTokenAsync(socket,token.RootElement.GetProperty("handoffToken").GetString()!,ct);
                using var ready=await ReceiveJsonAsync(socket,ct);
                Assert.Equal("Connected",ready.RootElement.GetProperty("status").GetString());
                await Command(socket,new {action="selectCharacter",characterId=id},"CharacterSelected");
                return socket;
            }
            catch { socket.Dispose(); throw; }
        }
        var request=new {action="executeTestReborn",expectedRebirths=0,chosenClass="Ninja"};
        var guide=new {action="interactNpc",entityId=1};
        using var a=await Login();
        using var b=await Login();
        var readSkills=new {action="listTestRebornSkills",skill="Meditation",retained=true};
        if(skillEffect)
        {
            var initial=(await Command(a,readSkills,"RebornSkills")).GetProperty("skills").EnumerateArray().ToArray();
            Assert.Equal(3,initial.Length);
            Assert.All(initial,skill=>Assert.Equal(JsonValueKind.Null,skill.GetProperty("retained").ValueKind));
            Assert.DoesNotContain(initial,skill=>skill.GetProperty("skill").GetString()=="Meditation");
        }
        else await Command(a,readSkills,"RebornSkillsDenied");
        Assert.False((await Command(a,new {action="rebornEligibility"},"RebornEligibility")).GetProperty("mutationEnabled").GetBoolean());
        await Command(a,request,"RebornDenied");
        await Command(a,new {action="enterWorld"},"WorldEntered");
        await Command(a,guide,"NpcInteractionDenied");
        await Command(a,request,"RebornDenied");
        await Command(a,new {action="move",direction="east"},"WorldMoved");
        await Command(a,request,"RebornDenied");
        Assert.True((await Command(a,guide,"NpcDialogue")).GetProperty("rebornAvailable").GetBoolean());
        var eligibility=await Command(a,new {action="rebornEligibility"},"RebornEligibility");
        Assert.True(eligibility.GetProperty("mutationEnabled").GetBoolean());
        Assert.Equal(skillEffect,eligibility.GetProperty("skillRetentionFixture").GetBoolean());
        Assert.Equal(skillEffect?1:6,eligibility.GetProperty("availableClasses").GetArrayLength());
        if(skillEffect)
        {
            Assert.Equal("Ninja",eligibility.GetProperty("availableClasses")[0].GetString());
            await Command(a,new {action="executeTestReborn",expectedRebirths=0,chosenClass="Trojan"},"RebornDenied");
            await Command(a,guide,"NpcDialogue");
        }
        await Command(b,request,"RebornDenied");
        await Command(a,new {action="move",direction="west"},"WorldMoved");
        await Command(a,request,"RebornDenied");
        await Command(a,new {action="move",direction="east"},"WorldMoved");
        await Command(a,guide,"NpcDialogue");
        await Command(a,new {action="executeTestReborn",expectedRebirths=1,chosenClass="Ninja"},"RebornDenied");
        await Command(b,new {action="enterWorld"},"Error");
        await Command(a,request,"RebornDenied");
        await Command(a,guide,"NpcDialogue");
        if(equipmentStore is not null)
        {
            await Command(a,request,"RebornDenied");
            await Command(b,new {action="enterWorld"},"Error");
            var unchanged=(await characters.SelectAsync(owner,id))!;
            Assert.Equal((110,7L,0),(unchanged.Level,unchanged.Experience,unchanged.CompletedRebirths));
            if(skillEffect) Assert.All((await characters.ReadGmtestRebornSkillsAsync(owner,id))!,skill=>Assert.Null(skill.Retained));
            Assert.Equal(equippedId,Assert.Single(equipmentStore.ReadEquipment(id)!).ItemId);
            Assert.Equal(blockerId,Assert.Single(equipmentStore.ReadInventory(id)!).ItemId);
            Assert.NotNull(equipmentStore.TryMoveWarehouse(id,blockerId,0,true,1,1));
            await Command(a,request,"RebornDenied");
            await Command(a,guide,"NpcDialogue");
        }
        var completed=await Command(a,request,"RebornCompleted");
        Assert.Equal(equipmentEffect,completed.GetProperty("testEquipmentEffect").GetBoolean());
        if(equipmentStore is not null)
        {
            Assert.Empty(equipmentStore.ReadEquipment(id)!);
            Assert.Equal(new TestInventoryItem(equippedId,0,2),Assert.Single(equipmentStore.ReadInventory(id)!));
        }
        Assert.True(completed.GetProperty("worldLeft").GetBoolean());
        Assert.Equal(id,completed.GetProperty("character").GetProperty("id").GetGuid());
        Assert.Equal(1,completed.GetProperty("completedRebirths").GetInt32());
        Assert.Equal(15,completed.GetProperty("character").GetProperty("level").GetInt32());
        await Command(a,request,"RebornDenied");
        var entered=await Command(b,new {action="enterWorld"},"WorldEntered");
        Assert.Equal(15,entered.GetProperty("character").GetProperty("level").GetInt32());
        Assert.Equal((int)ClassicEvolution.Gameplay.PlayableClass.Ninja,entered.GetProperty("character").GetProperty("class").GetInt32());
        await Command(b,new {action="leaveWorld"},"WorldLeft");
        await a.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        await b.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);
        using var reconnect=await Login();
        var durable=(await characters.SelectAsync(owner,id))!;
        Assert.Equal((ClassicEvolution.Gameplay.PlayableClass.Ninja,15,0L,1),
            (durable.Class,durable.Level,durable.Experience,durable.CompletedRebirths));
        if(skillEffect)
        {
            var after=(await Command(reconnect,readSkills,"RebornSkills")).GetProperty("skills").EnumerateArray().ToArray();
            Assert.Equal(new[]{"Cure","HealingRain","Stigma"},after.Select(skill=>skill.GetProperty("skill").GetString()));
            Assert.Equal(new[]{true,false,true},after.Select(skill=>skill.GetProperty("retained").GetBoolean()));
            var post=await Command(reconnect,new {action="rebornEligibility"},"RebornEligibility");
            Assert.Empty(post.GetProperty("availableClasses").EnumerateArray());
        }
        await reconnect.CloseAsync(WebSocketCloseStatus.NormalClosure,"fixture complete",ct);

        if (!equipmentEffect && !skillEffect && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN")))
        {
            string workspace=Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")
                ?? throw new InvalidOperationException("Browser probe workspace required.");
            string uiLogin="rb-guide-"+suffix, uiPassword=Guid.NewGuid().ToString("N");
            string uiOwner=await accounts.CreateAsync(uiLogin,hasher.Hash(uiPassword));
            Guid uiId=(await characters.CreateAsync(uiOwner,"U"+suffix,ClassicEvolution.Gameplay.PlayableClass.WaterTaoist))!.Id;
            await using(var db=new NpgsqlConnection(connection))
            {
                await db.OpenAsync();
                await using var seed=new NpgsqlCommand("UPDATE characters SET level=110, experience=7 WHERE realm_id='gmtest' AND character_id=$1",db);
                seed.Parameters.AddWithValue(uiId);
                Assert.Equal(1,await seed.ExecuteNonQueryAsync());
            }
            var start=new ProcessStartInfo("node")
            {
                UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true
            };
            start.ArgumentList.Add(Path.Combine(workspace,"tests","ClassicEvolution.Accounts.Tests","npc-browser-probe.cjs"));
            start.Environment["CQ_REBORN_NPC_MODE"]="1";
            start.Environment["CQ_REBORN_URL"]=$"http://127.0.0.1:{port}/login";
            start.Environment["CQ_REBORN_LOGIN"]=uiLogin;
            start.Environment["CQ_REBORN_PASSWORD"]=uiPassword;
            using var browser=Process.Start(start) ?? throw new InvalidOperationException("Browser probe did not start.");
            var stdout=browser.StandardOutput.ReadToEndAsync();
            var stderr=browser.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(75));
            try { await browser.WaitForExitAsync(timeout.Token); }
            finally { if (!browser.HasExited) browser.Kill(entireProcessTree:true); }
            string output=await stdout, errors=await stderr;
            Assert.True(browser.ExitCode==0,"Chrome NPC Reborn probe failed: "+errors);
            Assert.Contains("NPC_REBORN_CHROME_PASS",output);
            var saved=(await characters.SelectAsync(uiOwner,uiId))!;
            Assert.Equal((ClassicEvolution.Gameplay.PlayableClass.Ninja,15,0L,1),
                (saved.Class,saved.Level,saved.Experience,saved.CompletedRebirths));
        }
    }

    [Fact]
    public async Task OutOfWorldTransitionReservationBlocksEntryAndReleasesAfterFailure()
    {
        var world = new WorldSessionRegistry();
        Guid character = Guid.NewGuid(), session = Guid.NewGuid();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transition = world.TryRunOutOfWorldAsync<string>(character, async () =>
        {
            await release.Task;
            throw new InvalidOperationException("fixture failure");
        });
        Assert.False(world.TryEnter(character, session, out _));
        Assert.Null(await world.TryRunOutOfWorldAsync<string>(character, () => Task.FromResult<string?>("unexpected")));
        release.SetResult();
        await Assert.ThrowsAsync<InvalidOperationException>(async () => { await transition; });
        Assert.True(world.TryEnter(character, session, out var entry));
        Assert.True(world.Leave(entry));
    }

    private static async Task SendJsonAsync(ClientWebSocket socket, object value,
        CancellationToken cancellationToken)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value);
        await socket.SendAsync(new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text, true, cancellationToken);
    }

    private static async Task<JsonDocument> ReceiveJsonAsync(ClientWebSocket socket,
        CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[2048];
        using var payload = new MemoryStream();
        WebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
            Assert.Equal(WebSocketMessageType.Text, result.MessageType);
            payload.Write(buffer, 0, result.Count);
            Assert.True(payload.Length <= 16384);
        } while (!result.EndOfMessage);
        return JsonDocument.Parse(payload.ToArray());
    }

    private static async Task<ClientWebSocket> ConnectSocketAsync(
        int port, CancellationToken cancellationToken)
    {
        var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Origin", $"http://127.0.0.1:{port}");
        try
        {
            await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/session"),
                cancellationToken);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static Task SendTokenAsync(ClientWebSocket socket,
        string token, CancellationToken cancellationToken)
    {
        byte[] message = Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new { handoffToken = token }));
        return socket.SendAsync(new ArraySegment<byte>(message),
            WebSocketMessageType.Text, true, cancellationToken);
    }

    private static int FindAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class RecordingAuditSink : IAuthenticationAuditSink
    {
        public List<AuthenticationAuditEvent> Events { get; } = [];
        public ValueTask WriteAsync(AuthenticationAuditEvent auditEvent,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Events.Add(auditEvent);
            return ValueTask.CompletedTask;
        }
    }
}
