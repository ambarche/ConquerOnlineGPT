[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$previous=Join-Path $cp 'Combat5517-Away5517'
$stage=Join-Path $cp 'Combat5517-Portal5517'
$original=Join-Path $previous 'PacketHandler.cs'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object Text.UTF8Encoding($false)
if((Get-FileHash -LiteralPath $original).Hash -ne '5B840FCCD1EF2853A116943675BBF23E388F112112C505721FC1BABEFACC8ECD'){throw 'T28_STAGED_SOURCE_CHANGED'}
$body=[IO.File]::ReadAllText($original)
$start=$body.IndexOf('case DataAction.ChangeMap://portal')
$end=$body.IndexOf('                                    #endregion', $start)
if($start -lt 0 -or $end -le $start -or $body.IndexOf('case DataAction.ChangeMap://portal',$start+1) -ge 0){throw 'T28_PORTAL_CASE_CHANGED'}
$old=$body.Substring($start,$end-$start)
if(!$old.Contains('user.ChangeMap(400, 400, 1002)') -or !$old.Contains('<= 5') -or !$old.Contains('bool Failed = true;')){throw 'T28_EXPECTED_BUG_NOT_PRESENT'}
$replace=@'
case DataAction.ChangeMap:// portal; native dispatch/framing remains unchanged
                                        {
                                            if (!user.ContainsFlag1(Effect1.Vortex))
                                                user.AttackPacket = null;
                                            bool accepted = false;
                                            if (IsQualifiedPortalRequest(user, receive.Data1Low, receive.Data1High))
                                            {
                                                uint destinationMap;
                                                ushort destinationX, destinationY;
                                                if (Handlers.Portal.FindPortal((uint)user.Map.ID,
                                                    receive.Data1Low, receive.Data1High,
                                                    out destinationMap, out destinationX, out destinationY) &&
                                                    destinationMap > 0 && destinationMap <= Int32.MaxValue &&
                                                    Kernel.DmapHandler.Maps.ContainsKey((int)destinationMap) &&
                                                    Kernel.DmapHandler.Maps[(int)destinationMap].Check(destinationX, destinationY))
                                                    accepted = user.ChangeMap(destinationX, destinationY, destinationMap);
                                            }
                                            if (!accepted)
                                                Console.WriteLine("PORTAL_REQUEST_REJECTED");
                                            break;
                                        }
'@
$body=$body.Substring(0,$start)+$replace+[Environment]::NewLine+$body.Substring($end)
$anchor='        internal static bool IsWalkableSpawn('
if([regex]::Matches($body,[regex]::Escape($anchor)).Count -ne 1){throw 'T28_HELPER_ANCHOR_CHANGED'}
$helper=@'
        internal static bool IsQualifiedPortalRequest(Player player, ushort x, ushort y)
        {
            return player != null && player.Map != null && player.FinishedLogin &&
                player.Alive && player.CanAcceptSessionInput() &&
                Calculations.Movement.Distance(player.X, player.Y, x, y) <= 2;
        }
'@
$body=$body.Replace($anchor,$helper+[Environment]::NewLine+$anchor)
$null=New-Item -Path (Join-Path $stage 'Build') -ItemType Directory -Force
$patched=Join-Path $stage 'PacketHandler.cs'
[IO.File]::WriteAllText($patched,$body,$utf)
$rsp=[IO.File]::ReadAllText((Join-Path $previous 'Game.rsp'))
$oldToken='"'+$original+'"'
$oldOutput='/out:"'+(Join-Path $previous 'Build\Albetros.Game.exe')+'"'
if([regex]::Matches($rsp,[regex]::Escape($oldToken)).Count -ne 1 -or [regex]::Matches($rsp,[regex]::Escape($oldOutput)).Count -ne 1){throw 'T28_RSP_CHANGED'}
$rsp=$rsp.Replace($oldToken,'"'+$patched+'"').Replace($oldOutput,'/out:"'+(Join-Path $stage 'Build\Albetros.Game.exe')+'"')
$rspPath=Join-Path $stage 'Game.rsp'
[IO.File]::WriteAllText($rspPath,$rsp,$utf)
$build=@(& $compiler '/noconfig' ('@'+$rspPath) 2>&1)
if($LASTEXITCODE -ne 0){$build|Select-Object -Last 14;throw 'T28_GAME_BUILD_FAILED'}
$game=Join-Path $stage 'Build\Albetros.Game.exe'
if(!(Test-Path -LiteralPath $game)){throw 'T28_GAME_MISSING'}
$h=[regex]::Matches($body,'(?ms)^        internal static bool IsQualifiedPortalRequest\(Player player, ushort x, ushort y\)\s*\{.*?^        \}')
if($h.Count -ne 1){throw 'T28_SOURCE_EXTRACTION_FAILED'}
$tests=@'
using System;
class Map { }
class Player {
 internal Map Map=new Map();
 internal bool FinishedLogin=true, Alive=true, Owner=true;
 internal int X=10,Y=10;
 internal bool CanAcceptSessionInput(){return Owner;}
}
static class Calculations {
 internal static class Movement {
  internal static int Distance(int x,int y,int a,int b){return Math.Max(Math.Abs(a-x),Math.Abs(b-y));}
 }
}
class Test {
 static int n;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;}
 static int Main(){
  try{
   Player p=new Player();
   Check(PacketHandler.IsQualifiedPortalRequest(p,10,10),"same_tile");
   Check(PacketHandler.IsQualifiedPortalRequest(p,12,12),"range_two");
   Check(!PacketHandler.IsQualifiedPortalRequest(p,13,10),"range_three");
   Check(!PacketHandler.IsQualifiedPortalRequest(null,10,10),"null_player");
   p.Map=null;Check(!PacketHandler.IsQualifiedPortalRequest(p,10,10),"null_map");
   p.Map=new Map();p.Owner=false;Check(!PacketHandler.IsQualifiedPortalRequest(p,10,10),"stale_owner");
   p.Owner=true;p.Alive=false;Check(!PacketHandler.IsQualifiedPortalRequest(p,10,10),"dead_player");
   p.Alive=true;p.FinishedLogin=false;Check(!PacketHandler.IsQualifiedPortalRequest(p,10,10),"not_logged_in");
   Console.WriteLine("T28_PORTAL_ACTIVATION_FIXTURE_PASS "+n);return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
 }
}
'@
$fixtureSrc=Join-Path $stage 'PortalGuardFixture.cs'
$fixtureExe=Join-Path $stage 'PortalGuardFixture.exe'
[IO.File]::WriteAllText($fixtureSrc,('using System;'+[Environment]::NewLine+'static class PacketHandler {'+[Environment]::NewLine+$h[0].Value+[Environment]::NewLine+'}'+[Environment]::NewLine+($tests -replace '(?m)^using System;\r?\n','')),$utf)
$fbuild=@(& $compiler '/noconfig' '/target:exe' ('/out:'+$fixtureExe) $fixtureSrc 2>&1)
if($LASTEXITCODE -ne 0){$fbuild|Select-Object -Last 14;throw 'T28_FIXTURE_BUILD_FAILED'}
$tested=@(& $fixtureExe 2>&1)
if($LASTEXITCODE -ne 0 -or $tested -notcontains 'T28_PORTAL_ACTIVATION_FIXTURE_PASS 8'){$tested|Select-Object -Last 10;throw 'T28_FIXTURE_FAILED'}
$receipt=[ordered]@{Unit='T28';Status='PASS';Scope='zf5517 portal distance/invalid destination safety with Native5987 protocol untouched';CumulativeGameBuild='PASS';Warnings=@($build|Where-Object {$_ -match ': warning CS\d+'}).Count;Fixture='PASS:8';GameSHA256=(Get-FileHash -LiteralPath $game).Hash;StagedSourceSHA256=(Get-FileHash -LiteralPath $patched).Hash;NativePortalsRuntime='UNVERIFIED';RuntimePromotion='NOT_PERFORMED';NativeClient='UNCHANGED'}
[IO.File]::WriteAllText((Join-Path $stage 'T28-result.json'),($receipt|ConvertTo-Json -Depth 3),$utf)
Write-Output 'T28_ZF5517_PORTAL_BUILD_AND_FIXTURE_PASS_8'
