# D30-EQUIP (T37, T33, T66, T125): builds the compiled regression scripts\Test-D30-EQUIP.cs against the built Game server,
# runs it, and adds source checks for the lines between the rules and the plan and for the order at login.
# What the checks cover is written at the top of Test-D30-EQUIP.cs. Starts no server, client or database.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-EQUIP.ps1
#
# T125 (owner, 31 Dec: two knives to the bow is refused, the other way works): the 5987 client decides this alone.
# launch-native5987.log, uid 10000049: knives on at 03:33:55 UTC, his report at 03:34:48, no Use of the bow in between;
# at 03:34:56 he takes both knives off, at 03:35:16 the bow goes on. Conquer.exe (read only), right click on a
# two-hander: 0x7441DE looks at slot 5; if it holds something, the weapon shown in the right hand is no bow (0x66855B)
# and the new one is a bow (0x476059), the client shows text 100047 at 0x744239 and sends nothing. The way with a named
# slot (0x745809, case 0x74645A) has no such rule: it refuses a bow only beside a shield. That dragging the bow onto the
# right hand takes this way is [UNVERIFIED] until one live try. The server side of it is covered below.
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$bin = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path
$out = Join-Path ([IO.Path]::GetTempPath()) ('d30-equip-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
try {
    foreach ($dll in Get-ChildItem -LiteralPath $bin -File | ? { $_.Extension -eq '.dll' -or $_.Name -eq 'Albetros.Game.exe' }) { Copy-Item -LiteralPath $dll.FullName -Destination $out }
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $exe = Join-Path $out 'EquipTest.exe'
    & $csc /nologo /platform:x86 /target:exe ('/out:' + $exe) ('/reference:' + (Join-Path $out 'Albetros.Game.exe')) ('/reference:' + (Join-Path $out 'Albetros.Core.dll')) (Join-Path $PSScriptRoot 'Test-D30-EQUIP.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test-D30-EQUIP.cs did not compile' }
    & $exe
    $code = $LASTEXITCODE
    $game = Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game'
    $gear = [IO.File]::ReadAllText((Join-Path $game 'Structures\Equipment.cs')); $packets = [IO.File]::ReadAllText((Join-Path $game 'Packet\PacketHandler.cs'))
    $move = $gear.Substring($gear.IndexOf('private bool MoveNativeEquipment(')); $move = $move.Substring(0, $move.IndexOf('// Why the last move was refused'))
    $login = $packets.Substring($packets.IndexOf('case DataAction.GetItemSet:')); $login = $login.Substring(0, $login.IndexOf('user.ShowNameColour();'))
    $checks = [ordered]@{
        'the slot values that the test copies are those of the server' = ($move.Contains('bool rightHand = loc == ItemLocation.WeaponR || loc == ItemLocation.ALTWeaponR;') -and $move.Contains('bool leftHand = loc == ItemLocation.WeaponL || loc == ItemLocation.ALTWeaponL;') -and $move.Contains('var leftSlot = (ItemLocation)((ushort)loc + 1);'))
        'nothing is told to the client before the save is certain' = ($move.IndexOf('if (result != Database.ItemMoveResult.Committed) return;') -gt 0 -and $move.IndexOf('if (result != Database.ItemMoveResult.Committed) return;') -lt $move.IndexOf('Owner.Send('))
        'an uncertain save ends the session' = $move.Contains('if (result == Database.ItemMoveResult.Indeterminate) Owner.Disconnect(false);')
        'at login the skills come before the gear and the gear before the check of the hands' = ($login.IndexOf('NativeLoginSkills(false)') -gt 0 -and $login.IndexOf('NativeLoginSkills(false)') -lt $login.IndexOf('Database.LoadGears(user)') -and $login.IndexOf('Database.LoadGears(user)') -lt $login.IndexOf('SeparateNativeHands()'))
    }
    foreach ($name in $checks.Keys) { if ($checks[$name]) { "PASS D30-EQUIP $name" } else { "FAIL D30-EQUIP $name"; $code = 1 } }
}
finally { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($code) { exit 1 }
