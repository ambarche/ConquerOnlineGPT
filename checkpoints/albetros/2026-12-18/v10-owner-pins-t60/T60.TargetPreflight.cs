using System;
class Entity { internal uint UID;internal bool FinishedLogin=true,Alive=true; }
class Player:Entity {}
static class TargetAuthorization {
 internal static bool BasicEligibility(Entity attacker,Entity attacked) {
 if (attacker.UID == attacked.UID)
                    return false;

                if (!attacked.FinishedLogin)
                    return false;

                if (!attacked.Alive)
                    return false;
 return true;
 }
}
static class Test {
 static int pass,fail;
 static void Check(string name,bool result){if(result)pass++;else{fail++;Console.WriteLine("FAIL "+name);}}
 static Entity E(uint id,bool login=true,bool alive=true){return new Entity{UID=id,FinishedLogin=login,Alive=alive};}
 static int Main(){
  Check("equal_uid_rejected",!TargetAuthorization.BasicEligibility(E(2),E(2)));
  Check("zero_uid_equal_rejected",!TargetAuthorization.BasicEligibility(E(0),E(0)));
  Check("unfinished_login_rejected",!TargetAuthorization.BasicEligibility(E(1),E(2,false,true)));
  Check("dead_target_rejected",!TargetAuthorization.BasicEligibility(E(1),E(2,true,false)));
  Check("valid_target_advances_to_later_guards",TargetAuthorization.BasicEligibility(E(1),E(2)));
  Check("unfinished_and_dead_rejected",!TargetAuthorization.BasicEligibility(E(1),E(2,false,false)));
  Check("attacker_dead_not_checked_by_this_preflight",TargetAuthorization.BasicEligibility(E(1,true,false),E(2)));
  var target=new Player{UID=8,FinishedLogin=true,Alive=true};
  Check("player_target_advances_to_later_guards",TargetAuthorization.BasicEligibility(E(7),target));
  Console.WriteLine("T60_ASSERTIONS="+pass+"/"+(pass+fail));
  Console.WriteLine("PREFLIGHT_ONLY_FULL_AUTHORIZATION_UNVERIFIED");
  return fail==0?0:1;
 }
}