# D29-PURE6 (PU1/PU2): teaching matrix of the six pure skills as the server decides it today. Calls the real
# PureIndex, PureRefusal and PureLesson of the built Game server for every class, with pure and mixed histories.
# Perseverance itself (equipping) is D29-PURE. Not covered here: cost, cooldown, damage or status of the skills in a
# fight, a duplicate learn at the NPC and relog [UNVERIFIED]; Test-NativeItems covers the NPC dialog.
# Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-PURE6.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$host6 = $game.GetTypes() | ? { $_.GetMethod('PureRefusal', $all) } | Select -First 1
$rebirth = $game.GetType('Albetros.Game.Rebirth', $true)
$jobs = @($rebirth.GetField('Jobs', $all).GetValue($null)); $names = @($rebirth.GetField('Names', $all).GetValue($null))
$skills = @($host6.GetField('PureSkills', $all).GetValue($null))
function Index([uint32]$npc, [uint32]$opt, [byte]$job) { [int]$host6.GetMethod('PureIndex', $all).Invoke($null, [object[]]@($npc, $opt, $job)) }
function Refusal([int]$i, [byte]$n, [byte]$a, [byte]$b, [byte]$c) { $host6.GetMethod('PureRefusal', $all).Invoke($null, [object[]]@($i, $n, $a, $b, $c)) }

Check "D29-PURE6 six skills in Rebirth order: $($skills -join ',')" (($skills -join ',') -eq '10315,10311,10313,6003,30000,10310')
Check 'D29-PURE6 the teaching NPCs: Trojan 10022, Warrior 10001, Archer 400, Ninja 4972 on option 3; TaoistMoon 10000 option 4 gives Water or Fire' ((Index 10022 3 15) -eq 0 -and (Index 10001 3 25) -eq 1 -and (Index 400 3 45) -eq 2 -and (Index 4972 3 55) -eq 3 -and (Index 10000 4 135) -eq 4 -and (Index 10000 4 145) -eq 5)
Check 'D29-PURE6 other options and NPCs teach nothing' ((Index 10022 4 15) -eq -1 -and (Index 8314 3 65) -eq -1 -and (Index 10000 3 135) -eq -1)

$pure = 0; $mixed = 0; $one = 0
for ($i = 0; $i -lt 6; $i++) {
    $j = [byte]$jobs[$i]; $other = [byte]$(if ($i -eq 0) { $jobs[1] } else { $jobs[0] })
    if ($null -eq (Refusal $i 2 $j $j $j)) { $pure++ }
    if ($null -ne (Refusal $i 2 $other $j $j) -and $null -ne (Refusal $i 2 $j $other $j) -and $null -ne (Refusal $i 2 $j $j $other)) { $mixed++ }
    if ((Refusal $i 1 $j $j $j) -like '*need two rebirths*') { $one++ }
}
Check "D29-PURE6 each of the six classes learns with three lives in its family ($pure of 6)" ($pure -eq 6)
Check "D29-PURE6 one other class in any of the three lives refuses, for each class ($mixed of 6)" ($mixed -eq 6)
Check "D29-PURE6 fewer than two rebirths refuses with the reason, for each class ($one of 6)" ($one -eq 6)
$hole = Refusal 0 2 0 15 15
Check "D29-PURE6 a missing past class is told apart from a mixed one ($hole)" ($hole -like '*history is incomplete*')
$waterFire = Refusal 4 2 ([byte]$jobs[5]) ([byte]$jobs[4]) ([byte]$jobs[4])
Check "D29-PURE6 Water and Fire Taoist are separate families ($([bool]$waterFire))" ($null -ne $waterFire)
$lesson = $host6.GetMethod('PureLesson', $all).Invoke($null, [object[]]@(1, [byte]25, [byte]130))
$lt = $lesson.GetType(); $taught = @($lt.GetField('Skills', $all).GetValue($lesson)); $old = $lt.GetField('OldProfession', $all).GetValue($lesson); $new = $lt.GetField('NewProfession', $all).GetValue($lesson)
Check "D29-PURE6 the lesson teaches exactly its pure skill and keeps the class (Warrior: $($taught -join ','), $old -> $new)" (($taught -join ',') -eq '10311' -and $old -eq 25 -and $new -eq 25)

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
