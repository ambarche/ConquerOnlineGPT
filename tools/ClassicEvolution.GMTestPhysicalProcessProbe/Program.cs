using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using ClassicEvolution.Accounts;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        try
        {
            if (args.Length != 3)
                throw new InvalidOperationException(
                    "Expected server DLL, 5517 client root, and server source root.");
            string connection = Environment.GetEnvironmentVariable(
                "CLASSIC_EVOLUTION_GMTEST_DATABASE")
                ?? throw new InvalidOperationException("Private GMTest PostgreSQL is required.");
            string login = "physical" + Guid.NewGuid().ToString("N")[..12];
            string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
            string characterName = "W" + Guid.NewGuid().ToString("N")[..12];

            await using (var accounts = await PostgresAccountStore.OpenAsync(
                connection, "gmtest"))
            {
                await accounts.CreateAsync(login, new Pbkdf2PasswordHasher().Hash(password));
            }

            int browserPort = FindPort();
            int serverPort = FindPort();
            if (browserPort == serverPort)
                serverPort = FindPort();

            var start = new ProcessStartInfo
            {
                FileName = Environment.GetEnvironmentVariable("PHYSICAL_GMTEST_DOTNET")
                    ?? throw new InvalidOperationException("Expected local dotnet host."),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (string argument in new[]
            {
                args[0], "--run", "--listen-port", serverPort.ToString(),
                "--browser-login-port", browserPort.ToString(),
                "--server-config", Path.Combine(args[2], "config", "server.json"),
                "--realm-config", Path.Combine(args[2], "config", "realms", "gmtest.json"),
                "--gmtest-5517-client-root", args[1]
            })
                start.ArgumentList.Add(argument);

            using var child = new Process { StartInfo = start };
            string? childError = null;
            child.ErrorDataReceived += (_, line) =>
            {
                if (!string.IsNullOrEmpty(line.Data))
                    childError = line.Data[..Math.Min(line.Data.Length, 300)];
            };
            if (!child.Start()) throw new InvalidOperationException("Server process could not start.");
            child.BeginOutputReadLine();
            child.BeginErrorReadLine();
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(50));
                using var http = new HttpClient
                {
                    BaseAddress = new Uri($"http://127.0.0.1:{browserPort}/"),
                    Timeout = TimeSpan.FromSeconds(5)
                };

                bool ready = false;
                for (int trial = 0; trial < 100 && !ready; trial++)
                {
                    if (child.HasExited)
                        throw new InvalidOperationException("Server exited before accepting login. " + childError);
                    try
                    {
                        using var request = await http.GetAsync("login", timeout.Token);
                        ready = request.StatusCode == HttpStatusCode.OK;
                    }
                    catch (HttpRequestException) { }
                    await Task.Delay(100, timeout.Token);
                }
                Require(ready, "Server login endpoint never became available.");

                using var response = await http.PostAsJsonAsync(
                    "api/login", new { login, password }, timeout.Token);
                Require(response.StatusCode == HttpStatusCode.OK, "Account login was rejected.");
                using var loginDoc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
                string ticket = loginDoc.RootElement.GetProperty("handoffToken").GetString()!;
                Require(!string.IsNullOrWhiteSpace(ticket), "Missing authenticated handoff.");

                using var socket = new ClientWebSocket();
                socket.Options.SetRequestHeader("Origin", $"http://127.0.0.1:{browserPort}");
                await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{browserPort}/session"), timeout.Token);
                await Send(socket, new { handoffToken = ticket }, timeout.Token);
                using (var connected = await Receive(socket, timeout.Token))
                    Require(Status(connected) == "Connected", "WebSocket handoff failed.");

                await Send(socket, new
                {
                    action = "createCharacter", name = characterName, className = "Trojan"
                }, timeout.Token);
                Guid characterId;
                using (var created = await Receive(socket, timeout.Token))
                {
                    Require(Status(created) == "CharacterCreated", "Character creation failed.");
                    characterId = created.RootElement.GetProperty("character")
                        .GetProperty("id").GetGuid();
                }
                await Send(socket, new { action = "selectCharacter", characterId }, timeout.Token);
                using (var selected = await Receive(socket, timeout.Token))
                    Require(Status(selected) == "CharacterSelected", "Character selection failed.");

                await Send(socket, new { action = "enterWorld" }, timeout.Token);
                using (var entered = await Receive(socket, timeout.Token))
                {
                    Require(Status(entered) == "WorldEntered", "World Entry failed.");
                    var data = entered.RootElement;
                    Require(data.GetProperty("mapId").GetUInt32() == 1002,
                        "Unexpected world map ID.");
                    Require(data.GetProperty("x").GetInt32() == 430 &&
                            data.GetProperty("y").GetInt32() == 380,
                        "Unexpected Twin City portal coordinates.");
                    Require(data.GetProperty("scene").GetString() == "Twin City",
                        "Unexpected world scene.");
                    Require(data.GetProperty("mode").GetString() == "static-twin-city-gmtest",
                        "Unexpected gameplay mode.");
                }

                await Send(socket, new { action = "enterWorld" }, timeout.Token);
                using (var repeated = await Receive(socket, timeout.Token))
                    Require(Status(repeated) == "WorldEntered", "Idempotent entry failed.");

                await Send(socket, new { action = "leaveWorld" }, timeout.Token);
                using (var left = await Receive(socket, timeout.Token))
                    Require(Status(left) == "WorldLeft", "World leave failed.");

                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure,
                    "Physical GMTest complete", timeout.Token);

                Console.WriteLine(JsonSerializer.Serialize(new {
                    status = "PASS",
                    evidenceType = "Windows real process + PostgreSQL + HTTP + WebSocket + physical 5517 map files",
                    mapId = 1002, x = 430, y = 380,
                    entryMode = "static-twin-city-gmtest",
                    accountLogin = "PASS",
                    characterCreateSelect = "PASS",
                    worldEntered = "PASS",
                    repeatWorldEntry = "PASS",
                    worldLeft = "PASS",
                    nativeWindowsClient = "NOT TESTED",
                    playerMovement = "NOT IMPLEMENTED"
                }));
                return 0;
            }
            finally
            {
                if (!child.HasExited)
                {
                    child.Kill(entireProcessTree: true);
                    child.WaitForExit(5000);
                }
            }
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Physical GMTest probe FAILED: " + error.GetType().Name +
                ": " + error.Message);
            return 2;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static string? Status(JsonDocument document) =>
        document.RootElement.GetProperty("status").GetString();

    private static async Task Send(ClientWebSocket socket, object value,
        CancellationToken token)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(value);
        await socket.SendAsync(new ArraySegment<byte>(body),
            WebSocketMessageType.Text, true, token);
    }

    private static async Task<JsonDocument> Receive(ClientWebSocket socket,
        CancellationToken token)
    {
        using var data = new MemoryStream();
        byte[] buffer = new byte[4096];
        while (true)
        {
            var received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
            Require(received.MessageType == WebSocketMessageType.Text,
                "Unexpected non-text WebSocket message.");
            data.Write(buffer, 0, received.Count);
            Require(data.Length <= 16384, "Response exceeds GMTest maximum.");
            if (received.EndOfMessage) break;
        }
        data.Position = 0;
        return await JsonDocument.ParseAsync(data, cancellationToken: token);
    }

    private static int FindPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
