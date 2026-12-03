using System;
using System.Reflection;
using MySqlHandler;
using MySql.Data.MySqlClient;
class NativePositionFixture {
 static void Check(bool b,string s){if(!b)throw new Exception(s);Console.WriteLine("PASS "+s);}
 static void Main(){
 var a=new MySqlArgument{Host="127.0.0.1",Database="synthetic",User="synthetic",Password="synthetic"};
 var cs=new MySqlConnectionStringBuilder((string)a);
 Check(cs.Server=="127.0.0.1" && cs.Database=="synthetic" && cs.UserID=="synthetic","existing connection contract");
 var m=typeof(Albetros.Game.Database).GetMethod("PositionMatches",BindingFlags.Static|BindingFlags.NonPublic);
 Func<uint,ushort,ushort,bool> match=(map,x,y)=>(bool)m.Invoke(null,new object[]{1002u,(ushort)399,(ushort)388,map,x,y});
 Check(match(1002,399,388),"exact saved position");
 Check(!match(1002,400,388),"stale X");
 Check(!match(1002,399,389),"stale Y");
 Check(!match(1000,399,388),"wrong map");
 Console.WriteLine("POSITION_FIXTURE_PASS 5");
 }
}
