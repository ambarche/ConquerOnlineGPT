using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay.Items;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed partial class BrowserLoginHttpTests
{
    [Fact]
    [Trait("Category", "RealDatabase")]
    public async Task TrainingPortalSeparatesPeersAndPersistsDestinationAcrossRestart()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix = Guid.NewGuid().ToString("N")[..12];
        string loginA = "portal-a-" + suffix, loginB = "portal-b-" + suffix;
        string password = Guid.NewGuid().ToString("N");
        var hasher = new Pbkdf2PasswordHasher();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct = deadline.Token;
        await using (var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest", ct))
        {
            await accounts.CreateAsync(loginA, hasher.Hash(password), ct);
            await accounts.CreateAsync(loginB, hasher.Hash(password), ct);
        }
        Guid characterA = Guid.Empty, characterB = Guid.Empty;

        async Task<JsonElement> Command(ClientWebSocket socket, object request, string expected)
        {
            await SendJsonAsync(socket, request, ct);
            using var response = await ReceiveJsonAsync(socket, ct);
            Assert.Equal(expected, response.RootElement.GetProperty("status").GetString());
            return response.RootElement.Clone();
        }

        static void Position(JsonElement response, uint map, int x, int y)
        {
            Assert.Equal(map, response.GetProperty("mapId").GetUInt32());
            Assert.Equal(x, response.GetProperty("x").GetInt32());
            Assert.Equal(y, response.GetProperty("y").GetInt32());
        }

        static void Sees(JsonElement response, Guid peer, bool expected)
        {
            bool visible = response.GetProperty("viewport").GetProperty("peers").EnumerateArray()
                .Any(p => p.GetProperty("id").GetGuid() == peer);
            Assert.Equal(expected, visible);
        }

        async Task RunHost(bool afterRestart)
        {
            int port = FindAvailablePort();
            int transportPort;
            do { transportPort = FindAvailablePort(); } while (transportPort == port);
            string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ??
                Path.GetFullPath(Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(),
                    "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
            var start = new ProcessStartInfo(dotnet)
            {
                WorkingDirectory = Path.GetTempPath(), RedirectStandardOutput = true,
                RedirectStandardError = true, UseShellExecute = false
            };
            foreach (string arg in new[] { typeof(BrowserLoginHost).Assembly.Location, "--run",
                "--listen-port", transportPort.ToString(), "--browser-login-port", port.ToString() })
                start.ArgumentList.Add(arg);
            foreach (var (name, value) in new (string, string)[]
            {
                ("TRAINING_MAP", "1"), ("PERSIST_POSITION", "1"), ("TRAINING_PORTAL", "1"),
                ("JUMP_RADIUS", "3"), ("JUMP_COOLDOWN_MS", "100"), ("TEST_ENTITIES", "1")
            })
                start.Environment["CLASSIC_EVOLUTION_GMTEST_" + name] = value;
            using var server = Process.Start(start) ?? throw new InvalidOperationException("Server did not start.");
            var output = server.StandardOutput.ReadToEndAsync(ct);
            var errors = server.StandardError.ReadToEndAsync(ct);
            using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            try
            {
                bool ready = false;
                for (int attempt = 0; attempt < 150 && !server.HasExited; attempt++)
                {
                    try { using var page = await http.GetAsync("/login", ct); if (page.IsSuccessStatusCode) { ready = true; break; } }
                    catch (HttpRequestException) { }
                    await Task.Delay(100, ct);
                }
                Assert.True(ready, "GMTest host not ready.");
                await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest", ct);
                async Task<ClientWebSocket> Connect(string login)
                {
                    using var loginResponse = await http.PostAsJsonAsync("/api/login", new { login, password }, ct);
                    Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
                    using var token = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync(ct));
                    var socket = await ConnectSocketAsync(port, ct);
                    await SendTokenAsync(socket, token.RootElement.GetProperty("handoffToken").GetString()!, ct);
                    using var connected = await ReceiveJsonAsync(socket, ct);
                    Assert.Equal("Connected", connected.RootElement.GetProperty("status").GetString());
                    return socket;
                }
                using var a = await Connect(loginA);
                using var b = await Connect(loginB);
                if (!afterRestart)
                {
                    var createdA = await Command(a, new { action = "createCharacter", name = "A" + suffix, className = "Trojan" }, "CharacterCreated");
                    characterA = createdA.GetProperty("character").GetProperty("id").GetGuid();
                    var createdB = await Command(b, new { action = "createCharacter", name = "B" + suffix, className = "Trojan" }, "CharacterCreated");
                    characterB = createdB.GetProperty("character").GetProperty("id").GetGuid();
                }
                await Command(a, new { action = "selectCharacter", characterId = characterA }, "CharacterSelected");
                await Command(b, new { action = "selectCharacter", characterId = characterB }, "CharacterSelected");
                var enteredA = await Command(a, new { action = "enterWorld" }, "WorldEntered");
                var enteredB = await Command(b, new { action = "enterWorld" }, "WorldEntered");
                Position(enteredA, afterRestart ? GmtestMaps.TrainingAnnex : GmtestMaps.TrainingGround, afterRestart ? 8 : 5, afterRestart ? 8 : 5);
                Position(enteredB, GmtestMaps.TrainingGround, 5, 5);
                Sees(enteredB, characterA, !afterRestart);
                if (!afterRestart)
                {
                    Assert.Equal(GmtestMaps.TrainingAnnex, enteredA.GetProperty("viewport").GetProperty("portal").GetProperty("destinationMapId").GetUInt32());
                    await Command(a, new { action = "testJump", x = 5, y = 4 }, "Error");
                    var arrived = await Command(a, new { action = "move", direction = "north", mapId = 99999, x = 900 }, "WorldMoved");
                    Position(arrived, GmtestMaps.TrainingAnnex, 8, 8);
                    Assert.Empty(arrived.GetProperty("viewport").GetProperty("entities").EnumerateArray());
                    Assert.Equal(GmtestMaps.TrainingGround, arrived.GetProperty("viewport").GetProperty("portal").GetProperty("destinationMapId").GetUInt32());
                    Assert.Equal(new CharacterWorldPosition(GmtestMaps.TrainingAnnex, 8, 8), characters.ReadGmtestPosition(characterA));
                    Sees(await Command(b, new { action = "worldView" }, "WorldView"), characterA, false);
                    await Command(a, new { action = "move", direction = "east" }, "Error");
                    await Command(a, new { action = "testJump", x = 9, y = 8 }, "Error");
                    Assert.Equal(new CharacterWorldPosition(GmtestMaps.TrainingAnnex, 8, 8), characters.ReadGmtestPosition(characterA));
                    Position(await Command(b, new { action = "move", direction = "north" }, "WorldMoved"), GmtestMaps.TrainingAnnex, 8, 8);
                    Sees(await Command(a, new { action = "worldView" }, "WorldView"), characterB, true);
                    Position(await Command(b, new { action = "move", direction = "north" }, "WorldMoved"), GmtestMaps.TrainingGround, 5, 5);
                    Sees(await Command(a, new { action = "worldView" }, "WorldView"), characterB, false);
                    Assert.Equal(new CharacterWorldPosition(GmtestMaps.TrainingGround, 5, 5), characters.ReadGmtestPosition(characterB));
                    server.Kill(entireProcessTree: true);
                    await server.WaitForExitAsync(ct);
                }
                else
                {
                    Sees(enteredA, characterB, false);
                    var returned = await Command(a, new { action = "move", direction = "north" }, "WorldMoved");
                    Position(returned, GmtestMaps.TrainingGround, 5, 5);
                    Sees(returned, characterB, true);
                    Sees(await Command(b, new { action = "worldView" }, "WorldView"), characterA, true);
                    Assert.Equal(new CharacterWorldPosition(GmtestMaps.TrainingGround, 5, 5), characters.ReadGmtestPosition(characterA));
                    await a.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);
                    await b.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);
                }
            }
            finally
            {
                if (!server.HasExited) server.Kill(entireProcessTree: true);
                await server.WaitForExitAsync(CancellationToken.None);
                await Task.WhenAll(output, errors);
            }
        }

        await RunHost(false);
        await RunHost(true);
    }
}
