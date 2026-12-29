# D29-SILVER (X29-11): dropping silver on the floor, kept apart from trade. Starts no server, client or database.
# The native server had no case for MsgItem 38 (Canyon ItemActionType.InventoryDropSilver), so a silver drop was ignored.
# Calls the real Player.TryNativeDropSilver of the built Game server on a raw player; without a database every debit stays
# unknown, so a drop that reaches the debit must leave no pile. That the 5987 client sends 38 is [UNVERIFIED].
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-SILVER.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType }; throw "no field $name" }
function Set-Field($o, [string]$n, $v) { (Find-Field $o.GetType() $n).SetValue($o, $v) }
function Get-Field($o, [string]$n) { (Find-Field $o.GetType() $n).GetValue($o) }
$playerType = $game.GetType('Albetros.Game.Player', $true)
$mapType = $game.GetType('Albetros.Game.Map', $true)
$kernel = $game.GetType('Albetros.Game.Kernel', $true)
$clients = $kernel.GetField('Clients', $all).GetValue($null)
$drop = $playerType.GetMethod('TryNativeDropSilver', $all)
$max = [uint32]$playerType.GetField('MaxSilverDrop', $all).GetValue($null)
$map = [Activator]::CreateInstance($mapType, [object[]]@([uint32]1002, [uint32]1002))
$script:uid = 10000900
function Hero([uint32]$money) {
    $h = New-Raw $playerType
    foreach ($name in 'nativeCryptographer', 'persistenceGate') {
        $f = Find-Field $playerType $name
        $f.SetValue($h, $(if ($f.FieldType -eq [object]) { New-Object object } else { New-Raw $f.FieldType }))
    }
    $script:uid++; $h.UID = [uint32]$script:uid; $h.FinishedLogin = $true
    Set-Field $h '_health' ([uint32]500); Set-Field $h '_money' $money; Set-Field $h '_cp' ([uint32]0); Set-Field $h 'nativeCurrencyLoaded' $true
    $loc = Find-Field $playerType '_location'; $loc.SetValue($h, [Activator]::CreateInstance($loc.FieldType, [object[]]@(300, 278)))
    $playerType.GetProperty('Map', $all).SetValue($h, $map)
    [void]$clients.TryAdd($h.UID, $h)
    $h
}
function Piles { @($map.Objects | Where-Object { $_.GetType().Name -eq 'GroundItem' }).Count }
# As the world thread does: the upgradeable read lock is held while one packet is handled.
$gate = $kernel.GetField('worldGate', $all).GetValue($null)
function Drop($h, [uint32]$amount) {
    $gate.EnterUpgradeableReadLock()
    try { [string]$drop.Invoke($h, [object[]]@($amount)) } catch { 'THROW ' + $_.Exception.InnerException.GetType().Name } finally { $gate.ExitUpgradeableReadLock() }
}

Check 'D29-SILVER the limit is Canyon''s 10,000,000' ($max -eq 10000000)
$h = Hero 5000
$r0 = Drop $h 0; $r1 = Drop $h ($max + 1)
Check "D29-SILVER 0 and more than 10,000,000 are refused ($r0)" ($r0 -eq "Drop between 1 and $max silver." -and $r1 -eq $r0 -and (Get-Field $h '_money') -eq 5000 -and (Piles) -eq 0)
$r2 = Drop $h 5001
Check "D29-SILVER more than the purse is refused, nothing moves ($r2)" ($r2 -eq 'You do not have that much silver.' -and (Get-Field $h '_money') -eq 5000 -and (Piles) -eq 0)
Set-Field $h 'Trade' (New-Raw (Find-Field $playerType 'Trade').FieldType)
$r3 = Drop $h 100
Check "D29-SILVER an open trade refuses the drop, apart from trade ($r3)" ($r3 -eq 'Finish trading first.' -and (Get-Field $h '_money') -eq 5000 -and (Piles) -eq 0)
Set-Field $h 'Trade' $null; Set-Field $h '_health' ([uint32]0)
$r4 = Drop $h 100
Check "D29-SILVER a dead player drops nothing ($r4)" ($r4 -eq 'You cannot drop silver now.' -and (Get-Field $h '_money') -eq 5000 -and (Piles) -eq 0)
Set-Field $h '_health' ([uint32]500)
$r5 = Drop $h 5000
Check "D29-SILVER exact balance with no floor data or no database leaves silver and floor as they were ($r5)" ((Get-Field $h '_money') -eq 5000 -and (Piles) -eq 0)

$p = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs'))
$d = $p.Substring($p.IndexOf('internal string TryNativeDropSilver(')); $d = $d.Substring(0, $d.IndexOf('internal bool TryNativeGroundPickup('))
Check 'D29-SILVER the free cell is checked with the item rule before any debit' ($d.IndexOf('ItemCheck(map, point)') -lt $d.IndexOf('CommitNativeCurrency(before - amount, _cp)'))
Check 'D29-SILVER an unknown debit makes no pile and ends the session for the login check' ($d -match 'Indeterminate\) \{ uncertain = true; return; \}' -and $d.Contains('if (uncertain) { Disconnect(false); return null; }'))
Check 'D29-SILVER a pile that cannot be placed gives the silver back' ($d -match '(?s)catch \(Exception\)\s*\{\s*//[^\n]*\s*if \(CommitNativeCurrency\(before, _cp\)')
Check 'D29-SILVER the pile is anyone''s, a silver look by amount, and logged' ($d.Contains('new GroundItem(Monster.SilverPileKind(amount), amount, point, map, 0)') -and $d.Contains('Handler.PlayJournal.Write(this, "silver", "drop amount="'))
$pick = $p.Substring($p.IndexOf('internal bool TryNativeGroundPickup(')); $pick = $pick.Substring(0, 2500)
Check 'D29-SILVER one pickup: the pile is settled before the credit and removed after it' ($pick.IndexOf('ground.SettlementPending = true;') -lt $pick.IndexOf('TryCreditNativeCurrency(') -and $pick.IndexOf('TryCreditNativeCurrency(') -lt $pick.IndexOf('Map.Remove(ground, false);') -and $pick.Contains('ground.SettlementPending ||'))
Check 'D29-SILVER a purse at the cap leaves the pile on the floor' ($p -match '(?s)internal bool TryCreditNativeCurrency\(uint money, uint cp\).{0,300}nextMoney > \(uint\)Common\.MAX_USERMONEY.{0,40}return false;')
$h2 = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
Check 'D29-SILVER MsgItem 38 reaches the drop and tells the refusal' ($h2 -match '(?s)case \(ItemAction\)38:.{0,120}user\.TryNativeDropSilver\(request\.Id\);\s*if \(kept != null\) user\.SendSystemMsg\(kept\);')

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
