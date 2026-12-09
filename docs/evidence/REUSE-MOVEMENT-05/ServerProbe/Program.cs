using System;
using System.IO;
using System.Threading;
using DMapLoader;
class Probe {
 static int Main(string[] a){
 var loader=new DMapServer();loader.ConquerPath=a[0]+Path.DirectorySeparatorChar;loader.Load(true);
 var timer=System.Diagnostics.Stopwatch.StartNew();while(!loader.Loaded&&timer.ElapsedMilliseconds<30000)Thread.Sleep(20);
 if(!loader.Loaded)return 1;
 var d=loader.Maps[1002];Console.WriteLine("SERVER_REJECTED_TARGET_422_353_WALKABLE="+d.Check(422,353));
 if(d.Check(422,353))return 2;
 int count=0;foreach(string line in File.ReadAllLines(a[1])){var parts=line.Split(',');int x=int.Parse(parts[0]),y=int.Parse(parts[1]);bool ok=d.Check(x,y);Console.WriteLine("SERVER_ROUTE "+line+" "+ok);if(!ok)return 3;count++;}
 Console.WriteLine("SERVER_ROUTE_PASS tiles="+count);return 0;
 }
}
