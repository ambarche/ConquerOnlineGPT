# D29-FORGE (NP4/STB) regression: the stabilizer rules as the server decides them today. Calls the real
# StabilizerWindow, SolidifyCost, StonesNeeded, ReadStones and StabilizerQuote of the built Game server. Covered: which
# window each option of RefineryStabilizer 7538 and PurificationStabilizer 7763 opens, the point cost of every level for
# refinery and purification (with the level under it), the minimum of 10, Permanent Stone 10 and Big Permanent Stone 100
# points, how many stones of the list are counted (StonesNeeded stops at the first stone that covers the cost, so an
# item after that stone is never read), and how the stone list of the solidify message 1038 is read (distinct UIDs).
# A sequence of item types does not prove the debit of a stack. Not covered: the chosen equipment UID in the 5987
# window, the Stabilize tab opened directly, the stones taken from the database, cancel, double submit, rollback and
# the bag after relog [UNVERIFIED]. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-FORGE.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$player = $game.GetType('Albetros.Game.Player', $true)
$npc = $game.GetTypes() | ? { $_.GetMethod('StabilizerWindow', $all) } | Select -First 1
function Win([uint32]$n, [uint32]$o) { [uint32]$npc.GetMethod('StabilizerWindow', $all).Invoke($null, @($n, $o)) }
function Cost([bool]$art, [uint32]$lv, [uint32]$old) { [int]$player.GetMethod('SolidifyCost', $all).Invoke($null, @($art, $lv, $old)) }
function Stones([int]$cost, [uint32[]]$types) { $p = New-Object object[] 3; $p[0] = $cost; $p[1] = $types; $p[2] = 0; $n = [int]$player.GetMethod('StonesNeeded', $all).Invoke($null, $p); @($n, [int]$p[2]) }
function Quote([bool]$art, [string]$name, [int]$cost, [int]$pts) { [string]$player.GetMethod('StabilizerQuote', $all).Invoke($null, @($art, $name, $cost, $pts)) }

Check 'D29-FORGE 7538 option 1 opens window 448; 7763 options 1 and 2 open 455 and 459; anything else opens nothing' ((Win 7538 1) -eq 448 -and (Win 7763 1) -eq 455 -and (Win 7763 2) -eq 459 -and (Win 7538 2) -eq 0 -and (Win 7763 3) -eq 0 -and (Win 7000 1) -eq 0)
$ref = (1..10 | % { Cost $false $_ 0 }) -join ','; $soul = (1..10 | % { Cost $true $_ 0 }) -join ','
Check "D29-FORGE refinery points by level: $ref" ($ref -eq '10,30,70,150,270,430,610,800,1000,1200')
Check "D29-FORGE purification points by level: $soul" ($soul -eq '10,30,60,100,150,200,300,400,600,800')
Check 'D29-FORGE only the difference to the level under it is paid, never less than 10' ((Cost $false 5 3) -eq 200 -and (Cost $true 10 9) -eq 200 -and (Cost $false 2 2) -eq 10 -and (Cost $true 1 1) -eq 10)
Check 'D29-FORGE level 0 and levels outside the table cannot be stabilized' ((Cost $false 0 0) -eq -1 -and (Cost $false 11 0) -eq -1 -and (Cost $true 3 11) -eq -1)
$a = Stones 150 @(723695, 723695); $b = Stones 150 @(723694, 723695, 723695); $c = Stones 30 @(723694, 723694); $d = Stones 30 @(723694, 723694, 723694)
Check "D29-FORGE stones are used in order until the cost is met: 2 big for 150 ($($a -join '/')), 1 small + 2 big ($($b -join '/')), 3 small for 30 ($($d -join '/'))" ($a[0] -eq 2 -and $a[1] -eq 0 -and $b[0] -eq 3 -and $d[0] -eq 3)
Check "D29-FORGE too few points use nothing and tell what is missing ($($c -join '/'))" ($c[0] -eq 0 -and $c[1] -eq 10)
$e = Stones 30 @(723694, 1088001); $f = Stones 30 @(723695, 1088001)
Check "D29-FORGE an item that is not a stone, read before the cost is covered, refuses the payment ($($e -join '/'))" ($e[0] -eq -1 -and $e[1] -eq 0)
Check "D29-FORGE an item after the stone that already covers the cost is never read ($($f -join '/'))" ($f[0] -eq 1 -and $f[1] -eq 0)
$g = Stones 100 @(723695); $h = Stones 110 @(723695)
Check "D29-FORGE one Big Permanent Stone pays exactly 100 ($($g -join '/')) and leaves 10 missing at 110 ($($h -join '/'))" ($g[0] -eq 1 -and $g[1] -eq 0 -and $h[0] -eq 0 -and $h[1] -eq 10)
function Frame([int]$action, [uint32[]]$ids, [int]$count = -1, [int]$declared = -1) {
    if ($count -lt 0) { $count = $ids.Length }
    $b = New-Object byte[] (16 + 4 * $ids.Length)
    $len = if ($declared -ge 0) { $declared } else { $b.Length }
    [BitConverter]::GetBytes([uint16]$len).CopyTo($b, 0); [BitConverter]::GetBytes([uint16]1038).CopyTo($b, 2)
    [BitConverter]::GetBytes([uint16]$action).CopyTo($b, 4); [BitConverter]::GetBytes([int]$count).CopyTo($b, 12)
    for ($i = 0; $i -lt $ids.Length; $i++) { [BitConverter]::GetBytes($ids[$i]).CopyTo($b, 16 + 4 * $i) }
    , $b
}
function Read([byte[]]$frame) { $p = New-Object object[] 1; $p[0] = $frame; $r = $player.GetMethod('ReadStones', $all).Invoke($null, $p); if ($r -eq $null) { 'null' } else { (@($r) -join ',') } }
$r1 = Read (Frame 0 @(501, 502, 501, 503)); $r2 = Read (Frame 1 @(7, 7, 7))
Check "D29-FORGE the 1038 stone list keeps each UID once, in its order ($r1; $r2)" ($r1 -eq '501,502,503' -and $r2 -eq '7')
$r3 = Read (Frame 2 @(501)); $r4 = Read (Frame 0 @(501, 502) 3); $r5 = Read (Frame 0 @(501, 502) 2 20); $r6 = Read (Frame 0 @() 0)
Check "D29-FORGE a 1038 list with another action, more UIDs than it holds or a shorter declared length is refused; an empty list is empty ($r3; $r4; $r5; [$r6])" ($r3 -eq 'null' -and $r4 -eq 'null' -and $r5 -eq 'null' -and $r6 -eq '')
$q1 = Quote $false 'Blade' 150 100; $q2 = Quote $true 'Armor' 0 0
Check "D29-FORGE the quote names the tab, the cost, the points and what is missing ($q1)" ($q1 -eq 'Forging > Refine > Stabilize. Blade needs 150 points. Unlocked stones: 100 points (one per stack). You need 50 more.')
Check "D29-FORGE without a temporary bonus or stones the quote says what to bring ($q2)" ($q2 -eq 'Forging > Soul > Stabilize. Bring gear with an active temporary purification bonus. Bring unlocked Permanent Stones (10 points) or Big Permanent Stones (100).')

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }