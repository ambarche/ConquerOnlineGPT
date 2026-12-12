using OpenConquer.Content;
using OpenConquer.Client.Diagnostics;
using OpenConquer.Client.World;

var source=PackagedClientContentSource.Open(args[0]);
var reader=new WorldRoleAssetReader(source,ClientDiagnostics.Silent);
int failed=0;
foreach(uint model in new uint[]{104,304,900,132})
{
    try
    {
        var assets=reader.Load(model,WorldRoleSources.Resolve(model,0,0,0,0,0),CancellationToken.None)
            ?? throw new InvalidDataException("missing assets");
        var tracks=assets.Body.Actions;
        uint idle=tracks.IdleFrameCount, walk=tracks.GetFrameCount(110), run=tracks.GetFrameCount(120);
        Console.WriteLine($"MODEL {model}: idle={idle} walk={walk} run={run} walk2={tracks.GetFrameCount(111)} run2={tracks.GetFrameCount(121)}");
        if(idle<2 || walk<2 || run<2 || tracks.GetFrameCount(111)<2 || tracks.GetFrameCount(121)<2) throw new InvalidDataException("motion tracks incomplete");
        Console.WriteLine($"PASS model {model} original animated tracks");
    }
    catch(Exception e){failed++;Console.WriteLine($"FAIL model {model}: {e.GetType().Name}: {e.Message}");}
}
Console.WriteLine($"ASSET_PROBE_EXIT={(failed==0?0:1)}");
return failed==0?0:1;
