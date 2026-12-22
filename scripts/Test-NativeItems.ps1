# Checks the 1009 item requests of the 5987 client against the built Game server. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-NativeItems.ps1
$ErrorActionPreference = 'Stop'
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot '..\build\ClassicEvolution.Native\Albetros.Game.exe' | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if (-not $ok) { $script:failed++; "FAIL $name" } }

# The frame exactly as constructor 0x75A011 in Conquer.exe writes it.
function Frame([uint32]$id, [uint32]$data1, [uint16]$action, [uint32]$data2 = 0) {
    [byte[]]$f = New-Object byte[] 100
    [BitConverter]::GetBytes([uint16]92).CopyTo($f, 0); [BitConverter]::GetBytes([uint16]1009).CopyTo($f, 2)
    [BitConverter]::GetBytes([uint32]123456).CopyTo($f, 4); [BitConverter]::GetBytes($id).CopyTo($f, 8)
    [BitConverter]::GetBytes($data1).CopyTo($f, 12); [BitConverter]::GetBytes($action).CopyTo($f, 16)
    [BitConverter]::GetBytes([uint32]987654321).CopyTo($f, 20); [BitConverter]::GetBytes($data2).CopyTo($f, 24)
    , $f
}
$packet = $game.GetType('Albetros.Game.Packet.ItemPacket', $true)
$decode = $packet.GetMethod('TryDecodeNativeRequest', $all)
function Decode([byte[]]$frame) { $a = [object[]]@($frame, $null); if ($decode.Invoke($null, $a)) { $a[1] } }
$r = Decode (Frame 7001 4 4)
Check 'use reads item, slot and action' ($r -and $r.Id -eq 7001 -and $r.Data1 -eq 4 -and [int]$r.Action -eq 4 -and $r.Data2 -eq 0)
$r = Decode (Frame 7001 25 6)
Check 'unequip reads the alternate slot' ($r -and $r.Data1 -eq 25 -and [int]$r.Action -eq 6)
$r = Decode (Frame 6000 1000030 1 5)
Check 'buy reads the value at 24, not the client check value at 20' ($r -and $r.Data2 -eq 5)
$bad = Frame 7001 4 4; $bad[18] = 1
Check 'extra bits after the action are refused' (-not (Decode $bad))
$bad = Frame 7001 4 4; $bad[2] = 0
Check 'another packet type is refused' (-not (Decode $bad))
Check 'a short frame is refused' (-not (Decode (Frame 7001 4 4)[0..98]))

# An effect that fails: the player keeps the item only if he got nothing.
$playerType = $game.GetType('Albetros.Game.Player', $true)
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType } }
function Set-Field($object, [string]$name, $value) { (Find-Field $object.GetType() $name).SetValue($object, $value) }
$player = New-Raw $playerType
foreach ($name in 'nativeCryptographer', 'persistenceGate') {
    $f = Find-Field $playerType $name
    $f.SetValue($player, $(if ($f.FieldType -eq [object]) { New-Object object } else { New-Raw $f.FieldType }))
}
$item = New-Raw $game.GetType('Albetros.Game.Structures+ItemInfo', $true)
foreach ($pair in @('UniqueID', [uint32]7001), @('StaticID', [uint32]721940), @('Amount', [uint16]1)) {
    $m = $item.GetType().GetMember($pair[0], $all)[0]
    if ($m -is [Reflection.PropertyInfo]) { $m.SetValue($item, $pair[1], $null) } else { $m.SetValue($item, $pair[1]) }
}
$field = Find-Field $playerType 'Inventory'
$bagType = $field.FieldType.Assembly.GetType('Albetros.Core.Util.ThreadSafeDictionary`2', $true).MakeGenericType($field.FieldType.GetGenericArguments())
$bag = [Activator]::CreateInstance($bagType, [object[]]@(40))
$field.SetValue($player, $bag)
[void]$bagType.GetMethod('Add', [type[]]@([uint32], $item.GetType())).Invoke($bag, [object[]]@([uint32]7001, $item))
$use = $game.GetType('Albetros.Game.Handler', $true).GetMethod('UseItem', $all)
foreach ($name in '_skills', 'Profs') {
    $f = Find-Field $playerType $name
    $f.SetValue($player, [Activator]::CreateInstance($f.FieldType))
}
$stopped = Find-Field $playerType 'disconnectStarted'
$handler = $game.GetType('Albetros.Game.Handler', $true)
[void]$use.Invoke($null, [object[]]@((Decode (Frame 7001 0 4)), $player))
Check 'an effect that gave nothing keeps the item and the session' ($bag.ContainsKey([uint32]7001) -and $stopped.GetValue($player) -eq 0)
$state = $handler.GetMethod('GrantState', $all); $before = $state.Invoke($null, [object[]]@($player))
$item.GetType().GetMember('Amount', $all)[0] | ForEach-Object { if ($_ -is [Reflection.PropertyInfo]) { $_.SetValue($item, [uint16]2, $null) } else { $_.SetValue($item, [uint16]2) } }
Check 'one more item counts as given' ($state.Invoke($null, [object[]]@($player)) -ne $before)
$thrown = ''
try { [void]$playerType.GetMethod('RemoveItem', $all, $null, [type[]]@($item.GetType(), [uint16]), $null).Invoke($player, [object[]]@($item, [uint16]1)) } catch { $thrown = $_.Exception.GetBaseException().GetType().Name }
Check 'a removal that is not saved is reported, never ignored' ($thrown -eq 'InvalidOperationException')

