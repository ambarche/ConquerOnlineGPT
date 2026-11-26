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
                await WalkFromPointerAsync(e.Location, false, (Control.ModifierKeys & Keys.Control)!=0);
        };
        _terrain.MouseClick += async (_, e) =>
        {
            if (e.Button == MouseButtons.Left && _terrain.Visible && _terrain.CanPresent)
                await WalkFromPointerAsync(e.Location, true, (Control.ModifierKeys & Keys.Control)!=0);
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

    private bool OwnsRoute(long version) =>
        version==_routeVersion && _inWorld && _movementEnabled && _map.HasView &&
        !IsDisposed && !_lifetime.IsCancellationRequested;

    private async Task WalkFromPointerAsync(Point click,bool terrain,bool jump)
    {
        bool replacing=_routeActive;
        Point? picked=_map.PickTile(click,terrain,terrain?_terrain.ScreenProject:null,terrain?_terrain.CameraScale:1);
        StopRoute();
        if(!_inWorld || !_movementEnabled || !_map.HasView || picked is not Point target ||
            (_busy && !replacing)) return;

        long version=_routeVersion;
        _routeActive=true;
        try
        {
            // A replacement clicked during a pending command waits for its
            // authoritative reply. Plan from the new accepted position, never
            // the predicted one. Newer clicks invalidate this wait.
            while(_busy && OwnsRoute(version)) await Task.Delay(20);
            if(!OwnsRoute(version) || target==_map.Player || _playerHp==0) return;
            if(jump)
            {
                if(_jumpEnabled) await CommandAsync("testJump",new {action="testJump",x=target.X,y=target.Y},routeStep:true);
                return; // Never fall back to walking on a Ctrl click.
            }
            string? adjacent=WalkDirections.FirstOrDefault(d=>CollisionView.Step(_map.Player,d)==target);
            if(adjacent is not null)
            {
                // Preserve the existing adjacent collision request and reply.
                await CommandAsync("move",new {action="move",direction=adjacent},routeStep:true);
                return;
            }
            string[] route=FindWalkPath(_map.Player,target,_map.TileAt);
            if(route.Length==0) { _status.Text="No visible path."; return; }
            await ExecuteRouteAsync(version,target,route,_map.TileAt);
        }
        finally { if(version==_routeVersion) _routeActive=false; }
    }

    // The supplied lookup is the client's collision snapshot, not authority.
    // Probes can supply a deliberately stale snapshot to exercise real denial.
    private async Task ExecuteRouteAsync(long version,Point target,string[] route,Func<Point,char> tileAt)
    {
        foreach(string direction in route)
        {
            if(!OwnsRoute(version) || _busy) return;
            Point next=CollisionView.Step(_map.Player,direction);
            if(tileAt(next)!='.') { _status.Text="Path blocked."; return; }
            uint sourceMap=_map.MapId;
            await CommandAsync("move",new {action="move",direction},routeStep:true);
            if(!OwnsRoute(version) || _map.MapId!=sourceMap || _map.Player!=next || _status.Text!="Moved.") return;
            while(_terrain.WalkFrame>=0 && OwnsRoute(version)) await Task.Delay(25);
        }
        if(OwnsRoute(version) && _map.Player==target) _status.Text="Destination reached.";
    }

    private string _walkProbeStage="Start";
    private async Task ProbeWalkInputAsync(string? output)
    {
        async Task Expect(string expected) { _walkProbeStage=expected; await UntilAsync(expected); }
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
        await Expect("Moved.");
        await Ready();
        if (_map.Player != target) throw new InvalidDataException("Pointer coordinate mismatch.");
        Keys back = direction switch { "north"=>Keys.Down, "south"=>Keys.Up, "west"=>Keys.Right, _=>Keys.Left };
        _status.Text = "Keyboard pending";
        _map.ProbeKey(back);
        await Expect("Moved.");
        await Ready();
        if (_map.Player != start) throw new InvalidDataException("Keyboard coordinate mismatch.");
        bool terrainTested = false;
        if (_terrain.CanPresent)
        {
            _collisionOnly.Checked = false;
            _status.Text = "Terrain pending";
            _terrain.ProbeClick(_terrain.ScreenProject(target));
            await Expect("Moved.");
            await Ready();
            if (_map.Player != target) throw new InvalidDataException("Terrain coordinate mismatch.");
            _status.Text = "Return pending";
            _terrain.ProbeKey(back);
            await Expect("Moved.");
            await Ready();
            if (_map.Player != start) throw new InvalidDataException("Terrain return mismatch.");
            terrainTested = true;
        }
        bool cameraTested=false, expandedTested=false; int expandedSteps=0;
        if(terrainTested && Environment.GetEnvironmentVariable("CQ_NATIVE_CAMERA_PROBE")=="1")
        {
            _walkProbeStage="Follow camera";
            async Task WaitAnimation()
            {
                using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(3));
                while(_terrain.WalkFrame>=0) await Task.Delay(20,deadline.Token);
                await Ready();
            }
            await WaitAnimation();
            _followCamera.Checked=true;
            _collisionOnly.Checked=false;
            if(_terrain.CameraScale!=2 || _terrain.CameraOrigin==Point.Empty ||
                TerrainView.ClampCamera(new(-100,-100))!=Point.Empty ||
                TerrainView.ClampCamera(new(1000,1000))!=new Point(768,512))
                throw new InvalidDataException("Camera bounds mismatch.");
            Point originBefore=_terrain.CameraOrigin, centerBefore=_terrain.ScreenVisualAnchor;
            using(var beforeImage=CaptureTerrain())
                if(output is not null) beforeImage.Save(output+".camera-before.png",System.Drawing.Imaging.ImageFormat.Png);
            Point screenTarget=_terrain.ScreenProject(target);
            if(screenTarget==TerrainView.Project(target) || _map.PickTile(screenTarget,true,_terrain.ScreenProject,2)!=target)
                throw new InvalidDataException("Camera hit test mismatch.");
            _status.Text="Camera move pending";
            _terrain.ProbeClick(screenTarget);
            await Expect("Moved.");
            await WaitAnimation();
            if(_map.Player!=target || _terrain.CameraOrigin==originBefore || _terrain.ScreenVisualAnchor!=centerBefore)
                throw new InvalidDataException("Camera did not follow accepted movement.");
            using(var afterImage=CaptureTerrain())
                if(output is not null) afterImage.Save(output+".camera-after.png",System.Drawing.Imaging.ImageFormat.Png);
            Point shiftedReturn=_terrain.ScreenProject(start);
            if(_map.PickTile(shiftedReturn,true,_terrain.ScreenProject,2)!=start)
                throw new InvalidDataException("Scrolled camera hit test mismatch.");
            _status.Text="Camera return pending";
            _terrain.ProbeClick(shiftedReturn);
            await Expect("Moved.");
            await WaitAnimation();
            if(_map.Player!=start || _terrain.CameraOrigin!=originBefore) throw new InvalidDataException("Camera return mismatch.");
            if(Environment.GetEnvironmentVariable("CQ_NATIVE_EXPANDED_TERRAIN_PROBE")=="1")
            {
                _walkProbeStage="Expanded asset";
                if(!_terrain.HasExpandedTerrain) throw new InvalidDataException("Expanded asset missing.");
                var checkpoints=new List<Point>{start};
                static int EdgeDistance(Point p) => Math.Min(Math.Min(p.X-192,576-p.X),Math.Min(p.Y-128,384-p.Y)*2);
                for(int leg=0;leg<4 && !_terrain.ShowsBeyondBase;leg++)
                {
                    Point here=_map.Player,far=here;
                    string[] farPath=[];
                    int best=EdgeDistance(TerrainView.Project(here));
                    for(int dy=-9;dy<=9;dy++) for(int dx=-9;dx<=9;dx++)
                    {
                        Point candidate=new(here.X+dx,here.Y+dy);
                        Point screen=_terrain.ScreenProject(candidate);
                        if(screen.X<24 || screen.X>=744 || screen.Y<24 || screen.Y>=488) continue;
                        int score=EdgeDistance(TerrainView.Project(candidate));
                        if(score>=best) continue;
                        string[] steps=FindWalkPath(here,candidate,_map.TileAt);
                        if(steps.Length is >=2 and <=8) {far=candidate;farPath=steps;best=score;}
                    }
                    _walkProbeStage="Expanded route target";
                    if(farPath.Length<2) throw new InvalidDataException("Expanded movement target missing.");
                    _status.Text="Expanded route pending";
                    _terrain.ProbeClick(_terrain.ScreenProject(far));
                    await Expect("Destination reached.");
                    await WaitAnimation();
                    if(_map.Player!=far || !_terrain.CanPresent) throw new InvalidDataException("Expanded position mismatch.");
                    expandedSteps+=farPath.Length;
                    checkpoints.Add(far);
                }
                _walkProbeStage="Expanded render";
                if(!_terrain.ShowsBeyondBase) throw new InvalidDataException("Expanded terrain not reached.");
                using(var expandedImage=CaptureTerrain())
                    if(output is not null) expandedImage.Save(output+".expanded.png",System.Drawing.Imaging.ImageFormat.Png);
                for(int i=checkpoints.Count-2;i>=0;i--)
                {
                    _status.Text="Expanded return pending";
                    _terrain.ProbeClick(_terrain.ScreenProject(checkpoints[i]));
                    await Expect("Destination reached.");
                    await WaitAnimation();
                    if(_map.Player!=checkpoints[i]) throw new InvalidDataException("Expanded return position mismatch.");
                }
                if(_map.Player!=start || _terrain.CameraOrigin!=originBefore) throw new InvalidDataException("Expanded return mismatch.");
                expandedTested=true;
            }
            _followCamera.Checked=false;
            if(_terrain.CameraOrigin!=Point.Empty || _terrain.ScreenProject(start)!=TerrainView.Project(start))
                throw new InvalidDataException("Fixed view toggle mismatch.");
            cameraTested=true;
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
        if(terrainTested) _terrain.ProbeClick(_terrain.ScreenProject(destination));
        else _map.ProbeClick(_map.CellCenter(destination));
        await Expect("Destination reached.");
        await Ready();
        if(_map.Player!=destination || _routeActive) throw new InvalidDataException("Route did not land.");
        _collisionOnly.Checked = true;
        _walkProbeStage="Cancel active route";
        // Cancel an active route after the first accepted step, then prove
        // the remaining steps do not execute. Use the same rendered map events.
        async Task WaitFor(Func<bool> condition,string failure)
        {
            using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(15));
            while(!condition())
            {
                if(deadline.IsCancellationRequested) throw new InvalidDataException(failure);
                await Task.Delay(10);
            }
        }
        async Task SettledAt(Point expected,string failure)
        {
            await WaitFor(()=>!_busy && !_routeActive,failure);
            await Task.Delay(650);
            if(_busy || _routeActive || _map.Player!=expected) throw new InvalidDataException(failure);
        }
        if(!terrainTested || !_terrain.HasWalk) throw new InvalidDataException("Walk presentation needed for cancellation fixture.");
        string[] returnRoute=FindWalkPath(destination,start,_map.TileAt);
        if(returnRoute.Length<2) throw new InvalidDataException("Return route missing.");
        Point firstReturn=CollisionView.Step(destination,returnRoute[0]);
        _status.Text="Cancel pending";
        _map.ProbeClick(_map.CellCenter(start));
        await WaitFor(()=>_map.Player==firstReturn && !_busy && _routeActive,"First step not observed.");
        _map.ProbeKey(Keys.Escape);
        await SettledAt(firstReturn,"Escape did not stop route.");

        _walkProbeStage="Replace active route";
        // Return to the old destination (one step), then change the target
        // while a real WebSocket movement command is still awaiting its reply.
        _status.Text="Reset pending";
        _map.ProbeClick(_map.CellCenter(destination));
        await Expect("Moved.");
        await SettledAt(destination,"Reset route mismatch.");
        int replacementWalkStarts=_terrain.WalkStarts;
        _status.Text="Replace pending";
        _map.ProbeClick(_map.CellCenter(start));
        if(!_busy || !_routeActive) throw new InvalidDataException("No in-flight route.");
        _map.ProbeClick(_map.CellCenter(destination));
        await SettledAt(destination,"Replacement did not return to latest destination.");
        if(_terrain.WalkStarts!=replacementWalkStarts+2 || _status.Text!="Moved.") throw new InvalidDataException("Replacement must acknowledge both steps.");

        _walkProbeStage="Mid-route denial";
        // Prepare a path to an actual blocked tile. The test-only lookup
        // represents stale client collision; the live server is unchanged.
        string[] denialRoute=_map.PathToBlockedNeighbor();
        if(denialRoute.Length<2 || denialRoute.Length>40) throw new InvalidDataException("Mid-route denial fixture missing.");
        Point beforeDenied=destination;
        foreach(string step in denialRoute[..^1]) beforeDenied=CollisionView.Step(beforeDenied,step);
        Point blockedTile=CollisionView.Step(beforeDenied,denialRoute[^1]);
        if(_map.TileAt(blockedTile)!='#') throw new InvalidDataException("Expected real blocked tile.");
        // The trailing reverse step would move if the route continued after denial.
        string reverse=denialRoute[^2] switch {"north"=>"south","south"=>"north","west"=>"east",_=>"west"};
        Point forbiddenContinuation=CollisionView.Step(beforeDenied,reverse);
        if(forbiddenContinuation==beforeDenied || _map.TileAt(forbiddenContinuation)!='.')
            throw new InvalidDataException("Denial sentinel missing.");
        StopRoute();
        long deniedVersion=_routeVersion;
        _routeActive=true;
        try
        {
            await ExecuteRouteAsync(deniedVersion,forbiddenContinuation,[..denialRoute,reverse],
                p=>p==blockedTile?'.':_map.TileAt(p));
        }
        finally { if(deniedVersion==_routeVersion) _routeActive=false; }
        if(_status.Text!="Movement unavailable or blocked.") throw new InvalidDataException("Expected live denial.");
        await SettledAt(beforeDenied,"Route continued after server denial.");

        _walkProbeStage="Adjacent collision regression";
        string[] path = _map.PathToBlockedNeighbor();
        if (path.Length == 0 || path.Length > 40) throw new InvalidDataException("Blocked tile not found.");
        foreach (string step in path[..^1])
        {
            Point next = CollisionView.Step(_map.Player,step);
            _status.Text = "Approach pending";
            _map.ProbeClick(_map.CellCenter(next));
            await Expect("Moved.");
            await Ready();
            if (_map.Player != next) throw new InvalidDataException("Approach mismatch.");
        }
        Point before = _map.Player;
        _status.Text = "Blocked pending";
        _map.ProbeClick(_map.CellCenter(CollisionView.Step(before,path[^1])));
        await Expect("Movement unavailable or blocked.");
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
            detourPlanner=true, multiStepClick=true, routeSteps=selectedPath.Length,
            cameraFollow=cameraTested, cameraClick=cameraTested, cameraClamp=cameraTested, cameraFixedToggle=cameraTested, expandedTerrain=expandedTested, expandedRouteSteps=expandedSteps,
            escapeStops=true, replacementDuringRequest=true, replacementAcceptedSteps=_terrain.HasWalk?2:0, liveMidRouteDenialStops=true, staleClientCollisionFixture=true, deniedRouteAcceptedSteps=denialRoute.Length-1
        }));
        ProbeExitCode=0;
    }
}
