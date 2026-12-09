using System;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.IO;
using DMapLoader;
using Albetros.Game;
class Probe {
 static int checks;
 static void Check(string name,bool ok){if(!ok)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
 static Player NewPlayer(){var p=(Player)FormatterServices.GetUninitializedObject(typeof(Player));p.Strength=2;p.Agility=17;p.Vitality=3;return p;}
 static bool Recover(Player p){return (bool)typeof(Player).GetMethod("TryRestoreLegacyLoginHealth",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(p,null);}
 static void Main(string[] args){
 var p=NewPlayer();Check("persisted zero HP",!p.Alive && p.Health==0);
 Check("actual login recovery",Recover(p)&&p.Alive&&p.Health==129&&p.MaxHealth==129);
 Check("already alive unchanged",!Recover(p)&&p.Health==129);
 p=NewPlayer();p.FinishedLogin=true;Check("no in-world auto revive",!Recover(p)&&p.Health==0);
 p=NewPlayer();p.Strength=0;p.Agility=0;p.Vitality=0;Check("zero max HP rejected",!Recover(p)&&p.Health==0);
 var loader=new DMapServer();loader.ConquerPath=args[0]+Path.DirectorySeparatorChar;loader.Load(true);
 var timer=System.Diagnostics.Stopwatch.StartNew();while(!loader.Loaded&&timer.ElapsedMilliseconds<30000)Thread.Sleep(20);
 Check("actual server map loaded",loader.Loaded);Check("database rebirth tile 1002/430/380 walkable",loader.Maps[1002].Check(430,380));
 Console.WriteLine("LEGACY5517_HEALTH_PROBE_PASS checks="+checks);
 }
}
