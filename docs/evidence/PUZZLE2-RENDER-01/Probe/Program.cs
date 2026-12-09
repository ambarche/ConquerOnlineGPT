using OpenConquer.Content;
using OpenConquer.Content.Map;
using OpenConquer.Rendering.World;
using System.Reflection;
using System.Collections;
var source=PackagedClientContentSource.Open(args[0]);
var catalog=GameMapCatalog.Load(source);
var scene=WorldMapScene.Load(source,catalog,1002,503,328,0);
var puzzles=GameMapPuzzleResources.Load(source,scene.Map);
foreach(var record in scene.Map.Scene.PositionedOverlays)
foreach(var overlay in record.Entries.OfType<GameMapPuzzleOverlayEntry>()) {
    var bitmap=puzzles.GetRequired(overlay.PuzzlePath);
    Console.WriteLine($"OVERLAY {overlay.PuzzlePath} velocity={bitmap.ScrollVelocityX},{bitmap.ScrollVelocityY} grid={bitmap.Columns}x{bitmap.Rows}");
}
var build=typeof(WorldMapScene).GetMethod("BuildFrame",BindingFlags.Instance|BindingFlags.NonPublic)!;
string? initial=null;
bool moved=false;
foreach(uint t in new uint[]{0,25,1000,2000,10000,uint.MaxValue-1,uint.MaxValue,0}) {
    var layers=(IEnumerable)build.Invoke(scene,new object[]{1024,768,t})!;
    var positions=new List<string>();
    int layerCount=0, count=0;
    foreach(var layer in layers) {
        layerCount++;
        var tiles=layer.GetType().GetProperty("Puzzle")!.GetValue(layer) as IEnumerable;
        if(tiles is null) continue;
        foreach(var tile in tiles) {
            var type=tile.GetType();
            int x=(int)type.GetProperty("X")!.GetValue(tile)!;
            int y=(int)type.GetProperty("Y")!.GetValue(tile)!;
            int size=(int)type.GetProperty("Size")!.GetValue(tile)!;
            if(size<=0 || x+size<=0 || y+size<=0 || x>=1024 || y>=768) throw new Exception("Unculled tile");
            positions.Add($"{layerCount}:{x},{y},{size}");
            count++;
        }
    }
    if(count==0 || count>65536) throw new Exception("Invalid tile count");
    string signature=string.Join(";",positions);
    if(initial is null) initial=signature; else if(t==1000 || t==2000 || t==10000) moved|=signature!=initial;
    Console.WriteLine($"FRAME_PASS map=1002 x=503 y=328 t={t} layers={layerCount} tiles={count}");
}
if(!moved) throw new Exception("Scrolling positions did not change");
Console.WriteLine("TIME_DEPENDENT_POSITIONS_PASS");
return 0;
