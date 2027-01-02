# FLOWER2: the flower rank that the others see at the name of a player. Runs Player.FlowerRankKeysFrom and
# FlowerRanksMoved of the built game server (build-next in the Relay stage, or build) with flower lists, against the
# keys of ini/Dynarank.ini of the 5987 client, and checks that 10014 carries the key at +137 and that a gift sends the
# changed players again. Starts no server, no database. Run with 32-bit PowerShell (SysWOW64).
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot; $out = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$all = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'; $script:passed = 0; $script:total = 0
function Check([string]$name, $good) { $script:total++; if ($good) { $script:passed++; "PASS FLOWER2 $name" } else { "FAIL FLOWER2 $name" } }
$game = [Reflection.Assembly]::LoadFrom("$repo\$out\ClassicEvolution.Native\Albetros.Game.exe")
$type = $game.GetType('Albetros.Game.Player', $true)
$from = $type.GetMethod('FlowerRankKeysFrom', $all); $movedOf = $type.GetMethod('FlowerRanksMoved', $all)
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
$old = Keys @(@(5, 6, 7), $null, $null, $null); $new = Keys @(@(6, 5, 7), @(9), $null, $null)
$less = Keys @(@(5, 6), $null, $null, $null)
$moved = @($movedOf.Invoke($null, [object[]]@($old.PSObject.BaseObject, $new.PSObject.BaseObject)) | Sort-Object) -join ','
$lost = @($movedOf.Invoke($null, [object[]]@($old.PSObject.BaseObject, $less.PSObject.BaseObject)) | Sort-Object) -join ','
Check 'who rises, falls, enters or leaves is sent again, who stays is not' ($moved -eq '5,6,9' -and $lost -eq '7')
$text = [IO.File]::ReadAllText('D:\CQ GPT\conqer clients\-NewGeneration-\ini\Dynarank.ini')
$miss = @(foreach ($kind in 0..3) { foreach ($place in 1, 2, 10, 30) { $key = 30000002 + 100 * $kind + 10000 * $place; if ($text -notmatch "\b$key\b") { $key } } })
Check 'every key made for places 1, 2, 10 and 30 of all kinds is in Dynarank.ini of the client' ($miss.Count -eq 0)
$player = [IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs")
$handler = [IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs")
Check '10014 to a viewer carries the key of the seen player at +137' ($player -match '(?s)packet = SpawnPlayerPacket\.EncodeNativePlayer\(packet\);\s*if \(packet == null\) \{[^}]*\}\s*//[^\n]*\n\s*if \(packet\.Length >= 141\) System\.BitConverter\.GetBytes\(NativeFlowerRankKey\(seen\)\)\.CopyTo\(packet, 137\);')
Check 'the live key is read from the server lists through FlowerRankKeysFrom' ($player -match '(?s)NativeFlowerRankKeys\(bool fresh\)\s*\{.*?Database\.FlowerRanking\(kind\).*?flowerKeys = FlowerRankKeysFrom\(flowerLists\);')
Check 'a gift compares with the keys shown before it' ($player -match '(?s)var before = flowerKeysShown \?\? [^;]*;\s*flowerKeysShown = NativeFlowerRankKeys\(true\);\s*return FlowerRanksMoved\(before, flowerKeysShown\);')
Check 'a gift sends again every online player whose key changed' ($handler -match '(?s)Database\.RefreshFlowerRank\(\(int\)kind\);\s*foreach \(uint moved in Player\.TakeMovedFlowerRanks\(\)\)[^\n]*\n\s*\{\s*Player ranked;\s*if \(Kernel\.Clients\.TryGetValue\(moved, out ranked\)\) ranked\.RefreshFlowerRankAppearance\(\);')
"FLOWER2=$script:passed/$script:total" + $(if ($script:passed -eq $script:total) { ' PASS' } else { ' FAIL' })
if ($script:passed -ne $script:total) { exit 1 }
