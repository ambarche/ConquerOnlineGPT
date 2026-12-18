using System;
namespace Albetros.Core.Enum { enum Effect2 { CaryingFlag } }
namespace Albetros.Game {
  using Albetros.Core.Enum;
  class Entity {
    public int Accepted;
    public bool Carrying;
    public bool ContainsFlag2(Effect2 flag){ return Carrying && flag==Effect2.CaryingFlag; }
  }
  class Player : Entity {
    public DateTime NextAttack;
    public Packet.InteractPacket AttackPacket;
  }
  namespace Packet { struct InteractPacket { public uint UID; } }
  static class Admission {
    public static void Apply(Packet.InteractPacket packet,Entity user){
if (user is Player)
                {
                    if (user.ContainsFlag2(Effect2.CaryingFlag))
                        return;
                    Player role = user as Player;
                    if (role.NextAttack > DateTime.Now)
                    {
                        role.AttackPacket = packet;
                        return;
                    }
      }
      user.Accepted++;
    }
  }
  static class Test {
    static int passed,failed;
    static void Assert(string label,bool result){
      if(result)passed++;
      else{failed++;Console.WriteLine("FAIL "+label);}
    }
    static Packet.InteractPacket P(uint n){return new Packet.InteractPacket{UID=n};}
    static int Main(){
      var carrying=new Player{Carrying=true,NextAttack=DateTime.Now.AddMinutes(2)};
      Admission.Apply(P(11),carrying);
      Assert("carrying_returns",carrying.Accepted==0);
      Assert("carrying_no_queue",carrying.AttackPacket.UID==0);
      var delayed=new Player{NextAttack=DateTime.Now.AddMinutes(2)};
      Admission.Apply(P(101),delayed);
      Assert("cooldown_rejects_immediate_execution",delayed.Accepted==0);
      Assert("cooldown_saves_packet",delayed.AttackPacket.UID==101);
      Admission.Apply(P(102),delayed);
      Assert("cooldown_last_packet_wins",delayed.AttackPacket.UID==102 && delayed.Accepted==0);
      var expired=new Player{NextAttack=DateTime.Now.AddMinutes(-2)};
      Admission.Apply(P(1),expired);
      Assert("past_cooldown_allows",expired.Accepted==1);
      var noCooldown=new Player{NextAttack=DateTime.Now};
      Admission.Apply(P(3),noCooldown);
      Assert("current_boundary_allows",noCooldown.Accepted==1);
      var npc=new Entity{Carrying=true};
      Admission.Apply(P(4),npc);
      Assert("nonplayer_not_player_gated",npc.Accepted==1);
      Console.WriteLine("T57_ASSERTIONS="+passed+"/"+(passed+failed));
      Console.WriteLine("SOURCE_GUARD_ONLY_NO_REAL_COMBAT");
      return failed==0?0:1;
    }
  }
}