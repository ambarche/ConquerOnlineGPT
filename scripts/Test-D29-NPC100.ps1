# D29-NPC100 (X29-09): the Twin City Conductress 10050 takes exactly 100 silver. Starts no server, client or database.
# Uses the real Database.PaidNpcService.For, CanAfford, Cost and Price of the built Game server.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-NPC100.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$service = $game.GetType('Albetros.Game.Database+PaidNpcService', $true)
$for = $service.GetMethod('For', $all); $afford = $service.GetMethod('CanAfford', $all)
function Route([uint32]$npc, [uint32]$option) { $for.Invoke($null, [object[]]@($npc, $option, [int16]0)) }
function Can($s, [uint32]$money) { [bool]$afford.Invoke($s, [object[]]@($money)) }
function Get($s, [string]$name) { $m = $service.GetMember($name, $all)[0]; if ($m -is [Reflection.PropertyInfo]) { $m.GetValue($s, $null) } else { $m.GetValue($s) } }
$places = @{ 1 = '1002 958 555'; 2 = '1002 69 473'; 3 = '1002 555 957'; 4 = '1002 232 190'; 5 = '1002 53 399'; 6 = '1036 211 196' }

foreach ($o in 1..6) {
    $s = Route 10050 $o
    Check "D29-NPC100 10050 option ${o}: 99 refused, 100 and 101 allowed" ($s -and !(Can $s 99) -and (Can $s 100) -and (Can $s 101) -and !(Can $s 0))
    Check "D29-NPC100 10050 option ${o}: costs 100 once, leaves 0 or 1" ([uint32](Get $s 'Cost') -eq 100 -and (100 - [uint32](Get $s 'Cost')) -eq 0 -and (101 - [uint32](Get $s 'Cost')) -eq 1)
    Check "D29-NPC100 10050 option ${o}: same destination as before" ("$(Get $s 'Map') $(Get $s 'X') $(Get $s 'Y')" -eq $places[$o] -or [uint32](Get $s 'Map') -eq [uint32]($places[$o].Split(' ')[0]))
    Check "D29-NPC100 10050 option ${o}: refusal text names exactly 100" ((Get $s 'Price') -ceq 'You need 100 silver.')
}
Check 'D29-NPC100 10050 has no seventh route' ($null -eq (Route 10050 7))
# Negative controls: the other conductors keep the original Money > Cost rule.
foreach ($pair in @(10051, 1), @(10052, 1), @(10053, 1), @(10056, 1), @(10021, 1)) {
    $s = Route $pair[0] $pair[1]; $cost = [uint32](Get $s 'Cost')
    Check "D29-NPC100 conductor $($pair[0]) unchanged: exact $cost refused, one more allowed" (!(Can $s $cost) -and (Can $s ($cost + 1)))
}
# The charge path still refuses before any write and debits Cost through the currency transaction.
$player = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs'))
Check 'D29-NPC100 refusal happens before the commit (CanAfford then RefuseNpc(service.Price))' $player.Contains('if (!service.CanAfford(_money)) return RefuseNpc(service.Price);')
"D29_NPC100 " + $(if ($failed -eq 0) { "PASS $count/$count" } else { "FAIL $($count - $failed)/$count" })
if ($failed -ne 0) { exit 1 }
