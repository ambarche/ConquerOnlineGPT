# D29-DAMAGE (X29-03): regression matrix of the server's damage formulas as they are today.
# Calls the real Calculations.Damage methods of the built Game server on raw players and monsters with fixed attack
# (minimum = maximum), so each case isolates one term. The expected numbers follow the current code; nothing is changed.
# Covered: flat and percent defense, Dragon, Phoenix, Tortoise, Blessed and their caps, Dodge on ranged, Superman,
# final damage plus and reduction (Fan/Tower style), level brackets and Boss against monsters, magic power encoding.
# Not covered here, because these methods do not hold them: Critical and Immunity (attack handlers), broken gear (stat
# totals), attack cadence, and whether 5987 shows the same numbers [UNVERIFIED]. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-DAMAGE.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType }; $null }
function Find-Prop($type, [string]$name) { while ($type) { $p = $type.GetProperty($name, $all); if ($p -and $p.GetSetMethod($true)) { return $p }; $type = $type.BaseType }; $null }
function Put($o, [string]$name, $v) {
    $t = $o.GetType()
    $f = Find-Field $t $name
    if ($f) { $f.SetValue($o, [Convert]::ChangeType($v, $f.FieldType)); return }
    $f = Find-Field $t "<$name>k__BackingField"
    if ($f) { $f.SetValue($o, [Convert]::ChangeType($v, $f.FieldType)); return }
    throw "cannot set $name"
}
$playerType = $game.GetType('Albetros.Game.Player', $true)
$monsterType = $game.GetType('Albetros.Game.Monster', $true)
$damage = $game.GetType('Albetros.Game.Calculations.Damage', $true)
$spellType = $game.GetTypes() | ? { $_.Name -eq 'SpellInformation' } | Select -First 1
$infoType = $game.GetTypes() | ? { $_.Name -eq 'MonsterInfo' -and $_.IsValueType } | Select -First 1
function M([string]$name, [Type[]]$types) { $damage.GetMethod($name, $all, $null, $types, $null) }
$pp = [Type[]]@($playerType, $playerType, $spellType); $pm = [Type[]]@($playerType, $monsterType, $spellType)
$meleePvP = M 'MeleeDamage' $pp; $meleePvE = M 'MeleeDamage' $pm
$magicPvP = M 'MagicDamage' ([Type[]]@($spellType, $playerType, $playerType)); $magicPvE = M 'MagicDamage' ([Type[]]@($spellType, $playerType, $monsterType))
$archerPvP = M 'ArcherDamage' ([Type[]]@($spellType, $playerType, $playerType))

function Fighter([hashtable]$s = @{}) {
    $p = New-Raw $playerType
    $d = @{ _attackMin = 1000; _attackMax = 1000; _physicalDefense = 0; _dragonPercent = 0.0; _phoenixPercent = 0.0;
            _tortisePercent = 0.0; _blessedPercent = 0.0; _dodge = 0; _mAtk = 1000; _mDef = 0; _mdefPct = 0.0;
            FinalDmgPlus = 0; FinalDmgReduct = 0; FinalMagicDmgPlus = 0; FinalMagicDmgReduct = 0 }
    foreach ($k in $s.Keys) { $d[$k] = $s[$k] }
    foreach ($k in $d.Keys) { Put $p $k $d[$k] }
    $p
}
function Beast([int]$level, [int]$defence, [bool]$boss = $false) {
    $m = New-Raw $monsterType
    $info = [Activator]::CreateInstance($infoType)
    $info = Set-Struct $info 'Level' $level; $info = Set-Struct $info 'Defence' $defence; $info = Set-Struct $info 'Boss' $boss
    (Find-Field $monsterType 'BaseMonster').SetValue($m, $info)
    Put $m 'Boss' $boss
    $m
}
function Set-Struct($box, [string]$name, $v) { $f = $infoType.GetField($name, $all); $f.SetValue($box, [Convert]::ChangeType($v, $f.FieldType)); $box }
function Spell([int]$power, [int]$percent, [double]$powerPercent = 0) {
    $s = New-Raw $spellType
    Put $s 'Power' $power; Put $s 'Percent' $percent; Put $s 'PowerPercent' $powerPercent
    $s
}
function Hit($method, [object[]]$args2) { [int]$method.Invoke($null, $args2) }
function Melee($a, $t, $s = $null) { Hit $meleePvP @($a, $t, $s) }
function MeleeMob($a, $t, $s = $null) { Hit $meleePvE @($a, $t, $s) }
function Archer($a, $t, $s = $null) { Hit $archerPvP @($s, $a, $t) }
function Magic($a, $t, $s) { Hit $magicPvP @($s, $a, $t) }
function MagicMob($a, $t, $s) { Hit $magicPvE @($s, $a, $t) }
function Leveled([int]$level, [hashtable]$s = @{}) { $p = Fighter $s; Put $p '_level' $level; $p }

