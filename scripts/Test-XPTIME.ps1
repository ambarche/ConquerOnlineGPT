# XPTIME: how long the XP skills last. Runs AttackProcessor.XpSkillTime of the built game server (build-next, or
# build) for casts and for 0 to 120 kills, and checks that the cast and the kill code of Handler.cs use it and that the
# old Albetros times (15 s, 22 s, 30 s, +750/+700 while less than 25 s are left) are gone. Starts no server.
# Run with 32-bit PowerShell: powershell.exe from SysWOW64.
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot; $out = if (Test-Path "$repo\build-next\ClassicEvolution.Native\Albetros.Game.exe") { 'build-next' } else { 'build' }
$all = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'; $script:passed = 0; $script:total = 0
function Check([string]$name, $good) { $script:total++; if ($good) { $script:passed++; "PASS XPTIME $name" } else { "FAIL XPTIME $name" } }
$game = [Reflection.Assembly]::LoadFrom("$repo\$out\ClassicEvolution.Native\Albetros.Game.exe")
$time = $game.GetType('Albetros.Game.AttackProcessor', $true).GetMethod('XpSkillTime', $all)
Check 'AttackProcessor.XpSkillTime is there' ($null -ne $time)
function T([uint16]$skill, [int]$kills) { [uint32]$time.Invoke($null, [object[]]@($skill, $kills)) }
foreach ($skill in 1110, 1025) {
    $name = if ($skill -eq 1110) { 'Cyclone' } else { 'Superman' }
    Check "$name lasts 20 s from the cast" ((T $skill 0) -eq 20000)
    $want = @{0=20000; 1=21000; 5=25000; 30=50000; 99=119000; 100=120000; 101=120000; 120=120000}
    $got = @($want.Keys | Sort-Object | Where-Object { (T $skill $_) -ne $want[$_] })
    Check "$name gets 1 s for each kill, at most 100 s more (0 1 5 30 99 100 101 120 kills)" ($got.Count -eq 0)
    Check "$name never lasts beyond 120 s, even after 1000000 kills" ((T $skill 1000000) -eq 120000)
    Check "$name is not shortened by a negative count" ((T $skill -5) -eq 20000)
    $grow = $true; foreach ($k in 0..99) { if ((T $skill ($k + 1)) -le (T $skill $k)) { $grow = $false } }
    Check "$name grows with every one of the first 100 kills" $grow
}
Check 'Oblivion lasts 30 s' ((T 10390 0) -eq 30000 -and (T 10390 30) -eq 30000)
Check 'Accuracy lasts 120 s' ((T 1015 0) -eq 120000)
Check 'Shield lasts 120 s' ((T 1020 0) -eq 120000)
Check 'other skills get no time from here (FatalStrike, Vortex, Fly keep their own)' ((T 6011 0) -eq 0 -and (T 6012 0) -eq 0 -and (T 8002 0) -eq 0)
$code = [IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Handlers\Attack\Handler.cs")
Check 'the cast of Cyclone and Superman uses it' ($code.Contains('role.CycloneDuration = XpSkillTime(1110, 0); role.KoCount = 0;') -and $code.Contains('role.SupermanDuration = XpSkillTime(1025, 0); role.KoCount = 0;'))
Check 'the cast of Oblivion, Accuracy and Shield uses it' ($code.Contains('Effect2.Oblivion, (int)XpSkillTime(10390, 0)') -and $code.Contains('Effect1.StarOfAccuracy, (int)XpSkillTime(1015, 0)') -and $code.Contains('Effect1.Shield, (int)XpSkillTime(1020, 0)'))
Check 'a kill counts first and then sets the end from the count' ($code -match '(?s)role\.KoCount\+\+;\s*switch \(role\.ActiveXpSkill\)\s*\{\s*case 1110:\s*role\.CycloneDuration = XpSkillTime\(1110, role\.KoCount\);\s*break;\s*case 1025:\s*role\.SupermanDuration = XpSkillTime\(1025, role\.KoCount\);')
Check 'the old Albetros times are gone' (-not ($code -match 'CycloneDuration = 15000|SupermanDuration = 15000|Oblivion, 22000|StarOfAccuracy, 30000|Effect1\.Shield, 30000|CycloneDuration \+= 750|SupermanDuration \+= 700'))
"XPTIME=$script:passed/$script:total" + $(if ($script:passed -eq $script:total) { ' PASS' } else { ' FAIL' })
if ($script:passed -ne $script:total) { exit 1 }
