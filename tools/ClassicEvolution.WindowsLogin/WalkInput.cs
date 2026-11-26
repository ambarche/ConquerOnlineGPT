using System.Text.Json;

namespace ClassicEvolution.WindowsLogin;

// The controls only select an adjacent destination. The existing server remains
// the sole authority for walk legality, position and collision.
internal abstract class WalkInputView : Control
{
    protected WalkInputView()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Focus();
        base.OnMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    // Exercise the same WinForms event path without moving the owner's mouse.
    internal void ProbeClick(Point point, MouseButtons button = MouseButtons.Left) =>
        OnMouseClick(new MouseEventArgs(button, 1, point.X, point.Y, 0));
    internal void ProbeKey(Keys key) => OnKeyDown(new KeyEventArgs(key));
}

internal sealed partial class LoginForm
{
    private static readonly string[] WalkDirections = ["north", "south", "west", "east"];

    private void BindWalkInput()
    {
        _map.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && _map.Visible && _map.HasView)
                WalkFromPointer(e.Location, false);
        };
        _terrain.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && _terrain.Visible && _terrain.CanPresent)
                WalkFromPointer(e.Location, true);
        };
        void Key(object? sender, KeyEventArgs e)
        {
            string? direction = e.KeyData switch
            {
                Keys.Up => "north", Keys.Down => "south",
                Keys.Left => "west", Keys.Right => "east", _ => null
            };
            if (direction is not null) WalkFromInput(direction);
        }
        _map.KeyDown += Key;
        _terrain.KeyDown += Key;
    }

    private void WalkFromInput(string direction)
    {
        if (_inWorld && _movementEnabled && !_busy && _map.HasView &&
            _moves.TryGetValue(direction, out var button) && button.Enabled)
            button.PerformClick();
    }

    private void WalkFromPointer(Point click, bool terrain)
    {
        if (!_inWorld || !_movementEnabled || _busy || !_map.HasView) return;
        foreach (string direction in WalkDirections)
        {
            Point target = CollisionView.Step(_map.Player, direction);
            Point center = terrain ? TerrainView.Project(target) : _map.CellCenter(target);
            // One diamond (isometric preview) or one square (collision grid).
            bool hit = terrain
                ? Math.Abs(click.X-center.X)*8 + Math.Abs(click.Y-center.Y)*16 < 128
                : Math.Abs(click.X-center.X)<10 && Math.Abs(click.Y-center.Y)<10;
            if (hit) { WalkFromInput(direction); return; }
        }
    }

    private async Task ProbeWalkInputAsync(string? output)
    {
        async Task Click(Button button, string expected)
        {
            _status.Text = "Working...";
            button.PerformClick();
            await UntilAsync(expected);
        }
        async Task Ready()
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            while (_busy) await Task.Delay(20, deadline.Token);
        }
        _login.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_LOGIN") ?? throw new InvalidOperationException();
        _password.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
        await Click(_connect, "Connected to GMTest.");
        if (!_characterId.HasValue) throw new InvalidDataException("Existing isolated character required.");
        await Click(_select, "Character selected.");
        await Click(_enter, "Entered GMTest world.");
        if (_map.MapId != 1002 || !_movementEnabled || !_map.HasView) throw new InvalidDataException("Map fixture missing.");
        Point start = _map.Player;
        string direction = WalkDirections.First(d => _map.TileAt(CollisionView.Step(start,d))=='.');
        Point target = CollisionView.Step(start,direction);
        _collisionOnly.Checked = true;
        _status.Text = "Pointer pending";
        _map.ProbeClick(_map.CellCenter(start));
        _map.ProbeClick(_map.CellCenter(target), MouseButtons.Right);
        await Task.Delay(100);
        if (_busy || _map.Player != start || _status.Text != "Pointer pending") throw new InvalidDataException("Ignored input moved.");
        _map.ProbeClick(_map.CellCenter(target));
        await UntilAsync("Moved.");
        await Ready();
        if (_map.Player != target) throw new InvalidDataException("Pointer coordinate mismatch.");
        Keys back = direction switch { "north"=>Keys.Down, "south"=>Keys.Up, "west"=>Keys.Right, _=>Keys.Left };
        _status.Text = "Keyboard pending";
        _map.ProbeKey(back);
        await UntilAsync("Moved.");
        await Ready();
        if (_map.Player != start) throw new InvalidDataException("Keyboard coordinate mismatch.");
        bool terrainTested = false;
        if (_terrain.CanPresent)
        {
            _collisionOnly.Checked = false;
            _status.Text = "Terrain pending";
            _terrain.ProbeClick(TerrainView.Project(target));
            await UntilAsync("Moved.");
            await Ready();
            if (_map.Player != target) throw new InvalidDataException("Terrain coordinate mismatch.");
            _status.Text = "Return pending";
            _terrain.ProbeKey(back);
            await UntilAsync("Moved.");
            await Ready();
            if (_map.Player != start) throw new InvalidDataException("Terrain return mismatch.");
            terrainTested = true;
        }
        _collisionOnly.Checked = true;
        string[] path = _map.PathToBlockedNeighbor();
        if (path.Length == 0 || path.Length > 40) throw new InvalidDataException("Blocked tile not found.");
        foreach (string step in path[..^1])
        {
            Point next = CollisionView.Step(_map.Player,step);
            _status.Text = "Approach pending";
            _map.ProbeClick(_map.CellCenter(next));
            await UntilAsync("Moved.");
            await Ready();
            if (_map.Player != next) throw new InvalidDataException("Approach mismatch.");
        }
        Point before = _map.Player;
        _status.Text = "Blocked pending";
        _map.ProbeClick(_map.CellCenter(CollisionView.Step(before,path[^1])));
        await UntilAsync("Movement unavailable or blocked.");
        await Ready();
        if (_map.Player != before) throw new InvalidDataException("Blocked input changed position.");
        await Click(_leave,"Left GMTest world.");
        _map.ProbeKey(Keys.Up);
        if (_busy || _status.Text!="Left GMTest world.") throw new InvalidDataException("Input escaped world gate.");
        await Click(_disconnect,"Disconnected.");
        if (output is null) throw new InvalidOperationException();
        File.WriteAllText(output,JsonSerializer.Serialize(new {
            status="PASS", nativeWinForms=true, syntheticControlEvents=true,
            realServer=true, map=1002, gridClick=true, arrowKey=true,
            ignoredInput=true, serverBlocked=true, worldGate=true, terrainClick=terrainTested
        }));
        ProbeExitCode=0;
    }
}
