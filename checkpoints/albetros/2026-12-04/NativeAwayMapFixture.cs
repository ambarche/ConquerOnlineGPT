using System;
using System.Reflection;
using Albetros.Game;
class NativeAwayMapFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static bool Parse(string[] v){object[] a={v,(ushort)0,(ushort)0,0u};return (bool)typeof(Handler).GetMethod("TryNativeMapCommand",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,a);}
 static void Main(){
 Check(Parse(new[]{"/map","415","351","1002"}),"normal");
 Check(!Parse(null),"null");Check(!Parse(new[]{"/map"}),"short");Check(!Parse(new[]{"/map","-1","351","1002"}),"negative");
 Check(!Parse(new[]{"/map","65536","351","1002"}),"overflow");Check(!Parse(new[]{"/map","1","1","0"}),"zero map");
 Check(!Parse(new[]{"/map","1","1","2147483648"}),"map overflow");Check(!Parse(new[]{"/map","1","1","1002","extra"}),"extra");
 Check(!Parse(new[]{"/map","1","abc","1002"}),"invalid");Console.WriteLine("NATIVE_AWAY_MAP_PASS "+n);
 }
}
