# FLOWER2: the flower rank that the others see at the name of a player. Runs Player.FlowerRankKeysFrom of the built game
# server (build-next, or build) with flower lists, against the keys of ini/Dynarank.ini of the 5987 client, and checks
# that 10014 carries the key at +137 and that a gift sends the changed players again. Starts no server, no database.
# Run with 32-bit PowerShell (SysWOW64).
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot; $out = if (Test-Path "$repo\build-next\ClassicEvolution.Native\Albetros.Game.exe") { 'build-next' } else { 'build' }
$all = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'; $script:passed = 0; $script:total = 0
function Check([string]$name, $good) { $script:total++; if ($good) { $script:passed++; "PASS FLOWER2 $name" } else { "FAIL FLOWER2 $name" } }
$game = [Reflection.Assembly]::LoadFrom("$repo\$out\ClassicEvolution.Native\Albetros.Game.exe")
$from = $game.GetType('Albetros.Game.Player', $true).GetMethod('FlowerRankKeysFrom', $all)
Check 'Player.FlowerRankKeysFrom is there' ($null -ne $from)
function Keys([object[]]$lists) {
    $arr = [uint32[][]]::new(4)
    for ($k = 0; $k -lt 4; $k++) { if ($null -ne $lists[$k]) { $arr[$k] = [uint32[]]$lists[$k] } }
    $call = [object[]]::new(1); $call[0] = $arr; $from.Invoke($null, $call)
}
$red = [uint32[]](1..35 | ForEach-Object { 1000 + $_ })
$k = Keys @($red, $null, $null, $null)
Check 'red place 1, 2 and 30 get their Dynarank keys' ($k[[uint32]1001] -eq 30010002 -and $k[[uint32]1002] -eq 30020002 -and $k[[uint32]1030] -eq 30300002)
Check 'places after 30 get nothing, Dynarank has no line for them' (-not $k.ContainsKey([uint32]1031) -and -not $k.ContainsKey([uint32]1035) -and $k.Count -eq 30)
$k = Keys @(@(5), @(6), @(7), @(8, 5))
Check 'the four kinds give 0, 100, 200 and 300 in the key' ($k[[uint32]6] -eq 30010102 -and $k[[uint32]7] -eq 30010202 -and $k[[uint32]8] -eq 30010302)
Check 'the last kind the player ranks in wins, as Canyon MsgRank: red 1 and tulip 2 show tulip 2' ($k[[uint32]5] -eq 30020302)
Check 'no lists give no keys' ((Keys @($null, $null, $null, $null)).Count -eq 0)
$dyn = Get-ChildItem 'D:\CQ GPT' -Recurse -Filter Dynarank.ini -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '\\(Canyon|\.worker-state|build)' } | Select-Object -First 1
if ($dyn) {
    $text = [IO.File]::ReadAllText($dyn.FullName)
    $miss = @(foreach ($kind in 0..3) { foreach ($place in 1, 2, 10, 30) { $key = 30000002 + 100 * $kind + 10000 * $place; if ($text -notmatch "\b$key\b") { $key } } })
    Check "every key made for places 1, 2, 10 and 30 of all kinds is in $($dyn.Name) of the client" ($miss.Count -eq 0)
}
$player = [IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs")
$handler = [IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs")
Check '10014 to a viewer carries the key of the seen player at +137' ($player -match '(?s)packet = SpawnPlayerPacket\.EncodeNativePlayer\(packet\);\s*if \(packet == null\) \{[^}]*\}\s*//[^\n]*\n\s*if \(packet\.Length >= 141\) System\.BitConverter\.GetBytes\(NativeFlowerRankKey\(seen\)\)\.CopyTo\(packet, 137\);')
Check 'the live key is read from the server lists through FlowerRankKeysFrom' ($player -match '(?s)NativeFlowerRankKeys\(\)\s*\{.*?Database\.FlowerRanking\(kind\).*?return FlowerRankKeysFrom\(lists\);')
Check 'a gift sends again every online player whose key changed' ($handler -match '(?s)var flowerBefore = Player\.NativeFlowerRankKeys\(\);.*?Database\.RefreshFlowerRank\(\(int\)kind\);.*?var flowerAfter = Player\.NativeFlowerRankKeys\(\);.*?if \(was != now && Kernel\.Clients\.TryGetValue\(moved, out shown\)\) shown\.RefreshFlowerRankAppearance\(\);')
"FLOWER2=$script:passed/$script:total" + $(if ($script:passed -eq $script:total) { ' PASS' } else { ' FAIL' })
if ($script:passed -ne $script:total) { exit 1 }
