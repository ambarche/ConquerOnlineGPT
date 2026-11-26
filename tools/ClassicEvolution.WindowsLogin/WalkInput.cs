using System.Text.Json;

namespace ClassicEvolution.WindowsLogin;

// Input selects a bounded route through the current viewport. The existing server remains
// the sole authority for walk legality, position and collision.
internal abstract class WalkInputView : Control
{
    protected WalkInputView()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Escape || base.IsInputKey(keyData);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Focus();
        base.OnMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Escape)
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
    private bool _routeActive;
    private long _routeVersion;
    private void StopRoute() { _routeVersion++; _routeActive=false; }

    private void BindWalkInput()
    {
        _map.MouseClick += async (_, e) =>
        {
            if (e.Button == MouseButtons.Left && _map.Visible && _map.HasView)
                await WalkFromPointerAsync(e.Location, false);
        };
        _terrain.MouseClick += async (_, e) =>
        {
            if (e.Button == MouseButtons.Left && _terrain.Visible && _terrain.CanPresent)
                await WalkFromPointerAsync(e.Location, true);
        };
        void Key(object? sender, KeyEventArgs e)
        {
            if(e.KeyData==Keys.Escape) { StopRoute(); return; }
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
        StopRoute();
        if (_inWorld && _movementEnabled && !_busy && _map.HasView &&
            _moves.TryGetValue(direction, out var button) && button.Enabled)
            button.PerformClick();
    }

    // Only visible open tiles are considered. Every step is server-authoritative.
    internal static string[] FindWalkPath(Point start,Point target,Func<Point,char> tileAt)
    {
        if(start==target || tileAt(target)!='.') return [];
        var queue=new Queue<(Point Position,string[] Steps)>();
        var seen=new HashSet<Point>{start};
        queue.Enqueue((start,[]));
        while(queue.TryDequeue(out var node))
        {
            if(node.Steps.Length>=40) continue;
            foreach(string direction in WalkDirections)
            {
                Point next=CollisionView.Step(node.Position,direction);
                if(tileAt(next)!='.' || !seen.Add(next)) continue;
                string[] steps=[..node.Steps,direction];
                if(next==target) return steps;
                if(seen.Count>=441) return [];
                queue.Enqueue((next,steps));
            }
        }
        return [];
    }

    private async Task WalkFromPointerAsync(Point click,bool terrain)
    {
        StopRoute();
        if(!_inWorld || !_movementEnabled || _busy || !_map.HasView) return;
        if(_map.PickTile(click,terrain) is not Point target || target==_map.Player) return;
        foreach(string direction in WalkDirections)
            if(CollisionView.Step(_map.Player,direction)==target)
            { WalkFromInput(direction); return; }
        string[] route=FindWalkPath(_map.Player,target,_map.TileAt);
        if(route.Length==0) { _status.Text="No visible path."; return; }
        long version=_routeVersion;
        _routeActive=true;
        try
        {
            foreach(string direction in route)
            {
                if(version!=_routeVersion || !_inWorld || !_movementEnabled || _busy ||
                    IsDisposed || _lifetime.IsCancellationRequested) return;
                Point next=CollisionView.Step(_map.Player,direction);
                if(_map.TileAt(next)!='.') { _status.Text="Path blocked."; return; }
                await CommandAsync("move",new {action="move",direction},routeStep:true);
                if(version!=_routeVersion || !_inWorld || _map.Player!=next ||
                    _status.Text!="Moved.") return;
                while(_terrain.WalkFrame>=0 && version==_routeVersion && !IsDisposed)
                    await Task.Delay(25);
            }
            if(version==_routeVersion && _map.Player==target) _status.Text="Destination reached.";
        }
        finally { if(version==_routeVersion) _routeActive=false; }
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
        var open=new HashSet<Point>{new(0,0),new(0,1),new(1,1),new(2,1),new(2,0)};
        char Tile(Point p)=>open.Contains(p)?'.':'#';
        var detour=FindWalkPath(new(0,0),new(2,0),Tile);
        if(detour.Length!=4 || FindWalkPath(new(0,0),new(1,0),Tile).Length!=0)
            throw new InvalidDataException("Detour planner mismatch.");
        Point destination=start;
        string[] selectedPath=[];
        for(int dy=-4;dy<=4 && selectedPath.Length==0;dy++)
            for(int dx=-4;dx<=4 && selectedPath.Length==0;dx++)
            {
                var candidate=new Point(start.X+dx,start.Y+dy);
                if(Math.Abs(dx)+Math.Abs(dy)<2) continue;
                var candidatePath=FindWalkPath(start,candidate,_map.TileAt);
                Point anchor=TerrainView.Project(candidate);
                if(candidatePath.Length is >=2 and <=8 && (!terrainTested ||
                    anchor.X is >=40 and <728 && anchor.Y is >=85 and <501))
                {destination=candidate;selectedPath=candidatePath;}
            }
        if(selectedPath.Length<2) throw new InvalidDataException("No live route fixture.");
        _collisionOnly.Checked=!terrainTested;
        _status.Text="Route pending";
        if(terrainTested) _terrain.ProbeClick(TerrainView.Project(destination));
        else _map.ProbeClick(_map.CellCenter(destination));
        await UntilAsync("Destination reached.");
        await Ready();
        if(_map.Player!=destination || _routeActive) throw new InvalidDataException("Route did not land.");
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
            ignoredInput=true, serverBlocked=true, worldGate=true, terrainClick=terrainTested,
            detourPlanner=true, multiStepClick=true, routeSteps=selectedPath.Length
        }));
        ProbeExitCode=0;
    }
}
