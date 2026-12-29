# D29-GW (GW1-3): regression harness of the guild war rules that need no world. Calls the real GuildWar methods of the
# built Game server on raw gates, guilds and players. Covered: the Saturday 12:00-15:00 window, which uids are
# objectives, gate life 5000000 for the shut 6701 (mesh 241) and 6702 (mesh 271) of map 1038 only, open-gate meshes
# 251 and 287, guild score (a third of the damage, all of it for the hit that destroys), deleted guilds, the XP circle
# point, silver only with another public address on the map, free rides for the holder. Not covered here: stale
# leader and deputy dialogs, collision, pole protection in a live fight, 1038 drops, winner persistence and the title
# at login [UNVERIFIED]; Test-NativeItems GW2 covers the weekly start and stop. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-GW.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType }; throw "no field $name" }
$war = $game.GetType('Albetros.Game.GuildWar', $true)
function W([string]$m, [object[]]$a) { $war.GetMethod($m, $all).Invoke($null, $a) }
$sobType = $game.GetType('Albetros.Game.SOB', $true)
$guildType = $game.GetTypes() | ? { $_.Name -eq 'Guild' -and $_.FullName -like '*Structures*' } | Select -First 1
$playerType = $game.GetType('Albetros.Game.Player', $true)

$sat = [datetime]::new(2026, 12, 26, 12, 0, 0)
Check 'D29-GW the war runs on Saturday from 12:00 to 14:59 only' ((W 'Scheduled' @($sat)) -and (W 'Scheduled' @($sat.AddMinutes(179))) -and -not (W 'Scheduled' @($sat.AddHours(3))) -and -not (W 'Scheduled' @($sat.AddMinutes(-1))) -and -not (W 'Scheduled' @($sat.AddDays(-1).AddHours(1))))
Check 'D29-GW objectives are pole 6700 and gates 6701, 6702 on map 1038 only' ((W 'IsObjective' @([uint32]1038, [uint32]6700)) -and (W 'IsObjective' @([uint32]1038, [uint32]6702)) -and -not (W 'IsObjective' @([uint32]1038, [uint32]6703)) -and -not (W 'IsObjective' @([uint32]1002, [uint32]6701)))

function Gate([uint32]$uid, [uint16]$mesh) { $g = New-Raw $sobType; (Find-Field $sobType '_uid').SetValue($g, $uid); $sobType.GetField('Mesh', $all).SetValue($g, $mesh); $g }
function Life($g) { [uint32]$g.Health }
$west = Gate 6701 241; $east = Gate 6702 271; $open = Gate 6701 251; $other = Gate 6701 241
W 'LoadGate' @([uint32]1038, $west) | Out-Null; W 'LoadGate' @([uint32]1038, $east) | Out-Null; W 'LoadGate' @([uint32]1038, $open) | Out-Null; W 'LoadGate' @([uint32]1002, $other) | Out-Null
Check "D29-GW shut gates 6701 and 6702 of map 1038 start with 5000000 of 5000000 ($(Life $west), $(Life $east))" ((Life $west) -eq 5000000 -and $west.MaxHealth -eq 5000000 -and (Life $east) -eq 5000000)
Check 'D29-GW an open-mesh gate and a gate on another map keep their life' ((Life $open) -eq 0 -and (Life $other) -eq 0)

$mapType = $game.GetTypes() | ? { -not $_.IsInterface -and -not $_.IsAbstract -and $_.GetInterfaces().Name -contains 'IMap' } | Select -First 1
function OnMap($g, [uint32]$id) { $m = New-Raw $mapType; $f = $null; try { $f = Find-Field $mapType '<ID>k__BackingField' } catch { $f = Find-Field $mapType 'ID' }; $f.SetValue($m, [Convert]::ChangeType($id, $f.FieldType)); (Find-Field $sobType '_map').SetValue($g, $m); $g }
$o1 = OnMap (Gate 6701 251) 1038; $o2 = OnMap (Gate 6702 287) 1038; $s1 = OnMap (Gate 6701 241) 1038; $x1 = OnMap (Gate 6701 251) 1002
Check 'D29-GW open gates are 6701 with mesh 251 and 6702 with mesh 287 on map 1038' ((W 'IsOpenGate' @($o1)) -and (W 'IsOpenGate' @($o2)) -and -not (W 'IsOpenGate' @($s1)) -and -not (W 'IsOpenGate' @($x1)))

$scores = $war.GetField('GuildScores', $all).GetValue($null)
$scores.Clear()
function Guild([bool]$deleted) { $g = New-Raw $guildType; $d = Find-Field $guildType '_data'; $v = if ($d.FieldType.IsValueType) { [Activator]::CreateInstance($d.FieldType) } else { New-Raw $d.FieldType }; $d.SetValue($g, $v); $guildType.GetProperty('DeleteFlag', $all).SetValue($g, $deleted, $null); $g }
$g1 = Guild $false; $dead = Guild $true
W 'RecordDamage' @($g1, [uint32]3000, $false) | Out-Null; W 'RecordDamage' @($g1, [uint32]3000, $true) | Out-Null; W 'RecordDamage' @($dead, [uint32]9000, $true) | Out-Null
Check "D29-GW guild score: a third of 3000 for a hit, all 3000 for the hit that destroys ($($scores[$g1]))" ($scores[$g1] -eq 4000)
Check 'D29-GW a deleted guild records nothing' (-not $scores.ContainsKey($dead))
$scores.Clear()

$ip = [Net.IPAddress]
Check 'D29-GW silver needs another public address on the map: same address, loopback or nobody earn nothing' (-not (W 'OtherPublicAddress' @($ip::Parse('8.8.8.8'), [Net.IPAddress[]]@($ip::Parse('8.8.8.8')))) -and -not (W 'OtherPublicAddress' @($ip::Loopback, [Net.IPAddress[]]@($ip::Parse('8.8.4.4')))) -and -not (W 'OtherPublicAddress' @($ip::Parse('8.8.8.8'), [Net.IPAddress[]]@())) -and (W 'OtherPublicAddress' @($ip::Parse('8.8.8.8'), [Net.IPAddress[]]@($ip::Parse('1.1.1.1')))))

$p = New-Raw $playerType
foreach ($n in 'ActiveStat1', 'ActiveStat2', 'ActiveStat3') { try { $f = Find-Field $playerType $n; $f.SetValue($p, [Activator]::CreateInstance($f.FieldType)) } catch { } }
(Find-Field $playerType '_xp').SetValue($p, [byte]50)
Check "D29-GW a hit on an objective adds one XP circle point ($([int](W 'FillCircle' @($p))) -> $($p.XP))" ($p.XP -eq 51)
Check 'D29-GW no conductor rides for free without a holder guild' (-not (W 'RidesFree' @($null)))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
