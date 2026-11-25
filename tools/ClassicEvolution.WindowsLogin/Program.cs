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
    private readonly TextBox _name = new() { MaxLength = 16, Width = 200 };
    private readonly ComboBox _class = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly Button _create = new() { Text = "Create Character", AutoSize = true };
    private readonly Button _select = new() { Text = "Select Character", AutoSize = true };
    private readonly Button _enter = new() { Text = "Enter World", AutoSize = true };
    private readonly Button _leave = new() { Text = "Leave World", AutoSize = true };
    private readonly Label _scene = new() { AutoSize = true };
    private Guid? _characterId;
    private bool _selected, _inWorld;
    private static readonly string[] Classes = ["Trojan", "Warrior", "Archer", "WaterTaoist", "FireTaoist", "Ninja"];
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
        ClientSize = new Size(500, 590);
        StartPosition = FormStartPosition.CenterScreen;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(20), AutoScroll = true };
        panel.Controls.AddRange([new Label { Text = "Classic Evolution", AutoSize = true,
            Font = new Font(Font, FontStyle.Bold) }, new Label { Text = "Account", AutoSize = true }, _login,
            new Label { Text = "Password", AutoSize = true }, _password, _connect, _disconnect, _status, _character,
            new Label { Text = "Character name", AutoSize = true }, _name,
            new Label { Text = "Class", AutoSize = true }, _class, _create, _select, _enter, _leave, _scene,
            new Label { Text = "GMTest Windows prototype. No original-client protocol.", AutoSize = true }]);
        _class.Items.AddRange(Classes); _class.SelectedIndex = 0;
        _create.Click += async (_, _) => await CommandAsync("createCharacter", new { action = "createCharacter", name = _name.Text, className = _class.SelectedItem as string });
        _select.Click += async (_, _) => await CommandAsync("selectCharacter", new { action = "selectCharacter", characterId = _characterId });
        _enter.Click += async (_, _) => await CommandAsync("enterWorld", new { action = "enterWorld" });
        _leave.Click += async (_, _) => await CommandAsync("leaveWorld", new { action = "leaveWorld" });
        UpdateControls();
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
            ShowCharacter(character);
            _socket = pending; pending = null;
            _disconnect.Enabled = true;
            _status.Text = "Connected to GMTest.";
        }
        catch (Exception ex) when (ex is HttpRequestException or WebSocketException or OperationCanceledException
            or JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException)
        { if (!IsDisposed && !_lifetime.IsCancellationRequested) _status.Text = "Connection unavailable."; }
        finally { pending?.Dispose(); _busy = false; if (!IsDisposed) UpdateControls(); }
    }

    private void ResetSession(string message)
    {
        _socket?.Dispose(); _socket = null;
        _disconnect.Enabled = false; _connect.Enabled = !_busy;
        _characterId = null; _selected = false; _inWorld = false;
        _scene.Text = ""; _character.Text = ""; _status.Text = message; UpdateControls();
    }

    private void ShowCharacter(JsonElement value)
    {
        _characterId = null;
        if (value.ValueKind == JsonValueKind.Null) { _character.Text = "No character yet."; return; }
        _characterId = value.GetProperty("id").GetGuid();
        int kind = value.GetProperty("class").GetInt32();
        if (kind < 0 || kind >= Classes.Length) throw new InvalidDataException("Invalid character class.");
        _character.Text = "Character: " + value.GetProperty("name").GetString() + " — " +
            Classes[kind] + " — Level " + value.GetProperty("level").GetInt32();
    }

    private void UpdateControls()
    {
        bool connected = _socket is not null && !_busy;
        _connect.Enabled = _socket is null && !_busy;
        _disconnect.Enabled = connected;
        _name.Enabled = _class.Enabled = _create.Enabled = connected && _characterId is null;
        _select.Enabled = connected && _characterId.HasValue && !_selected && !_inWorld;
        _enter.Enabled = connected && _selected && !_inWorld;
        _leave.Enabled = connected && _inWorld;
    }

    private async Task CommandAsync(string action, object command)
    {
        if (_busy || _socket is not { } socket) return;
        _busy = true; UpdateControls();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            await SendAsync(socket, command, deadline.Token);
            using var reply = await ReceiveAsync(socket, deadline.Token);
            var value = reply.RootElement;
            string? status = Status(reply);
            if (status == "Error")
            {
                _status.Text = value.GetProperty("message").GetString() ?? "Request denied.";
                return;
            }
            switch (action, status)
            {
                case ("createCharacter", "CharacterCreated"):
                    ShowCharacter(value.GetProperty("character")); _status.Text = "Character created."; break;
                case ("selectCharacter", "CharacterSelected"):
                    ShowCharacter(value.GetProperty("character")); _selected = true; _status.Text = "Character selected."; break;
                case ("enterWorld", "WorldEntered"):
                    ShowCharacter(value.GetProperty("character"));
                    _scene.Text = value.GetProperty("scene").GetString() + " (" + value.GetProperty("x").GetInt32() +
                        ", " + value.GetProperty("y").GetInt32() + ") — Map " + value.GetProperty("mapId").GetUInt32();
                    _inWorld = true; _status.Text = "Entered GMTest world."; break;
                case ("leaveWorld", "WorldLeft"):
                    _inWorld = false; _scene.Text = ""; _status.Text = "Left GMTest world."; break;
                default: throw new InvalidDataException("Unexpected response.");
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or JsonException
            or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException)
        { if (!IsDisposed && !_lifetime.IsCancellationRequested) ResetSession("Connection unavailable."); }
        finally { _busy = false; if (!IsDisposed) UpdateControls(); }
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
            _name.Text = "N" + Guid.NewGuid().ToString("N")[..12];
            _class.SelectedItem = "Ninja";
            _create.PerformClick();
            await UntilAsync("Character created.");
            Guid created = _characterId ?? throw new InvalidOperationException();
            string description = _character.Text;
            if (!description.Contains("Ninja") || !_select.Enabled || _enter.Enabled) throw new InvalidOperationException();
            _select.PerformClick();
            await UntilAsync("Character selected.");
            _enter.PerformClick();
            await UntilAsync("Entered GMTest world.");
            if (!_leave.Enabled || _enter.Enabled || _scene.Text.Length == 0) throw new InvalidOperationException();
            _leave.PerformClick();
            await UntilAsync("Left GMTest world.");
            if (_scene.Text.Length != 0 || !_enter.Enabled) throw new InvalidOperationException();
            _disconnect.PerformClick();
            await UntilAsync("Disconnected.");
            _password.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
            _connect.PerformClick();
            await UntilAsync("Connected to GMTest.");
            if (_characterId != created || _character.Text != description || !_select.Enabled) throw new InvalidOperationException();
            _select.PerformClick();
            await UntilAsync("Character selected.");
            _enter.PerformClick();
            await UntilAsync("Entered GMTest world.");
            _leave.PerformClick();
            await UntilAsync("Left GMTest world.");
            _disconnect.PerformClick();
            await UntilAsync("Disconnected.");
            if (!_connect.Enabled || _disconnect.Enabled) throw new InvalidOperationException();
            if (output is null) throw new InvalidOperationException();
            File.WriteAllText(output, JsonSerializer.Serialize(new { status = "PASS", nativeWinForms = true,
                invalidLoginRejected = true, validLogin = true, handoffAccepted = true, characterList = true,
                passwordCleared = true, disconnect = true, characterCreate = true, characterSelect = true,
                worldEntry = true, worldLeave = true, reconnectSameCharacter = true }));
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
