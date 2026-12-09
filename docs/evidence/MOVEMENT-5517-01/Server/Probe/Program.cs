using System;
using System.Reflection;
using System.IO;
class Probe {
 static MethodInfo gate;
 static int checks;
 static object[] Valid() { return new object[]{46,(ushort)38,10000041u,10000041u,1002u,1002u,(byte)0,true,503,328,503,328,508,331,true,2000u,1400u,2000u,1400u,1700u}; }
 static bool Run(object[] args) {return (bool)gate.Invoke(null,args);}
 static void Check(string label,bool value){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
 static void Reject(string label,int index,object value){var a=Valid();a[index]=value;Check(label,!Run(a));}
 static int Main() {
  var assembly=Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Albetros.Game.exe"));
  gate=assembly.GetType("Albetros.Game.PacketHandler",true).GetMethod("Legacy5517JumpAllowed",BindingFlags.NonPublic|BindingFlags.Static);
  Check("valid 5517 jump",Run(Valid()));
  Reject("bad frame size",0,45);Reject("bad declared length",1,(ushort)37);Reject("wrong identity",2,10000042u);
  Reject("wrong map",4,1010u);Reject("nonzero flag",6,(byte)1);Reject("invalid player state",7,false);
  Reject("wrong origin",10,502);Reject("out of range",12,521);Reject("server cooldown",16,1799u);
  Reject("client cooldown",18,1799u);Reject("stale client timestamp",17,1300u);Reject("walk cooldown",19,1900u);
  var a=Valid();a[12]=503;a[13]=328;Check("zero distance rejected",!Run(a));
  a=Valid();a[14]=false;a[16]=0u;a[18]=0u;a[19]=0u;Check("first jump accepted",Run(a));
  a=Valid();a[15]=200u;a[16]=uint.MaxValue-300;a[17]=200u;a[18]=0u; // correct indices below for wrap
  a=Valid();a[15]=200u;a[16]=uint.MaxValue-300;a[17]=200u;a[18]=0u;
  // indices: seen=14, now=15, last=16, clientNow=17, clientLast=18, lastWalk=19.
  a[18]=uint.MaxValue-300;a[19]=0u;Check("clock wrap accepted",Run(a));
  Console.WriteLine("SERVER_JUMP_GATE_PASS checks="+checks);return 0;
 }
}
