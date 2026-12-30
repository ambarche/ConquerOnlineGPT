# D29-LOTTERY (LK1) regression: the Lottery Center (map 700) as the server builds it today. Calls the real Lottery
# class of the built Game server and reads the source. Covered: JewelerSun 3953 at 34,47 and LadyLuck 924 at 40,50,
# nobody on the way in at 40,47, JewelerSun answers with the page of GemComposer 2065, LadyLuck inside leads back to
# the Market 205,196, LadyLuck in the Market sends in to 40,47, the eight LuckyBoxes, the prize table edges, the daily
# limit by VIP and the price. Not covered: the Gems-only Forging window (FG2, a Codex unit), CollectorWong (waits for
# NE7) and a real round in the client [UNVERIFIED]. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-LOTTERY.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$lottery = $game.GetTypes() | ? { $_.Name -eq 'Lottery' -and $_.GetMethod('Attendants', $all) } | Select -First 1
function L([string]$m, [object[]]$a = @()) { $lottery.GetMethod($m, $all).Invoke($null, $a) }

$staff = @(L 'Attendants')
$sun = $staff | ? { $_.UID -eq 3953 }; $lady = $staff | ? { $_.UID -eq 924 }
Check "D29-LOTTERY two attendants: JewelerSun at 34,47 and LadyLuck at 40,50 ($($staff.Count))" ($staff.Count -eq 2 -and $sun.X -eq 34 -and $sun.Y -eq 47 -and $lady.X -eq 40 -and $lady.Y -eq 50)
Check 'D29-LOTTERY nobody stands on the way in at 40,47' (@($staff | ? { $_.X -eq 40 -and $_.Y -eq 47 }).Count -eq 0)
Check 'D29-LOTTERY the names are those of the client' ($sun.Name -eq 'JewelerSun' -and $lady.Name -eq 'LadyLuck')

$boxes = @(5669..5681 | ? { L 'IsBox' @([uint32]$_) })
Check "D29-LOTTERY eight LuckyBoxes: 5669-5671 and 5675-5679 ($($boxes -join ','))" (($boxes -join ',') -eq '5669,5670,5671,5675,5676,5677,5678,5679')
$total = [int]$lottery.GetField('Total', $all).GetValue($null)
Check "D29-LOTTERY the prize table covers every roll from 0 to $($total - 1) and nothing outside it" ([uint32](L 'Prize' @(0)) -eq 1088001 -and [uint32](L 'Prize' @($total - 1)) -eq 700073 -and [uint32](L 'Prize' @($total)) -eq 0 -and [uint32](L 'Prize' @(-1)) -eq 0)
$empty = 0; for ($r = 0; $r -lt $total; $r += 7) { if ([uint32](L 'Prize' @($r)) -eq 0) { $empty++ } }
Check "D29-LOTTERY no roll inside the table gives nothing ($empty)" ($empty -eq 0)
Check 'D29-LOTTERY ten boxes a day, ten more for each VIP level' ([int](L 'DailyBoxes' @([byte]0)) -eq 10 -and [int](L 'DailyBoxes' @([byte]1)) -eq 20 -and [int](L 'DailyBoxes' @([byte]6)) -eq 70)
Check 'D29-LOTTERY a box costs 27 CPs on map 700' ([uint32]$lottery.GetField('Price', $all).GetValue($null) -eq 27 -and [uint16]$lottery.GetField('Map', $all).GetValue($null) -eq 700)

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Npc.cs'))
Check 'D29-LOTTERY JewelerSun answers with the page of GemComposer 2065' ($src.Contains('uint scriptId = npcID == Lottery.JewelerSun && user.UsesNative5987Game ? 2065u : npcID;'))
$inside = $src.Substring($src.IndexOf('private static void TalkInsideLady(Player user, uint option)')); $inside = $inside.Substring(0, $inside.IndexOf('private static void TalkLadyLuck('))
Check 'D29-LOTTERY LadyLuck inside answers only on map 700, explains the rules and leads back to the Market 205,196' ($inside.Contains('if (user.MapID != Lottery.Map) return;') -and $inside.Contains('"I wanna leave here.", 1, "Tell me more about it please.", 2') -and $inside.Contains('user.ChangeMap(205, 196, 1036)'))
$db = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Database\Database.cs'))
Check 'D29-LOTTERY LadyLuck in the Market sends in to the way in at 40,47' ($db.Contains('if (npc == NpcServices.LadyLuck && option == 1) return new PaidNpcService(Lottery.Map,40,47,0,0,true);'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
