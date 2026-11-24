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
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed class BrowserLoginHttpTests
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
                Assert.Equal("not-implemented",
                    selected.RootElement.GetProperty("world").GetString());
            }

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
        WebSocketReceiveResult result = await socket.ReceiveAsync(
            new ArraySegment<byte>(buffer), cancellationToken);
        Assert.Equal(WebSocketMessageType.Text, result.MessageType);
        Assert.True(result.EndOfMessage);
        return JsonDocument.Parse(buffer.AsMemory(0, result.Count));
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
