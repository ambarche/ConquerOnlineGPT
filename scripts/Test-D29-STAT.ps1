# D29-STAT (X29-03), diagnostics only: the hit chance stays the original Albetros formula, without any cap of its own.
# Agility and worn accuracy are only printed in a HIT_CHANCE_TRACE line, one per attacking player per 30 seconds.
# After Codex returned 104f03d6: the limiter keeps every unexpired timestamp, skips new players when full, and sweeps only
# expired entries. Calls the real AttackProcessor of the built Game server. Starts no server, client or database.
# Not proven here: how 5987 shows 1024 and 1040, relog, cadence and damage [UNVERIFIED].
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
$check = $attack.GetMethod('AccuracyCheck', $all); $due = $attack.GetMethod('AccuracyTraceDue', $all); $line = $attack.GetMethod('AccuracyTraceLine', $all)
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
$r0 = Rate (Fighter 0 0 0) $target; $r1 = Rate (Fighter 500 0 0) $target; $r2 = Rate (Fighter 50000 0 0) $target; $r3 = Rate (Fighter 0 3017 0) $target
Check "D29-STAT 0 Agility against Dodge 95 keeps the original 15% ($r0)" ($r0 -gt 0.12 -and $r0 -lt 0.18)
Check "D29-STAT 500 and 50000 Agility leave the chance unchanged ($r1, $r2)" ($r1 -gt 0.12 -and $r1 -lt 0.18 -and $r2 -gt 0.12 -and $r2 -lt 0.18)
Check "D29-STAT worn accuracy 3017 at 0 Agility leaves the chance unchanged, no 100% ($r3)" ($r3 -gt 0.12 -and $r3 -lt 0.18)
Check 'D29-STAT a target without dodge is hit every time, as before' ((Rate (Fighter 0 0 0) (Fighter 0 0 0) 500) -eq 1)

$text = [string]$line.Invoke($null, [object[]]@((Fighter 425 3017 0), $target, 'player', [long]95, [double]15, $true))
Check "D29-STAT the trace names Agility, worn accuracy, kind, dodge, chance and result ($text)" ($text.StartsWith('HIT_CHANCE_TRACE ') -and $text.Contains(' agility=425 gear_accuracy=3017 ') -and $text.Contains(' kind=player dodge=95 hitrate=15 hit=1'))

# The limiter.
$ticks = Find-Field $attack 'accuracyTraceTicks'; $size = Find-Field $attack 'accuracyTraceSize'; $swept = Find-Field $attack 'accuracyTraceSwept'
function Reset { $ticks.GetValue($null).Clear(); $size.SetValue($null, 0); $swept.SetValue($null, [long]::MinValue) }
function Due([uint32]$id, [long]$tick) { [bool]$due.Invoke($null, [object[]]@($id, $tick)) }
$freq = [Diagnostics.Stopwatch]::Frequency; $t0 = [long]1000 * $freq
Reset
$first = 0; for ($id = 1; $id -le 4096; $id++) { if (Due $id $t0) { $first++ } }
$extra = Due 4097 $t0
Check "D29-STAT 4096 players are tracked, the 4097th gets no line and evicts nobody ($first, $extra, $($ticks.GetValue($null).Count))" ($first -eq 4096 -and -not $extra -and $ticks.GetValue($null).Count -eq 4096)
Check 'D29-STAT player 1 again after 1 second: still within the window, nothing cleared' (-not (Due 1 ($t0 + $freq)) -and $ticks.GetValue($null).Count -eq 4096 -and [int]$size.GetValue($null) -eq 4096)
Check 'D29-STAT 29 seconds later: no line; 30 seconds later: a line again' (-not (Due 1 ($t0 + 29 * $freq)) -and (Due 1 ($t0 + 30 * $freq)))
Check 'D29-STAT after the window, expired entries are swept and the 4097th player fits' ((Due 4097 ($t0 + 30 * $freq)) -and [int]$size.GetValue($null) -eq $ticks.GetValue($null).Count -and $ticks.GetValue($null).Count -le 3)

Add-Type -TypeDefinition @'
public static class D29StatRace {
    public static int Count(System.Reflection.MethodInfo m, uint[] ids, long tick) {
        int n = 0;
        System.Threading.Tasks.Parallel.For(0, ids.Length, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 16 }, i => {
            if ((bool)m.Invoke(null, new object[] { ids[i], tick })) System.Threading.Interlocked.Increment(ref n);
        });
        return n;
    }
}
'@
Reset
$same = [D29StatRace]::Count($due, [uint32[]](@(7) * 2000), $t0)
Check "D29-STAT 2000 simultaneous calls for one player give exactly one line ($same)" ($same -eq 1)
$many = [D29StatRace]::Count($due, [uint32[]](100..1099), $t0)
Check "D29-STAT 1000 different players at once each get their own line ($many, size $($size.GetValue($null)))" ($many -eq 1000 -and [int]$size.GetValue($null) -eq 1001)
Reset

$h = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Attack\Handler.cs'))
$acc = $h.Substring($h.IndexOf('public static bool AccuracyCheck(')); $acc = $acc.Substring(0, $acc.IndexOf('// D29-STAT diagnostics only'))
Check 'D29-STAT the original constants stay: 100 + 40 - 30, monster dodge / 4, SOB 75, Superman always hits' ($acc.Contains('100 + 40 - DODGE - role.BaseMonster.Dodge / 4') -and $acc.Contains('100 + 40 - DODGE - (role.Dodge)') -and $acc.Contains('hitrate = 75;') -and $acc.Contains('Effect1.Superman))'))
Check 'D29-STAT no Agility or accuracy term in the formula, no Count on every hit, no Clear of recent entries' (-not $acc.Contains('Agility') -and -not $acc.Contains('EquipmentAccuracy') -and -not $h.Contains('AttackerAccuracy(') -and -not $h.Contains('accuracyTraceTicks.Count') -and -not $h.Contains('accuracyTraceTicks.Clear()'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
