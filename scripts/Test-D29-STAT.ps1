# D29-STAT (X29-03): Agility and worn accuracy now count in the hit chance of a normal attack, by the attacker's term of
# Canyon BattleSystem.IsTargetDodgedAsync (accuracy + Speed / 5). The rest of the original formula is unchanged.
# Calls the real AttackProcessor.AccuracyCheck of the built Game server on raw players many times. Starts no server, client or database.
# Not changed here: attack cadence, damage, messages 1024 and 1040, Canyon's other constants [UNVERIFIED for 5987].
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-STAT.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType }; throw "no field $name" }
$playerType = $game.GetType('Albetros.Game.Player', $true)
$attack = $game.GetType('Albetros.Game.AttackProcessor', $true)
$check = $attack.GetMethod('AccuracyCheck', $all); $term = $attack.GetMethod('AttackerAccuracy', $all)
function Fighter([uint16]$agility, [int]$accuracy, [uint16]$dodge) {
    $p = New-Raw $playerType
    foreach ($n in 'ActiveStat1', 'ActiveStat2', 'ActiveStat3') { try { $f = Find-Field $playerType $n; $f.SetValue($p, [Activator]::CreateInstance($f.FieldType)) } catch { } }
    $playerType.GetField('Agility', $all).SetValue($p, $agility)
    (Find-Field $playerType '<EquipmentAccuracy>k__BackingField').SetValue($p, $accuracy)
    (Find-Field $playerType '_dodge').SetValue($p, $dodge)
    $p
}
function Rate($a, $t, [int]$n = 4000) { $hits = 0; for ($i = 0; $i -lt $n; $i++) { if ($check.Invoke($null, [object[]]@($a, $t))) { $hits++ } }; $hits / $n }

$target = Fighter 0 0 95
$plain = Fighter 0 0 0; $agile = Fighter 500 0 0; $worn = Fighter 0 40 0; $huge = Fighter 50000 0 0
Check 'D29-STAT the attacker term is accuracy + Agility / 5' (([int]$term.Invoke($null, @($plain))) -eq 0 -and ([int]$term.Invoke($null, @($agile))) -eq 100 -and ([int]$term.Invoke($null, @($worn))) -eq 40 -and ([int]$term.Invoke($null, @($huge))) -eq 10000)
$r0 = Rate $plain $target; $r1 = Rate (Fighter 100 0 0) $target; $r2 = Rate $agile $target; $r3 = Rate $worn $target
Check "D29-STAT 0 Agility against Dodge 95 keeps the original 15% ($r0)" ($r0 -gt 0.12 -and $r0 -lt 0.18)
Check "D29-STAT 100 Agility adds 20 points: about 35% ($r1)" ($r1 -gt 0.31 -and $r1 -lt 0.39)
Check "D29-STAT 500 Agility, or 50000, hits every time, never above 100% ($r2)" ($r2 -eq 1 -and (Rate $huge $target 500) -eq 1)
Check "D29-STAT 40 worn accuracy adds 40 points: about 55% ($r3)" ($r3 -gt 0.51 -and $r3 -lt 0.59)
$open = Fighter 0 0 0
Check 'D29-STAT a target without dodge is hit every time, as before' ((Rate $plain $open 500) -eq 1)

$h = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Attack\Handler.cs'))
$acc = $h.Substring($h.IndexOf('public static bool AccuracyCheck(')); $acc = $acc.Substring(0, $acc.IndexOf('#endregion'))
Check 'D29-STAT the original constants stay: 100 + 40 - 30, monster dodge / 4, SOB 75, Superman always hits' ($acc.Contains('100 + 40 - DODGE + accuracy - role.BaseMonster.Dodge / 4') -and $acc.Contains('100 + 40 - DODGE + accuracy - (role.Dodge)') -and $acc.Contains('hitrate = 75;') -and $acc.Contains('Effect1.Superman))'))
Check 'D29-STAT the term is the attacker''s only: a monster attacker adds nothing' ($h.Contains('return striker == null ? 0 : striker.EquipmentAccuracy + striker.Agility / 5;'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
