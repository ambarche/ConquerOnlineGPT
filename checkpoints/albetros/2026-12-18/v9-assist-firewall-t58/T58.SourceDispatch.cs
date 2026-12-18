using System;
enum InteractAction { Unknown, Attack, MagicAttack, Shoot }
struct Packet { internal InteractAction Action; internal uint TargetId; }
class Entity {
 internal int Melee, Magic, Archer;
 internal uint LastTargetId;
}
static class AttackProcessor {
 static void ProcessMeleeAttack(Packet packet,Entity user){user.Melee++;user.LastTargetId=packet.TargetId;}
 static void ProcessMagicAttack(Packet packet,Entity user){user.Magic++;user.LastTargetId=packet.TargetId;}
 static void ProcessArcherAttack(Packet packet,Entity user){user.Archer++;user.LastTargetId=packet.TargetId;}
 internal static void Dispatch(Packet packet,Entity user) {
  switch (packet.Action)
                {
                    case InteractAction.Attack:
                        ProcessMeleeAttack(packet, user);
                        break;
                    case InteractAction.MagicAttack:
                        ProcessMagicAttack(packet, user);
                        break;
                    case InteractAction.Shoot:
                        ProcessArcherAttack(packet, user);
                        break;
                }
 }
}
static class Test {
 static int pass,fail;
 static void Assert(string name,bool ok){if(ok)pass++;else{fail++;Console.WriteLine("FAIL "+name);}}
 static Entity Fire(InteractAction a,uint target=0){
  var e=new Entity();AttackProcessor.Dispatch(new Packet{Action=a,TargetId=target},e);return e;
 }
 static int Main(){
  var melee=Fire(InteractAction.Attack,123);
  Assert("melee_route",melee.Melee==1 && melee.Magic==0 && melee.Archer==0);
  Assert("melee_target_passed",melee.LastTargetId==123);
  var magic=Fire(InteractAction.MagicAttack,456);
  Assert("magic_route",magic.Magic==1 && magic.Melee==0 && magic.Archer==0);
  Assert("magic_target_passed",magic.LastTargetId==456);
  var archer=Fire(InteractAction.Shoot,789);
  Assert("archer_route",archer.Archer==1 && archer.Magic==0 && archer.Melee==0);
  Assert("archer_target_passed",archer.LastTargetId==789);
  var unsupported=Fire(InteractAction.Unknown,33);
  Assert("unknown_action_not_dispatched",unsupported.Melee==0 && unsupported.Magic==0 && unsupported.Archer==0);
  var repeat=new Entity();
  AttackProcessor.Dispatch(new Packet{Action=InteractAction.Attack,TargetId=1},repeat);
  AttackProcessor.Dispatch(new Packet{Action=InteractAction.MagicAttack,TargetId=2},repeat);
  Assert("route_no_cross_call",repeat.Melee==1 && repeat.Magic==1 && repeat.Archer==0 && repeat.LastTargetId==2);
  Console.WriteLine("T58_ASSERTIONS="+pass+"/"+(pass+fail));
  Console.WriteLine("OFFLINE_SOURCE_SWITCH_ONLY");
  return fail==0?0:1;
 }
}