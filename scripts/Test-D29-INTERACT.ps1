# D29-INTERACT (X29-08) regression: Pure Kiss, Hug and Hold Hands are message 1022 actions 46 to 50, which are Canyon's
# CoupleActionRequest, Confirm, Refuse, Start and End (MsgInteract.cs 141-145, 454-590). Albetros had no case for 48, so a
# refusal was dropped with "Unknown interaction type" and the one who asked never heard the no. The server now sends 48
# back to the asker, sends a request only to a player within Canyon's view of 18 tiles on the same map, and journals
# each couple action. Calls the real helpers of the built Game server and reads the source.
# Not covered: the client's own animation, its wait for the answer, Stop Action, walking away or a disconnect while the
# action plays, and what a third player on screen sees [UNVERIFIED, needs two live 5987 clients].
# Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-INTERACT.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$ph = $game.GetTypes() | ? { $_.GetMethod('InteractInReach', $all) } | Select -First 1
$reach = $ph.GetMethod('InteractInReach', $all); $line = $ph.GetMethod('InteractLine', $all)
$player = $game.GetTypes() | ? { $_.FullName -eq 'Albetros.Game.Player' } | Select -First 1
$mapProp = $player.GetProperty('Map', $all)
$mapType = $mapProp.PropertyType
$mapMade = if ($mapType.IsAbstract -or $mapType.IsInterface) { ($game.GetTypes() + $mapType.Assembly.GetTypes()) | ? { $mapType.IsAssignableFrom($_) -and -not $_.IsAbstract -and -not $_.IsInterface } | Select -First 1 } else { $mapType }
function Field([Type]$t, [string]$n) { while ($t) { $f = $t.GetField($n, $all); if ($f) { return $f }; $t = $t.BaseType }; $null }
$loc = Field $player '_location'
function Role($map, [int]$x, [int]$y) {
    $r = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($player)
    $p = $loc.GetValue($r); $pt = $p.GetType(); $pt.GetField('X', $all).SetValue($p, [Convert]::ChangeType($x, $pt.GetField('X', $all).FieldType)); $pt.GetField('Y', $all).SetValue($p, [Convert]::ChangeType($y, $pt.GetField('Y', $all).FieldType)); $loc.SetValue($r, $p)
    if ($mapProp.CanWrite) { $mapProp.SetValue($r, $map) } else {
        $t = $player; $done = $false
        while ($t -and -not $done) { foreach ($f in $t.GetFields($all)) { if ($f.FieldType -eq $mapType -or $mapType.IsAssignableFrom($f.FieldType)) { $f.SetValue($r, $map); $done = $true; break } }; $t = $t.BaseType }
    }
    $r
}
$m1 = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($mapMade); $m2 = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($mapMade)
$a = Role $m1 100 100
function In($x, $y) { [bool]$reach.Invoke($null, @($x, $y)) }
Check "D29-INTERACT the role really stands on the test map ($([object]::ReferenceEquals($mapProp.GetValue($a), $m1)))" ([object]::ReferenceEquals($mapProp.GetValue($a), $m1))
Check 'D29-INTERACT a player next to you can be asked' (In $a (Role $m1 101 100))
Check 'D29-INTERACT 18 tiles away is still within the view' (In $a (Role $m1 118 82))
Check 'D29-INTERACT 19 tiles away is out of reach' (-not (In $a (Role $m1 119 100)) -and -not (In $a (Role $m1 100 81)))
Check 'D29-INTERACT the same spot on another map is out of reach' (-not (In $a (Role $m2 100 100)))
Check 'D29-INTERACT a missing player is out of reach' (-not (In $a $null) -and -not (In $null $a))
$names = 46..50 | % { $line.Invoke($null, @([int]$_, [uint32]11, [uint32]22, [uint32]5)) }
Check "D29-INTERACT each couple action has its own journal name ($($names -join ' | '))" ($names[0] -eq 'couple action=46 request sender=11 target=22 effect=5' -and $names[1] -like '*=47 confirm *' -and $names[2] -like '*=48 refuse *' -and $names[3] -like '*=49 start *' -and $names[4] -like '*=50 end *')

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
$i = $src.IndexOf('case InteractAction.InteractRequest:'); $body = $src.Substring($i, $src.IndexOf('Unknown interaction type', $i) - $i)
Check 'D29-INTERACT a request goes only to the player asked, and only within reach' ($body.Contains("if (obj == null || !InteractInReach(user, obj)) return;`r`n`r`n                                            obj.Send(receive);"))
$refuse = $body.Substring($body.IndexOf('case InteractAction.Interact:')); $refuse = $refuse.Substring(0, $refuse.IndexOf('case InteractAction.InteractUnknown:'))
Check 'D29-INTERACT a refusal (48) goes back to the one who asked, not to the whole screen' ($refuse.Contains('asker.Send(receive);') -and -not $refuse.Contains('SendToScreen'))
Check 'D29-INTERACT every couple action is journaled' (([regex]::Matches($body, 'InteractJournal\(user, receive\);')).Count -eq 5)
Check 'D29-INTERACT a confirm is seen by everyone on screen, so both and the onlookers play it' ($body.Contains("InteractJournal(user, receive);`r`n                                            user.SendToScreen(receive, false);"))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
