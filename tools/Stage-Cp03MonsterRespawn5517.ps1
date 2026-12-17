[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root='D:\CQ GPT'
$cp=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$original=Join-Path $root 'Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Threads\Monster.cs'
$prior=Join-Path $cp 'Combat5517-LevelRule'
$stage=Join-Path $cp 'Combat5517-Respawn5517'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object Text.UTF8Encoding($false)
if((Get-FileHash -LiteralPath $original).Hash -ne '00A7E03DA81753EBFB216FE023BF22ED52426E09E0C0B7FBC149270338789EC3'){throw 'T16_ORIGINAL_THREAD_CHANGED'}
if((Get-FileHash -LiteralPath (Join-Path $prior 'PlayerToMonster.cs')).Hash -ne 'D430E8842645FDC32141AA65CF9DCF4F424B888C2BD96E8869D0E800AE547361'){throw 'T16_PREVIOUS_DAMAGE_OVERLAY_CHANGED'}
$body=[IO.File]::ReadAllText($original)
$old='if (!m.Alive && DateTime.Now > m.ReadytoBeRevived.AddSeconds(Math.Max(Kernel.RND.Next(23, 30), m.RespawnRate))) { m.Revive(); }'
$new='if (!m.Alive && DateTime.Now > m.ReadytoBeRevived) { m.Revive(); }'
if([regex]::Matches($body,[regex]::Escape($old)).Count -ne 1){throw 'T16_GUARD_BRANCH_CHANGED'}
$body=$body.Replace($old,$new)
$null=New-Item -ItemType Directory -Path (Join-Path $stage 'Build') -Force
$staged=Join-Path $stage 'MonsterThread.cs'
[IO.File]::WriteAllText($staged,$body,$utf)
$rsp=[IO.File]::ReadAllText((Join-Path $prior 'Game.rsp'))
$oldSource='"'+$original+'"'
$oldOutput='/out:"'+(Join-Path $prior 'Build\Albetros.Game.exe')+'"'
if([regex]::Matches($rsp,[regex]::Escape($oldSource)).Count -ne 1 -or [regex]::Matches($rsp,[regex]::Escape($oldOutput)).Count -ne 1){throw 'T16_CUMULATIVE_RSP_CHANGED'}
$rsp=$rsp.Replace($oldSource,'"'+$staged+'"').Replace($oldOutput,'/out:"'+(Join-Path $stage 'Build\Albetros.Game.exe')+'"')
$rspPath=Join-Path $stage 'Game.rsp'
[IO.File]::WriteAllText($rspPath,$rsp,$utf)
$messages=@(& $compiler '/noconfig' ('@'+$rspPath) 2>&1)
if($LASTEXITCODE -ne 0){$messages|Select-Object -Last 12;throw 'T16_GAME_COMPILE_FAILED'}
$warningCount=@($messages|Where-Object {$_ -match ': warning CS\d+'}).Count
$game=Join-Path $stage 'Build\Albetros.Game.exe'
if(!(Test-Path -LiteralPath $game)){throw 'T16_GAME_MISSING'}
$checks=@'
using System;
class Monster {
 public bool Alive;
 public DateTime ReadytoBeRevived;
 public int RespawnRate;
 public int Revived;
 public void Revive(){Revived++;Alive=true;}
}
class Program {
 static int count;
 static void Assert(bool value,string label){if(!value)throw new Exception(label);count++;}
 static void Guard(Monster m){SOURCE_GUARD}
 static void Normal(Monster m){SOURCE_NORMAL}
 static int Main(){
  try {
   var g=new Monster{ReadytoBeRevived=DateTime.Now.AddSeconds(-2)};
   var n=new Monster{ReadytoBeRevived=DateTime.Now.AddSeconds(-2)};
   Guard(g);Normal(n);Assert(g.Revived==1 && n.Revived==1,"both_due");
   g=new Monster{ReadytoBeRevived=DateTime.Now.AddSeconds(120)};
   n=new Monster{ReadytoBeRevived=DateTime.Now.AddSeconds(120)};
   Guard(g);Normal(n);Assert(g.Revived==0 && n.Revived==0,"not_due");
   g=new Monster{Alive=true,ReadytoBeRevived=DateTime.Now.AddSeconds(-120)};
   n=new Monster{Alive=true,ReadytoBeRevived=DateTime.Now.AddSeconds(-120)};
   Guard(g);Normal(n);Assert(g.Revived==0 && n.Revived==0,"already_alive");
   g=new Monster{ReadytoBeRevived=DateTime.Now.AddSeconds(-120)};
   n=new Monster{ReadytoBeRevived=DateTime.Now.AddSeconds(-120)};
   Guard(g);Normal(n);Assert(g.Revived==1 && n.Revived==1,"overdue");
   Console.WriteLine("T16_RESPAWN_SOURCE_FIXTURE_PASS "+count);return 0;
  }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
 }
}
'@
$found=[regex]::Matches($body,'if \(!m\.Alive && DateTime\.Now > m\.ReadytoBeRevived[^\r\n]*\) \{ m\.Revive\(\); \}')
if($found.Count -ne 2 -or $found[0].Value -ne $new -or $found[1].Value -ne $new){throw 'T16_SOURCE_EXTRACT_FAILED'}
$checks=$checks.Replace('SOURCE_GUARD',$found[0].Value).Replace('SOURCE_NORMAL',$found[1].Value)
$fixtureSrc=Join-Path $stage 'RespawnUnifiedFixture.cs'
$fixtureExe=Join-Path $stage 'RespawnUnifiedFixture.exe'
[IO.File]::WriteAllText($fixtureSrc,$checks,$utf)
$compiled=@(& $compiler '/noconfig' '/target:exe' ('/out:'+$fixtureExe) $fixtureSrc 2>&1)
if($LASTEXITCODE -ne 0){$compiled|Select-Object -Last 10;throw 'T16_FIXTURE_COMPILE_FAILED'}
$tested=@(& $fixtureExe 2>&1)
if($LASTEXITCODE -ne 0 -or $tested -notcontains 'T16_RESPAWN_SOURCE_FIXTURE_PASS 4'){$tested|Select-Object -Last 10;throw 'T16_FIXTURE_FAILED'}
$receipt=[ordered]@{
 Unit='T16';Status='PASS';SourceSHA256=(Get-FileHash -LiteralPath $staged).Hash
 StagedGameSHA256=(Get-FileHash -LiteralPath $game).Hash
 CumulativeGame='BUILD_PASS';Warnings=$warningCount;Fixture='PASS:4'
 GameplayRule='Both workers use the sole ReadytoBeRevived deadline'
 Client='UNCHANGED';RuntimePromotion='NOT_PERFORMED';Scope='P6 guard respawn schedule, not whole package'
}
[IO.File]::WriteAllText((Join-Path $stage 'T16-result.json'),($receipt|ConvertTo-Json -Depth 4),$utf)
Write-Output "T16_BUILD_FIXTURE_PASS_4 WARNINGS=$warningCount"
