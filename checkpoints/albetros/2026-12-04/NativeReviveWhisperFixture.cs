using System;
using System.Reflection;
using Albetros.Game;
class NativeReviveWhisperFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static object Call(Type t,string name,params object[] args){return t.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,args);}
 static string Reply(bool delivered,bool away,bool? exists){return (string)Call(typeof(PacketHandler),"NativeWhisperReply",delivered,away,exists);}
 static bool Name(string name){return (bool)Call(typeof(PacketHandler),"NativeWhisperNameAllowed",name);}
 static bool Interval(bool seen,uint now,uint last){return (bool)Call(typeof(PacketHandler),"NativeWhisperIntervalAllowed",seen,now,last);}
 static void Main(){
 Check((uint)Call(typeof(Player),"NativeCityReviveHealth",100u)==100,"full 100");
 Check((uint)Call(typeof(Player),"NativeCityReviveHealth",65535u)==65535,"full 65535");
 Check((uint)Call(typeof(Player),"NativeCityReviveHealth",100000u)==100000,"full uint");
 Check(Reply(true,false,true)==null,"online no reply");
 Check(Reply(true,true,true)=="This player is currently away.","away");
 Check(Reply(false,false,true)=="This player is offline.","offline");
 Check(Reply(false,false,false)=="This character does not exist.","missing");
 Check(Reply(false,false,null)=="Player status is temporarily unavailable.","db error");
 Check(Name("test"),"name");Check(Name(new string('a',18)),"max name");
 Check(!Name(null),"null name");Check(!Name(""),"empty name");
 Check(!Name(" "),"blank name");Check(!Name(new string('a',19)),"long name");
 Check(Interval(false,0,0),"first");Check(!Interval(true,999,0),"throttled");
 Check(Interval(true,1000,0),"boundary");Check(Interval(true,500,UInt32.MaxValue-499),"tick wrap");
 Console.WriteLine("NATIVE_REVIVE_WHISPER_PASS "+n);
 }
}
