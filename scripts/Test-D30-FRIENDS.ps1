# D30-FRIENDS (T21): builds the compiled regression scripts\Test-D30-FRIENDS.cs against the built Game server, as
# scripts\phase6 builds its layout tests, runs it, and adds source checks for the 1019 handler. What the checks cover is
# written at the top of Test-D30-FRIENDS.cs. Starts no server, client or database.
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D30-FRIENDS.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$bin = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path
$out = Join-Path ([IO.Path]::GetTempPath()) ('d30-friends-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
try {
    foreach ($dll in Get-ChildItem -LiteralPath $bin -File | ? { $_.Extension -eq '.dll' -or $_.Name -eq 'Albetros.Game.exe' }) { Copy-Item -LiteralPath $dll.FullName -Destination $out }
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $exe = Join-Path $out 'FriendsTest.exe'
    & $csc /nologo /platform:x86 /target:exe ('/out:' + $exe) ('/reference:' + (Join-Path $out 'Albetros.Game.exe')) ('/reference:' + (Join-Path $out 'Albetros.Core.dll')) (Join-Path $PSScriptRoot 'Test-D30-FRIENDS.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test-D30-FRIENDS.cs did not compile' }
    & $exe
    $code = $LASTEXITCODE
    $game = Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game'
    $src = [IO.File]::ReadAllText((Join-Path $game 'Packet\PacketHandler.cs'))
    $apply = $src.Substring($src.IndexOf('case FriendAction.Apply:')); $apply = $apply.Substring(0, $apply.IndexOf('case FriendAction.EnemyDelete:'))
    $break = $src.Substring($src.IndexOf('case FriendAction.Break:')); $break = $break.Substring(0, 120)
    $player = [IO.File]::ReadAllText((Join-Path $game 'Objects\Player.cs'))
    $checks = [ordered]@{
        'the 1019 request goes through Player.AskFriend' = $apply.Contains('Player.AskFriend(user, target, answer =>')
        'the 1019 request takes no name from the packet' = -not $apply.Contains('receive.Name')
        'a break goes through Player.BreakFriends, which saves both rows in one transaction' = $src.Contains('Player.BreakFriends(user, receive.FriendId, target, () =>')
        'a second load of a login replaces the list instead of adding to it' = ($player.Contains('_friends.Clear();') -and $player.Contains('!_friends.Any(f => f.FriendId == res.FriendId)'))
        'a login loads every saved friend up to 100, so a VIP that ends truncates nothing' = ($player.Contains('FriendRows(UID, FriendLimit(6))') -and $player.Contains('GetUserFriend(uid, limit)'))
        'no reader walks the list itself' = -not $player.Contains('foreach (var friend in _friends)')
    }
    foreach ($name in $checks.Keys) { if ($checks[$name]) { "PASS D30-FRIENDS $name" } else { "FAIL D30-FRIENDS $name"; $code = 1 } }
}
finally { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($code) { exit 1 }
