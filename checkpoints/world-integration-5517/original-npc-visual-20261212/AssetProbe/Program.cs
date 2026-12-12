using OpenConquer.Content;
using OpenConquer.Client.Diagnostics;
using OpenConquer.Client.World;
using OpenConquer.Networking.Game.World;
var source=PackagedClientContentSource.Open(args[0]);
var reader=new WorldRoleAssetReader(source,ClientDiagnostics.Silent);
int failed=0;
foreach(uint type in new uint[]{262,461,935,532,22,26})
{
    try
    {
        var visual=OriginalNpcVisual5517.Find(type) ?? throw new InvalidDataException("mapping absent");
        var assets=reader.Load(0,default,type,CancellationToken.None) ?? throw new InvalidDataException("missing assets");
        if(assets.Body.Meshes.Count==0 || assets.Body.Image.Width==0) throw new InvalidDataException("geometry or texture empty");
        Console.WriteLine($"PASS NPC {type} {visual.Name}: geometry={assets.Body.Meshes.Count} texture={assets.Body.Image.Width}x{assets.Body.Image.Height} frames={assets.Body.Meshes[0].Motion.FrameCount}");
    }
    catch(Exception e){failed++;Console.WriteLine($"FAIL NPC {type}: {e.GetType().Name}: {e.Message}");}
}
return failed==0?0:1;
