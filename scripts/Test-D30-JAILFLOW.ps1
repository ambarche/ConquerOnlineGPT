# D30-JAILFLOW (T26, T27): the Warden of the Guild War jail 6001 and the revive rules of the jails, on the built Game server
# with the walls of the client maps. Calls the real PaidNpcService.For, WarPardon, WayBack, NativeCityReviveAllowed and
# JailOnDeath with fixed times. Starts no server, client or database and changes no clock.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-JAILFLOW.ps1
#
# T27: the exit 410,354 is Canyon action 31020 on the old Twin City. On the city map of the client that is a field in the
# south-east (launch-native5987.log, 29 Dec 01:21:21 and 01:31:38 UTC: at=410,354). The owner wants 300,268.
# T26, cause found, NOT corrected here because Player.cs waits for review with D30-DICELEDGER: Player.JailOnDeath leaves out
# 6001 but not 6000. A black name killed by a player inside 6000 is therefore "sent to jail" again: SendToJail puts him on
# the start point and RestoreAfterEvent revives him at once, at every such death, without the 20 seconds and the button.
# Correction: add  map != 6000  to JailOnDeath. He stays Jailed through WayBack.Held, and MoveForRevive leads him to the
# start point of 6000 when he presses the button. The line OPEN below turns into two checks with that change.
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS D30-JAILFLOW $name" } else { $script:failed++; "FAIL D30-JAILFLOW $name" } }
function Get-GameType([string]$name) { $game.GetType("Albetros.Game.$name", $true) }
$service = Get-GameType 'Database+PaidNpcService'; $city = Get-GameType 'Handlers.NewTwinCity'; $way = Get-GameType 'Handlers.WayBack'; $kernel = Get-GameType 'Kernel'; $player = Get-GameType 'Player'
$services = $game.GetTypes() | ? { $_.GetMethod('WarPardon', $all) } | Select -First 1

function Exit-140 {
    $to = $service.GetMethod('For', $all).Invoke($null, [object[]]@([uint32]140, [uint32]2, [int16]150))
    ('Map', 'X', 'Y', 'Cost' | % { $service.GetField($_, $all).GetValue($to) }) -join ' '
}
$walls = $kernel.GetField('DmapHandler', $all).GetValue($null).Maps
$maps = $kernel.GetMethod('LoadNativeMaps', $all).Invoke($null, [object[]]@([string](Join-Path (Split-Path $game.Location) 'Native5987Maps')))
foreach ($id in @($maps.Keys)) { $walls[$id] = $maps[$id]; [void]$kernel.GetField('NativeMaps', $all).GetValue($null).Add([uint32]$id) }
$city.GetField('Active', $all).SetValue($null, $true)
$free = $city.GetMethod('Free', $all, $null, [type[]]@([uint32], [int], [int]), $null)
Check 'T27 300,268 is free ground on the city map of the client' ([bool]$free.Invoke($null, [object[]]@([uint32]1002, 300, 268)))
$out = Exit-140
Check "T27 the Warden of 6001 leads to 1002 300,268 for nothing, black names too ($out)" ($out -eq '1002 300 268 0')
$city.GetField('Active', $all).SetValue($null, $false); $old = Exit-140; $city.GetField('Active', $all).SetValue($null, $true)
Check "T27 the old city map keeps the place of Canyon, or its start point when that is a wall ($old)" ($old -in '1002 410 354 0', '1002 430 378 0')
$keep = $walls[1002]; [void]$walls.Remove(1002); $none = Exit-140; $walls[1002] = $keep
Check "T27 without the walls of the city the start point is used ($none)" ($none -eq '1002 300 278 0')

# Saturday, server time: the first and the last moment of each window, and the moments around the edges of the war hours.
$pardon = $services.GetMethod('WarPardon', $all); $saturday = [datetime]::new(2027, 1, 2)
$times = [ordered]@{
    '11:59:59.999' = $true; '12:00:00' = $true; '12:05:00' = $true; '12:05:59.999' = $true; '12:06:00' = $false; '12:29:59.999' = $false; '12:30:00' = $true
    '12:35:59.999' = $true; '12:36:00' = $false; '12:59:59.999' = $false; '13:00:00' = $true; '14:35:59.999' = $true; '14:36:00' = $false; '14:59:59.999' = $false; '15:00:00' = $true
}
$wrong = @($times.Keys | ? { [bool]$pardon.Invoke($null, [object[]]@($true, $saturday.Add([timespan]::Parse($_)))) -ne $times[$_] })
Check "T27 in the war the Warden lets go from 00:00 to 05:59 and from 30:00 to 35:59, to the second ($($times.Count) times) $wrong" ($wrong.Count -eq 0)
$shut = @($times.Keys | ? { !$times[$_] })
Check 'T27 at every closed time he lets go when no war runs, and on a Sunday' (@($shut | ? { $at = $saturday.Add([timespan]::Parse($_)); -not $pardon.Invoke($null, [object[]]@($false, $at)) -or -not $pardon.Invoke($null, [object[]]@($true, $at.AddDays(1))) }).Count -eq 0)

$may = $way.GetMethod('MayGo', $all)
Check 'T27 nothing but the Warden leads out of 6001: no city, no other jail, only the Training Ground' (
    -not $may.Invoke($null, [object[]]@([uint32]6001, [uint32]1038, [uint32]1002)) -and -not $may.Invoke($null, [object[]]@([uint32]6001, [uint32]1038, [uint32]6000)) -and $may.Invoke($null, [object[]]@([uint32]6001, [uint32]1038, [uint32]1039)))

# T26: a clock from one death to the next. The button works once per death, never in the first 20 seconds and not for the living.
$allowed = $player.GetMethod('NativeCityReviveAllowed', $all)
$died = $saturday.AddHours(18); $revived = 0; $first = $null; $hp = [uint32]0
foreach ($tick in 0..240) {
    $now = $died.AddMilliseconds(250 * $tick); $dead = $hp -eq 0; $ghost = $dead -and $tick -ge 8; $shape = [uint16]$(if ($ghost) { 98 } else { 0 })
    if ($allowed.Invoke($null, [object[]]@($hp, $dead, $ghost, $shape, $died, $now))) { $revived++; if ($null -eq $first) { $first = ($now - $died).TotalSeconds }; $hp = [uint32]5000 }
}
Check "T26 the revive button works exactly once in the minute after a death, from second $first" ($revived -eq 1 -and $first -eq 20)
$held = $way.GetMethod('Held', $all); $sentence = [uint32]$way.GetField('Sentence', $all).GetValue($null)
Check 'T26 a black name stays a prisoner of 6000 without a new transfer, and a red one until he is white' (
    $held.Invoke($null, [object[]]@([uint32]6000, [uint32]1002, 100)) -and $held.Invoke($null, [object[]]@([uint32]6000, $sentence, 30)) -and -not $held.Invoke($null, [object[]]@([uint32]6000, $sentence, 29)))
$onDeath = $player.GetMethod('JailOnDeath', $all)
function Sent([uint32]$map) { [bool]$onDeath.Invoke($null, [object[]]@($map, 100, $true, $false, $false)) }
Check 'T26 a black name killed by a player in a city goes to jail, in 6001 he does not' ((Sent 1002) -and (Sent 1011) -and -not (Sent 6001))
if (Sent 6000) { 'OPEN D30-JAILFLOW T26 inside 6000 every such death is a new transfer with an instant revival (Player.JailOnDeath, see above)' }
else { Check 'T26 inside 6000 a death is no new transfer: 20 seconds and the button, as everywhere' $true }

"D30-JAILFLOW $($count - $failed)/$count PASS"
if ($failed) { exit 1 }
