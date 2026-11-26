using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
using ClassicEvolution.Characters;
using ClassicEvolution.Gameplay;
using ClassicEvolution.Handoff;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using Xunit;

namespace ClassicEvolution.Accounts.Tests;

public sealed partial class BrowserLoginHttpTests
{
    [Theory]
    [InlineData(PlayableClass.WaterTaoist)]
    [InlineData(PlayableClass.FireTaoist)]
    [Trait("Category", "RealDatabase")]
    public async Task TaoistTrainingSpecializesOnceAtLevel40WithDurableProgress(PlayableClass chosen)
    {
        string connection = Environment.GetEnvironmentVariable("CLASSIC_EVOLUTION_GMTEST_DATABASE")
            ?? throw new InvalidOperationException("Real test PostgreSQL required.");
        string suffix = Guid.NewGuid().ToString("N")[..12];
        string login = "taoist-" + suffix, password = Guid.NewGuid().ToString("N");
        var hasher = new Pbkdf2PasswordHasher();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = deadline.Token;
        await using var accounts = await PostgresAccountStore.OpenAsync(connection, "gmtest", ct);
        string owner = await accounts.CreateAsync(login, hasher.Hash(password), ct);
        string other = await accounts.CreateAsync("taoist-other-" + suffix, hasher.Hash(Guid.NewGuid().ToString("N")), ct);
        await using var characters = await PostgresCharacterStore.OpenAsync(connection, "gmtest", ct);
        var handoff = new HandoffTicketStore();
        var auth = new AuthenticationService(accounts, hasher, new RecordingAuditSink(), handoff, hasher.Hash(Guid.NewGuid().ToString("N")));
        int port = FindAvailablePort();
        await using var host = await BrowserLoginHost.StartAsync(port, auth, handoff, characters,
            cancellationToken: ct, enableTaoistTraining: true);
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
        using var loggedIn = await http.PostAsJsonAsync("/api/login", new { login, password }, ct);
        Assert.Equal(HttpStatusCode.OK, loggedIn.StatusCode);
        using var ticket = JsonDocument.Parse(await loggedIn.Content.ReadAsStringAsync(ct));
        using var socket = await ConnectSocketAsync(port, ct);
        await SendTokenAsync(socket, ticket.RootElement.GetProperty("handoffToken").GetString()!, ct);
        using var connected = await ReceiveJsonAsync(socket, ct);
        Assert.Equal("Connected", connected.RootElement.GetProperty("status").GetString());
        Assert.True(connected.RootElement.GetProperty("taoistTrainingEnabled").GetBoolean());
        async Task<JsonElement> Command(object request, string expected)
        {
            await SendJsonAsync(socket, request, ct);
            using var response = await ReceiveJsonAsync(socket, ct);
            Assert.Equal(expected, response.RootElement.GetProperty("status").GetString());
            return response.RootElement.Clone();
        }
        string name = "T" + suffix;
        await Command(new { action = "createCharacter", name, className = "WaterTaoist" }, "Error");
        await Command(new { action = "createCharacter", name, className = "FireTaoist" }, "Error");
        var created = (await Command(new { action = "createCharacter", name, className = "Taoist" }, "CharacterCreated")).GetProperty("character");
        Assert.True(created.GetProperty("taoistTraining").GetBoolean());
        Assert.Equal(-1, created.GetProperty("class").GetInt32());
        Guid id = created.GetProperty("id").GetGuid();
        var choice = new { action = "specializeTaoist", chosenClass = chosen.ToString() };
        await Command(choice, "Error");
        await Command(new { action = "selectCharacter", characterId = id }, "CharacterSelected");
        await Command(choice, "Error");
        long[] thresholds = Enumerable.Repeat(10L, 129).ToArray();
        Assert.Equal((39, 9L), characters.TryAwardGmtestProgress(Guid.NewGuid(), id, 389, thresholds)!.Value);
        await Command(choice, "Error");
        Assert.Equal((40, 0L), characters.TryAwardGmtestProgress(Guid.NewGuid(), id, 1, thresholds)!.Value);
        Assert.Null(await characters.TrySpecializeTaoistAsync(other, id, chosen, ct));
        await Command(new { action = "specializeTaoist", chosenClass = "Ninja" }, "Error");
        await Command(new { action = "rebornEligibility" }, "RebornDenied");
        await Command(new { action = "enterWorld" }, "WorldEntered");
        await Command(choice, "Error");
        await Command(new { action = "leaveWorld" }, "WorldLeft");
        var specialized = (await Command(choice, "TaoistSpecialized")).GetProperty("character");
        Assert.False(specialized.GetProperty("taoistTraining").GetBoolean());
        Assert.Equal((int)chosen, specialized.GetProperty("class").GetInt32());
        Assert.Equal(40, specialized.GetProperty("level").GetInt32());
        await Command(choice, "Error");
        await using var reopened = await PostgresCharacterStore.OpenAsync(connection, "gmtest", ct);
        var saved = (await reopened.SelectAsync(owner, id, ct))!;
        Assert.Equal((id, chosen, 40, 0L, 0, false),
            (saved.Id, saved.Class, saved.Level, saved.Experience, saved.CompletedRebirths, saved.IsTaoistTraining));
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "fixture complete", ct);
    }
}
