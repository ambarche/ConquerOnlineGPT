using System;
using System.Reflection;
using Albetros.Game;
class NativeSessionQAFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static int Send(byte[] data,Func<byte[],int,int,int> f){return (int)typeof(Player).GetMethod("CompleteNativeSend",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{data,f});}
 static void Main(){
 int calls=0,expected=0;var data=new byte[]{1,2,3,4,5};
 Check(Send(data,(b,o,l)=>{Check(Object.ReferenceEquals(data,b)&&o==expected&&l==5-expected,"offset");int count=Math.Min(l,2);expected+=count;calls++;return count;})==5,"partial send complete");
 Check(calls==3,"three sends");
 Check(Send(data,(b,o,l)=>l)==5,"full send");
 Check(Send(new byte[0],(b,o,l)=>{throw new Exception("unexpected");})==0,"empty");
 foreach(int bad in new[]{0,-1,6}){bool failed=false;try{Send(data,(b,o,l)=>bad);}catch(TargetInvocationException e){failed=e.InnerException is System.IO.IOException;}Check(failed,"invalid send");}
 Console.WriteLine("NATIVE_SESSION_QA_PASS "+n);
 }
}
