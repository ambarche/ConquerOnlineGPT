using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using ClassicEvolution.Accounts;
using ClassicEvolution.Authentication;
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
        await using BrowserLoginHost host = await BrowserLoginHost.StartAsync(port, service);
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
