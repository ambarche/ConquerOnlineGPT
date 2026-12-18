$ErrorActionPreference='Stop'
$source='D:\CQ GPT\Albetros1.1 source\Albetros.Game\Handlers\Attack\Handler.cs'
$root='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\T60-TargetPreflight-20261218'
if(Test-Path $root){throw 'Existing T60 unit, do not overwrite'}
$actual=[IO.File]::ReadAllText($source)
$start=$actual.IndexOf('if (attacker.UID == attacked.UID)')
$end=$actual.IndexOf('if (attacker is Player)',$start)
if($start -lt 0 -or $end -le $start){throw 'Original authorization guard not found'}
$guard=$actual.Substring($start,$end-$start).TrimEnd()
foreach($needle in @('attacker.UID == attacked.UID','!attacked.FinishedLogin','!attacked.Alive')){
 if(-not $guard.Contains($needle)){throw ('Source contract missing '+$needle)}
}
$fixture=@'
using System;
class Entity { internal uint UID;internal bool FinishedLogin=true,Alive=true; }
class Player:Entity {}
static class TargetAuthorization {
 internal static bool BasicEligibility(Entity attacker,Entity attacked) {
 /*EXACT_SOURCE*/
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
'@
if($fixture.IndexOf('/*EXACT_SOURCE*/') -lt 0){throw 'Missing fixture marker'}
$fixture=$fixture.Replace('/*EXACT_SOURCE*/',$guard)
New-Item -ItemType Directory -Path $root -Force|Out-Null
$path=Join-Path $root 'T60.TargetPreflight.cs'
[IO.File]::WriteAllText($path,$fixture,(New-Object Text.UTF8Encoding($false)))
& 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' /nologo /warnaserror+ /target:exe /optimize+ ("/out:"+(Join-Path $root 'T60.TargetPreflight.exe')) $path 2>&1|Set-Content (Join-Path $root 'T60.Build.log')
if($LASTEXITCODE){Get-Content (Join-Path $root 'T60.Build.log') -Tail 5;throw 'T60 fixture build failed'}
$r=& (Join-Path $root 'T60.TargetPreflight.exe') 2>&1
$r|Set-Content (Join-Path $root 'T60.Result.log')
if($LASTEXITCODE){$r|Select-Object -Last 4;throw 'T60 fixture tests failed'}
$r|Select-Object -Last 2
'T60_BUILD=PASS'
'T60_SOURCE_SHA256='+(Get-FileHash $source -Algorithm SHA256).Hash
