# D31-COOL: which effect the pose Cool shows for each class and set. Uses the built game server in build-next (or build); starts no server.
# Run with 32-bit PowerShell. The command is 230 + class * 0x10000, and + 0x01000000 for the full set (client 5987, 0x7519F3).
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot; $out = if (Test-Path "$repo\build-next\ClassicEvolution.Native\Albetros.Game.exe") { 'build-next' } else { 'build' }
$all = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'; $script:passed = 0; $script:total = 0
function Check([string]$name, $good) { $script:total++; if ($good) { $script:passed++ } else { "FAIL $name" } }
$game = [Reflection.Assembly]::LoadFrom("$repo\$out\ClassicEvolution.Native\Albetros.Game.exe")
$playerType = $game.GetType('Albetros.Game.Player', $true); $itemType = $game.GetType('Albetros.Game.Structures+ItemInfo', $true)
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType } }
function Item([uint32]$id) { $i = New-Raw $itemType; $m = $itemType.GetMember('StaticID', $all)[0]; if ($m -is [Reflection.PropertyInfo]) { $m.SetValue($i, $id, $null) } else { $m.SetValue($i, $id) }; $i }
$cool = $playerType.GetMethod('CoolCommand', $all); $equipment = Find-Field $playerType 'Equipment'
$none = 230
# One player with the slots that are given; what is left out is empty. Every player is new, so the five seconds do not matter here.
function Cool([int]$class, [hashtable]$slots) {
    $hero = New-Raw $playerType; $gear = New-Raw $equipment.FieldType; $equipment.SetValue($hero, $gear); (Find-Field $playerType '_profession').SetValue($hero, [byte]$class)
    foreach ($slot in $slots.Keys) { $gear.$slot = Item $slots[$slot] }
    [long]$cool.Invoke($hero, @([DateTime]::UtcNow, $true))
}
function Part([int]$class) { $none + $class * 0x10000 }
function Full([int]$class) { (Part $class) + 0x01000000 }
function Set-Of([hashtable]$more) { $set = @{ Headgear = 117309; Necklace = 120249; Ring = 150249; Boots = 160249; Armor = 134309 }; foreach ($k in $more.Keys) { $set[$k] = $more[$k] }; $set }
foreach ($class in 100, 135, 145) {
    Check "class ${class}: no super armor, no effect" ((Cool $class @{ Armor = 134308; WeaponR = 421339 }) -eq $none)
    Check "class ${class}: the armor alone" ((Cool $class @{ Armor = 134309 }) -eq (Part $class))
    Check "class ${class}: the whole set with a backsword" ((Cool $class (Set-Of @{ WeaponR = 421339 })) -eq (Full $class))
    foreach ($slot in 'Headgear', 'Necklace', 'Ring', 'Boots', 'WeaponR') {
        $set = Set-Of @{ WeaponR = 421339 }; $set.Remove($slot); Check "class ${class}: without $slot it is not the whole set" ((Cool $class $set) -eq (Part $class))
        $set = Set-Of @{ WeaponR = 421339 }; $set[$slot]--; Check "class ${class}: $slot is only elite" ((Cool $class $set) -eq (Part $class))
    }
}
Check 'Trojan: one blade is not the whole set, two are' ((Cool 15 (Set-Of @{ WeaponR = 410339 })) -eq (Part 15) -and (Cool 15 (Set-Of @{ WeaponR = 410339; WeaponL = 420339 })) -eq (Full 15))
Check 'Trojan: an elite second blade is not the whole set' ((Cool 15 (Set-Of @{ WeaponR = 410339; WeaponL = 420338 })) -eq (Part 15))
Check 'Warrior: two-handed weapon, or blade and shield' ((Cool 25 (Set-Of @{ WeaponR = 560339 })) -eq (Full 25) -and (Cool 25 (Set-Of @{ WeaponR = 410339; WeaponL = 900309 })) -eq (Full 25) -and
    (Cool 25 (Set-Of @{ WeaponR = 560339; WeaponL = 900308 })) -eq (Part 25))
Check 'a backsword beside an elite blade is not the whole set' ((Cool 15 (Set-Of @{ WeaponR = 421339; WeaponL = 410338 })) -eq (Part 15))
Check 'Archer: a bow with and without arrows' ((Cool 45 (Set-Of @{ WeaponR = 500329 })) -eq (Full 45) -and (Cool 45 (Set-Of @{ WeaponR = 500329; WeaponL = 1050002 })) -eq (Full 45))
Check 'Ninja: the client has one effect only, and it comes with the armor' ((Cool 55 @{ Armor = 135309 }) -eq (Full 55) -and (Cool 55 @{ Armor = 135308 }) -eq $none)
Check 'classes without an effect in the client' ((Cool 65 (Set-Of @{ WeaponR = 610339; WeaponL = 610339 })) -eq $none)
"D31_COOL=$script:passed/$script:total$(if ($script:passed -eq $script:total) { ' PASS' })"
if ($script:passed -ne $script:total) { exit 1 }
