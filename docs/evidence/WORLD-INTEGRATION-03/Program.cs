using OpenConquer.Content;
using OpenConquer.Content.Items;
using OpenConquer.Content.Progression;
using OpenConquer.Content.Map;
using OpenConquer.Rendering.World;
var source=PackagedClientContentSource.Open(args[0]);
int failures=0;
void Check(string name, Action action) {
    try { action(); Console.WriteLine("PASS "+name); }
    catch(Exception e) { failures++; Console.WriteLine("FAIL "+name+" "+e.GetType().Name+": "+e.Message); Console.WriteLine(e.StackTrace); }
}
Check("ItemStatCatalog",()=>ItemStatCatalog.Load(source));
Check("LevelExperienceTable",()=>LevelExperienceTable.Load(source));
GameMapCatalog? catalog=null;
Check("GameMapCatalog",()=> { catalog=GameMapCatalog.Load(source); Console.WriteLine("MAP_COUNT "+catalog.Count); });
if(catalog!=null) foreach(uint id in new uint[]{1010,1002}) {
    Check("Map "+id,()=> { if(catalog.TryGetTerrain(id,out var terrain)) Console.WriteLine("TERRAIN "+terrain.Path); var scene=WorldMapScene.Load(source,catalog,id,89,38,0); Console.WriteLine("SCENE "+scene.BackdropExtent); });
}
return failures==0?0:1;
