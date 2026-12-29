# D29-STAT (X29-03): hit chance with attacker Agility and equipment accuracy against fixed Dodge. Starts no server, client or database.
# Uses the real Handler.HitRate, AttackerAccuracy and AccuracyCheck of the built Game server on raw players and monsters.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-STAT.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType } }
function Set-Member($object, [string]$name, $value) {
    $f = Find-Field $object.GetType() $name; if (!$f) { $f = Find-Field $object.GetType() "<$name>k__BackingField" }
    if (!$f) { throw "No field $name" }; $f.SetValue($object, [Convert]::ChangeType($value, $f.FieldType))
}
$types = $game.GetTypes()
$playerType = $game.GetType('Albetros.Game.Player', $true)
$monsterType = $types | Where-Object { $_.Name -eq 'Monster' -and $_.IsClass } | Select-Object -First 1
$sobType = $types | Where-Object { $_.Name -eq 'SOB' -and $_.IsClass } | Select-Object -First 1
$handler = $types | Where-Object { $_.GetMethod('HitRate', $all) -and $_.GetMethod('AccuracyCheck', $all) } | Select-Object -First 1
$hitRate = $handler.GetMethod('HitRate', $all); $accuracy = $handler.GetMethod('AttackerAccuracy', $all); $check = $handler.GetMethod('AccuracyCheck', $all)

function Striker([int]$agility, [int]$gear) { $p = New-Raw $playerType; Set-Member $p 'Agility' $agility; Set-Member $p 'EquipmentAccuracy' $gear; $p }
function Target([int]$dodge) { $p = New-Raw $playerType; $playerType.GetProperty('Dodge', $all).SetValue($p, [uint16]$dodge, $null); $p } # the real setter caps at 95
function Rate($a, $t) { [double]$hitRate.Invoke($null, [object[]]@($a, $t)) }
function Acc($a) { [int]$accuracy.Invoke($null, [object[]]@($a)) }

Check 'D29-STAT accuracy: Agility 0 adds nothing' ((Acc (Striker 0 0)) -eq 0)
Check 'D29-STAT accuracy: Agility 100 adds 5, with 40 equipment accuracy 7' ((Acc (Striker 100 0)) -eq 5 -and (Acc (Striker 100 40)) -eq 7)
Check 'D29-STAT accuracy: Agility 500 and 50000 stop at the cap of 20' ((Acc (Striker 500 0)) -eq 20 -and (Acc (Striker 50000 0)) -eq 20 -and (Acc (Striker 65535 65535)) -eq 20)
Check 'D29-STAT accuracy: negative equipment accuracy counts as 0' ((Acc (Striker 100 -40)) -eq 5)

Check 'D29-STAT player target: Albetros rate kept at Agility 0 (Dodge 0/50/95 = 100/60/15)' ((Rate (Striker 0 0) (Target 0)) -eq 100 -and (Rate (Striker 0 0) (Target 50)) -eq 60 -and (Rate (Striker 0 0) (Target 95)) -eq 15)
Check 'D29-STAT player target: Agility 500 raises Dodge 50 to 80 and Dodge 95 to 35' ((Rate (Striker 500 0) (Target 50)) -eq 80 -and (Rate (Striker 500 0) (Target 95)) -eq 35)
Check 'D29-STAT player target: 50000 Agility gives no more than 500' ((Rate (Striker 50000 0) (Target 95)) -eq (Rate (Striker 500 0) (Target 95)))
Check 'D29-STAT player target: Dodge above 95 is stored as 95' ((Rate (Striker 0 0) (Target 200)) -eq 15)
$rising = $true; $last = -1
foreach ($agi in 0..80 | ForEach-Object { $_ * 25 }) { $r = Rate (Striker $agi 0) (Target 95); if ($r -lt $last -or $r -gt 35) { $rising = $false }; $last = $r }
Check 'D29-STAT player target: rate never falls with more Agility and never passes base + 20' $rising

$monster = New-Raw $monsterType
$baseField = Find-Field $monsterType 'BaseMonster'; if (!$baseField) { $baseField = Find-Field $monsterType '<BaseMonster>k__BackingField' }
$info = New-Raw $baseField.FieldType; $dodgeField = Find-Field $baseField.FieldType 'Dodge'
$dodgeField.SetValue($info, [Convert]::ChangeType(100, $dodgeField.FieldType)); $baseField.SetValue($monster, $info)
Check 'D29-STAT monster target: Albetros 110 - Dodge/4 at Agility 0, capped at 100 with Agility' ((Rate (Striker 0 0) $monster) -eq 85 -and (Rate (Striker 100 0) $monster) -eq 90 -and (Rate (Striker 50000 0) $monster) -eq 100)
Check 'D29-STAT a monster as attacker is unchanged (Dodge 50 = 60)' ((Rate $monster (Target 50)) -eq 60)
Check 'D29-STAT a SOB stays 75 whatever the Agility' ((Rate (Striker 0 0) (New-Raw $sobType)) -eq 75 -and (Rate (Striker 50000 0) (New-Raw $sobType)) -eq 75)

# The real roll: AccuracyCheck with the server RNG, 6000 swings each, against Dodge 95.
function Hits($a, $t) { $h = 0; for ($i = 0; $i -lt 6000; $i++) { if ([bool]$check.Invoke($null, [object[]]@($a, $t))) { $h++ } }; $h / 60.0 }
$low = Hits (Striker 0 0) (Target 95); $high = Hits (Striker 50000 0) (Target 95)
Check "D29-STAT real roll: Agility 0 hits about 15% ($low), 50000 about 35% ($high)" ([Math]::Abs($low - 15) -lt 3 -and [Math]::Abs($high - 35) -lt 3)

# Cadence and the 1040 window are not part of this change.
$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Attack\Handler.cs'))
Check 'D29-STAT melee delay still 800-1000 ms, independent of Agility' ($src.Contains('RandomNext(800, 1000)') -or $src.Contains('RandomNext(800,1000)'))
Check 'D29-STAT Superman still hits without the roll' ($src -match 'if \(attacker\.ContainsFlag1\(Effect1\.Superman\)\)\s*return true;\s*return Calculations\.Damage\.PercentSuccess\(HitRate\(attacker, attacked\)\);')
"D29_STAT " + $(if ($failed -eq 0) { "PASS $count/$count" } else { "FAIL $($count - $failed)/$count" })
if ($failed -ne 0) { exit 1 }
