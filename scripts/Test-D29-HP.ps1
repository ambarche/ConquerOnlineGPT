# D29-HP (X29-03): regression fixture of the server's maximum life and mana as the code computes them today.
# Calls the real private Player.CalculateMaxLife and CalculateMaxMana of the built Game server on raw players (no login,
# so no packet is sent). Expected numbers follow the current code; nothing is changed. Life = 3 x Strength + 3 x Agility
# + 24 x Vitality + 3 x Spirit, times the Trojan bonus of Albetros.Core.Common, plus gear life. Mana = 5 x Spirit, times
# the Taoist bonus, plus gear mana, at most 65535. Not covered: current life and mana, healing, stat clicks, gear totals,
# relog and what 5987 shows [UNVERIFIED]. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-HP.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$playerType = $game.GetType('Albetros.Game.Player', $true)
$life = $playerType.GetMethod('CalculateMaxLife', $all); $mana = $playerType.GetMethod('CalculateMaxMana', $all)
function Hero([int]$prof, [int]$str, [int]$agi, [int]$vit, [int]$spi, [int]$hp = 0, [int]$mp = 0) {
    $p = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($playerType)
    $playerType.GetField('_profession', $all).SetValue($p, [byte]$prof)
    foreach ($pair in @(@('Strength', $str), @('Agility', $agi), @('Vitality', $vit), @('Spirit', $spi), @('bonusHp', $hp), @('bonusMana', $mp))) {
        $playerType.GetField($pair[0], $all).SetValue($p, [uint16]$pair[1])
    }
    [void]$life.Invoke($p, @()); [void]$mana.Invoke($p, @())
    $p
}
function Life($p) { [int]$playerType.GetField('_maxLife', $all).GetValue($p) }
function Mana($p) { [int]$playerType.GetField('_maxMana', $all).GetValue($p) }

$w = Hero 25 10 20 30 40
Check "D29-HP a Warrior: 3 x 10 + 3 x 20 + 24 x 30 + 3 x 40 = 930 ($(Life $w))" ((Life $w) -eq 930)
Check "D29-HP each point alone: Strength 3, Agility 3, Vitality 24, Spirit 3" (((Life (Hero 25 1 0 0 0)) -eq 3) -and ((Life (Hero 25 0 1 0 0)) -eq 3) -and ((Life (Hero 25 0 0 1 0)) -eq 24) -and ((Life (Hero 25 0 0 0 1)) -eq 3))
$t0 = Life (Hero 10 0 0 50 0); $t5 = Life (Hero 15 0 0 50 0); $t3 = Life (Hero 13 0 0 50 0)
Check "D29-HP Trojan bonus: 1200 stays 1200 at level 0, 1320 at level 3, 1380 at level 5 ($t0, $t3, $t5)" ($t0 -eq 1200 -and $t3 -eq 1320 -and $t5 -eq 1380)
Check 'D29-HP no Trojan bonus for other classes (Archer 45 with the same stats: 1200)' ((Life (Hero 45 0 0 50 0)) -eq 1200)
Check 'D29-HP gear life is added after the Trojan bonus: 1380 + 300 = 1680' ((Life (Hero 15 0 0 50 0 300)) -eq 1680)
$big = Hero 25 0 0 3000 0
Check "D29-HP life is not cut at 65535: Vitality 3000 gives 72000 ($(Life $big), MaxHealth $($big.MaxHealth))" ((Life $big) -eq 72000 -and [uint32]$big.MaxHealth -eq 72000)
Check 'D29-HP mana is 5 x Spirit for a non-Taoist and ignores the other stats' ((Mana (Hero 25 100 100 100 100)) -eq 500)
$water1 = Mana (Hero 131 0 0 0 100); $water5 = Mana (Hero 135 0 0 0 100); $fire3 = Mana (Hero 143 0 0 0 100)
Check "D29-HP Taoist bonus: 500 at level 1, 2000 at level 3, 3000 at level 5 ($water1, $fire3, $water5)" ($water1 -eq 500 -and $fire3 -eq 2000 -and $water5 -eq 3000)
Check 'D29-HP gear mana is added after the bonus: 3000 + 250 = 3250' ((Mana (Hero 135 0 0 0 100 0 250)) -eq 3250)
$cap = Hero 135 0 0 0 20000
Check "D29-HP mana stops at 65535 (ushort) for Spirit alone ($(Mana $cap), MaxMana $($cap.MaxMana))" ((Mana $cap) -eq 65535 -and [int]$cap.MaxMana -eq 65535)
# Gear mana at the 16-bit edge: Spirit 13106 gives 65530 and Spirit 13107 gives 65535, gear mana is the -mp argument.
$m1 = Mana (Hero 25 0 0 0 13106 -mp 1); $m4 = Mana (Hero 25 0 0 0 13106 -mp 4); $m5 = Mana (Hero 25 0 0 0 13106 -mp 5); $m6 = Mana (Hero 25 0 0 0 13106 -mp 6)
Check "D29-HP gear mana below the edge adds exactly: 65530 + 1 = 65531, + 4 = 65534, + 5 = 65535 ($m1, $m4, $m5)" ($m1 -eq 65531 -and $m4 -eq 65534 -and $m5 -eq 65535)
$edge = Hero 25 0 0 0 13107 -mp 1
Check "D29-HP 65536 is clamped to 65535: 65530 + 6 and 65535 + 1 ($m6, $(Mana $edge), MaxMana $($edge.MaxMana))" ($m6 -eq 65535 -and (Mana $edge) -eq 65535 -and [int]$edge.MaxMana -eq 65535)
Check "D29-HP gear mana leaves life unchanged: 3 x 13107 = 39321 with or without mana ($(Life $edge))" ((Life $edge) -eq 39321 -and (Life (Hero 25 0 0 0 13107)) -eq 39321)

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs'))
Check 'D29-HP gear life and mana are summed in 16-bit fields: a total above 65535 would wrap [UNVERIFIED in game]' ($src.Contains('private ushort bonusHp, bonusMana = 0;') -and $src.Contains('bonusHp += (ushort)stats.Life;'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
