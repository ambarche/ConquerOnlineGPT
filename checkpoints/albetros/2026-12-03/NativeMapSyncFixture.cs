using System;
using System.Reflection;
using DMapLoader;
class NativeMapSyncFixture {
 static void Main(string[] args) {
 var m=typeof(Albetros.Game.Kernel).GetMethod("LoadNativeCentralPlain",BindingFlags.Static|BindingFlags.NonPublic);
 var legacy=new DMapServer();legacy.ConquerPath=args[1];
 var d=(DMap)m.Invoke(null,new object[]{args[0]});
 if(d.Width!=824||d.Height!=824||legacy.ConquerPath!=args[1])throw new Exception("dimensions or path restore");
 int[,] points={{399,388},{387,377},{379,373},{378,373},{379,374},{378,377},{397,386},{397,385},{392,396},{382,396}};
 for(int i=0;i<points.GetLength(0);i++)if(!d.Check(points[i,0],points[i,1]))throw new Exception("walkable point");
 int blocked=0;for(int x=370;x<410;x++)for(int y=370;y<410;y++)if(!d.Check(x,y))blocked++;
 if(blocked!=20)throw new Exception("collision preservation");
 try{m.Invoke(null,new object[]{args[2]});throw new Exception("missing files accepted");}catch(TargetInvocationException e){if(!(e.InnerException is System.IO.IOException))throw;}
 Console.WriteLine("NATIVE_MAP_SYNC_PASS dimensions, path restore, 10 coordinates, 20 blocked tiles, missing artifacts rejected");
 }
}
