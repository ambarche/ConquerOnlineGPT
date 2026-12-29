# D29-JAIL (X29-12): PvP in jail 6000 and 6001 gives no new flashing blue name; other maps, PK points and existing names stay.
# Calls the real AttackProcessor.GiveBlueName of the built Game server on raw objects. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-JAIL.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$raw = { param($t) [Runtime.Serialization.FormatterServices]::GetUninitializedObject($t) }
$mapType = $game.GetType('Albetros.Game.Map', $true)
$playerType = $game.GetType('Albetros.Game.Player', $true)
$give = $game.GetType('Albetros.Game.AttackProcessor', $true).GetMethod('GiveBlueName', $all)
$flagType = ($playerType.GetMethods($all) | Where-Object { $_.Name -eq 'ContainsFlag1' } | Select-Object -First 1).GetParameters()[0].ParameterType
$blue = [Enum]::Parse($flagType, 'BlueName')
function Field($type, [string]$name) { for ($t = $type; $t; $t = $t.BaseType) { $f = $t.GetField($name, $all); if ($f) { return $f } }; throw "no field $name" }
# Returns 'none' when GiveBlueName returned before AddEffect1, otherwise 'blue' (flag set) or 'reached' (AddEffect1 ran into the raw object).
function Hit([uint32]$map) {
    $m = & $raw $mapType; (Field $mapType '<ID>k__BackingField').SetValue($m, $map)
    $p = & $raw $playerType; $playerType.GetProperty('Map', $all).SetValue($p, $m)
    try { $give.Invoke($null, [object[]]@($p, 20000)) | Out-Null } catch { return $(if ($_.Exception.ToString() -match 'AddEffect1') { 'reached' } else { 'error: ' + $_.Exception.InnerException.Message }) }
    if ($playerType.GetMethod('ContainsFlag1', $all).Invoke($p, [object[]]@($blue))) { 'blue' } else { 'none' }
}
$jail = Hit 6000; $prison = Hit 6001; $twin = Hit 1002; $market = Hit 1036; $war = Hit 1038
Check "D29-JAIL 6000 gives no blue name ($jail)" ($jail -eq 'none')
Check "D29-JAIL 6001 gives no blue name ($prison)" ($prison -eq 'none')
Check "D29-JAIL ordinary maps 1002 and 1036 still give it ($twin, $market)" (($twin -eq 'blue' -or $twin -eq 'reached') -and ($market -eq 'blue' -or $market -eq 'reached'))
Check "D29-JAIL Guild War map 1038 keeps its owner rule BN1 ($war)" ($war -eq 'none')

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Attack\Handler.cs'))
Check 'D29-JAIL the jail rule sits only in GiveBlueName, before AddEffect1' ($src -match 'Map\.ID == 6000 \|\| attacker\.Map\.ID == 6001\)\) return;\s+attacker\.AddEffect1\(Effect1\.BlueName, time\);')
Check 'D29-JAIL stored PK is unchanged: a kill still sets 10 points, 3 on a red name' ($src.Contains('GiveBlueName(role, 20000);') -and $src.Contains('pkPoints = 10;') -and $src.Contains('pkPoints = 3;'))
Check 'D29-JAIL a hit on a player still asks GiveBlueName; a guard hit keeps its own blue name' ($src.Contains('GiveBlueName(role, 10000);') -and $src.Contains('role.AddEffect1(Effect1.BlueName, 10000);'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