$a = Fighter; $t = Fighter
# Physical, player against player.
Check 'D29-DAMAGE PvP melee: 1000 attack, no defense, 1000' ((Melee $a $t) -eq 1000)
Check 'D29-DAMAGE PvP melee: flat defense 300 takes 300' ((Melee $a (Fighter @{ _physicalDefense = 300 })) -eq 700)
Check 'D29-DAMAGE PvP melee: Dragon 30% adds before defense: 1300 - 300 = 1000' ((Melee (Fighter @{ _dragonPercent = 0.3 }) (Fighter @{ _physicalDefense = 300 })) -eq 1000)
Check 'D29-DAMAGE PvP melee: Tortoise 20% and Blessed 10% multiply: 720' ((Melee $a (Fighter @{ _tortisePercent = 0.2; _blessedPercent = 0.1 })) -eq 720)
$effect1 = $playerType.GetMethod('ContainsFlag1', $all).GetParameters()[0].ParameterType
$super = Fighter; Put $super '_stateff1' ([uint64][Enum]::Parse($effect1, 'Superman'))
Check 'D29-DAMAGE PvP melee: Superman multiplies by 1.9' ((Melee $super $t) -eq 1900)
Check 'D29-DAMAGE PvP melee: final plus 50 and reduction 20 come last: 1030' ((Melee (Fighter @{ FinalDmgPlus = 50 }) (Fighter @{ FinalDmgReduct = 20 })) -eq 1030)
Check 'D29-DAMAGE PvP melee: defense above attack still hits for 1' ((Melee $a (Fighter @{ _physicalDefense = 5000 })) -eq 1)
Check 'D29-DAMAGE PvP melee: a skill with power 150% gives 1500' ((Melee $a $t (Spell 0 100 1.5)) -eq 1500)
# Ranged, player against player.
Check 'D29-DAMAGE PvP ranged: 45% of attack: 450' ((Archer $a $t) -eq 450)
Check 'D29-DAMAGE PvP ranged: Dodge 50 halves it: 225' ((Archer $a (Fighter @{ _dodge = 50 })) -eq 225)
Check 'D29-DAMAGE PvP ranged: Dragon 30% gives 585; ranged ignores flat defense' (((Archer (Fighter @{ _dragonPercent = 0.3 }) $t) -eq 585) -and ((Archer $a (Fighter @{ _physicalDefense = 300 })) -eq 450))
# Magic, player against player.
Check 'D29-DAMAGE PvP magic: 65% of 1000 plus power 500: 1150' ((Magic $a $t (Spell 500 100)) -eq 1150)
Check 'D29-DAMAGE PvP magic: magic defense 50% applies to the attack part only: 825' ((Magic $a (Fighter @{ _mdefPct = 0.5 }) (Spell 500 100)) -eq 825)
Check 'D29-DAMAGE PvP magic: Phoenix 20% gives 1380, flat magic defense 100 gives 1050' (((Magic (Fighter @{ _phoenixPercent = 0.2 }) $t (Spell 500 100)) -eq 1380) -and ((Magic $a (Fighter @{ _mDef = 100 }) (Spell 500 100)) -eq 1050))
Check 'D29-DAMAGE PvP magic: a skill with 0% success does no damage' ((Magic $a $t (Spell 500 0)) -eq 0)
# Caps held by the setters and getters.
$cap = Fighter; $playerType.GetProperty('BlessedPercentage', $all).SetValue($cap, 0.5, $null); $playerType.GetProperty('Dodge', $all).SetValue($cap, [uint16]200, $null)
Check 'D29-DAMAGE caps: Blessed at most 30%, Dodge at most 95, magic defense percent at most 85%' (($cap.BlessedPercentage -eq 0.3) -and ($cap.Dodge -eq 95) -and ((Fighter @{ _mdefPct = 0.95 }).MagicDefencePercentage -eq 0.85))
# Player against monster.
Check 'D29-DAMAGE PvE melee: same level, defence 200: 800' ((MeleeMob (Leveled 100) (Beast 100 200)) -eq 800)
$b = @(5, 10, 15, 25) | % { MeleeMob (Leveled 100) (Beast (100 - $_) 0) }
Check "D29-DAMAGE PvE melee level brackets +5/+10/+15/+25: 1.5x 2x 2.5x 3x ($($b -join ','))" (($b -join ',') -eq '1500,2000,2500,3000')
Check 'D29-DAMAGE PvE melee: attacker level counts at most 120' ((MeleeMob (Leveled 140) (Beast 100 0)) -eq 2500)
Check 'D29-DAMAGE PvE melee: a Boss takes 2x without level brackets' ((MeleeMob (Leveled 140) (Beast 100 0 $true)) -eq 2000)
Check 'D29-DAMAGE PvE magic: power below 30000 is flat (1000 + 500), above it a percent (30150 = 150%)' (((MagicMob (Leveled 100) (Beast 100 0) (Spell 500 100)) -eq 1500) -and ((MagicMob (Leveled 100) (Beast 100 0) (Spell 30150 100)) -eq 1500))
Check 'D29-DAMAGE PvE magic: a Boss takes 3x' ((MagicMob (Leveled 100) (Beast 100 0 $true) (Spell 500 100)) -eq 4500)
Check 'D29-DAMAGE level bonus helper: 3 levels give 1, 8 give 2, 2 give 0' ((([int]$damage.GetMethod('GetLevelBonus', $all).Invoke($null, @(103, 100))) -eq 1) -and (([int]$damage.GetMethod('GetLevelBonus', $all).Invoke($null, @(108, 100))) -eq 2) -and (([int]$damage.GetMethod('GetLevelBonus', $all).Invoke($null, @(102, 100))) -eq 0))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
