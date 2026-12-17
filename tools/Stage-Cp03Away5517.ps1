[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$previous=Join-Path $cp 'Combat5517-MagicPower'
$stage=Join-Path $cp 'Combat5517-Away5517'
$original='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\MergedSource\Albetros.Game\Packet\PacketHandler.cs'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object Text.UTF8Encoding($false)
if((Get-FileHash -LiteralPath $original).Hash -ne 'FFC983D6827F0DBC4A421019D1F03E91CBDFF04899425D042D055508F82ACB12'){throw 'T22_ORIGINAL_HANDLER_CHANGED'}
$body=[IO.File]::ReadAllText($original)
$old='return wasAway && current == ConquerAction.Sit ? ConquerAction.None : current;'
if([regex]::Matches($body,[regex]::Escape($old)).Count -ne 1){throw 'T22_POSTURE_BRANCH_CHANGED'}
$body=$body.Replace($old,'return ConquerAction.None; // zf5517 AWAY=false forces STAND (server action).')
$old='user.Action = NativeAwayPosture(user.Alive, user.Away, away, user.Action);'
if([regex]::Matches($body,[regex]::Escape($old)).Count -ne 1){throw 'T22_REQUEST_GUARD_CHANGED'}
$new='if (away || user.Away || explicitRequest)'+[Environment]::NewLine+
     '                user.Action = NativeAwayPosture(user.Alive, user.Away, away, user.Action);'
$body=$body.Replace($old,$new)
$null=New-Item -Path (Join-Path $stage 'Build') -ItemType Directory -Force
$patched=Join-Path $stage 'PacketHandler.cs'
[IO.File]::WriteAllText($patched,$body,$utf)
$rsp=[IO.File]::ReadAllText((Join-Path $previous 'Game.rsp'))
$oldToken='"'+$original+'"'
$oldOutput='/out:"'+(Join-Path $previous 'Build\Albetros.Game.exe')+'"'
if([regex]::Matches($rsp,[regex]::Escape($oldToken)).Count -ne 1 -or [regex]::Matches($rsp,[regex]::Escape($oldOutput)).Count -ne 1){throw 'T22_RSP_CHANGED'}
$rsp=$rsp.Replace($oldToken,'"'+$patched+'"').Replace($oldOutput,'/out:"'+(Join-Path $stage 'Build\Albetros.Game.exe')+'"')
$rspPath=Join-Path $stage 'Game.rsp'
[IO.File]::WriteAllText($rspPath,$rsp,$utf)
$buildLines=@(& $compiler '/noconfig' ('@'+$rspPath) 2>&1)
if($LASTEXITCODE -ne 0){$buildLines|Select-Object -Last 14;throw 'T22_GAME_COMPILE_FAILED'}
$game=Join-Path $stage 'Build\Albetros.Game.exe'
if(!(Test-Path -LiteralPath $game)){throw 'T22_GAME_MISSING'}
$hPattern='(?ms)^        internal static ConquerAction NativeAwayPosture\(bool alive, bool wasAway, bool away, ConquerAction current\)\s*\{.*?^        \}'
$h=[regex]::Matches($body,$hPattern)
if($h.Count -ne 1){throw 'T22_HELPER_EXTRACTION_FAILED'}
if(!($body.Contains('if (away || user.Away || explicitRequest)'))){throw 'T22_NONEXPLICIT_PRESERVATION_MISSING'}
$tests=@'
using System;
enum ConquerAction {None=0,Sit=250,Dance=1}
class Fixture {
 static int count;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;}
 static int Main(){
  try{
   Check(Handler.NativeAwayPosture(true,false,true,ConquerAction.None)==ConquerAction.Sit,"away_forces_sit");
   Check(Handler.NativeAwayPosture(true,true,false,ConquerAction.Sit)==ConquerAction.None,"away_off_stand");
   Check(Handler.NativeAwayPosture(true,false,false,ConquerAction.Sit)==ConquerAction.None,"explicit_off_stands_manual_sit");
   Check(Handler.NativeAwayPosture(true,true,false,ConquerAction.Dance)==ConquerAction.None,"off_stands_other_posture");
   Check(Handler.NativeAwayPosture(true,false,false,ConquerAction.Dance)==ConquerAction.None,"off_stands_dance");
   Check(Handler.NativeAwayPosture(false,false,true,ConquerAction.None)==ConquerAction.None,"dead_away_rejected");
   Check(Handler.NativeAwayPosture(false,true,false,ConquerAction.Sit)==ConquerAction.Sit,"dead_posture_preserved");
   Check(Handler.NativeAwayPosture(true,false,false,ConquerAction.None)==ConquerAction.None,"stand_idempotent");
   Console.WriteLine("T22_ZF5517_AWAY_FIXTURE_PASS "+count);return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
 }
}
'@
$fixtureSrc=Join-Path $stage 'AwayPostureFixture.cs'
$fixtureExe=Join-Path $stage 'AwayPostureFixture.exe'
$fixtureBody='using System;'+[Environment]::NewLine+
    'static class Handler {'+[Environment]::NewLine+$h[0].Value+
    [Environment]::NewLine+'}'+[Environment]::NewLine+
    ($tests -replace '(?m)^using System;\r?\n','')
[IO.File]::WriteAllText($fixtureSrc,$fixtureBody,$utf)
$fixtureBuild=@(& $compiler '/noconfig' '/target:exe' ('/out:'+$fixtureExe) $fixtureSrc 2>&1)
if($LASTEXITCODE -ne 0){$fixtureBuild|Select-Object -Last 14;throw 'T22_FIXTURE_COMPILE_FAILED'}
$result=@(& $fixtureExe 2>&1)
if($LASTEXITCODE -ne 0 -or $result -notcontains 'T22_ZF5517_AWAY_FIXTURE_PASS 8'){$result|Select-Object -Last 12;throw 'T22_FIXTURE_FAILED'}
$receipt=[ordered]@{Unit='T22';Status='PASS';Scope='zf5517 away posture server rule with Native5987 admission/packet preserved';CumulativeGameBuild='PASS';Warnings=@($buildLines|Where-Object {$_ -match ': warning CS\d+'}).Count;Fixture='PASS:8';GameSHA256=(Get-FileHash -LiteralPath $game).Hash;StagedSourceSHA256=(Get-FileHash -LiteralPath $patched).Hash;RuntimePromotion='NOT_PERFORMED';NativeClient='UNCHANGED'}
[IO.File]::WriteAllText((Join-Path $stage 'T22-result.json'),($receipt|ConvertTo-Json -Depth 3),$utf)
Write-Output 'T22_ZF5517_AWAY_BUILD_AND_FIXTURE_PASS_8'
