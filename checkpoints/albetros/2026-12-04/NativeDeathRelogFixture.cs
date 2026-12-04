using System;
using System.Reflection;
using System.Collections.Generic;
using Albetros.Game;
using Albetros.Core.Enum;
using DMapLoader;
class NativeDeathRelogFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("PASS "+s);}
 static MethodInfo method=typeof(PacketHandler).GetMethod("TryResolveNativeDeathSpawn",BindingFlags.Static|BindingFlags.NonPublic);
 static Structures.MapStatus M(uint id,uint reborn,ushort x,ushort y,uint type=0){return new Structures.MapStatus{MapID=id,RebornMap=reborn,StartX=x,StartY=y,Type=type};}
 static bool Resolve(uint id, IDictionary<uint,Structures.MapStatus> maps,Func<uint,ushort,ushort,bool> walkable,uint dest=0,ushort x=0,ushort y=0){
 object[] a={id,maps,walkable,0u,(ushort)0,(ushort)0};
 bool ok=(bool)method.Invoke(null,a);
 if((uint)a[3]!=dest||(ushort)a[4]!=x||(ushort)a[5]!=y)throw new Exception("unexpected output");
 return ok;}
 static void Main(string[] args){
 var maps=new Dictionary<uint,Structures.MapStatus>{{1002,M(1002,1002,430,380)},{1021,M(1021,1002,0,0)}};
 var load=typeof(Kernel).GetMethod("LoadNativeCentralPlain",BindingFlags.Static|BindingFlags.NonPublic);
 var dm=(DMap)load.Invoke(null,new object[]{args[0]});
 Func<uint,ushort,ushort,bool> walk=(id,x,y)=>id==1002&&x<dm.Width&&y<dm.Height&&dm.Check(x,y);
 Check(Resolve(1002,maps,walk,1002,430,380),"same-city NPC teleport tile");
 Check(Resolve(1021,maps,walk,1002,430,380),"reborn destination city");
 Check(!Resolve(999,maps,walk),"unknown source");
 Check(!Resolve(1002,maps,(id,x,y)=>false),"blocked destination");
 Check(!Resolve(1002,maps,null),"no collision checker");
 maps[1002]=M(1002,1002,430,380,(uint)MapTypeFlags.RecordDisable);
 Check(!Resolve(1021,maps,walk),"record-disabled city");
 maps[1002]=M(1002,5555,430,380);
 Check(!Resolve(1002,maps,walk),"missing reborn map");
 maps[1002]=M(5555,1002,430,380);
 Check(!Resolve(1021,maps,walk),"mismatched map id");
 maps[1002]=M(1002,1002,430,380);
 Check(Resolve(1002,maps,walk,1002,430,380),"repeat deterministic");
 Console.WriteLine("NATIVE_DEATH_RELOG_PASS "+n);
 }
}
