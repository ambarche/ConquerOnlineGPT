using OpenConquer.Client.World;
using OpenConquer.Client.Diagnostics;
using OpenConquer.Content;
using OpenConquer.Content.Map;
using OpenConquer.Content.Mesh;
using OpenConquer.Networking.Game.World;
using OpenConquer.Rendering.World;
using System.Reflection;
if(args.Length>1){
 foreach(string root in args){
 var src=PackagedClientContentSource.Open(root);
 var cat=C3RoleCatalog.Load(src);
 Console.WriteLine("CATALOG "+root);
 foreach(uint family in new uint[]{1,2,3,4,1001,1002,2001,2002}){
 foreach(ushort a in new ushort[]{100,110,111,120,121,130}){
 ulong key=family*1000000UL+a;
 if(cat.TryResolveMotionPath("body",key,out string path))Console.WriteLine($"FOUND {key} {path}");
 }}
 foreach(string path in new[]{"c3/0002/000/100.c3","c3/0002/000/110.c3","c3/0002/000/130.c3"}){
 if(src.TryOpenRead(path,ContentLookupMode.LooseThenPackage,out var stream)){
 using(stream){Console.WriteLine($"FILE {path} bytes={stream.Length}");}
 }else Console.WriteLine("MISSING "+path);
 }
 }
 return;
}
int checks=0;
void Check(bool value,string name){if(!value)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
var source=PackagedClientContentSource.Open(args[0]);
var scene=WorldMapScene.Load(source,GameMapCatalog.Load(source),1002,430,380,0);
var catalog=C3RoleCatalog.Load(source);
// Actual character body family 2002; motion keys do not depend on equipped armor.
var assets=WorldRoleAssets.Load(source,catalog,2002,new WorldRoleSources(2000000,0,0,0),ClientDiagnostics.Silent,CancellationToken.None);
int Frames(ushort a)=>(int)assets.Body.Actions.GetFrameCount(a);
foreach(ushort a in new ushort[]{110,111,130}){Console.WriteLine($"BODY_2002 clip={a} frames={assets.Body.Actions.GetFrameCount(a)}");Check(Frames(a)>0,$"packaged motion {a}");}
var play=new WorldRolePlayback(430,380,0);
play.Advance(0,Frames,scene.ProjectTile,scene.ScreenToTile);
Check(play.ReadyForLocalMovement,"idle ready");
play.EnqueueJump(425,371);
Check(!play.ReadyForLocalMovement,"queued jump fences next command");
play.Advance(100,Frames,scene.ProjectTile,scene.ScreenToTile);
play.Advance(100+play.FrameInterval*(uint)Frames(130)/2,Frames,scene.ProjectTile,scene.ScreenToTile);
Check(!play.ReadyForLocalMovement && play.Action==130,"midair fences new command");
var (x,y)=play.Cursor;var (tx,ty)=play.DepthTile;
var pose=play.GetPose(scene.JumpArcHeight,(a,b)=>scene.TryGetAdjustedElevation(a,b,out int v)?v:0);
Check(pose.Elevation!=0,"actual Twin City arc nonzero");
scene.SetHeroWalkPose(x,y,tx,ty,play.Direction);scene.BuildFrame(800,600,200);
var flat=scene.HeroMatrices;scene.TryProjectGroundTile(tx,ty,out int gx,out int gy);
scene.SetHeroMotionPose(x,y,tx,ty,play.Direction,pose.X,pose.Y,pose.RotationDegrees,pose.Elevation);scene.BuildFrame(800,600,200);
Check(scene.HeroMatrices!=flat,"arc applied to hero matrices");
scene.TryProjectGroundTile(tx,ty,out int ax,out int ay);Check(ax==gx&&ay==gy,"camera anchored to ground cursor");
play.Advance(10000,Frames,scene.ProjectTile,scene.ScreenToTile);
Check(play.ReadyForLocalMovement&&play.Cursor==scene.ProjectTile(425,371),"authoritative landing and release");
play.Advance(10001,Frames,scene.ProjectTile,scene.ScreenToTile);
Check(play.Action==0,"landing idle");
scene.SetHeroWalkPose(play.Cursor.X,play.Cursor.Y,425,371,play.Direction);scene.BuildFrame(800,600,10001);var landed=scene.HeroMatrices;
var idle=play.GetPose(scene.JumpArcHeight,(a,b)=>0);
scene.SetHeroMotionPose(play.Cursor.X,play.Cursor.Y,425,371,play.Direction,idle.X,idle.Y,idle.RotationDegrees,idle.Elevation);scene.BuildFrame(800,600,10001);
Check(scene.HeroMatrices==landed,"landing clears arc");
play.Enqueue(new GameWalk10005(6,10000041,0,0,1002));play.Advance(11000,Frames,scene.ProjectTile,scene.ScreenToTile);
Check(!play.ReadyForLocalMovement&&play.Action==110,"walk stride starts");
play.Advance(11000+Math.Max(1u,(uint)Frames(110)*25/2),Frames,scene.ProjectTile,scene.ScreenToTile);
Check(!play.ReadyForLocalMovement&&play.Cursor!=scene.ProjectTile(426,371),"walk intermediate pose");
play.Advance(20000,Frames,scene.ProjectTile,scene.ScreenToTile);
Check(play.ReadyForLocalMovement&&play.Cursor==scene.ProjectTile(426,371),"walk completes before next request");
play.Enqueue(new GameWalk10005(6,10000041,0,0,1002));play.Advance(20001,Frames,scene.ProjectTile,scene.ScreenToTile);
Check(play.Action==111,"alternating stride");
play.MoveTo(430,380,0);Check(play.ReadyForLocalMovement,"correction clears fence");
Console.WriteLine($"LOCAL_HERO_PRESENTATION_PASS checks={checks}");
