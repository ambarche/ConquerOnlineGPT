using System;
using System.IO;
using System.Reflection;
using System.Threading;
using DMapLoader;
using Albetros.Game.Packet;
class Probe {
 static void Main(string[] a) {
 var loader=new DMapServer();loader.ConquerPath=a[0]+Path.DirectorySeparatorChar;loader.Load(true);
 var timer=System.Diagnostics.Stopwatch.StartNew();while(!loader.Loaded&&timer.ElapsedMilliseconds<30000)Thread.Sleep(20);
 if(!loader.Loaded)throw new Exception("load timeout");
 var d=loader.Maps[1002];Console.WriteLine("SERVER_MAP dimensions="+d.Width+"x"+d.Height);
 int[,] points={{523,354},{518,355},{523,362},{519,348},{514,346}};
 for(int i=0;i<points.GetLength(0);i++){int x=points[i,0],y=points[i,1];Console.WriteLine("SERVER_CELL "+x+","+y+" walkable="+d.Check(x,y));}
 var grid=File.ReadAllLines(a[1]);int agreeZero=0,agreeOne=0,total=0;int width=Math.Min(d.Width,grid[1].Length),height=Math.Min(d.Height,grid.Length-1);
 for(int y=0;y<height;y++)for(int x=0;x<width;x++){bool walk=d.Check(x,y);if(walk==(grid[y+1][x]=='0'))agreeZero++;if(walk==(grid[y+1][x]=='1'))agreeOne++;total++;}
 Console.WriteLine("BASE_GRID_COMPARE overlap="+total+" zeroWalkMatches="+agreeZero+" oneWalkMatches="+agreeOne);
 foreach(string path in Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory,"*.bin")){
 byte[] bytes=File.ReadAllBytes(path);DataPacket v;
 unsafe {fixed(byte* ptr=bytes)v=ptr;}
 Console.WriteLine(Path.GetFileName(path)+" len="+bytes.Length+" action="+(int)v.Action+" id="+v.Id+" target="+v.Data1Low+","+v.Data1High+" origin="+v.Data3Low+","+v.Data3High+" map="+v.Data4+" flag="+v.Data6+" timestamp="+v.Timestamp);
 if((int)v.Action==137){
 var gate=typeof(Albetros.Game.PacketHandler).GetMethod("Legacy5517JumpAllowed",BindingFlags.NonPublic|BindingFlags.Static);
 var ok=gate.Invoke(null,new object[]{bytes.Length,BitConverter.ToUInt16(bytes,0),v.Id,10000041u,v.Data4,1002u,v.Data6,true,523,354,(int)v.Data3Low,(int)v.Data3High,(int)v.Data1Low,(int)v.Data1High,false,2000u,0u,v.Timestamp,0u,0u});
 Console.WriteLine("ACTUAL_SERIALIZER_GATE "+ok);
 }
 }
 }
}