# Shop prices: the client sends only the item type and the amount.
$cost = $handler.GetMethod('TryShopCost', $all); $sale = $handler.GetMethod('TryShopSale', $all)
function Price($method, [object[]]$values) { $a = $values + $null; if ($method.Invoke($null, $a)) { [string]$a[-1] } else { 'refused' } }
Check 'five items cost five times the price' ((Price $cost @([uint32]100, [uint32]5, 0)) -eq '500')
Check 'an amount of zero is refused' ((Price $cost @([uint32]100, [uint32]0, 0)) -eq 'refused')
Check 'more items than free places are refused' ((Price $cost @([uint32]1, [uint32]6, 35)) -eq 'refused')
Check 'a price that overflows is refused' ((Price $cost @([uint32]4294967295, [uint32]2, 0)) -eq 'refused')
Check 'a half worn item sells for half of a third' ((Price $sale @([uint32]0, [uint32]1000, [uint32]300, [uint16]50, [uint16]100)) -eq '50')
Check 'a sale above the money limit is refused' ((Price $sale @([uint32]999, [uint32]1000, [uint32]300, [uint16]100, [uint16]100)) -eq 'refused')

# Warehouse: silver only moves between bag and warehouse, items only through the decoded request.
$move = $playerType.GetMethod('TryMoveMoney', $all)
function Silver([uint32]$money, [uint32]$stored, [uint32]$amount, [bool]$deposit) {
    $a = [object[]]@($money, $stored, $amount, $deposit, $null, $null)
    if ($move.Invoke($null, $a)) { "$($a[4])/$($a[5])" } else { 'refused' }
}
Check 'saving silver moves it' ((Silver 1000 50 400 $true) -eq '600/450')
Check 'withdrawing silver moves it back' ((Silver 600 450 450 $false) -eq '1050/0')
Check 'more silver than there is cannot be moved' ((Silver 1000 50 1001 $true) -eq 'refused' -and (Silver 1000 50 51 $false) -eq 'refused')
Check 'zero silver and an overflow are refused' ((Silver 1000 50 0 $true) -eq 'refused' -and (Silver 10 2147483647 10 $true) -eq 'refused' -and (Silver 4000000000 100 100 $false) -eq 'refused')
$store = $game.GetType('Albetros.Game.Packet.Items.Warehouse', $true).GetMethod('TryDecodeNativeMove', $all)
[byte[]]$f = New-Object byte[] 88; $f[0] = 80; [BitConverter]::GetBytes([uint16]1102).CopyTo($f, 2); [BitConverter]::GetBytes([uint32]8).CopyTo($f, 4)
$f[8] = 1; $f[9] = 10; [BitConverter]::GetBytes([uint32]7001).CopyTo($f, 16)
$a = [object[]]@($f, $null, $null, $null)
Check 'put in reads npc and item' ($store.Invoke($null, $a) -and $a[1] -eq 8 -and $a[2] -eq 7001 -and $a[3])
$f[8] = 2; Check 'take out is told apart from put in' ($store.Invoke($null, $a) -and -not $a[3])
$f[8] = 3; Check 'an unknown warehouse action is refused' (-not $store.Invoke($null, $a))

