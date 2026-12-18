$ErrorActionPreference='Stop'
$base='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$fixture=Join-Path $base 'T59-MagicTargetAdmission-20261218'
$source='D:\CQ GPT\Albetros1.1 source\Albetros.Game\Handlers\Attack\Handler.cs'
if(Test-Path $fixture){throw 'Existing T59 candidate; refuse overwrite'}
$contents=[IO.File]::ReadAllText($source)
$start=$contents.IndexOf('Entity Target = user;')
$end=$contents.IndexOf('SpellInformation spell = null;',$start)
if($start -lt 0 -or $end -le $start){throw 'Source target block not found'}
$block=$contents.Substring($start,$end-$start).TrimEnd()
foreach($mark in @('user.Map.Search<Entity>(packet.TargetId)','Target == null','(user as Player).AttackPacket = null;')){
 if(-not $block.Contains($mark)){throw ('Source contract drift '+$mark)}
}
$code=@'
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
 /*EXACT_SOURCE_TARGET_BLOCK*/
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
'@
if($code.IndexOf('/*EXACT_SOURCE_TARGET_BLOCK*/') -lt 0){throw 'Marker missing'}
$code=$code.Replace('/*EXACT_SOURCE_TARGET_BLOCK*/',$block)
New-Item -ItemType Directory $fixture -Force|Out-Null
$file=Join-Path $fixture 'T59.TargetGate.cs'
[IO.File]::WriteAllText($file,$code,(New-Object Text.UTF8Encoding($false)))
& 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' /nologo /warnaserror+ /target:exe /optimize+ ("/out:"+(Join-Path $fixture 'T59.TargetGate.exe')) $file 2>&1|Set-Content (Join-Path $fixture 'T59.Build.log')
if($LASTEXITCODE){Get-Content (Join-Path $fixture 'T59.Build.log') -Tail 4;throw 'T59 build failed'}
$tests=& (Join-Path $fixture 'T59.TargetGate.exe') 2>&1
$tests|Set-Content (Join-Path $fixture 'T59.Result.log')
if($LASTEXITCODE){$tests|Select-Object -Last 5;throw 'T59 test failed'}
$tests|Select-Object -Last 2
'T59_BUILD=PASS'
'T59_SOURCE_SHA256='+(Get-FileHash $source -Algorithm SHA256).Hash
