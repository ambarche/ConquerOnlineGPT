using System;
using System.Collections.Generic;
using System.Reflection;
using Albetros.Game;
class NativeGracefulStopFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static bool Run(Action[] a,Action[] b){return (bool)typeof(Kernel).GetMethod("SaveThenDisconnect",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{a,b});}
 static void Main(){
  Check(Run(new Action[0],new Action[0]),"empty");
  var order=new List<int>();Check(Run(new Action[]{()=>order.Add(1),()=>order.Add(2)},new Action[]{()=>order.Add(3),()=>order.Add(4)}),"online");Check(String.Join(",",order)=="1,2,3,4","all saves before any disconnect");
  order.Clear();bool fail=false;try{Run(new Action[]{()=>order.Add(1),()=>{throw new InvalidOperationException("simulated DB failure");}},new Action[]{()=>order.Add(3),()=>order.Add(4)});}catch(TargetInvocationException e){fail=e.InnerException is InvalidOperationException;}Check(fail,"save failure propagated");Check(order.Count==1,"no disconnect on save failure");
  fail=false;try{Run(new Action[0],new Action[]{()=>order.Add(3)});}catch(TargetInvocationException e){fail=e.InnerException is ArgumentException;}Check(fail,"mismatched snapshot rejected");
  var enter=typeof(Kernel).GetMethod("TryEnterWorldActivity",BindingFlags.Static|BindingFlags.NonPublic);var exit=typeof(Kernel).GetMethod("ExitWorldActivity",BindingFlags.Static|BindingFlags.NonPublic);var state=typeof(Kernel).GetField("shutdownRequested",BindingFlags.Static|BindingFlags.NonPublic);
  Check((bool)enter.Invoke(null,null),"initial activity");Check((bool)enter.Invoke(null,null),"nested activity");exit.Invoke(null,null);exit.Invoke(null,null);
  state.SetValue(null,1);Check(!(bool)enter.Invoke(null,null),"shutdown rejects activity");
  Console.WriteLine("NATIVE_GRACEFUL_STOP_PASS "+n);
 }
}
