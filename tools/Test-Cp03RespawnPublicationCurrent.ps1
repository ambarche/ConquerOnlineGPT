[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$source='D:\CQ GPT\Albetros-Validation\Native5987-CumulativeSourceReview-20261207\after\Objects\Monster.cs'
$rsp=Join-Path $cp 'Combat5517-Portal5517\Game.rsp'
$stage=Join-Path $cp 'MonsterRespawnPublicationFixture'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object Text.UTF8Encoding($false)
if(!([IO.File]::ReadAllText($rsp)).Contains('"'+$source+'"')){throw 'T41_CUMULATIVE_SOURCE_MISMATCH'}
$text=[IO.File]::ReadAllText($source)
$m=[regex]::Matches($text,'(?ms)^        private void BroadcastToScreen\(byte\[\] data, RespawnPublication publication\)\s*\{.*?^        \}')
if($m.Count -ne 1 -or !$m[0].Value.Contains('role.RemoveFromScreenMobList(UID);') -or !$m[0].Value.Contains('role.AddToScreenMobList(UID, true);')){throw 'T41_PUBLICATION_NOT_EXTRACTED'}
$fixture=@'
using System;
using System.Linq;
using System.Collections.Generic;
interface ILocatableObject {}
class MapStub {
 public List<ILocatableObject> Observers=new List<ILocatableObject>();
 public IEnumerable<ILocatableObject> QueryScreen(Monster mob){return Observers;}
}
class Client {public bool Connected=true;}
class Player:ILocatableObject {
 public bool FinishedLogin=true, UsesNative5987Game=true, Spawned;
 public Client Client=new Client();
 public MapStub Map;
 public int Adds,Removes,Sends;
 public void RemoveFromScreenMobList(uint id) {Removes++;Spawned=false;}
 public void AddToScreenMobList(uint id,bool sendMsg){Adds++;Spawned=true;}
 public bool HasNativeMonsterSpawn(Monster mob){return Spawned;}
 public void Send(byte[] packet){Sends++;}
}
static class CombatDiagnostic{public static void Wire(Player role,byte[] data,string phase){}}
static class ByteExt{public static byte[] UnsafeClone(this byte[] b){return b==null?null:(byte[])b.Clone();}}
class Monster {
 public uint UID=400001;
 public MapStub Map;
 private enum RespawnPublication {None,Remove,Spawn,Followup}
 EXTRACTED_METHOD
 public void Test(byte[] data,int kind){BroadcastToScreen(data,(RespawnPublication)kind);}
}
class Fixture {
 static int count;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;}
 static int Main(){
 try {
 var map=new MapStub();var p=new Player{Map=map,Spawned=true};map.Observers.Add(p);
 var mob=new Monster{Map=map};var frame=new byte[]{1,2,3};
 mob.Test(frame,1);Check(p.Removes==1&&p.Adds==0&&p.Sends==0,"remove");
 mob.Test(frame,2);Check(p.Adds==1&&p.Sends==0,"spawn");
 p.Spawned=false;mob.Test(frame,3);Check(p.Sends==0,"followup_requires_spawn");
 p.Spawned=true;mob.Test(frame,3);Check(p.Sends==1,"followup_sent");
 p.Map=new MapStub();mob.Test(frame,1);Check(p.Removes==1,"foreign_map_skipped");
 p.Map=map;p.Client.Connected=false;mob.Test(frame,1);Check(p.Removes==1,"disconnected_skipped");
 p.Client.Connected=true;mob.Test(frame,0);Check(p.Sends==2,"ordinary_sent");
 p.Spawned=false;var move=new byte[32];BitConverter.GetBytes((ushort)24).CopyTo(move,0);BitConverter.GetBytes((ushort)10005).CopyTo(move,2);BitConverter.GetBytes(mob.UID).CopyTo(move,8);
 mob.Test(move,0);Check(p.Adds==2&&p.Sends==2,"move_preceded_by_spawn");
 p.FinishedLogin=false;mob.Test(frame,2);Check(p.Adds==2,"unfinished_skipped");
 p.FinishedLogin=true;p.UsesNative5987Game=false;mob.Test(frame,2);Check(p.Sends==3,"legacy_send_passthrough");
 Console.WriteLine("T41_CUMULATIVE_RESPAWN_PUBLICATION_PASS "+count);return 0;
 }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
 }
}
'@
$null=New-Item -Path $stage -ItemType Directory -Force
$fixtureSrc=Join-Path $stage 'CumulativeRespawnPublicationFixture.cs'
$fixtureExe=Join-Path $stage 'CumulativeRespawnPublicationFixture.exe'
[IO.File]::WriteAllText($fixtureSrc,$fixture.Replace('EXTRACTED_METHOD',$m[0].Value),$utf)
$out=@(& $compiler '/noconfig' '/reference:System.Core.dll' '/target:exe' ('/out:'+$fixtureExe) $fixtureSrc 2>&1)
if($LASTEXITCODE -ne 0){$out|Select-Object -Last 13;throw 'T41_COMPILE_FAILED'}
$result=@(& $fixtureExe 2>&1)
if($LASTEXITCODE -ne 0 -or $result -notcontains 'T41_CUMULATIVE_RESPAWN_PUBLICATION_PASS 10'){$result|Select-Object -Last 13;throw 'T41_FIXTURE_FAILED'}
$receipt=[ordered]@{Unit='T41';Status='PASS';Fixture='PASS:10';SourceSHA256=(Get-FileHash -LiteralPath $source).Hash;Method='BroadcastToScreen(byte[], RespawnPublication) directly extracted';Covered='Remove, Spawn, Followup, disconnected/map/session guards, move-first spawn';LiveNativeClient='UNVERIFIED';NativeProtocol='UNCHANGED';SqlTouched=$false}
[IO.File]::WriteAllText((Join-Path $stage 'T41-result.json'),($receipt|ConvertTo-Json -Depth 3),$utf)
'T41_CUMULATIVE_RESPAWN_PUBLICATION_PASS_10'
