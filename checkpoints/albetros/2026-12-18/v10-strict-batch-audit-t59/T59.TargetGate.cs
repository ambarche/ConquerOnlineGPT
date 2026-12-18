using System;
using System.Collections.Generic;
namespace Packet { public struct InteractPacket { public uint TargetId; } }
class Map {
 internal int Reads;
 internal Dictionary<uint,Entity> Entities=new Dictionary<uint,Entity>();
 internal T Search<T>(uint uid) where T:Entity {
  Reads++;Entity hit;return Entities.TryGetValue(uid,out hit)?hit as T:null;
 }
}
class Entity {
 internal Map Map;
 internal Entity Resolved;
 internal int Completed;
}
class Player: Entity { internal Packet.InteractPacket? AttackPacket; }
static class AttackProcessor {
 internal static void TargetGate(Packet.InteractPacket packet,Entity user){
 Entity Target = user;
                if (packet.TargetId != 0)
                    //Target = user.Map.Search(packet.TargetId) as Entity;
                    Target = user.Map.Search<Entity>(packet.TargetId);
                if (Target == null)
                {
                    if (user is Player)
                        (user as Player).AttackPacket = null;
                    return;
                }
 user.Resolved=Target;user.Completed++;
 }
}
static class Test {
 static int passes,failed;
 static void Assert(string name,bool ok){if(ok)passes++;else{failed++;Console.WriteLine("FAIL "+name);}}
 static int Main(){
  var map=new Map();
  var p=new Player{Map=map,AttackPacket=new Packet.InteractPacket{TargetId=1}};
  AttackProcessor.TargetGate(new Packet.InteractPacket{TargetId=0},p);
  Assert("zero_target_self",Object.ReferenceEquals(p.Resolved,p) && p.Completed==1);
  Assert("zero_target_does_not_search",map.Reads==0);
  var missing=new Player{Map=map,AttackPacket=new Packet.InteractPacket{TargetId=2}};
  AttackProcessor.TargetGate(new Packet.InteractPacket{TargetId=7},missing);
  Assert("missing_target_returns",missing.Completed==0 && missing.Resolved==null);
  Assert("missing_target_clears_player_queue",!missing.AttackPacket.HasValue);
  var npc=new Entity{Map=map};
  AttackProcessor.TargetGate(new Packet.InteractPacket{TargetId=8},npc);
  Assert("missing_target_npc_returns",npc.Completed==0);
  var target=new Entity{Map=map};map.Entities.Add(42,target);
  var valid=new Player{Map=map,AttackPacket=new Packet.InteractPacket{TargetId=42}};
  AttackProcessor.TargetGate(new Packet.InteractPacket{TargetId=42},valid);
  Assert("matching_target_resolved",Object.ReferenceEquals(valid.Resolved,target) && valid.Completed==1);
  Assert("valid_target_keeps_queue",valid.AttackPacket.HasValue);
  Assert("nonzero_target_search_once",map.Reads==3);
  Console.WriteLine("T59_ASSERTIONS="+passes+"/"+(passes+failed));
  Console.WriteLine("NO_NETWORK_OR_LIVE_COMBAT");
  return failed==0?0:1;
 }
}