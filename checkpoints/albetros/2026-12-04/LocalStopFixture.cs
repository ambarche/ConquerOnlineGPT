using System;
using System.Reflection;
using System.Threading;
class LocalStopFixture {
 static int n;
 static void Check(bool b,string m){if(!b)throw new Exception(m);n++;}
 static void Main(){
 var t=Assembly.LoadFrom("StartAlbetros.Native5987.LocalStop.exe").GetType("Program",true);
 var flags=BindingFlags.Static|BindingFlags.NonPublic;
 var create=t.GetMethod("CreateLocalStopEvent",flags);
 var signal=t.GetMethod("SignalLocalStop",flags);
 var isStop=t.GetMethod("IsStopCommand",flags);
 var name=@"Local\ClassicEvolution.Native5987.Test."+Guid.NewGuid().ToString("N");
 Func<bool> send=()=> (bool)signal.Invoke(null,new object[]{name});
 Check(!send(),"absent event");
 using(var e=(EventWaitHandle)create.Invoke(null,new object[]{name})){
 Check(!e.WaitOne(0),"initial unsignaled");
 Check(send(),"signal succeeds");
 Check(e.WaitOne(1000),"receiver wakes");
 Check(!e.WaitOne(0),"auto reset");
 Check(send()&&e.WaitOne(1000),"repeat");
 bool duplicate=false;try{create.Invoke(null,new object[]{name});}catch(TargetInvocationException x){duplicate=x.InnerException is InvalidOperationException;}
 Check(duplicate,"duplicate rejected");
 }
 Check(!send(),"closed event");
 foreach(var command in new[]{"","stop","shutdown"," /shutdown ","/exit","/quit","/close"})Check((bool)isStop.Invoke(null,new object[]{command}),"accepted command");
 foreach(var command in new[]{"restart","kill","save",null})Check(!(bool)isStop.Invoke(null,new object[]{command}),"rejected command");
 Console.WriteLine("LOCAL_STOP_FIXTURE_PASS "+n);
 }
}
