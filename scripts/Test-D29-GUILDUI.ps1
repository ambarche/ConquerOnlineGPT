# D29-GUILDUI (X29-05) regression: the class boxes of the 5987 Guild Requirements window. Both staged GUI.ini and
# GUI800X600.ini give dialog 393 eight classes, each a label and a box, with GBK comments: Trojan 2576/2581, Warrior
# 2577/2582, Taoist 2578/2583, Archer 2579/2584, Ninja 2580/2585, Monk 2586/2587, Pirate 2588/2589 and the client's
# Fighter (格斗家, Common.ini FighterMaleFace*) 2590/2591, far down the files with "//" comments. That Fighter is
# Dragon-Warrior and owns mask bit 128 is [UNVERIFIED] for 5987: only the order and Canyon's ProfessionPermission
# (Syndicate.cs: a set bit forbids, Trojan 1, Warrior 2, Taoist 4, Archer 8, Ninja 16, Monk 32, Pirate 64,
# Dragon-Warrior 128) point to it. The server keeps the mask as sent, so a closed-class bit never moves an open class,
# and an open class is judged by its own bit only. Calls the real Guild of the built Game server and reads both ini files.
# The mask is the server's; whether a box shows is the client's. Not covered: hiding the Monk, Pirate and Fighter boxes.
# Both ini files are pinned to the original client (Gate2-PinAssertions), so that needs a signed client update.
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
Check 'D29-GUILDUI with the Monk, Pirate and eighth (client Fighter) bits ticked every open class can still join' (@($open.Keys | ? { -not (Join $g $open[$_][0]) }).Count -eq 0)
foreach ($k in $open.Keys) {
    $bit = $open[$k][1]
    Check "D29-GUILDUI $k is refused by its own box ($bit) and by no other open box" (-not (Join (NewGuild $bit) $open[$k][0]) -and (Join (NewGuild (0x1F -bxor $bit)) $open[$k][0]))
}
Check 'D29-GUILDUI a Monk (GM only, class closed) is still judged by the Monk box' (-not (Join (NewGuild 0x20) 65) -and (Join (NewGuild 0x1F) 65))
$clients = @((Join-Path $PSScriptRoot "..\$relayOutput\Client"), (Join-Path $PSScriptRoot '..\..\..\..\build-next\Client'), 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client') | ? { Test-Path -LiteralPath (Join-Path $_ 'ini\GUI.ini') }
$gbk = [Text.Encoding]::GetEncoding(936)
$want = @{ 2576 = @('勇士', 60, 87); 2577 = @('战士', 60, 107); 2578 = @('道士', 60, 127); 2579 = @('弓手', 118, 87); 2580 = @('忍者', 118, 107)
    2581 = @('勇士勾选', 103, 87); 2582 = @('战士勾选', 103, 107); 2583 = @('道士勾选', 103, 127); 2584 = @('弓手勾选', 155, 87); 2585 = @('忍者勾选', 155, 107)
    2586 = @('武僧', 118, 127); 2587 = @('武僧勾选', 155, 127); 2588 = @('海盗', 62, 145); 2589 = @('海盗勾选', 90, 145); 2590 = @('格斗家', 118, 145); 2591 = @('格斗家', 155, 145) }
Check "D29-GUILDUI a staged client with both ini files is there ($(@($clients).Count))" (@($clients).Count -ge 1)
foreach ($name in 'GUI.ini', 'GUI800X600.ini') {
    $lines = $gbk.GetString([IO.File]::ReadAllBytes((Join-Path $clients[0] "ini\$name"))) -split "`r?`n"
    $found = @{}; $note = ''
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '^//\s*(.*)$') { $note = $Matches[1]; continue }
        if ($lines[$i] -match '^\[393-(\d+)\]$') {
            $id = [int]$Matches[1]; $x = $null; $y = $null; $comment = $note
            for ($j = $i + 1; $j -lt $lines.Count -and $lines[$j] -notmatch '^\['; $j++) {
                if ($lines[$j] -match '^comment=(.*)$') { $comment = $Matches[1] } elseif ($lines[$j] -match '^x=(\d+)') { $x = [int]$Matches[1] } elseif ($lines[$j] -match '^y=(\d+)') { $y = [int]$Matches[1] }
            }
            if ($comment -like '收人条件设置-*') { $found[$id] = @($comment.Substring(7), $x, $y) }
        }
        if ($lines[$i] -notmatch '^\s*$') { if ($lines[$i] -notmatch '^//') { $note = '' } }
    }
    $boxes = @($found.Keys | ? { $_ -ge 2576 } | Sort-Object)
    Check "D29-GUILDUI $name has exactly the 16 class controls 2576-2591 of eight classes ($($boxes -join ','))" (($boxes -join ',') -eq (($want.Keys | Sort-Object) -join ','))
    $bad = @($want.Keys | Sort-Object | ? { -not $found.ContainsKey($_) -or $found[$_][0] -ne $want[$_][0] -or $found[$_][1] -ne $want[$_][1] -or $found[$_][2] -ne $want[$_][2] })
    Check "D29-GUILDUI $name names and places each class control as the original client ($($bad -join ','))" ($bad.Count -eq 0)
}
$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
Check 'D29-GUILDUI the 5987 mask is kept whole to its eight class bits' ($src.Contains('user.UsesNative5987Game ? received.RequiredProfession & 0xFF : received.RequiredProfession'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
