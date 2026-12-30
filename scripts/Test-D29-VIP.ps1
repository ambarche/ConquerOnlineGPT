# D29-VIP (VW1) regression: the VIP Rights travel rules as the server decides them today. Calls the real PacketHandler
# helpers of the built Game server. Covered: which 1128 frames are read (the 40-byte frame of the 5987 window, which the
# server once refused as "wrong length 40", log 27 Dec 02:48-02:59 UTC, and Canyon's 25 + name), the level each
# teleport needs at VIP 0, 1, 2, 3 and 6, the refusal and wait sentences, and the invitation frame. Remote Warehouse
# and Remote Repair reach the server (log 26-28 Dec, refusals at VIP 0 and "nothing to repair" at VIP 2); a successful
# use at VIP 1 or 2, jail, stale windows, funds and time left after relog are not covered [UNVERIFIED].
# Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-VIP.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$h = $game.GetType('Albetros.Game.PacketHandler', $true)
function Vip([string]$m, [object[]]$a) { $x = New-Object object[] $a.Count; for ($i = 0; $i -lt $a.Count; $i++) { $v = $a[$i]; if ($v -is [Management.Automation.PSObject]) { $v = $v.BaseObject }; $x[$i] = $v }; $h.GetMethod($m, $all).Invoke($null, $x) }
function Frame([int]$size, [int]$mode, [int]$place, [byte]$nameLen = 0) {
    $f = New-Object byte[] $size
    [BitConverter]::GetBytes([uint16]($size - 8)).CopyTo($f, 0); [BitConverter]::GetBytes([uint16]1128).CopyTo($f, 2)
    [BitConverter]::GetBytes($mode).CopyTo($f, 4); [BitConverter]::GetBytes($place).CopyTo($f, 8); $f[16] = $nameLen
    , $f
}
function Point([int]$place, [byte]$vip, [int]$mode = 0) { [byte[]]$fr = Frame 40 $mode $place; $p = New-Object object[] 2; $p[0] = $fr; $p[1] = $vip; [int]$h.GetMethod('PersonalVipPoint', $all).Invoke($null, $p) }
function Req([byte[]]$fr) { $p = New-Object object[] 1; $p[0] = $fr; [bool]$h.GetMethod('VipRequest', $all).Invoke($null, $p) }
$window = Frame 40 0 2
Check 'D29-VIP the 40-byte frame of the 5987 VIP window is read (the old "wrong length 40")' ((Req $window))
Check "D29-VIP Canyon's frame of 25 bytes plus the name is read" ((Req (Frame 29 0 2 4)) -and (Req (Frame 25 0 2 0)))
$dirty = Frame 40 0 2; $dirty[20] = 1; $short = Frame 24 0 2; $bad = Frame 40 0 2; $bad[2] = 0
Check 'D29-VIP a 40-byte frame with data after the place, a short frame or another type is refused' (-not (Req $dirty) -and -not (Req $short) -and -not (Req $bad))
function Req([byte[]]$fr) { $p = New-Object object[] 1; $p[0] = $fr; [bool]$h.GetMethod('VipRequest', $all).Invoke($null, $p) }
Check 'D29-VIP City Teleport (places 1-5) needs VIP 2: refused at 0 and 1, allowed at 2 and 6' ((Point 2 0) -eq 0 -and (Point 2 1) -eq 0 -and (Point 2 2) -eq 2 -and (Point 5 6) -eq 5)
Check 'D29-VIP Portal Teleport (places 6-31) needs VIP 3: refused at 2, allowed at 3 and 6' ((Point 6 2) -eq 0 -and (Point 6 3) -eq 6 -and (Point 31 6) -eq 31)
Check 'D29-VIP place 0 and places outside the list are never allowed, even at VIP 6' ((Point 0 6) -eq 0 -and (Point 32 6) -eq 0 -and (Point -1 6) -eq 0)
Check 'D29-VIP a team request (mode 1) is not a personal teleport' ((Point 2 6 1) -eq 0)
Check 'D29-VIP team levels: City 3, Portal 6' ([byte](Vip 'VipTravelLevel' @($true, 2)) -eq 3 -and [byte](Vip 'VipTravelLevel' @($true, 6)) -eq 6 -and [byte](Vip 'VipTravelLevel' @($false, 6)) -eq 3)
Check 'D29-VIP the refusal names the service, the level needed and the own level' ((Vip 'VipLevelRefusal' @('City Teleport', [byte]2, [byte]0)) -eq 'City Teleport needs VIP level 2. Your VIP level is 0.' -and $null -eq (Vip 'VipLevelRefusal' @('City Teleport', [byte]2, [byte]2)))
$w1 = Vip 'VipWait' @('City Teleport', [TimeSpan]::FromSeconds(156)); $w2 = Vip 'VipWait' @('City Teleport', [TimeSpan]::FromSeconds(0.2)); $w3 = Vip 'VipWait' @('City Teleport', [TimeSpan]::Zero)
Check "D29-VIP the wait is told in minutes and seconds, rounded up, and is over at zero ($w1 / $w2)" ($w1 -eq 'City Teleport is not ready yet: 2 minutes 36 seconds left.' -and $w2 -eq 'City Teleport is not ready yet: 1 second left.' -and $null -eq $w3)
$q = [byte[]](Vip 'VipQuestion' @(4, 'Nick'))
Check 'D29-VIP the team question is a 40-byte 1128 frame: mode 2, place, 30 seconds, the name at 16' ($q.Length -eq 40 -and [BitConverter]::ToUInt16($q, 2) -eq 1128 -and [BitConverter]::ToInt32($q, 4) -eq 2 -and [BitConverter]::ToInt32($q, 8) -eq 4 -and [BitConverter]::ToInt32($q, 12) -eq 30 -and [Text.Encoding]::ASCII.GetString($q, 16, 4) -eq 'Nick' -and $q[20] -eq 0)
$long = [byte[]](Vip 'VipQuestion' @(4, ('X' * 40)))
Check 'D29-VIP a long name is cut at 15 letters and stays a C string' ($long[30] -eq [byte][char]'X' -and $long[31] -eq 0)

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
