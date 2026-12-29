# D29-FOLLOW (X29-13): normal melee on a moving player waits out of reach and resumes in reach, without a hit from afar.
# Calls the real AttackProcessor.PursuedPlayer and KeepsPursuit of the built Game server on raw players. Starts no server, client or database.
# How the 5987 client chases a target is [UNVERIFIED]; this covers the server side only.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-FOLLOW.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType }; throw "no field $name" }
$playerType = $game.GetType('Albetros.Game.Player', $true)
$mapType = $game.GetType('Albetros.Game.Map', $true)
$attack = $game.GetType('Albetros.Game.AttackProcessor', $true)
$pursued = $attack.GetMethod('PursuedPlayer', $all); $keeps = $attack.GetMethod('KeepsPursuit', $all)
$packetType = $game.GetType('Albetros.Game.Packet.InteractPacket', $true)
$actionType = $packetType.GetField('Action').FieldType
$locField = Find-Field $playerType '_location'
function Map([uint32]$id) { [Activator]::CreateInstance($mapType, [object[]]@($id, $id)) }
function Fighter([uint32]$uid, $map, [int]$x, [int]$y, [uint32]$life = 500, [bool]$native = $true) {
    $p = New-Raw $playerType
    if ($native) { $f = Find-Field $playerType 'nativeCryptographer'; $f.SetValue($p, (New-Raw $f.FieldType)) }
    (Find-Field $playerType '_health').SetValue($p, $life)
    $eq = Find-Field $playerType 'Equipment'; $eq.SetValue($p, (New-Raw $eq.FieldType)) # empty hands: a fist, no knife
    $locField.SetValue($p, [Activator]::CreateInstance($locField.FieldType, [object[]]@($x, $y)))
    $playerType.GetProperty('UID', $all).SetValue($p, $uid)
    $playerType.GetProperty('Map', $all).SetValue($p, $map)
    $map.Objects.Add($p)
    $p
}
function Hit([uint32]$target, [string]$action = 'Attack') {
    $h = [Activator]::CreateInstance($packetType); $packetType.GetField('TargetId').SetValue($h, $target)
    $packetType.GetField('Action').SetValue($h, [Enum]::Parse($actionType, $action)); $h
}
function Follows($who, $hit) { $null -ne $pursued.Invoke($null, [object[]]@($who, $hit)) }
function Moves($who, [int]$x, [int]$y) { $locField.SetValue($who, [Activator]::CreateInstance($locField.FieldType, [object[]]@($x, $y))) }

$m = Map 1002
$a = Fighter 10000045 $m 100 100; $b = Fighter 10000046 $m 105 100
Check 'D29-FOLLOW a player 5 steps away keeps the melee attack waiting' (Follows $a (Hit 10000046))
Moves $b 118 100; $edge = Follows $a (Hit 10000046)
Moves $b 119 100; $gone = Follows $a (Hit 10000046)
Check 'D29-FOLLOW it waits up to 18 steps and ends at 19' ($edge -and !$gone)
Moves $b 105 100
Check 'D29-FOLLOW a skill, a shot or no attack is never followed' (!(Follows $a (Hit 10000046 'MagicAttack')) -and !(Follows $a (Hit 10000046 'Shoot')) -and !(Follows $a $null))
$dead = Fighter 10000047 $m 104 100 0
Check 'D29-FOLLOW a dead target ends it' (!(Follows $a (Hit 10000047)))
$other = Map 1015; $c = Fighter 10000048 $other 104 100
Check 'D29-FOLLOW a target on another map or not on this map ends it' (!(Follows $a (Hit 10000048)) -and !(Follows $a (Hit 10000099)))
$mob = Fighter 10000049 $m 103 100
Check 'D29-FOLLOW the attacker is never his own target' (!(Follows $a (Hit 10000045)))
$deadA = Fighter 10000050 $m 100 101 0
Check 'D29-FOLLOW a dead attacker or one outside the 5987 game follows nobody' (!(Follows $deadA (Hit 10000046)) -and !(Follows (Fighter 10000051 $m 100 102 500 $false) (Hit 10000046)))
Moves $a 101 100
Check 'D29-FOLLOW a step toward him keeps the attack' ([bool]$keeps.Invoke($null, [object[]]@($a, (Hit 10000046), 5)))
Moves $a 99 100
Check 'D29-FOLLOW a step away or to the side is the explicit stop' (!([bool]$keeps.Invoke($null, [object[]]@($a, (Hit 10000046), 5))) -and !([bool]$keeps.Invoke($null, [object[]]@($a, (Hit 10000046), 6))))

$h = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Attack\Handler.cs'))
$melee = $h.Substring($h.IndexOf('public static void ProcessMeleeAttack(')); $melee = $melee.Substring(0, $melee.IndexOf('#region Right'))
Check 'D29-FOLLOW out of reach returns before any hit: no damage from afar' ($melee -match '(?s)Distance\(user, targ\) > dist\)\s*\{\s*CombatDiagnostic\.Mark\("VALIDATE", "out_of_range"\);.*?if \(PursuedPlayer\(attacker, attacker\.AttackPacket\) == null\) attacker\.AttackPacket = null;\s*return;')
Check 'D29-FOLLOW death, a lost target and a refused target still end the attack' ($melee.Contains('"target_not_found"') -and $melee.Contains('"target_dead"') -and $melee.Contains('"valid_target_rejected"') -and ([regex]::Matches($melee, '\(user as Player\)\.AttackPacket = null;').Count -ge 3))
$p = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
Check 'D29-FOLLOW a walk still clears the attack and gives it back only after an accepted step toward him' ($p -match '(?s)var chase = user\.AttackPacket;.*?if\(!user\.ContainsFlag1\(Effect1\.Vortex\)\)\s*user\.AttackPacket = null;.*?TraceNativeMovement\("walk_accepted".*?KeepsPursuit\(user, chase, chaseBefore\)\)\s*user\.AttackPacket = chase;')
Check 'D29-FOLLOW a jump still ends the attack' ($p.Contains('if (!user.ContainsFlag1(Effect1.Vortex)) user.AttackPacket = null;'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
