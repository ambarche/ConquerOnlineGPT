[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root='D:\CQ GPT'
$cp=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$source=Join-Path $root 'Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Threads\Monster.cs'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$stage=Join-Path $cp 'Combat5517-RespawnBaseline'
$null=New-Item -Path $stage -ItemType Directory -Force
$utf=New-Object Text.UTF8Encoding($false)
$rsp=[IO.File]::ReadAllText((Join-Path $cp 'Build-v3\WorldOverlay\Game.rsp'))
if(!$rsp.Contains('"'+$source+'"')){throw 'NOT_CURRENT_CUMULATIVE_THREAD_SOURCE'}
$body=[IO.File]::ReadAllText($source)
$matches=[regex]::Matches($body,'if \(!m\.Alive && DateTime\.Now > m\.ReadytoBeRevived[^\r\n]*\) \{ m\.Revive\(\); \}')
if($matches.Count -ne 2){throw "DEADLINE_CONTRACT_COUNT_$($matches.Count)"}
$guard=$matches[0].Value
$normal=$matches[1].Value
if(!$guard.Contains('AddSeconds') -or $normal.Contains('AddSeconds')){throw 'DEADLINE_BRANCH_ORDER_CHANGED'}
$tests=@'
using System;
class StubRandom { public int Next(int low, int high) { return 25; } }
static class Kernel { public static StubRandom RND=new StubRandom(); }
class Monster {
  public bool Alive;
  public int RespawnRate=1;
  public DateTime ReadytoBeRevived;
  public int Revived;
  public void Revive() { Revived++; Alive=true; }
}
class Program {
  static void Guard(Monster m) { REPLACE_GUARD }
  static void Normal(Monster m) { REPLACE_NORMAL }
  static int count;
  static void Assert(bool ok, string label) {
    if(!ok) throw new Exception("FAIL "+label);
    count++;
  }
  static int Main() {
    try {
      var g=new Monster { ReadytoBeRevived=DateTime.Now.AddSeconds(-2) };
      var n=new Monster { ReadytoBeRevived=DateTime.Now.AddSeconds(-2) };
      Guard(g);Normal(n);
      Assert(g.Revived==0,"guard_delayed_past_scheduled_deadline");
      Assert(n.Revived==1,"normal_due_at_scheduled_deadline");
      g=new Monster { ReadytoBeRevived=DateTime.Now.AddSeconds(-120) };
      n=new Monster { ReadytoBeRevived=DateTime.Now.AddSeconds(-120) };
      Guard(g);Normal(n);
      Assert(g.Revived==1 && n.Revived==1,"both_eventually_revive");
      g=new Monster { Alive=true, ReadytoBeRevived=DateTime.Now.AddSeconds(-120) };
      n=new Monster { Alive=true, ReadytoBeRevived=DateTime.Now.AddSeconds(-120) };
      Guard(g);Normal(n);
      Assert(g.Revived==0 && n.Revived==0,"living_not_revived");
      Console.WriteLine("T06_RESPAWN_SOURCE_FIXTURE_PASS 4; GUARD_EXTRA_DELAY_REPRODUCED");
      return 0;
    }catch(Exception e) {Console.Error.WriteLine(e.Message);return 1;}
  }
}
'@
$tests=$tests.Replace('REPLACE_GUARD',$guard).Replace('REPLACE_NORMAL',$normal)
$src=Join-Path $stage 'RespawnDeadlineFixture.cs'
$exe=Join-Path $stage 'RespawnDeadlineFixture.exe'
[IO.File]::WriteAllText($src,$tests,$utf)
$output=@(& $compiler '/noconfig' '/target:exe' ('/out:'+$exe) $src 2>&1)
if($LASTEXITCODE -ne 0){$output|Select-Object -Last 10;throw 'T06_FIXTURE_COMPILE_FAILED'}
$results=@(& $exe 2>&1)
if($LASTEXITCODE -ne 0 -or $results -notcontains 'T06_RESPAWN_SOURCE_FIXTURE_PASS 4; GUARD_EXTRA_DELAY_REPRODUCED'){$results|Select-Object -Last 10;throw 'T06_FIXTURE_FAILED'}
$receipt=[ordered]@{
 Unit='T06'
 Fixture='PASS:4 (baseline defect reproduced)'
 Observed='Guard adds extra delay to previously scheduled ReadytoBeRevived; ordinary monster does not'
 SourceSHA256=(Get-FileHash -LiteralPath $source).Hash
 Gameplay='FAIL:guard_deadline'
 NativeProtocol='UNCHANGED'
 Reproduction='Source-extracted branch test, no game server/client execution'
}
[IO.File]::WriteAllText((Join-Path $stage 'T06-result.json'),($receipt|ConvertTo-Json -Depth 3),$utf)
Write-Output 'T06_RESPAWN_SOURCE_FIXTURE_PASS_4'
