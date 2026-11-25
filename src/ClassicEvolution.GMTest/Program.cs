using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using ClassicEvolution.GMTest;
using ClassicEvolution.Operations;
using ClassicEvolution.Protocol5517;
using ClassicEvolution.Transport;

return await GmTestProgram.RunAsync(args);

internal static class GmTestProgram
{
    private const int DefaultLoginPort = 9958;

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            if (args is ["--help"])
            {
                WriteHelp();
                return 0;
            }
            if (args is ["--preflight-5517-client", var clientDirectory])
                return NativeClientPreflight5517.Run(clientDirectory);

            var (realmPath, loginPort, requestedBindIp) = ParseArguments(args);
            IPAddress bindAddress = InternalGmTestBindPolicy5517.Resolve(requestedBindIp);
            RealmConfiguration realm = RealmConfigurationLoader.Load(realmPath);
            var audit = new JsonLineAuditSink();
            var handler = new LoginObservationSessionHandler(audit);
            var options = new TcpServerOptions
            {
                Backlog = 8,
                MaximumConcurrentConnections = 8,
                MaximumConnectionsPerAddress = 4,
                GracefulShutdownTimeout = TimeSpan.FromSeconds(5),
                IoLimits = new TransportIoLimits
                {
                    MaximumOperationBytes = 4096,
                    MaximumInboundBytes = 4096,
                    MaximumOutboundBytes = 4096,
                    ReceiveTimeout = TimeSpan.FromSeconds(5),
                    SendTimeout = TimeSpan.FromSeconds(2)
                }
            };

            await using var server = new TcpSessionServer(
                new IPEndPoint(bindAddress, loginPort), options, handler, audit);
            await server.StartAsync().ConfigureAwait(false);
            await audit.WriteAsync(new
            {
                occurredAtUtc = DateTimeOffset.UtcNow,
                eventName = "gmtest_5517_probe_started",
                realm = realm.RealmId,
                bindAddress = bindAddress.ToString(),
                loginPort,
                mode = "seed-and-count-only",
                compatibility = "unverified"
            }).ConfigureAwait(false);

            var stopped = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
            ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                stopped.TrySetResult();
            };
            Console.CancelKeyPress += cancelHandler;
            try
            {
                await stopped.Task.ConfigureAwait(false);
            }
            finally
            {
                Console.CancelKeyPress -= cancelHandler;
                await server.StopAsync().ConfigureAwait(false);
            }

            await audit.WriteAsync(new
            {
                occurredAtUtc = DateTimeOffset.UtcNow,
                eventName = "gmtest_5517_probe_stopped",
                acceptedConnections = server.AcceptedConnections,
                rejectedConnections = server.RejectedConnections
            }).ConfigureAwait(false);
            return 0;
        }
        catch (Exception exception) when (exception is IOException
            or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException or SocketException)
        {
            Console.Error.WriteLine($"GMTest probe failed: {exception.Message}");
            return 2;
        }
    }

    private static (string RealmPath, int LoginPort, string? RequestedBindIp) ParseArguments(string[] args)
    {
        string realmPath = Path.Combine(AppContext.BaseDirectory,
            "config", "realms", "gmtest.json");
        int loginPort = DefaultLoginPort;
        string? requestedBindIp = null;
        for (int index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--private-bind-ip" when index + 1 < args.Length
                    && requestedBindIp is null:
                    requestedBindIp = args[++index];
                    break;
                case "--realm-config" when index + 1 < args.Length:
                    realmPath = args[++index];
                    break;
                case "--login-port" when index + 1 < args.Length
                    && int.TryParse(args[++index], out int parsedPort)
                    && parsedPort is >= 1024 and <= 65_535:
                    loginPort = parsedPort;
                    break;
                default:
                    throw new ArgumentException("Unsupported or invalid arguments. Use --help.");
            }
        }
        return (realmPath, loginPort, requestedBindIp);
    }

    private static void WriteHelp()
    {
        Console.WriteLine("Classic Evolution 5517 GMTest evidence probe");
        Console.WriteLine("Binds 127.0.0.1 by default; verified Hyper-V internal link-local is opt-in.");
                Console.WriteLine("Sends the confirmed 1059 seed and counts reply bytes,");
        Console.WriteLine("and never logs packet payloads or credentials. This is not authentication.");
        Console.WriteLine("--realm-config <path>   Strict private GMTest descriptor");
        Console.WriteLine("--login-port <1024..65535>   GMTest observer login port (default 9958)");
        Console.WriteLine("--private-bind-ip <169.254.x.y>  Optional verified Hyper-V internal adapter only; no public bind.");
        Console.WriteLine("--preflight-5517-client <path>  Read-only client fingerprint and signer/network safety gate; never launches client.");
    }
}

internal sealed class JsonLineAuditSink : ILoginObservationAuditSink,
    ITransportSessionAuditSink
{
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public ValueTask AppendAsync(LoginObservationEvent observation,
        CancellationToken cancellationToken = default) => WriteAsync(new
        {
            observation.OccurredAtUtc,
            eventName = "login_observation",
            observation.SessionId,
            observation.RemoteAddress,
            outcome = observation.Outcome.ToString(),
            observation.ObservedByteCount,
            observation.CompletionReason
        }, cancellationToken);

    public ValueTask AppendAsync(TransportSessionEvent sessionEvent,
        CancellationToken cancellationToken = default) => WriteAsync(new
        {
            sessionEvent.OccurredAtUtc,
            eventName = "transport_session",
            sessionEvent.SessionId,
            sessionEvent.RemoteAddress,
            outcome = sessionEvent.Outcome.ToString(),
            sessionEvent.DetailCode
        }, cancellationToken);

    public async ValueTask WriteAsync<T>(T value,
        CancellationToken cancellationToken = default)
    {
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Console.Out.WriteLineAsync(JsonSerializer.Serialize(value))
                .ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }
}
