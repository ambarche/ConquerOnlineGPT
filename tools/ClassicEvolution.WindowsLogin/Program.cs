using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;

namespace ClassicEvolution.WindowsLogin;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 2 || args[0] is not ("--port" or "--probe") ||
            !int.TryParse(args[1], out int port) || port is < 1024 or > 65535)
            return 2;
        ApplicationConfiguration.Initialize();
        using var form = new LoginForm(port, args[0] == "--probe");
        Application.Run(form);
        return form.ProbeExitCode;
    }
}

internal sealed class LoginForm : Form
{
    private readonly TextBox _login = new() { MaxLength = 64, Width = 260 };
    private readonly TextBox _password = new() { MaxLength = 128, UseSystemPasswordChar = true, Width = 260 };
    private readonly Button _connect = new() { Text = "Sign in", AutoSize = true };
    private readonly Button _disconnect = new() { Text = "Disconnect", AutoSize = true, Enabled = false };
    private readonly Label _status = new() { Text = "Enter your GMTest account.", AutoSize = true };
    private readonly Label _character = new() { AutoSize = true };
    private readonly Uri _origin;
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false });
    private readonly CancellationTokenSource _lifetime = new();
    private ClientWebSocket? _socket;
    private bool _busy;
    public int ProbeExitCode { get; private set; }

    public LoginForm(int port, bool probe)
    {
        _origin = new Uri($"http://127.0.0.1:{port}/");
        Text = "Classic Evolution | Private GMTest";
        ClientSize = new Size(460, 310);
        StartPosition = FormStartPosition.CenterScreen;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(20), AutoScroll = true };
        panel.Controls.AddRange([new Label { Text = "Classic Evolution", AutoSize = true,
            Font = new Font(Font, FontStyle.Bold) }, new Label { Text = "Account", AutoSize = true }, _login,
            new Label { Text = "Password", AutoSize = true }, _password, _connect, _disconnect, _status, _character,
            new Label { Text = "Native Windows login prototype. No original-client protocol.", AutoSize = true }]);
        Controls.Add(panel);
        AcceptButton = _connect;
        _connect.Click += async (_, _) => await ConnectAsync();
        _disconnect.Click += (_, _) => ResetSession("Disconnected.");
        if (probe) { ProbeExitCode = 2; Shown += async (_, _) => await ProbeAsync(); }
    }

    private async Task ConnectAsync()
    {
        if (_busy || _socket is not null) return;
        _busy = true; _connect.Enabled = false; _status.Text = "Signing in...";
        string password = _password.Text;
        _password.Clear();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(12));
        ClientWebSocket? pending = null;
        try
        {
            using var response = await _http.PostAsJsonAsync(new Uri(_origin, "api/login"),
                new { login = _login.Text, password }, deadline.Token);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            { _status.Text = "Invalid username or password."; return; }
            if (!response.IsSuccessStatusCode) { _status.Text = "Sign in unavailable."; return; }
            using var login = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
            string ticket = login.RootElement.GetProperty("handoffToken").GetString()
                ?? throw new InvalidDataException("Missing ticket.");
            if (ticket.Length is 0 or > 256) throw new InvalidDataException("Invalid ticket.");
            pending = new ClientWebSocket();
            pending.Options.Proxy = null;
            pending.Options.SetRequestHeader("Origin", _origin.GetLeftPart(UriPartial.Authority));
            await pending.ConnectAsync(new UriBuilder(_origin) { Scheme = "ws", Path = "/session" }.Uri, deadline.Token);
            await SendAsync(pending, new { handoffToken = ticket }, deadline.Token);
            using (var ready = await ReceiveAsync(pending, deadline.Token))
                if (Status(ready) != "Connected") throw new InvalidDataException("Session refused.");
            await SendAsync(pending, new { action = "listCharacters" }, deadline.Token);
            using var list = await ReceiveAsync(pending, deadline.Token);
            if (Status(list) != "CharacterList") throw new InvalidDataException("Character list refused.");
            var character = list.RootElement.GetProperty("character");
            _character.Text = character.ValueKind == JsonValueKind.Null ? "No character yet."
                : "Character: " + character.GetProperty("name").GetString();
            _socket = pending; pending = null;
            _disconnect.Enabled = true;
            _status.Text = "Connected to GMTest.";
        }
        catch (Exception ex) when (ex is HttpRequestException or WebSocketException or OperationCanceledException
            or JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException)
        { if (!IsDisposed && !_lifetime.IsCancellationRequested) _status.Text = "Connection unavailable."; }
        finally { pending?.Dispose(); _busy = false; if (!IsDisposed) _connect.Enabled = _socket is null; }
    }

    private void ResetSession(string message)
    {
        _socket?.Dispose(); _socket = null;
        _disconnect.Enabled = false; _connect.Enabled = !_busy;
        _character.Text = ""; _status.Text = message;
    }

    private async Task ProbeAsync()
    {
        string? output = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_OUTPUT");
        try
        {
            _login.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_LOGIN")
                ?? throw new InvalidOperationException();
            _password.Text = "intentionally-invalid-test-password";
            _connect.PerformClick();
            await UntilAsync("Invalid username or password.");
            if (_password.Text.Length != 0 || _disconnect.Enabled) throw new InvalidOperationException();
            _password.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD")
                ?? throw new InvalidOperationException();
            _connect.PerformClick();
            await UntilAsync("Connected to GMTest.");
            if (_character.Text != "No character yet." || !_disconnect.Enabled || _password.Text.Length != 0)
                throw new InvalidOperationException();
            _disconnect.PerformClick();
            await UntilAsync("Disconnected.");
            if (!_connect.Enabled || _disconnect.Enabled) throw new InvalidOperationException();
            if (output is null) throw new InvalidOperationException();
            File.WriteAllText(output, JsonSerializer.Serialize(new { status = "PASS", nativeWinForms = true,
                invalidLoginRejected = true, validLogin = true, handoffAccepted = true, characterList = true,
                passwordCleared = true, disconnect = true }));
            ProbeExitCode = 0;
        }
        catch (Exception ex) { if (output is not null) File.WriteAllText(output,
            JsonSerializer.Serialize(new { status = "FAIL", errorType = ex.GetType().Name, stage = _status.Text })); }
        finally { Close(); }
    }

    private async Task UntilAsync(string expected)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (_status.Text != expected) await Task.Delay(40, deadline.Token);
    }

    private static string? Status(JsonDocument document) => document.RootElement.GetProperty("status").GetString();
    private static async Task SendAsync(ClientWebSocket socket, object message, CancellationToken token)
        => await socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(message)),
            WebSocketMessageType.Text, true, token);

    private static async Task<JsonDocument> ReceiveAsync(ClientWebSocket socket, CancellationToken token)
    {
        using var data = new MemoryStream();
        byte[] buffer = new byte[4096];
        while (true)
        {
            var chunk = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
            if (chunk.MessageType != WebSocketMessageType.Text || data.Length + chunk.Count > 16384)
                throw new InvalidDataException("Unexpected response.");
            data.Write(buffer, 0, chunk.Count);
            if (chunk.EndOfMessage) return JsonDocument.Parse(data.ToArray());
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _lifetime.Cancel(); _socket?.Dispose(); _http.Dispose();
        base.OnFormClosing(e);
    }
}
