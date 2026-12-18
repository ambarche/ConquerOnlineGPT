$ErrorActionPreference='Stop'
$source='D:\CQ GPT\Albetros1.1 source\Albetros.Game\Handlers\Attack\Handler.cs'
$folder='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\T58-ExactAttackDispatch-20261218'
if(Test-Path $folder){throw 'T58 fixture exists; no overwrite'}
$body=[IO.File]::ReadAllText($source)
$start=$body.IndexOf('switch (packet.Action)')
if($start -lt 0){throw 'Attack dispatch source not found'}
$open=$body.IndexOf('{',$start);$depth=0;$end=-1
for($i=$open;$i -lt $body.Length;$i++){
 if($body[$i] -eq '{'){$depth++}
 elseif($body[$i] -eq '}'){$depth--;if($depth -eq 0){$end=$i;break}}
}
if($end -lt 0){throw 'Dispatch switch not terminated'}
$block=$body.Substring($start,$end-$start+1)
foreach($needle in @('InteractAction.Attack','InteractAction.MagicAttack','InteractAction.Shoot','ProcessMeleeAttack','ProcessMagicAttack','ProcessArcherAttack')){
 if(-not $block.Contains($needle)){throw ('Source contract drift '+$needle)}
}
$fixture=@'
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
  /*SOURCE_SWITCH*/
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
'@
if($fixture.IndexOf('/*SOURCE_SWITCH*/') -lt 0){throw 'Fixture token missing'}
$fixture=$fixture.Replace('/*SOURCE_SWITCH*/',$block)
New-Item -ItemType Directory -Path $folder -Force|Out-Null
$src=Join-Path $folder 'T58.SourceDispatch.cs'
[IO.File]::WriteAllText($src,$fixture,(New-Object Text.UTF8Encoding($false)))
$csc='C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $csc /nologo /warnaserror+ /target:exe /optimize+ ("/out:"+(Join-Path $folder 'T58.SourceDispatch.exe')) $src 2>&1|Set-Content (Join-Path $folder 'T58.Build.log')
if($LASTEXITCODE){Get-Content (Join-Path $folder 'T58.Build.log') -Tail 4;throw 'T58 compilation failed'}
$result=& (Join-Path $folder 'T58.SourceDispatch.exe') 2>&1
$result|Set-Content (Join-Path $folder 'T58.Result.log')
if($LASTEXITCODE){$result|Select-Object -Last 5;throw 'T58 fixture failed'}
$result|Select-Object -Last 2
'T58_SOURCE_SHA256='+(Get-FileHash $source -Algorithm SHA256).Hash
'T58_BUILD=PASS'
