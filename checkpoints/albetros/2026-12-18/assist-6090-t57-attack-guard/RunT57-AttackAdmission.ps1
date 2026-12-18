$ErrorActionPreference='Stop'
$src='D:\CQ GPT\Albetros1.1 source\Albetros.Game\Handlers\Attack\Handler.cs'
$dir='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\T57-AttackAdmission-20261218'
if(Test-Path $dir){throw 'T57 directory already exists; no overwrite'}
$s=[IO.File]::ReadAllText($src)
$start=$s.IndexOf('if (user is Player)')
if($start -lt 0){throw 'Source preflight missing player guard'}
$finish=$s.IndexOf('if (role.Event != null)',$start)
if($finish -lt 0){throw 'Source preflight missing event continuation'}
$guard=$s.Substring($start,$finish-$start).TrimEnd()
foreach($needle in @('user.ContainsFlag2(Effect2.CaryingFlag)','role.NextAttack > DateTime.Now','role.AttackPacket = packet;')){
 if(-not $guard.Contains($needle)){throw ('Source gate drift: '+$needle)}
}
New-Item -ItemType Directory -Path $dir -Force|Out-Null
$code=@'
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
/*EXACT_HANDLER_SOURCE*/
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
'@
if($code.IndexOf('/*EXACT_HANDLER_SOURCE*/') -lt 0){throw 'Fixture marker missing'}
$code=$code.Replace('/*EXACT_HANDLER_SOURCE*/',$guard)
$utf8=New-Object Text.UTF8Encoding($false)
$f=Join-Path $dir 'T57.AttackAdmission.cs'
[IO.File]::WriteAllText($f,$code,$utf8)
$compiler='C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
$log=Join-Path $dir 'T57.Build.log'
& $compiler /nologo /warnaserror+ /target:exe /optimize+ ("/out:"+(Join-Path $dir 'T57.AttackAdmission.exe')) $f 2>&1|Set-Content $log
if($LASTEXITCODE){Get-Content $log -Tail 5;throw 'T57 compile failed'}
$test=& (Join-Path $dir 'T57.AttackAdmission.exe') 2>&1
$test|Set-Content (Join-Path $dir 'T57.Results.log')
if($LASTEXITCODE){$test|Select-Object -Last 8;throw 'T57 fixture failed'}
$test|Select-Object -Last 3
'SOURCE_FILE_SHA256='+(Get-FileHash $src -Algorithm SHA256).Hash
'GUARD_SHA256='+([BitConverter]::ToString(([Security.Cryptography.SHA256]::Create()).ComputeHash([Text.Encoding]::UTF8.GetBytes($guard))).Replace('-',''))
'T57_BUILD=PASS'