# Ground items: what the client reads at 0x7B54D9 and sends at 0x7B52BA.
$groundType = $game.GetType('Albetros.Game.Packet.GroundItem', $true)
[byte[]]$legacy = New-Object byte[] 32; $legacy[0] = 24; [BitConverter]::GetBytes([uint16]1101).CopyTo($legacy, 2)
[BitConverter]::GetBytes([uint32]900001).CopyTo($legacy, 4); [BitConverter]::GetBytes([uint32]1088000).CopyTo($legacy, 8)
[BitConverter]::GetBytes([uint16]439).CopyTo($legacy, 12); [BitConverter]::GetBytes([uint16]384).CopyTo($legacy, 14); $legacy[16] = 3; $legacy[18] = 1
$encode = $groundType.GetMethod('EncodeNative', $all)
$g = $encode.Invoke($null, [object[]]@($legacy, [uint32]55))
Check 'a dropped item appears with its own type and place' ($g.Length -eq 40 -and $g[0] -eq 32 -and [BitConverter]::ToUInt32($g, 4) -eq 55 -and
    [BitConverter]::ToUInt32($g, 8) -eq 900001 -and [BitConverter]::ToUInt32($g, 12) -eq 1088000 -and
    [BitConverter]::ToUInt16($g, 16) -eq 439 -and [BitConverter]::ToUInt16($g, 18) -eq 384 -and $g[20] -eq 3 -and $g[22] -eq 1)
$legacy[18] = 9; Check 'an unknown ground action is not sent' ($null -eq $encode.Invoke($null, [object[]]@($legacy, [uint32]55)))
$pick = $groundType.GetMethod('TryDecodeNativePickup', $all)
[byte[]]$f = New-Object byte[] 40; $f[0] = 32; [BitConverter]::GetBytes([uint16]1101).CopyTo($f, 2); [BitConverter]::GetBytes([uint32]900001).CopyTo($f, 8); $f[22] = 3
$a = [object[]]@($f, $null)
Check 'picking up reads the ground uid' ($pick.Invoke($null, $a) -and $a[1] -eq 900001)
$f[22] = 1; Check 'the client cannot make an item appear' (-not $pick.Invoke($null, $a))

# Gems (1027, builder 0x7C25F0) and composition (2036, builders 0x76DD7D and 0x76DE0B).
$gemDecode = ($game.GetTypes() | Where-Object { $_.Name -eq 'PacketHandler' })[0].GetMethod('TryDecodeNativeGem', $all)
function Gem([uint32]$owner, [uint32]$item, [uint32]$gem, [uint16]$slot, [uint16]$action) {
    [byte[]]$f = New-Object byte[] 32; $f[0] = 24; [BitConverter]::GetBytes([uint16]1027).CopyTo($f, 2); [BitConverter]::GetBytes($owner).CopyTo($f, 8)
    [BitConverter]::GetBytes($item).CopyTo($f, 12); [BitConverter]::GetBytes($gem).CopyTo($f, 16)
    [BitConverter]::GetBytes($slot).CopyTo($f, 20); [BitConverter]::GetBytes($action).CopyTo($f, 22)
    $a = [object[]]@($f, [uint32]1000001, $null, $null, $null, $null)
    if ($gemDecode.Invoke($null, $a)) { $a[2..5] -join '/' } else { 'refused' }
}
Check 'a gem goes into the second socket' ((Gem 1000001 7001 8001 2 0) -eq '7001/8001/2/False')
Check 'a gem is removed without a gem uid' ((Gem 1000001 7001 0 1 1) -eq '7001/0/1/True')
Check 'another player, socket 3 and an unknown action are refused' ((Gem 1000002 7001 8001 1 0) -eq 'refused' -and (Gem 1000001 7001 8001 3 0) -eq 'refused' -and (Gem 1000001 7001 8001 1 2) -eq 'refused')
Check 'a removal that names a gem is refused' ((Gem 1000001 7001 8001 1 1) -eq 'refused')
$compose = $handler.GetMethod('TryDecodeNativeComposition', $all)
function Compose([byte]$mode, [uint32[]]$items) {
    [byte[]]$f = New-Object byte[] (16 + 4 * $items.Length); $f[0] = 8 + 4 * $items.Length; [BitConverter]::GetBytes([uint16]2036).CopyTo($f, 2); $f[4] = $mode; $f[5] = $items.Length
    [Buffer]::BlockCopy($items, 0, $f, 8, 4 * $items.Length)
    $a = [object[]]@($f, $null, $null)
    if ($compose.Invoke($null, $a)) { "$($a[1]):" + ($a[2] -join ',') } else { 'refused' }
}
Check 'composition reads the main item and every item that is used up' ((Compose 0 @(7001, 7002)) -eq '0:7001,7002' -and (Compose 2 @(7001, 7002, 7003)) -eq '2:7001,7002,7003')
Check 'the same item twice is refused' ((Compose 0 @(7001, 7001)) -eq 'refused' -and (Compose 0 @(7001, 7002, 7002)) -eq 'refused')
Check 'a main item alone is refused' ((Compose 0 @(7001)) -eq 'refused')

