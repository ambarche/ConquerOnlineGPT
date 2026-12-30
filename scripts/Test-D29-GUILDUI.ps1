# D29-GUILDUI (X29-05) regression: the class boxes of the 5987 Guild Requirements window. GUI.ini dialog 393 has seven
# classes, each a label and a box: Trojan 2576/2581, Warrior 2577/2582, Taoist 2578/2583, Archer 2579/2584, Ninja
# 2580/2585, Monk 2586/2587 and Pirate 2588/2589. There is no Dragon-Warrior box in GUI.ini. The mask is Canyon's
# ProfessionPermission (Syndicate.cs): a set bit forbids, Trojan 1, Warrior 2, Taoist 4, Archer 8, Ninja 16, Monk 32,
# Pirate 64, Dragon-Warrior 128. The server keeps the mask as sent, so a closed-class bit never moves an open class,
# and an open class is judged by its own bit only. Calls the real Guild of the built Game server.
# Not covered: hiding the Monk and Pirate boxes. GUI.ini is pinned to the original client (Gate2-PinAssertions), so that
# needs a signed client update; whether Dragon-Warrior is only in the background picture is [UNVERIFIED].
# Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-GUILDUI.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function Field([Type]$t, [string]$n) { while ($t) { $f = $t.GetField($n, $all); if ($f) { return $f }; $t = $t.BaseType }; $null }
$guildType = $game.GetTypes() | ? { $_.Name -eq 'Guild' -and $_.GetMethod('CanJoin', $all) } | Select -First 1
$player = $game.GetTypes() | ? { $_.FullName -eq 'Albetros.Game.Player' } | Select -First 1
$data = Field $guildType '_data'
function NewGuild([int]$mask) {
    $g = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($guildType)
    $d = if ($data.FieldType.IsValueType) { [Activator]::CreateInstance($data.FieldType) } else { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($data.FieldType) }
    $data.SetValue($g, $d)
    [void]$guildType.GetMethod('SetRequirements', $all).Invoke($g, @([int]1, [int]0, $mask, $false)); $g
}
function Mask($g) { [int]$guildType.GetProperty('RequiredProfession', $all).GetValue($g) }
function Role([int]$prof) {
    $r = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($player)
    (Field $player '_level').SetValue($r, [Convert]::ChangeType(120, (Field $player '_level').FieldType))
    (Field $player '_reborn').SetValue($r, [byte]2); (Field $player '_profession').SetValue($r, [byte]$prof); $r
}
function Join($g, [int]$prof) { [bool]$guildType.GetMethod('CanJoin', $all).Invoke($g, @((Role $prof))) }
$open = [ordered]@{ Trojan = @(15, 1); Warrior = @(25, 2); Archer = @(45, 8); Ninja = @(55, 16); WaterTaoist = @(135, 4); FireTaoist = @(145, 4) }

foreach ($m in 0, 0x40, 0x80, 0xE0, 0x7F, 0xFF) {
    Check "D29-GUILDUI mask $m comes back from the guild as it was sent ($(Mask (NewGuild $m)))" ((Mask (NewGuild $m)) -eq $m)
}
$g = NewGuild 0xE0
Check 'D29-GUILDUI with Monk, Pirate and Dragon-Warrior ticked every open class can still join' (@($open.Keys | ? { -not (Join $g $open[$_][0]) }).Count -eq 0)
foreach ($k in $open.Keys) {
    $bit = $open[$k][1]
    Check "D29-GUILDUI $k is refused by its own box ($bit) and by no other open box" (-not (Join (NewGuild $bit) $open[$k][0]) -and (Join (NewGuild (0x1F -bxor $bit)) $open[$k][0]))
}
Check 'D29-GUILDUI a Monk (GM only, class closed) is still judged by the Monk box' (-not (Join (NewGuild 0x20) 65) -and (Join (NewGuild 0x1F) 65))
$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
Check 'D29-GUILDUI the 5987 mask is kept whole to its eight class bits' ($src.Contains('user.UsesNative5987Game ? received.RequiredProfession & 0xFF : received.RequiredProfession'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
