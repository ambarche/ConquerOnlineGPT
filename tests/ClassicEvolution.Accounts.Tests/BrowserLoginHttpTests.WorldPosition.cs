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
    public async Task WalkingAndJumpingResumeAtLastAcceptedTileAcrossHostRestart()
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix = Guid.NewGuid().ToString("N")[..12];
        string login = "position-" + suffix;
        string password = Guid.NewGuid().ToString("N");
        var hasher = new Pbkdf2PasswordHasher();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct = deadline.Token;
        await using (var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest", ct))
            await accounts.CreateAsync(login, hasher.Hash(password), ct);
        Guid characterId = Guid.Empty, itemId = Guid.Empty;

        async Task<JsonElement> Command(ClientWebSocket socket, object request, string expected)
        {
            await SendJsonAsync(socket, request, ct);
            using var response = await ReceiveJsonAsync(socket, ct);
            Assert.Equal(expected, response.RootElement.GetProperty("status").GetString());
            return response.RootElement.Clone();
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
                WorkingDirectory = Path.GetTempPath(),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            // CI supplies the extracted, manifest-verified publish output.
            // Local development retains the existing source-build test path.
            string? packaged = Environment.GetEnvironmentVariable("CCE_GMTEST_PACKAGE_SERVER");
            string serverAssembly = packaged is null ? typeof(BrowserLoginHost).Assembly.Location
                : Path.GetFullPath(packaged);
            Assert.True(File.Exists(serverAssembly), "Selected GMTest server DLL does not exist.");
            if (packaged is not null)
            {
                Assert.NotEqual(Path.GetFullPath(typeof(BrowserLoginHost).Assembly.Location), serverAssembly);
                string directory = Path.GetDirectoryName(serverAssembly)!;
                Assert.True(File.Exists(Path.Combine(directory, "config", "server.json")));
                Assert.True(File.Exists(Path.Combine(directory, "config", "realms", "gmtest.json")));
            }
            foreach (string arg in new[] { serverAssembly, "--run",
                "--listen-port", transportPort.ToString(), "--browser-login-port", port.ToString() })
                start.ArgumentList.Add(arg);
            foreach (var (name, value) in new (string, string)[]
            {
                ("TRAINING_MAP", "1"), ("PERSIST_POSITION", "1"), ("JUMP_RADIUS", "3"),
                ("JUMP_COOLDOWN_MS", "60000"), ("TEST_ENTITIES", "1"), ("TEST_COMBAT", "1"),
                ("KILL_EXP", "7"), ("LEVEL_THRESHOLDS", "5"), ("DROP_TOKEN", "1"),
                ("INVENTORY_SLOTS", "2"), ("KILL_SILVER", "11"), ("EQUIPMENT", "1"),
                ("WAREHOUSE_SLOTS", "2"), ("TRADE", "1"), ("REBORN", "1"),
                ("NPC_REBORN", "1"), ("REBORN_EQUIPMENT_SLOTS", "2")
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
                    try
                    {
                        using var page = await http.GetAsync("/login", ct);
                        ready = page.IsSuccessStatusCode;
                        if (ready)
                        {
                            string html = await page.Content.ReadAsStringAsync(ct);
                            int jumpControl = html.IndexOf("id=\"jump-target\"", StringComparison.Ordinal);
                            int debugMovement = html.IndexOf("id=\"movement\"", StringComparison.Ordinal);
                            Assert.True(jumpControl >= 0 && jumpControl < debugMovement);
                            break;
                        }
                    }
                    catch (HttpRequestException) { }
                    await Task.Delay(100, ct);
                }
                Assert.True(ready, server.HasExited ? $"Server exited ({server.ExitCode})." : "GMTest host not ready.");
                await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest", ct);
                using var loginResponse = await http.PostAsJsonAsync("/api/login", new { login, password }, ct);
                Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
                using var token = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync(ct));
                using var socket = await ConnectSocketAsync(port, ct);
                await SendTokenAsync(socket, token.RootElement.GetProperty("handoffToken").GetString()!, ct);
                using (var connected = await ReceiveJsonAsync(socket, ct))
                    Assert.Equal("Connected", connected.RootElement.GetProperty("status").GetString());
                if (!afterRestart)
                {
                    var character = await Command(socket,
                        new { action = "createCharacter", name = "P" + suffix, className = "Trojan" }, "CharacterCreated");
                    characterId = character.GetProperty("character").GetProperty("id").GetGuid();
                }
                await Command(socket, new { action = "selectCharacter", characterId }, "CharacterSelected");
                var entered = await Command(socket, new { action = "enterWorld" }, "WorldEntered");
                Assert.Equal(GmtestMaps.TrainingGround, entered.GetProperty("mapId").GetUInt32());
                Assert.Equal(afterRestart ? 7 : 5, entered.GetProperty("x").GetInt32());
                Assert.Equal(5, entered.GetProperty("y").GetInt32());
                if (!afterRestart)
                {
                    await Command(socket, new { action = "move", direction = "south", x = 900 }, "WorldMoved");
                    var walked = new CharacterWorldPosition(GmtestMaps.TrainingGround, 5, 6);
                    Assert.Equal(walked, characters.ReadGmtestPosition(characterId));
                    await Command(socket, new { action = "attackMonster", entityId = 2 }, "MonsterHit");
                    await Command(socket, new { action = "attackMonster", entityId = 2 }, "MonsterHit");
                    var kill = await Command(socket, new { action = "attackMonster", entityId = 2 }, "MonsterHit");
                    Assert.Equal(2, kill.GetProperty("level").GetInt32());
                    Assert.Equal(2, kill.GetProperty("totalExperience").GetInt64());
                    Assert.Equal(11, kill.GetProperty("silver").GetInt64());
                    itemId = kill.GetProperty("drop").GetProperty("id").GetGuid();
                    await Command(socket, new { action = "pickupItem", itemId }, "ItemPickedUp");
                    await Command(socket, new { action = "equipItem", itemId, revision = 0 }, "ItemEquipped");
                    await Command(socket, new { action = "testJump", x = 12, y = 6 }, "Error");
                    Assert.Equal(walked, characters.ReadGmtestPosition(characterId));
                    await Command(socket, new { action = "testJump", x = 7, y = 5 }, "WorldJumped");
                    await Command(socket, new { action = "testJump", x = 5, y = 6 }, "Error");
                    Assert.Equal(new CharacterWorldPosition(GmtestMaps.TrainingGround, 7, 5), characters.ReadGmtestPosition(characterId));
                    // End the first process before the socket releases the lease.
                    server.Kill(entireProcessTree: true);
                    await server.WaitForExitAsync(ct);
                }
                else
                {
                    Assert.Equal(2, entered.GetProperty("character").GetProperty("level").GetInt32());
                    var equipped = await Command(socket, new { action = "listEquipment" }, "Equipment");
                    Assert.Equal(itemId, Assert.Single(equipped.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
                    var silver = await Command(socket, new { action = "readSilver" }, "SilverBalance");
                    Assert.Equal(11, silver.GetProperty("silver").GetInt64());
                }
                if (afterRestart)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);
                    await VerifyTrainingGroundInBrowser(port, login, password, ct);
                    if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN")))
                        Assert.Equal(new CharacterWorldPosition(GmtestMaps.TrainingGround, 8, 5),
                            characters.ReadGmtestPosition(characterId));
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

    private static async Task VerifyTrainingGroundInBrowser(int port, string login, string password,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GMTEST_CHROME_BIN"))) return;
        var start = new ProcessStartInfo("node")
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
        };
        string workspace = Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")
            ?? throw new InvalidOperationException("Browser probe workspace required.");
        start.ArgumentList.Add(Path.Combine(workspace, "tests", "ClassicEvolution.Accounts.Tests", "npc-browser-probe.cjs"));
        start.Environment["CQ_TRAINING_URL"] = $"http://127.0.0.1:{port}/login";
        start.Environment["CQ_TRAINING_LOGIN"] = login;
        start.Environment["CQ_TRAINING_PASSWORD"] = password;
        using var browser = Process.Start(start) ?? throw new InvalidOperationException("Browser probe did not start.");
        var output = browser.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = browser.StandardError.ReadToEndAsync(cancellationToken);
        try { await browser.WaitForExitAsync(cancellationToken); }
        finally { if (!browser.HasExited) browser.Kill(entireProcessTree: true); }
        Assert.True(browser.ExitCode == 0, "Training Ground browser probe failed: " + await errors);
        Assert.Contains("TRAINING_JUMP_CHROME_PASS", await output);
    }
}