# Another player (10014, receiver 0x7C562D). Every legacy byte gets its own value, so a wrong place is seen.
$spawnType = $game.GetType('Albetros.Game.Packet.SpawnPlayerPacket', $true)
$box = [Activator]::CreateInstance($spawnType)
function Put([string]$name, $value) { $f = $spawnType.GetField($name, $all); $f.SetValue($box, $(if ($f.FieldType.IsEnum) { [Enum]::ToObject($f.FieldType, $value) } else { [Convert]::ChangeType($value, $f.FieldType) })) }
$put = [ordered]@{ Lookface = 1381003; Id = 1000002; GuildId = 77; HelmetType = 111; GarmentType = 112; ArmorType = 113; WeaponLType = 114; WeaponRType = 115; MountType = 300000
    MountArmor = 116; Hair = 341; PositionX = 439; PositionY = 384; Direction = 5; Action = 250; Rebirth = 2; Level = 137; ArmorColor = 4; ShieldColor = 5; HelmetColor = 6
    MountPlus = 7; MountColor = 123456; HelmetArtifactType = 801; WeaponRArtifactType = 804 }
foreach ($k in $put.Keys) { Put $k $put[$k] }
$packer = [Activator]::CreateInstance($spawnType.GetField('Strings', $all).FieldType)
foreach ($s in 'Tester', '', '') { [void]$packer.GetType().GetMethod('AddString', [type[]]@([string])).Invoke($packer, [object[]]@($s)) }
$spawnType.GetField('Strings', $all).SetValue($box, $packer)
[byte[]]$old = $spawnType.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' -and $_.ReturnType -eq [byte[]] } | ForEach-Object { , $_.Invoke($null, [object[]]@($box)) }
[byte[]]$n = $spawnType.GetMethod('EncodeNativePlayer', $all).Invoke($null, [object[]]@(, $old))
function U4($at) { [BitConverter]::ToUInt32($n, $at) }; function U2($at) { [BitConverter]::ToUInt16($n, $at) }
Check 'another player keeps look, uid, guild, gear and place' ((U4 8) -eq 1381003 -and (U4 12) -eq 1000002 -and (U4 16) -eq 77 -and (U4 52) -eq 111 -and (U4 56) -eq 112 -and
    (U4 60) -eq 113 -and (U4 64) -eq 114 -and (U4 68) -eq 115 -and (U4 80) -eq 300000 -and (U4 84) -eq 116 -and (U2 102) -eq 439 -and (U2 104) -eq 384 -and (U2 106) -eq 341)
