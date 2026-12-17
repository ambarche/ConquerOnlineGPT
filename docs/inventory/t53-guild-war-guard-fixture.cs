using System;
using System.Collections.Generic;
class Guild {public readonly string Name;public Guild(string name){Name=name;}}
static class Kernel {public static bool AutomaticEventSettlementQualified;}
class Fixture {
 static Guild CurrentWinner = new Guild("incumbent");
 static Dictionary<Guild,ulong> GuildScores = new Dictionary<Guild,ulong>();
 static int Writes, Starts, Checks;
 static bool RoundEndGuardOnly() {
  if (!Kernel.AutomaticEventSettlementQualified || GuildScores.Count == 0) {Starts++;return false;}
  var best = new List<Guild>(GuildScores.Keys)[0];
  CurrentWinner=best;Writes++;Starts++;return true;
 }
 static void C(bool test,string name){if(!test)throw new Exception(name);Checks++;}
 static int Main(){try{
  Guild incumbent=CurrentWinner;
  Kernel.AutomaticEventSettlementQualified=false;
  C(!RoundEndGuardOnly(),"unqualified empty rejected");
  C(Object.ReferenceEquals(CurrentWinner,incumbent)&&Writes==0,"incumbent preserved");
  GuildScores[new Guild("challenger")]=100;
  C(!RoundEndGuardOnly(),"unqualified score rejected");
  C(Object.ReferenceEquals(CurrentWinner,incumbent)&&Writes==0,"no unqualified mutation");
  Kernel.AutomaticEventSettlementQualified=true;
  GuildScores.Clear();
  C(!RoundEndGuardOnly(),"qualified empty rejected");
  C(Object.ReferenceEquals(CurrentWinner,incumbent)&&Writes==0,"empty still incumbent");
  GuildScores[new Guild("challenger")]=100;
  C(RoundEndGuardOnly(),"qualified nonempty permitted");
  C(CurrentWinner.Name=="challenger"&&Writes==1&&Starts==4,"one assignment permitted");
  Console.WriteLine("T53_GUILD_WAR_GUARD_PASS "+Checks);return 0;
 }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}}
}