Check 'another player keeps direction, action, reborn, level and colours' ($n[108] -eq 5 -and $n[109] -eq 250 -and $n[116] -eq 2 -and (U2 117) -eq 137 -and (U2 145) -eq 4 -and
    (U2 147) -eq 5 -and (U2 149) -eq 6 -and $n[155] -eq 7 -and (U4 161) -eq 123456 -and (U4 204) -eq 801 -and (U4 216) -eq 804)
[byte[]]$bad = $old.Clone(); $bad[219] = 0
Check 'a player without a name is not sent' ($null -eq $spawnType.GetMethod('EncodeNativePlayer', $all).Invoke($null, [object[]]@(, $bad)))
Check 'the name is the first string and the length fits' ($n[257] -eq 3 -and $n[258] -eq 6 -and [Text.Encoding]::ASCII.GetString($n, 259, 6) -eq 'Tester' -and (U2 0) -eq $n.Length - 8)

# General actions (10010, builders 0x750910 and 0x750C27).
$dataType = $game.GetType('Albetros.Game.Packet.DataPacket', $true); $act = $dataType.GetMethod('TryDecodeNativeWorldAction', $all)
function World([uint32]$uid, [uint16]$action, [uint32]$data1, [uint16]$direction) {
    [byte[]]$f = New-Object byte[] 50; $f[0] = 42; [BitConverter]::GetBytes([uint16]10010).CopyTo($f, 2); [BitConverter]::GetBytes($uid).CopyTo($f, 8)
    [BitConverter]::GetBytes($data1).CopyTo($f, 12); [BitConverter]::GetBytes($action).CopyTo($f, 24); [BitConverter]::GetBytes($direction).CopyTo($f, 26)
    $a = [object[]]@($f, [uint32]1000001, $null)
    if ($act.Invoke($null, $a)) { "$([int]$a[1 + 1].Action)/$($a[2].Data1)/$($a[2].Direction)/$($a[2].Id)" } else { 'refused' }
}
Check 'turning, emotes, portals and viewing gear are read' ((World 1000001 79 0 6) -eq '79/0/6/1000001' -and (World 1000001 81 250 1) -eq '81/250/1/1000001' -and
    (World 1000001 85 0 0) -eq '85/0/0/1000001' -and (World 1000001 117 1000002 0) -eq '117/1000002/0/1000001')
Check 'nobody acts for another player' ((World 1000002 79 0 6) -eq 'refused')
Check 'a direction above 7 and an unlisted action are refused' ((World 1000001 79 0 8) -eq 'refused' -and (World 1000001 95 0 0) -eq 'refused')

# Bound and locked items: the original upgrades, repairs, sockets and composes them, but uses up no bound stone.
$itemType = $item.GetType()
function Item([uint32]$uid, [uint32]$type, [byte]$plus, [bool]$bound, [bool]$locked, [bool]$suspicious) {
    $i = New-Raw $itemType
    foreach ($pair in @('UniqueID', $uid), @('StaticID', $type), @('Plus', $plus), @('Free', $bound), @('Locked', $locked), @('Suspicious', $suspicious), @('CurrentDura', [uint16]10), @('MaximumDura', [uint16]20)) {
        $m = $itemType.GetMember($pair[0], $all)[0]
        if ($m -is [Reflection.PropertyInfo]) { $m.SetValue($i, $pair[1], $null) } else { $m.SetValue($i, $pair[1]) }
    }
    $i
}
$changeType = $game.GetType('Albetros.Game.Database+ItemAttributeChange', $true)
function Repairable($i) {
    $c = $changeType.GetConstructors($all)[0].Invoke([object[]]@($i.PSObject.BaseObject, $i.Plus, $i.Composition, $i.SocketProgress, $null, $null, $null, [uint16]20, $null))
    $changeType.GetMethod('Valid', $all).Invoke($c, [object[]]@($i.PSObject.BaseObject))
}
Check 'a bound and a locked item can be repaired' ((Repairable (Item 1 410003 0 $true $false $false)) -and (Repairable (Item 1 410003 0 $false $true $false)))
Check 'a suspicious item cannot be repaired' (-not (Repairable (Item 1 410003 0 $false $false $true)))

if ($failed) { "NATIVE_ITEMS=$($count - $failed)/$count"; exit 1 }
"NATIVE_ITEMS=$count/$count PASS"
