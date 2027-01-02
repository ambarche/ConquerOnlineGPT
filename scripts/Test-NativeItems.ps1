# Checks the 1009 item requests of the 5987 client against the built Game server. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-NativeItems.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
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
# AS1: the third field of the status bits, for one who comes onto the screen later.
Put 'Effect3' 131072
[byte[]]$oldAS1 = $spawnType.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' -and $_.ReturnType -eq [byte[]] } | ForEach-Object { , $_.Invoke($null, [object[]]@($box)) }
[byte[]]$newAS1 = $spawnType.GetMethod('EncodeNativePlayer', $all).Invoke($null, [object[]]@(, $oldAS1))
Check 'AS1 another player is sent with status 145 and nothing else moves' ($newAS1.Length -eq $n.Length -and [BitConverter]::ToUInt64($newAS1, 42) -eq 131072 -and [BitConverter]::ToUInt64($n, 42) -eq 0 -and
    ($newAS1[50..($n.Length - 9)] -join ',') -eq ($n[50..($n.Length - 9)] -join ',') -and ($newAS1[8..41] -join ',') -eq ($n[8..41] -join ','))
Put 'Effect3' 0
$plainAS1 = $n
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
    $c = $changeType.GetConstructors($all)[0].Invoke([object[]]@($i.PSObject.BaseObject, $i.Plus, $i.Composition, $i.SocketProgress, $null, $null, $null, [uint16]20, $null, $null, $null, $null))
    $changeType.GetMethod('Valid', $all).Invoke($c, [object[]]@($i.PSObject.BaseObject))
}
Check 'a bound and a locked item can be repaired' ((Repairable (Item 1 410003 0 $true $false $false)) -and (Repairable (Item 1 410003 0 $false $true $false)))
Check 'a suspicious item cannot be repaired' (-not (Repairable (Item 1 410003 0 $false $false $true)))

# 1022 fight. The scrambling is written here again from the machine code of the client (0x765E7E to 0x765EEC, 0x76A185),
# and the original reader of the server has to give the same values back.
$client = New-Object CodeDom.Compiler.CompilerParameters
$client.CompilerOptions = '/unsafe'; $client.GenerateInMemory = $true; [void]$client.ReferencedAssemblies.Add('System.Drawing.dll')
$folder = Split-Path $game.Location
foreach ($file in 'Albetros.Game.exe', 'Albetros.Core.dll') { [void]$client.ReferencedAssemblies.Add((Join-Path $folder $file)) }
Add-Type -CompilerParameters $client -TypeDefinition @'
using System;
using Albetros.Game.Packet;
public static unsafe class Client1022 {
    static ushort Ror(uint v, int n) { v &= 0xffff; return (ushort)(v << (16 - n) | v >> n); }
    static void Put(byte[] f, int at, uint value, int size) { Array.Copy(BitConverter.GetBytes(value), 0, f, at, size); }
    public static byte[] Frame(uint me, uint target, ushort x, ushort y, ushort action, uint effect, uint extra) {
        var f = new byte[52]; Put(f, 0, 44, 2); Put(f, 2, 1022, 2); Put(f, 4, 77, 4); Put(f, 8, 0x12345678, 4); Put(f, 12, me, 4);
        Put(f, 16, target, 4); Put(f, 20, x, 2); Put(f, 22, y, 2); Put(f, 24, action, 2); Put(f, 26, 0xCCCC, 2); Put(f, 28, effect, 4); Put(f, 32, extra, 4);
        return f;
    }
    public static byte[] Magic(uint me, uint target, ushort x, ushort y, ushort skill, ushort level) {
        uint s = (ushort)(Ror((uint)(skill - 0x14be), 3) ^ me ^ 0x915d);
        uint t = (target + 0x746f4ae6) ^ me ^ 0x5f2d2463; t = t << 13 | t >> 19;
        uint l = (ushort)((level + 256 * 0x78) ^ 0x3721);
        if (s >= 1000 && s <= 1002 || s == 1030 || s == 1125 || s == 1150 || s == 1160 || s == 1165) l ^= 0x6279;
        return Frame(me, t, (ushort)(Ror((uint)(x - 0xdd12), 1) ^ me ^ 0x2ed6), (ushort)(Ror((uint)(y - 0x76de), 5) ^ me ^ 0xb99b), 24, s | l << 16, 0);
    }
    public static string Read(byte[] legacy) {
        fixed (byte* p = legacy) { InteractPacket r = p; return r.SenderId + "/" + r.TargetId + "/" + r.PositionX + "," + r.PositionY + "/" + (int)r.Action + "/" + r.MagicType + "." + r.MagicLevel + "/" + r.Unknown2; }
    }
    public static byte[] Hit(uint from, uint to, uint damage) {
        return InteractPacket.Create((Albetros.Core.Enum.InteractAction)2, from, to, 300, 278, damage);
    }
    public static byte[] Text(string words, uint channel) { return new TalkPacket("SYSTEM", "ALLUSERS", words, string.Empty, 0xffffff, (Albetros.Core.Enum.ChatType)channel); }
    // The creation message as the client builds it (0x78BA49): 124 bytes, name at 24, body at 72, class at 74, account at 76.
    public static string Creation(string name, ushort body, ushort job) {
        var f = new byte[132]; Put(f, 0, 124, 2); Put(f, 2, 1001, 2); System.Text.Encoding.ASCII.GetBytes(name).CopyTo(f, 24);
        Put(f, 72, body, 2); Put(f, 74, job, 2); Put(f, 76, 10000042, 4); System.Text.Encoding.ASCII.GetBytes("0A1B2C3D4E5F").CopyTo(f, 80);
        fixed (byte* p = f) { CreatePlayerPacket c = p; return f[4] + "/" + c.FirstName + "/" + c.Model + "/" + c.Job + "/" + c.AccountId; }
    }
    public static byte[] Skill() { return SendSpell.Create(1045, 3, 70000); }
    public static byte[] Vigour() { return SteedVigor.Create(150); }
    public static byte[] Time() { return DateTimePacket.Create(new DateTime(2026, 12, 22, 18, 5, 9)); }
    public static byte[] Mate() { return StringPacket.Create(Albetros.Core.Enum.StringAction.QueryMate, "Ana", 1000002); }
    public static byte[] Friend(byte kind, string mate) { return FriendInfoPacket.Create((Albetros.Core.Enum.FriendInfoAction)kind, 1000002, 1381003, 130, 15, 30, 77, mate); }
    public static byte[] Rank() { return Nobility2Packet.CreateInfo(new NobilityInfoString { UserId = 1000001, Donation = 5000000000, Nobility = (Albetros.Core.Enum.NobilityType)9, Rank = 4 }); }
    public static byte[] Missing() { return new Nobility2Packet { Action = Albetros.Core.Enum.NobilityAction.QueryRemainingSilver, Data1 = 7000000000, Unknown20 = 60, Unknown24 = 5 }; }
    public static byte[] Page(int rows) {
        var p = Nobility2Packet.CreateList(1, 5);
        for (int i = 0; i < rows; i++) p.AddInfo(new NobilityInfoStruct { Id = (uint)(1000001 + i), Name = "Player" + i, Donation = 9000000000, Rank = i });
        return p;
    }
    public static byte[] Spell(int targets) { return RankedSpell(1000, 4, targets); }
    public static byte[] RankedSpell(ushort id, ushort rank, int targets) {
        var s = new UseSpell { AttackerID = 1000001, SpellID = id, SpellLevel = rank, TargetX = 300, TargetY = 278 };
        for (int i = 0; i < targets; i++) s.AddTarget((uint)(400001 + i), 55);
        return s;
    }
}
'@
$fight = $game.GetType('Albetros.Game.Packet.InteractPacket', $true)
function Read-Fight([byte[]]$frame, [uint32]$uid = 1000001) {
    $legacy = $fight.GetMethod('DecodeNative', $all).Invoke($null, [object[]]@($frame, $uid)); if ($legacy) { [Client1022]::Read($legacy) } else { 'refused' }
}
Check 'a sword hit is read' ((Read-Fight ([Client1022]::Frame(1000001, 400123, 300, 278, 2, 0, 0))) -eq '1000001/400123/300,278/2/0.0/0')
Check 'an arrow and the extra value of an interaction are read' ((Read-Fight ([Client1022]::Frame(1000001, 400123, 300, 278, 28, 0, 0))) -eq '1000001/400123/300,278/28/0.0/0' -and
    (Read-Fight ([Client1022]::Frame(1000001, 1000002, 300, 278, 46, 5, 9))) -eq '1000001/1000002/300,278/46/5.0/9')
$wrong = 0
foreach ($me in [uint32]1000001, [uint32]1234567, [uint32]4282592) { foreach ($skill in 1000, 1001, 1002, 1045, 1165, 1190, 5010, 6001, 8001, 10310, 11005) { foreach ($level in 0, 4, 9) {
    if ((Read-Fight ([Client1022]::Magic($me, 400123, 300, 278, $skill, $level)) $me) -ne "$me/400123/300,278/24/$skill.$level/0") { $wrong++ } } } }
Check "99 magic attacks are read ($wrong wrong)" ($wrong -eq 0)
$extraMask = 0; foreach ($skill in 1..65535) { $f = [Client1022]::Magic([uint32]1000001, 400123, 300, 278, $skill, 4); if ([BitConverter]::ToUInt16($f, 28) -eq 1165) { $extraMask = $skill; break } }
Check 'the additional mask on the level is removed' ((Read-Fight ([Client1022]::Magic([uint32]1000001, 400123, 300, 278, $extraMask, 4))) -eq "1000001/400123/300,278/24/$extraMask.4/0")
$short = [Client1022]::Frame(1000001, 400123, 300, 278, 2, 0, 0)
Check 'nobody hits in the name of another player, and a wrong length is refused' ((Read-Fight $short 1000002) -eq 'refused' -and (Read-Fight ([byte[]]$short[0..50])) -eq 'refused')
$out = $fight.GetMethod('EncodeNative', $all).Invoke($null, [object[]]@(([Client1022]::Hit(400123, 1000001, 57)), [uint32]99))
Check 'a hit is sent where the client reads it' ($out.Length -eq 52 -and $out[0] -eq 44 -and [BitConverter]::ToUInt32($out, 4) -eq 99 -and [BitConverter]::ToUInt32($out, 12) -eq 400123 -and
    [BitConverter]::ToUInt32($out, 16) -eq 1000001 -and [BitConverter]::ToUInt16($out, 20) -eq 300 -and [BitConverter]::ToUInt32($out, 24) -eq 2 -and [BitConverter]::ToUInt32($out, 28) -eq 57)
$spell = $game.GetType('Albetros.Game.Packet.UseSpell', $true).GetMethod('EncodeNative', $all)
$two = $spell.Invoke($null, [object[]](, [Client1022]::Spell(2)))
Check 'a spell carries its number of targets at 19' ($two.Length -eq 124 -and $two[16] -eq 0 -and $two[19] -eq 2 -and [BitConverter]::ToUInt32($two, 20) -eq 400001 -and [BitConverter]::ToUInt32($two, 52) -eq 400002)

# Other messages to the client that had the old layout.
function Encode([string]$type, [string]$method, [byte[]]$legacy, $tick) {
    $a = New-Object object[] $(if ($null -ne $tick) { 2 } else { 1 }); $a[0] = $legacy; if ($null -ne $tick) { $a[1] = [uint32]$tick }
    , [byte[]]$game.GetType("Albetros.Game.Packet.$type", $true).GetMethod($method, $all).Invoke($null, $a)
}
function U16($f, $at) { [BitConverter]::ToUInt16($f, $at) }
function U32($f, $at) { [BitConverter]::ToUInt32($f, $at) }
$f = Encode SendSpell EncodeNative ([Client1022]::Skill()) 99
Check 'a skill is sent with its number, level and experience' ($f.Length -eq 40 -and (U16 $f 0) -eq 32 -and (U32 $f 8) -eq 70000 -and (U32 $f 12) -eq 1045 -and (U16 $f 16) -eq 3 -and (U16 $f 18) -eq 0)
$f = Encode DateTimePacket EncodeNativeTime ([Client1022]::Vigour()); $time = Encode DateTimePacket EncodeNativeTime ([Client1022]::Time())
Check 'vigour does not change the clock' ($f[8] -eq 2 -and (U32 $f 12) -eq 150 -and $time[8] -eq 0 -and (U32 $time 12) -eq 126 -and (U32 $time 28) -eq 18)
$f = Encode StringPacket EncodeNative ([Client1022]::Mate()) 99
Check 'a name message carries the uid at 8, the action at 12 and the list at 13' ($f.Length -eq (U16 $f 0) + 8 -and (U32 $f 8) -eq 1000002 -and $f[12] -eq 16 -and $f[13] -eq 1 -and $f[14] -eq 3 -and [Text.Encoding]::ASCII.GetString($f, 15, 3) -eq 'Ana')
$f = Encode FriendInfoPacket EncodeNative ([Client1022]::Friend(1, 'Ana'))
Check 'friend information is complete' ($f.Length -eq 52 -and (U16 $f 0) -eq 44 -and (U32 $f 4) -eq 1000002 -and $f[12] -eq 130 -and (U16 $f 14) -eq 30 -and (U32 $f 16) -eq 77 -and [Text.Encoding]::ASCII.GetString($f, 26, 4) -eq "Ana`0" -and $f[42] -eq 1)
Check 'a friend without a spouse does not stop the server' ([Text.Encoding]::ASCII.GetString([Client1022]::Friend(0, ''), 27, 4) -eq 'None')
$f = Encode Nobility2Packet EncodeNative ([Client1022]::Rank())
Check 'the own nobility text starts at 120' ($f.Length -eq (U16 $f 0) + 8 -and (U16 $f 4) -eq 3 -and (U32 $f 8) -eq 1000001 -and $f[120] -eq 1 -and [Text.Encoding]::ASCII.GetString($f, 122, $f[121]) -eq '1000001 5000000000 9 4')
$f = Encode Nobility2Packet EncodeNative ([Client1022]::Page(0)); $one = Encode Nobility2Packet EncodeNative ([Client1022]::Missing())
Check 'an empty nobility page and a single missing-silver entry are sent' ($f.Length -eq 128 -and (U32 $f 12) -eq 0 -and $one.Length -eq 112 -and (U16 $one 0) -eq 104 -and [BitConverter]::ToInt64($one, 8) -eq 7000000000 -and (U32 $one 20) -eq 60 -and (U32 $one 24) -eq 0)
$f = Encode Nobility2Packet EncodeNative ([Client1022]::Page(10))
Check 'ten nobility rows of 48 bytes start at 120' ($f.Length -eq 608 -and (U16 $f 8) -eq 1 -and (U16 $f 10) -eq 5 -and (U32 $f 12) -eq 10 -and (U32 $f 120) -eq 1000001 -and (U32 $f (120 + 9 * 48)) -eq 1000010 -and [BitConverter]::ToInt64($f, 152) -eq 9000000000)

# A new account: the server asks for a character, the client sends one.
foreach ($case in @(@('NEW_ROLE', 2101), @('ANSWER_OK', 2101), @('ANSWER_OK', 2100), @('Name is in use!', 2100), @('Welcome', 2011))) {
    $a = New-Object object[] 3; $a[0] = [Client1022]::Text($case[0], $case[1]); $a[1] = [uint32]99; $a[2] = [uint32]1805
    $f = [byte[]]$game.GetType('Albetros.Game.Packet.TalkPacket', $true).GetMethod('EncodeNativeText', $all).Invoke($null, $a)
    $size = $case[0].Length
    Check "text $($case[1]) $($case[0]) is where the client reads it" ($f.Length -eq (U16 $f 0) + 8 -and (U32 $f 4) -eq 99 -and (U16 $f 12) -eq $case[1] -and $f[28] -eq 7 -and
        $f[29] -eq 6 -and $f[36] -eq 8 -and $f[45] -eq 0 -and $f[46] -eq $size -and [Text.Encoding]::ASCII.GetString($f, 47, $size) -eq $case[0])
}
Check 'the character that the client asks for is read' ([Client1022]::Creation('Nikola', 1003, 10) -eq '0/Nikola/1003/10/10000042')

# The class goes by the place in the list of the client; the names come from its own file.
$place = $game.GetType('Albetros.Game.Packet.CreatePlayerPacket', $true).GetMethod('NativeClass', $all); $wrong = @()
$classes = @{ 'Taoist' = 100; 'Trojan' = 10; 'Archer' = 40; 'Warrior' = 20; 'Ninja' = 50; 'Monk' = 60; 'Saint' = 60; 'Pirate' = 0; 'Dragon-Warrior' = 0 }
$listed = @([IO.File]::ReadAllLines('D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client\ini\selectCharacter.ini') | Where-Object { $_ -match '^vocation\d+=' })
foreach ($line in $listed) { $number, $name = $line.Trim() -split '='; $name = $name -replace '^(Male|Female) ', ''
    if ($place.Invoke($null, [object[]]@([uint16]$number.Substring(8))) -ne $classes[$name]) { $wrong += $line } }
Check "the 16 classes of the client ($wrong)" ($listed.Count -eq 16 -and -not $wrong -and $place.Invoke($null, [object[]]@([uint16]65535)) -eq 0)

# After the creation the client logs in again on the same connection: only that one request, only then.
$handler = $game.GetType('Albetros.Game.PacketHandler', $true)
function Login-Frame([uint16]$length, [uint16]$type) { [byte[]]$f = New-Object byte[] ($length + 8); [BitConverter]::GetBytes($length).CopyTo($f, 0); [BitConverter]::GetBytes($type).CopyTo($f, 2); , $f }
function Login-Again([int]$state, [byte[]]$f, [bool]$exchanging = $false) { [bool]$handler.GetMethod('IsLoginAfterCreation', $all).Invoke($null, [object[]]@($state, $exchanging, $f)) }
Check 'the login after the creation is taken' (Login-Again 3 (Login-Frame 28 1052))
Check 'no second login at another moment or with another message' (-not (@(0, 1, 2, 4) | Where-Object { Login-Again $_ (Login-Frame 28 1052) }) -and -not (Login-Again 3 (Login-Frame 28 1052) $true) -and
    -not (Login-Again 3 (Login-Frame 32 1052)) -and -not (Login-Again 3 (Login-Frame 28 10005)) -and -not (Login-Again 3 (Login-Frame 124 1001)) -and
    -not [bool]$handler.GetMethod('CanDispatchGameFrame', $all).Invoke($null, [object[]]@([uint32]10000042, $false, (Login-Frame 28 1052))))

# The gateman of the starter map in a realm with and without the claim columns, against a database that only answers.
Add-Type -ReferencedAssemblies 'System.Data', 'System.Xml' -TypeDefinition @"
using System; using System.Collections; using System.Collections.Generic; using System.Data;
public class FakeDb : IDbConnection, IDbTransaction {
    public int MarriageRows;
    public int HandWrites, FailHand;
    // PU1: rebirth entries by their number, and the skill rows that are already there.
    public string[] Entries; public int Reborns = 2; public int KnownSkill; public List<ushort> DeletedPure = new List<ushort>();
    public object Pure(string q) {
        if (q.Contains("IN ('characters','bugs','skills','items') AND ENGINE='InnoDB'")) return 4L;
        if (q.StartsWith("SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid AND Position=@to AND Dura=@dura")) return 1L;
        if (q.Contains("IN ('characters','bugs','skills') AND ENGINE='InnoDB'")) return 3L;
        if (q.StartsWith("SELECT Reborns")) return Reborns;
        if (q.StartsWith("SELECT bug FROM bugs")) return Entries[q.Contains("rebirth: 1;") ? 1 : 2];
        if (q == "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill") return (long)KnownSkill + Log.FindAll(l => l.StartsWith("INSERT INTO Skills")).Count;
        return Scalar(q);
    }
    public List<string> Log = new List<string>(); public int Columns; public int Map = 1010; public int Packs; public int ItemRow; public int Used; public int Taken; public bool Done; public bool RolledBack; public bool RejectTimer; public string RejectRead; public int StackAmount; public bool RejectVirtue;
    public object Scalar(string q) {
        if (RejectRead != null && q.Contains(RejectRead)) return 0L; if (RejectTimer && q.Contains("AND ExpTimeExpires=@until")) return 0L;
        if (q.Contains("IN ('characters','skills')") || q.Contains("IN ('characters','proficiency')")) return 2L;
        if (q.EndsWith("WHERE Owner=@owner AND ID=@id") && Log.Contains(q.Replace("SELECT COUNT(*)", "DELETE") + " AND Level=@oldRank AND Exp=@oldExp")) return 0L;
        if (q.Contains("IN ('skills','bugs','proficiency') AND ENGINE='InnoDB'")) return 3L;
        if (q.Contains("information_schema.COLUMNS")) return (long)Columns;
        if (q.Contains("IN ('characters','bugs')") || q.Contains("IN ('skills','bugs')")) return 2L; if (q == "SELECT COUNT(*) FROM skills WHERE Owner=@owner AND ID=@skill") return 0L; if (q.Contains("FROM bugs")) return (long)Used; if (q.EndsWith("WHERE Name=@newName")) return (long)Taken;
        if (q.Contains("IN ('items','characters')")) return 2L;
        if (q.Contains("information_schema")) return 1L;
        if (q == "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid") return Log.Exists(l => l.StartsWith("DELETE FROM Items")) ? 0L : 1L;
        if (q.StartsWith("SELECT NovicePackClaimed")) { bool written = Log.Exists(l => l.StartsWith("UPDATE Accounts")); return written ? 1 : 0; }
        if (q.StartsWith("SELECT UID FROM Characters")) return 10000043;
        if (q.Contains("AND Map=1010")) return Map == 1010 ? 1L : 0L;
        if (q.Contains("ID BETWEEN 727026") || q.EndsWith("ID=727026")) return (long)Packs;
        return 1L;
    }
    public string ConnectionString { get; set; } public int ConnectionTimeout { get { return 0; } } public string Database { get { return ""; } } public ConnectionState State { get { return ConnectionState.Open; } }
    public IDbTransaction BeginTransaction() { return this; } public IDbTransaction BeginTransaction(IsolationLevel l) { return this; }
    public void ChangeDatabase(string d) {} public void Close() {} public void Open() {} public void Dispose() {} public IDbCommand CreateCommand() { return new FakeCommand(this); }
    public IDbConnection Connection { get { return this; } } public IsolationLevel IsolationLevel { get { return IsolationLevel.Serializable; } } public void Commit() { Done = true; } public void Rollback() { RolledBack = true; }
}
public class FakeParameters : ArrayList, IDataParameterCollection { public bool Contains(string n) { return false; } public int IndexOf(string n) { return -1; } public void RemoveAt(string n) {} public object this[string n] { get { return null; } set {} } }
public class FakeParameter : IDbDataParameter { public byte Precision { get; set; } public byte Scale { get; set; } public int Size { get; set; } public DbType DbType { get; set; } public ParameterDirection Direction { get; set; }
    public bool IsNullable { get { return true; } } public string ParameterName { get; set; } public string SourceColumn { get; set; } public DataRowVersion SourceVersion { get; set; } public object Value { get; set; } }
public class FakeCommand : IDbCommand {
    FakeDb db; FakeParameters list = new FakeParameters(); public FakeCommand(FakeDb d) { db = d; }
    public string CommandText { get; set; } public int CommandTimeout { get; set; } public CommandType CommandType { get; set; } public IDbConnection Connection { get; set; } public IDbTransaction Transaction { get; set; } public UpdateRowSource UpdatedRowSource { get; set; }
    public IDataParameterCollection Parameters { get { return list; } } public void Cancel() {} public IDbDataParameter CreateParameter() { return new FakeParameter(); } public void Prepare() {} public void Dispose() {}
    public int ExecuteNonQuery() { db.Log.Add(CommandText); if (db.Entries != null && CommandText.StartsWith("INSERT INTO bugs")) foreach (FakeParameter p in list) if (p.ParameterName == "@entry") { string line = (string)p.Value; db.Entries[line.StartsWith("rebirth: 1;") ? 1 : 2] = line; }
        if (db.Entries != null && CommandText == "DELETE FROM skills WHERE Owner=@owner AND ID=@skill") foreach (FakeParameter p in list) if (p.ParameterName == "@skill") db.DeletedPure.Add(Convert.ToUInt16(p.Value));
        if (CommandText.StartsWith("UPDATE Items SET Position=@to") && ++db.HandWrites == db.FailHand) return 0;
        if (CommandText.StartsWith("UPDATE Characters SET Spouse=CASE")) return db.MarriageRows; return db.RejectVirtue && CommandText.StartsWith("UPDATE Characters SET VirtuePoints") ? 0 : 1; } public object ExecuteScalar() { db.Log.Add(CommandText); return db.Entries != null ? db.Pure(CommandText) : db.Scalar(CommandText); }
    public IDataReader ExecuteReader(CommandBehavior b) { return ExecuteReader(); }
    public IDataReader ExecuteReader() { db.Log.Add(CommandText); var t = new DataTable(); t.Columns.Add("UID", typeof(int)); t.Columns.Add("Amount", typeof(int)); if (CommandText.StartsWith("SELECT Money,CP")) t.Rows.Add(500, 1000); if (CommandText.Contains("FROM Accounts")) t.Rows.Add(10000043, 0); if (CommandText.StartsWith("SELECT UID,Amount FROM Items") && db.ItemRow != 0) t.Rows.Add(db.ItemRow, db.StackAmount); if (CommandText.StartsWith("SELECT UID,Position FROM Items")) { t.Rows.Add(2, db.HandWrites == 0 ? 5 : 0); t.Rows.Add(3, 25); }
        return t.CreateDataReader(); }
}
"@
$dbType = $game.GetType('Albetros.Game.Database', $true); $service = $game.GetType('Albetros.Game.Database+PaidNpcService', $true); $writeType = $game.GetType('Albetros.Game.Database+InventoryWrite', $true)
function Leave-Starter([int]$columns, [int]$map = 1010, [int]$packs = 0) {
    $db = New-Object FakeDb; $db.Columns = $columns; $db.Map = $map; $db.Packs = $packs
    $to = $service.GetMethod('NovicePackFor', $all).Invoke($null, [object[]]@([uint32]10010, [uint32]1)); $to = $service.GetMethod('WithPreviousMap', $all).Invoke($to, [object[]]@([uint32]1002))
    $pack = Item 5000001 727026 0 $true $false $false
    $write = $writeType.GetConstructors($all)[0].Invoke([object[]]@($pack.PSObject.BaseObject, [uint16]0, [uint16]0, $true, $null, [uint16]0, $false))
    $writes = [Array]::CreateInstance($writeType, 1); $writes.SetValue($write, 0)
    $rows = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'; $owns = [Func[bool]] { $true }
    $a = New-Object object[] 9; $a[0] = $db.PSObject.BaseObject; $a[1] = [uint32]10000043; $a[2] = $rows.PSObject.BaseObject; $a[3] = $writes; $a[4] = $owns; $a[7] = $to.PSObject.BaseObject
    $r = $dbType.GetMethod('ExecuteInventoryTransaction', $all).Invoke($null, $a)
    "$r/$($db.Done)/$(@($db.Log | Where-Object { $_ -match 'NovicePackClaimed[ =]|NovicePackClaimed$' }).Count -gt 0)"
}
Check 'without claim columns the gateman gives the pack and sends the character away' ((Leave-Starter 0) -eq 'Committed/True/False')
Check 'with claim columns they are used as before' ((Leave-Starter 2) -eq 'Committed/True/True')
Check 'no second pack, not from another map, and not with half of the columns' ((Leave-Starter 0 1002) -eq 'Rejected/False/False' -and (Leave-Starter 0 1010 1) -eq 'Rejected/False/False' -and (Leave-Starter 1) -eq 'Rejected/False/False')

# Twin City on the map of the client: every NPC, arrival, portal and monster stands where a player can go.
$city = $game.GetType('Albetros.Game.Handlers.NewTwinCity', $true); $kernel = $game.GetType('Albetros.Game.Kernel', $true)
$a = [object[]]@([uint32]1, [uint32]1002, [uint16]415, [uint16]351); [void]$city.GetMethod('PlaceNpc', $all).Invoke($null, $a)
Check 'the old map keeps its places' ($a[2] -eq 415 -and $a[3] -eq 351)
$newMaps = $kernel.GetMethod('LoadNativeMaps', $all).Invoke($null, [object[]]@([string](Join-Path (Split-Path $game.Location) 'Native5987Maps')))
foreach ($id in @($newMaps.Keys)) { $kernel.GetField('DmapHandler', $all).GetValue($null).Maps[$id] = $newMaps[$id]; [void]$kernel.GetField('NativeMaps', $all).GetValue($null).Add([uint32]$id) }; $city.GetField('Active', $all).SetValue($null, $true)
$freeOn = $city.GetMethod('Free', $all, $null, [type[]]@([uint32], [int], [int]), $null); function Free-On([uint32]$id, [int]$x, [int]$y) { [bool]$freeOn.Invoke($null, [object[]]@($id, $x, $y)) }
function Free([int]$x, [int]$y) { Free-On 1002 $x $y }
Check "the server has the walls of the client on $($newMaps.Count) maps" ($newMaps.Count -gt 40 -and $newMaps.ContainsKey(1000) -and $newMaps.ContainsKey(1011) -and $newMaps.ContainsKey(1015) -and $newMaps.ContainsKey(1020) -and $newMaps[1039].Width -eq 560 -and
    (Free-On 1015 825 614) -and (Free-On 1015 507 685) -and (Free-On 1015 345 263) -and (Free-On 1015 1010 710) -and -not (Free-On 1015 192 212))
function Beside([int]$x, [int]$y) { foreach ($i in -4..4) { foreach ($j in -4..4) { if (Free ($x + $i) ($y + $j)) { return $true } } }; $false }
$missed = @(); $places = @{}
foreach ($spot in @($city.GetField('Npcs', $all).GetValue($null)) + @($city.GetField('MoreNpcs', $all).GetValue($null))) {
    $a = [object[]]@([uint32]$spot[0], [uint32]1002, [uint16]$spot[1], [uint16]$spot[2]); [void]$city.GetMethod('PlaceNpc', $all).Invoke($null, $a)
    if ($a[2] -ne $spot[3] -or $a[3] -ne $spot[4] -or -not (Beside $spot[3] $spot[4]) -or $places["$($spot[3]),$($spot[4])"]) { $missed += $spot[0] }; $places["$($spot[3]),$($spot[4])"] = 1 }
Check "43 NPCs of Twin City can be reached ($missed)" ($places.Count -eq 43 -and -not $missed)
$missed = @(); foreach ($spot in $city.GetField('Arrivals', $all).GetValue($null)) { if (-not (Free $spot[2] $spot[3])) { $missed += "$($spot[0]),$($spot[1])" } }
Check "nobody arrives inside a wall ($missed)" (-not $missed)
$portal = $game.GetType('Albetros.Game.Handlers.Portal', $true); $missed = @()
foreach ($p in $city.GetField('Portals', $all).GetValue($null)) {
    $a = [object[]]@([uint32]1002, [uint16]($p[0] - 1), [uint16]($p[1] + 1), [uint16]0, [uint16]0); $found = $portal.GetMethod('FindNearby', $all).Invoke($null, $a)
    $way = [object[]]@([uint32]1002, $a[3], $a[4], [uint32]0, [uint16]0, [uint16]0)
    if (-not $found -or -not $portal.GetMethod('FindPortal', $all).Invoke($null, $way) -or $way[3] -ne $p[2] -or $way[4] -ne $p[3] -or $way[5] -ne $p[4]) { $missed += "$($p[0])" }
    foreach ($spot in $city.GetField('Arrivals', $all).GetValue($null)) { if ([Math]::Max([Math]::Abs($spot[2] - $p[0]), [Math]::Abs($spot[3] - $p[1])) -le 2) { $missed += "arrival on portal $($p[0])" } } }
$portals = $kernel.GetField('Portals', $all)
if (-not $portals.GetValue($null)) { $portals.SetValue($null, [Activator]::CreateInstance($portals.FieldType, [object[]]@([string](Join-Path (Split-Path $game.Location) 'Misc\Portals.ini')))) }
foreach ($way in @(1011, 5, 376), @(1020, 376, 8), @(1004, 51, 73), @(1006, 41, 31), @(1015, 1014, 706)) {
    $a = [object[]]@([uint32]$way[0], [uint16]$way[1], [uint16]$way[2], [uint32]0, [uint16]0, [uint16]0)
    if (-not $portal.GetMethod('FindPortal', $all).Invoke($null, $a) -or $a[3] -ne 1002 -or -not (Free $a[4] $a[5])) { $missed += "back from $($way[0])" } }
Check "the 6 portals of the client lead out ($missed)" (-not $missed)
function Spawn-At([uint32]$monster, [int]$x, [int]$y) { $a = [object[]]@($monster, [uint32]1002, [uint16]$x, [uint16]$y); [void]$city.GetMethod('PlaceSpawn', $all).Invoke($null, $a); , @([int]$a[2], [int]$a[3]) }
$missed = @(); foreach ($s in @(1, 382, 456, 347, 400), @(1, 534, 356, 347, 400), @(2, 692, 496, 380, 484), @(3, 570, 753, 438, 610), @(3587, 565, 793, 438, 610), @(4, 251, 639, 568, 569), @(5, 172, 391, 75, 275), @(64, 108, 442, 75, 275), @(900, 436, 436, 300, 330), @(900, 224, 192, 528, 328)) {
    $q = Spawn-At $s[0] $s[1] $s[2]; if (-not (Free $q[0] $q[1]) -or [Math]::Max([Math]::Abs($q[0] - $s[3]), [Math]::Abs($q[1] - $s[4])) -gt 60) { $missed += "$($s[0]) at $q" } }
Check "monsters live in the hunting zones of the client ($missed)" (-not $missed)
Check 'the gateman still gives the pack, now to the job centre of the new map' ((Leave-Starter 0) -eq 'Committed/True/False')
$missed = @(); foreach ($s in @(55, 1015, 445, 475), @(79, 1015, 573, 574), @(19, 1015, 504, 771), @(18, 1015, 860, 675), @(11169, 1762, 368, 151), @(11170, 1999, 230, 538)) {
    $a = [object[]]@([uint32]$s[0], [uint32]$s[1], [uint16]$s[2], [uint16]$s[3]); [void]$city.GetMethod('PlaceSpawn', $all).Invoke($null, $a); if (-not (Free-On $s[1] $a[2] $a[3])) { $missed += "$($s[0]) at $($a[2]),$($a[3])" } }
$there = @{}; foreach ($s in @(4569, 192, 212), @(4575, 208, 216), @(4576, 222, 214), @(4577, 230, 209), @(4579, 189, 183), @(4587, 653, 700), @(4588, 664, 691), @(4589, 664, 705), @(4590, 668, 701), @(4591, 656, 693), @(4706, 641, 660)) {
    $a = [object[]]@([uint32]$s[0], [uint32]1015, [uint16]$s[1], [uint16]$s[2]); [void]$city.GetMethod('PlaceNpc', $all).Invoke($null, $a)
    if (-not (Free-On 1015 $a[2] $a[3]) -or $there["$($a[2]),$($a[3])"]) { $missed += "npc $($s[0])" }; $there["$($a[2]),$($a[3])"] = 1 }
$a = [object[]]@([uint32]10056, [uint32]1015, [uint16]789, [uint16]566); [void]$city.GetMethod('PlaceNpc', $all).Invoke($null, $a); if ($a[2] -ne 789 -or $a[3] -ne 566) { $missed += 'the city moved' }
$a = [object[]]@([uint32]1, [uint32]1036, [uint16]1, [uint16]1); [void]$city.GetMethod('PlaceSpawn', $all).Invoke($null, $a); if ($a[2] -ne 1 -or $a[3] -ne 1) { $missed += 'a map that is the same' }
Check "nobody of the changed maps stands in a wall ($missed)" (-not $missed)
# Training Ground: 44 kinds of stakes with 21 each in the original database.
$missed = @(); $stood = @{}; foreach ($mesh in @(0..20 | ForEach-Object { 427 + 30 * $_; 437 + 30 * $_ }) + 1507, 1527) { foreach ($i in 1..21) {
    $a = [object[]]@([uint32]1039, [uint16]$mesh, [uint16]1, [uint16]1); if (-not $city.GetMethod('PlaceStake', $all).Invoke($null, $a)) { continue }
    $near = $false; foreach ($p in -2..2) { foreach ($q in -2..2) { if (Free-On 1039 ($a[2] + $p) ($a[3] + $q)) { $near = $true } } }
    if (-not $near -or $stood["$($a[2]),$($a[3])"]) { $missed += "$mesh at $($a[2]),$($a[3])" }; $stood["$($a[2]),$($a[3])"] = $mesh } }
Check "$($stood.Count) stakes stand on the training ground of the client ($missed)" ($stood.Count -eq 798 -and -not $missed -and $stood['472,522'] -eq 427 -and $stood['60,134'] -eq 1027 -and $stood['30,104'] -eq 1527 -and (Free-On 1039 217 215))
$city.GetField('Active', $all).SetValue($null, $false)

# An NPC with more than one page: the 255 that follows every answer must not take back the page that was just sent.
$npcHandler = New-Raw $handler; Set-Field $npcHandler 'nativeNpcGate' (New-Object object); Set-Field $npcHandler 'user' $player; Set-Field $npcHandler 'nativeNpcReady' $true
$offered = New-Object 'System.Collections.Generic.HashSet[byte]'; [void]$offered.Add([byte]2); Set-Field $npcHandler 'nativeNpcOptions' $offered.PSObject.BaseObject
[byte[]]$close = New-Object byte[] 28; $close[0] = 20; [BitConverter]::GetBytes([uint16]2032).CopyTo($close, 2); $close[14] = 255; $close[15] = 101
$reply = $game.GetType('Albetros.Game.Packet.NpcReply', $true).GetMethod('TryDecodeNativeAnswer', $all); $answer = [object[]]@($close, [byte]0, '')
$understood = $reply.Invoke($null, $answer); [void]$handler.GetMethod('HandleNativeNpcAnswer', $all).Invoke($npcHandler.PSObject.BaseObject, [object[]]@(, $close))
Check 'the next page of an NPC stays open' ($understood -and $answer[1] -eq 255 -and $offered.Contains([byte]2) -and (Find-Field $handler 'nativeNpcReady').GetValue($npcHandler.PSObject.BaseObject))

# Shops: what the client shows and the database knows is sold; the rest is refused with a message.
$rules = $game.GetType('Albetros.Game.Handler', $true); $shopType = $game.GetType('Albetros.Game.ShopFile', $true); $typeType = $game.GetType('Albetros.Game.Structures+Itemtype', $true)
$misc = Join-Path (Split-Path $game.Location) 'Misc'; $everything = [Func[uint32, bool]] { param($id) $id -ne 730008 }; $quiet = [Action[string]] { param($m) }
$shops = $shopType.GetMethod('ParseShops', $all).Invoke($null, [object[]]@([string[]][IO.File]::ReadAllLines("$misc\Shop.dat"), [string[]][IO.File]::ReadAllLines("$misc\emoneyshop.ini"), $everything, $quiet))
$before = @{}; foreach ($id in 3, 5, 141, 2888) { $before[$id] = @($shops[[uint32]$id].Items) }
[string[]]$more = [IO.File]::ReadAllLines("$misc\Client5987Shops.txt"); [string[]]$rows = [IO.File]::ReadAllLines("$misc\Client5987Itemtypes.txt")
$addItems = $shopType.GetMethod('AddClientItems', $all); [void]$addItems.Invoke($null, [object[]]@($shops, $more, $everything)); $once = $shops[[uint32]2888].Items.Count
[void]$addItems.Invoke($null, [object[]]@($shops, $more, $everything))
function Sells([int]$shop, [int]$item) { $shops[[uint32]$shop].Items.Contains([uint32]$item) }
Check 'the mall sells what the client shows' ((Sells 2888 1088000) -and (Sells 2888 700073) -and (Sells 2888 723717) -and -not (Sells 2888 730008) -and (Sells 2888 754999) -and $shops[[uint32]2888].Items.Count -eq $once)
Check 'the drugstores sell LifePotion and the gates' ((Sells 141 1000040) -and (Sells 3 1000040) -and (Sells 3 1060024) -and -not (Sells 141 1060024))
Check 'nothing disappears from a shop' (-not @(foreach ($id in $before.Keys) { foreach ($i in $before[$id]) { if (-not (Sells $id $i)) { $i } } }) -and $shops[[uint32]5].Items.Count -eq 148 -and (Sells 5 511004) -and (Sells 4 138004))
$types = $kernel.GetField('Itemtypes', $all).GetValue($null); $types.Clear()
function Add-Type5987([uint32]$id, [uint32]$price, [uint32]$cp) { $t = [Activator]::CreateInstance($typeType); foreach ($v in @('Id', $id), @('Name', "item$id"), @('Price', $price), @('EMoneyPrice', $cp)) { $typeType.GetField($v[0], $all).SetValue($t, $v[1]) }; $types.Add($id, $t) }
Add-Type5987 1002050 1000 0; Add-Type5987 1088000 10000 215; Add-Type5987 1050002 3400 0
$unreadable = $shopType.GetMethod('AddClientTypes', $all).Invoke($null, [object[]]@($types, $rows)); $potion = $types[[uint32]1000040]
Check 'BOT10 mall Meteor costs 13 CP' ((Sells 2888 1088001) -and $types[[uint32]1088001].EMoneyPrice -eq 13)
# FG3/MA1: exercise the actual server price resolver for every page and each VIP boundary.
$guideFG3 = 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client\ini\equipguideshop.ini'
$pagesFG3 = [regex]::Split([IO.File]::ReadAllText($guideFG3,[Text.Encoding]::GetEncoding(936)), '(?m)^\[\d+\]\s*$')
$offerFG3 = $rules.GetMethod('NativePurchasePrice',$all)
function Quote-Forging([uint32]$item,[byte]$vip,[bool]$forge=$true,[uint32]$shop=2888,[bool]$cp=$true,[bool]$listed=$false,[uint32]$normal=999) {
    $aFG3 = [object[]]@($forge,$shop,$cp,$listed,$item,$normal,$vip,[uint32]0)
    $whyFG3 = $offerFG3.Invoke($null,$aFG3)
    if ($whyFG3) { if ($aFG3[7] -ne 0) { throw 'Rejected purchase returned a price' }; return $whyFG3 }
    $aFG3[7]
}
$offersFG3 = 0
$distinctFG3 = @{}
foreach ($sectionFG3 in $pagesFG3[1..($pagesFG3.Count-1)]) {
    $rowFG3 = @{}
    foreach ($valueFG3 in [regex]::Matches($sectionFG3,'(?m)^(\w+)=(\d+)\s*$')) { $rowFG3[$valueFG3.Groups[1].Value] = [int]$valueFG3.Groups[2].Value }
    for ($slotFG3=0; $slotFG3 -lt $rowFG3.ItemAmount; $slotFG3++) {
        $itemFG3 = [uint32]$rowFG3["ItemTypeId$slotFG3"]
        $tierFG3 = $rowFG3.VipLevReq
        $distinctFG3[$itemFG3] = $true
        $offersFG3++
        $quotedFG3 = Quote-Forging $itemFG3 $tierFG3
        Check "FG3 page $($rowFG3.GuideTypeId) item $itemFG3" ($types.ContainsKey($itemFG3) -and
            $quotedFG3 -eq $rowFG3["Price$slotFG3"] -and (Quote-Forging $itemFG3 6) -eq $quotedFG3 -and
            ($tierFG3 -eq 0 -or (Quote-Forging $itemFG3 ($tierFG3-1)) -like "VIP Level $tierFG3 *"))
    }
}
Check 'FG3 12 pages 14 offers 9 distinct types' ($pagesFG3.Count -eq 13 -and $offersFG3 -eq 14 -and $distinctFG3.Count -eq 9)
Check 'FG3 rejects unknown offers, wrong shops, silver, unlisted or free mall stock' (
    (Quote-Forging 725067 6 $true 2888 $true $true) -is [string] -and (Quote-Forging 1088001 6 $true 141) -is [string] -and
    (Quote-Forging 1088001 6 $true 2888 $false) -is [string] -and (Quote-Forging 730003 6 $false) -is [string] -and
    (Quote-Forging 1050002 6 $false 2888 $true $true 0) -is [string])
Check 'FG3 distinct prices for Forge and ordinary purchases' (
    (Quote-Forging 723695 0 $false 2888 $true $true 3950) -eq 3950 -and (Quote-Forging 723695 0) -eq 6750 -and
    (Quote-Forging 1200005 0 $false 141 $false $true 30) -eq 30)
Check 'MA1 ToughDrill mall stock and staged table agree with Socket' (
    (Sells 2888 1200005) -and $types[[uint32]1200005].EMoneyPrice -eq 1890 -and
    (Quote-Forging 1200005 0 $false 2888 $true $true 1990) -eq 1890 -and (Quote-Forging 1200005 0) -eq 1890)
$knifeJobHW2 = [int]$types[[uint32]613019].Requirements.Profession
Check 'AS2 bot SpikedKnife attack bounds' ($types[[uint32]613019].AttackMin -eq 93 -and $types[[uint32]613019].AttackMax -eq 115)
Check "every item type of the client is read ($unreadable of $($rows.Count))" ($unreadable -eq 0 -and $types.Count -ge $rows.Count -and $types[[uint32]511004].Requirements.Profession -eq 50 -and $types[[uint32]1088000].Name -eq 'item1088000')
Check 'LifePotion gives 5000 HP for 3000 silver' ($potion.Id -eq 1000040 -and $potion.Price -eq 3000 -and $potion.Life -eq 5000 -and $types[[uint32]1002050].Price -eq 1000)
$shopType.GetField('Shops', $all).SetValue($null, $shops); $buy = $rules.GetMethod('BuyNative', $all); $health = Find-Field $playerType '_health'
function Buy([uint32]$item, [uint32]$amount) { $buy.Invoke($null, [object[]]@((Decode (Frame 2888 $item 1 $amount)), $player)) }
$health.SetValue($player, [uint32]0); $dead = Buy 1088000 1; $health.SetValue($player, [uint32]100)
Check 'every refusal has its reason' ($dead -match 'now' -and (Buy 2152153 1) -match 'not sell' -and (Buy 2100105 1) -match 'enough CPs' -and (Buy 1050002 1) -match 'not sell' -and (Buy 1088000 1) -match 'enough CPs' -and (Buy 1088000 41) -match 'room')

function Buy-ForgeMaterial([uint32]$shopId, [uint32]$item, [uint32]$amount) {
    $buy.Invoke($null, [object[]]@((Decode (Frame $shopId $item 55 $amount)), $player))
}
Check 'P3 forging purchases require mall CPs and room for the whole order' (
    (Buy-ForgeMaterial 2888 1088000 23) -match 'enough CPs' -and
    (Buy-ForgeMaterial 2888 700073 10) -match 'enough CPs' -and
    (Buy-ForgeMaterial 2888 1088000 41) -match 'room' -and
    (Buy-ForgeMaterial 5 1002050 1) -match 'not sell')

# GM commands of the 5987 client.
$classify = $rules.GetMethod('ClassifyNativeGmCommand', $all); $rank = $classify.GetParameters()[0].ParameterType
function Ask-Gm([string]$line, [string]$as = 'GM', [bool]$talk = $true) { "$($classify.Invoke($null, [object[]]@([Enum]::Parse($rank, $as), [string[]]$line.Split(' '), $talk)))" }
$good = '/help', '/map 300 278 1002', '/locate', '/set money 1000000', '/set CP 1000', '/level 1', '/LEVEL 140', '/job 15', '/job 145', '/str 275', '/str 276', '/str 300', '/stat 449', '/spi 65535', '/stat 0', '/skill 1000 4', '/prof 410 20', '/prof all 20', '/prof ALL 5', '/heal', '/revive', '/xp', '/finditem dragon', '/itemid 410009', '/itemid 410009 12 7 255 13 13', '/clearinventory'
$wrong = '/map 300 278', '/set gold 5', '/set money -1', '/level 0', '/level 141', '/level', '/job 16', '/job 35', '/job 102', '/job 146', '/str 65536', '/skill 1000', '/prof 410 21', '/prof all', '/prof all 21', '/prof every 20', '/heal 5', '/finditem ab', '/itemid', '/itemid 410009 13', '/itemid 410009 1 2', '/itemid 410009 1 9', '/itemid x'
$good += '/duel','/vip 0','/VIP 4','/vip 6','/vip 3 Alex'
$wrong += '/vip','/vip -1','/vip 7','/vip 7 Alex','/vip Alex 3'
Check 'commands of a GM' (-not @($good | Where-Object { (Ask-Gm $_) -ne 'Allowed' }) -and -not @($wrong | Where-Object { (Ask-Gm $_) -ne 'Usage' }))
Check 'commands of everybody else' (-not @($good | Where-Object { (Ask-Gm $_ 'PM') -ne 'Denied' }) -and (Ask-Gm '/permission' 'Player') -eq 'Permission' -and (Ask-Gm '/runpoker') -eq 'Unavailable' -and (Ask-Gm '/heal' 'GM' $false) -eq 'Unavailable')

# The log says whether a request changed anything.
$state = $rules.GetMethod('ItemState', $all); $gear = Find-Field $playerType 'Equipment'; if ($gear -and -not $gear.GetValue($player)) { $gear.SetValue($player, (New-Raw $gear.FieldType)) }
$amount = $item.GetType().GetMember('Amount', $all)[0]; $bag2 = [Activator]::CreateInstance($bagType, [object[]]@(40)); $field.SetValue($player, $bag2)
[void]$bagType.GetMethod('Add', [type[]]@([uint32], $item.GetType())).Invoke($bag2, [object[]]@([uint32]7001, $item)); $a1 = $state.Invoke($null, [object[]]@(, $player)); $a2 = $state.Invoke($null, [object[]]@(, $player))
$amount.SetValue($item, [uint16]9); $a3 = $state.Invoke($null, [object[]]@(, $player))
Check 'a change of the bag is seen' ($a1 -eq $a2 -and $a1 -ne $a3)
foreach ($called in '_skills', 'Profs') { $listField = Find-Field $playerType $called; if (-not $listField.GetValue($player)) { $listField.SetValue($player, [Activator]::CreateInstance($listField.FieldType)) } }
$loc = Find-Field $playerType '_location'; if (-not $loc.GetValue($player)) { $loc.SetValue($player, [Activator]::CreateInstance($loc.FieldType, [object[]]@([int]10, [int]10))) }
$npcState = $rules.GetMethod('NpcState', $all); $n1 = $npcState.Invoke($null, [object[]]@(, $player)); $n2 = $npcState.Invoke($null, [object[]]@(, $player)); $amount.SetValue($item, [uint16]8)
Check 'the log sees what an NPC changed' ($n1 -and $n1 -eq $n2 -and $n1 -ne $npcState.Invoke($null, [object[]]@(, $player)))
$hide = $game.GetType('Albetros.Game.Handler+PlayJournal', $true).GetMethod('WithoutText', $all); [byte[]]$note = 28, 0, 0x57, 4, 65, 66, 67, 0, 115, 101, 99, 114, 101, 116, 0, 200
$numbers = $game.GetType('Albetros.Game.Handler+PlayJournal', $true).GetMethod('Numbers', $all)
Check 'the log keeps the numbers of a command and nothing else' (($numbers.Invoke($null, [object[]]@(, [string[]]('/itemid', '601239', 'secret', '3', '-5', '1x'))) -eq ' 601239 3') -and ($numbers.Invoke($null, [object[]]@(, [string[]]@('/heal'))) -eq ''))
$classStats = $rules.GetMethod('ClassStats', $all); $jobs = $classStats.GetParameters()[0].ParameterType
function Stats-Of([string]$class, [int]$level) { $classStats.Invoke($null, [object[]]@([Enum]::Parse($jobs, $class), [byte]$level)) }
$tables = $game.GetType('Albetros.Game.Calculations.Experience', $true); $tables.GetField('TaoistStats', $all).GetValue($null)[[byte]120] = '25,22,95,288'; $tables.GetField('NinjaStats', $all).GetValue($null)[[byte]120] = '170,48,215,0'
Check 'a class has its own stats, above 120 those of 120' (((Stats-Of 'FireTaoist' 120) -join ',') -eq '25,22,95,288' -and ((Stats-Of 'WaterTaoist' 140) -join ',') -eq '25,22,95,288' -and ((Stats-Of 'Ninja' 130) -join ',') -eq '170,48,215,0' -and $null -eq (Stats-Of 'Monk' 7))
Check 'text never gets into the log' (($hide.Invoke($null, [object[]]@(, $note))) -eq '1C 00 57 04 41 42 43 00 .. .. .. .. .. .. 00 C8')

# Which item goes where: job as the class number, slot by its name.
$equipType = $game.GetType('Albetros.Game.Structures+Equipment', $true); $fits = $equipType.GetMethod('NativeSlotFits', $all); $slotType = $fits.GetParameters()[1].ParameterType; $sortType = $fits.GetParameters()[2].ParameterType
function Fits([uint32]$id, [string]$slot, [string]$class = 'Ninja', [int]$promotion = 5) { $fits.Invoke($null, [object[]]@($id, [Enum]::Parse($slotType, $slot), [Enum]::Parse($sortType, $class), $promotion)) }
Check 'two katanas, two prayer beads and two blades' ((Fits 601239 'WeaponR') -and (Fits 601239 'WeaponL') -and (Fits 610239 'WeaponL' 'Monk') -and (Fits 410239 'WeaponL' 'Trojan') -and (Fits 900109 'WeaponL' 'Warrior') -and (Fits 1050002 'WeaponL' 'Archer'))
Check 'the left hand stays refused where the original refuses it' (-not (Fits 410239 'WeaponL' 'Trojan' 1) -and -not (Fits 410239 'WeaponL' 'Warrior') -and -not (Fits 511239 'WeaponL') -and -not (Fits 500229 'WeaponL' 'Archer') -and -not (Fits 601239 'Head') -and -not (Fits 1088000 'WeaponR'))
Check 'accessories in both hands and the newer kinds in their places' ((Fits 350011 'AccessoryL') -and (Fits 350011 'AccessoryR') -and (Fits 511239 'WeaponR') -and (Fits 138004 'Armor') -and (Fits 145004 'Head') -and (Fits 613004 'WeaponR') -and (Fits 2100105 'Bottle'))
Check 'every line of /help fits into the window' (-not @($rules.GetField('NativeHelp', $all).GetValue($null) | Where-Object { $_.Length -ge 255 }))

# Chat: the layout is the same in both directions, so what the server encodes can be read back.
$talkType = $game.GetType('Albetros.Game.Packet.TalkPacket', $true); $readTalk = $talkType.GetMethod('TryDecodeNativeGameplayChat', $all); $writeTalk = $talkType.GetMethod('EncodeNativeText', $all)
function Heard([uint32]$channel) { $f = $writeTalk.Invoke($null, [object[]]@([byte[]]([Client1022]::Text('/revive', $channel)), [uint32]1, [uint32]2)); $a = [object[]]@([byte[]]$f, $null); if ($readTalk.Invoke($null, $a)) { "$([int]$a[1].Type)$($a[1].Words)" } }
Check 'a dead player is heard, and every channel of the original' ((Heard 2013) -eq '2013/revive' -and (Heard 2000) -eq '2000/revive' -and (Heard 2021) -eq '2021/revive' -and (Heard 2003) -and (Heard 2004) -and (Heard 2009) -and (Heard 2001))
Check 'login, creation and system texts are not taken from a player' (-not (Heard 2100) -and -not (Heard 2101) -and -not (Heard 2005) -and -not (Heard 2500))

# The details of the status window (1040): the same 32 values behind the player, moved by the tick.
$stat = $game.GetType('Albetros.Game.Packet.StatWindow', $true); [byte[]]$old = New-Object byte[] 144; [BitConverter]::GetBytes([uint16]1040).CopyTo($old, 2)
foreach ($i in 0..32) { [BitConverter]::GetBytes([uint32](1000 + $i)).CopyTo($old, 4 + 4 * $i) }
[byte[]]$sent = $stat.GetMethod('EncodeNative', $all).Invoke($null, [object[]]@($old, [uint32]77)); $asked = [object[]]@($sent, [uint32]0)
Check 'attack and defence reach the status window' ($sent.Length -eq 148 -and [BitConverter]::ToUInt16($sent, 0) -eq 140 -and [BitConverter]::ToUInt32($sent, 4) -eq 77 -and
    -not @(0..32 | Where-Object { [BitConverter]::ToUInt32($sent, 8 + 4 * $_) -ne 1000 + $_ }) -and $stat.GetMethod('TryDecodeNativeRequest', $all).Invoke($null, $asked) -and $asked[1] -eq 1000)

# A monster that comes back: the second form of 10010 is converted too.
$data = $game.GetType('Albetros.Game.Packet.DataPacket', $true); $fixed = $data.GetMethod('EncodeNativeFixedAction', $all)
[byte[]]$long = $data.GetMethod('GeneralDataA', $all).Invoke($null, [object[]]@([uint32]400045, [uint32]0, [uint32]0, [uint32]0, [uint16]134, [uint16]1, [uint16]864, [uint16]678)); [byte[]]$back = $fixed.Invoke($null, [object[]]@(, $long))
Check 'the return of a monster is announced as action 134 at its place' ($back.Length -eq 50 -and [BitConverter]::ToUInt16($back, 0) -eq 42 -and [BitConverter]::ToUInt32($back, 8) -eq 400045 -and [BitConverter]::ToUInt16($back, 24) -eq 134 -and [BitConverter]::ToUInt16($back, 26) -eq 1 -and [BitConverter]::ToUInt16($back, 28) -eq 864 -and [BitConverter]::ToUInt16($back, 30) -eq 678)
[byte[]]$other = New-Object byte[] 53; [BitConverter]::GetBytes([uint16]45).CopyTo($other, 0); [BitConverter]::GetBytes([uint16]1040).CopyTo($other, 2)
Check 'other messages stay as they are' ([object]::ReferenceEquals($fixed.Invoke($null, [object[]]@(, $other)), $other))

# The whirl of the ninja goes on while its flag is on, no other spell does.
$whirl = $game.GetType('Albetros.Game.Handlers.AttackProcessor', $false); if (-not $whirl) { $whirl = $game.GetTypes() | Where-Object { $_.Name -eq 'AttackProcessor' } | Select-Object -First 1 }
$keeps = $whirl.GetMethod('KeepsWhirl', $all); function Whirls([uint16]$id, [bool]$on) { $keeps.Invoke($null, [object[]]@($id, $on)) }
Check 'the whirl repeats until it ends' ((Whirls 6010 $true) -and (Whirls 6012 $true) -and -not (Whirls 6012 $false) -and -not (Whirls 6010 $false) -and -not (Whirls 6001 $true) -and -not (Whirls 1000 $true))

# Toxic Fog takes a part of the life that is left and never the last point.
$toxic = $whirl.GetMethod('ToxicLoss', $all); function Toxic([uint32]$life, [int]$percent, [int]$detox = 0) { $toxic.Invoke($null, [object[]]@($life, $percent, $detox)) }
Check 'toxic fog takes 10 to 50 percent of the life that is left' ((Toxic 20000 10) -eq 2000 -and (Toxic 20000 50) -eq 10000 -and (Toxic 4000000000 50) -eq 2000000000 -and (Toxic 20000 50 30) -eq 7000)
Check 'toxic fog never kills' ((Toxic 1 50) -eq 0 -and (Toxic 2 10) -eq 1 -and (Toxic 0 50) -eq 0 -and (Toxic 500 100) -eq 0 -and (Toxic 500 50 100) -eq 0 -and (Toxic 500 0) -eq 0)

# "Do you wish to join?": the client answers with the kind of the question (6), not with the kind of an NPC page (101).
$replyType = $game.GetType('Albetros.Game.Packet.NpcReply', $true); $invited = $replyType.GetMethod('TryDecodeNativeInvitation', $all)
[byte[]]$yes = New-Object byte[] 28; [BitConverter]::GetBytes([uint16]20).CopyTo($yes, 0); [BitConverter]::GetBytes([uint16]2032).CopyTo($yes, 2); $yes[14] = 1; $yes[15] = 6
$a1 = [object[]]@($yes, [byte]0); $said = $invited.Invoke($null, $a1); [byte[]]$page = $yes.Clone(); $page[15] = 101; $a2 = [object[]]@($page, [byte]0)
Check 'OK to an invitation is understood, a page of an NPC is not taken for one' ($said -and $a1[1] -eq 1 -and -not $invited.Invoke($null, $a2))
$leads = $rules.GetMethod('LeadsToWaitingRoom', $all); function Leads([uint32]$npc, [int]$x, [int]$y, [uint32]$map) { $leads.Invoke($null, [object[]]@($npc, [uint16]$x, [uint16]$y, $map)) }
$open = $rules.GetMethod('NativeTravelReadOnly', $all)
function Reaches([uint32]$npc, [uint32]$option) { $open.Invoke($null, [object[]]@($npc, $option)) }
Check 'the scripts of the events are reached, guild travel never runs as a menu' ((Reaches 8589 1) -and (Reaches 8588 0) -and (Reaches 8588 1) -and (Reaches 8588 2) -and (Reaches 8588 7) -and -not (Reaches 8589 0) -and -not (Reaches 8588 8) -and -not (Reaches 6701 1))
Check 'only the two scripts of the events lead into the waiting room' ((Leads 8589 54 65 1616) -and (Leads 8588 54 65 1616) -and -not (Leads 8588 54 65 1002) -and -not (Leads 10 54 65 1616) -and -not (Leads 8589 1 1 1616))

$firework = $rules.GetMethod('FireworkEffect', $all)
Check 'fireworks show the effects the client has' ($firework.Invoke($null, [object[]]@([uint32]720031)) -eq 'firework-2love' -and $firework.Invoke($null, [object[]]@([uint32]720032)) -eq 'firework-like')

# A bundle is opened in one step: it goes, its contents come, and never more than 40 items.
$writesOf = $game.GetType('Albetros.Game.Player', $true).GetMethod('BundleWrites', $all); $validWrites = $game.GetType('Albetros.Game.Database', $true).GetMethod('ValidInventoryWrites', $all)
foreach ($id in 720011, 1002000) { if (-not $types.ContainsKey([uint32]$id)) { Add-Type5987 $id 10 0 } }; $kernel.GetField('NextItemUID', $all).SetValue($null, (New-Raw $game.GetType('Albetros.Game.Kernel+NextUid', $true)))
$itemKind = $game.GetType('Albetros.Game.Structures+ItemInfo', $true); $bundle = [Activator]::CreateInstance($itemKind, [object[]]@([uint32]720011))
$opened = $writesOf.Invoke($null, [object[]]@($bundle.PSObject.BaseObject, [uint32]1002000, 3))
function Bundle-Fits([int]$others) { $rows = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'; $rows.Add($bundle.UniqueID, $bundle.Amount); for ($n1 = 1; $n1 -le $others; $n1++) { $rows.Add([uint32](1000 + $n1), [uint16]1) }; [bool]$validWrites.Invoke($null, [object[]]@($rows.PSObject.BaseObject, $opened)) }
Check 'a bundle of three needs its place and two more' ($opened.Length -eq 4 -and (Bundle-Fits 0) -and (Bundle-Fits 37) -and -not (Bundle-Fits 38))

# The booth on the market: the place beside a flag, the request to open and close it, the replies for its goods.
$reach = $game.GetType('Albetros.Game.PlayerShop', $true).GetMethod('FlagDistance', $all); function Steps-To([int]$x, [int]$y, [bool]$native = $true) { $reach.Invoke($null, [object[]]@(230, 209, $x, $y, $native)) }
Check 'a booth opens beside its flag' ((Steps-To 232 209) -eq 0 -and (Steps-To 232 209 $false) -eq 0 -and (Steps-To 233 210) -eq 1 -and (Steps-To 233 210 $false) -eq -1 -and (Steps-To 236 209) -eq -1)
Check 'opening and closing a booth are understood' ((World 1000001 111 13697257 6) -eq '111/13697257/6/1000001' -and (World 1000001 114 0 0) -eq '114/0/0/1000001')
$boothReply = $game.GetType('Albetros.Game.Packet.ItemPacket', $true).GetMethod('EncodeNativeItemReply', $all)
foreach ($kind in 22, 23, 24, 29) {
    [byte[]]$reply = New-Object byte[] 92; [BitConverter]::GetBytes([uint16]84).CopyTo($reply, 0); [BitConverter]::GetBytes([uint16]1009).CopyTo($reply, 2)
    [BitConverter]::GetBytes([uint32]77).CopyTo($reply, 4); [BitConverter]::GetBytes([uint32]5000).CopyTo($reply, 8); [BitConverter]::GetBytes([uint32]$kind).CopyTo($reply, 12)
    [byte[]]$sent = $boothReply.Invoke($null, [object[]]@($reply, [uint32]5)); Check "booth reply $kind" ($sent.Length -eq 100 -and [BitConverter]::ToUInt32($sent, 8) -eq 77 -and [BitConverter]::ToUInt32($sent, 12) -eq 5000 -and [BitConverter]::ToUInt16($sent, 16) -eq $kind)
}

# The poker room, its VIP hall and the way back; the LoveStone up to the proposal.
$service = $game.GetType('Albetros.Game.Database+PaidNpcService', $true); $travel = $service.GetMethod('FreeTravelFor', $all); $from = $service.GetMethod('FreeTravelSource', $all)
function Goes([uint32]$npc, [uint32]$option) { $s = $travel.Invoke($null, [object[]]@($npc, $option)); if ($s) { @('Map', 'X', 'Y' | ForEach-Object { $service.GetField($_, $all).GetValue($s) }) -join ' ' } else { 'nowhere' } }
Check 'the poker room can be entered and left' ((Goes 6297 1) -eq '1858 56 64' -and (Goes 6297 2) -eq '1860 57 63' -and (Goes 6298 2) -eq '1860 57 63' -and (Goes 6299 2) -eq '1858 57 63' -and (Goes 6298 1) -eq '1036 211 196' -and (Goes 6297 3) -eq 'nowhere' -and
    $from.Invoke($null, [object[]]@([uint32]6297, [uint32]1036, [uint32]1036, [uint32]1000001)) -and -not $from.Invoke($null, [object[]]@([uint32]6297, [uint32]1002, [uint32]1002, [uint32]1000001)))
$quest = $rules.GetMethod('NativeQuestMenu', $all)
Check 'the LoveStone leads up to the proposal' ($quest.Invoke($null, [object[]]@([uint32]390, [uint32]2)) -and -not $quest.Invoke($null, [object[]]@([uint32]390, [uint32]3)) -and $quest.Invoke($null, [object[]]@([uint32]31, [uint32]1)) -and -not $quest.Invoke($null, [object[]]@([uint32]31, [uint32]2)))

# Cyclone and Oblivion make a player faster than the ordinary limits for jumps and steps.
$jumps = $handler.GetMethod('NativeJumpAllowed', $all); $pause = $handler.GetMethod('JumpPause', $all); $steps = $handler.GetMethod('StepPause', $all); $quick = $handler.GetMethod('FastMoves', $all)
function Jumps-After([uint32]$ms, [bool]$fast) { [bool]$jumps.Invoke($null, [object[]]@(100, 100, 100, 100, 110, 105, $true, [uint32](50000 + $ms), [uint32]50000, [uint32](90000 + $ms), [uint32]90000, [uint32]$pause.Invoke($null, [object[]]@($fast)))) }
Check 'with Cyclone the player is not thrown back' ((Jumps-After 311 $true) -and -not (Jumps-After 311 $false) -and (Jumps-After 420 $false) -and -not (Jumps-After 150 $true) -and
    $steps.Invoke($null, [object[]]@($true)) -le 100 -and $steps.Invoke($null, [object[]]@($false)) -eq 150)
Check 'and not in the second after it' ($quick.Invoke($null, [object[]]@($false, $false, [uint32]9000, [uint32]8500)) -and -not $quick.Invoke($null, [object[]]@($false, $false, [uint32]9000, [uint32]7000)) -and
    -not $quick.Invoke($null, [object[]]@($false, $false, [uint32]500, [uint32]0)) -and $quick.Invoke($null, [object[]]@($true, $false, [uint32]9000, [uint32]0)) -and $quick.Invoke($null, [object[]]@($false, $true, [uint32]9000, [uint32]0)))

# The Forging window (634) of the 5987 client: its materials behind the request, the plan for each tab and the reply.
function Forge([uint32]$id, [uint16]$action, [uint32[]]$list, [int]$said = -1) {
    [byte[]]$f = New-Object byte[] (100 + 4 * $list.Count); (Frame $id 0 $action $(if ($said -ge 0) { $said } else { $list.Count })).CopyTo($f, 0)
    [BitConverter]::GetBytes([uint16](92 + 4 * $list.Count)).CopyTo($f, 0); for ($n = 0; $n -lt $list.Count; $n++) { [BitConverter]::GetBytes($list[$n]).CopyTo($f, 88 + 4 * $n) }
    , $f
}
$listed = $packet.GetMethod('NativeMaterials', $all)
$r = Decode (Forge 7001 43 @(8001, 8002, 8003))
Check 'a socket request brings its materials' ($r -and $r.Id -eq 7001 -and [int]$r.Action -eq 43 -and (($listed.Invoke($null, [object[]]@(, (Forge 7001 43 @(8001, 8002, 8003))))) -join ',') -eq '8001,8002,8003' -and
    @($listed.Invoke($null, [object[]]@(, (Frame 7001 0 43)))).Count -eq 0 -and (Decode (Forge 7001 40 @(8001))))
Check 'a wrong number of materials or another action is refused' (-not (Decode (Forge 7001 43 @(8001, 8002) 3)) -and -not (Decode (Forge 7001 4 @(8001))) -and -not (Decode (Forge 7001 43 @(1..41))))
function Gear([uint32]$type, [byte]$one = 0, [byte]$two = 0, [byte]$bless = 0) {
    $i = Item 1 $type 0 $false $false $false
    foreach ($pair in @('Gem1', $one), @('Gem2', $two), @('Bless', $bless)) { $m = $itemType.GetMember($pair[0], $all)[0]; if ($m -is [Reflection.PropertyInfo]) { $m.SetValue($i, $pair[1], $null) } else { $m.SetValue($i, $pair[1]) } }
    $i.PSObject.BaseObject
}
$planSocket = $rules.GetMethod('TryPlanNativeSocket', $all); $planBless = $rules.GetMethod('TryPlanNativeBless', $all); $range = $rules.GetMethod('TryNativeEnchantRange', $all)
function Socket($gear, [bool]$tough = $false) { $a = [object[]]@($gear, $tough, [uint32]0, 0); if ($planSocket.Invoke($null, $a)) { "$($a[3])x$($a[2])" } else { 'no' } }
Check 'sockets cost what the window shows' ((Socket (Gear 410339)) -eq '1x1088000' -and (Socket (Gear 410339 255)) -eq '5x1088000' -and (Socket (Gear 613339)) -eq '1x1088000' -and (Socket (Gear 130089)) -eq '12x1088000' -and
    (Socket (Gear 900109)) -eq '12x1088000' -and (Socket (Gear 130089 13)) -eq '7x1200006' -and (Socket (Gear 130089 13) $true) -eq '1x1200005' -and (Socket (Gear 410339 13 13)) -eq 'no' -and (Socket (Gear 1050000)) -eq 'no' -and (Socket (Gear 181315)) -eq 'no')
function Bless-Plan($gear) { $a = [object[]]@($gear, [byte]0, 0); if ($planBless.Invoke($null, $a)) { "$($a[1]):$($a[2])" } else { 'no' } }
Check 'bless goes 1, 3, 5, 7' (((0, 1, 3, 5, 7 | ForEach-Object { Bless-Plan (Gear 410339 0 0 $_) }) -join ' ') -eq '1:5 3:1 5:3 7:5 no' -and (Bless-Plan (Gear 181315)) -eq 'no')
function Hp([uint32]$gem) { $a = [object[]]@($gem, 0, 0); if ($range.Invoke($null, $a)) { "$($a[1])-$($a[2])" } else { 'no' } }
Check 'each gem gives its own HP' (((700001, 700031, 700002, 700012, 700023, 700043, 700013, 700073, 700102, 700004, 730001 | ForEach-Object { Hp $_ }) -join ' ') -eq '1-59 1-59 60-109 100-159 90-149 70-119 200-255 170-229 no no no')
$changes = $changeType.GetConstructors($all)[0]; $valid = $changeType.GetMethod('Valid', $all)
function Change($i, $plus, $bless, $enchant) { [bool]$valid.Invoke($changes.Invoke([object[]]@($i, [byte]$plus, $i.Composition, $i.SocketProgress, $null, $null, $null, $null, $null, $bless, $enchant, $null)), [object[]]@($i)) }
$sword = (Item 1 410339 12 $false $false $false).PSObject.BaseObject
Check 'bless and HP only go up, and a +12 item stays as it is' ((Change $sword 12 ([byte]1) $null) -and (Change $sword 12 $null ([byte]200)) -and -not (Change $sword 12 ([byte]8) $null) -and -not (Change $sword 12 $null $null) -and -not (Change $sword 13 $null $null) -and
    -not (Change (Gear 410339 0 0 5) 0 ([byte]3) $null))
foreach ($kind in 19, 20, 28, 39, 40, 43) {
    [byte[]]$reply = New-Object byte[] 92; [BitConverter]::GetBytes([uint16]84).CopyTo($reply, 0); [BitConverter]::GetBytes([uint16]1009).CopyTo($reply, 2)
    [BitConverter]::GetBytes([uint32]77).CopyTo($reply, 4); [BitConverter]::GetBytes([uint32]1).CopyTo($reply, 8); [BitConverter]::GetBytes([uint32]$kind).CopyTo($reply, 12)
    [byte[]]$sent = $boothReply.Invoke($null, [object[]]@($reply, [uint32]5)); Check "forging reply $kind" ($sent.Length -eq 100 -and [BitConverter]::ToUInt32($sent, 8) -eq 77 -and [BitConverter]::ToUInt32($sent, 12) -eq 1 -and [BitConverter]::ToUInt16($sent, 16) -eq $kind)
}
$tab = $rules.GetMethod('NativeForgingTab', $all)
Check 'the old window numbers lead to a tab, the warehouse does not' (-not @(1, 7, 33, 105, 422, 425, 426, 455 | Where-Object { -not $tab.Invoke($null, [object[]]@([uint32]$_)) }) -and -not $tab.Invoke($null, [object[]]@([uint32]4)))
$smith = $game.GetType('Albetros.Game.Packet.SpawnNpc', $true).GetMethod('EncodeNative', $all)
function Npc-Type([byte]$type) { [byte[]]$n = New-Object byte[] 33; [BitConverter]::GetBytes([uint16]25).CopyTo($n, 0); [BitConverter]::GetBytes([uint16]2030).CopyTo($n, 2); [BitConverter]::GetBytes([uint32]35).CopyTo($n, 4); $n[18] = $type; ([byte[]]$smith.Invoke($null, [object[]]@(, $n)))[22] }
Check 'the gem smith can be clicked' ((Npc-Type 7) -eq 2 -and (Npc-Type 6) -eq 2 -and (Npc-Type 2) -eq 2 -and (Npc-Type 1) -eq 1 -and (Npc-Type 14) -eq 14)

# What the owner reported on 2026-12-23: monsters that vanish, skills that can be repeated, /help for one command.
$stays = $playerType.GetMethod('MonsterStaysOnScreen', $all); function Stays([bool]$living, [bool]$corpse, [bool]$shown) { [bool]$stays.Invoke($null, [object[]]@($living, $corpse, $shown)) }
Check 'a monster that falls is seen until its time is over' ((Stays $true $false $false) -and (Stays $false $true $true) -and -not (Stays $false $true $false) -and -not (Stays $false $false $true))
$refusal = $game.GetType('Albetros.Game.AttackProcessor', $true).GetMethod('NativeBuffRefusal', $all); function Refusal([uint16]$skill, [int]$same, [int]$shield) { [bool]$refusal.Invoke($null, [object[]]@($skill, $same, $shield)) }
Check 'Magic Shield silently blocks repeats and other buffs' (-not (Refusal 1090 0 0) -and (Refusal 1090 25 25) -and -not (Refusal 1095 0 0) -and (Refusal 1095 0 12) -and (Refusal 1095 7 0))
$skillGate = $game.GetType('Albetros.Game.AttackProcessor', $true).GetMethod('SkillBlocked', $all)
function SkillBlocked([uint32]$mapId, [uint16]$skill, [int]$left) { $skillGate.Invoke($null, [object[]]@($mapId, $skill, $left)) }
Check 'Market refuses normal, XP and Bless casts' ((SkillBlocked 1036 1090 0) -and (SkillBlocked 1036 8002 0) -and (SkillBlocked 1036 9876 0))
Check 'Shield stops both flights until expiry and permits healing' ((SkillBlocked 1002 8002 1) -and (SkillBlocked 1002 8003 1) -and -not (SkillBlocked 1002 8002 0) -and -not (SkillBlocked 1002 8003 0) -and -not (SkillBlocked 1002 1000 1))
$once = $game.GetType('Albetros.Game.Structures+StatusOnce', $true); $kinds = $once.GetConstructors($all)[0].GetParameters()[1].ParameterType
$status = $once.GetConstructors($all) | Where-Object { $_.GetParameters().Count -eq 4 } | ForEach-Object { $_.Invoke([object[]]@($player.PSObject.BaseObject, [Enum]::Parse($kinds, 'Defense1'), 120, 600)) }
$leftNow = $once.GetProperty('SecondsLeft', $all).GetValue($status, $null); [void]$once.GetMethod('ChangeData', $all).Invoke($status, [object[]]@(120, 300, 0)); $leftThen = $once.GetProperty('SecondsLeft', $all).GetValue($status, $null)
Check 'the remaining time of a skill is known' ($leftNow -ge 598 -and $leftNow -le 600 -and $leftThen -ge 298 -and $leftThen -le 300)
$helped = $rules.GetMethod('NativeHelpText', $all); $about = $rules.GetField('NativeHelpFor', $all).GetValue($null)
Check 'every command has its own help that fits into the window' (-not @($rules.GetField('NativeGmCommands', $all).GetValue($null) | ForEach-Object { $_[0] } | Where-Object { $_ -ne '/help' -and $helped.Invoke($null, [object[]]@("$_")) -like 'There is no*' }) -and
    -not @($about.Values | Where-Object { $_.Length -ge 255 }) -and $helped.Invoke($null, [object[]]@('/map')) -like '/map*1002*' -and $helped.Invoke($null, [object[]]@('x')) -like 'There is no*')
function Typed([string]$line) { [string]$classify.Invoke($null, [object[]]@([Enum]::Parse($rank, 'GM'), [string[]]($line -split ' '), $true)) }
Check '/help map, /items and /set Virtue are understood' ((Typed '/help map') -eq 'Allowed' -and (Typed '/help') -eq 'Allowed' -and (Typed '/help a b') -eq 'Usage' -and (Typed '/items 700012 15') -eq 'Allowed' -and (Typed '/items 700012 41') -eq 'Usage' -and (Typed '/items 700012') -eq 'Usage' -and
    (Typed '/set Virtue 5000') -eq 'Allowed' -and (Typed '/set Virtue 1000000') -eq 'Usage' -and (Typed '/set Str 5') -eq 'Usage')

# Decision of the owner: Monk, Pirate and Dragon-Warrior are set aside; only a GM reaches them.
$closed = $game.GetType('Albetros.Game.Structures+ClosedClasses', $true)
function Closed([string]$what, $value) { [bool]$closed.GetMethod($what, $all).Invoke($null, [object[]]@($value)) }
Check 'three classes are closed, the others open' (-not @(60, 65, 70, 75, 80, 85 | Where-Object { -not (Closed Job ([uint32]"$_")) }) -and -not @(10, 15, 25, 45, 55, 100, 101, 135, 145 | Where-Object { Closed Job ([uint32]"$_") }))
Check 'their items are closed' (-not @(610239, 136109, 143109, 611001, 612001, 139004, 144004, 145004, 617004, 138004, 148004, 720946, 720947 | Where-Object { -not (Closed Item ([uint32]"$_")) }) -and
    -not @(601239, 410339, 421239, 500229, 561239, 130089, 135109, 113109, 900109, 511239, 613004, 1088000, 720028 | Where-Object { Closed Item ([uint32]"$_") }))
Check 'their skills and the teacher are closed' (-not @(10381, 10415, 10490, 10390, 11050, 12350 | Where-Object { -not (Closed Skill ([uint16]"$_")) }) -and -not @(1000, 1095, 1110, 6000, 8001, 10470, 11000, 11005, 30000 | Where-Object { Closed Skill ([uint16]"$_") }) -and (Closed Teacher ([uint32]8314)) -and -not (Closed Teacher ([uint32]4972)))
$rankOf = Find-Field $playerType 'Permission'; if (-not $rankOf) { $rankOf = $playerType.GetProperty('Permission', $all) }
function Opened([string]$name) { $p = New-Raw $playerType; $v = [Enum]::Parse($rank, $name); if ($rankOf -is [Reflection.PropertyInfo]) { $rankOf.SetValue($p, $v, $null) } else { $rankOf.SetValue($p, $v) }; [bool]$closed.GetMethod('Open', $all).Invoke($null, [object[]]@($p.PSObject.BaseObject)) }
Check 'only a GM reaches them' ((Opened 'GM') -and -not (Opened 'PM') -and -not (Opened 'Player') -and -not (Opened 'Helper'))

# NPCs whose script stopped after the first page: Moon Platform, size, ExpBall, dyeing.
$services = $game.GetType('Albetros.Game.NpcServices', $true); $plan = $game.GetType('Albetros.Game.Database+ClassNpcChange', $true); $changeType = $game.GetType('Albetros.Game.Database+ItemAttributeChange', $true)
function Ball-Rule([int]$at) { $a = [object[]]@([uint32]$at, 0, 0); if ($services.GetMethod('ExpBallRule', $all).Invoke($null, $a)) { "$($a[1])/$($a[2])" } else { '-' } }
Check 'ExpBalls lift a proficiency from 1 to 12 at the official prices' ((@(0..12 | ForEach-Object { Ball-Rule $_ }) -join ' ') -eq '- 1/0 1/10 1/20 1/30 1/40 2/50 3/60 5/70 6/80 10/90 12/100 -' -and
    $services.GetField('Weapons', $all).GetValue($null).Count -eq 19 -and $services.GetField('WeaponNames', $all).GetValue($null).Count -eq 19)
$progress = $game.GetType('Albetros.Game.Structures+ProficiencySpellStructure', $true)
function Progress-Plan([int]$id, [bool]$prof) { $next = [Activator]::CreateInstance($progress, [object[]]@([uint16]$id, [uint16]2, [uint32]0)); $was = [Activator]::CreateInstance($progress, [object[]]@([uint16]$id, [uint16]1, [uint32]7))
    $plan.GetMethod('ForProgress', $all).Invoke($null, [object[]]@([byte]15, [byte]120, $prof, $was.PSObject.BaseObject, $next.PSObject.BaseObject)) }
Check 'boxing is proficiency 0; there is no skill 0' ((Progress-Plan 0 $true) -and (Progress-Plan 410 $true) -and -not (Progress-Plan 0 $false))
Check 'the size changes only to the other one of the same sex' ((@(1003, 1004, 2001, 2002, 1005, 0 | ForEach-Object { $plan.GetMethod('OtherSize', $all).Invoke($null, [object[]]@([uint16]"$_")) }) -join ',') -eq '1004,1003,2002,2001,0,0')
function Pay-Ball($character, $to, [bool]$bound, [uint32]$kind = 723700, [switch]$MissingProficiency) {
    $db = New-Object FakeDb; if ($MissingProficiency) { $db.RejectRead = "'skills','bugs','proficiency'" }
    $ball = Item 5000002 $kind 0 $bound $false $false; $db.ItemRow = 5000002
    $write = $writeType.GetConstructors($all)[0].Invoke([object[]]@($ball.PSObject.BaseObject, [uint16]$ball.Amount, $null, $false, $null, [uint16]0, (-not $bound)))
    $writes = [Array]::CreateInstance($writeType, 1); $writes.SetValue($write, 0); $rows = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'; $rows.Add([uint32]5000002, [uint16]$ball.Amount)
    $a = New-Object object[] 9; $a[0] = $db.PSObject.BaseObject; $a[1] = [uint32]10000043; $a[2] = $rows.PSObject.BaseObject; $a[3] = $writes; $a[4] = [Func[bool]] { $true }
    if ($to) { $a[7] = $to.PSObject.BaseObject }; if ($character) { $a[8] = $character.PSObject.BaseObject }
    $r = $dbType.GetMethod('ExecuteInventoryTransaction', $all).Invoke($null, $a); "$r/$($db.Done)/$(@($db.Log | Where-Object { $_ -match '^(DELETE FROM Items|UPDATE Characters SET Mesh|UPDATE proficiency|UPDATE Characters SET Profession1|DELETE FROM skills|UPDATE skills|INSERT INTO|UPDATE Characters SET Money)' } | ForEach-Object { ($_ -split ' ')[0..1] -join ' ' }) -join '+')"
}
$size = $plan.GetMethod('ForSize', $all).Invoke($null, [object[]]@([byte]15, [byte]120, [uint16]1003))
$shop = $service.GetMethod('TokenTravelFor', $all).Invoke($null, [object[]]@([uint32]10063, [uint32]3)); $shop = $service.GetMethod('WithPreviousMap', $all).Invoke($shop, [object[]]@([uint32]1002))
Check 'payment and change are one transaction' ((Pay-Ball $size $null $false 1088000) -eq 'Committed/True/DELETE FROM+UPDATE Characters' -and (Pay-Ball (Progress-Plan 410 $true) $null $true) -eq 'Committed/True/DELETE FROM+UPDATE proficiency' -and
    (Pay-Ball $size $shop $false 1088001) -eq 'Rejected/False/')
Check 'a free or a bound meteor opens the dye shop, another item does not' ((Pay-Ball $null $shop $false 1088001) -like 'Committed/True/DELETE FROM*' -and (Pay-Ball $null $shop $true 1088001) -like 'Committed/True/DELETE FROM*' -and (Pay-Ball $null $shop $false 1088000) -like 'Rejected*')
$robe = Item 5000003 134009 0 $false $false $false
function Dye([int]$color) { $c = $changeType.GetConstructors($all)[0].Invoke([object[]]@($robe.PSObject.BaseObject, $robe.Plus, $robe.Composition, $robe.SocketProgress, $null, $null, $null, $null, $null, $null, $null, [byte]$color)); [bool]$changeType.GetMethod('Valid', $all).Invoke($c, [object[]]@($robe.PSObject.BaseObject)) }
Check 'colours are 2 (black) to 9' (-not (Dye 1) -and (Dye 2) -and (Dye 9) -and -not (Dye 10) -and -not (Dye ([int]$robe.Color)))
$moon = $service.GetMethod('For', $all).Invoke($null, [object[]]@([uint32]8695, [uint32]2, [int16]0))
Check 'Moon Platform costs 300 silver' ((Find-Field $service 'Cost').GetValue($moon) -eq 300 -and (Find-Field $service 'Map').GetValue($moon) -eq 1100)

# A new name (window 489, message 2080): 810 CPs, once, everything or nothing.
$renamed = $dbType.GetMethod('ExecuteRename', $all); $payType = $game.GetType('Albetros.Game.Database+CurrencyWrite', $true)
function Rename-To([string]$name, [int]$used = 0, [int]$taken = 0, [uint32]$left = 190, [string]$old = 'OldName') {
    $db = New-Object FakeDb; $db.Used = $used; $db.Taken = $taken; $pay = $payType.GetConstructors($all)[0].Invoke([object[]]@([uint32]500, [uint32]1000, [uint32]500, $left, $null))
    $r = $renamed.Invoke($null, [object[]]@($db.PSObject.BaseObject, [uint32]10000043, $old, $name, $pay.PSObject.BaseObject, [Func[bool]] { $true })); "$r/$($db.Done)/$(@($db.Log | Where-Object { $_ -match '^(UPDATE|INSERT)' }).Count)"
}
Check 'a new name costs 810 CPs and is one transaction' ((Rename-To 'NewName') -eq 'Done/True/4' -and (Rename-To 'NewName' 0 0 191) -eq 'Refused/False/0')
Check 'a taken name and a second change write nothing' ((Rename-To 'NewName' 0 1) -eq 'Taken/False/0' -and (Rename-To 'NewName' 1) -eq 'Used/False/0')
Check 'a character called None gets a name and leaves the unmarried alone' ((Rename-To 'NewName' 0 0 190 'None') -eq 'Done/True/3')
Check 'only names that a new character may have' (-not @('abc', 'Has Space', 'None', 'SYSTEM', 'ABCDEFGHIJKLMNOP', "a'b--c", '' | Where-Object { (Rename-To $_) -ne 'Refused/False/0' }))
$window = $game.GetType('Albetros.Game.Packet.NameChangePacket', $true); $answer = [Activator]::CreateInstance($window)
$window.GetField('Action').SetValue($answer, [Enum]::ToObject($window.GetField('Action').FieldType, 3)); $window.GetField('EditAllowed').SetValue($answer, [uint16]1); $window.GetProperty('Name').SetValue($answer, 'NewName', $null)
[byte[]]$sent = ($window.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' -and $_.ReturnType -eq [byte[]] }).Invoke($null, [object[]]@($answer))
Check 'the answer to the name window is what the client reads' ([BitConverter]::ToUInt16($sent, 0) -eq 26 -and [BitConverter]::ToUInt16($sent, 2) -eq 2080 -and $sent[4] -eq 3 -and $sent[6] -eq 0 -and $sent[8] -eq 1 -and [Text.Encoding]::ASCII.GetString($sent, 10, 7) -eq 'NewName' -and $sent[17] -eq 0)

# The first rebirth.
$reborn = $game.GetType('Albetros.Game.Rebirth', $true)
$pointsAt = $reborn.GetMethod('Points', $all); $firstType = $reborn.GetMethod('FirstType', $all); $backTo = $reborn.GetMethod('ComesBack', $all)
Check 'points after the rebirth' ((@(@(15, 120), @(15, 121), @(25, 125), @(145, 130), @(45, 140), @(135, 110), @(135, 120), @(135, 130) | ForEach-Object { $pointsAt.Invoke($null, [object[]]@([byte]$_[0], [byte]$_[1])) }) -join ' ') -eq '45 46 60 100 100 45 60 100')
Check 'equipment goes back to its first level' ((@(410339, 130109, 120249, 150239, 160249, 500229, 900109, 601339, 1050002, 181315 | ForEach-Object { $firstType.Invoke($null, [object[]]@([uint32]"$_")) }) -join ' ') -eq '410029 130009 120009 150019 160019 500029 900009 601029 1050002 181315')
Check 'a skill comes back from half of its old level' ([bool]$backTo.Invoke($null, [object[]]@([uint32]4, [uint32]9)) -and -not $backTo.Invoke($null, [object[]]@([uint32]3, [uint32]9)) -and -not $backTo.Invoke($null, [object[]]@([uint32]9, [uint32]9)))
$refusal = $reborn.GetMethod('Refusal', $all, $null, [type[]]@([byte], [byte]), $null)
Check 'the highest title and level 120, for Water 110' (-not $refusal.Invoke($null, [object[]]@([byte]15, [byte]120)) -and -not $refusal.Invoke($null, [object[]]@([byte]135, [byte]110)) -and $refusal.Invoke($null, [object[]]@([byte]145, [byte]119)) -and
    $refusal.Invoke($null, [object[]]@([byte]14, [byte]130)) -and $refusal.Invoke($null, [object[]]@([byte]65, [byte]130)))
$tables = $game.GetType('Albetros.Game.Calculations.Experience', $true); if ($tables) { foreach ($t in 'TrojanStats', 'WarriorStats', 'ArcherStats', 'NinjaStats', 'TaoistStats') { $d = $tables.GetField($t, $all).GetValue($null); if (-not $d.ContainsKey([byte]1)) { $d.Add([byte]1, @{ TrojanStats = '5,3,2,0'; WarriorStats = '5,3,2,0'; ArcherStats = '2,1,7,0'; NinjaStats = '1,1,8,0'; TaoistStats = '0,3,2,5' }[$t]) } } }
function Plan-Rebirth([int]$job, [int]$target, [string]$skills, [int]$level = 130, [switch]$Second, [byte]$FirstJob = 0) {
    $list = [Array]::CreateInstance($progress, @($skills -split ' ' | Where-Object { $_ }).Count); $n = 0
    foreach ($s in @($skills -split ' ' | Where-Object { $_ })) { $p = $s -split ':'; $list.SetValue([Activator]::CreateInstance($progress, [object[]]@([uint16]$p[0], [uint16]$p[1], [uint32]5)).PSObject.BaseObject, $n); $n++ }
    if ($Second) { return $reborn.GetMethod('BuildPlan', $all).Invoke($null, [object[]]@('Tester', [byte]$job, [byte]$level, [uint16]1003, $target, $true, $list, $true, $FirstJob)) }
    $reborn.GetMethod('Plan', $all).Invoke($null, [object[]]@('Tester', [byte]$job, [byte]$level, [uint16]1003, $target, $true, $list)) }
function Ids($plan, [string]$field) { (@((Find-Field $plan.GetType() $field).GetValue($plan)) | ForEach-Object { if ($field -eq 'Learned') { $_ } else { "$($_.ID):$($_.Level)" } }) -join ' ' }
$trojan = Plan-Rebirth 15 1 '1015:5 1110:4 1115:4 1045:9 1190:2 7001:0'
Check 'Trojan to Warrior: Accuracy and Hercules go, Cyclone stays, IronShirt is new' ((Ids $trojan 'Removed') -eq '1015:5 1115:4' -and (Ids $trojan 'Reset') -eq '1045:9 1190:2' -and (Ids $trojan 'Learned') -eq '5100' -and
    (Find-Field $trojan.GetType() 'Entry').GetValue($trojan) -eq 'rebirth: 1;15;130;1015:5,1115:4,1045:9,1190:2' -and (Find-Field $trojan.GetType() 'Points').GetValue($trojan) -eq 100 -and (Find-Field $trojan.GetType() 'NewBody').GetValue($trojan) -eq 1004)
$same = Plan-Rebirth 135 4 '1000:4 1055:3 1095:4 10309:0'
Check 'the same class keeps its skills from the beginning and learns one more' ((Ids $same 'Removed') -eq '' -and (Ids $same 'Reset') -eq '1000:4 1055:3 1095:4' -and (Ids $same 'Learned') -eq '3090')
$again = 0; foreach ($from in 1, 2, 4, 5, 13, 14) { foreach ($to in 1, 2, 4, 5, 13, 14) { $a = [object[]]@($from, $to, $null, $null, [uint16]0); [void]$reborn.GetMethod('Skills', $all).Invoke($null, $a); if (@($a[2] | Where-Object { $a[3] -contains $_ }).Count -or ($from -eq $to) -ne (@($a[2]).Count -eq 0) -or $a[3] -notcontains 1045) { $again++ } } }
Check 'every way from class to class has its rule' ($again -eq 0)
$a = [object[]]@('rebirth: 1;15;130;1015:5,1045:9', [byte]0, $null); $read = $reborn.GetMethod('TryReadEntry', $all).Invoke($null, $a)
Check 'the old class and skill levels are read again at login' ($read -and $a[1] -eq 15 -and $a[2].Count -eq 2 -and $a[2][[uint16]1045] -eq 9)
$whole = $plan.GetMethod('ForRebirth', $all).Invoke($null, [object[]]@($trojan.PSObject.BaseObject))
Check 'stone, character, skills and entry are one transaction' ((Pay-Ball $whole $null $false 721259) -eq 'Committed/True/DELETE FROM+UPDATE Characters+DELETE FROM+DELETE FROM+UPDATE skills+UPDATE skills+INSERT INTO+INSERT INTO')

# Riding: steps of the horse (mode 9) and the price of a jump.
$walk = $game.GetType('Albetros.Game.Packet.WalkPacket', $true)
function Step([int]$direction, [int]$mode) {
    [byte[]]$f = New-Object byte[] 32; $f[0] = 24; [BitConverter]::GetBytes([uint16]10005).CopyTo($f, 2); $f[4] = $direction; [BitConverter]::GetBytes([uint32]77).CopyTo($f, 8); $f[12] = $mode
    $a = [object[]]@($f, [uint32]77, $null); if ($walk.GetMethod('TryDecodeNativeWalk', $all).Invoke($null, $a)) { "$($walk.GetField('Direction').GetValue($a[2]))" } else { 'no' } }
Check 'steps on foot and on a horse are read' ((Step 11 0) -eq '3' -and (Step 255 1) -eq '7' -and (Step 71 9) -eq '23' -and (Step 24 9) -eq '0' -and (Step 3 2) -eq 'no' -and (Step 3 8) -eq 'no')
$mx = $walk.GetField('MountX', $all).GetValue($null); $my = $walk.GetField('MountY', $all).GetValue($null); $way = @{}
Check 'every step of a horse is two tiles and leads somewhere' ($mx.Count -eq 24 -and $my.Count -eq 24 -and -not @(0..23 | Where-Object { [Math]::Max([Math]::Abs([int]$mx[$_]), [Math]::Abs([int]$my[$_])) -ne 2 }) -and @(0..15 | ForEach-Object { "$($mx[$_]),$($my[$_])" } | Select-Object -Unique).Count -eq 16)
$ridden = $handler.GetMethod('RideJumpCost', $all)
function Rides([int]$toX, [int]$toY, [string[]]$walls) { $free = $handler.GetMethod('RidePassable', $all).GetParameters()[6].ParameterType; $script:walls = $walls
    [bool]$handler.GetMethod('RidePassable', $all).Invoke($null, [object[]]@(100, 100, 50, 50, $toX, $toY, ({ param($a, $b) $script:walls -notcontains "$a,$b" } -as $free))) }
Check 'a horse does not go through a wall of one tile' ((Rides 52 50 @()) -and -not (Rides 52 50 @('51,50')) -and -not (Rides 48 48 @('49,49')) -and (Rides 51 52 @('50,51')) -and (Rides 51 52 @('51,51')) -and -not (Rides 51 52 @('50,51', '51,51')))
Check 'a jump on a horse costs vigour as in the original' ((@(@(10, 10, 14, 10), @(10, 10, 20, 10), @(10, 10, 26, 10) | ForEach-Object { $ridden.Invoke($null, [object[]]@([uint16]$_[0], [uint16]$_[1], [uint16]$_[2], [uint16]$_[3])) }) -join ' ') -eq '3 7 12')

# LadyLuck: 27 CPs for a box, ten a day.
$lottery = $game.GetType('Albetros.Game.Lottery', $true); $total = [int]$lottery.GetField('Total', $all).GetValue($null); $draw = $lottery.GetMethod('Prize', $all)
$won = @{}; foreach ($roll in 0..($total - 1)) { $won["$($draw.Invoke($null, [object[]]@($roll)))"]++ }
Check "every roll of $total gives a prize, dear ones seldom" ($won.Count -eq 38 -and -not $won.ContainsKey('0') -and $draw.Invoke($null, [object[]]@($total)) -eq 0 -and $draw.Invoke($null, [object[]]@(-1)) -eq 0 -and $won['1088001'] -eq 2400 -and $won['720028'] -eq 10 -and $won['700013'] -eq 10)
$line = $game.GetType('Albetros.Game.Database+JournalEntry', $true).GetConstructors($all)[0].Invoke([object[]]@('Tester', 'lottery: ', '1088001', 10, [uint32]0))
$journal = $plan.GetMethod('ForJournal', $all).Invoke($null, [object[]]@([byte]15, [byte]120, $line.PSObject.BaseObject))
function Open-Box([int]$opened) {
    $db = New-Object FakeDb; $db.Used = $opened; $prize = Item 5000009 1088001 0 $false $false $false
    $write = $writeType.GetConstructors($all)[0].Invoke([object[]]@($prize.PSObject.BaseObject, [uint16]0, [uint16]0, $true, $null, [uint16]0, $false)); $writes = [Array]::CreateInstance($writeType, 1); $writes.SetValue($write, 0)
    $pay = $payType.GetConstructors($all)[0].Invoke([object[]]@([uint32]500, [uint32]1000, [uint32]500, [uint32]973, $null))
    $a = New-Object object[] 9; $a[0] = $db.PSObject.BaseObject; $a[1] = [uint32]10000043; $a[2] = (New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]').PSObject.BaseObject; $a[3] = $writes
    $a[4] = [Func[bool]] { $true }; $a[5] = $pay.PSObject.BaseObject; $a[8] = $journal.PSObject.BaseObject
    $r = $dbType.GetMethod('ExecuteInventoryTransaction', $all).Invoke($null, $a); "$r/$($db.Done)/$(@($db.Log | Where-Object { $_ -match '^(INSERT INTO|UPDATE Characters SET Money)' }).Count)" }
Check 'prize, 27 CPs and the line of the journal are one transaction, the eleventh box is refused' ((Open-Box 9) -eq 'Committed/True/3' -and (Open-Box 10) -like 'Rejected/False/*')

# Guilds: message 1107, the member list 2102, the button for a member (2032, task 31100) and the names.
$guildType = $game.GetType('Albetros.Game.Packet.GuildPacket', $true)
function Guild-Frame([int]$action, [uint32]$data, [string[]]$names, [int]$cut = 0) {
    [byte[]]$list = @([byte]$names.Count) + @($names | ForEach-Object { [byte]$_.Length; [Text.Encoding]::ASCII.GetBytes($_) }); $end = [Math]::Max(28, 27 + $list.Length) - $cut
    [byte[]]$f = New-Object byte[] ($end + 8); [BitConverter]::GetBytes([uint16]$end).CopyTo($f, 0); [BitConverter]::GetBytes([uint16]1107).CopyTo($f, 2); [BitConverter]::GetBytes([uint16]$action).CopyTo($f, 4)
    [BitConverter]::GetBytes($data).CopyTo($f, 8); [BitConverter]::GetBytes([int]70).CopyTo($f, 12); [Array]::Copy($list, 0, $f, 24, [Math]::Min($list.Length, $f.Length - 24)); , $f }
function Read-Guild([byte[]]$f) { $a = [object[]]@($f, $null); if (-not $guildType.GetMethod('TryDecodeNative', $all).Invoke($null, $a)) { return 'no' }
    $p = $a[1]; "$([int]$guildType.GetField('Action').GetValue($p))/$($guildType.GetField('Data').GetValue($p))/$($guildType.GetField('RequiredLevel').GetValue($p))/$($guildType.GetField('Strings').GetValue($p).GetString(0))" }
$long = Guild-Frame 28 990 @('Tester'); $long[25] = 200; $dirty = Guild-Frame 28 990 @('Tester'); $dirty[$dirty.Length - 9] = 1
Check 'a guild request is read, a string that is too long is not' ((Read-Guild (Guild-Frame 11 50000 @())) -eq '11/50000/70/' -and (Read-Guild (Guild-Frame 28 990 @('Tester'))) -eq '28/990/70/Tester' -and (Read-Guild $long) -eq 'no' -and (Read-Guild $dirty) -eq 'no' -and (Read-Guild (Guild-Frame 11 1 @() 4)) -eq 'no')
$row = $game.GetType('Albetros.Game.Packet.GuildMemberInfo', $true); $people = [Array]::CreateInstance($row, 14)
foreach ($i in 0..13) { $m = [Activator]::CreateInstance($row); $guildRankCode = if ($i -eq 5) { 1000 } else { 200 }
    foreach ($v in @('Name', "Member$i"), @('Level', [uint32](100 + $i)), @('IsOnline', ($i -eq 3)), @('Donation', $i), @('Unknown44', [uint32]15)) { $row.GetField($v[0]).SetValue($m, $v[1]) }
    $row.GetField('Rank').SetValue($m, [Enum]::ToObject($row.GetField('Rank').FieldType, $guildRankCode)); $people.SetValue($m.PSObject.BaseObject, $i) }
$pages = $game.GetType('Albetros.Game.Packet.GuildMemberPacket', $true).GetMethod('EncodeNative', $all)
$first = $pages.Invoke($null, [object[]]@(0, $people)); $second = $pages.Invoke($null, [object[]]@(12, $people))
Check 'the member list has 60 bytes for each, those who are here and the leader first' ($first.Length -eq 744 -and [BitConverter]::ToInt32($first, 12) -eq 12 -and [Text.Encoding]::ASCII.GetString($first, 16, 7) -eq 'Member3' -and $first[56] -eq 1 -and $first[64] -eq 15 -and
    [Text.Encoding]::ASCII.GetString($first, 76, 7) -eq 'Member5' -and [BitConverter]::ToUInt32($first, 104) -eq 1000 -and [BitConverter]::ToInt32($first, 112) -eq 5 -and $second.Length -eq 144 -and [BitConverter]::ToInt32($second, 8) -eq 12 -and $null -eq $pages.Invoke($null, [object[]]@(14, $people)))
[byte[]]$kick = New-Object byte[] 36; $kick[0] = 28; [BitConverter]::GetBytes([uint16]2032).CopyTo($kick, 2); [BitConverter]::GetBytes([uint32]31100).CopyTo($kick, 8); $kick[15] = 102; $kick[16] = 1; $kick[17] = 7; [Text.Encoding]::ASCII.GetBytes('Tester1').CopyTo($kick, 18)
$dialogType = $game.GetType('Albetros.Game.Packet.NpcReply', $true); $a = [object[]]@($kick, [uint32]0, ''); $b = [object[]]@($kick, [byte]0, '')
Check 'the button for a guild member is no answer to an NPC' ([bool]$dialogType.GetMethod('TryDecodeNativeTask', $all).Invoke($null, $a) -and $a[1] -eq 31100 -and $a[2] -eq 'Tester1' -and -not $dialogType.GetMethod('TryDecodeNativeAnswer', $all).Invoke($null, $b))
$named = $game.GetType('Albetros.Game.Managers.GuildManager', $true).GetMethod('NameAllowed', $all)
Check 'names of guilds' ((@('Abc', 'My~Guild', 'Classic-Evo.2') | Where-Object { $named.Invoke($null, [object[]]@("$_")) }).Count -eq 3 -and -not (@('ab', 'My Guild', 'SYSTEM', 'abcdefghijklmnop', "Abc`n", "a'b") | Where-Object { $named.Invoke($null, [object[]]@("$_")) }))

function Pay-Guild([long]$credit, [uint32]$left) {
    $db = New-Object FakeDb; $db.Used = 0; $pay = $payType.GetConstructors($all)[0].Invoke([object[]]@([uint32]500, [uint32]1000, $left, [uint32]1000, $null))
    $write = $dbType.GetMethod('WriteGuildPayment', $all); $work = [Action[Data.IDbCommand]] { param($c) [void]$write.Invoke($null, [object[]]@($c.PSObject.BaseObject, [uint32]10000043, 'Tester', 'MyGuild', $credit)) }.GetNewClosure()
    $r = $dbType.GetMethod('ExecuteWithPayment', $all).Invoke($null, [object[]]@($db.PSObject.BaseObject, [uint32]10000043, $pay.PSObject.BaseObject, $work, ([Func[bool]] { $true })))
    "$r/$($db.Done)/$((@($db.Log | Where-Object { $_ -match '^(INSERT INTO|UPDATE)' }) | ForEach-Object { ($_ -split ' ')[0..2] -join ' ' }) -join '+')" }
Check 'the silver and the line for the guild are one transaction, a line without a guild is used first' ((Pay-Guild 0 400) -eq 'Committed/True/INSERT INTO bugs+UPDATE Characters SET' -and (Pay-Guild 7 500) -eq 'Committed/True/UPDATE bugs SET')

$giftType = $game.GetType('Albetros.Game.Database+GuildGift', $true); $gift = $giftType.GetMethod('Read', $all).Invoke($null, [object[]]@([long]9, [uint32]77, 'guild gift: 5;100;0;600;0;40;0'))
function Gift([string]$field) { $giftType.GetField($field, $all).GetValue($gift) }
Check 'a gift that did not arrive is read from the journal' ((Gift 'Guild') -eq 5 -and (Gift 'Before') -eq 100 -and (Gift 'After') -eq 600 -and (Gift 'SilverPart') -eq 40 -and $giftType.GetProperty('Text', $all).GetValue($gift, $null) -eq 'guild gift: 5;100;0;600;0;40;0' -and
    $null -eq $giftType.GetMethod('Read', $all).Invoke($null, [object[]]@([long]9, [uint32]77, 'guild gift: 5;x')))

# Clans: message 1312 and the rows of a new clan.
$clanWire = $game.GetType('Albetros.Game.Packet.ClanPacket', $true); $clanType = $game.GetType('Albetros.Game.Clan', $true); $clanMember = $game.GetType('Albetros.Game.ClanMember', $true); $clansType = $game.GetType('Albetros.Game.Clans', $true)
function Read-Clan([byte[]]$f) { $a = [object[]]@($f, 0, [uint32]0, [uint32]0, ''); if (-not $clanWire.GetMethod('TryDecode', $all).Invoke($null, $a)) { return 'no' }; "$($a[1])/$($a[2])/$($a[3])/$($a[4])" }
[byte[]]$giving = New-Object byte[] 88; $giving[0] = 80; [BitConverter]::GetBytes([uint16]1312).CopyTo($giving, 2); $giving[4] = 26; [BitConverter]::GetBytes([uint32]5000).CopyTo($giving, 8)
[byte[]]$answer1 = $giving.Clone(); $answer1[4] = 10; $answer1[16] = 1
$named1 = $clanWire.GetMethod('Strings', $all).Invoke($null, [object[]]@(22, [uint32]7, [string[]]@('Tester')))
[byte[]]$empty25 = $giving.Clone(); $empty25[4] = 25; [byte[]]$blank25 = $empty25.Clone(); $blank25[16] = 1
Check 'clan requests are read' ((Read-Clan $empty25) -eq 'no' -and (Read-Clan $blank25) -eq 'no' -and (Read-Clan $giving) -eq '26/5000/0/' -and (Read-Clan $answer1) -eq '10/5000/1/' -and (Read-Clan $named1) -like '22/7/*/Tester' -and (Read-Clan (New-Object byte[] 88)) -eq 'no')
$person = [Activator]::CreateInstance($clanMember, $true); foreach ($v in @('Uid', [uint32]77), @('Name', 'Tester'), @('Rank', [uint16]100), @('Level', [byte]120), @('Profession', [byte]15), @('Donation', [uint64]250000)) { (Find-Field $clanMember $v[0]).SetValue($person, $v[1]) }
$crew = [Array]::CreateInstance($clanMember, 1); $crew.SetValue($person.PSObject.BaseObject, 0)
[byte[]]$sheet = $clanWire.GetMethod('Members', $all).Invoke($null, [object[]]@([uint32]5, $crew, ([Func[uint32, bool]] { param($u) $u -eq 77 })))
Check 'the member list of a clan has 36 bytes for each' ($sheet.Length -eq 64 -and $sheet[16] -eq 1 -and [Text.Encoding]::ASCII.GetString($sheet, 20, 6) -eq 'Tester' -and $sheet[36] -eq 120 -and $sheet[40] -eq 100 -and $sheet[42] -eq 1 -and $sheet[44] -eq 15 -and [BitConverter]::ToUInt32($sheet, 52) -eq 250000)
$house = [Activator]::CreateInstance($clanType, $true); (Find-Field $clanType 'Id').SetValue($house, [uint32]5); (Find-Field $clanType 'Name').SetValue($house, 'MyClan'); (Find-Field $clanType 'Money').SetValue($house, [uint64]250000)
Check 'the twelve numbers of the own clan' ($clansType.GetMethod('Numbers', $all).Invoke($null, [object[]]@($house.PSObject.BaseObject, $person.PSObject.BaseObject)) -eq '5 0 0 250000 0 100 0 0 0 0 1 250000')
$houses = [Array]::CreateInstance($clanType, 1); $houses.SetValue($house.PSObject.BaseObject, 0); [byte[]]$allied = $clanWire.GetMethod('Relations', $all).Invoke($null, [object[]]@(16, [uint32]9, $houses))
Check 'allied clans have 56 bytes for each' ($allied.Length -eq 84 -and $allied[16] -eq 1 -and $allied[20] -eq 5 -and [Text.Encoding]::ASCII.GetString($allied, 24, 6) -eq 'MyClan' -and [Text.Encoding]::ASCII.GetString($allied, 60, 4) -eq 'None')
$db = New-Object FakeDb; [uint32]$born = $clansType.GetMethod('CreateRows', $all).Invoke($null, [object[]]@($db.CreateCommand(), [uint32]77, 'MyClan'))
Check 'a new clan and its leader are written together' ($born -eq 1 -and ((@($db.Log) | ForEach-Object { ($_ -split ' ')[0..2] -join ' ' }) -join '+') -eq 'INSERT INTO clan+SELECT LAST_INSERT_ID()+INSERT INTO clanmember')

function Clan-Asked([int]$action, [uint32]$clan, [uint32]$from, [uint32]$to, [uint32]$with = 6) { [bool]$clansType.GetMethod('Took', $all).Invoke($null, [object[]]@($action, $clan, $from, $to, $with)) }
[void]$clansType.GetMethod('Ask', $all).Invoke($null, [object[]]@(17, [uint32]5, [uint32]77, [uint32]78, [uint32]6))
Check 'a question is answered once, and only for its action and clan' (-not (Clan-Asked 9 5 77 78) -and -not (Clan-Asked 17 5 77 78 8) -and -not (Clan-Asked 17 6 77 78) -and -not (Clan-Asked 17 5 78 77) -and $clansType.GetMethod('Waits', $all).Invoke($null, [object[]]@(17, [uint32]5, [uint32]77, [uint32]78, [uint32]6)) -and (Clan-Asked 17 5 77 78) -and -not (Clan-Asked 17 5 77 78))

# The daily quest of the Demon Exterminators.
$demon = $game.GetType('Albetros.Game.DemonQuest', $true); $demonState = $game.GetType('Albetros.Game.DemonQuest+State', $true); $stages = $demon.GetField('Stages', $all).GetValue($null)
$wrong = 0; foreach ($s in $stages) { foreach ($k in $s) { if ($s.Count -ne 6 -or -not $demon.GetMethod('Names', $all).Invoke($null, [object[]]@([int]$k)) -or -not $demon.GetMethod('Counts', $all).Invoke($null, [object[]]@([int]$k, [uint32]$k))) { $wrong++ } } }
Check 'every stage has six kinds of monsters' ($wrong -eq 0 -and $stages.Count -eq 4 -and @($stages | ForEach-Object { $_ } | Select-Object -Unique).Count -eq 24 -and $demon.GetMethod('Counts', $all).Invoke($null, [object[]]@(55, [uint32]79)) -and -not $demon.GetMethod('Counts', $all).Invoke($null, [object[]]@(55, [uint32]7)))
$kept = $demonState.GetMethod('Read', $all).Invoke($null, [object[]]@([long]3, 'demon: 20261223;2;9;120;0')); $needs = $demon.GetMethod('Need', $all)
Check 'the count is read from the journal again' ($demonState.GetField('Count', $all).GetValue($kept) -eq 120 -and $demonState.GetProperty('Text', $all).GetValue($kept, $null) -eq 'demon: 20261223;2;9;120;0' -and $null -eq $demonState.GetMethod('Read', $all).Invoke($null, [object[]]@([long]3, 'demon: x')) -and
    ((1..4 | ForEach-Object { $needs.Invoke($null, [object[]]@($false, [int]$_)) }) -join ' ') -eq '200 400 600 800')

# Message 2076: artifacts and refineries.
$refineType = $game.GetType('Albetros.Game.Structures+ItemRefinery', $true); $typeType = $game.GetType('Albetros.Game.Structures+Itemtype', $true)
function Soul-Fits([uint32]$id, [uint16]$kind, [byte]$place, [uint32]$on) {
    $soul = [Activator]::CreateInstance($typeType); foreach ($v in @('Id', $id), @('Magic1', $kind), @('Magic2', $place), @('DragonSoulPhase', [uint32]1)) { $typeType.GetField($v[0]).SetValue($soul, $v[1]) }
    [bool]$refineType.GetMethod('ArtifactFits', $all).Invoke($null, [object[]]@($soul.PSObject.BaseObject, $on)) }
Check 'an artifact fits only its kind of item' ((Soul-Fits 800012 0 4 410339) -and -not (Soul-Fits 800012 0 4 510339) -and (Soul-Fits 800016 601 4 601339) -and -not (Soul-Fits 800016 601 4 410339) -and (Soul-Fits 824013 0 8 160249) -and
    (Soul-Fits 820001 118 1 118109) -and -not (Soul-Fits 820001 118 1 111109) -and -not (Soul-Fits 1088001 0 4 410339))
$fitsRefinery = $refineType.GetMethod('RefineryFits', $all)
Check 'a refinery fits only its part of the body' ($fitsRefinery.Invoke($null, [object[]]@([uint32]120, [uint32]120269)) -and -not $fitsRefinery.Invoke($null, [object[]]@([uint32]120, [uint32]121269)) -and $fitsRefinery.Invoke($null, [object[]]@([uint32]444, [uint32]410339)))
$refineWrite = $game.GetType('Albetros.Game.Database+RefineWrite', $true); $soulRow = [Activator]::CreateInstance($refineWrite, $true)
foreach ($v in @('Item', [uint32]5000001), @('Type', [uint32]800012), @('Level', [uint32]1), @('Time', [uint32]1800000000), @('Artifact', $true)) { (Find-Field $refineWrite $v[0]).SetValue($soulRow, $v[1]) }
$bonusRow = $refineWrite.GetProperty('Row', $all).GetValue($soulRow, $null); $bonus = [Activator]::CreateInstance($refineType); (Find-Field $refineType '_data').SetValue($bonus, $bonusRow); $bonusRow.Action = [Enum]::ToObject($bonusRow.Action.GetType(),2); $bonusRow.Type = 307; $bonusRow.Effect = 6
$during = $bonus.CriticalStrike; $bonusRow.Time = 1000000000
Check 'a refinery gives nothing after its time' ($during -eq 600 -and $bonus.CriticalStrike -eq 0 -and $refineType.GetMethod('EndsNow', $all).Invoke($bonus, @()) -and -not $refineType.GetMethod('EndsNow', $all).Invoke($bonus, @()))
$db = New-Object FakeDb; [void]$dbType.GetMethod('WriteRefine', $all).Invoke($null, [object[]]@($db.CreateCommand(), [uint32]77, $soulRow.PSObject.BaseObject))
Check 'the new artifact takes the place of the old one' (((@($db.Log) | ForEach-Object { ($_ -split ' ')[0..2] -join ' ' }) -join '+') -eq 'SELECT COUNT(*) FROM+DELETE FROM itemrefine+INSERT INTO itemrefine+SELECT LAST_INSERT_ID()')

# Teams: a question is answered once, by the one who was asked.
$teamClass = $game.GetType('Albetros.Game.TeamClass', $true); $teamAsk = $teamClass.GetMethod('Ask', $all); $teamTook = $teamClass.GetMethod('Took', $all); $teamWhat = $teamAsk.GetParameters()[0].ParameterType
$joinWish = [Enum]::ToObject($teamWhat, 1); $inviteWish = [Enum]::ToObject($teamWhat, 4); $teamOne = [Activator]::CreateInstance($teamClass).PSObject.BaseObject; $teamTwo = [Activator]::CreateInstance($teamClass).PSObject.BaseObject
function Team-Asks($what) { [void]$teamAsk.Invoke($null, [object[]]@($what, [uint32]77, [uint32]78, $teamOne)) }
function Team-Took($what, [uint32]$from, [uint32]$to, $team) { [bool]$teamTook.Invoke($null, [object[]]@($what, $from, $to, $team)) }
Team-Asks $joinWish
Check 'nobody joins a team without a question' (-not (Team-Took $joinWish 78 77 $teamOne) -and -not (Team-Took $inviteWish 77 78 $teamOne) -and -not (Team-Took $joinWish 77 78 $teamTwo) -and
    (Team-Took $joinWish 77 78 $teamOne) -and -not (Team-Took $joinWish 77 78 $teamOne))
Team-Asks $joinWish; [void]$teamClass.GetMethod('Forget', $all).Invoke($null, [object[]]@([uint32]77))
Check 'whoever leaves the game takes his questions along' (-not (Team-Took $joinWish 77 78 $teamOne))

# F60, cq_magictypeop time 2
function Alex-Rule([int]$times, [byte]$job, [byte]$level, [int]$used, [bool]$token) {
    $reborn.GetMethod('AlexRule', $all).Invoke($null, [object[]]@($times,$job,$level,$used,$token))
}
Check 'Alex requires one rebirth, 120 even for Water, final title, space and token' (
    (Alex-Rule 0 25 130 39 $true) -and (Alex-Rule 2 25 130 39 $true) -and (Alex-Rule 1 135 119 39 $true) -and
    (Alex-Rule 1 24 130 39 $true) -and (Alex-Rule 1 65 130 39 $true) -and (Alex-Rule 1 25 130 40 $true) -and
    (Alex-Rule 1 25 130 39 $false) -and -not (Alex-Rule 1 25 120 39 $true))
$tw = Plan-Rebirth 25 4 '1045:4 4060:3 1051:2 5100:0' 130 -Second
$wf = Plan-Rebirth 145 2 '1002:7 1000:5 1075:2 10309:1' 120 -Second
function Alex-Field($r, $field) { (Find-Field $r.GetType() $field).GetValue($r) }
Check 'Trojan Warrior Water at 15' ($reborn.GetField('NewLevel',$all).GetRawConstantValue() -eq 15 -and
    (Alex-Field $tw Count) -eq 2 -and (Alex-Field $tw NewJob) -eq 132 -and (Alex-Field $tw Points) -eq 152 -and
    (Ids $tw Removed) -eq '' -and (Ids $tw Reset) -eq '1045:4 4060:3' -and (Ids $tw Learned) -eq '9876')
Check 'Water Fire Archer at 15' ((Alex-Field $wf NewJob) -eq 41 -and (Alex-Field $wf Points) -eq 97 -and
    (Ids $wf Removed) -eq '1002:7 10309:1' -and (Ids $wf Reset) -eq '1000:5 1075:2' -and (Ids $wf Learned) -eq '9876')
$alexPlayer = New-Raw $playerType
$alexLoad = $playerType.GetMethod('LoadRebirth',$all)
foreach ($line in @((Alex-Field $trojan Entry), (Alex-Field $tw Entry))) { $alexLoad.Invoke($alexPlayer,[object[]]@($line)) }
$alexSkills = Alex-Field $alexPlayer rebornSkills
Check 'both lives survive login and a lower reset preserves the earlier rank' ((Alex-Field $alexPlayer FirstProfession) -eq 15 -and
    (Alex-Field $alexPlayer PreviousProfession) -eq 25 -and $alexSkills[[uint16]1045] -eq 9 -and $alexSkills[[uint16]4060] -eq 3)
$alexChange = $plan.GetMethod('ForRebirth',$all).Invoke($null,[object[]]@($wf.PSObject.BaseObject))
Check 'Alex commits token, new life, skills and journal together' ((Pay-Ball $alexChange $null $false 723701) -eq 'Committed/True/DELETE FROM+UPDATE Characters+DELETE FROM+DELETE FROM+UPDATE skills+UPDATE skills+INSERT INTO+INSERT INTO')

$floorMap = $game.GetType('Albetros.Game.Map', $true)
$floorReceipt = $game.GetType('Albetros.Game.Database+GroundEscrow', $true)
$floorNow = [DateTime]::UtcNow
$receipt17 = $floorReceipt.GetConstructors($all)[0].Invoke([object[]]@(
    [uint32]5000001, [uint32]1000001, [uint32]1000001, [uint16]50, [uint16]51,
    [uint32]0, $floorNow.Ticks, $floorNow.AddSeconds(50).Ticks))
foreach ($instance17 in @(1000001,1000002,700)) {
    $map17 = [Activator]::CreateInstance($floorMap,[object[]]@([uint32]$instance17,[uint32]700))
    $matches17 = $floorReceipt.GetMethod('MatchesMap',$all).Invoke($receipt17,[object[]]@($map17.PSObject.BaseObject))
    Check "F17 drop stays in its own instance (map 700, instance $instance17)" ($matches17 -eq ($instance17 -eq 1000001))
}
$bagReward12 = $game.GetType('Albetros.Game.Handler', $true).GetMethod('MoneyBagReward', $all)
$bagId12 = 723713
foreach ($silver12 in 300000,800000,1200000,1800000,5000000,20000000,25000000,80000000,100000000,300000000,500000000) {
    $limit12 = 1000000000 - $silver12
    $at12 = $bagReward12.Invoke($null,[object[]]@([uint32]$bagId12,[uint32]$limit12))
    $over12 = $bagReward12.Invoke($null,[object[]]@([uint32]$bagId12,[uint32]($limit12 + 1)))
    Check "F12 money bag $bagId12 pays up to the original limit" ($at12 -eq $silver12 -and $over12 -eq 0)
    $bagId12++
}
# F61. The two bytes following the action are unused.
$read61 = $playerType.GetMethod('ReadStones', $all)
$packet61 = [byte[]](28,0,14,4,1,0,255,255,77,0,0,0,3,0,0,0,11,0,0,0,11,0,0,0,12,0,0,0)
$arg61 = New-Object object[] 1
$arg61[0] = $packet61
Check '1038 ignores padding and repeats' (($read61.Invoke($null,$arg61) -join ',') -eq '11,12')
$packet61[12] = 4
Check '1038 rejects a short list' ($null -eq $read61.Invoke($null,$arg61))
$cost61 = $playerType.GetMethod('SolidifyCost',$all)
function Get-SolidifyCost([bool]$soul,[uint32]$level,[uint32]$old=0) { $cost61.Invoke($null,[object[]]@($soul,$level,$old)) }
Check '5987 artifact points' (((1..10 | ForEach-Object { Get-SolidifyCost $true $_ }) -join ',') -eq '10,30,60,100,150,200,300,400,600,800')
Check '5987 refinery points' (((1..10 | ForEach-Object { Get-SolidifyCost $false $_ }) -join ',') -eq '10,30,70,150,270,430,610,800,1000,1200')
Check 'credit permanent level with ten point minimum' ((Get-SolidifyCost $true 4 3) -eq 40 -and (Get-SolidifyCost $false 2 4) -eq 10)
$need61 = $playerType.GetMethod('StonesNeeded',$all)
$types61 = [uint32[]](723694,723695,723694)
$payment61 = [object[]]@(150,$types61,0)
Check 'short payment takes nothing' ($need61.Invoke($null,$payment61) -eq 0)
Check 'F28 two small stones and one big leave 30 points unpaid' ($payment61[2] -eq 30)
$payment61[0] = 100
Check 'stop at the first sufficient stone' ($need61.Invoke($null,$payment61) -eq 2 -and $payment61[2] -eq 0)
$gear61 = New-Raw $game.GetType('Albetros.Game.Structures+ItemInfo',$true)
$load61 = $dbType.GetMethod('LoadEffect',$all)
$row61 = $refineWrite.GetProperty('Row',$all).GetValue($soulRow,$null)
$row61.Action = [Enum]::ToObject($row61.Action.GetType(),3)
$row61.Time = 0
$row61.Type = 307
$row61.Effect = 6
[void]$load61.Invoke($null,[object[]]@($gear61.PSObject.BaseObject,$row61.PSObject.BaseObject))
Check 'login restores permanent refinery' ($gear61.RefineryData.CriticalStrike -eq 600)
$temp61 = $refineWrite.GetProperty('Row',$all).GetValue($soulRow,$null)
$temp61.Action = [Enum]::ToObject($temp61.Action.GetType(),2)
$temp61.Type = 307
$temp61.Effect = 8
$temp61.Time = [uint32]([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() + 600)
[void]$load61.Invoke($null,[object[]]@($gear61.PSObject.BaseObject,$temp61.PSObject.BaseObject))
Check 'temporary bonus alone applies' ($gear61.RefineryData.CriticalStrike -eq 800)
# Avoid the live artifact type cache in this packet fixture.
foreach ($kind61 in 8,6) {
    $art61 = $refineWrite.GetProperty('Row',$all).GetValue($soulRow,$null)
    $art61.Action = [Enum]::ToObject($art61.Action.GetType(),$kind61)
    $art61.Time = if ($kind61 -eq 8) { 0 } else { $temp61.Time }
    $effect61 = [Activator]::CreateInstance($refineType)
    (Find-Field $refineType '_data').SetValue($effect61,$art61)
    $gear61.ArtifactData = $effect61
}
$info61 = $game.GetType('Albetros.Game.Packet.RefineryInfoPacket',$true)
$create61 = $info61.GetMethod('Create',[type[]]@($gear61.GetType()))
function Get-Effects61 {
    $value61 = $create61.Invoke($null,[object[]]@($gear61.PSObject.BaseObject))
    return ,$info61.GetMethod('op_Implicit',$all).Invoke($null,[object[]]@($value61))
}
$wire61 = Get-Effects61
Check '2077 permanent first for each kind' ($wire61.Length -eq 144 -and [BitConverter]::ToUInt16($wire61,2) -eq 2077 -and [BitConverter]::ToInt32($wire61,4) -eq 4 -and ((0..3 | ForEach-Object { [BitConverter]::ToUInt32($wire61,(12+32*$_)) }) -join ',') -eq '3,2,8,6')
Check '2077 only permanent times zero' ([BitConverter]::ToUInt32($wire61,32) -eq 0 -and [BitConverter]::ToUInt32($wire61,96) -eq 0 -and [BitConverter]::ToUInt32($wire61,64) -gt 0 -and [BitConverter]::ToUInt32($wire61,128) -gt 0)
$art61.Time = 1
$temp61.Time = 1
$wire61 = Get-Effects61
Check '2077 after expiry sends each permanent once' ([BitConverter]::ToInt32($wire61,4) -eq 2 -and [BitConverter]::ToUInt32($wire61,12) -eq 3 -and [BitConverter]::ToUInt32($wire61,44) -eq 8)
(Find-Field $refineWrite 'SourceId').SetValue($soulRow,[uint32]42)
foreach ($isSoul61 in $true,$false) {
    (Find-Field $refineWrite 'Artifact').SetValue($soulRow,$isSoul61)
    $db61 = New-Object FakeDb; $cmd61 = $db61.CreateCommand()
    [void]$dbType.GetMethod('WriteRefine',$all).Invoke($null,[object[]]@($cmd61,[uint32]77,$soulRow.PSObject.BaseObject))
    $pair61 = if ($isSoul61) { 8,6 } else { 3,2 }
    # FakeDb logs parameter names. Resolve the numeric bindings in this UPDATE only.
    $update61 = [regex]::Replace($db61.Log[2], '@w[0-9]+', {
        param($match61)
        $binding61 = $cmd61.Parameters[[int]$match61.Value.Substring(2)]
        if ($binding61.ParameterName -ne $match61.Value) { throw 'Unexpected solidify parameter' }
        return [string]$binding61.Value
    })
    Check "solidify action $($pair61[0]) clears time on selected live row" ($update61 -like "UPDATE itemrefine SET action=$($pair61[0]),time=0 WHERE item_id=5000001 AND id=42 AND action=$($pair61[1]) AND time>* AND type=800012 AND level=1")
}
Check 'expiry restores permanent bonus' ($gear61.RefineryData.CriticalStrike -eq 600)
# F12. Fail the timer readback after the debit and require explicit rollback.
function Test-Reward12([bool]$reject, [string]$kind12 = 'timer') {
    $db = New-Object FakeDb
    $db.ItemRow = 5000002
    $type12 = @{timer=723017; xp=723700; scroll=1060021; stack=1060021; skill=723700}[$kind12]
    $source = Item 5000002 $type12 0 $false $false $false
    $next12 = $null
    if ($kind12 -eq 'stack') {
        $amount12 = $itemType.GetMember('Amount', $all)[0]
        if ($amount12 -is [Reflection.PropertyInfo]) { $amount12.SetValue($source,[uint16]2,$null) } else { $amount12.SetValue($source,[uint16]2) }
        $db.StackAmount = 2
        $next12 = [uint16]1
    }
    $write = $writeType.GetConstructors($all)[0].Invoke([object[]]@($source.PSObject.BaseObject, [uint16]$source.Amount, $next12, $false, $null, [uint16]0, ($kind12 -in 'scroll','stack')))
    $writes = [Array]::CreateInstance($writeType, 1)
    $writes.SetValue($write, 0)
    $rows = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'
    $rows.Add([uint32]5000002, [uint16]$source.Amount)
    $args12 = New-Object object[] 9
    $args12[0] = $db.PSObject.BaseObject
    $args12[1] = [uint32]10000043
    $args12[2] = $rows.PSObject.BaseObject
    $args12[3] = $writes
    $args12[4] = [Func[bool]] { $true }
    if ($kind12 -in 'scroll','stack') {
        $args12[7] = $service.GetMethod('Scroll',$all).Invoke($null,[object[]]@([uint32]1000,[uint16]495,[uint16]649,[uint32]1002,[uint32]$type12))
        if ($reject) { $db.RejectRead = 'AND Map=@map AND PreviousMap=@previous' }
    } else {
        $column12 = $null
        $level12 = [byte]120
        if ($kind12 -eq 'timer') { $column12 = 'ExpTimeExpires'; $db.RejectTimer = $reject }
        if ($kind12 -eq 'xp') { $level12 = [byte]90 }
        $change12 = $plan.GetMethod('ForItem',$all).Invoke($null,[object[]]@([byte]15,$level12,$null,$column12,'2026-12-23 10:00:00',$null,$null))
        if ($kind12 -eq 'xp') {
            $field12 = Find-Field $plan 'ExperienceReward'
            $xp12 = [Activator]::CreateInstance($field12.FieldType,$true)
            (Find-Field $field12.FieldType 'Level').SetValue($xp12,[byte]91)
            (Find-Field $field12.FieldType 'Virtue').SetValue($xp12,[uint32]2250)
            (Find-Field $field12.FieldType 'Awards').GetValue($xp12).Add([uint32]2250)
            $field12.SetValue($change12,$xp12.PSObject.BaseObject)
            $db.RejectVirtue = $reject
        } elseif ($kind12 -eq 'skill') {
            $field12 = Find-Field $plan 'Rewards'
            $list12 = [Activator]::CreateInstance($field12.FieldType)
            $list12.Add((Progress-Plan 1000 $false))
            $field12.SetValue($change12,$list12.PSObject.BaseObject)
            if ($reject) { $db.RejectRead = 'AND Level=@rank AND Exp=@exp' }
        }
        $args12[8] = $change12.PSObject.BaseObject
    }
    $result12 = $dbType.GetMethod('ExecuteInventoryTransaction', $all).Invoke($null, $args12)
    $sequence12 = ($db.Log | Where-Object { $_ -match '^(DELETE FROM Items|UPDATE Items SET Amount|UPDATE skills SET Level|UPDATE Characters SET (ExpTimeExpires|Level|VirtuePoints|Map))' } | ForEach-Object { ($_ -split ' ')[0] }) -join '+'
    "$result12/$($db.Done)/$($db.RolledBack)/$sequence12"
}
Check 'F12 the potion and timer commit together' ((Test-Reward12 $false) -eq 'Committed/True/False/DELETE+UPDATE')
Check 'F12 failed timer readback rolls back the potion debit' ((Test-Reward12 $true) -eq 'Rejected/False/True/DELETE+UPDATE')
foreach ($kind12 in 'xp','scroll','stack','skill') {
    $order12 = @{xp='DELETE+UPDATE+UPDATE'; scroll='DELETE+UPDATE'; stack='UPDATE+UPDATE'; skill='DELETE+UPDATE'}[$kind12]
    Check "F12 $kind12 commits with consumption" ((Test-Reward12 $false $kind12) -eq "Committed/True/False/$order12")
    Check "F12 $kind12 failure rolls back consumption" ((Test-Reward12 $true $kind12) -eq "Rejected/False/True/$order12")
}
# F62: the bonus of plus for the item kinds that only the client knows; the database comes first.
$folder62 = Join-Path (Split-Path $game.Location) 'Misc'
[string[]]$lines62 = [IO.File]::ReadAllLines("$folder62\Client5987ItemAdditions.txt")
$plus62 = $game.GetType('Albetros.Game.Structures+ItemAddition', $true)
$find62 = $plus62.GetMethods($all) | Where-Object { $_.Name -eq 'Find' -and $_.GetParameters().Count -eq 3 }
$rowType62 = $find62.ReturnType; $source62 = $find62.GetParameters()[2].ParameterType
$load62 = $plus62.GetMethod('LoadClientRows', $all); $unread62 = $load62.Invoke($null, [object[]]@(, $lines62))
$none62 = { param($type, $level) $null } -as $source62
function Plus62([uint32]$type, [byte]$level, $database = $none62) {
    $r62 = $find62.Invoke($null, [object[]]@($type, $level, $database.PSObject.BaseObject))
    if ($null -eq $r62) { return 'none' }
    (@('Life', 'AttackMax', 'AttackMin', 'Defense', 'MagicAttack', 'MagicDefense', 'Agility', 'Dodge') | ForEach-Object { $rowType62.GetProperty($_).GetValue($r62, $null) }) -join ' '
}
Check 'F62 every plus row of the client is read' ($unread62 -eq 0 -and $lines62.Count -eq 3960)
Check 'F62 plus on the newer kinds gives the bonus of the client' ((Plus62 138009 9) -eq '0 0 0 22 0 15 0 0' -and (Plus62 611039 9) -eq '0 29 29 0 0 0 14 0' -and (Plus62 613339 1) -eq '201 46 46 0 0 39 0 0')
Check 'F62 no plus, an unknown level and other kinds give nothing' ((Plus62 138009 0) -eq 'none' -and (Plus62 138009 13) -eq 'none' -and (Plus62 130009 9) -eq 'none')
$script:row62 = [Activator]::CreateInstance($rowType62); $rowType62.GetProperty('Defense').SetValue($script:row62, [int16]77, $null)
$own62 = { param($type, $level) $script:row62 } -as $source62
Check 'F62 a row of the database wins' ((Plus62 138009 9 $own62) -eq '0 0 0 77 0 0 0 0')
# Every item of these kinds has a row for +1 to +12, so composing never stops at a missing one.
$kinds62 = @([IO.File]::ReadAllLines("$folder62\Client5987Itemtypes.txt") | Where-Object { $_ -match '^(138|139|144|145|148|611|612|613|617)\d{3}@@' } | ForEach-Object { $_.Substring(0, 5) } | Sort-Object -Unique)
$missing62 = @(foreach ($kind62 in $kinds62) { foreach ($level62 in 1..12) { if ((Plus62 ([uint32]"${kind62}0") $level62) -eq 'none') { "$kind62/$level62" } } })
Check "F62 every newer item can get plus ($($missing62 -join ' '))" ($kinds62.Count -eq 330 -and $missing62.Count -eq 0)
[string[]]$broken62 = '138000 9 0 0 0 22 0 15 0', '138000 9 0 0 0 -22 0 15 0 0', '138000 9 0 0 0 40000 0 15 0 0'
$bad62 = $load62.Invoke($null, [object[]]@(, $broken62))
Check 'F62 a broken row is counted and not used' ($bad62 -eq 3 -and (Plus62 138009 9) -eq 'none')
# F11: what a boss drops, with as many souls (90, five of them for level 130) and refineries (75) as the database has.
$monster11 = $game.GetType('Albetros.Game.Monster', $true); $drops11 = $monster11.GetMethod('BossDrops', $all); $any11 = $monster11.GetMethod('AnyOf', $all)
$types11 = $kernel.GetField('Itemtypes', $all).GetValue($null); $types11.Clear()
function Add-Type11([uint32]$id, [byte]$level) {
    $t = [Activator]::CreateInstance($typeType); $need = $typeType.GetField('Requirements', $all); $r = $need.GetValue($t)
    $r.GetType().GetField('Level', $all).SetValue($r, $level); $need.SetValue($t, $r); $typeType.GetField('Id', $all).SetValue($t, $id); $types11.Add($id, $t)
}
# Not $n: it is a [byte[]] variable since the player frame above, and a loop would turn each number into bytes.
foreach ($row11 in 0..89) { Add-Type11 ([uint32](800000 + $row11)) $(if ($row11 -lt 5) { 130 } else { 120 }) }
foreach ($row11 in 0..74) { Add-Type11 ([uint32](721350 + $row11)) 0 }
Add-Type11 721349 0; Add-Type11 721500 0; Add-Type11 800613 0
$souls11 = $drops11.Invoke($null, [object[]]@([uint32]800000, [uint32]800612, 131)); $fewer11 = $drops11.Invoke($null, [object[]]@([uint32]800000, [uint32]800612, 130))
$low11 = $drops11.Invoke($null, [object[]]@([uint32]800000, [uint32]800612, 20)); $stones11 = $drops11.Invoke($null, [object[]]@([uint32]721350, [uint32]721499, [int]::MaxValue))
Check 'F11 a boss drops only souls near its level and every refinery' ($souls11.Length -eq 90 -and $fewer11.Length -eq 85 -and $low11.Length -eq 0 -and $stones11.Length -eq 75)
$seen11 = @{}; $broken11 = 0
foreach ($row11 in 1..3000) { try { $seen11[[uint32]$any11.Invoke($null, [object[]]@(, $stones11.PSObject.BaseObject))] = 1 } catch { $broken11++ } }
Check 'F11 the refinery of a boss always comes from the list of refineries, and each can come' ($broken11 -eq 0 -and $seen11.Count -eq 75 -and -not @($seen11.Keys | Where-Object { $stones11 -notcontains $_ }))
# F11: what a melee hit pays. InteractPacket.Damage is only the low 16 bits of the hit, so the melee code must not read it.
$melee11 = $game.GetType('Albetros.Game.AttackProcessor', $true).GetMethod('ProcessMeleeAttack', $all)
$experience11 = $game.GetType('Albetros.Game.Calculations.Experience', $true).GetMethod('GiveExp', $all)
$code11 = [BitConverter]::ToString($melee11.GetMethodBody().GetILAsByteArray())
function Calls11($method) { $code11.Contains('28-' + [BitConverter]::ToString([BitConverter]::GetBytes([int]$method.MetadataToken))) }
$cut11 = $game.GetType('Albetros.Game.Packet.InteractPacket', $true).GetMethod('get_Damage', $all)
Check 'F11 a melee hit pays for its whole damage, not for 16 bits of it' ((Calls11 $experience11) -and -not (Calls11 $cut11))
$beast11 = New-Raw $monster11; $hunter11 = New-Raw $playerType; Set-Field $hunter11 '_level' ([byte]100)
Set-Field $beast11 'BaseMonster' ([Activator]::CreateInstance((Find-Field $monster11 'BaseMonster').FieldType, [object[]]@([uint32]1, [uint32]200000, [byte]100, 'Beast')))
function Pays11([uint32]$life, [uint32]$hit) { Set-Field $beast11 '_health' $life; [uint64]$experience11.Invoke($null, [object[]]@($beast11.PSObject.BaseObject, $hunter11.PSObject.BaseObject, $hit)) }
Check 'F11 a hit above 65535 gives its experience, but never more than the life that was left' ((Pays11 200000 65536) -eq 65536 -and (Pays11 200000 70000) -eq 70000 -and (Pays11 500 70000) -eq 500)
# F11: the worker has forgotten this monster (its hunter stands outside the view of the monster); the kill must bring it back once.
$active11 = $kernel.GetField('ActiveMonsters', $all).GetValue($null); $active11.Clear(); $kill11 = $monster11.GetMethod('Kill', $all)
function Kill11 { Set-Field $beast11 'RespawnRate' 30; [void]$kill11.Invoke($beast11.PSObject.BaseObject, [object[]]@($null)) }
Kill11; $first11 = $active11.Count
$back11 = (Find-Field $monster11 'ReadytoBeRevived').GetValue($beast11)
Check 'F11 a monster killed from outside its view is taken away and comes back' ($first11 -eq 1 -and [object]::ReferenceEquals($active11[0], $beast11.PSObject.BaseObject) -and (Find-Field $monster11 'Removed').GetValue($beast11) -and $back11 -gt [DateTime]::Now.AddSeconds(25))
Kill11
Check 'F11 a monster that the worker still knows is not listed twice' ($active11.Count -eq 1)
$active11.Clear()
$pile11 = $monster11.GetMethod('SilverPileKind', $all)
foreach ($case11 in @(@(50,1090000), @(51,1090010), @(100,1090010), @(101,1090020),
                       @(1000,1090020), @(1001,1091000), @(5000,1091000), @(5001,1091010),
                       @(10000,1091010), @(10001,1091020), @(100000,1091020))) {
    $amount11 = [uint32]$case11[0]
    Check "F11 Albetros pile for $amount11 silver" ($pile11.Invoke($null, [object[]]@($amount11)) -eq $case11[1])
}
$gem11 = $monster11.GetMethod('GemDropKind', $all)
foreach ($normal11 in 700001,700011,700021,700031,700041,700051,700061,700071) {
    $wrong11 = 0
    foreach ($roll11 in 0..98) {
        $expected11 = if ($roll11 -eq 1) { $normal11 + 1 } else { $normal11 }
        if ($gem11.Invoke($null, [object[]]@([uint32]$normal11, $roll11)) -ne $expected11) { $wrong11++ }
    }
    Check "F11 only roll 1 refines gem $normal11" ($wrong11 -eq 0)
}
$source11 = [IO.File]::ReadAllText("$PSScriptRoot\..\src\ClassicEvolution.NativeBaseline\Game\Objects\Monster.cs")
$section11 = [regex]::Match($source11, '(?s)#region DropPlusStone(.*?)#region DropMeteor')
Check 'F11 missing plus stone ends drops before Meteor' ($section11.Success -and $section11.Value -match 'if\s*\(!Kernel\.Itemtypes\.ContainsKey\(dropid\)\)\s*\{[^{}]*\breturn\s*;\s*\}')
$stone11 = $monster11.GetMethod('PlusStoneKind', $all)
foreach ($step11 in 0,1,2,3,4,7) {
    Check "F11 plus stone after $step11 increments" ($stone11.Invoke($null, [object[]]@($step11)) -eq (730001 + $step11))
}
foreach ($drop11 in @(
    @{Name='Meteor'; Chance='.8'; Kind=1088001; Counter='MetsDropped'}
    @{Name='DragonBall'; Chance='.09'; Kind=1088000; Counter='DbsDropped'}
)) {
    $body11 = [regex]::Match($source11, "(?s)#region Drop$($drop11.Name)\s+(.*?)#endregion").Groups[1].Value
    $compact11 = $body11 -replace '//[^\r\n]*', '' -replace '\s+', ''
    Check "F11 $($drop11.Name) independent roll" ($compact11.StartsWith("if(Calculations.Damage.PercentSuccess($($drop11.Chance))){"))
    Check "F11 $($drop11.Name) valid tile before counting" ($compact11.Contains("if(Calculations.Movement.ItemCheck(Map,dropLoc)){Kernel.$($drop11.Counter)++;"))
    Check "F11 $($drop11.Name) ground kind and owner" ($compact11.Contains("newGroundItem(newStructures.ItemInfo($($drop11.Kind)),(ushort)dropLoc.X,(ushort)dropLoc.Y,(Map)Map,killerisPlayer?killer.UID:0);SendToScreen(Packet.GroundItem.Create(gi,1),false);"))
}
$rules11 = [regex]::Match($source11, '(?s)#region Drop ItemTypes(.*?)#endregion').Groups[1].Value -replace '\s+', ''
Check 'F11 configured boss drops allow a five level gap' ($rules11.Contains('if(!Boss||Level+5>=role.Level)foreach(Structures.DropRuleiinBaseMonster.DropRules)'))
Check 'F11 repeat each rule with a fresh tile per success' ($rules11.Contains('while(Calculations.Damage.PercentSuccess(i.Chance)){PointdropLoc=Calculations.Movement.FindItemLoc(this);if(Calculations.Movement.ItemCheck(Map,dropLoc)){'))
Check 'F11 configured loot kind and owner, stop on invalid tile' ($rules11.Contains('newGroundItem(newStructures.ItemInfo(i.ItemID),(ushort)dropLoc.X,(ushort)dropLoc.Y,(Map)Map,killerisPlayer?killer.UID:0);SendToScreen(Packet.GroundItem.Create(gi,1),false);}elsebreak;'))
# Build-Original Monster.cs 172-192
$normal11 = [regex]::Match($source11, '(?s)#region Normal Drops(.*?)#endregion').Groups[1].Value -replace '\s+', ''
Check 'F11 normal loot rerolls count and stops on failed generation' ($normal11.StartsWith('for(inti=0;i<Calculations.Items.ProgressiveCount(4,10);i++){Structures.ItemInfodrop;if(Calculations.Items.GenerateItemDrop(this,outdrop)){') -and $normal11.EndsWith('}elsebreak;}'))
Check 'F11 normal loot counts super elite and plus before placement' ($normal11.Contains('if(drop.StaticID%10==9)Kernel.SupersDropped++;if(drop.StaticID%10==8)Kernel.ElitesDropped++;if(drop.Plus>0)Kernel.PlusItemsDropped++;PointdropLoc=Calculations.Movement.FindItemLoc(this);'))
Check 'F11 normal loot stops on invalid tile and preserves item and owner' ($normal11.Contains('if(!Calculations.Movement.ItemCheck(Map,dropLoc))break;GroundItemgi=newGroundItem(drop,(ushort)dropLoc.X,(ushort)dropLoc.Y,(Map)Map,killerisPlayer?killer.UID:0);SendToScreen(Packet.GroundItem.Create(gi,1),false);'))
# Build-Original Calculations/Items.cs 59-72
$itemsSource11 = [IO.File]::ReadAllText("$PSScriptRoot\..\src\ClassicEvolution.NativeBaseline\Game\Calculations\Items.cs") -replace '\s+', ''
Check 'F11 generated quality starts at five and rolls 21 percent up to nine' ($itemsSource11.Contains('bytequality=(byte)ProgressiveCount(5,9,21);') -and $itemsSource11.Contains('publicstaticintProgressiveCount(intMinValue,intMaxValue,doublePercentPerIncrement){while(PercentPerIncrement*1000>Kernel.RandomNext(100000)){if(MinValue>=MaxValue)break;MinValue++;}returnMinValue;}'))
$qualityRoll11 = $game.GetType('Albetros.Game.Calculations.Items', $true).GetMethod('ProgressiveCount', [type[]]@([int],[int],[double]))
Check 'F11 failed quality roll keeps base grade' ($qualityRoll11.Invoke($null, [object[]]@(5,9,0.0)) -eq 5)
Check 'F11 guaranteed quality rolls stop at super' ($qualityRoll11.Invoke($null, [object[]]@(5,9,100.0)) -eq 9)
# Build-Original Calculations/Items.cs 70-116, with the local closed-class filter.
Check 'F11 invalid loot rolls a fresh grade and kind for up to five attempts' ($itemsSource11.Contains('intloop=0;TOP:{bytequality=(byte)ProgressiveCount(5,9,21);ushortlevel=0;ushorttype=0;intrand=Kernel.RandomNext(0,1200);') -and $itemsSource11.Contains('uintfinalUID=(uint)(type*1000+level*10+quality);Item=null;if(!Kernel.Itemtypes.ContainsKey(finalUID)||Structures.ClosedClasses.Item(finalUID)){loop++;if(loop<5)gotoTOP;returnfalse;}Item=newStructures.ItemInfo(finalUID);'))
# Build-Original Calculations/Items.cs 134-148. The 25 percent roll applies only to two-handers.
Check 'F11 weapon drops roll a second socket only after the first' ($itemsSource11.Contains('if(OneHanderType.Contains(type)||TwoHanderType.Contains(type)&&Damage.PercentSuccess(25)){Item.Gem1=255;if(Damage.PercentSuccess(10))Item.Gem2=255;}'))
Check 'F11 blessing rolls independently after sockets with original grade thresholds' ($itemsSource11.Contains('Item.Gem2=255;}if(Damage.PercentSuccess(4)){intblessSeed=Kernel.RandomNext(100);if(blessSeed<70)Item.Bless=1;elseif(blessSeed>=70&&blessSeed<85)Item.Bless=3;elseItem.Bless=5;}}returntrue;'))
# Build-Original Calculations/Items.cs 24-30,117. The two-argument overload ignores MaxValue.
Check 'F11 normal gear starts at plus zero and repeats the four percent roll' ($itemsSource11.Contains('Item=newStructures.ItemInfo(finalUID);Item.Plus=(byte)ProgressiveCount(5,4);') -and $itemsSource11.Contains('publicstaticintProgressiveCount(intMaxValue,doublePercentPerIncrement){varresult=0;while(PercentPerIncrement*1000>Kernel.RandomNext(100000))result++;returnresult;}'))
$plusRoll11 = $game.GetType('Albetros.Game.Calculations.Items', $true).GetMethod('ProgressiveCount', [type[]]@([int],[double]))
Check 'F11 failed first enhancement roll leaves gear unenhanced' ($plusRoll11.Invoke($null, [object[]]@(5,0.0)) -eq 0)
# Build-Original Calculations/Items.cs, GenerateItemDrop. Boots occupy the first 20 rolls.
Check 'F11 boots use type 160 and the original monster level range capped at 24' ($itemsSource11.Contains('publicstaticintBootsMaxLevel=24;') -and $itemsSource11.Contains('intrand=Kernel.RandomNext(0,1200);if(rand>=0&&rand<20){level=(ushort)Kernel.RandomNext(Killed.BaseMonster.Level/15,Math.Min(BootsMaxLevel,(Killed.BaseMonster.Level/6)+1));type=160;}elseif(rand>=20&&rand<50)'))
# F63: the whisper window (1015 action 26) and the donation for nobility (2064) as the client sends them.
function Ask-Whisper([string]$name, [int]$action = 26, [int]$said = -1) {
    [byte[]]$f = New-Object byte[] (25 + $name.Length); [BitConverter]::GetBytes([uint16](17 + $name.Length)).CopyTo($f, 0); [BitConverter]::GetBytes([uint16]1015).CopyTo($f, 2)
    $f[12] = $action; $f[13] = 1; $f[14] = $(if ($said -ge 0) { $said } else { $name.Length }); [Text.Encoding]::ASCII.GetBytes($name).CopyTo($f, 15)
    $a = [object[]]@($f, $null); if ($strings63.GetMethod('TryDecodeNativeWhisper', $all).Invoke($null, $a)) { $a[1] } else { 'refused' }
}
$strings63 = $game.GetType('Albetros.Game.Packet.StringPacket', $true); $nobility63 = $game.GetType('Albetros.Game.Packet.Nobility2Packet', $true); $manager63 = $game.GetType('Albetros.Game.Managers.NobilityManager', $true)
Check 'F63 the whisper window asks by name' ((Ask-Whisper 'Tester') -eq 'Tester' -and (Ask-Whisper 'Tester' 16) -eq 'refused' -and (Ask-Whisper 'Tester' 26 12) -eq 'refused' -and (Ask-Whisper 'Tester' 26 0) -eq 'refused')
$details63 = $strings63.GetMethod('WhisperDetails', $all)
Check 'F63 the whisper window gets the eight original fields' ($details63.Invoke($null, [object[]]@([uint32]1000002, [uint32]130, 210, 'MyGuild', 'MyClan', 'Ana', [uint32]9, [uint32]2012002)) -eq '1000002 130 210 #MyGuild #MyClan Ana 9 2' -and
    $details63.Invoke($null, [object[]]@([uint32]1000002, [uint32]15, 15, '', '', '', [uint32]0, [uint32]11003)) -eq '1000002 15 15 #None #None None 0 1')
function Ask-Nobility([int]$action, [long]$data, [uint32]$mode = 0, [int]$body = 124) {
    [byte[]]$f = New-Object byte[] ($body + 8); [BitConverter]::GetBytes([uint16]$body).CopyTo($f, 0); [BitConverter]::GetBytes([uint16]2064).CopyTo($f, 2); $f[4] = $action
    [BitConverter]::GetBytes($data).CopyTo($f, 8); if ($body -ge 108) { [BitConverter]::GetBytes($mode).CopyTo($f, 104) }
    $a = [object[]]@($f, $null); if (-not $nobility63.GetMethod('TryDecodeNative', $all).Invoke($null, $a)) { return 'refused' }
    "$([int]$a[1].Action)/$($a[1].Data1)/$($a[1].Unknown16)"
}
Check 'F63 a donation carries its amount at 8 and silver or CPs at 104' ((Ask-Nobility 1 3000000) -eq '1/3000000/0' -and (Ask-Nobility 1 3000000 1) -eq '1/3000000/1' -and (Ask-Nobility 2 4) -eq '2/4/0' -and
    (Ask-Nobility 1 -5) -eq 'refused' -and (Ask-Nobility 1 3000000 0 32) -eq 'refused' -and (Ask-Nobility 3 1) -eq 'refused')
function Refuse-Gift([byte]$level, [uint32]$money, [long]$amount, [bool]$cp = $false) { [string]$manager63.GetMethod('NativeRefusal', $all).Invoke($null, [object[]]@($level, $money, $amount, $cp)) }
Check 'F63 the original limits of a donation' ((Refuse-Gift 70 3000000 3000000) -eq '' -and (Refuse-Gift 69 9000000 3000000) -match 'level 70' -and (Refuse-Gift 70 9000000 2999999) -match 'smallest' -and
    (Refuse-Gift 70 2999999 3000000) -match 'enough' -and (Refuse-Gift 70 9000000 4297967296) -match 'enough' -and (Refuse-Gift 70 9000000 3000000 $true) -match 'ConquerPoints')
$db63 = New-Object FakeDb; $pay63 = $payType.GetConstructors($all)[0].Invoke([object[]]@([uint32]500, [uint32]1000, [uint32]400, [uint32]1000, $null)); $write63 = $dbType.GetMethod('WriteNobilityDonation', $all)
$work63 = [Action[Data.IDbCommand]] { param($c) [void]$write63.Invoke($null, [object[]]@($c.PSObject.BaseObject, [uint32]10000043, [long]0, [long]100)) }
$paid63 = $dbType.GetMethod('ExecuteWithPayment', $all).Invoke($null, [object[]]@($db63.PSObject.BaseObject, [uint32]10000043, $pay63.PSObject.BaseObject, $work63, ([Func[bool]] { $true })))
Check 'F63 the silver and the donation are one transaction' ("$paid63" -eq 'Committed' -and $db63.Done -and @($db63.Log | Where-Object { $_ -like 'UPDATE Characters SET Donation=* AND Donation=*' }).Count -eq 1 -and @($db63.Log | Where-Object { $_ -like 'UPDATE Characters SET*Money=*' }).Count -eq 1)
# S1: the server program for the owner. The window is made but not shown, and nothing is started.
Add-Type -AssemblyName System.Windows.Forms
$server1 = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\ClassicEvolution.Server.exe" | Resolve-Path).Path)
$program1 = $server1.GetType('Program', $true); $window1 = $server1.GetType('ServerWindow', $true).GetMethod('Create', $all).Invoke($null, @())
try { $buttons1 = @($window1.Controls | Where-Object { $_ -is [Windows.Forms.Button] } | ForEach-Object { $_.Text }); $on1 = @($window1.Controls | Where-Object { $_ -is [Windows.Forms.Button] -and $_.Enabled } | ForEach-Object { $_.Text }) } finally { $window1.Dispose() }
Check 'S1 the server window has Start, Stop, Restart and the log, and no Play' (($buttons1 -join ',') -eq 'Start Server,Stop Server,Restart Server,Open log,Open update folder,Make update,Give out updates,Let players in,Test with bots,Test with the game' -and -not $server1.GetType('Launcher'))
Check 'S1 without a running server only Start can be pressed' ($on1 -contains 'Start Server' -and $on1 -notcontains 'Stop Server' -and $on1 -notcontains 'Restart Server')
$state1 = $program1.GetMethod('ServerState', $all); $reason1 = $program1.GetMethod('FailureReason', $all)
Check 'S1 Login and Game are shown as stopped' ($state1.Invoke($null, [object[]]@('Game')) -eq 'stopped' -and $state1.Invoke($null, [object[]]@('Login')) -eq 'stopped')
Check 'S1 the reason of a failed start never shows the password' ($reason1.Invoke($null, [object[]]@((New-Object InvalidOperationException 'no abc123 here').PSObject.BaseObject, 'abc123', $false)) -eq 'no [redacted] here')
# S2: the launcher for the players. The window is made but not shown; no game is started and no server is asked.
function Read-Launcher([string]$name) {
    $dll = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Launcher\$name" | Resolve-Path).Path)
    $form = $dll.GetType('Launcher', $true).GetMethod('CreateWindow', $all).Invoke($null, @())
    try { $buttons = @($form.Controls | Where-Object { $_ -is [Windows.Forms.Button] }); $names = @($buttons | ForEach-Object { $_.Text }); $play = @($buttons | Where-Object { $_.Text -like 'Play*' -and $_.Enabled }).Count } finally { $form.Dispose() }
    [pscustomobject]@{ Dll = $dll; Buttons = ($names | Sort-Object) -join ','; PlayOn = $play }
}
$player2 = Read-Launcher 'ClassicEvolution.Launcher.exe'
$buttons2 = 'Change passcode,Check server status,Close client,Open client folder,Open launcher log,Play,Repair,Reset preferences,Verify files'
Check 'S2 the launcher has Play and Change passcode and no server controls' ($player2.Buttons -eq $buttons2)
Check 'S2 Play is off until the files are checked and the server answers' ($player2.PlayOn -eq 0)
Check 'S2 the launcher holds no type of the server program and no database library' (@('Program', 'ServerWindow', 'PrivateEndpoint' | Where-Object { $player2.Dll.GetType($_) }).Count -eq 0 -and
    @($player2.Dll.GetReferencedAssemblies() | Where-Object { $_.Name -notin 'mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms' }).Count -eq 0)
Check 'S2 the launcher knows only the hash of the client list, not of the server files' ((@($player2.Dll.GetType('RuntimePins', $true).GetFields($all) | ForEach-Object { $_.Name }) -join ',') -eq 'ApprovedClientManifest')
# S3: updates from the server program to the launcher, with a key made here, a small folder in place of the game and 127.0.0.1.
$root3 = [string](Join-Path ([IO.Path]::GetTempPath()) ('ce-update-' + [Guid]::NewGuid().ToString('N'))); $folder3 = "$root3\server"; $game3 = "$root3\game"; $state3 = "$game3\update-state"
function Put3([string]$file, [string]$text) { [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file)); [IO.File]::WriteAllText($file, $text) }
function Get3([string]$name) { if ([IO.File]::Exists("$game3\$name")) { [IO.File]::ReadAllText("$game3\$name") } else { 'none' } }
function New-Key3 { $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider 2048; try { [pscustomobject]@{ Secret = [byte[]]$rsa.ExportCspBlob($true); Public = [Convert]::ToBase64String($rsa.ExportCspBlob($false)) } } finally { $rsa.Dispose() } }
$key3 = New-Key3; $other3 = New-Key3
$giver3 = $server1.GetType('UpdateServer', $true); $signer3 = $server1.GetType('UpdateKey', $true); $launcher3 = $player2.Dll.GetType('Launcher', $true); $list3 = $player2.Dll.GetType('UpdateList', $true)
function Make3 { try { [long]$giver3.GetMethod('Make', $all).Invoke($null, [object[]]@($folder3, $key3.Secret)) } catch { $_.Exception.GetBaseException().Message } }
function Give3 { , $giver3.GetConstructors([Reflection.BindingFlags]'Instance,NonPublic')[0].Invoke([object[]]@($folder3, [Net.IPAddress]::Loopback, 0, $key3.Public)) }
function Update3([int]$port, [string]$public = $key3.Public) {
    try { [string]$launcher3.GetMethod('RunUpdates', $all).Invoke($null, [object[]]@($game3, ([Uri]"http://127.0.0.1:$port/"), $public)) } catch { 'STOP ' + $_.Exception.GetBaseException().Message }
}
function Port3($server) { [int]$giver3.GetProperty('Port', $all).GetValue($server, $null) }
function Ask3([int]$port, [string]$line) {
    $tcp = New-Object Net.Sockets.TcpClient '127.0.0.1', $port
    try { $tcp.ReceiveTimeout = 5000; $b = [Text.Encoding]::ASCII.GetBytes("$line HTTP/1.1`r`nHost: x`r`n`r`n"); $tcp.GetStream().Write($b, 0, $b.Length); (New-Object IO.StreamReader $tcp.GetStream()).ReadLine() } finally { $tcp.Close() }
}
function Read3([byte[]]$bytes) { try { [void]$list3.GetMethod('Read', $all).Invoke($null, [object[]]@($bytes, $key3.Public)); 'accepted' } catch { $_.Exception.GetBaseException().Message } }
$on3 = $null; $held3 = $null; $run3 = $null
try {
    Put3 "$game3\ini\info.ini" 'old'; Put3 "$game3\ini\GameSetup.ini" 'of the player'; Put3 "$game3\screenshot\1.bmp" 'of the player'
    # PM1: 5987 Log/0 defaults and a character with a changed PK binding and a deleted Party binding.
    $keysPM1 = 1096,71,84,75,73,79,81,1108,77,72
    $defaultsPM1 = "[Record]`r`n" + ((0..9 | ForEach-Object { "HotKey3$_=$($keysPM1[$_])" }) -join [Environment]::NewLine)
    $customPM1 = $defaultsPM1.Replace('HotKey30=1096','HotKey30=581').Replace('HotKey31=71','')
    $pathsPM1 = 'Log\0\Setup.ini','Log\Realm\1000001\Setup.ini'
    Put3 "$game3\$($pathsPM1[0])" $defaultsPM1
    Put3 "$game3\$($pathsPM1[1])" $customPM1
    Put3 "$folder3\files\ini\info.ini" 'one'; Put3 "$folder3\files\data\new\b.txt" 'one'
    $first3 = Make3; $signed3 = [IO.File]::ReadAllBytes("$folder3\given\updates.txt"); $on3 = Give3; $port3 = Port3 $on3
    $wrong3 = Update3 $port3 $other3.Public
    Check 'S3 an update signed with another key is not installed' ($wrong3 -like '*not signed by the owner*' -and (Get3 'ini\info.ini') -eq 'old' -and (Get3 'data\new\b.txt') -eq 'none')
    $done3 = Update3 $port3
    Check 'S3 the launcher installs a signed update and keeps the settings and screenshots' ($first3 -is [long] -and $done3 -like "*Update $first3 was installed*" -and (Get3 'ini\info.ini') -eq 'one' -and (Get3 'data\new\b.txt') -eq 'one' -and
        (Get3 'ini\GameSetup.ini') -eq 'of the player' -and (Get3 'screenshot\1.bmp') -eq 'of the player' -and (Make3) -eq 0 -and (Update3 $port3) -eq '')
    # A second character, three saved states. Reopen the INI after each launcher update pass.
    $filePM1 = "$game3\Log\Realm\1000002\Setup.ini"
    $readPM1 = $launcher3.GetMethod('GetPrivateProfileIntW',$all)
    # Each process reads the last save before making its own change. 5987 passes NULL for -1.
    $profilePM1 = "$root3\ProfilePM1.exe"
    Add-Type -OutputAssembly $profilePM1 -OutputType ConsoleApplication -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
class ProfilePM1 {
    [DllImport("kernel32.dll", ExactSpelling=true)]
    static extern bool WritePrivateProfileStringA(string section,string key,string value,string path);
    [DllImport("kernel32.dll", ExactSpelling=true)]
    static extern int GetPrivateProfileIntA(string section,string key,int missing,string path);
    // 4BD962, 4BDF20 and 4BE047 edit the same 10 x 10 table saved at 60D304.
    static int Read(string path,int slot) {
        return GetPrivateProfileIntA("Record","HotKey"+slot.ToString("D2"),-1,path);
    }
    static int Main(string[] args) {
        int[] keys = new int[100];
        for(int i=0;i<keys.Length;i++) keys[i]=Read(args[0],i);
        bool table=args.Length>1 && args[1]=="table";
        for(int i=table?0:30;i<(table?100:40);i++) Console.WriteLine(keys[i]);
        int slot=30;
        for(int i=1;i<args.Length;i++) {
            if(table && i==1) continue;
            if(args[i].StartsWith("@")) { slot=int.Parse(args[i].Substring(1)); continue; }
            // Restore reads the saved slot, including -1 after a saved deletion.
            int key=args[i]=="restore" ? Read(args[0],slot) : args[i]=="delete" ? -1 : int.Parse(args[i]);
            if(key!=-1 && key!=keys[slot] && Array.IndexOf(keys,key)>=0) continue;
            keys[slot]=key;
        }
        if(args.Length==(table?2:1)) return 0;
        for(int i=0;i<keys.Length;i++)
            if(!WritePrivateProfileStringA("Record","HotKey"+i.ToString("D2"),keys[i]==-1?null:keys[i].ToString(),args[0])) return 1;
        return 0;
    }
}
'@
    Put3 $filePM1 $defaultsPM1
    $roundsPM1 = @()
    $reloadPM1 = foreach ($valuePM1 in '581','1096','delete') {
        $roundsPM1 += (& $profilePM1 $filePM1 $valuePM1) -join ','
        if ($LASTEXITCODE) { throw 'PM1 profile save failed' }
        if ((Update3 $port3) -ne '') { 'failed' }
        $readPM1.Invoke($null,[object[]]@('Record','HotKey30',-1,$filePM1))
        $readPM1.Invoke($null,[object[]]@('Record','HotKey31',-1,$filePM1))
    }
    $roundsPM1 += (& $profilePM1 $filePM1) -join ','
    $editsPM1 = @()
    foreach ($editPM1 in '581 restore','581','delete restore','1096 restore','71','delete','1096 restore','') {
        $stepsPM1 = @($editPM1.Split(' ') | Where-Object { $_ })
        $editsPM1 += (& $profilePM1 $filePM1 @stepsPM1) -join ','
        if ($LASTEXITCODE) { throw 'PM1 edit sequence failed' }
    }
    # Synthetic assignments at both edges of each menu, using the ten distinct R.Button keys.
    $menusPM1 = "$game3\Log\Realm\1000003\Setup.ini"
    Put3 $menusPM1 "[Record]`r`n"
    $bindPM1 = foreach ($m in 0..9) { "@$($m*10)"; $keysPM1[$m] }
    $movePM1 = foreach ($m in 0..9) { "@$($m*10)"; 'delete'; "@$($m*10+9)"; $keysPM1[$m] }
    $null = & $profilePM1 $menusPM1 table @bindPM1
    if ($LASTEXITCODE) { throw 'PM1 menu save failed' }
    $firstSlotsPM1 = & $profilePM1 $menusPM1 table @movePM1
    if ($LASTEXITCODE) { throw 'PM1 menu rebind failed' }
    Put3 "$game3\ini\info.ini" 'broken'
    Check 'S3 a damaged file of the update is repaired' ((Update3 $port3) -like '*was installed*' -and (Get3 'ini\info.ini') -eq 'one')
    # A repair has the same list as before. It stops at the second file, then the PC goes off in the middle of one.
    Put3 "$game3\ini\info.ini" 'broken'; Put3 "$game3\data\new\b.txt" 'broken'
    $held3 = New-Object IO.FileStream "$game3\ini\info.ini", 'Open', 'Read', 'Read'; $repair3 = Update3 $port3; $held3.Dispose()
    Check 'S3 a repair is all files or none' ($repair3 -like '*the game is as before*' -and (Get3 'ini\info.ini') -eq 'broken' -and (Get3 'data\new\b.txt') -eq 'broken' -and -not [IO.File]::Exists("$state3\journal.txt"))
    $old3 = (Get-FileHash -LiteralPath "$game3\data\new\b.txt" -Algorithm SHA256).Hash; Put3 "$game3\update-before\1" 'broken'; Put3 "$game3\update-before\2" 'broken'; Put3 "$game3\data\new\b.txt" 'one'
    Put3 "$state3\journal.txt" "-`n$old3|data\new\b.txt`n$old3|ini\info.ini"
    $launcher3.GetMethod('FinishUpdate', $all).Invoke($null, [object[]]@($game3, $state3, $false))
    Check 'S3 an interrupted repair is taken back and then done again' ((Get3 'data\new\b.txt') -eq 'broken' -and (Get3 'ini\info.ini') -eq 'broken' -and -not [IO.File]::Exists("$state3\journal.txt") -and
        (Update3 $port3) -like '*was installed*' -and (Get3 'ini\info.ini') -eq 'one' -and (Get3 'data\new\b.txt') -eq 'one')
    Check 'S3 the server program gives out only the list and its files' ((Ask3 $port3 'GET /updates.txt') -like '*200 OK' -and (Ask3 $port3 'GET /../update-key.dpapi') -like '*404*' -and (Ask3 $port3 'GET /files/../updates.txt') -like '*404*' -and
        (Ask3 $port3 ('GET /files/' + '0' * 64)) -like '*404*' -and (Ask3 $port3 'GET /') -like '*404*' -and (Ask3 $port3 'PUT /updates.txt') -like '*405*')
    $text3 = [Text.Encoding]::UTF8.GetString($signed3)
    Check 'S3 a changed or unsigned list is refused' ((Read3 $signed3) -eq 'accepted' -and (Read3 ([Text.Encoding]::UTF8.GetBytes($text3.Replace('b.txt', 'c.txt')))) -like '*not signed*' -and
        (Read3 ([Text.Encoding]::UTF8.GetBytes($text3.Substring(0, $text3.IndexOf('signature='))))) -like '*not signed*')
    $on3.Dispose()
    Check 'S3 without an answer the game stays as it is' ((Update3 $port3) -eq '' -and (Get3 'ini\info.ini') -eq 'one')
    # The second file cannot be written, so the first one goes back too.
    Put3 "$folder3\files\ini\info.ini" 'two'; Put3 "$folder3\files\data\new\b.txt" 'two'; $second3 = Make3; $on3 = Give3; $port3 = Port3 $on3
    [void](New-Item -ItemType HardLink -Path "$root3\same.txt" -Value "$game3\data\new\b.txt")
    $held3 = New-Object IO.FileStream "$game3\ini\info.ini", 'Open', 'Read', 'Read'; $half3 = Update3 $port3; $held3.Dispose()
    Check 'S3 all files or none' ($half3 -like '*the game is as before*' -and (Get3 'ini\info.ini') -eq 'one' -and (Get3 'data\new\b.txt') -eq 'one' -and -not [IO.File]::Exists("$state3\journal.txt") -and @([IO.Directory]::GetFiles($game3, '*.update-new', 'AllDirectories')).Count -eq 0)
    # A second name of the old file still leads to it: it was renamed back, not copied, so a full disk cannot stop that.
    Put3 "$root3\same.txt" 'same'; $same3 = Get3 'data\new\b.txt'; Put3 "$root3\same.txt" 'one'
    Check 'S3 going back needs no free space and leaves nothing in the game folder' ($same3 -eq 'same' -and (Get3 'data\new\b.txt') -eq 'one' -and -not [IO.Directory]::Exists("$game3\update-before"))
    $again3 = Update3 $port3
    Check 'S3 the next check installs it' ($second3 -gt $first3 -and $again3 -like "*Update $second3 was installed*" -and (Get3 'ini\info.ini') -eq 'two' -and (Get3 'data\new\b.txt') -eq 'two')
    # A second launcher started the game during the download: a small program that only waits stands in for Conquer.exe.
    Add-Type -TypeDefinition 'static class Wait3 { static void Main() { System.Threading.Thread.Sleep(120000); } }' -OutputAssembly "$game3\Conquer.exe" -OutputType WindowsApplication
    Put3 "$game3\ini\info.ini" 'broken'; $run3 = Start-Process -FilePath "$game3\Conquer.exe" -PassThru
    $open3 = Update3 $port3; $kept3 = (Get3 'ini\info.ini') -eq 'broken' -and -not [IO.File]::Exists("$state3\journal.txt")
    Put3 "$state3\journal.txt" '-'; $back3 = Update3 $port3; $kept3 = $kept3 -and [IO.File]::Exists("$state3\journal.txt")
    $run3.Kill(); $run3.WaitForExit()
    Check 'S3 nothing is installed or taken back while the game runs, whoever started it' ($open3 -like '*the game is as before*still running*' -and $back3 -like 'STOP *Close the game*' -and $kept3)
    $held3 = $launcher3.GetMethod('HoldGame', $all).Invoke($null, [object[]]@($game3)); $began3 = $true
    try { $run3 = Start-Process -FilePath "$game3\Conquer.exe" -PassThru -ErrorAction Stop } catch { $began3 = $false }
    if ($began3) { $run3.Kill(); $run3.WaitForExit() }; $held3.Dispose()
    Check 'S3 the game cannot start while files are installed' (-not $began3)
    $held3 = $launcher3.GetMethod('LockGame', $all).Invoke($null, [object[]]@($game3)); $starting3 = Update3 $port3; $held3.Dispose()
    $source3 = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Launcher\Launcher.cs' | Resolve-Path).Path)
    Check 'S3 no update begins while another launcher starts the game' ($starting3 -like 'STOP Another launcher*' -and (Get3 'ini\info.ini') -eq 'broken' -and
        $source3 -match 'using\(LockGame\(NewGenerationDirectory\(\)\)\)\s+#endif\s+\{\s+string runtime;string version=Verify\(out runtime\);')
    Check 'S3 the closed game is repaired' ((Update3 $port3) -like '*was installed*' -and (Get3 'ini\info.ini') -eq 'two')
    [IO.File]::Delete("$game3\Conquer.exe")
    $on3.Dispose(); $newer3 =[IO.File]::ReadAllBytes("$folder3\given\updates.txt"); [IO.File]::WriteAllBytes("$folder3\given\updates.txt", $signed3); $on3 = Give3
    Check 'S3 an older update is refused' ((Update3 (Port3 $on3)) -like '*older update*' -and (Get3 'ini\info.ini') -eq 'two')
    # A damaged record must not make the launcher forget its version, or the older update would come in.
    function Same3([string]$name) { [Convert]::ToBase64String([IO.File]::ReadAllBytes("$state3\$name")) -ceq [Convert]::ToBase64String($newer3) }
    Put3 "$state3\installed.txt" 'broken'; $one3 = Update3 (Port3 $on3); $healed3 = Same3 'installed.txt'
    Put3 "$state3\installed-copy.txt" 'broken'; $two3 = Update3 (Port3 $on3); $healed3 = $healed3 -and (Same3 'installed-copy.txt')
    Put3 "$state3\installed.txt" 'broken'; Put3 "$state3\installed-copy.txt" 'broken'; $none3 = Update3 (Port3 $on3)
    Check 'S3 an older update stays refused when the record is damaged' ($one3 -like '*older update*' -and $two3 -like '*older update*' -and $healed3 -and $none3 -like '*record of the installed updates is damaged*' -and
        (Get3 'ini\info.ini') -eq 'two' -and (Get3 'data\new\b.txt') -eq 'two')
    [IO.File]::WriteAllBytes("$state3\installed.txt", $newer3); [IO.File]::Delete("$state3\installed-copy.txt")
    $on3.Dispose(); [IO.File]::WriteAllBytes("$folder3\given\updates.txt", $newer3)
    # A copy that changed after the signature: same length, other content.
    Put3 "$folder3\files\ini\info.ini" 'six'; [void](Make3); $sum3 = (Get-FileHash -LiteralPath "$folder3\files\ini\info.ini" -Algorithm SHA256).Hash; Put3 "$folder3\given\files\$sum3" 'bad'; $on3 = Give3
    Check 'S3 a file with another hash is not installed' ((Update3 (Port3 $on3)) -like '*Download failed*' -and (Get3 'ini\info.ini') -eq 'two')
    $on3.Dispose()
    # The PC went off in the middle of an installation: one file replaced, one added, the new list not written yet.
    $old3 = (Get-FileHash -LiteralPath "$game3\ini\info.ini" -Algorithm SHA256).Hash; Put3 "$game3\update-before\1" 'two'; Put3 "$game3\ini\info.ini" 'half'; Put3 "$game3\data\c.txt" 'half'
    Put3 "$state3\journal.txt" (('0' * 64) + "`n$old3|ini\info.ini`n-|data\c.txt")
    $held3 = New-Object IO.FileStream "$state3\lock.txt", 'OpenOrCreate', 'ReadWrite', 'None'; $busy3 = Update3 $port3; $held3.Dispose()
    Check 'S3 a second launcher leaves an installation of the first one alone' ($busy3 -like 'STOP Another launcher*' -and [IO.File]::Exists("$state3\journal.txt") -and (Get3 'update-before\1') -eq 'two' -and (Get3 'ini\info.ini') -eq 'half')
    $known3 = $launcher3.GetMethod('UpdateStateFile', $all)
    $records3 = @('update-state\installed.txt', 'update-state\installed-copy.txt', 'update-state\lock.txt', ('update-state\files\' + '0A' * 32), 'update-state\x.dll', 'update-state\files\x.exe', 'ini\installed.txt', 'update-before\1' |
        ForEach-Object { [int][bool]$known3.Invoke($null, [object[]]@([string]$_)) }) -join ''
    Check 'S3 the check of the game files leaves only the records of the updates alone' ($records3 -eq '11110000')
    Check 'S3 an interrupted installation is taken back at the next start' ((Update3 $port3) -eq '' -and (Get3 'ini\info.ini') -eq 'two' -and (Get3 'data\c.txt') -eq 'none' -and -not [IO.File]::Exists("$state3\journal.txt"))
    [IO.File]::Delete("$folder3\files\data\new\b.txt"); $less3 = Make3; Put3 "$folder3\files\data\new\b.txt" 'two'; Put3 "$folder3\files\x.dll" 'x'
    Check 'S3 the server program refuses a missing file and a program' ($less3 -like '*missing in the folder*' -and (Make3) -like 'x.dll cannot be in an update*')
    $refusal3 = $list3.GetMethod('Refusal', $all)
    $lastSlotsPM1 = & $profilePM1 $menusPM1 table
    if ($LASTEXITCODE) { throw 'PM1 menu reload failed' }
    $keptPM1 = (Get3 $pathsPM1[0]) -ceq $defaultsPM1 -and (Get3 $pathsPM1[1]) -ceq $customPM1
    $bad3 = '..\x.txt', 'a\..\..\x.txt', 'C:\x.txt', '\x.txt', 'a/b.txt', 'a\\b.txt', 'a.txt:b', 'a. \b.txt', 'nul.txt', 'ini\GAMESE~1.INI', 'ini\GameSetup.ini', 'screenshot\1.bmp', 'Conquer.exe', 'Server.dat', 'version.dat', 'ini\x.update-new', 'update-before\1', 'update-state\installed.txt'
    Check 'S3 no path outside the game, no program and no file of the player' (@($bad3 | Where-Object { -not $refusal3.Invoke($null, [object[]]@([string]$_)) }).Count -eq 0 -and -not $refusal3.Invoke($null, [object[]]@('ini\itemtype.dat')))
    $open3 = $signer3.GetMethod('Open', $all); $public3 = $signer3.GetMethod('Public', $all); $own3 = "$root3\key"
    $a3 = [byte[]]$open3.Invoke($null, [object[]]@($own3)); $b3 = [byte[]]$open3.Invoke($null, [object[]]@($own3))
    Check 'S3 the key is made once and stored encrypted' ([Convert]::ToBase64String($a3) -ceq [Convert]::ToBase64String($b3) -and @([IO.Directory]::GetFiles($own3)).Count -eq 1 -and
        -not [BitConverter]::ToString([IO.File]::ReadAllBytes("$own3\update-key.dpapi")).Contains([BitConverter]::ToString($a3, 20, 64)) -and $public3.Invoke($null, [object[]]@(, $a3)).Length -lt $a3.Length)
}
finally { if ($run3 -and -not $run3.HasExited) { $run3.Kill(); $run3.WaitForExit() }; if ($held3) { $held3.Dispose() }; if ($on3) { $on3.Dispose() }; if ([IO.Directory]::Exists($root3)) { [IO.Directory]::Delete($root3, $true) } }
# S4: bigger screens. The client itself takes the modes 0 to 4 at its start (0x61850F), and mode 4 keeps a free width and height (0x6C0A9E).
function Bytes4([int]$at, [int]$length) { $file = [IO.File]::OpenRead('D:\CQ GPT\conqer clients\-NewGeneration-\Conquer.exe'); try { $b = New-Object byte[] $length; [void]$file.Seek($at, 'Begin'); [void]$file.Read($b, 0, $length); [BitConverter]::ToString($b) } finally { $file.Dispose() } }
Check 'S4 the client starts with a free size in mode 4' ((Bytes4 0x21790F 15) -eq '83-F8-04-77-0A-6A-01-50-8B-CE-E8-5A-D1-FF-FF' -and
    (Bytes4 0x2BFE9E 23) -eq '8B-44-24-04-89-41-08-8B-44-24-08-89-41-0C-8B-44-24-0C-6A-04-89-41-10')
$bigger4 = $launcher3.GetMethod('BiggerScreens', $all)
function Size4([int]$width, [int]$height) { New-Object Drawing.Size $width, $height }
$sizes4 = [Drawing.Size[]]@((Size4 1920 1080), (Size4 800 600), (Size4 1024 768), (Size4 1280 720), (Size4 1600 900), (Size4 1280 1024), (Size4 1600 900), (Size4 2560 1440))
$full4 = [Predicate[Drawing.Size]] { param($size) $size.Width -ne 1600 }
function Text4([Drawing.Size]$desktop, [Drawing.Size]$visible) { @($bigger4.Invoke($null, [object[]]@($sizes4.PSObject.BaseObject, $desktop.PSObject.BaseObject, $visible.PSObject.BaseObject, $full4.PSObject.BaseObject)) | ForEach-Object { $_.ToString() }) -join '|' }
Check 'S4 only bigger sizes that fit the screen are offered, full screen only where Windows can do it' ((Text4 (Size4 1920 1080) (Size4 1920 1080)) -eq
    'Window 1280 x 1024|Full screen 1280 x 1024|Window 1600 x 900|Window 1920 x 1080 (fills the screen)|Full screen 1920 x 1080')
Check 'S4 with Windows scaling only windows that fit, on a small screen nothing' ((Text4 (Size4 3840 2160) (Size4 1920 1080)) -eq
    'Window 1280 x 1024|Window 1600 x 900|Window 1920 x 1080 (fills the screen)' -and (Text4 (Size4 1366 768) (Size4 1366 768)) -eq '')
$root4 = [string](Join-Path ([IO.Path]::GetTempPath()) ('ce-screen-' + [Guid]::NewGuid().ToString('N')))
try {
    $file4 = [string]"$root4\ini\GameSetup.ini"; Put3 $file4 "[ScreenMode]`r`nScrWidth=1024`r`nScrHeight=768`r`nFullScrType=1`r`nScreenModeRecord=2`r`n[Account]`r`nAccountRecord=me`r`n"
    $list4 = $launcher3.GetMethod('ScreenChoices', $all).Invoke($null, @()); $fixed4 = (@($list4 | Select-Object -First 4 | ForEach-Object { $_.ToString() }) -join '|')
    $huge4 = Size4 5000 3000; $one4 = [Drawing.Size[]]@($huge4) # surely not a size of this PC
    $list4.AddRange($bigger4.Invoke($null, [object[]]@($one4.PSObject.BaseObject, $huge4.PSObject.BaseObject, $huge4.PSObject.BaseObject, $full4.PSObject.BaseObject)))
    $read4 = $launcher3.GetMethod('ReadScreenChoice', $all); $save4 = $launcher3.GetMethod('SaveScreenChoice', $all); $same4 = $true
    for ($i4 = 0; $i4 -lt $list4.Count; $i4++) {
        [void]$save4.Invoke($null, [object[]]@($file4, $list4[$i4].PSObject.BaseObject))
        if ($read4.Invoke($null, [object[]]@($file4, $list4.PSObject.BaseObject)) -ne $i4) { $same4 = $false }
    }
    $text4 = [IO.File]::ReadAllText($file4); $list4.RemoveRange($list4.Count - 2, 2)
    Check 'S4 every offered size is saved and read back, and the other settings stay' ($same4 -and $fixed4 -eq 'Window 800 x 600|Full screen 800 x 600|Window 1024 x 768|Full screen 1024 x 768' -and
        $text4 -match 'ScrWidth=5000\s+ScrHeight=3000\s+FullScrType=0\s+ScreenModeRecord=4' -and $text4 -match '\[Account\]\s+AccountRecord=me')
    Check 'S4 a saved size that does not fit this screen is not shown as chosen' ($read4.Invoke($null, [object[]]@($file4, $list4.PSObject.BaseObject)) -eq -1)
}
finally { if ([IO.Directory]::Exists($root4)) { [IO.Directory]::Delete($root4, $true) } }
# S5: a server on another PC. 127.0.0.1 takes the place of the server, 127.0.0.2 of its door, 127.0.0.3 of the address in Server.dat.
$root3 = [string](Join-Path ([IO.Path]::GetTempPath()) ('ce-road-' + [Guid]::NewGuid().ToString('N'))); $folder3 = "$root3\server"; $game3 = "$root3\game"; $state3 = "$game3\update-state"
$doors5 = $server1.GetType('ServerDoor', $true); $roads5 = $launcher3.GetNestedType('Road', $all); $read5 = $launcher3.GetMethod('ReadRoad', $all)
$passage5 = $player2.Dll.GetType('Passage', $true); $door5 = $null; $way5 = $null; $inside5 = $null; $client5 = $null; $taken5 = $null; $on3 = $null; $hidden5 = $null
function Road5([string]$text) { Put3 "$root3\server-address.txt" $text; $read5.Invoke($null, [object[]]@("$root3\server-address.txt")) }
function Name5([string]$text) { try { $road = Road5 $text; "$($roads5.GetField('Host').GetValue($road)):$($roads5.GetField('Port').GetValue($road))" } catch { 'refused' } }
function Answers5($road, [int]$port) { [bool]$roads5.GetMethod('Answers').Invoke($road, [object[]]@($port)) }
function Pass5($from, $to) { $from.ReceiveTimeout = 5000; $b = New-Object byte[] 60000; (New-Object Random 5).NextBytes($b); $from.GetStream().Write($b, 0, $b.Length); $to.ReceiveTimeout = 5000
    $c = New-Object byte[] $b.Length; $n = 0; while ($n -lt $c.Length) { $r = $to.GetStream().Read($c, $n, $c.Length - $n); if ($r -le 0) { break }; $n += $r }; [Convert]::ToBase64String($b) -ceq [Convert]::ToBase64String($c) }
try {
    Check 'S5 the address of the server is one IPv4 address or name' ((Name5 '192.168.1.20') -eq '192.168.1.20:18766' -and (Name5 " play.example.com:4000`r`n") -eq 'play.example.com:4000' -and
        @('', 'a b', '1.2.3.4:0', '1.2.3.4:70000', 'http://x', "a`nb", '184.175.115.24', '169.254.68.168' | Where-Object { (Name5 $_) -ne 'refused' }).Count -eq 0 -and
        $null -eq $read5.Invoke($null, [object[]]@("$root3\none.txt")))
    $inside5 = New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback), 0; $inside5.Start(); $port5 = $inside5.LocalEndpoint.Port
    $hidden5 = New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback), 0; $hidden5.Start(); $secret5 = $hidden5.LocalEndpoint.Port
    $free5 = New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback), 0; $free5.Start(); $off5 = $free5.LocalEndpoint.Port; $free5.Stop()
    Put3 "$game3\ini\info.ini" 'old'; Put3 "$folder3\files\ini\info.ini" 'from far'; [void](Make3); $on3 = Give3; $loads5 = [int](Port3 $on3)
    $ports5 = [int[]]@($port5, $off5, $loads5)
    $door5 = $doors5.GetMethod('Open', $all).Invoke($null, [object[]]@([Net.IPAddress]::Parse('127.0.0.2'), 0, [Net.IPAddress]::Loopback, $ports5.PSObject.BaseObject))
    $outside5 = [int]$door5.GetType().GetProperty('Port', $all).GetValue($door5, $null); $road5 = Road5 "127.0.0.2:$outside5"
    Check 'S5 a player on another PC hears whether the server answers' ((Answers5 $road5 $port5) -and -not (Answers5 $road5 $off5))
    Check 'S5 the door leads to no other port of the server PC' (-not (Answers5 $road5 $secret5) -and -not $hidden5.Pending() -and (($doors5.GetField('Ports', $all).GetValue($null)) -join ',') -eq '9959,9960,5816,18765')
    if ($inside5.Pending()) { $inside5.AcceptTcpClient().Close() } # the question from above
    $listen5 = $roads5.GetMethod('Listen')
    $way5 = $listen5.Invoke($road5, [object[]]@([Net.IPAddress]::Parse('127.0.0.3'), 0, $port5)); $near5 = [int]$passage5.GetProperty('Port', $all).GetValue($way5, $null)
    $client5 = New-Object Net.Sockets.TcpClient '127.0.0.3', $near5; $wait5 = $inside5.BeginAcceptTcpClient($null, $null)
    if ($wait5.AsyncWaitHandle.WaitOne(8000)) { $taken5 = $inside5.EndAcceptTcpClient($wait5) }
    Check 'S5 the client reaches the server through launcher and door, unchanged in both directions' ($taken5 -and (Pass5 $client5 $taken5) -and (Pass5 $taken5 $client5))
    $taken5.Close(); $client5.ReceiveTimeout = 8000
    Check 'S5 the client hears at once that the server closed the connection' ($client5.GetStream().ReadByte() -eq -1)
    $limits5 = @('most', 'mostEach' | ForEach-Object { $passage5.GetField($_, $all).GetValue($way5) })
    Check 'LA1 the way of the launcher to a server on another PC has no limit of games' (($limits5 -join ',') -eq "$([int]::MaxValue),$([int]::MaxValue)")
    $way5.Dispose(); $way5 = $listen5.Invoke($road5, [object[]]@([Net.IPAddress]::Loopback, 0, $loads5))
    Check 'S5 signed updates come through the same door' ((Update3 ([int]$passage5.GetProperty('Port', $all).GetValue($way5, $null))) -like '*was installed*' -and (Get3 'ini\info.ini') -eq 'from far')
    $raw5 = New-Object Net.Sockets.TcpClient '127.0.0.2', $outside5
    try { $raw5.ReceiveTimeout = 8000; $hello5 = [Text.Encoding]::ASCII.GetBytes("GET / HT"); $raw5.GetStream().Write($hello5, 0, 8); $said5 = $raw5.GetStream().ReadByte() } catch { $said5 = -1 } finally { $raw5.Close() }
    $door5.Dispose(); $door5 = $null
    Check 'S5 the door says nothing to other programs, and closed it lets nobody in' ($said5 -eq -1 -and -not (Answers5 $road5 $port5))
    $applyPlay5 = $launcher3.GetMethod('ApplyPlayAddresses',$all)
    $absent5 = [Func[string,bool]]{param($address) return $false}
    $calls5 = New-Object 'System.Collections.Generic.List[System.Diagnostics.ProcessStartInfo]'
    $record5 = [Func[Diagnostics.ProcessStartInfo,bool]]{param($info) $calls5.Add($info); return $true}
    $id5 = [Guid]::NewGuid()
    $event5 = [Threading.EventWaitHandle]::new($true,[Threading.EventResetMode]::ManualReset,('ClassicEvolutionPlay'+$id5.ToString('N')))
    try {
        $result5 = $applyPlay5.Invoke($null,[object[]]@($id5,[Environment]::TickCount,$absent5,$record5))
        $prefix5 = "interface ipv4 add address name=$([Net.NetworkInformation.NetworkInterface]::LoopbackInterfaceIndex) address="
        $suffix5 = ' mask=255.255.255.255 store=active skipassource=true'
        Check 'S5 the launcher asks Windows only for the two addresses, inside this PC and until the restart' (
            $result5 -eq 0 -and $calls5.Count -eq 2 -and
            @($calls5 | Where-Object { $_.FileName -ne (Join-Path ([Environment]::SystemDirectory) 'netsh.exe') -or $_.UseShellExecute }).Count -eq 0 -and
            $calls5[0].Arguments -eq ($prefix5+'184.175.115.24'+$suffix5) -and $calls5[1].Arguments -eq ($prefix5+'169.254.68.168'+$suffix5))
    } finally { $event5.Dispose() }
}
finally {
    foreach ($open5 in $way5, $door5, $on3) { if ($open5) { $open5.Dispose() } }; foreach ($open5 in $client5, $taken5) { if ($open5) { $open5.Close() } }
    foreach ($open5 in $inside5, $hidden5) { if ($open5) { $open5.Stop() } }; if ([IO.Directory]::Exists($root3)) { [IO.Directory]::Delete($root3, $true) }
}
# M1: several games from one launcher. A small program that only waits stands in for Conquer.exe; it has no window, so it never closes when asked.
$root3 = [string](Join-Path ([IO.Path]::GetTempPath()) ('ce-games-' + [Guid]::NewGuid().ToString('N'))); $folder3 = "$root3\server"; $game3 = "$root3\game"; $state3 = "$game3\update-state"; $list1 = [string]"$root3\launcher"
$running1 = $launcher3.GetMethod('RunningClients', $all); $start1 = $launcher3.GetMethod('StartRecorded', $all); $close1 = $launcher3.GetMethod('CloseClient', $all); $games1 = @(); $on3 = $null
function Games1 { @($running1.Invoke($null, [object[]]@(, $list1)) | ForEach-Object { $_ }) }
function Start1 { try { $start1.Invoke($null, [object[]]@($list1, (New-Object Diagnostics.ProcessStartInfo "$game3\Conquer.exe" -Property @{ UseShellExecute = $false }).PSObject.BaseObject)) } catch { $_.Exception.GetBaseException().Message } }
function Close1($one, [string]$program, [bool]$end) { try { $close1.Invoke($null, [object[]]@($one.PSObject.BaseObject, $program, $end)) } catch { $_.Exception.GetBaseException().Message } }
try {
    [void][IO.Directory]::CreateDirectory($list1); Put3 "$game3\ini\info.ini" 'old'; Put3 "$folder3\files\ini\info.ini" 'new'; [void](Make3); $on3 = Give3; $port1 = Port3 $on3
    # 32 bit like the real client: only then this 32-bit program can read which file a process runs.
    $make1 = New-Object CodeDom.Compiler.CompilerParameters; $make1.GenerateExecutable = $true; $make1.OutputAssembly = "$game3\Conquer.exe"; $make1.CompilerOptions = '/target:winexe /platform:x86'
    [void](New-Object Microsoft.CSharp.CSharpCodeProvider).CompileAssemblyFromSource($make1, [string[]]@('static class Wait1 { static void Main() { System.Threading.Thread.Sleep(120000); } }'))
    foreach ($number in 1..3) { $games1 += Start1 }
    $three1 = @(Games1); $ids1 = @($games1 | ForEach-Object { $_.Id }); Start-Sleep -Milliseconds 700; $exe1 = [string]$games1[2].MainModule.FileName
    Check 'M1 three games run at once and stand in one list, the oldest first' ($three1.Count -eq 3 -and (($three1 | ForEach-Object { $_.Key }) -join ',') -eq ($ids1 -join ',') -and
        @([IO.File]::ReadAllLines("$list1\client-process.txt") | Where-Object { $_ -match '\A\d+ \d+\z' }).Count -eq 3 -and @([IO.Directory]::GetFiles($list1)).Count -eq 1)
    $other1 = Close1 $three1[2] "$root3\other\Conquer.exe" $true; $asked1 = Close1 $three1[2] $exe1 $false; $still1 = @(Games1).Count
    $ended1 = Close1 $three1[2] $exe1 $true; $two1 = @(Games1)
    Check 'M1 the newest game is asked first and ended only after a Yes, the others stay' ($other1 -like '*not the approved client*' -and $asked1 -eq $false -and $still1 -eq 3 -and $ended1 -eq $true -and
        (($two1 | ForEach-Object { $_.Key }) -join ',') -eq ($ids1[0..1] -join ',') -and (Close1 $three1[2] $exe1 $true) -eq $true -and @(Games1).Count -eq 2)
    $wait1 = Update3 $port1; $kept1 = Get3 'ini\info.ini'
    $games1[0].Kill(); $games1[0].WaitForExit(); $last1 = Update3 $port1; $keptLast1 = Get3 'ini\info.ini'; $left1 = @(Games1)
    Check 'M1 no update while one of several games runs' ($wait1 -like '*still running*' -and $last1 -like '*still running*' -and $kept1 -eq 'old' -and $keptLast1 -eq 'old' -and $left1.Count -eq 1 -and $left1[0].Key -eq $ids1[1])
    # The record of the version before: two numbers on two lines, and the second game of the test build in a file of its own.
    $me1 = [Diagnostics.Process]::GetCurrentProcess(); $line1 = "$($me1.Id) $($me1.StartTime.ToUniversalTime().Ticks)"
    [IO.File]::WriteAllLines("$list1\client-process.txt", [string[]]$line1.Split(' ')); [IO.File]::WriteAllLines("$list1\client-process-2.txt", [string[]]@("$($left1[0].Key)", "$($left1[0].Value)"))
    $old1 = @(Games1); $games1 += Start1; $new1 = @(Games1)
    Check 'M1 games in the old records are not lost' ((($old1 | ForEach-Object { $_.Key }) -join ',') -eq "$($me1.Id),$($ids1[1])" -and (($new1 | ForEach-Object { $_.Key }) -join ',') -eq "$($me1.Id),$($ids1[1]),$($games1[3].Id)" -and
        -not [IO.File]::Exists("$list1\client-process-2.txt"))
    # LA1: no limit. This process stands in the list as often as games would run.
    $many1 = @(foreach ($runningLA1 in 10, 200) { [IO.File]::WriteAllLines("$list1\client-process.txt", [string[]]@(@($line1) * $runningLA1)); $more1 = Start1
        if ($more1 -is [string]) { $more1 } else { $games1 += $more1; $now1 = @(Games1); "$($now1.Count) $($now1[-1].Key -eq $more1.Id)" } })
    Check 'LA1 one more game starts beside 10 and beside 200' (($many1 -join ', ') -eq '11 True, 201 True')
    $texts1 = $launcher3.GetMethod('ClientsText', $all)
    Check 'LA1 the window says how many games run and that Play starts one more' ((@(0, 1, 10, 201 | ForEach-Object { $texts1.Invoke($null, [object[]]@([int]$_)) }) -join '|') -ceq
        'Ready to play.|1 game runs. Play starts one more. Each game needs its own account.|10 games run. Play starts one more. Each game needs its own account.|201 games run. Play starts one more. Each game needs its own account.')
    $refused1 = try { $launcher3.GetMethod('StartRecorded', $all).Invoke($null, [object[]]@($list1, (New-Object Diagnostics.ProcessStartInfo "$list1\none.exe" -Property @{ UseShellExecute = $false }).PSObject.BaseObject)); 'started' } catch { $_.Exception.GetBaseException().GetType().Name; $inner1 = $_.Exception; while ($inner1 -and $inner1 -isnot [InvalidOperationException]) { $inner1 = $inner1.InnerException }; "$($inner1.Message)" }
    Check 'LA1 the launcher says when Windows refuses a game, and keeps the list' ($refused1.Count -eq 2 -and $refused1[0] -eq 'Win32Exception' -and $refused1[1] -like 'Windows refused to start one more game (201 running): ?*' -and @(Games1).Count -eq 201)
    foreach ($one in $games1) { if (-not $one.HasExited) { $one.Kill(); $one.WaitForExit() } }
    Check 'M1 the update comes in when all games are closed' ((Update3 $port1) -like '*was installed*' -and (Get3 'ini\info.ini') -eq 'new')
}
finally {
    foreach ($one in $games1) { if ($one -is [Diagnostics.Process] -and -not $one.HasExited) { $one.Kill(); $one.WaitForExit() } }
    if ($on3) { $on3.Dispose() }; if ([IO.Directory]::Exists($root3)) { [IO.Directory]::Delete($root3, $true) }
}
# S6: the package for a player, with a small folder in place of the game. The real launcher, the real server folder to compare with.
$root6 = [string](Join-Path ([IO.Path]::GetTempPath()) ('ce-package-' + [Guid]::NewGuid().ToString('N')))
try {
    & {
        . (Join-Path $PSScriptRoot 'New-PlayerPackage.ps1') -OnlyFunctions
        $server6 = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path).Path; $players6 = (Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Launcher" | Resolve-Path).Path
        $rule6 = [regex]::Match([IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Launcher\Updates.cs' | Resolve-Path).Path), '@"(\\A\(ini\\\\\(GameSetup[^"]+\\z)"').Groups[1].Value
        $game6 = "$root6\game"; $from6 = "$root6\launcher"; [void][IO.Directory]::CreateDirectory($from6)
        foreach ($name in 'ClassicEvolution.Launcher.exe', 'ClassicEvolution.Launcher.exe.config') { [IO.File]::Copy("$players6\$name", "$from6\$name") }
        Put3 "$from6\new-generation-local.txt" $game6; Put3 "$from6\ClassicEvolution.Launcher.Test.exe" 'test build'
        Put3 "$game6\version.dat" '5987'; Put3 "$game6\ini\info.ini" 'info'; Put3 "$game6\ini\GameSetup.ini" "[Account]`r`nAccountRecord=myaccount"
        Put3 "$game6\ini\MsgBoxEx.ini" "[TIP]`r`nBoxRect=0.1,0.2"; Put3 "$game6\debug\2015_4_12.log" 'myaccount'; Put3 "$game6\Log\Realm\1234\Setup.ini" 'myaccount'
        $lines6 = foreach ($name in 'version.dat', 'ini\info.ini', 'ini\MsgBoxEx.ini') { "$(Get-Sha "$game6\$name")|$name" }
        Put3 "$from6\original-client-manifest.txt" (($lines6 -join "`r`n") + "`r`n")
        Put3 "$game6\ini\MsgBoxEx.ini" "[TIP]`r`nBoxRect=0.3,0.4"; Put3 "$game6\debug\2026_12_23.log" 'myaccount'; Put3 "$game6\screenshot\me.bmp" 'myaccount' # he played since then
        function Pack6([string]$name, [string]$address = '') { try { $made = New-PlayerFolder $from6 $game6 $server6 $rule6 "$root6\$name" $address; (@(Get-PlayerList "$root6\$name" $made | ForEach-Object { $_.Split('|')[2] } | Sort-Object) -join ',') } catch { "refused: $($_.Exception.Message)" } }
        $one6 = Pack6 'one' 'play.example.com'
        Check 'S6 the package holds launcher, game, text and address, and nothing else' ($one6 -eq (@('ClassicEvolution.Launcher.exe', 'ClassicEvolution.Launcher.exe.config', 'original-client-manifest.txt', 'READ-ME.txt', 'server-address.txt',
            'OriginalClient\version.dat', 'OriginalClient\ini\info.ini', 'OriginalClient\ini\GameSetup.ini', 'OriginalClient\ini\MsgBoxEx.ini' | Sort-Object) -join ','))
        Check 'S6 no account, log or character of the owner goes to a player' (@([IO.Directory]::GetFiles("$root6\one", '*', 'AllDirectories') | Where-Object { @(Find-Words $_ @('myaccount')) -contains 'myaccount' }).Count -eq 0 -and
            $launcher3.GetMethod('ReadScreenMode', $all).Invoke($null, [object[]]@("$root6\one\OriginalClient\ini\GameSetup.ini")) -eq 2 -and [IO.File]::ReadAllText("$root6\one\OriginalClient\ini\MsgBoxEx.ini") -like '*0.3,0.4*')
        $real6 = @([IO.File]::ReadAllLines("$players6\original-client-manifest.txt") | ForEach-Object { $_.Substring(65) }); $own6 = @($real6 | Where-Object { $_ -match $rule6 -or $_ -match '\A(debug|Log|screenshot)\\' })
        Check 'S6 the list in the launcher folder names no log, character or account file of the owner' ($real6.Count -gt 50000 -and $own6.Count -gt 0 -and @($own6 | Where-Object { $_ -notin 'ini\MsgBoxEx.ini', 'ini\GuiSetup.ini', 'ini\chatSetup.ini', 'ini\CHATGUI.ini' }).Count -eq 0)
        $list6 = [IO.File]::ReadAllText("$from6\original-client-manifest.txt")
        $named6 = @(foreach ($name in 'debug\2015_4_12.log', 'Log\Realm\1234\Setup.ini', 'ini\GameSetup.ini') { Put3 "$from6\original-client-manifest.txt" "$list6$(Get-Sha "$game6\$name")|$name`r`n"; Pack6 "named $([IO.Path]::GetFileName($name))" })
        Put3 "$from6\original-client-manifest.txt" $list6
        Check 'S6 a list that names a log, character or account file of the owner is refused' (@($named6 | Where-Object { $_ -like 'refused: *names logs, characters or accounts*' }).Count -eq 3)
        $road6 = $launcher3.GetMethod('ReadRoad', $all).Invoke($null, [object[]]@("$root6\one\server-address.txt"))
        Check 'S6 the launcher reads the address of the package' ($roads5.GetField('Host').GetValue($road6) -eq 'play.example.com' -and (Pack6 'plain') -notlike '*server-address*' -and
            @('http://x', 'a b', '1.2.3.4:0', '1.2.3.4:70000', '184.175.115.24', '127.0.0.1' | Where-Object { (Pack6 'address' $_) -notlike 'refused: The address*' }).Count -eq 0)
        Check 'S6 the launcher of the package refuses a game that is not the approved one' ((Test-PlayerLauncher "$root6\one") -like 'The launcher refuses the package*manifest*' -and -not [IO.File]::Exists("$root6\one\launcher-result.log"))
        Put3 "$root6\one\extra.txt" 'x'; $made6 = New-Object 'Collections.Generic.Dictionary[string,string]'
        Check 'S6 a file that nobody listed is found' ($(try { [void](Get-PlayerList "$root6\one" $made6); $false } catch { $true }))
        Put3 "$game6\ini\info.ini" 'changed'; $bad6 = Pack6 'changed'; Put3 "$game6\ini\info.ini" 'info'
        Put3 "$game6\ini\MsgBoxEx.ini" "[TIP]`r`nName=myaccount"; $box6 = Pack6 'box'; Put3 "$game6\ini\MsgBoxEx.ini" "[TIP]`r`nBoxRect=0.1,0.2"
        Check 'S6 a changed game file is refused' ($bad6 -like 'refused: *ini\info.ini' -and $box6 -like 'refused: *ini\MsgBoxEx.ini')
        [IO.File]::Copy("$server6\Albetros.Core.dll", "$game6\sound.dll"); [IO.File]::AppendAllText("$from6\original-client-manifest.txt", "$(Get-Sha "$game6\sound.dll")|sound.dll`r`n")
        Check 'S6 a server file under another name is found' ((Pack6 'server') -like 'refused: *Albetros.Core.dll as OriginalClient\sound.dll')
        Put3 "$from6\ClassicEvolution.Launcher.exe.config" '<x path="D:\CQ GPT\x" />'
        Check 'S6 a path of this PC is found' ((Pack6 'path') -like 'refused: *.config holds something*cq gpt*')
    }
}
finally { if ([IO.Directory]::Exists($root6)) { [IO.Directory]::Delete($root6, $true) } }
# F64: the details of an item named in the chat (1008 kind 9) and the last login (2078), as the machine code of the client reads them.
$info64 = $game.GetType('Albetros.Game.Packet.ItemInfoPacket', $true); $notice64 = $game.GetType('Albetros.Game.Packet.Unknown2078Packet', $true)
$row64 = [ordered]@{ UID = 171; ID = 410339; Position = 0; Plus = 7; Minus = 5; Enchant = 200; Progress = 30; SocketProgress = 4; Soc1 = 13; Soc2 = 3; Free = 1; Suspicious = 0; Locked = 1; Color = 3; Dura = 1500; MaxDura = 7099; Amount = 1 }
$table64 = New-Object Data.DataTable; foreach ($name in $row64.Keys) { [void]$table64.Columns.Add($name, [int]) }; [void]$table64.Rows.Add([object[]]@($row64.Values))
$read64 = $table64.CreateDataReader(); [void]$read64.Read(); $item64 = $dbType.GetMethod('ItemOfRow', $all).Invoke($null, [object[]]@(, $read64.PSObject.BaseObject)) # the comma: @() alone would run through the reader
function Details64([uint16]$kind) {
    $value64 = $info64.GetMethod('Create', $all).Invoke($null, [object[]]@($item64.PSObject.BaseObject, $kind))
    , $info64.GetMethod('EncodeNativeItem', $all).Invoke($null, [object[]]@(, [byte[]]$info64.GetMethod('op_Implicit', $all).Invoke($null, [object[]]@($value64))))
}
$f = Details64 9
Check 'F64 the details of an item go out as kind 9 with all its values' ($f.Length -eq 80 -and (U16 $f 2) -eq 1008 -and (U32 $f 4) -eq 171 -and (U32 $f 8) -eq 410339 -and (U16 $f 12) -eq 1500 -and (U16 $f 14) -eq 7099 -and (U16 $f 16) -eq 9 -and
    $f[24] -eq 13 -and $f[25] -eq 3 -and $f[33] -eq 7 -and $f[34] -eq 5 -and $f[35] -eq 1 -and $f[36] -eq 200 -and $f[46] -eq 1 -and (U32 $f 52) -eq 30 -and (U16 $f 68) -eq 1)
Check 'F64 other unknown kinds are still refused' ($null -eq (Details64 4) -and $null -eq (Details64 10) -and $null -ne (Details64 3))
$last64 = $dbType.GetMethod('LoginTime', $all)
Check 'F64 the last login is read from the line of the character' ($last64.Invoke($null, [object[]]@('login: 1798070400')) -eq 1798070400 -and
    $last64.Invoke($null, [object[]]@(, $null)) -eq 0 -and @('', 'login: ', 'login: x', 'demon: 5' | Where-Object { $last64.Invoke($null, [object[]]@("$_")) -ne 0 }).Count -eq 0)
$bytes64 = @($notice64.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' -and $_.ReturnType -eq [byte[]] })[0]
$f = [byte[]]$bytes64.Invoke($null, [object[]]@($notice64.GetMethod('Create', $all).Invoke($null, [object[]]@([uint32]1798070400, $true))))
Check 'F64 the notice carries the time at 4 and names no other place' ($f.Length -eq 272 -and (U16 $f 2) -eq 2078 -and (U32 $f 4) -eq 1798070400 -and $f[8] -eq 0 -and $f[9] -eq 1)
Check 'F64 the client knows kind 9 and leaves out the place' ((Bytes4 0x3D60A3 4) -eq '43-64-7D-00' -and (Bytes4 0x217E5 6) -eq '80-7F-05-00-0F-84')
# F65: the FlameLit quest takes and gives what the original scripts 4452.npc to 4462.npc name, each step in one transaction.
$flame65 = $services.GetMethod('FlameRule', $all); $time65 = $services.GetMethod('FlameTime', $all)
function Flame65([uint32]$npc, [uint32]$option) { $a = [object[]]@($npc, $option, [uint32]0, [uint32]0); if ($flame65.Invoke($null, $a)) { "$($a[2])>$($a[3])" } else { '-' } }
$wrong65 = @(foreach ($npc in 4453..4462) {
    $m = [regex]::Match([IO.File]::ReadAllText((Join-Path (Split-Path $game.Location) "NPCs\$npc.npc")), 'Option == 0\)[\s\S]*?HasItem\((\d+)\)[\s\S]*?RemoveItem\((\d+)\)\s+Client\.AddItem\((\d+)\)')
    if (-not $m.Success -or $m.Groups[1].Value -ne $m.Groups[2].Value -or (Flame65 $npc 0) -ne "$($m.Groups[2].Value)>$($m.Groups[3].Value)" -or (Flame65 $npc 1) -ne '-') { $npc } })
Check "F65 the ten stones exchange the runes of the original scripts ($wrong65)" ($wrong65.Count -eq 0)
$taoist65 = [IO.File]::ReadAllText((Join-Path (Split-Path $game.Location) 'NPCs\4452.npc'))
Check 'F65 the Flame Taoist gives the first rune and the DragonBall as in the original script' ((Flame65 4452 2) -eq '729970>1088000' -and (Flame65 4452 3) -eq '0>729960' -and
    $taoist65 -match 'Option == 2\)[\s\S]*?RemoveItem\(729970\)\s+Client\.AddItem\(1088000\)[\s\S]*?Option == 3\)[\s\S]*?AddItem\(729960\)' -and
    @(@(4452, 0), @(4452, 1), @(4452, 4), @(4451, 0), @(4463, 0) | Where-Object { (Flame65 $_[0] $_[1]) -ne '-' }).Count -eq 0)
Check 'F65 the first rune is there on Sunday from 22:00 only' (@(@('2026-12-27 22:00', $true), @('2026-12-27 23:59', $true), @('2026-12-27 21:59', $false), @('2026-12-28 00:00', $false), @('2026-12-26 22:30', $false) |
    Where-Object { [bool]$time65.Invoke($null, [object[]]@([datetime]$_[0])) -ne $_[1] }).Count -eq 0)
function Light65([bool]$reject) {
    $db = New-Object FakeDb; $db.ItemRow = 5000002; if ($reject) { $db.RejectRead = 'AND ID=@id AND Position=0 AND Amount=@next' }
    $old = Item 5000002 729960 0 $false $false $false; $new = Item 5000009 729961 0 $false $false $false; $writes = [Array]::CreateInstance($writeType, 2)
    $writes.SetValue($writeType.GetConstructors($all)[0].Invoke([object[]]@($old.PSObject.BaseObject, [uint16]0, $null, $false, $null, [uint16]0, $true)), 0)
    $writes.SetValue($writeType.GetConstructors($all)[0].Invoke([object[]]@($new.PSObject.BaseObject, [uint16]0, [uint16]0, $true, $null, [uint16]0, $false)), 1)
    $rows = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'; $rows.Add([uint32]5000002, [uint16]0)
    $a = New-Object object[] 9; $a[0] = $db.PSObject.BaseObject; $a[1] = [uint32]10000043; $a[2] = $rows.PSObject.BaseObject; $a[3] = $writes; $a[4] = [Func[bool]] { $true }
    $r = $dbType.GetMethod('ExecuteInventoryTransaction', $all).Invoke($null, $a)
    "$r/$($db.Done)/$($db.RolledBack)/$(@($db.Log | Where-Object { $_ -match '^(DELETE FROM|INSERT INTO)' } | ForEach-Object { ($_ -split ' ')[0] }) -join '+')"
}
Check 'F65 the old rune goes and the next one comes in one transaction' ((Light65 $false) -eq 'Committed/True/False/DELETE+INSERT')
Check 'F65 without the next rune the old one stays' ((Light65 $true) -eq 'Rejected/False/True/DELETE+INSERT')
$flower70 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('BouquetNotice',$all)
foreach ($kind70 in 0..3) {
    $gift70 = $flower70.Invoke($null,[object[]]@([uint32]123,[uint32]456,'Sender','Receiver',[uint32]999,[uint32]$kind70))
    Check "F70 Canyon bouquet kind $kind70" ($gift70.Length -eq 68 -and [BitConverter]::ToUInt16($gift70,0) -eq 60 -and [BitConverter]::ToUInt16($gift70,2) -eq 1150 -and
        [BitConverter]::ToUInt32($gift70,8) -eq 123 -and [BitConverter]::ToUInt32($gift70,12) -eq 456 -and
        [Text.Encoding]::ASCII.GetString($gift70,16,6) -eq 'Sender' -and [Text.Encoding]::ASCII.GetString($gift70,32,8) -eq 'Receiver' -and
        [BitConverter]::ToUInt32($gift70,48) -eq 999 -and [BitConverter]::ToUInt32($gift70,52) -eq $kind70 -and [BitConverter]::ToUInt32($gift70,56) -eq ($kind70 + 1))
}
$guildK2 = $game.GetType('Albetros.Game.Structures+GuildAttr', $true)
$writeK2 = $guildK2.GetMethod('WriteMember', $all)
$memberK2 = New-Raw ($writeK2.GetParameters()[1].ParameterType)
$memberK2.Id = 77
$memberK2.GuildId = 42
$memberK2.Rank = 'GuildLeader'
$memberK2.JoinDate = 20261224
$dbK2 = New-Object FakeDb
$cmdK2 = $dbK2.CreateCommand()
[void]$writeK2.Invoke($null,[object[]]@($cmdK2,$memberK2))
Check 'K2 one complete leader row with quoted rank on insert and update' ($dbK2.Log.Count -eq 1 -and $cmdK2.CommandText.StartsWith('INSERT INTO guildattr SET id=@w0,') -and ([regex]::Matches($cmdK2.CommandText,'guild_id=@w1,`rank`=@w2,join_date=@w3')).Count -eq 2 -and $cmdK2.Parameters[0].Value -eq 77 -and $cmdK2.Parameters[1].Value -eq 42 -and $cmdK2.Parameters[2].Value -eq 1000 -and $cmdK2.Parameters[3].Value -eq 20261224)
$cmdK2 = $dbK2.CreateCommand()
[void]$dbType.GetMethod('WriteGuildPayment',$all).Invoke($null,[object[]]@($cmdK2,[uint32]77,'Founder','GuildK2',[long]31))
Check 'K2 retry reuses the founder payment line' ($cmdK2.CommandText.StartsWith('UPDATE bugs SET bug=@w0 WHERE id=@w1 AND user_id=@w2') -and $cmdK2.Parameters[0].Value -eq 'guild paid: GuildK2' -and $cmdK2.Parameters[1].Value -eq 31 -and $cmdK2.Parameters[2].Value -eq 77)
foreach ($k3Again in @($false,$true)) {
    $k3Ninja = Plan-Rebirth 55 3 '6000:4' -Second:$k3Again
    Check "Ninja keeps rank 4 TwofoldBlades (second=$k3Again)" ($null -ne $k3Ninja -and !(Ids $k3Ninja Removed) -and !(Ids $k3Ninja Reset))
    $k3Fire = Plan-Rebirth 145 5 '1010:1 1125:1 5001:1' -Second:$k3Again
    $k3Warrior = Plan-Rebirth 25 1 '1040:1 10470:1' -Second:$k3Again
    Check "Fire keeps Lightning, Volcano and SpeedLightning ranks (second=$k3Again)" ($null -ne $k3Fire -and !(Ids $k3Fire Removed) -and !(Ids $k3Fire Reset))
    Check "Warrior keeps Roar and ShieldBlock ranks (second=$k3Again)" ($null -ne $k3Warrior -and !(Ids $k3Warrior Removed) -and !(Ids $k3Warrior Reset))
}
$expiryK4 = $game.GetType('Albetros.Game.Player', $true).GetMethod('BlessExpiry', $all)
$nowK4 = [datetime]'2026-12-24T12:00:00'
Check 'K4 Bless grants three seconds per second from expired time' ($expiryK4.Invoke($null,[object[]]@($nowK4,$nowK4.AddSeconds(-10),[int]2)) -eq $nowK4.AddSeconds(6))
Check 'K4 Bless adds to remaining Lucky Time up to two hours' ($expiryK4.Invoke($null,[object[]]@($nowK4,$nowK4.AddSeconds(7199),[int]1)) -eq $nowK4.AddHours(2))
$transferW3 = $game.GetType('Albetros.Game.Database',$true).GetMethod('ArenaTransfer',$all)
Check 'W3 Albetros three percent of loser points truncates' ($transferW3.Invoke($null,[object[]]@(1500)) -eq 45 -and $transferW3.Invoke($null,[object[]]@(1499)) -eq 44 -and $transferW3.Invoke($null,[object[]]@(33)) -eq 0)
$moonFloor = $newMaps[1100]
$starterFloor = $newMaps[1010]
Check 'Moon Platform accepts logged jumps and step but rejects the gap' (
    $moonFloor.Check(177,171) -and $moonFloor.Check(151,167) -and $moonFloor.Check(150,143) -and
    $moonFloor.Check(116,120) -and -not $moonFloor.Check(149,165))
Check 'starter stand includes its anchor and excludes the old outer corner' (
    $starterFloor.Check(49,96) -and $starterFloor.Check(48,95) -and -not $starterFloor.Check(47,94))
# JM1: the three places of the log of 25 Dec are anchors of islands with three closed corners; 165,141 is no part of any island.
$dreamJM1 = $newMaps[1012]
Check 'JM1 Dreamland lets a player onto the corner of an island where the client lets him go' (
    $dreamJM1.Check(229,195) -and $dreamJM1.Check(171,145) -and $dreamJM1.Check(157,134))
Check 'JM1 Dreamland keeps the other corners and the air between the islands closed' (
    -not $dreamJM1.Check(226,192) -and -not $dreamJM1.Check(226,195) -and -not $dreamJM1.Check(229,192) -and
    -not $dreamJM1.Check(168,142) -and -not $dreamJM1.Check(154,131) -and -not $dreamJM1.Check(165,141))
Check 'JM1 BoldBoy and Daniel can be reached' ((Free-On 1012 522 528) -and (Free-On 1012 156 166))
$loadOrder = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Kernel.cs'))
Check 'P8 map records loaded before tinter placement' ($loadOrder -match 'Database\.PullMapTypes\(\);[\s\S]*Database\.PullNpcs\(\);')
$roomsMethod = $game.GetType('Albetros.Game.Database',$true).GetMethod('AddPokerRooms',$all)
$rooms = [Activator]::CreateInstance($roomsMethod.GetParameters()[0].ParameterType)
$marketRow = [Activator]::CreateInstance($rooms.GetType().GetGenericArguments()[1])
$marketRow.MapID = [uint32]1036
$rooms.Add([uint32]1036,$marketRow)
$roomsMethod.Invoke($null,[object[]](,$rooms))
$roomsMethod.Invoke($null,[object[]](,$rooms))
$regularRoom = $rooms[[uint32]1858]
$vipRoom = $rooms[[uint32]1860]
Check 'P10 both rooms registered once with Albetros entry points' ($rooms.Count -eq 3 -and $regularRoom.DocID -eq 1858 -and $regularRoom.StartX -eq 56 -and $regularRoom.StartY -eq 64 -and $vipRoom.DocID -eq 1860 -and $vipRoom.StartX -eq 57 -and $vipRoom.StartY -eq 63 -and $rooms[[uint32]1036].MapID -eq 1036 -and (Goes 6299 1) -eq '1036 211 196')
$vipCityW2 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('VipWarehouseCity',$all)
foreach ($tierW2 in 0..7) {
    $citiesW2 = @(1002,1036,1000,1020,1015,1011,1213,9999 | Where-Object {
        $vipCityW2.Invoke($null,[object[]]@([byte]$tierW2,[uint32]$_))
    })
    $expectedW2 = @('', '1002,1036', '1002,1036,1000', '1002,1036,1000,1020', '1002,1036,1000,1020,1015', '1002,1036,1000,1020,1015,1011', '1002,1036,1000,1020,1015,1011,1213', '')
    Check "W2 remote warehouse cities VIP $tierW2" (($citiesW2 -join ',') -eq $expectedW2[$tierW2])
}
$arenaV4 = $game.GetType('Albetros.Game.ArenaQualifier',$true)
$startV4 = $arenaV4.GetMethod('PageStart',$all)
Check 'V4 six fights or ten ranks per page' ($startV4.Invoke($null,[object[]]@([uint16]2,6)) -eq 6 -and $startV4.Invoke($null,[object[]]@([uint16]3,10)) -eq 20)
foreach ($pageV4 in 0,1,65535) {
    $listV4 = $arenaV4.GetMethod('BuildPacket',$all).Invoke($null,[object[]]@([uint16]$pageV4))
    Check "V4 empty fight page $pageV4 never underflows" ($listV4.Length -eq 36 -and [BitConverter]::ToUInt16($listV4,2) -eq 2206 -and [BitConverter]::ToUInt32($listV4,24) -eq 0)
}
# First asset of the owner's RAR, SHA256 from the approved V10 manifest.
$root12 = [IO.Path]::Combine([IO.Path]::GetTempPath(), 'ce-repair-' + [Guid]::NewGuid().ToString('N'))
$restore12 = $launcher3.GetMethod('RestoreMember',$all)
$file12 = "$root12\ani\brave.ani"
$hash12 = '81DBFCB0630B29BC63130DA951CD430C3520F2B7075883D2269CD0960839840F'
$args12 = [object[]]@('D:\CQ GPT\conqer clients\-NewGeneration-.rar',$root12,'ani\brave.ani',$hash12)
try {
    [void][IO.Directory]::CreateDirectory("$root12\update-state")
    $restore12.Invoke($null,$args12)
    Check 'L12 restores a missing asset' ((Get-FileHash -LiteralPath $file12).Hash -eq $hash12)
    [IO.File]::WriteAllText($file12,'damaged')
    $args12[3] = '0' * 64
    $refused12 = $false
    try { $restore12.Invoke($null,$args12) } catch { $refused12 = $_.Exception.GetBaseException().Message -like '*required version*' }
    Check 'L12 wrong manifest hash preserves the previous file' ($refused12 -and [IO.File]::ReadAllText($file12) -eq 'damaged')
    $args12[3] = $hash12
    $restore12.Invoke($null,$args12)
    Check 'L12 replaces damaged bytes' ((Get-FileHash -LiteralPath $file12).Hash -eq $hash12)
} finally { [IO.Directory]::Delete($root12,$true) }
$table73 = $game.GetType('Albetros.Game.SpellTable',$true)
$load73 = $table73.GetMethod('AddTrojanRanks',$all)
$load73.Invoke($null,$null)
$r73 = $table73.GetField('SpellInformations',$all).GetValue($null)
$cross73 = $r73[[uint16]11980][[byte]0]
$load73.Invoke($null,$null)
Check 'F73 Trojan ranks preserve existing records' ([object]::ReferenceEquals($cross73,$r73[[uint16]11980][[byte]0]) -and $r73[[uint16]11960].Count -eq 10 -and $r73[[uint16]11970].Count -eq 1 -and $r73[[uint16]11980].Count -eq 7 -and $r73[[uint16]11990].Count -eq 10)
Check 'F73 BreathFocus and SuperCyclone' ($r73[[uint16]11960][[byte]9].Power -eq 20 -and $r73[[uint16]11970][[byte]0].Status -eq 150 -and $r73[[uint16]11970][[byte]0].NeedXP -eq 1)
Check 'F73 FatalCross and MortalStrike' ($cross73.Distance -eq 17 -and $cross73.UseStamina -eq 25 -and $cross73.NeedExperience -eq 300000 -and $r73[[uint16]11990][[byte]9].Percent -eq 42 -and $r73[[uint16]11990][[byte]9].Power -eq 30230)
$ground13 = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Add-GroundItems.ps1') -Raw
Check 'L13 ground setup excludes escrow and clan tables from base count' ($ground13.Contains("AND LOWER(TABLE_NAME) NOT IN ('grounditemescrow','clan','clanmember','clanrelation','detaineditem');") -and $ground13.Contains("(Ask `$tables) -ne '42'"))
$teamW5 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('InitialTeamQualifierStats',$all)
$queryW5 = [byte[]]::new(52)
$queryW5[0]=44; $queryW5[2]=197; $queryW5[3]=8; $queryW5[8]=3; $queryW5[20]=99
foreach ($tierW5 in @(@(69,0),@(70,1500),@(90,2200),@(100,2700),@(110,3200),@(120,4000))) {
    $replyW5 = $teamW5.Invoke($null,[object[]]@($queryW5,$tierW5[0],[uint32]83000,[uint32]70000))
    Check "W5 initial team stats level $($tierW5[0])" ($replyW5.Length -eq 52 -and [BitConverter]::ToUInt16($replyW5,2) -eq 2245 -and $replyW5[8] -eq 0 -and $replyW5[20] -eq 0 -and [BitConverter]::ToUInt32($replyW5,28) -eq 83000 -and [BitConverter]::ToUInt32($replyW5,32) -eq 70000 -and [BitConverter]::ToUInt32($replyW5,36) -eq $tierW5[1])
}
$queryW5[0]=48
Check 'W5 rejects mismatched length' ($null -eq $teamW5.Invoke($null,[object[]]@($queryW5,120,[uint32]0,[uint32]0)))
$buyC1 = $game.GetType('Albetros.Game.Player',$true).GetMethod('ArenaPurchaseBalance',$all)
Check 'C1 original arena price and inclusive cap' ($buyC1.Invoke($null,[object[]]@(1500,[uint32]9000000)) -eq 3000 -and $buyC1.Invoke($null,[object[]]@(0,[uint32]9000000)) -eq 1500)
Check 'C1 reject insufficient silver or excess points' ($buyC1.Invoke($null,[object[]]@(0,[uint32]8999999)) -eq -1 -and $buyC1.Invoke($null,[object[]]@(1501,[uint32]9000000)) -eq -1)
foreach ($marriageRowCount in 0,1,2) {
    $wedding = New-Object FakeDb
    $wedding.MarriageRows = $marriageRowCount
    $saved = $dbType.GetMethod('SaveMarriage', $all).Invoke($null, [object[]]@($wedding.PSObject.BaseObject,[uint32]101,'Alice',[uint32]102,'Bob'))
    Check "LoveStone commits only two single spouses ($marriageRowCount matched)" ($saved -eq ($marriageRowCount -eq 2) -and $wedding.Done -eq $saved -and $wedding.RolledBack -ne $saved -and ($wedding.Log -join ' ') -match "WHERE Spouse='None'")
}
# E1: acceptance starts the duel. The next interaction is with the arena exit.
$npcDirE1 = Join-Path (Split-Path $game.Location) 'NPCs'
$duelE1 = [IO.File]::ReadAllBytes((Join-Path $npcDirE1 '31.npc'))
$menuE1 = [Text.Encoding]::ASCII.GetString($duelE1)
$exitE1 = [IO.File]::ReadAllText((Join-Path $npcDirE1 '10.npc'))
Check 'NPC 31 offers duel or cancel and acceptance starts DuelistSession' (
    $rules.GetMethod('NativeRecipeScriptMatches',$all).Invoke($null,[object[]]@([uint32]31,$duelE1)) -and
    (([regex]::Matches($menuE1,'Link\("[^"]+", (\d+)\)') | ForEach-Object { $_.Groups[1].Value }) -join ',') -eq '1,255' -and
    $menuE1 -match 'if\(Option == 1\):\s+Client\.DuelistSession\(\)\s+return 0')
Check 'NPC 10 clears the duel and returns to Twin City' ($exitE1 -match 'if\(Option == 0\):\s+Client\.Duelist = None\s+Teleport\(438,382,1002\)')
$birdE3 = [IO.File]::ReadAllBytes((Join-Path $npcDirE1 '2005.npc'))
$denyE3 = $rules.GetMethod('NativeQuestHelperDenied',$all)
Check 'Bird Island opens the verified Albetros dialogue only' (
    $rules.GetMethod('NativeRecipeScriptMatches',$all).Invoke($null,[object[]]@([uint32]2005,$birdE3)) -and
    -not $denyE3.Invoke($null,[object[]]@([uint32]2005,[uint32]0)) -and
    $quest.Invoke($null,[object[]]@([uint32]2005,[uint32]0)) -and
    $denyE3.Invoke($null,[object[]]@([uint32]2005,[uint32]1)) -and
    $denyE3.Invoke($null,[object[]]@([uint32]2005,[uint32]2)) -and
    [Text.Encoding]::ASCII.GetString($birdE3) -match '(?s)Option == 0.*Bird Island.*Face\(57\)\s+Finish\(\)')
$expectedRoot = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
foreach ($loaded in @($game,$server1)) {
    Check "RUN1 $($loaded.GetName().Name) loaded from $expectedRoot" ((Get-Item -LiteralPath $loaded.Location).Directory.Parent.Name -eq $expectedRoot)
}
$embedEM1 = $playerType.GetMethod('PlanNativeEmbed', $all)
function Embed-EM1([uint32]$gear, [uint32]$stone, [byte]$slot, [byte]$one, [byte]$two, [bool]$remove = $false) {
    $argsEM1 = [object[]]@($gear, $stone, $slot, $remove, $one, $two)
    $reasonEM1 = $embedEM1.Invoke($null, $argsEM1)
    if ($reasonEM1) { return $reasonEM1 }
    $argsEM1[4..5] -join '/'
}
Check 'EM1 removing the first gem slides the second into its place' ((Embed-EM1 410005 0 1 11 1 $true) -eq '1/255')
Check 'EM1 removing the second preserves the first and both sockets' ((Embed-EM1 410005 0 2 11 1 $true) -eq '11/255')
Check 'EM1 one socket stays one' ((Embed-EM1 410005 0 1 11 0 $true) -eq '255/0' -and (Embed-EM1 410005 700011 2 11 0) -match 'no second')
Check 'EM1 fill in order without replacing a gem' ((Embed-EM1 410005 700011 2 255 255) -eq '11/255' -and (Embed-EM1 410005 700001 2 11 255) -eq '11/1' -and (Embed-EM1 410005 700001 1 11 255) -match 'filled')
Check 'EM1 missing or invalid gem' ((Embed-EM1 410005 0 1 255 0) -match 'inventory' -and (Embed-EM1 410005 700004 1 255 0) -match 'does not fit')
foreach ($tierEM1 in 1..3) {
    $thunderEM1 = 700100 + $tierEM1
    $gloryEM1 = 700120 + $tierEM1
    Check "EM1 fan and tower tier $tierEM1" ((Embed-EM1 201009 $thunderEM1 1 255 0) -eq "$($tierEM1+100)/0" -and
        (Embed-EM1 202009 $gloryEM1 1 255 0) -eq "$($tierEM1+120)/0" -and
        (Embed-EM1 201009 $gloryEM1 1 255 0) -match 'does not fit' -and (Embed-EM1 202009 $thunderEM1 1 255 0) -match 'does not fit' -and
        (Embed-EM1 201009 700011 1 255 0) -match 'does not fit' -and (Embed-EM1 410005 $gloryEM1 1 255 0) -match 'does not fit' -and (Embed-EM1 410005 $thunderEM1 1 255 0) -match 'does not fit')
}
$noticeEM1 = $gemDecode.DeclaringType.GetMethod('NativeGemNotice', $all)
function Notice-EM1([bool]$remove, [byte]$slot, [byte]$first) {
    $noticeEM1.Invoke($null, [object[]]@($remove, $slot, $first))
}
Check 'EM1 reselect equipment before Remove after either insert' ((Notice-EM1 $false 1 11) -match 'double-click.*select it again.*destroys' -and (Notice-EM1 $false 2 11) -match 'double-click.*select it again.*destroys')
Check 'EM1 report a shift only when socket 1 still holds a gem after removing its gem' ((Notice-EM1 $true 1 1) -match 'moved to socket 1' -and (Notice-EM1 $true 1 255) -eq 'Gem removed from socket 1.' -and (Notice-EM1 $true 2 11) -eq 'Gem removed from socket 2.')
Check 'RL2 writer and reserve, CH1 one check and one release for each change' ((& "$PSScriptRoot\Test-RelayQuota.ps1") -eq 'RELAY_QUOTA=PASS')
$entryB5 = $game.GetType('Albetros.Game.Handler',$true).GetMethod('CanEnterLabyrinth',$all)
Check 'B5 1152 entry starts at level 70' (
    !$entryB5.Invoke($null,@([byte]69)) -and $entryB5.Invoke($null,@([byte]70)) -and
    $entryB5.Invoke($null,@([byte]130)))
$decodePM1 = $game.GetType('Albetros.Game.Packet.DataPacket',$true).GetMethod('TryDecodeNativeLogin',$all)
$replyPM1 = $game.GetType('Albetros.Game.Player',$true).GetMethod('NativeModeReply',$all)
function ModeReply-PM1([uint32]$mode) {
    [byte[]]$frame = New-Object byte[] 50
    $frame[0] = 42; [BitConverter]::GetBytes([uint16]10010).CopyTo($frame,2); $frame[24] = 96
    [BitConverter]::GetBytes([uint32]1000001).CopyTo($frame,8)
    [BitConverter]::GetBytes($mode).CopyTo($frame,12); $frame[28] = 99
    $argsPM1 = [object[]]@($frame,[uint32]1000001,$null)
    if (!$decodePM1.Invoke($null,$argsPM1)) { return 'refused' }
    $reply = $replyPM1.Invoke($null,[object[]]@($argsPM1[2].Id,$argsPM1[2].Data1))
    if ($reply.Id -eq 1000001 -and [int]$reply.Action -eq 96 -and !$reply.Data3) { return $reply.Data1 }
    return 'bad reply'
}
Check 'PM1 direct modes use a clean action 96' (((0..5 | ForEach-Object { ModeReply-PM1 $_ }) -join ',') -eq '0,1,2,3,4,5')
Check 'PM1 wrap after Guild and reject unknown commands' (((6,7,8,9,10,65536 | ForEach-Object { ModeReply-PM1 $_ }) -join ',') -eq '0,0,0,0,refused,refused')
$goodGC4 = '/testnpc 100','/testmob 1'
$badGC4 = '/testnpc 0','/testnpc 65536','/testmob -1','/testmob 4294967296','/testnpc','/testmob 1 extra'
Check 'GC4 private previews require GM and one positive mesh or monster ID' (
    -not @($goodGC4 | Where-Object { (Ask-Gm $_) -ne 'Allowed' -or (Ask-Gm $_ Player) -ne 'Denied' }) -and
    -not @($badGC4 | Where-Object { (Ask-Gm $_) -ne 'Usage' }))
$previewGC4 = $playerType.GetMethod('PrivatePreviewFrame',$all)
$npcGC4 = $previewGC4.Invoke($null,@($false,[uint32]1,[uint32]100,[uint16]40,[uint16]50))
$mobGC4 = $previewGC4.Invoke($null,@($true,[uint32]500000,[uint32]100,[uint16]40,[uint16]50))
Check 'GC4 native preview mesh, flag, monster identity and life' (
    [BitConverter]::ToUInt16($npcGC4,20) -eq 100 -and $npcGC4[22] -eq 2 -and
    [BitConverter]::ToUInt32($mobGC4,12) -eq 500000 -and [BitConverter]::ToUInt16($mobGC4,94) -eq 100)
$folderTS1 = Join-Path ([IO.Path]::GetTempPath()) ('ce-gates-' + [Guid]::NewGuid().ToString('N'))
try {
    $stageTS1 = $giver3.GetMethod('StageCityGates',$all)
    $argsTS1 = [object[]]@([string]$folderTS1,[IO.Path]::GetDirectoryName($server1.Location))
    $stageTS1.Invoke($null,$argsTS1)
    $datTS1 = Join-Path $folderTS1 'files\ini\itemtype.dat'
    $controlRC1 = Join-Path $folderTS1 'files\ani\Control.Ani'
    $framesRC1 = [IO.File]::ReadAllText($controlRC1,[Text.Encoding]::ASCII)
    [IO.File]::WriteAllText($controlRC1,'owner')
    Check 'TS1 staged client table matches the generated gate update' ((Get-FileHash $datTS1).Hash -eq $server1.GetType('GateUpdatePin').GetField('Hash',$all).GetRawConstantValue())
    $currentTS1 = (Get-FileHash $datTS1).Hash
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "..\$relayOutput\TS1-before-MA1.dat") -Destination $datTS1 -Force
    $previousTS1 = (Get-FileHash $datTS1).Hash
    $stageTS1.Invoke($null,$argsTS1)
    Check 'MA1 upgrades the original TS1 seed to the pinned ToughDrill table' (
        $previousTS1 -eq '148A02131DE729CC198DE08130A7F50D592DCC0AD22B21E3F47A152FEADED298' -and
        $previousTS1 -ne $currentTS1 -and (Get-FileHash $datTS1).Hash -eq $currentTS1)
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "..\$relayOutput\TS1-before-MA1.dat") -Destination $datTS1 -Force
    [IO.File]::SetAttributes($datTS1,[IO.FileAttributes]::ReadOnly)
    $stageTS1.Invoke($null,$argsTS1)
    Check 'MA1 upgrades a read-only TS1 seed' ((Get-FileHash $datTS1).Hash -eq $currentTS1)
    [IO.File]::WriteAllText($datTS1,'owner')
    $stageTS1.Invoke($null,$argsTS1)
    Check 'TS1 keeps owner changes' ([IO.File]::ReadAllText($datTS1) -ceq 'owner')
    Check 'RC1 keeps owner shop art' ([IO.File]::ReadAllText($controlRC1) -ceq 'owner')
} finally { if (Test-Path -LiteralPath $folderTS1) { Remove-Item -LiteralPath $folderTS1 -Recurse -Force } }
$windowNE3 = $rules.GetMethod('StabilizerWindow',$all)
Check 'NE3 Albetros 7538 and 7763 plus Canyon 9171860' (
    $windowNE3.Invoke($null,@([uint32]7538,[uint32]1)) -eq 448 -and
    $windowNE3.Invoke($null,@([uint32]7763,[uint32]1)) -eq 455 -and
    $windowNE3.Invoke($null,@([uint32]7763,[uint32]2)) -eq 459 -and
    !$windowNE3.Invoke($null,@([uint32]7538,[uint32]2)) -and !$windowNE3.Invoke($null,@([uint32]7763,[uint32]255)))

$priceNE3 = $playerType.GetMethod('MarketPrice',$all)
Check 'NE3 Market preview names the next item, required level and exact material count' (
    $priceNE3.Invoke($null,@('Blade',125,1,$true)) -eq 'Blade (level 125) costs 1 DragonBall.' -and
    $priceNE3.Invoke($null,@('Ring',90,3,$false)) -eq 'Ring (level 90) costs 3 Meteors.')
$villageNE9 = $game.GetType('Albetros.Game.NpcServices',$true)
$adviceNE9 = $villageNE9.GetMethod('VillageAdvice',$all)
Check 'NE9 village guides distinguish five classes' (@(10,20,40,50,100 | ForEach-Object { $jobNE9 = $_
    $adviceNE9.Invoke($null,@([uint32]10004,[byte]$jobNE9))
    $adviceNE9.Invoke($null,@([uint32]10009,[byte]$jobNE9))
} | Sort-Object -Unique).Count -eq 10)
$planNE9 = $game.GetType('Albetros.Game.Database+ClassNpcChange',$true)
$forNE9 = $planNE9.GetMethod('For',$all)
$spellNE9 = $game.GetType('Albetros.Game.Structures+ProficiencySpellStructure',$true)
$knownNE9 = [Activator]::CreateInstance([Collections.Generic.Dictionary[int,int]].GetGenericTypeDefinition().MakeGenericType([type[]]@([uint16],$spellNE9)))
function Get-VillageLessonNE9([byte]$job) {
    $lesson = $forNE9.Invoke($null,[object[]]@([uint32]10055,[uint32]1,$job,[byte]1,$knownNE9.PSObject.BaseObject))
    if ($lesson) { $planNE9.GetField('Skills',$all).GetValue($lesson) -join ',' }
}
$wrongNE9 = Get-VillageLessonNE9 10
$bothNE9 = Get-VillageLessonNE9 100
$knownNE9.Add([uint16]1000,[Activator]::CreateInstance($spellNE9))
$cureNE9 = Get-VillageLessonNE9 100
$knownNE9.Add([uint16]1005,[Activator]::CreateInstance($spellNE9))
Check 'NE9 TaoistStar teaches only missing spells to new Taoists' ($bothNE9 -eq '1000,1005' -and $cureNE9 -eq '1005' -and !(Get-VillageLessonNE9 100) -and !$wrongNE9)
$gatherNE5 = $services.GetMethod('CanGatherHerb',$all)
Check 'NE5 both plants share the level and twelve-herb limits' ($gatherNE5.Invoke($null,@([uint32]6281,70,$false)) -and
    $gatherNE5.Invoke($null,@([uint32]6285,70,$false)) -and !$gatherNE5.Invoke($null,@([uint32]6281,69,$false)) -and !$gatherNE5.Invoke($null,@([uint32]6285,70,$true)))
Check 'NE6/NE7 Joe, BoldBoy, Ye Sheng, peddler and three doors route to native dialogs' (@(600002,8396,4569,4579,4575,4576,4577 | Where-Object { !$services.GetMethod('Handles',$all).Invoke($null,@([uint32]$_)) }).Count -eq 0)
$windWT1 = $services.GetMethod('WindTaoistNpc',$all).Invoke($null,@())
Check 'WT1 WindTaoist at the Bird Island quest marker' ($windWT1.UID -eq 8519 -and $windWT1.MapID -eq 1015 -and $windWT1.X -eq 734 -and $windWT1.Y -eq 624 -and $windWT1.Mesh -eq 10400 -and $services.GetMethod('Handles',$all).Invoke($null,@([uint32]8519)))
$bagWT1 = $services.GetMethod('WindMaterials',$all)
Check 'WT1 level limits and missing materials' ($bagWT1.Invoke($null,@(85,$false,$false,$false)) -match 'levels' -and $bagWT1.Invoke($null,@(86,$true,$true,$false)) -match 'Rice Paper.*Storekeeper' -and $bagWT1.Invoke($null,@(106,$true,$true,$true)) -match 'all three' -and $bagWT1.Invoke($null,@(107,$true,$true,$true)) -match 'levels')
$heroCO1 = New-Raw $playerType
$gearCO1 = New-Raw $equipType
Set-Field $heroCO1 Equipment $gearCO1
Set-Field $heroCO1 _profession ([byte]135)
$coolCO1 = $playerType.GetMethod('CoolCommand',$all)
$nowCO1 = [DateTime]::UtcNow
$bareCO1 = $coolCO1.Invoke($heroCO1,@($nowCO1,$true))
$gearCO1.Armor = Item 1 132009 0 $false $false $false
$gearCO1.Garment = Item 2 181305 0 $false $false $false
Check 'CO1 WaterSaint robe under garment and five second cooldown' ($bareCO1 -eq 230 -and
    $coolCO1.Invoke($heroCO1,@($nowCO1,$false)) -eq 230 -and
    $coolCO1.Invoke($heroCO1,@($nowCO1,$true)) -eq 0x008700e6 -and
    $coolCO1.Invoke($heroCO1,@($nowCO1.AddMilliseconds(4999),$true)) -eq 230)
foreach ($slotCO1 in 'Headgear','Necklace','Ring','Boots') { $gearCO1.$slotCO1 = $gearCO1.Armor }
$gearCO1.WeaponR = Item 3 410009 0 $false $false $false
$singleCO1 = $coolCO1.Invoke($heroCO1,@($nowCO1.AddSeconds(5),$true))
$gearCO1.WeaponR = Item 4 500009 0 $false $false $false
Set-Field $heroCO1 _profession ([byte]45)
Check 'CO1 empty offhand requires two hands for full effect' ($singleCO1 -eq 0x008700e6 -and
    $coolCO1.Invoke($heroCO1,@($nowCO1.AddSeconds(10),$true)) -eq 0x012d00e6)
$dbLB2 = $game.GetType('Albetros.Game.Database')
$rowsLB2 = $dbLB2.GetField('LabyrinthBosses',$all).GetValue($null)
$bossLB2 = $dbLB2.GetMethod('IsLabyrinthBoss',$all)
$scheduleLB2 = foreach ($iLB2 in 0..3) {
    if ($bossLB2.Invoke($null,[object[]]@([uint32]$rowsLB2[$iLB2,8]))) {
        @(foreach ($colLB2 in 0,1,2,5,6,8) { $rowsLB2[$iLB2,$colLB2] }) -join '/'
    }
}
Check 'LB2 one twelve-hour boss per floor and no Minotaur boss' ($rowsLB2.GetLength(0) -eq 4 -and
    ($scheduleLB2 -join ',') -eq '1351/218/133/1/43200/3143,1352/504/622/1/43200/3146,1353/192/154/1/43200/3149,1354/188/333/1/43200/3156' -and
    !$bossLB2.Invoke($null,[object[]]@([uint32]3155)))
$lootLB2 = $game.GetType('Albetros.Game.Monster').GetMethod('LabyrinthBossDrop',$all)
$itemsLB2 = foreach ($actionLB2 in 1050030,1050045,1050060,1050110) {
    foreach ($drawLB2 in 0..7) { $lootLB2.Invoke($null,[object[]]@([uint32]$actionLB2,$drawLB2)) }
}
Check 'LB2 Canyon boss equipment and token or diamond draws' (($itemsLB2 -join ',') -eq '150076,152086,160076,120086,900006,121086,113016,721537,131036,133026,130036,134036,111046,114046,117046,721538,150097,152107,160097,120097,900027,121097,113027,721539,131057,133037,130057,134057,111057,114057,117057,721536')
$registryLB2 = $kernel.GetField('Monsters',$all)
$savedLB2 = $registryLB2.GetValue($null)
$worldLB2 = [Activator]::CreateInstance($registryLB2.FieldType)
foreach ($floorLB2 in 1351..1354) {
    $idLB2 = [uint32]$floorLB2
    $mobLB2 = New-Raw $monster11
    $mobLB2.Boss = $true
    $mobLB2.Map = [Activator]::CreateInstance($floorMap,[object[]]@($idLB2,$idLB2))
    $worldLB2[$idLB2] = $mobLB2.PSObject.BaseObject
}
try {
    $registryLB2.SetValue($null,$worldLB2)
    $ridesLB2 = foreach ($optionLB2 in 2..5) { Goes 7764 $optionLB2 }
    Check 'LB2 /boss lists all four floors but 7764 offers no Labyrinth rides' (
        @($services.GetMethod('WorldBosses',$all).Invoke($null,@())).Count -eq 4 -and
        @($services.GetMethod('SenderBosses',$all).Invoke($null,@())).Count -eq 0 -and
        ($ridesLB2 -join ',') -eq 'nowhere,nowhere,nowhere,nowhere')
} finally { $registryLB2.SetValue($null,$savedLB2) }
$guideCA1 = $game.GetType('Albetros.Game.Handler',$true).GetMethod('PokerGuide',$all)
function ReadPokerGuideCA1([uint32]$npc,[uint32]$option) {
    $guideCA1.Invoke($null,[object[]]@($null,$npc,$option))
}
$silverCA1 = ReadPokerGuideCA1 6298 3
$cpCA1 = ReadPokerGuideCA1 6299 3
Check 'CA1 each hostess explains her currency and leaves travel to the verified script' (
    $silverCA1.MsgLines[0] -match 'silver' -and $cpCA1.MsgLines[0] -match 'CPs' -and
    ($silverCA1.Options.Option -join ',') -eq '4,5,255' -and ($cpCA1.MsgLines -join '') -match '2 to 9.*1%' -and
    $null -eq (ReadPokerGuideCA1 6298 1) -and $null -eq (ReadPokerGuideCA1 6299 2) -and $null -eq (ReadPokerGuideCA1 6297 3))
Check 'CA1 blind sizes, limits, fold timer and side pots' (
    ((ReadPokerGuideCA1 6298 4).MsgLines -join '') -match 'half.*full minimum.*Fixed Limit.*No Limit' -and
    ((ReadPokerGuideCA1 6299 5).MsgLines -join '') -match '30 seconds.*side pot')
$studentCA2 = New-Raw $playerType
function PlayLessonCA2([uint32]$choice) {
    $guideCA1.Invoke($null,[object[]]@($studentCA2,[uint32]6298,$choice)).MsgLines -join ''
}
Check 'CA2 practice call, bet and checks reach showdown' (
    (PlayLessonCA2 7) -match 'Pre-flop.*Pot 15000' -and (PlayLessonCA2 8) -match 'Flop.*Pot 30000' -and
    (PlayLessonCA2 9) -match 'Turn.*Pot 60000' -and (PlayLessonCA2 8) -match 'River' -and
    (PlayLessonCA2 8) -match 'showdown.*Main pot 60000' -and -not (PlayLessonCA2 8))
Check 'CA2 practice fold and fresh all-in with capped blind' (
    (PlayLessonCA2 7) -and (PlayLessonCA2 9) -match 'Flop' -and (PlayLessonCA2 11) -match 'folded.*20000' -and
    (PlayLessonCA2 7) -and (PlayLessonCA2 10) -match 'Main pot 60000.*Side pot 40000')
function Get-PhoenixNoticeFX8([uint32]$xp) {
    $prior = [Activator]::CreateInstance($progress, [object[]]@([uint16]5030, [uint16]0, $xp))
    $values = [object[]]@($prior.PSObject.BaseObject, [uint32]225, [uint32]20240, $false, $null)
    if (!$playerType.GetMethod('TryAdvanceNativeProgress',$all).Invoke($null,$values)) { throw 'FX8 Phoenix award failed' }
    $playerType.GetMethod('WeaponRankMessage',$all).Invoke($null,[object[]]@($values[0],$values[4]))
}
Check 'FX8 Phoenix announces rank one only at 20240 XP' (!(Get-PhoenixNoticeFX8 20014) -and (Get-PhoenixNoticeFX8 20015) -eq 'Phoenix reached level 1!')
& (Join-Path $PSScriptRoot 'Test-SK10.ps1')
$trainingSK9 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('TrainingExpReply',$all)
$requestSK9 = [byte[]]::new(28)
[BitConverter]::GetBytes([uint16]20).CopyTo($requestSK9,0)
[BitConverter]::GetBytes([uint16]1036).CopyTo($requestSK9,2)
$requestSK9[4] = 77
$requestSK9[12] = 99
$requestSK9[16] = 88
foreach ($modeSK9 in 0,1,2) {
    $requestSK9[8] = $modeSK9
    $replySK9 = $trainingSK9.Invoke($null,(,$requestSK9))
    Check "SK9 training $modeSK9 returns a query without client XP" (
        $replySK9.Length -eq 28 -and [BitConverter]::ToInt64($replySK9,0) -eq [BitConverter]::ToInt64($requestSK9,0) -and
        [BitConverter]::ToInt32($replySK9,8) -eq 0 -and [BitConverter]::ToInt64($replySK9,12) -eq 0)
}
$requestSK9[8] = 3
Check 'SK9 ignores client training alerts' ($null -eq $trainingSK9.Invoke($null,(,$requestSK9)))
if ($failed) { "NATIVE_ITEMS=$($count - $failed)/$count"; exit 1 }
$service = $game.GetType('Albetros.Game.Database+PaidNpcService', $true)
$travel = $service.GetMethod('FreeTravelFor', $all)
Check 'F66 event exit and Labyrinth match the scripts' ((Goes 950 1) -eq '1002 439 383' -and (Goes 1152 8) -eq '1351 15 127' -and (Goes 1152 5) -eq 'nowhere')
Check 'F66 gate entry travels and gate switches do not' ((Goes 6701 1) -eq '1038 162 199' -and (Goes 6702 1) -eq '1038 209 177' -and (Goes 6701 2) -eq 'nowhere' -and (Goes 6702 2) -eq 'nowhere')
function RemoveProgress67([bool]$prof, [bool]$stale) {
    $db = New-Object FakeDb
    if ($stale) { $db.RejectRead = 'AND Level=@oldRank AND Exp=@oldExp' }
    $id = if ($prof) { 0 } else { 1000 }
    $table = if ($prof) { 'proficiency' } else { 'skills' }
    $prior = [Activator]::CreateInstance($progress, [object[]]@([uint16]$id, [uint16]1, [uint32]7))
    $change = $plan.GetMethod('ForRemoval', $all).Invoke($null, [object[]]@([byte]15, [byte]120, $prof, $prior.PSObject.BaseObject))
    $a = [object[]]@($db.PSObject.BaseObject, [uint32]10000043, [uint32]500, [uint32]1000, [uint32]500, [uint32]1000, [Func[bool]] { $true }, $null, $change.PSObject.BaseObject, $null, [uint32]0)
    $r = $dbType.GetMethod('ExecuteCurrencyTransaction', $all).Invoke($null, $a)
    $deleted = $db.Log.Contains("DELETE FROM $table WHERE Owner=@owner AND ID=@id AND Level=@oldRank AND Exp=@oldExp")
    "$r/$($db.Done)/$($db.RolledBack)/$deleted"
}
Check 'F67 remove a spell or boxing proficiency' ((RemoveProgress67 $false $false) -eq 'Committed/True/False/True' -and (RemoveProgress67 $true $false) -eq 'Committed/True/False/True')
Check 'F67 stale progress rolls back before deletion' ((RemoveProgress67 $true $true) -eq 'Rejected/False/True/False')
$war68 = $game.GetType('Albetros.Game.GuildWar', $true)
$record68 = $war68.GetMethod('RecordDamage', $all)
$table68 = $war68.GetMethod('Standings', $all)
$scores68 = $war68.GetField('GuildScores').GetValue($null)
if ($scores68.Count) { throw 'F68 requires empty fixture scores' }
try {
    foreach ($i68 in 1..7) {
        $guild68 = New-Raw $game.GetType('Albetros.Game.Structures+Guild', $true)
        $data68 = $guild68.GetType().GetField('_data', $all)
        $data68.SetValue($guild68, (New-Raw $data68.FieldType))
        $record68.Invoke($null, [object[]]@($guild68,[uint32](3*$i68+2),$false))
    }
    $rows68 = $table68.Invoke($null,$null)
    Check 'F68 pole hits truncate thirds and show six leaders' (($rows68.Value -join ',') -eq '7,6,5,4,3,2')
    $record68.Invoke($null, [object[]]@($guild68,[uint32]11,$true))
    $rows68 = $table68.Invoke($null,$null)
    Check 'F68 final hit adds full damage on next refresh' ($rows68[0].Key -eq $guild68 -and $rows68[0].Value -eq 18)
} finally { $scores68.Clear() }
# F69: a finished match must no longer block DuelistSession.
$teamType69 = $game.GetType('Albetros.Game.Capture_The_Flag.Team', $true)
$release69 = $game.GetType('Albetros.Game.Capture_The_Flag.Handler', $true).GetMethod('ReleaseMember',$all)
$old69 = New-Raw $teamType69
$current69 = New-Raw $teamType69
$role69 = New-Raw $playerType
$role69.CtfTeam = $current69
$role69.CaptureFlagOwner = 'Blue'
$release69.Invoke($null,[object[]]@($old69.PSObject.BaseObject,$role69.PSObject.BaseObject))
Check 'F69 stale exit preserves current match' ($role69.CtfTeam -eq $current69 -and $role69.CaptureFlagOwner.ToString() -eq 'Blue')
$release69.Invoke($null,[object[]]@($current69.PSObject.BaseObject,$role69.PSObject.BaseObject))
Check 'F69 exit clears team and flag owner' ($null -eq $role69.CtfTeam -and $role69.CaptureFlagOwner.ToString() -eq 'NONE')
$flower70 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('BouquetNotice',$all)
foreach ($kind70 in 0..3) {
    $gift70 = $flower70.Invoke($null,[object[]]@([uint32]123,[uint32]456,'Sender','Receiver',[uint32]999,[uint32]$kind70))
    Check "F70 Canyon bouquet kind $kind70" ($gift70.Length -eq 68 -and [BitConverter]::ToUInt16($gift70,0) -eq 60 -and [BitConverter]::ToUInt16($gift70,2) -eq 1150 -and
        [BitConverter]::ToUInt32($gift70,8) -eq 123 -and [BitConverter]::ToUInt32($gift70,12) -eq 456 -and
        [Text.Encoding]::ASCII.GetString($gift70,16,6) -eq 'Sender' -and [Text.Encoding]::ASCII.GetString($gift70,32,8) -eq 'Receiver' -and
        [BitConverter]::ToUInt32($gift70,48) -eq 999 -and [BitConverter]::ToUInt32($gift70,52) -eq $kind70 -and [BitConverter]::ToUInt32($gift70,56) -eq ($kind70 + 1))
}
$cost71 = $clansType.GetMethod('TowerCost', $all)
foreach ($tier71 in 0..3) {
    Check "F71 BP Bonus tier $tier71 price, rank and stale confirmation" (
        $cost71.Invoke($null, [object[]]@(($tier71+1), $tier71, $tier71)) -eq @(2500000,12000000,35000000,120000000)[$tier71] -and
        $cost71.Invoke($null, [object[]]@($tier71, $tier71, $tier71)) -eq 0 -and
        $cost71.Invoke($null, [object[]]@(4, $tier71, ($tier71-1))) -eq 0)
}
$npc71 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Npc.cs')
Check 'F71 warns before spending clan funds' ($npc71 -match 'string offer = "Battle Power sharing is not active yet\.[^;]+;\s*if [^;]+;\s*else Page\(user, face, offer \+ "Spend "[^;]+"Upgrade\.", 8 \+ tier')
Check 'F71 BP Bonus capped' ($cost71.Invoke($null, [object[]]@(5,4,4)) -eq 0)
# K1: exercise the same save barrier as /shutdown, without opening a database.
$k1 = $game.GetType('Albetros.Game.Kernel', $true)
$barrierK1 = $k1.GetMethod('SaveThenDisconnect', $all)
$countK1 = $k1.GetField('failedWrites', $all)
$beforeK1 = $countK1.GetValue($null)
$errorK1 = [InvalidOperationException]::new('private text',[Exception]::new('private detail'))
$diagK1 = $k1.GetMethod('WriteFailure', $all).Invoke($null,[object[]]@($errorK1,'SyntheticWrite'))
Check 'K1 safe nested diagnostic' ($diagK1 -match 'method=SyntheticWrite.*inner=Exception' -and $diagK1 -notmatch 'private')
$eventsK1 = New-Object 'System.Collections.Generic.List[string]'
$argsK1 = New-Object 'object[]' 2
$argsK1[0] = [Action[]]@({ $eventsK1.Add('saved') })
$argsK1[1] = [Action[]]@({ $eventsK1.Add('closed') })
Check 'K1 earlier refused write does not prevent stop' ($barrierK1.Invoke($null,$argsK1) -and ($eventsK1 -join ',') -eq 'saved,closed' -and $countK1.GetValue($null) -eq ($beforeK1+1))
$eventsK1.Clear()
$argsK1[0] = [Action[]]@({ throw 'unsaved' },{ $eventsK1.Add('second') })
$argsK1[1] = [Action[]]@({ $eventsK1.Add('closed') },{ $eventsK1.Add('closed') })
$refusedK1 = $false
try { [void]$barrierK1.Invoke($null,$argsK1) } catch { $refusedK1 = $_.Exception.ToString().Contains('unsaved') }
Check 'K1 unsaved player refuses stop before disconnect and other saves run' ($refusedK1 -and ($eventsK1 -join ',') -eq 'second')
Check 'K1 shutdown uses current saves without historical veto' (-not (Select-String -LiteralPath (Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Kernel.cs') -SimpleMatch 'RequireWritesSucceeded'))
$k3Ids = @(6001,6002,6003,6004,6010,6011,7001,1380,1045,1110,1115,1190,1270,8000,8001,8002,8003,8030,9000,1000,1001,1002,1005,1010,1050,1055,1075,1085,1090,1095,1100,1125,1170,1175,1195,1280,1350,5001,4000,4010,4020,4050,4060)
$k3First = Plan-Rebirth 55 1 (($k3Ids | ForEach-Object { "$($_):1" }) -join ' ')
$k3Keep = @($k3Ids | Where-Object { (Alex-Field $k3First Removed).ID -notcontains $_ })
Check '43 mixed skills from Ninja to Warrior' (($k3Keep -join ',') -eq '6001,7001,1380,1045' -and (Ids $k3First Reset) -eq '1045:1 6001:1')
$k3Second = Plan-Rebirth 25 0 '6001:0 7001:1 1380:1 1045:3 4060:2 6011:0 8000:1' 130 -Second
Check 'Warrior to Trojan filters foreign XP and records even rank zero' ((Ids $k3Second Removed) -eq '6001:0 6011:0 8000:1' -and (Ids $k3Second Reset) -eq '1045:3 4060:2' -and (Ids $k3Second Learned) -eq '9876')
Check 'rebirth keeps the stone when the proficiency table fails the engine check' ((Pay-Ball $whole $null $false 721259 -MissingProficiency) -eq 'Rejected/False/')
$k3Player = New-Raw $playerType
$alexLoad.Invoke($k3Player,[object[]]@((Alex-Field $k3First Entry)))
$alexLoad.Invoke($k3Player,[object[]]@((Alex-Field $k3Second Entry) + ';410:12'))
Check 'login reads both journals and separate weapon ranks' (((Alex-Field $k3Player rebornProfs)[[uint16]410] -eq 12) -and ((Alex-Field $k3Player rebornSkills)[[uint16]6001] -eq 1) -and ((Alex-Field $k3Player rebornSkills)[[uint16]4060] -eq 2))
$seenE1 = New-Object 'System.Collections.Generic.List[byte[]]'
$watchE1 = [Action[byte[]]]{ param([byte[]]$frame) $seenE1.Add($frame) }
$playerType.GetMethod('SendRevivedAppearance', $all).Invoke($null, [object[]]@($box, $watchE1))
$actionE1 = $game.GetType('Albetros.Game.Packet.DataPacket').GetField('Action', $all).FieldType
Check 'E1 watcher gets only removal then living appearance' ($seenE1.Count -eq 2 -and
    [BitConverter]::ToUInt16($seenE1[0],2) -eq 10010 -and [BitConverter]::ToUInt32($seenE1[0],4) -eq 1000002 -and
    [BitConverter]::ToUInt16($seenE1[0],20) -eq [int][Enum]::Parse($actionE1,'RemoveEntity') -and
    [BitConverter]::ToUInt16($seenE1[1],2) -eq 10014 -and [BitConverter]::ToUInt32($seenE1[1],8) -eq 1000002 -and
    [BitConverter]::ToUInt32($seenE1[1],4) -eq 1381003 -and [BitConverter]::ToUInt64($seenE1[1],22) -eq 0)
function Score-E1([int]$index, [string]$text) {
    $row = $game.GetType('Albetros.Game.EventScores').GetMethod('Line',$all).Invoke($null,[object[]]@($index,$text))
    $wire = $writeTalk.Invoke($null,[object[]]@($row,[uint32]1,[uint32]2))
    $pos = 29
    foreach ($i in 1..3) { $pos += 1 + $wire[$pos] }
    "$([BitConverter]::ToUInt16($wire,12))/$([Text.Encoding]::ASCII.GetString($wire,($pos+1),$wire[$pos]))"
}
Check 'E1 title resets, scores append and exit clears' ((Score-E1 0 '~~Team Deathmatch~~') -eq '2108/~~Team Deathmatch~~' -and
    (Score-E1 1 'Red Score: 1') -eq '2109/Red Score: 1' -and (Score-E1 0 '') -eq '2108/')
Check 'P6 Archer knives in either hand' ((Fits 613013 'WeaponR' 'Archer') -and (Fits 613019 'WeaponL' 'Archer') -and -not (Fits 613013 'WeaponL' 'Trojan'))
$knifeRange = $game.GetType('Albetros.Game.AttackProcessor', $true).GetMethod('KnifeRange', $all)
Check 'P6 Canyon knife reach' ($knifeRange.Invoke($null,[object[]]@(8,0)) -eq 10 -and $knifeRange.Invoke($null,[object[]]@(8,11)) -eq 11 -and $knifeRange.Invoke($null,[object[]]@(0,0)) -eq 3)
$lesson7 = $game.GetType('Albetros.Game.Database+ClassNpcChange',$true).GetMethod('KnifeLesson',$all)
function Lesson-P7([uint32]$option,[byte]$job,[byte]$level,[uint16]$id) {
    $lesson7.Invoke($null,[object[]]@([uint32]400,$option,$job,$level,$id))
}
foreach ($row7 in @(@(30,42,40,11620),@(31,42,40,11610),@(32,42,40,11660),@(33,42,50,11590),@(34,43,70,11650),@(35,43,90,11670),@(36,44,100,11600))) {
    $op7,$job7,$lv7,$id7=$row7
    Check "P7 Archer lesson $id7" ((Lesson-P7 @row7) -and -not (Lesson-P7 $op7 ($job7-1) $lv7 $id7) -and
        -not (Lesson-P7 $op7 $job7 ($lv7-1) $id7) -and -not (Lesson-P7 $op7 50 120 $id7) -and -not (Lesson-P7 $op7 $job7 $lv7 8000))
}
$awardE2 = $game.GetType('Albetros.Game.Handlers.Events.TDM.Handler',$true).GetMethod('AwardOnce',$all)
$paidE2 = [System.Collections.Generic.HashSet[uint32]]::new()
foreach ($caseE2 in @(@(7,300),@(7,0),@(8,300))) {
    Check "E2 winner $($caseE2[0]) gets $($caseE2[1])" ($awardE2.Invoke($null,[object[]]@($paidE2,[uint32]$caseE2[0])) -eq $caseE2[1])
}
$expiryK4 = $game.GetType('Albetros.Game.Player', $true).GetMethod('BlessExpiry', $all)
$nowK4 = [datetime]'2026-12-24T12:00:00'
Check 'K4 Bless grants three seconds per second from expired time' ($expiryK4.Invoke($null,[object[]]@($nowK4,$nowK4.AddSeconds(-10),[int]2)) -eq $nowK4.AddSeconds(6))
Check 'K4 Bless adds to remaining Lucky Time up to two hours' ($expiryK4.Invoke($null,[object[]]@($nowK4,$nowK4.AddSeconds(7199),[int]1)) -eq $nowK4.AddHours(2))
$wireW1 = $game.GetType('Albetros.Game.Player',$true).GetMethod('ValidWireLength',$all)
$countryW1 = $game.GetType('Albetros.Game.Player',$true).GetMethod('CountryFrame',$all)
foreach ($idW1 in 0,1,52,53,65535) {
    $frameW1 = $countryW1.Invoke($null,[object[]]@([uint32]305419896,[uint16]$idW1))
    if ($idW1 -in 1,52) {
        Check "W1 SendWire accepts native country $idW1" ($wireW1.Invoke($null,[object[]]@($frameW1,$true)))
        Check "W1 legacy rejects short country $idW1" (-not $wireW1.Invoke($null,[object[]]@($frameW1,$false)))
        Check "W1 rejects truncated country $idW1" (-not $wireW1.Invoke($null,[object[]]@([byte[]]($frameW1[0..16]),$true)))
        $otherW1 = $frameW1.Clone()
        $otherW1[2] = 0
        Check "W1 rejects other short opcode $idW1" (-not $wireW1.Invoke($null,[object[]]@($otherW1,$true)))
        Check "W1 location $idW1" ($frameW1.Length -eq 18 -and [BitConverter]::ToString($frameW1,0,8) -eq '0A-00-7E-09-78-56-34-12' -and [BitConverter]::ToUInt16($frameW1,8) -eq $idW1)
    } else { Check "W1 invalid location $idW1" ($null -eq $frameW1) }
}
$ground13 = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Add-GroundItems.ps1') -Raw
Check 'L13 ground setup excludes escrow and clan tables from base count' ($ground13.Contains("AND LOWER(TABLE_NAME) NOT IN ('grounditemescrow','clan','clanmember','clanrelation','detaineditem');") -and $ground13.Contains("(Ask `$tables) -ne '42'"))
# E1: acceptance starts the duel. The next interaction is with the arena exit.
$npcDirE1 = Join-Path (Split-Path $game.Location) 'NPCs'
$duelE1 = [IO.File]::ReadAllBytes((Join-Path $npcDirE1 '31.npc'))
$menuE1 = [Text.Encoding]::ASCII.GetString($duelE1)
$exitE1 = [IO.File]::ReadAllText((Join-Path $npcDirE1 '10.npc'))
Check 'NPC 31 offers duel or cancel and acceptance starts DuelistSession' (
    $rules.GetMethod('NativeRecipeScriptMatches',$all).Invoke($null,[object[]]@([uint32]31,$duelE1)) -and
    (([regex]::Matches($menuE1,'Link\("[^"]+", (\d+)\)') | ForEach-Object { $_.Groups[1].Value }) -join ',') -eq '1,255' -and
    $menuE1 -match 'if\(Option == 1\):\s+Client\.DuelistSession\(\)\s+return 0')
Check 'NPC 10 clears the duel and returns to Twin City' ($exitE1 -match 'if\(Option == 0\):\s+Client\.Duelist = None\s+Teleport\(438,382,1002\)')
if ($failed) { "NATIVE_ITEMS=$($count - $failed)/$count"; exit 1 }
$vipW2 = $game.GetType('Albetros.Game.Player',$true).GetMethod('VipFrame',$all)
$flagsW2 = 0,0x680,0xC6A0,0xC6E1,0xEEE3,0xEEEB,0xFFFF
foreach ($levelW2 in 0..6) {
    $frameW2 = $vipW2.Invoke($null,[object[]]@([byte]$levelW2))
    Check "W2 VIP $levelW2" ($frameW2.Length -eq 16 -and [BitConverter]::ToString($frameW2,0,4) -eq '08-00-69-04' -and [BitConverter]::ToUInt32($frameW2,4) -eq $flagsW2[$levelW2])
    Check "W2 native only $levelW2" ($wireW1.Invoke($null,[object[]]@($frameW2,$true)) -and -not $wireW1.Invoke($null,[object[]]@($frameW2,$false)))
}
$ground13 = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Add-GroundItems.ps1') -Raw
Check 'L13 ground setup excludes escrow and clan tables from base count' ($ground13.Contains("AND LOWER(TABLE_NAME) NOT IN ('grounditemescrow','clan','clanmember','clanrelation','detaineditem');") -and $ground13.Contains("(Ask `$tables) -ne '42'"))
# E1: acceptance starts the duel. The next interaction is with the arena exit.
$npcDirE1 = Join-Path (Split-Path $game.Location) 'NPCs'
$duelE1 = [IO.File]::ReadAllBytes((Join-Path $npcDirE1 '31.npc'))
$menuE1 = [Text.Encoding]::ASCII.GetString($duelE1)
$exitE1 = [IO.File]::ReadAllText((Join-Path $npcDirE1 '10.npc'))
Check 'NPC 31 offers duel or cancel and acceptance starts DuelistSession' (
    $rules.GetMethod('NativeRecipeScriptMatches',$all).Invoke($null,[object[]]@([uint32]31,$duelE1)) -and
    (([regex]::Matches($menuE1,'Link\("[^"]+", (\d+)\)') | ForEach-Object { $_.Groups[1].Value }) -join ',') -eq '1,255' -and
    $menuE1 -match 'if\(Option == 1\):\s+Client\.DuelistSession\(\)\s+return 0')
Check 'NPC 10 clears the duel and returns to Twin City' ($exitE1 -match 'if\(Option == 0\):\s+Client\.Duelist = None\s+Teleport\(438,382,1002\)')
if ($failed) { "NATIVE_ITEMS=$($count - $failed)/$count"; exit 1 }
$journalM2 = $game.GetType('Albetros.Game.Handler+PlayJournal', $true)
$toggleM2 = $journalM2.GetMethod('Toggle', $all)
$countM2 = $journalM2.GetMethod('Count', $all)
$ownerM2 = [object[]]@([uint32]71)
[void]$toggleM2.Invoke($null,$ownerM2)
foreach ($hitM2 in @(@(72,$true,30,$false),@(72,$true,10,$false),@(72,$true,0,$true),@(73,$true,999,$false),@(72,$false,50,$false))) {
    [void]$countM2.Invoke($null,[object[]]@([uint32]71,[uint32]$hitM2[0],$hitM2[1],[uint32]$hitM2[2],$hitM2[3]))
}
$resultM2 = $toggleM2.Invoke($null,$ownerM2)
Check 'M2 duel counts only the first opponent and averages landed hits' ($resultM2[0] -like 'UID 71 hits=2 misses=1 avg=20.0 high=30 DPS=*' -and $resultM2[1] -like 'UID 72 hits=1 misses=0 avg=50.0 high=50 DPS=*')
$iniP12 = 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client\ini'
if ($relayOutput -eq 'build-next') {
    $iniP12 = Join-Path $PSScriptRoot '..\build-next\Client\ini'
    $listsP12 = @(Join-Path $PSScriptRoot '..\build-next\ClassicEvolution.Launcher\original-client-manifest.txt')
    $installedP12 = 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client\update-state\installed.txt'
    if (Test-Path -LiteralPath $installedP12) { $listsP12 += $installedP12 }
    foreach ($shopP12 in 'Shop.dat','emoneyshopv2.ini') {
        $hashP12 = (Get-FileHash -LiteralPath "$iniP12\$shopP12" -Algorithm SHA256).Hash
        Check "RUN1 staged $shopP12 matches a pin" (@(Select-String -LiteralPath $listsP12 -Pattern ("(^|\|)" + $hashP12 + '\|ini\\' + [regex]::Escape($shopP12) + '$')).Count -gt 0)
    }
}
foreach ($fileP12 in 'Shop.dat','emoneyshopv2.ini') {
    $idsP12 = [regex]::Matches([IO.File]::ReadAllText("$iniP12\$fileP12"), '(?m)^[ \t]*(?:Item\d+\s*=\s*)?(\d{5,8})\b')
    $badP12 = @($idsP12 | Where-Object { Closed 'Item' ([uint32]$_.Groups[1].Value) })
    Check "P12 $fileP12 retains stock and hides closed items" ($idsP12.Count -gt 0 -and $badP12.Count -eq 0)
}
Check 'P15 GM only and range' ((Ask-Gm '/monsters') -eq 'Allowed' -and (Ask-Gm '/monsters 10') -eq 'Allowed' -and (Ask-Gm '/monsters 200') -eq 'Allowed' -and (Ask-Gm '/monsters 9') -eq 'Usage' -and (Ask-Gm '/monsters 201') -eq 'Usage' -and (Ask-Gm '/monsters 75' 'Player') -eq 'Denied')
$start15 = $monster11.GetMethod('StartLife', $all)
$mob15 = New-Raw $monster11
Set-Field $mob15 'BaseMonster' ([Activator]::CreateInstance((Find-Field $monster11 'BaseMonster').FieldType, [object[]]@([uint32]1, [uint32]200000, [byte]100, 'Beast')))
$start15.Invoke($mob15.PSObject.BaseObject, [object[]]@(75))
Check 'P15 ordinary life attack and full XP' ($mob15.Health -eq 150000 -and $mob15.BaseMonster.MaxAtk -eq 75 -and $experience11.Invoke($null, [object[]]@($mob15.PSObject.BaseObject, $hunter11.PSObject.BaseObject, [uint32]150000)) -eq 200000)
$start15.Invoke($mob15.PSObject.BaseObject, [object[]]@(200))
Check 'P15 respawn uses original stats' ($mob15.Health -eq 400000 -and $mob15.BaseMonster.MaxAtk -eq 200)
Set-Field $mob15 'Boss' $true
$start15.Invoke($mob15.PSObject.BaseObject, [object[]]@(75))
Check 'P15 boss unchanged' ($mob15.Health -eq 200000 -and $mob15.BaseMonster.MaxAtk -eq 100)
Set-Field $mob15 'Boss' $false
Set-Field $mob15 'BaseMonster' ([Activator]::CreateInstance((Find-Field $monster11 'BaseMonster').FieldType, [object[]]@([uint32]900, [uint32]200000, [byte]100, 'Guard')))
$start15.Invoke($mob15.PSObject.BaseObject, [object[]]@(75))
Check 'P15 guard unchanged' ($mob15.Health -eq 200000 -and $mob15.BaseMonster.MaxAtk -eq 100)
$guard5 = [Activator]::CreateInstance($monster11, [object[]]@($mob15.BaseMonster))
$tick5 = $monster11.BaseType.GetMethod('ExpireMonsterEffects', $all)
$guard5.AddEffect1('Shield', 60000, $true)
$guard5.AddEffect2('AzureShield', 120000, $true)
$guard5.AddEffect1('BlueName', 0, $false)
Check 'P5 both timed effects visible' ($guard5.ContainsFlag1('Shield') -and $guard5.ContainsFlag2('AzureShield'))
$tick5.Invoke($null, [object[]]@([datetime]::Now.AddSeconds(90)))
Check 'P5 only shield expired off screen' (!$guard5.ContainsFlag1('Shield') -and $guard5.ContainsFlag2('AzureShield'))
$tick5.Invoke($null, [object[]]@([datetime]::Now.AddSeconds(150)))
Check 'P5 permanent flag survives both timers' (!$guard5.ContainsFlag2('AzureShield') -and $guard5.ContainsFlag1('BlueName'))
Check 'P16 silver shorthand retains GM and currency checks' ((Ask-Gm '/set 20000') -eq 'Allowed' -and (Ask-Gm '/set 200000') -eq 'Allowed' -and (Ask-Gm '/set 100000' 'Player') -eq 'Denied' -and (Ask-Gm '/set 4294967295') -eq 'Usage' -and (Ask-Gm '/set -1') -eq 'Usage')
$player16 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Objects/Player.cs')
Check 'P16 character write precedes Virtue publication' ($player16 -match 'public uint VirtuePoints\s*\{\s*get\s*\{[^}]*\}\s*set\s*\{\s*if\s*\(FinishedLogin\)\s*Database\.ModifyCharacter\(value, "VirtuePoints", UID\);\s*_virtuePoints = value;')
$numbers16 = $game.GetType('Albetros.Game.Handler+PlayJournal', $true).GetMethod('Numbers', $all)
foreach ($case16 in @{'/set virtue 20000'=' Virtue 20000'; '/set CP 1'=' CP 1'; '/set 100000'=' Money 100000'; '/set secret 2'=' 2'}.GetEnumerator()) {
    Check ('P16 journal ' + $case16.Key) ($numbers16.Invoke($null, [object[]]@(, [string[]]$case16.Key.Split(' '))) -ceq $case16.Value)
}
# P11: the numbered flag is sent unchanged before, during and after a booth; the carpet is another NPC.
$npc11 = $game.GetType('Albetros.Game.Npc', $true)
$spawn11 = $game.GetType('Albetros.Game.Packet.SpawnNpc', $true)
$map11 = [Activator]::CreateInstance($floorMap, [object[]]@([uint32]1036, [uint32]1036)).PSObject.BaseObject
function New-Npc11([uint16]$x, [uint32]$uid) { [Activator]::CreateInstance($npc11, [object[]]@($x, [uint16]209, $map11, $uid, $uid, [uint16]0x43E)) }
function Wire-Npc11($npc) {
    $made11 = $spawn11.GetMethod('Create', $all).Invoke($null, [object[]]@($npc.PSObject.BaseObject))
    [BitConverter]::ToString($spawn11.GetMethod('op_Implicit', $all).Invoke($null, [object[]]@($made11.PSObject.BaseObject)))
}
function New-Shop11([string]$name) {
    $seat11 = New-Raw $playerType
    Set-Field $seat11 'Name' $name
    Set-Field $seat11 '_map' $map11
    Set-Field $seat11 '_location' (New-Npc11 232 1).Location.PSObject.BaseObject
    [Activator]::CreateInstance($game.GetType('Albetros.Game.PlayerShop', $true), [object[]]@($seat11.PSObject.BaseObject))
}
$flag11 = New-Npc11 230 174
$flag11.Flag = [byte]16
[void]$map11.Insert($flag11)
$before11 = Wire-Npc11 $flag11
$shop11 = New-Shop11 'Seller'
$rival11 = New-Shop11 'Rival'
$opened11 = $shop11.StartVending()
$carpet11 = $shop11.Carpet
$carpetUid11 = $shop11.ShopID
Check 'P11 open booth leaves the numbered flag as it was' ($opened11 -and (Wire-Npc11 $flag11) -ceq $before11 -and [object]::ReferenceEquals($map11.Search([uint32]174), $flag11))
Check 'P11 carpet is its own NPC beside the flag' ($carpetUid11 -ne 174 -and [object]::ReferenceEquals($map11.Search([uint32]$carpetUid11), $carpet11) -and $carpet11.X -eq 233 -and $carpet11.Y -eq 209 -and $carpet11.Mesh -eq 0x196 -and $carpet11.Flag -eq 14 -and $carpet11.Name -ceq 'Seller')
Check 'P11 taken flag is refused to another seller' (-not $rival11.StartVending() -and $rival11.ShopID -eq 0)
$shop11.StopVending()
Check 'P11 closing removes only the carpet' (-not $shop11.Vending -and $null -eq $map11.Search([uint32]$carpetUid11) -and (Wire-Npc11 $flag11) -ceq $before11 -and [object]::ReferenceEquals($map11.Search([uint32]174), $flag11))
Check 'P11 the freed flag opens again' ($rival11.StartVending() -and (Wire-Npc11 $flag11) -ceq $before11)
# P13: GemComposer 2065 and the Forging window share the plan of 15 gems and its price.
foreach ($typeP13 in 700001, 700002, 700011, 700012, 700013, 700071, 700072, 700073) { if (-not $types11.ContainsKey([uint32]$typeP13)) { Add-Type11 ([uint32]$typeP13) 0 } }
$pickP13 = $playerType.GetMethod('NativeGemFor', $all)
$planP13 = $playerType.GetMethod('PlanNativeGems', $all)
function Compose-P13([uint32]$gem, [int]$have, [uint32]$silver) {
    $ownerP13 = New-Raw $playerType
    $bagP13 = [Activator]::CreateInstance($bagType, [object[]]@(40))
    (Find-Field $playerType 'Inventory').SetValue($ownerP13, $bagP13)
    Set-Field $ownerP13 '_money' $silver
    Set-Field $ownerP13 'nativeCurrencyLoaded' $true
    foreach ($uidP13 in 1..$have) {
        $gemP13 = [Activator]::CreateInstance($itemType, [object[]]@($gem))
        $gemP13.UniqueID = [uint32](6000000 + $uidP13)
        [void]$bagType.GetMethod('Add', [type[]]@([uint32], $itemType)).Invoke($bagP13, [object[]]@([uint32]$gemP13.UniqueID, $gemP13.PSObject.BaseObject))
    }
    $foundP13 = $pickP13.Invoke($ownerP13, [object[]]@([uint32]($gem % 10)))
    $priceP13 = [object[]]@([uint32]$foundP13, $null)
    if (-not $rules.GetMethod('TryPlanNativeGems', $all).Invoke($null, $priceP13)) { return 'no gems' }
    $argsP13 = [object[]]@([uint32]$foundP13, [uint32]$priceP13[1], $null)
    $writesP13 = $planP13.Invoke($ownerP13, $argsP13)
    if ($null -eq $writesP13) { return 'no silver' }
    $madeP13 = @($writesP13 | Where-Object { (Find-Field $writeType 'Insert').GetValue($_) } | ForEach-Object { (Find-Field $writeType 'Item').GetValue($_).StaticID }) -join ','
    "$($writesP13.Count - 1)>$madeP13 left $((Find-Field $argsP13[2].GetType() 'Money').GetValue($argsP13[2]))"
}
Check 'P13 GemComposer refuses 10 and 14 gems' ((Compose-P13 700011 10 5000000) -eq 'no gems' -and (Compose-P13 700011 14 5000000) -eq 'no gems')
Check 'P13 GemComposer takes 15 of 16 gems and the price of the window' ((Compose-P13 700011 16 10000) -eq '15>700012 left 0' -and (Compose-P13 700012 15 800001) -eq '15>700013 left 1' -and (Compose-P13 700072 15 1000000) -eq '15>700073 left 0')
Check 'P13 GemComposer refuses without the silver' ((Compose-P13 700011 15 9999) -eq 'no silver' -and (Compose-P13 700012 15 799999) -eq 'no silver' -and (Compose-P13 700072 15 999999) -eq 'no silver')
$npcP13 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Handlers/Npc.cs')
Check 'P13 NPC text names the shared number' ($npcP13 -match 'scriptId == 2065 && linkBack == 0\)[\s\S]{0,700}It costs " \+ Player\.NativeGemCount \+ " equal gems')
# V1: the aim of FastBlade and ScentSword, Golem, Dash and Roar.
$attackV1 = $game.GetType('Albetros.Game.AttackProcessor', $true)
$aimV1 = $attackV1.GetMethod('AimAllowed', $all)
function Aim-V1([uint16]$skill, [int]$distance, [uint16]$x, [uint16]$y) { [bool]$aimV1.Invoke($null, [object[]]@($skill, $distance, 3, [uint16]300, [uint16]300, $x, $y)) }
Check 'V1 FastBlade and ScentSword aim as far as in Canyon (weapon 3 + row 10 + 1) and no farther' ((Aim-V1 1045 9 310 310) -and (Aim-V1 1046 9 290 310) -and (Aim-V1 1045 9 314 286) -and (Aim-V1 1046 9 314 300) -and -not (Aim-V1 1045 9 315 300) -and -not (Aim-V1 1046 9 300 315))
Check 'V1 other skills keep the distance of the original' ((Aim-V1 1000 9 309 300) -and -not (Aim-V1 1000 9 310 310))
$lineV1 = @(1260, 11005, 11000, 10381, 30014 | Where-Object { -not (Aim-V1 $_ 3 303 300) -or (Aim-V1 $_ 3 304 300) -or (Aim-V1 $_ 3 303 303) })
Check 'V1 ViperFang and the other line skills keep their own distance too' ($lineV1.Count -eq 0)
$dashV1 = $attackV1.GetMethod('DashData', $all)
function Dash-V1([int]$direction, [uint32]$damage, [bool]$hit, [bool]$pushed) { '{0:X8}' -f [uint32]$dashV1.Invoke($null, [object[]]@($direction, $damage, $hit, $pushed)) }
Check 'V1 Dash tells the client step, push and no room' ((Dash-V1 3 0 $false $false) -eq '03000000' -and (Dash-V1 5 1000 $true $true) -eq '050003E8' -and (Dash-V1 5 1000 $true $false) -eq '180003E8')
$plainV1 = $attackV1.GetMethod('DashPlain', $all)
function Plain-V1([bool]$pushed, [bool]$npc) { [bool]$plainV1.Invoke($null, [object[]]@($pushed, $npc)) }
Check 'V1 Dash hits a standing NPC and who is pushed for 80 percent, others with the skill' ((Plain-V1 $true $false) -and (Plain-V1 $false $true) -and -not (Plain-V1 $false $false))
$wornV1 = $playerType.GetMethod('WornDurability', $all)
function Worn-V1([uint32]$id, [uint16]$dura) { [int]$wornV1.Invoke($null, [object[]]@($id, $dura, 3)) }
Check 'V1 Dash wears a shield or weapon by 3 down to 0, never arrows' ((Worn-V1 900309 5000) -eq 4997 -and (Worn-V1 410339 3) -eq 0 -and (Worn-V1 410339 2) -eq 0 -and (Worn-V1 1050000 500) -eq 500)
$dashCodeV1 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Handlers/Attack/Handler.cs')
Check 'V1 Dash uses both rules, and no wear on the training map' ($dashCodeV1 -match 'target != null && user\.MapID != 1039 && !user\.TryWearLeftHand\(3\)\) return;' -and $dashCodeV1 -match 'DashPlain\(pushed, target is SOB\)')
$actionV1 = (Find-Field $fight 'Action').FieldType
$makeV1 = $fight.GetMethod('Create', $all, $null, [type[]]@($actionV1, [uint32], [uint32], [uint16], [uint16], [uint32]), $null)
$dashOutV1 = $makeV1.Invoke($null, [object[]]@([Enum]::ToObject($actionV1, [uint32]27), [uint32]1000001, [uint32]0, [uint16]301, [uint16]300, [uint32]0x050003E8))
$toBytesV1 = $fight.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' -and $_.ReturnType -eq [byte[]] } | Select-Object -First 1
[byte[]]$oldV1 = $toBytesV1.Invoke($null, [object[]]@($dashOutV1.PSObject.BaseObject))
[byte[]]$wireV1 = $fight.GetMethod('EncodeNative', $all).Invoke($null, [object[]]@($oldV1, [uint32]99))
Check 'V1 Dash goes out as action 27 with the tile at 20 and the data at 28' ([BitConverter]::ToUInt16($wireV1, 24) -eq 27 -and [BitConverter]::ToUInt16($wireV1, 20) -eq 301 -and [BitConverter]::ToUInt32($wireV1, 28) -eq 0x050003E8)
function New-ManV1([uint32]$life) {
    $whoV1 = New-Raw $playerType
    Set-Field $whoV1 '_maxLife' 3000; Set-Field $whoV1 '_health' $life; Set-Field $whoV1 '_attackMin' 700; Set-Field $whoV1 '_attackMax' 900; Set-Field $whoV1 '_body' ([uint16]1003)
    $whoV1
}
$golemV1 = [Activator]::CreateInstance((Find-Field $monster11 'BaseMonster').FieldType, [object[]]@([uint32]214, [uint32]50000, [byte]60, 'Robot'))
$beginV1 = $playerType.GetMethod('BeginShape', $all); $expireV1 = $playerType.GetMethod('ExpireShape', $all); $ownV1 = $playerType.GetProperty('OwnHealth', $all)
function Begin-V1($who) { [bool]$beginV1.Invoke($who.PSObject.BaseObject, [object[]]@($golemV1.PSObject.BaseObject, 35)) }
$manV1 = New-ManV1 1500
$startedV1 = Begin-V1 $manV1
Check 'V1 Golem has its look, its share of life and its attack' ($startedV1 -and $manV1.Transformation -eq 214 -and $manV1.Mesh -eq 2140001003 -and $manV1.MaxHealth -eq 50000 -and $manV1.Health -eq 25000 -and $manV1.MinimumAttack -eq 10 -and $manV1.MaximumAttack -eq 100)
$manV1.Health = [uint32]20000
Check 'V1 a second shape is refused and only the own life is saved' (-not (Begin-V1 $manV1) -and $manV1.Health -eq 20000 -and $ownV1.GetValue($manV1.PSObject.BaseObject, $null) -eq 1500)
[void]$expireV1.Invoke($manV1.PSObject.BaseObject, [object[]]@([DateTime]::Now.AddSeconds(20))); $keptV1 = $manV1.Transformation -eq 214
[void]$expireV1.Invoke($manV1.PSObject.BaseObject, [object[]]@([DateTime]::Now.AddSeconds(40)))
Check 'V1 Golem ends by its time and gives look, life and attack back' ($keptV1 -and $manV1.Transformation -eq 0 -and $manV1.Mesh -eq 1003 -and $manV1.Health -eq 1500 -and $manV1.MaxHealth -eq 3000 -and $manV1.MinimumAttack -eq 700)
$deadV1 = New-ManV1 1500; [void](Begin-V1 $deadV1); $deadV1.Health = [uint32]0; $deadV1.Transformation = [uint16]0
Check 'V1 who dies as Golem stays dead' ($deadV1.Health -eq 0 -and -not $deadV1.Alive)
$codeV1 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Handlers/Attack/Handler.cs')
Check 'V1 Roar names its caster before it looks for a team' ($codeV1 -match 'case 1040:[\s\S]{0,700}ToSend\.AddTarget\(user\.UID, 0\);\s+var callersTeam')
$castV3 = $attackV1.GetMethod('KnifeCastAllowed', $all)
function Test-KnifeCastV3([bool]$learned,[uint32]$right,[uint32]$left) {
    $castV3.Invoke($null,[object[]]@($learned,$right,$left))
}
Check 'V3 learned skill accepts either knife' ((Test-KnifeCastV3 $true 613013 0) -and (Test-KnifeCastV3 $true 0 613019))
Check 'V3 rejects bow, empty hands and unlearned skill' (-not (Test-KnifeCastV3 $true 500229 1050000) -and -not (Test-KnifeCastV3 $true 0 0) -and -not (Test-KnifeCastV3 $false 613013 613019))
$close72 = $game.GetType('Albetros.Game.PacketHandler', $true).GetMethod('CloseNativeBooth', $all)
$script:views72 = 0
$refresh72 = [Action]{ if (!$rival11.Vending -and $null -eq $map11.Search($carpet72)) { $script:views72++ } }
$carpet72 = [uint32]$rival11.ShopID
foreach ($seller72 in @($rival11,$rival11,$shop11)) { $close72.Invoke($null, [object[]]@($seller72,$refresh72)) }
Check 'F72 closing a booth refreshes once after carpet removal' ($carpet72 -ne 0 -and $script:views72 -eq 1)
$ground13 = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Add-GroundItems.ps1') -Raw
Check 'L13 ground setup excludes escrow and clan tables from base count' ($ground13.Contains("AND LOWER(TABLE_NAME) NOT IN ('grounditemescrow','clan','clanmember','clanrelation','detaineditem');") -and $ground13.Contains("(Ask `$tables) -ne '42'"))
$flagW4 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('NativeFlagStatus',$all)
$queryW4 = [byte[]]::new(64)
$queryW4[0]=56; $queryW4[2]=176; $queryW4[3]=8; $queryW4[4]=11; $queryW4[8]=99; $queryW4[12]=77
$replyW4 = $flagW4.Invoke($null,[object[]]@($queryW4,$true))
Check 'W4 active tab clears client data' ($replyW4.Length -eq 64 -and [BitConverter]::ToUInt16($replyW4,2) -eq 2224 -and $replyW4[4] -eq 11 -and $replyW4[8] -eq 1 -and $replyW4[12] -eq 0)
Check 'W4 closed tab' (($flagW4.Invoke($null,[object[]]@($queryW4,$false)))[8] -eq 0)
$queryW4[4]=7
Check 'W4 delivery is not a tab query' ($null -eq $flagW4.Invoke($null,[object[]]@($queryW4,$true)))
# E1: acceptance starts the duel. The next interaction is with the arena exit.
$npcDirE1 = Join-Path (Split-Path $game.Location) 'NPCs'
$duelE1 = [IO.File]::ReadAllBytes((Join-Path $npcDirE1 '31.npc'))
$menuE1 = [Text.Encoding]::ASCII.GetString($duelE1)
$exitE1 = [IO.File]::ReadAllText((Join-Path $npcDirE1 '10.npc'))
Check 'NPC 31 offers duel or cancel and acceptance starts DuelistSession' (
    $rules.GetMethod('NativeRecipeScriptMatches',$all).Invoke($null,[object[]]@([uint32]31,$duelE1)) -and
    (([regex]::Matches($menuE1,'Link\("[^"]+", (\d+)\)') | ForEach-Object { $_.Groups[1].Value }) -join ',') -eq '1,255' -and
    $menuE1 -match 'if\(Option == 1\):\s+Client\.DuelistSession\(\)\s+return 0')
Check 'NPC 10 clears the duel and returns to Twin City' ($exitE1 -match 'if\(Option == 0\):\s+Client\.Duelist = None\s+Teleport\(438,382,1002\)')
if ($failed) { "NATIVE_ITEMS=$($count - $failed)/$count"; exit 1 }
$eliteW6 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('IdleElitePkStatus',$all)
$queryW6 = [byte[]]::new(132)
$queryW6[0]=124; $queryW6[2]=171; $queryW6[3]=8; $queryW6[4]=4
$queryW6[16]=3; $queryW6[18]=1; $queryW6[20]=9
foreach ($groupW6 in 0..3) {
    $queryW6[14]=$groupW6
    $replyW6 = $eliteW6.Invoke($null,(,$queryW6))
    $expectedW6 = [byte[]]::new(132)
    [Array]::Copy($queryW6,$expectedW6,6)
    $expectedW6[14]=$groupW6
    Check "W6 idle Elite PK group $groupW6" ([BitConverter]::ToString($replyW6) -eq [BitConverter]::ToString($expectedW6))
}
$queryW6[15]=1
Check 'W6 invalid group' ($null -eq $eliteW6.Invoke($null,(,$queryW6)))
$queryW6[15]=0; $queryW6[4]=0
Check 'W6 main page is separate' ($null -eq $eliteW6.Invoke($null,(,$queryW6)))
$queryW6[4]=4; $queryW6[0]=24
Check 'W6 mismatched length' ($null -eq $eliteW6.Invoke($null,(,$queryW6)))
$teamW7 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('IdleTeamPkStatus',$all)
foreach ($idW7 in 2232,2252) {
    $qW7 = [byte[]]::new(186)
    $qW7[0]=178; $qW7[4]=3
    [BitConverter]::GetBytes([uint16]$idW7).CopyTo($qW7,2)
    $qW7[16]=9; $qW7[18]=5; $qW7[20]=1
    foreach ($gW7 in 0..3) {
        $qW7[14]=$gW7
        $expectedW7 = [byte[]]::new(186)
        [Array]::Copy($qW7,$expectedW7,6)
        $expectedW7[14]=$gW7
        $replyW7 = $teamW7.Invoke($null,(,$qW7))
        Check "W7 idle $idW7 group $gW7" ([BitConverter]::ToString($replyW7) -eq [BitConverter]::ToString($expectedW7))
    }
    $qW7[15]=1
    Check "W7 $idW7 invalid group" ($null -eq $teamW7.Invoke($null,(,$qW7)))
    $qW7[15]=0; $qW7[4]=4
    Check "W7 $idW7 separate action" ($null -eq $teamW7.Invoke($null,(,$qW7)))
    $qW7[4]=3; $qW7[0]=124
    Check "W7 $idW7 invalid length" ($null -eq $teamW7.Invoke($null,(,$qW7)))
}
# W9: the Cross-Server CTF button walks to NPC 8713 near 228,241 on 1002 (ini\info.ini of the client).
$npcW9 = $services.GetMethod('WorldFlagNpc', $all).Invoke($null, @())
Check 'W9 the NPC of the button stands where the client walks' ($npcW9.UID -eq 8713 -and $npcW9.MapID -eq 1002 -and $npcW9.X -eq 228 -and $npcW9.Y -eq 241 -and $npcW9.Flag -eq 2)
Check 'W9 a player can come near and no other NPC stands there' ((Beside 228 241) -and -not $places['228,241'])
Check 'W9 the NPC has its own answer' ([bool]$services.GetMethod('Handles', $all).Invoke($null, [object[]]@([uint32]8713)) -and $services.GetField('NoCrossServer', $all).GetRawConstantValue() -match 'not available')
Check 'W9 the client accepts the NPC message' ($null -ne $spawn11.GetMethod('EncodeNative', $all).Invoke($null, [object[]]@(, [byte[]]$spawn11.GetMethod('op_Implicit', $all).Invoke($null, [object[]]@($spawn11.GetMethod('Create', $all).Invoke($null, [object[]]@($npcW9.PSObject.BaseObject)).PSObject.BaseObject)))))
$loadW9 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Database/Database.cs')
Check 'W9 the server puts the NPC on the map once' ($loadW9 -match '!worldFlag\)\s*\{\s*var npc = NpcServices\.WorldFlagNpc\(\);\s*npc\.Map\.Insert\(npc\);')
# W10: flower ranking (1151) and the reward list of the Cross-Server CTF (1063).
$handlerW10 = $game.GetType('Albetros.Game.PacketHandler', $true)
$rankTypeW10 = $handlerW10.GetMethod('FlowerRankReplies', $all).GetParameters()[2].ParameterType.GetGenericArguments()[1]
$listW10 = [Activator]::CreateInstance($rankTypeW10, $true)
$rankTypeW10.GetField('Ids', $all).SetValue($listW10, [uint32[]](1001..1012))
$rankTypeW10.GetField('Amounts', $all).SetValue($listW10, [int64[]](1..12 | ForEach-Object { 13000 - $_ }))
$rankTypeW10.GetField('Names', $all).SetValue($listW10, [string[]](1..12 | ForEach-Object { "Rose$_" }))
# Red roses have a ranking, the other three kinds get no answer from the database.
$kindsW10 = [Array]::CreateInstance($rankTypeW10, 4)
$kindsW10.SetValue($listW10.PSObject.BaseObject, 0)
$storeTypeW10 = [Collections.Generic.List`1].MakeGenericType($rankTypeW10)
$storeW10 = [Activator]::CreateInstance($storeTypeW10, [object[]]@(, $kindsW10))
$askW10 = [Delegate]::CreateDelegate($handlerW10.GetMethod('FlowerRankReplies', $all).GetParameters()[2].ParameterType, $storeW10, $storeTypeW10.GetMethod('get_Item'))
function Get-RankW10([byte]$mode, [uint32]$rank, [byte]$page, [int]$length = 80) {
    $q = [byte[]]::new(88); $q[0] = $length; $q[2] = 0x7F; $q[3] = 4; $q[4] = $mode; $q[14] = $page
    [BitConverter]::GetBytes($rank).CopyTo($q, 8)
    , @($handlerW10.GetMethod('FlowerRankReplies', $all).Invoke($null, [object[]]@($q, [uint32]1003, $askW10)))
}
$pageW10 = Get-RankW10 1 30000002 1
$frameW10 = [byte[]]$pageW10[0]
Check 'W10 second page of the flower ranking' ($pageW10.Count -eq 1 -and $frameW10.Length -eq 144 -and [BitConverter]::ToUInt16($frameW10,0) -eq 136 -and
    [BitConverter]::ToUInt16($frameW10,2) -eq 1151 -and $frameW10[4] -eq 1 -and [BitConverter]::ToUInt32($frameW10,8) -eq 30000002 -and
    [BitConverter]::ToUInt16($frameW10,12) -eq 12 -and $frameW10[14] -eq 1 -and [BitConverter]::ToInt32($frameW10,16) -eq 2)
Check 'W10 entry at the places the client reads' ([BitConverter]::ToInt64($frameW10,24) -eq 11 -and [BitConverter]::ToInt64($frameW10,32) -eq 12989 -and
    [BitConverter]::ToUInt32($frameW10,40) -eq 1011 -and [BitConverter]::ToUInt32($frameW10,44) -eq 1011 -and
    [Text.Encoding]::ASCII.GetString($frameW10,48,7) -eq "Rose11`0" -and [Text.Encoding]::ASCII.GetString($frameW10,64,7) -eq "Rose11`0")
$emptyW10 = @((Get-RankW10 1 30000002 200), (Get-RankW10 1 30000402 0)) | ForEach-Object { [BitConverter]::ToInt32([byte[]]$_[0],16) }
Check 'W10 a page behind the end and the gifts for men are empty' (($emptyW10 -join ',') -eq '0,0')
$loginW10 = Get-RankW10 2 0 0
Check 'W10 login shows the own place between two refreshes' ((($loginW10 | ForEach-Object { $_[4] }) -join ',') -eq '5,2,5' -and
    [BitConverter]::ToUInt32([byte[]]$loginW10[1],8) -eq 30000002 -and [BitConverter]::ToUInt32([byte[]]$loginW10[1],44) -eq 1003)
Check 'W10 wrong requests and a silent database get no ranking' ((Get-RankW10 1 60000001 0).Count -eq 0 -and (Get-RankW10 1 30000102 0).Count -eq 0 -and (Get-RankW10 1 30000002 0 79).Count -eq 0)
$rewardW10 = $handlerW10.GetMethod('NoCrossServerRewards', $all)
$queryW10 = [byte[]]::new(100); $queryW10[0]=92; $queryW10[2]=0x27; $queryW10[3]=4; $queryW10[4]=10; $queryW10[6]=3; $queryW10[10]=1
$expectedW10 = [BitConverter]::ToString($queryW10)
$queryW10[14]=7; $queryW10[18]=9
Check 'W10 Cross-Server CTF has an empty reward list' ([BitConverter]::ToString($rewardW10.Invoke($null,(,$queryW10))) -eq $expectedW10)
$queryW10[6]=1
Check 'W10 the rewards of another event are not answered as empty' ($null -eq $rewardW10.Invoke($null,(,$queryW10)))
# P2: modes 6 and 7 of 2036 have a number at 12 that is no item (client 0x741934, 0x7418DB); their materials begin at 16.
Check 'P2 level and quality read the materials behind the number' ((Compose 6 @(7001, 5, 7002, 7003)) -eq '6:7001,7002,7003' -and (Compose 7 @(7001, 0, 7002)) -eq '7:7001,7002' -and (Compose 7 @(7001, 7002, 7002)) -eq '7:7001,7002')
Check 'P2 all 40 materials of the window are read' ((Compose 6 ([uint32[]](@(7001, 40) + (8001..8040)))) -eq ('6:7001,' + ((8001..8040) -join ',')) -and (Compose 6 ([uint32[]](@(7001, 41) + (8001..8041)))) -eq 'refused')
Check 'UP1 count each material once and reject empty or self references' ((Compose 6 @(7001, 5)) -eq 'refused' -and (Compose 7 @(7001, 1, 0)) -eq 'refused' -and (Compose 6 @(7001, 2, 7002, 7002)) -eq '6:7001,7002' -and (Compose 6 @(7001, 1, 7001)) -eq 'refused')
foreach ($rowP2 in @(601075, 70), @(601076, 70), @(601085, 80), @(1088000, 0), @(1088001, 0), @(720028, 0)) { if (-not $types11.ContainsKey([uint32]$rowP2[0])) { Add-Type11 ([uint32]$rowP2[0]) ([byte]$rowP2[1]) } }
function New-P2([uint32]$uid, [uint32]$type) {
    $madeP2 = [Activator]::CreateInstance($itemType, [object[]]@($type))
    $madeP2.UniqueID = $uid; $madeP2.MaximumDura = [uint16]100; $madeP2.CurrentDura = [uint16]100
    $madeP2
}
$refuseP2 = $playerType.GetMethod('NativeUpgradeRefusal', $all)
function Refuse-P2($gearP2, $materialP2, [bool]$quality) {
    $argsP2 = [object[]]::new(6)
    if ($null -ne $gearP2) { $argsP2[0] = $gearP2.PSObject.BaseObject }
    if ($null -ne $materialP2) { $argsP2[1] = $materialP2.PSObject.BaseObject }
    $argsP2[2] = $quality
    $whyP2 = $refuseP2.Invoke($null, $argsP2)
    if ($null -eq $whyP2) { "next $($argsP2[4])" } else { $whyP2 }
}
$swordP2 = New-P2 7001 601075; $ballP2 = New-P2 7002 1088000; $meteorP2 = New-P2 7003 1088001
Check 'P2 a Meteor raises the level and a DragonBall the quality' ((Refuse-P2 $swordP2 $meteorP2 $false) -eq 'next 601085' -and (Refuse-P2 $swordP2 $ballP2 $true) -eq 'next 601076')
Check 'P2 every refusal has its reason' ((Refuse-P2 $swordP2 $null $true) -eq 'material not in the bag' -and (Refuse-P2 $swordP2 $meteorP2 $true) -eq 'wrong material 1088001 for quality' -and
    (Refuse-P2 $swordP2 (New-P2 7004 720028) $false) -eq 'wrong material 720028 for level' -and (Refuse-P2 $null $ballP2 $true) -like 'item not in the bag*')
$sourceP2 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Handlers/Items/Composition.cs')
Check 'UP1 technical refusals stay in the log' ($sourceP2 -match 'PlayJournal\.Write\(user, "compose", text\);' -and $sourceP2 -notmatch 'text.Substring|PlayerPermission\.GM' -and $sourceP2 -match 'Please check the equipment')
# W8 static evidence only. Check the client writes, never execute the client.
$clientW8='D:\CQ GPT\ClientCandidates\5987-ReadOnlyQualification\Conquer.exe'
if (Test-Path -LiteralPath $clientW8) {
    $bytesW8=[IO.File]::ReadAllBytes($clientW8)
    foreach ($rowW8 in @(@(2600,0x3b9baa,35),@(2601,0x3b9a36,16),@(2602,0x3b9ab2,32),@(2603,0x3b9b2e,32),@(2604,0x3b9c6e,6))) {
        $idW8,$posW8,$lenW8=$rowW8
        if ([BitConverter]::ToInt32($bytesW8,$posW8) -ne $idW8 -or $bytesW8[$posW8+11] -ne $lenW8) { throw "W8 client header changed for $idW8" }
    }
}
$table73.GetMethod('AddWaveRanks',$all).Invoke($null,@())
$waves = $r73[[uint16]11650]
$waveHit = $attackV1.GetMethod('WaveHit',$all)
Check 'A1 Wave ranks and stamina' ($waves[[byte]0].Power -eq 30280 -and $waves[[byte]4].Power -eq 30350 -and $waves[[byte]0].UseStamina -eq 30 -and $waves[[byte]0].Distance -eq 15)
Check 'A1 Wave fan and reach' ($waveHit.Invoke($null,[object[]]@(1,0,17,0,17)) -and $waveHit.Invoke($null,[object[]]@(1,0,1,-1,17)) -and -not $waveHit.Invoke($null,[object[]]@(1,0,1,2,17)) -and -not $waveHit.Invoke($null,[object[]]@(1,0,18,0,17)))
$costB1 = $game.GetType('Albetros.Game.Player',$true).GetMethod('RepairCost',$all)
Check 'B1 Albetros subtracts the rounded-down remaining value per item' ($costB1.Invoke($null,[object[]]@([uint32]101,[uint16]1,[uint16]3)) -eq 68)
Check 'B1 high price and durability do not overflow' ($costB1.Invoke($null,[object[]]@([uint32]200000,[uint16]30000,[uint16]40000)) -eq 50000)
$gemT2 = $game.GetType('Albetros.Game.Player',$true).GetMethod('TalismanGem',$all)
foreach ($fanT2 in @($true,$false)) {
    $baseT2 = if ($fanT2) { 100 } else { 120 }
    foreach ($tierT2 in 1..3) {
        Check "T2 $baseT2 tier $tierT2" ($gemT2.Invoke($null,[object[]]@([byte]($baseT2+$tierT2),$fanT2)) -eq @(0,100,300,500)[$tierT2] -and $gemT2.Invoke($null,[object[]]@([byte]($baseT2+$tierT2),(-not $fanT2))) -eq 0)
    }
}
$pointB2 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('PersonalVipPoint',$all)
$frameB2 = [byte[]]::new(25)
$frameB2[0] = 17
[BitConverter]::GetBytes([uint16]1128).CopyTo($frameB2,2)
foreach ($tierB2 in 1,2,3) {
    $idsB2 = foreach ($idB2 in 0..32) {
        $frameB2[8] = $idB2
        $resultB2 = $pointB2.Invoke($null,[object[]]@($frameB2,[byte]$tierB2))
        if ($resultB2) { $resultB2 }
    }
    $expectedB2 = @('',(1..5 -join ','),(1..31 -join ','))
    Check "B2 personal destinations VIP $tierB2" (($idsB2 -join ',') -eq $expectedB2[$tierB2-1])
}
$frameB2[8] = 1
$frameB2[4] = 1
Check 'B2 team request cannot travel solo' ($pointB2.Invoke($null,[object[]]@($frameB2,[byte]6)) -eq 0)
$askB3 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('VipQuestion',$all)
foreach ($pointB3 in 1,31) {
    $promptB3 = $askB3.Invoke($null,[object[]]@([int]$pointB3,'Alex'))
    Check "B3 team prompt $pointB3" ($promptB3.Length -eq 40 -and
        [BitConverter]::ToUInt16($promptB3,0) -eq 32 -and [BitConverter]::ToUInt16($promptB3,2) -eq 1128 -and
        [BitConverter]::ToInt32($promptB3,4) -eq 2 -and [BitConverter]::ToInt32($promptB3,8) -eq $pointB3 -and
        [BitConverter]::ToInt32($promptB3,12) -eq 30 -and $promptB3[20] -eq 0 -and
        [Text.Encoding]::ASCII.GetString($promptB3,16,4) -ceq 'Alex')
}
# E1: acceptance starts the duel. The next interaction is with the arena exit.
$npcDirE1 = Join-Path (Split-Path $game.Location) 'NPCs'
$duelE1 = [IO.File]::ReadAllBytes((Join-Path $npcDirE1 '31.npc'))
$menuE1 = [Text.Encoding]::ASCII.GetString($duelE1)
$exitE1 = [IO.File]::ReadAllText((Join-Path $npcDirE1 '10.npc'))
Check 'NPC 31 offers duel or cancel and acceptance starts DuelistSession' (
    $rules.GetMethod('NativeRecipeScriptMatches',$all).Invoke($null,[object[]]@([uint32]31,$duelE1)) -and
    (([regex]::Matches($menuE1,'Link\("[^"]+", (\d+)\)') | ForEach-Object { $_.Groups[1].Value }) -join ',') -eq '1,255' -and
    $menuE1 -match 'if\(Option == 1\):\s+Client\.DuelistSession\(\)\s+return 0')
Check 'NPC 10 clears the duel and returns to Twin City' ($exitE1 -match 'if\(Option == 0\):\s+Client\.Duelist = None\s+Teleport\(438,382,1002\)')
$roomD1 = $game.GetType('Albetros.Game.NpcServices',$true).GetMethod('EliteRoom',$all)
$openD1 = [datetime]::new(2026,12,25,19,55,0)
foreach ($caseD1 in @(@(70,2075,11),@(99,2075,11),@(100,2076,9),@(119,2076,9),@(120,2077,7),@(129,2077,7),@(130,2078,5))) {
    $levelD1,$mapD1,$minutesD1 = $caseD1
    $endD1 = $openD1.AddMinutes($minutesD1)
    foreach ($timeD1 in @($openD1,$endD1.AddSeconds(-1),$openD1.AddSeconds(-1),$endD1,$openD1.AddDays(1))) {
        $expectedD1 = if ($timeD1 -ge $openD1 -and $timeD1 -lt $endD1) { $mapD1 } else { 0 }
        Check "D1 level $levelD1 at $timeD1" ($roomD1.Invoke($null,[object[]]@($levelD1,$timeD1)) -eq $expectedD1)
    }
}
Check 'D1 below 70' ($roomD1.Invoke($null,[object[]]@(69,$openD1)) -eq 0)
Check 'RUN2 staged promotion and rollback' ((& "$PSScriptRoot\Test-RelayRelease.ps1") -eq 'RELAY_RELEASE=PASS')
$bot10Checks = & "$PSScriptRoot\..\$relayOutput\ClassicEvolution.Native\ClassicEvolution.Bot.exe" --check
Check 'BOT10 shared visitor retreat and private inventory' ($LASTEXITCODE -eq 0 -and $bot10Checks -contains 'BOT10_VISITOR_PASS')
Check 'BOT10 Market requires fresh arrival and rejects stale coordinates' ($LASTEXITCODE -eq 0 -and $bot10Checks -contains 'BOT10_MARKET_PASS')
Check 'BOT10 only fresh local chat from the other bot counts' ($LASTEXITCODE -eq 0 -and $bot10Checks -contains 'BOT10_CHAT_PASS')
Check 'BOT10 Meteor charge, keeper replies and ground identity' ($LASTEXITCODE -eq 0 -and $bot10Checks -contains 'BOT10_ITEMS_PASS')
Check 'BOT10 Market sale requires a single bag Meteor and no visitor' ($LASTEXITCODE -eq 0 -and $bot10Checks -contains 'BOT10_SALE_PASS')
$traceSK11 = $attackV1.GetMethod('EmptyTrace', $all)
foreach ($idSK11 in 10309,1150,1160,1320,6001,6002,6004,7017,10313,10363,30010) {
    Check "SK11 trace $idSK11 needs a first target" ($traceSK11.Invoke($null,[object[]]@([uint16]$idSK11,0)) -and
        -not $traceSK11.Invoke($null,[object[]]@([uint16]$idSK11,1)))
}
Check 'SK11 empty FastBlade still animates' (-not $traceSK11.Invoke($null,[object[]]@([uint16]1045,0)))
Check 'SK11 unsupported cast returns before shape cost' ($codeV1 -match 'if \(spell.Sort != SpellSort.Specials\)\s*\{\s*RefuseEmptySpell\(caller5987\);\s*return;\s*\}\s*var changer')
Check 'SK11 guard checks final 1105 before screen send' ($codeV1 -match 'if \(EmptyTrace\(ToSend.SpellID, ToSend.TargetCount\)\)\s*\{\s*RefuseEmptySpell\(caller5987\);\s*return;\s*\}\s*user.SendToScreen\(ToSend, true\)')
$table73.GetMethod('AddChainBoltRank',$all).Invoke($null,@())
$baseSK11 = $r73[[uint16]10309][[byte]0]
Check 'SK11B missing starter rank restored' ($baseSK11.Power -eq 275 -and $baseSK11.Distance -eq 9 -and $baseSK11.NeedXP -eq 1 -and $baseSK11.Status -eq 88 -and $baseSK11.NeedExperience -eq 628464)
$limitSK11 = $attackV1.GetMethod('BoltLimit',$all)
$damageSK11 = $attackV1.GetMethod('BoltDamage',$all)
$encodeSK11 = $game.GetType('Albetros.Game.Packet.UseSpell',$true).GetMethod('EncodeNative',$all)
$botSK11 = [Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\$relayOutput\ClassicEvolution.Native\ClassicEvolution.Bot.exe").Path)
$worldSK11 = $botSK11.GetType('BotWorld',$true)
$hitSK11 = $botSK11.GetType('BotHit',$true)
foreach ($rankSK11 in 0..4) {
    $nSK11 = $limitSK11.Invoke($null,[object[]]@($rankSK11))
    $legacySK11 = [Client1022]::RankedSpell(10309,$rankSK11,$nSK11)
    $frameSK11 = $encodeSK11.Invoke($null,[object[]](,$legacySK11))
    Check "SK11B rank $rankSK11 ordered 5987 trace" ($nSK11 -eq @(2,2,3,4,4)[$rankSK11] -and
        $frameSK11[19] -eq $nSK11 -and [BitConverter]::ToUInt16($frameSK11,12) -eq 10309 -and
        [BitConverter]::ToUInt16($frameSK11,14) -eq $rankSK11 -and [BitConverter]::ToUInt32($frameSK11,20) -eq 400001 -and
        [BitConverter]::ToUInt32($frameSK11,20+32*($nSK11-1)) -eq (400000+$nSK11))
    foreach ($sideSK11 in 'caster','observer') {
        $receiverSK11 = [Activator]::CreateInstance($worldSK11,$true)
        $uidSK11 = if ($sideSK11 -eq 'caster') { 1000001 } else { 1000002 }
        $worldSK11.GetField('Uid',$all).SetValue($receiverSK11,[uint32]$uidSK11)
        $worldSK11.GetMethod('Apply',$all).Invoke($receiverSK11,[object[]](,$frameSK11))
        $hitsSK11 = $worldSK11.GetField('Hits',$all).GetValue($receiverSK11)
        $targetsSK11 = foreach ($hit in $hitsSK11) {
            if ($hitSK11.GetField('From',$all).GetValue($hit) -eq 1000001 -and
                $hitSK11.GetField('Skill',$all).GetValue($hit) -eq 10309) {
                $hitSK11.GetField('To',$all).GetValue($hit)
            }
        }
        Check "SK11 $sideSK11 rank $rankSK11 decodes every hop" ($hitsSK11.Count -eq $nSK11 -and
            ($targetsSK11 -join ',') -eq ((400001..(400000+$nSK11)) -join ','))
        $expectedPathSK11 = (400001..(400000+$nSK11) | ForEach-Object { "1000001/$_/55" }) -join ','
        Check "SK11 $sideSK11 rank $rankSK11 reports ordered damage" (
            $worldSK11.GetMethod('BoltPath',$all).Invoke($receiverSK11,$null) -eq $expectedPathSK11)
        # An empty trace after valid hits must still be visible to boltcheck.
        $emptySK11 = [Client1022]::RankedSpell(10309,$rankSK11,0)
        $badSK11 = $encodeSK11.Invoke($null,[object[]](,$emptySK11))
        $worldSK11.GetMethod('Apply',$all).Invoke($receiverSK11,[object[]](,$badSK11))
        Check "SK11 $sideSK11 rank $rankSK11 records empty trace" ($hitsSK11.Count -eq $nSK11+1 -and
            $hitSK11.GetField('Skill',$all).GetValue($hitsSK11[$nSK11]) -eq 10309 -and
            $hitSK11.GetField('To',$all).GetValue($hitsSK11[$nSK11]) -eq 0)
    }
}
foreach ($hopSK11 in 0..3) {
    Check "SK11B damage hop $hopSK11" ($damageSK11.Invoke($null,[object[]]@(1625,$hopSK11)) -eq @(1625,1300,975,650)[$hopSK11])
}
Check 'SK11B XP activation ends before trace' ($codeV1 -match '(?s)RemoveFlag1\(Effect1.StartXp\);\s*caller5987.XP = 0;.*?AddEffect2\(Effect2.ChainBoltActive, 30000\);\s*caller5987.NextAttack = [^;]+;\s*return;')
$repeatSK11 = $attackV1.GetMethod('BoltRepeat',$all)
$typeSK11 = $repeatSK11.GetParameters()[0].ParameterType
$castSK11 = [Activator]::CreateInstance($typeSK11)
$typeSK11.GetField('SenderId').SetValue($castSK11,[uint32]1000001)
$typeSK11.GetField('TargetId').SetValue($castSK11,[uint32]400001)
$typeSK11.GetField('Effect').SetValue($castSK11,[uint32]10309)
$typeSK11.GetField('Action').SetValue($castSK11,[Enum]::Parse($typeSK11.GetField('Action').FieldType,'MagicAttack'))
$againSK11 = $repeatSK11.Invoke($null,[object[]]@(,$castSK11.PSObject.BaseObject))
Check 'SK11E chain goes on as a plain attack on the same target' (
    "$($typeSK11.GetField('Action').GetValue($againSK11))" -eq 'Attack' -and $typeSK11.GetField('Effect').GetValue($againSK11) -eq 0 -and
    $typeSK11.GetField('SenderId').GetValue($againSK11) -eq 1000001 -and $typeSK11.GetField('TargetId').GetValue($againSK11) -eq 400001)
Check 'SK11E only a chain that was sent is repeated' ($codeV1 -match '(?s)user.SendToScreen\(ToSend, true\);.{0,1200}?if \(spellID == 10309 && \(plainAttack \|\| user.Map.ID == 1039\)\)\s*r.AttackPacket = BoltRepeat\(packet\);')
Check 'SK11E a dead target or another shape throws no chain' ($codeV1 -match '(?s)"target_dead"\);.{0,400}?ContainsFlag2\(Effect2.ChainBoltActive\) && user.Skills.ContainsKey\(10309\) &&\s*!\(\(Player\)user\).Shaped\).{0,200}?ProcessMagicAttack\(packet, user, true\);')
# FX1: one rule for the name colour, the points are saved with the character, and a failed save cannot stop a death.
$colourFX1 = $playerType.GetMethod('NameColourFlags', $all)
foreach ($caseFX1 in @(0,0), @(29,0), @(30,0x4000), @(99,0x4000), @(100,0x8000), @(10000,0x8000)) {
    foreach ($beforeFX1 in 0x1, 0x4001, 0x8021) {
        $nextFX1 = $colourFX1.Invoke($null, [object[]]@([uint64]$beforeFX1, [int]$caseFX1[0]))
        Check "FX1 colour of $($caseFX1[0]) points from $beforeFX1" ($nextFX1 -eq [uint64](($beforeFX1 -band 0x3fff) -bor $caseFX1[1]))
    }
}
$playerFX1 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Objects/Player.cs')
$hitFX1 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Handlers/Attack/Handler.cs')
$loginFX1 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Packet/PacketHandler.cs')
Check 'FX1 points go to Characters and a failed save is only logged' ($playerFX1 -match 'try \{ Database\.ModifyCharacter\(value, "Pk", UID\); \}\s*catch \(Exception error\)' -and $playerFX1 -notmatch 'ModifyAccount\(')
Check 'FX1 death comes before the points' ($hitFX1 -match '(?s)attacked\.Health = 0;.{0,900}?attacked\.Kill\(attacker\);\s*if \(hunter != null && pkPoints != 0\) hunter\.PkPoints \+= pkPoints;' -and [regex]::Matches($hitFX1, 'PkPoints \+=').Count -eq 1)
$loginColourFX1 = 'user\.FinishedLogin = true;\s+' +
    'if \(user\.UsesNative5987Game && !user\.Equipment\.SeparateNativeHands\(\)\)\s*\{\s*' +
    'Console\.WriteLine\("NATIVE_HAND_REPAIR_FAILED uid=\{0\}", user\.UID\);\s+' +
    'user\.Disconnect\(false\);\s+return;\s*\}\s+user\.ShowNameColour\(\);'
Check 'FX1 failed hand repair disconnects and successful login shows colour' ($loginFX1 -match $loginColourFX1)
Check 'FX1 colour is shown after both revivals' ([regex]::Matches($playerFX1, 'RemoveFlag1\(Effect1\.Dead\);\s*ShowNameColour\(\);').Count -eq 2)
# FX2: message 1024 in both known layouts, no sum that runs over, and life and mana follow the attributes.
$readFX2 = $playerType.GetMethod('TryDecodeAttributes', $all); $spendFX2 = $playerType.GetMethod('SpendPoints', $all)
function Frame-FX2([int]$body, [int]$at, [uint32]$uid, [uint32[]]$add) {
    [byte[]]$f = New-Object byte[] ($body + 8)
    [BitConverter]::GetBytes([uint16]$body).CopyTo($f, 0); [BitConverter]::GetBytes([uint16]1024).CopyTo($f, 2)
    [BitConverter]::GetBytes($uid).CopyTo($f, $at - 4)
    for ($i = 0; $i -lt 4; $i++) { [BitConverter]::GetBytes($add[$i]).CopyTo($f, $at + 4 * $i) }
    , $f
}
function Read-FX2([byte[]]$frame) { $a = [object[]]@($frame, [uint32]1000001, $null); if ($readFX2.Invoke($null, $a)) { $a[2] -join ',' } else { 'refused' } }
Check 'FX2 the original layout of 1024 is read' ((Read-FX2 (Frame-FX2 24 8 1000001 @(1, 2, 3, 4))) -eq '1,2,3,4')
Check 'FX2 the layout with a tick is read' ((Read-FX2 (Frame-FX2 28 12 1000001 @(1, 2, 3, 4))) -eq '1,2,3,4')
Check 'FX2 a layout that is not known is refused' ((Read-FX2 (Frame-FX2 28 12 1000002 @(1, 2, 3, 4))) -eq 'refused' -and (Read-FX2 (Frame-FX2 20 8 1000001 @(1, 2, 3, 4))) -eq 'refused')
function Spend-FX2([uint32[]]$add, [uint16]$free = 10, [uint16]$old = 5) {
    $r = $spendFX2.Invoke($null, [object[]]@([uint16[]]@($old, 6, 7, 8), $free, $add)); if ($null -eq $r) { 'refused' } else { $r -join ',' }
}
Check 'FX2 points go to the four attributes' ((Spend-FX2 @(1, 2, 3, 4)) -eq '6,8,10,12,0' -and (Spend-FX2 @(0, 0, 9, 0)) -eq '5,6,16,8,1')
foreach ($forgedFX2 in @(4294967295, 1, 0, 0), @(4294967295, 6, 0, 0), @(2147483648, 2147483648, 0, 0), @(11, 0, 0, 0), @(5, 5, 1, 0), @(0, 0, 0, 0)) {
    Check "FX2 forged $($forgedFX2 -join ',') is refused" ((Spend-FX2 $forgedFX2) -eq 'refused')
}
Check 'FX2 an attribute never runs over' ((Spend-FX2 @(2, 0, 0, 0) 10 65534) -eq 'refused')
$manFX2 = New-Raw $playerType
$stepsFX2 = foreach ($name in 'CalculateMaxLife', 'CalculateMaxMana', 'CutToMaximum') { $playerType.GetMethod($name, $all) }
function Most-FX2([uint16]$vitality, [uint16]$spirit) {
    Set-Field $manFX2 'Vitality' $vitality; Set-Field $manFX2 'Spirit' $spirit
    foreach ($m in $stepsFX2) { [void]$m.Invoke($manFX2.PSObject.BaseObject, $null) }
    "$($manFX2.Health)/$($manFX2.MaxHealth) $($manFX2.Mana)/$($manFX2.MaxMana)"
}
Set-Field $manFX2 '_health' ([uint32]200); Set-Field $manFX2 '_mana' ([uint16]40)
Check 'FX2 more vitality and spirit raise the maximum and leave life and mana' ((Most-FX2 10 10) -eq '200/270 40/50' -and (Most-FX2 20 20) -eq '200/540 40/100')
Check 'FX2 less vitality and spirit cut life and mana' ((Most-FX2 5 5) -eq '135/135 25/25')
Check 'FX2 commands and message 1024 recalculate, cut and save once' ([regex]::Matches($playerFX1, '(?m)^\s+ShowAttributes\(\);').Count -eq 2 -and
    $playerFX1 -match 'SendAttributes\(\);\s*Recalculate\(\);\s*CutToMaximum\(\);\s*Save\(\);')
# FX12: one rule for the way back, with the rows of cq_map (type, portal0) from Import-Albetros.sql.
$wayFX12 = $game.GetType('Albetros.Game.Handlers.WayBack', $true); $rowFX12 = $game.GetType('Albetros.Game.Structures+MapStatus', $true)
$mapsFX12 = $kernel.GetField('CQMAP', $all).GetValue($null); $keptFX12 = @($mapsFX12.Values); $mapsFX12.Clear()
$activeFX12 = $city.GetField('Active', $all); $wasFX12 = $activeFX12.GetValue($null); $activeFX12.SetValue($null, $true) # the new Twin City is loaded, as on the running server
foreach ($r in @(1002,8,300,278), @(1011,24576,193,266), @(1005,1,51,50), @(1028,10242,0,0), @(1036,30,303,237), @(1038,65666,0,0), @(1039,65550,29,72), @(6000,35138,29,72), @(6001,32835,30,76)) {
    $s = [Activator]::CreateInstance($rowFX12)
    foreach ($v in @('MapID', [uint32]$r[0]), @('DocID', [uint32]$r[0]), @('Type', [uint32]$r[1]), @('StartX', [uint16]$r[2]), @('StartY', [uint16]$r[3])) { $rowFX12.GetField($v[0], $all).SetValue($s, $v[1]) }
    $mapsFX12.Add([uint32]$r[0], $s.PSObject.BaseObject)
}
function Find-FX12([uint32]$previous) { $a = [object[]]@($previous, [uint16]0, [uint16]0); $to = $wayFX12.GetMethod('Find', $all).Invoke($null, $a); "$to $($a[1]) $($a[2])" }
function Next-FX12([uint32]$previous, [uint32]$from, [uint32]$to, [int]$points = 0) { $wayFX12.GetMethod('Next', $all).Invoke($null, [object[]]@($previous, $from, $to, $points)) }
foreach ($id in 0, 4242, 1002, 1005, 1028, 1036, 1038, 1039, 6000, 6001) { Check "FX12 from $id the way out leads to Twin City" ((Find-FX12 $id) -eq '1002 300 278') }
$castleFX12 = (Find-FX12 1011) -split ' '
Check "FX12 Phoenix Castle leads back to its own start point ($castleFX12)" ($castleFX12[0] -eq '1011' -and (Free-On 1011 $castleFX12[1] $castleFX12[2]) -and
    [Math]::Max([Math]::Abs([int]$castleFX12[1] - 193), [Math]::Abs([int]$castleFX12[2] - 266)) -le 10)
Check 'FX12 the Guild War map is not kept as the place before' ((Next-FX12 1011 1011 1038) -eq 1002 -and (Next-FX12 1011 1038 1036) -eq 1002 -and (Next-FX12 1038 1036 1039) -eq 1002)
Check 'FX12 a city is kept, also from the Market to the Training Ground' ((Next-FX12 1002 1011 1036) -eq 1011 -and (Next-FX12 1011 1036 1039) -eq 1011 -and (Next-FX12 1002 1036 1011) -eq 1011 -and (Next-FX12 1011 0 1036) -eq 1011)
foreach ($npc in 45, 600075) {
    $s = $service.GetMethod('PreviousMapFor', $all).Invoke($null, [object[]]@([uint32]$npc, [uint32]1, [uint32]1038))
    Check "FX12 NPC $npc leads out after the Guild War map" ($s -and (@('Map', 'X', 'Y' | ForEach-Object { $service.GetField($_, $all).GetValue($s) }) -join ' ') -eq '1002 300 278')
}
$mapsFX12.Clear(); foreach ($s in $keptFX12) { $mapsFX12.Add($s.MapID, $s) }; $activeFX12.SetValue($null, $wasFX12)
$stateFX12 = $playerType.GetMethod('NpcStateRefusal', $all)
function State-FX12([bool]$alive, [bool]$trading, [bool]$vending, [bool]$near) { $stateFX12.Invoke($null, [object[]]@($alive, $trading, $vending, $near)) }
Check 'FX12 dead, trading, selling and far away each have their own line' ($null -eq (State-FX12 $true $false $false $true) -and
    @((State-FX12 $false $false $false $true), (State-FX12 $true $true $false $true), (State-FX12 $true $false $true $true), (State-FX12 $true $false $false $false) | Where-Object { $_ } | Select-Object -Unique).Count -eq 4)
$npcFX12 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Handlers/Npc.cs')
Check 'FX12 the pages say the reason' ($npcFX12.Contains('Page(user, 116, user.Money < 300 ? "Sorry, you do not have 300 silver." : user.NpcRefusal,') -and
    $npcFX12 -match 'TryNativePaidNpcService\(LadyLuck, 1\)[^;]+Page\(user, face, user\.NpcRefusal,' -and
    $npcFX12.Contains('freePage.AddTextLine(user.NpcRefusal);') -and
    $npcFX12.Contains('servicePage.AddTextLine(done ? "Skill learned." : user.NpcRefusal);') -and
    $npcFX12 -match 'case Handlers\.WayBack\.Warden:[^:]+Page\(user, 9, user\.JailMessage,[^:]+!user\.TryNativePaidNpcService\(npc, option\)[^;]+Page\(user, 9, user\.NpcRefusal,' -and
    $npcFX12 -match 'case CpAdmin:[^:]+!user\.TryNativePaidNpcService\(npc, option\)[^;]+Page\(user, 20, user\.NpcRefusal,' -and
    $npcFX12 -match 'TryNativeBuyTeleporter\(npcID, linkBack\);[^}]*to place your teleporter now\." : user\.NpcRefusal\)')
Check 'FX12 login passes the previous map through the shared resolver to WayBack' (
    $loginFX1 -match 'ResolveLoginPlace\(ref mapId, ref x, ref y, player\.PreviousMap, out reason\)' -and
    $loginFX1 -match 'mapId = Handlers\.WayBack\.Find\(previous, out x, out y\)')
Check 'FX12 every journey keeps the place before by the one rule' ([regex]::Matches($playerFX1, 'WayBack\.Next\(').Count -eq 6 -and $playerFX1 -notmatch 'previous = MapID')
# FX14. Load the original cq_map columns as Database.LoadMapInfo does, including Twin City arrivals.
$mapsFX12.Clear()
$activeFX12.SetValue($null, $true)
$handlerFX14 = $game.GetType('Albetros.Game.PacketHandler', $true)
$resolveFX14 = $handlerFX14.GetMethod('TryResolveNativeDeathSpawn', $all)
$arriveFX14 = $city.GetMethod('Arrive', $all)
# Albetros-Validation is beside the primary checkout, even for a linked worktree.
$primaryFX14 = Split-Path -Parent $PSScriptRoot
if (Test-Path -LiteralPath (Join-Path $primaryFX14 '.git') -PathType Leaf) {
    $commonFX14 = git -C $PSScriptRoot rev-parse --path-format=absolute --git-common-dir
    if ($LASTEXITCODE -ne 0 -or !$commonFX14) { throw 'Cannot locate the primary checkout for Import-Albetros.sql' }
    $primaryFX14 = Split-Path -Parent $commonFX14
}
$sqlFX14 = Join-Path (Split-Path -Parent $primaryFX14) 'Albetros-Validation\Import-Albetros.sql'
if (!(Test-Path -LiteralPath $sqlFX14 -PathType Leaf)) { throw "Missing FX14 map fixture: $sqlFX14" }
foreach ($lineFX14 in [IO.File]::ReadLines($sqlFX14)) {
    if (!$lineFX14.StartsWith('INSERT INTO cq_map VALUES')) { continue }
    $r = $lineFX14 -split "'"
    $a = [object[]]@([uint32]$r[1], [uint16]$r[23], [uint16]$r[25])
    $arriveFX14.Invoke($null, $a)
    $s = [Activator]::CreateInstance($rowFX12)
    foreach ($v in @('MapID', $a[0]), @('Type', [uint32]$r[9]), @('StartX', $a[1]), @('StartY', $a[2]), @('RebornMap', [uint32]$r[27])) {
        $rowFX12.GetField($v[0], $all).SetValue($s, $v[1])
    }
    $mapsFX12.Add($a[0], $s.PSObject.BaseObject)
}
$deadFX14 = New-Raw $playerType
$cipherFX14 = Find-Field $playerType 'nativeCryptographer'
$cipherFX14.SetValue($deadFX14, (New-Raw $cipherFX14.FieldType))
$deadFX14.MapID = 700
$loginArgsFX14 = [object[]]@($deadFX14.PSObject.BaseObject)
Check 'FX14 dead in practice can log back in at Twin City' ($handlerFX14.GetMethod('RecoverNativeDeathOnLogin', $all).Invoke($null, $loginArgsFX14) -and
    $handlerFX14.GetMethod('ValidateWorldSpawn', $all).Invoke($null, $loginArgsFX14) -and $deadFX14.Health -eq 1 -and
    $deadFX14.MapID -eq 1002 -and $deadFX14.X -eq 300 -and $deadFX14.Y -eq 278)
foreach ($tileCF1 in @(522,333), @(533,322)) {
    $deadFX14.MapID = 1002
    $deadFX14.X = $tileCF1[0]
    $deadFX14.Y = $tileCF1[1]
    (Find-Field $playerType '_health').SetValue($deadFX14.PSObject.BaseObject, [uint32]0)
    Check "CF1 dead at guard $tileCF1 logs back in alive in the square" (
        $handlerFX14.GetMethod('RecoverNativeDeathOnLogin', $all).Invoke($null, $loginArgsFX14) -and
        $handlerFX14.GetMethod('ValidateWorldSpawn', $all).Invoke($null, $loginArgsFX14) -and
        $deadFX14.Health -gt 0 -and $deadFX14.MapID -eq 1002 -and $deadFX14.X -eq 300 -and $deadFX14.Y -eq 278)
}
Check 'FX14 all original maps loaded' ($mapsFX12.Count -eq 216)
$validateP1 = $handlerFX14.GetMethod('ValidateWorldSpawn', $all)
$noticeP1 = Find-Field $playerType 'LoginLocationNotice'
function Test-LoginPlaceP1([uint32]$map, [uint16]$x, [uint16]$y, [uint32]$previous) {
    $p = New-Raw $playerType
    $p.MapID = $map; $p.X = $x; $p.Y = $y; $p.PreviousMap = $previous
    $argsP1 = [object[]]@($p.PSObject.BaseObject)
    if (!$validateP1.Invoke($null, $argsP1) -or !(Free-On $p.MapID $p.X $p.Y)) { return 'invalid' }
    $place = "$($p.MapID) $($p.X) $($p.Y)"
    $notice = $noticeP1.GetValue($p)
    if (!$validateP1.Invoke($null, $argsP1) -or !$validateP1.Invoke($null, $argsP1) -or
        $place -ne "$($p.MapID) $($p.X) $($p.Y)" -or $notice -ne $noticeP1.GetValue($p)) { return 'unstable' }
    if ($notice) {
        $destination = if ($p.MapID -eq 1002) { 'Twin City' } else { "map $($p.MapID)" }
        if ($notice -cne "Your saved location was unavailable. You are now at $destination ($($p.X), $($p.Y)).") { return 'invalid' }
        return "moved $place"
    }
    return $place
}
Check 'P1 waiting room portal with no return point' ((Test-LoginPlaceP1 1616 62 100 1616) -eq 'moved 1002 300 278')
Check 'P1 waiting room honors a valid previous map' ((Test-LoginPlaceP1 1616 62 100 1011) -eq "moved $(Find-FX12 1011)")
Check 'FX12 waiting room login after Guild War uses the safe return point' ((Test-LoginPlaceP1 1616 62 100 1038) -eq 'moved 1002 300 278')
Check 'P1 unknown map and blocked tile recover' ((Test-LoginPlaceP1 4294967295 1 1 0) -eq 'moved 1002 300 278' -and
    (Test-LoginPlaceP1 1015 192 212 0) -eq 'moved 1002 300 278')
Check 'P1 valid login stays put without a notice' ((Test-LoginPlaceP1 1002 300 278 1011) -eq '1002 300 278')
# D31-LOGIN1004. Replay the saved Job Center position through all three validations.
Check 'D31 Job Center retains the reported logout tile' ((Test-LoginPlaceP1 1004 47 53 1015) -eq '1004 47 53')
Check 'D31 Job Center invalid tile still takes WayBack' ((Test-LoginPlaceP1 1004 65535 65535 1015) -eq "moved $(Find-FX12 1015)")
$strictD31 = $handlerFX14.GetMethod('InvalidLoginPlace',$all)
Check 'D31 record restriction still applies outside saved login' ($strictD31.Invoke($null,[object[]]@([uint32]1004,[uint16]47,[uint16]53,$false)) -eq 'record-disabled')
$otherD31 = [uint32]40001004
$mapsFX12.Add($otherD31,$mapsFX12[[uint32]1004])
try {
    Check 'D31 other record-disabled map still rejected' ($strictD31.Invoke($null,[object[]]@($otherD31,[uint16]47,[uint16]53,$true)) -eq 'record-disabled')
} finally { [void]$mapsFX12.Remove($otherD31) }
# JL1: a prisoner in the Training Ground belongs to the jail; everybody else keeps the rule of FX12.
function May-JL1([uint32]$map, [uint32]$previous, [uint32]$to) { [bool]$wayFX12.GetMethod('MayGo', $all).Invoke($null, [object[]]@($map, $previous, $to)) }
function Out-JL1([uint32]$map, [uint32]$previous) { $a = [object[]]@($map, $previous, [uint16]0, [uint16]0); $to = $wayFX12.GetMethod('Out', $all).Invoke($null, $a); "$to $($a[2]) $($a[3])" }
# The jail is the same in the client, so it is not among the Native5987Maps; it comes from the maps of the server.
$wallsJL1 = $kernel.GetField('DmapHandler', $all).GetValue($null).Maps
$fileJL1 = [IO.File]::OpenRead((Join-Path (Split-Path $game.Location) 'Map\Map\smap\6000.smap'))
try { $wallsJL1[6000] = $wallsJL1.GetType().GetGenericArguments()[1].GetMethod('Read', $all).Invoke($null, [object[]]@($fileJL1.PSObject.BaseObject, [int]6000)) } finally { $fileJL1.Dispose() }
[void]$kernel.GetMethod('ShareJailWalls', $all).Invoke($null, [object[]]@($wallsJL1.PSObject.BaseObject))
Check 'JL1 both jails have the walls of the prison map' ($wallsJL1.ContainsKey(6001) -and [object]::ReferenceEquals($wallsJL1[6000], $wallsJL1[6001]) -and
    (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Kernel.cs')) -match 'ShareJailWalls\(DmapHandler\.Maps\);')
foreach ($jailJL1 in 6000, 6001) {
    $cellJL1 = Out-JL1 1039 $jailJL1; $p = $cellJL1 -split ' '; $rowJL1 = $mapsFX12[[uint32]$jailJL1]
    Check "JL1 from the Training Ground back to jail $jailJL1 ($cellJL1)" ($p[0] -eq "$jailJL1" -and (Free-On $p[0] $p[1] $p[2]) -and
        [Math]::Max([Math]::Abs([int]$p[1] - $rowJL1.StartX), [Math]::Abs([int]$p[2] - $rowJL1.StartY)) -le 10 -and (Out-JL1 $jailJL1 1002) -eq $cellJL1)
    Check "JL1 the jail $jailJL1 is kept only for the Training Ground" ((Next-FX12 1002 $jailJL1 1039) -eq $jailJL1 -and (Next-FX12 $jailJL1 1039 1039) -eq $jailJL1 -and
        (Next-FX12 $jailJL1 1039 1002) -eq 1002 -and (Next-FX12 $jailJL1 1039 1036) -eq 1002 -and (Next-FX12 1002 $jailJL1 1036) -eq 1002 -and (Next-FX12 $jailJL1 1011 1039) -eq 1011)
    $s = $service.GetMethod('PreviousMapFor', $all).Invoke($null, [object[]]@([uint32]600075, [uint32]1, [uint32]$jailJL1))
    Check "JL1 BoxerHuang leads to jail $jailJL1" ((@('Map', 'X', 'Y' | ForEach-Object { $service.GetField($_, $all).GetValue($s) }) -join ' ') -eq $cellJL1)
    Check "JL1 login in the Training Ground leads to jail $jailJL1" ((Test-LoginPlaceP1 1039 217 215 $jailJL1) -eq "moved $cellJL1")
    foreach ($mapJL1 in 1039, $jailJL1) {
        (Find-Field $playerType '_pk').SetValue($deadFX14.PSObject.BaseObject, [int16]100)
        $deadFX14.MapID = $mapJL1; $deadFX14.PreviousMap = $jailJL1; (Find-Field $playerType '_health').SetValue($deadFX14.PSObject.BaseObject, [uint32]0)
        Check "JL1 dead on $mapJL1 the login leads to jail $jailJL1" ($handlerFX14.GetMethod('RecoverNativeDeathOnLogin', $all).Invoke($null, $loginArgsFX14) -and
            "$($deadFX14.MapID) $($deadFX14.X) $($deadFX14.Y)" -eq $cellJL1)
    }
    Check "JL1 a prisoner of $jailJL1 goes only between jail and Training Ground" (
        (May-JL1 $jailJL1 1002 1039) -and (May-JL1 $jailJL1 1002 $jailJL1) -and (May-JL1 1039 $jailJL1 $jailJL1) -and (May-JL1 1039 $jailJL1 1039) -and
        -not @(1002, 1011, 1036, 1616, 700, 1038 | Where-Object { (May-JL1 $jailJL1 1002 $_) -or (May-JL1 1039 $jailJL1 $_) }))
}
(Find-Field $playerType '_pk').SetValue($deadFX14.PSObject.BaseObject, [int16]0)
[void]$wallsJL1.Remove(6001)
try {
    $deadFX14.MapID = 1039; $deadFX14.PreviousMap = 6001
    (Find-Field $playerType '_health').SetValue($deadFX14.PSObject.BaseObject, [uint32]0)
    Check 'JL1 failed death recovery keeps the jail record' (-not $handlerFX14.GetMethod('RecoverNativeDeathOnLogin', $all).Invoke($null, [object[]]@($deadFX14.PSObject.BaseObject)) -and
        $deadFX14.MapID -eq 1039 -and $deadFX14.PreviousMap -eq 6001)
    Check 'JL1 no jail floor means no city fallback' ((Out-JL1 1039 6001) -eq '0 0 0' -and
        (Test-LoginPlaceP1 1039 217 215 6001) -eq 'invalid' -and (Test-LoginPlaceP1 6001 0 0 1002) -eq 'invalid')
} finally { $wallsJL1[6001] = $wallsJL1[6000] }
$buttonJL3 = $botSK11.GetType('BotPlayer',$true).GetMethod('CityRevive',$all).Invoke($null,[object[]]@([uint32]1000001))
$decodeJL3 = $game.GetType('Albetros.Game.Packet.DataPacket',$true).GetMethod('TryDecodeNativeCityRevive',$all)
Check 'JL3 bot sends the native revive button for its own player' (
    $decodeJL3.Invoke($null,[object[]]@($buttonJL3,[uint32]1000001)) -and
    -not $decodeJL3.Invoke($null,[object[]]@($buttonJL3,[uint32]1000002)))
$runningJL3 = $war68.GetField('Running', $all)
$wasJL3 = $runningJL3.GetValue($null)
$spawnJL3 = $handlerFX14.GetMethod('TryResolveGuildWarDeath', $all)
try {
    foreach ($activeJL3 in $true, $false) {
        $runningJL3.SetValue($null, $activeJL3)
        $expectedJL3 = if ($activeJL3) { '6001 30 76' } else { '1002 300 278' }
        $a = [object[]]@([uint32]1038, [uint32]0, [uint16]0, [uint16]0)
        Check "JL3 button with war running=$activeJL3" ($spawnJL3.Invoke($null, $a) -and ($a[1..3] -join ' ') -eq $expectedJL3)
        $deadFX14.MapID = 1038; $deadFX14.PreviousMap = 1002
        (Find-Field $playerType '_health').SetValue($deadFX14.PSObject.BaseObject, [uint32]0)
        Check "JL3 dead login with war running=$activeJL3" ($handlerFX14.GetMethod('RecoverNativeDeathOnLogin', $all).Invoke($null, $loginArgsFX14) -and
            $handlerFX14.GetMethod('ValidateWorldSpawn', $all).Invoke($null, $loginArgsFX14) -and $deadFX14.Health -eq 1 -and
            "$($deadFX14.MapID) $($deadFX14.X) $($deadFX14.Y)" -eq $expectedJL3)
    }
} finally { $runningJL3.SetValue($null, $wasJL3) }
$pardonJL3 = $services.GetMethod('WarPardon', $all)
$satJL3 = [datetime]::new(2026,12,26)
foreach ($minuteJL3 in 719,720,725,726,749,750,755,756,899,900) {
    $whenJL3 = $satJL3.AddMinutes($minuteJL3)
    Check "JL3 Saturday minute $minuteJL3 and immediate pardon on stop" (
        $pardonJL3.Invoke($null, [object[]]@($true, $whenJL3)) -eq ($minuteJL3 -in 720,725,750,755,900) -and
        $pardonJL3.Invoke($null, [object[]]@($false, $whenJL3)) -and
        $pardonJL3.Invoke($null, [object[]]@($true, $whenJL3.AddDays(1))) -eq ($minuteJL3 -in 720,725,750,755,900))
}
$exitJL3 = $service.GetMethod('For', $all).Invoke($null, [object[]]@([uint32]140, [uint32]2, [int16]150))
$landingJL3 = @('Map','X','Y','Cost' | ForEach-Object { $service.GetField($_, $all).GetValue($exitJL3) })
Check 'JL3 free Warden exit to walkable Twin City even for black names' (
    $landingJL3[0] -eq 1002 -and $landingJL3[3] -eq 0 -and (Free-On 1002 $landingJL3[1] $landingJL3[2]))
foreach ($cityJL1 in 1002, 1011, 1020, 1000, 1015) {
    Check "JL1 a free player from $cityJL1 goes back there" ((Next-FX12 1002 $cityJL1 1039) -eq $cityJL1 -and (Out-JL1 1039 $cityJL1) -eq (Find-FX12 $cityJL1) -and
        ((Out-JL1 1039 $cityJL1) -split ' ')[0] -eq "$cityJL1" -and (May-JL1 1039 $cityJL1 1036))
}
Check 'JL1 every way asks the one rule before it costs anything' (
    [regex]::Matches($playerFX1, '!MayTravel\(').Count -eq 5 -and
    $playerFX1 -match '(?s)internal bool TryEnterDisCity\(\)[^;]*!MayTravel\(4021\)[^;]*return false;' -and
    $playerFX1 -match 'npc != global::Albetros\.Game\.Handlers\.WayBack\.Warden && !MayTravel\(map\)' -and
    $playerFX1 -match '\|\| player\.RefuseJailed\(\)\) return false;\s+uint previous =' -and $playerFX1 -match 'UsesNative5987Game && RefuseJailed\(\)\) return false;' -and
    $loginFX1 -match 'if \(user\.RefuseJailed\(\)\) return;\s+int mode' -and $loginFX1 -match 'user\.MapID == 1616 \|\| user\.JailEvent \|\|\s+!Handlers\.WayBack\.Jail\(user\.MapID\) && user\.RefuseJailed\(\)\) return;')
$exitP1 = $handlerFX14.GetMethod('WaitingRoomExit', $all)
function Test-WaitingExitP1([uint32]$from, [uint16]$x, [uint16]$y, [uint32]$previous = 0) {
    $p = New-Raw $playerType
    $p.MapID = 1616; $p.X = 62; $p.Y = 100
    $p.PreviousMap = $previous
    $p.PreviousMapUSEINTOURNIES = $from; $p.PreviousX = $x; $p.PreviousY = $y
    $a = [object[]]@($p.PSObject.BaseObject, [uint32]0, [uint16]0, [uint16]0)
    if (!$exitP1.Invoke($null, $a) -or !(Free-On $a[1] $a[2] $a[3])) { return 'invalid' }
    "$($a[1]) $($a[2]) $($a[3])"
}
$phoenixP1 = (Find-FX12 1011) -split ' '
foreach ($previousP1 in 1011,1616) {
    $landingP1 = (Test-LoginPlaceP1 1616 62 100 $previousP1) -split ' '
    Check "P1 fresh login after recovery from 1616 via $previousP1 needs no second notice" (
        $landingP1.Count -eq 4 -and $landingP1[0] -eq 'moved' -and
        (Test-LoginPlaceP1 $landingP1[1] $landingP1[2] $landingP1[3] $previousP1) -eq ($landingP1[1..3] -join ' '))
}
Check 'P1 all three login stages validate the saved place' ([regex]::Matches($loginFX1,'!ValidateWorldSpawn\(user\)').Count -eq 3)
Check 'EX1 Market entrants return to Phoenix Castle or safely to Twin City' (
    (Test-WaitingExitP1 1036 249 205 1011) -eq (Find-FX12 1011) -and
    (Test-WaitingExitP1 1036 249 205 1036) -eq '1002 300 278' -and
    (Test-WaitingExitP1 1036 249 205 0) -eq '1002 300 278')
Check 'EX1 event exit cancels death actions and revives before travel' (
    $playerFX1 -match '(?s)void LeaveEvent\(\).*?RemoveAction\(DelayedActionType.AutoRevive\).*?RemoveAction\(DelayedActionType.ToGhost\).*?KilledAt = DateTime.MinValue;.*?ReviveNOCHECKS.*?Health = MaxHealth;.*?WaitingRoomExit.*?ChangeMapToRecordedPlace')
Check 'P1 portal returns to the recorded event origin' ((Test-WaitingExitP1 1011 $phoenixP1[1] $phoenixP1[2]) -eq "1011 $($phoenixP1[1]) $($phoenixP1[2])")
Check 'P1 portal rejects missing, recursive and blocked origins' ((Test-WaitingExitP1 0 0 0) -eq '1002 300 278' -and
    (Test-WaitingExitP1 1616 62 100) -eq '1002 300 278' -and (Test-WaitingExitP1 1015 192 212) -eq '1002 300 278')
foreach ($row in $mapsFX12.Values) {
    Check "P1 map $($row.MapID) has a stable walkable login" ((Test-LoginPlaceP1 $row.MapID $row.StartX $row.StartY 0) -notin 'invalid','unstable')
    $a = [object[]]@($row.MapID, [uint32]0, [uint16]0, [uint16]0)
    Check "FX14 map $($row.MapID) resolves to free ground without sending anyone to jail" ($resolveFX14.Invoke($null, $a) -and
        (Free-On $a[1] $a[2] $a[3]) -and ($a[1] -eq $row.MapID -or $a[1] -notin 6000,6001) -and
        ($a[1] -eq 1002 -or $a[1] -eq $row.RebornMap))
}
Check 'EX1 qualified waiting room portal shares event recovery' (
    $loginFX1 -match 'if \(user.MapID == 1616\)\s+accepted = user.TryLeaveEvent\(\);')
$snapshotEX1 = $dbType.GetMethod('SnapshotLanding',$all)
function Test-ReconnectEX1([uint32]$room, [uint32]$from, [uint32]$beforeMarket, [string]$expected) {
    $p = New-Raw $playerType
    $cipherFX14.SetValue($p, (New-Raw $cipherFX14.FieldType))
    (Find-Field $playerType '_maxLife').SetValue($p, [int]1234)
    (Find-Field $playerType 'BeforeEventMarket').SetValue($p, $beforeMarket)
    $p.MapID = $room; $p.PreviousMap = 1616
    $p.PreviousMapUSEINTOURNIES = $from; $p.PreviousX = 300; $p.PreviousY = 281
    $a = [object[]]@($p.PSObject.BaseObject,[uint32]0,[uint16]0,[uint16]0,[uint32]0)
    $snapshotEX1.Invoke($null,$a)
    Check "EX1 $room from $from via $beforeMarket saves full life and stable login without moving the dead player" (
        $a[4] -eq 1234 -and ($a[1..3] -join ' ') -eq $expected -and
        (Test-LoginPlaceP1 $a[1] $a[2] $a[3] $p.PreviousMap) -eq $expected -and
        $p.MapID -eq $room -and !$p.Alive)
}
# Include the five team arenas from Import-Albetros.sql eventspawns.
$roomsEX1 = $kernel.GetField('EventMaps',$all).GetValue($null)
$slotEX1 = $roomsEX1.Count
try {
    foreach ($idEX1 in 1505..1509) {
        $roomRowEX1 = [Activator]::CreateInstance($game.GetType('Albetros.Game.EventLocation',$true))
        $roomRowEX1.MapID = [uint32]$idEX1
        $roomsEX1.Add($roomRowEX1)
    }
    foreach ($roomEX1 in (@(1616,2060) + (1505..1509))) {
        Test-ReconnectEX1 $roomEX1 1002 0 '1002 300 281'
        Test-ReconnectEX1 $roomEX1 1036 1011 (Find-FX12 1011)
        Test-ReconnectEX1 $roomEX1 1036 0 '1002 300 278'
    }
} finally { $roomsEX1.RemoveRange($slotEX1, ($roomsEX1.Count - $slotEX1)) }
$entrantD2 = New-Raw $playerType
$entrantD2.MapID = 2078
(Find-Field $playerType 'EliteWaitingRoom').SetValue($entrantD2,[uint32]2078)
(Find-Field $playerType 'EliteReturnX').SetValue($entrantD2,[uint16]300)
(Find-Field $playerType 'EliteReturnY').SetValue($entrantD2,[uint16]281)
$landingD2 = [object[]]@($entrantD2.PSObject.BaseObject,[uint32]0,[uint16]0,[uint16]0,[uint32]0)
$snapshotEX1.Invoke($null,$landingD2)
Check 'D2 Elite autosave preserves signup tile without moving the entrant' (
    $entrantD2.MapID -eq 2078 -and ($landingD2[1..3] -join ' ') -eq '1002 300 281' -and
    (Test-LoginPlaceP1 $landingD2[1] $landingD2[2] $landingD2[3] 2078) -eq '1002 300 281')
Check 'D2 stale Elite room saves return to Twin City despite unrelated previous map' (
    @((2075..2078) | Where-Object { (Test-LoginPlaceP1 $_ 1 1 1011) -notlike 'moved 1002 *' }).Count -eq 0)
$guestJL5 = New-Raw $playerType
$cipherFX14.SetValue($guestJL5,(New-Raw $cipherFX14.FieldType))
$guestJL5.PreviousMapUSEINTOURNIES = 6001
$guestJL5.PreviousX = 30; $guestJL5.PreviousY = 76
$travelJL5 = $playerType.GetMethod('MayTravel',$all)
foreach ($roomJL5 in 1616,2060) {
    $guestJL5.MapID = $roomJL5
    $argsJL5 = [object[]]@($guestJL5.PSObject.BaseObject,[uint32]0,[uint16]0,[uint16]0,[uint32]0)
    $snapshotEX1.Invoke($null,$argsJL5)
    Check "JL5 white prisoner in $roomJL5 can return only to war jail even on disconnect" (
        $travelJL5.Invoke($guestJL5.PSObject.BaseObject,[object[]]@([uint32]6001)) -and
        !$travelJL5.Invoke($guestJL5.PSObject.BaseObject,[object[]]@([uint32]1002)) -and
        !$travelJL5.Invoke($guestJL5.PSObject.BaseObject,[object[]]@([uint32]6000)) -and
        ($argsJL5[1..3] -join ' ') -eq '6001 30 76')
}
Check 'JL5 invalid event return stays in Guild War jail' ((Test-WaitingExitP1 6001 65535 65535 1038) -eq '6001 30 76')
$jailRowJL4 = $mapsFX12[[uint32]6000]
$mapsFX12.Clear(); foreach ($s in $keptFX12) { $mapsFX12.Add($s.MapID, $s) }; $activeFX12.SetValue($null, $wasFX12)
$deathFX14 = [datetime]::Now
foreach ($pair in @(0,20), @(19001,1), @(20000,0)) {
    $a = [object[]]@($deathFX14, $deathFX14.AddMilliseconds($pair[0]))
    Check "FX14 countdown after $($pair[0]) ms" ($playerType.GetMethod('ReviveSecondsLeft', $all).Invoke($null, $a) -eq $pair[1])
}
Check 'FX14 revive keeps the private room and restores both fighters' ($playerFX1 -match 'room.DynamicID != UID' -and
    $playerFX1 -match 'GotoDynamicMap\(50, 51, 700, room\)\) return false;\s+Duelist.StandUp\(\)' -and
    $playerFX1 -match 'MoveForRevive\(\)[\s\S]{0,450}Stamina = MaxStamina;\s+Health = NativeCityReviveHealth\(MaxHealth\)')
$structureFX8 = $attackV1.GetMethod('StructureExp', $all)
$trainingFX8 = $attackV1.GetMethod('TrainingExp', $all)
function Measure-FX8([uint32]$mapId, [uint32]$targetId, [uint32]$life, [uint32]$damage) {
    $values = [object[]]@($mapId, $targetId, $life, $damage, [uint32]0)
    $award = $structureFX8.Invoke($null, $values)
    "$award $($values[4])"
}
$runningJL3.SetValue($null,$true) # FX8 measures an active war
foreach ($uidFX8 in 6700..6702) {
    Check "FX8 Guild War $uidFX8 trains weapons and skills only" ((Measure-FX8 1038 $uidFX8 900 321) -eq '321 0' -and
        (Measure-FX8 1038 $uidFX8 15 321) -eq '15 0' -and (Measure-FX8 1038 $uidFX8 900 0) -eq '0 0' -and
        (Measure-FX8 1002 $uidFX8 900 321) -eq '0 0')
}
foreach ($uidFX8 in 10001,10002,10003,10004,10011,10012,10013,10014) {
    Check "FX8 flag $uidFX8 gives no experience" ((Measure-FX8 2060 $uidFX8 500 321) -eq '0 0')
}
Check 'FX8 stakes reduce level XP once and keep full input for skill and proficiency rates' (
    (Measure-FX8 1039 100001 900 321) -eq '321 32' -and (Measure-FX8 1039 100001 1 321) -eq '1 1' -and
    (Measure-FX8 1039 100001 900 0) -eq '0 0' -and (Measure-FX8 1002 100001 900 321) -eq '321 321')
Check 'FX8 training Phoenix yields 22 from 225 and preserves small positive awards' (
    $trainingFX8.Invoke($null, @([uint32]225)) -eq 22 -and $trainingFX8.Invoke($null, @([uint32]1)) -eq 1 -and
    $trainingFX8.Invoke($null, @([uint32]0)) -eq 0)
foreach ($yP1 in 278..281) {
    $nearP1 = [object[]]@([uint32]1002, [uint16]300, [uint16]$yP1, [uint16]0, [uint16]0)
    Check "P1 bot retreat path 300,$yP1 is free and outside known portals" ((Free-On 1002 300 $yP1) -and
        -not $portal.GetMethod('FindNearby', $all).Invoke($null, $nearP1))
}
# PT1: map, place of the server, place the client names; the portal that is taken or 'refused'.
function Ask-PT1([uint32]$map, [int]$x, [int]$y, [int]$namedX, [int]$namedY) {
    $a = [object[]]@($map, [uint16]$x, [uint16]$y, [uint16]$namedX, [uint16]$namedY, [uint16]0, [uint16]0)
    if ($portal.GetMethod('FindRequested', $all).Invoke($null, $a)) { "$($a[5]),$($a[6])" } else { 'refused' }
}
# The new Twin City is loaded, as on the running server; without it the old arrival 232,190 and the old portals count.
$activePT1 = $city.GetField('Active', $all); $wasPT1 = $activePT1.GetValue($null); $activePT1.SetValue($null, $true)
$returnBS1 = [object[]]@([uint32]2054,[uint16]240,[uint16]75,[uint32]0,[uint16]0,[uint16]0)
Check 'BS1 Frozen Grotto IV gate returns to free ground on III' (
    (Ask-PT1 2054 240 75 240 75) -eq '240,75' -and
    $portal.GetMethod('FindPortal',$all).Invoke($null,$returnBS1) -and $returnBS1[3] -eq 1999 -and
    (Free-On 1999 $returnBS1[4] $returnBS1[5]) -and
    [Math]::Max([Math]::Abs([int]$returnBS1[4]-410),[Math]::Abs([int]$returnBS1[5]-484)) -le 2)
$wayPT1 = [object[]]@([uint32]1015, [uint16]1014, [uint16]706, [uint32]0, [uint16]0, [uint16]0)
Check 'PT1 the portal of Bird Island leads to Twin City 523,330' ($portal.GetMethod('FindPortal', $all).Invoke($null, $wayPT1) -and
    $wayPT1[3] -eq 1002 -and $wayPT1[4] -eq 523 -and $wayPT1[5] -eq 330 -and (Free-On 1002 523 330) -and (Free-On 1015 1014 707))
Check 'PT2 named and unnamed from the logged position and on the portal' ((Ask-PT1 1015 1014 707 1014 706) -eq '1014,706' -and
    (Ask-PT1 1015 1014 707 0 0) -eq '1014,706' -and (Ask-PT1 1015 1014 706 0 0) -eq '1014,706' -and
    (Ask-PT1 1015 1014 707 1017 709) -eq 'refused')
Check 'PT2 named and unnamed portals both require five tiles' ((Ask-PT1 1015 1001 710 1014 706) -eq 'refused' -and
    (Ask-PT1 1015 1008 710 1014 706) -eq 'refused' -and (Ask-PT1 1015 1009 710 1014 706) -eq '1014,706' -and
    (Ask-PT1 1015 1000 710 1014 706) -eq 'refused' -and (Ask-PT1 1015 1009 710 0 0) -eq '1014,706' -and (Ask-PT1 1015 1008 710 0 0) -eq 'refused')
$oldPT2 = [object[]]@([uint32]1015, [uint16]1018, [uint16]710, [uint32]0, [uint16]0, [uint16]0)
Check 'PT2 old island tile never selects a legacy exit' ((Ask-PT1 1015 1018 710 1018 710) -eq 'refused' -and
    (Ask-PT1 1015 1018 710 0 0) -eq '1014,706' -and (Ask-PT1 1015 1020 710 0 0) -eq 'refused' -and
    -not $portal.GetMethod('FindPortal', $all).Invoke($null, $oldPT2))
$backPT2 = [object[]]@([uint32]1002, [uint16]528, [uint16]328, [uint32]0, [uint16]0, [uint16]0)
Check 'PT2 return from Twin City lands on free ground four tiles away' ((Ask-PT1 1002 523 330 528 328) -eq '528,328' -and
    $portal.GetMethod('FindPortal', $all).Invoke($null, $backPT2) -and $backPT2[3] -eq 1015 -and
    $backPT2[4] -eq 1010 -and $backPT2[5] -eq 710 -and (Free-On 1015 1010 710))
Check 'PT1 nobody chooses a portal far away or one that is not listed' ((Ask-PT1 1002 300 278 528 328) -eq 'refused' -and
    (Ask-PT1 1002 300 278 301 279) -eq 'refused' -and (Ask-PT1 1002 520 328 528 328) -eq 'refused' -and (Ask-PT1 1002 523 328 528 328) -eq '528,328')
$sourcePT1 = Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game'
$handlerPT1 = Get-Content -Raw -LiteralPath "$sourcePT1/Packet/PacketHandler.cs"
$arrivalPT1 = [object[]]@([uint32]1002, [uint16]400, [uint16]400)
$city.GetMethod('Arrive', $all).Invoke($null, $arrivalPT1)
Check 'PT1 unknown portals use the Albetros return point mapped to the native square' (
    $handlerPT1 -match 'PORTAL_UNKNOWN[^\r\n]+\s+accepted = nativePortal && user\.Jailed\s+\? RetreatFromPortal\(\)\s+: user\.ChangeMap\(400, 400, 1002\);' -and
    $arrivalPT1[1] -eq 300 -and $arrivalPT1[2] -eq 278 -and (Free 300 278))
$activePT1.SetValue($null, $wasPT1)
Check 'PT1 malformed or restricted requests still end the loading screen' ($handlerPT1 -match 'if \(nativePortal\) user\.ReloadNativePlace\(\);' -and
    $handlerPT1 -match 'portalTrail\.Clear\(\);\s+return user\.ReloadNativePlace\(\);' -and $handlerPT1 -notmatch 'portal_no_trail' -and
    $handlerPT1 -match 'PORTAL_REQUEST_REJECTED shape[^\r\n]+\s+user\.ReloadNativePlace\(\);')
Check 'PT1 the reload answer is the pair 86 and 85 with his own map and place' ((Get-Content -Raw -LiteralPath "$sourcePT1/Objects/Player.cs") -match
    '(?s)bool ReloadNativePlace\(\).{0,700}DataAction\.Teleport, DataAction\.ChangeMap \}.{0,200}Data1 = MapID,.{0,200}Data3Low = X,\s+Data3High = Y')
foreach ($caseSetPT1 in @(108, 0), @(86, 0), @(85, 1)) {
    $worldPT1 = [Activator]::CreateInstance($worldSK11, $true); $worldSK11.GetField('Uid', $all).SetValue($worldPT1, [uint32]1000001)
    [byte[]]$framePT1 = New-Object byte[] 50; $framePT1[0] = 42; [BitConverter]::GetBytes([uint16]10010).CopyTo($framePT1, 2)
    [BitConverter]::GetBytes([uint32]1000001).CopyTo($framePT1, 8); [BitConverter]::GetBytes([uint32]1015).CopyTo($framePT1, 12); [BitConverter]::GetBytes([uint16]$caseSetPT1[0]).CopyTo($framePT1, 24)
    [void]$worldSK11.GetMethod('Apply', $all).Invoke($worldPT1, [object[]](, $framePT1))
    Check "PT1 the bot counts message $($caseSetPT1[0]) as $($caseSetPT1[1]) ended loading screens" ($worldSK11.GetField('Loads', $all).GetValue($worldPT1) -eq $caseSetPT1[1])
}
$replyP1 = $botSK11.GetType('BotPlayer',$true).GetMethod('AcceptInvitation',$all).Invoke($null,$null)
$argsP1 = [object[]]@($replyP1,[byte]0)
Check 'P1 event bot sends native popup OK to NPC 8589' ($invited.Invoke($null,$argsP1) -and $argsP1[1] -eq 1)
Check 'EX1 only a GM can stop an event through chat' ((Ask-Gm '/event stop') -eq 'Allowed' -and
    (Ask-Gm '/event stop' 'Player') -eq 'Denied' -and (Ask-Gm '/event stop' 'PM') -eq 'Denied' -and
    (Ask-Gm '/event') -eq 'Allowed' -and (Ask-Gm '/event stop now') -eq 'Usage' -and (Ask-Gm '/event start') -eq 'Usage')
$timerEX1 = $rules.GetMethod('MatchTimer',$all)
$stopEX1 = $rules.GetMethod('StopNativeEvent',$all)
$signupEX1 = $kernel.GetField('EventInProgress',$all)
$traceEX1 = New-Object 'System.Collections.Generic.List[string]'
$signupEX1.SetValue($null,$true)
$oldEX1 = $timerEX1.Invoke($null,[object[]]@([Action]{$traceEX1.Add('old')},[Action]{$traceEX1.Add('cancel')}))
$rules.GetField('signupName',$all).SetValue($null,'freeze')
Check 'EV1 wrong name leaves signup intact' ($rules.GetMethod('StopNamedMatch',$all).Invoke($null,@('tdm')) -eq 'tdm is not running.' -and
    $rules.GetMethod('MatchState',$all).Invoke($null,@('freeze')) -eq 'signup' -and $traceEX1.Count -eq 0)
$reasonEX1 = $stopEX1.Invoke($null,$null)
Check 'EX1 stop closes the waiting room once' ($null -eq $reasonEX1 -and !$signupEX1.GetValue($null) -and ($traceEX1 -join ',') -eq 'cancel')
$newEX1 = $timerEX1.Invoke($null,[object[]]@([Action]{$traceEX1.Add('start')},[Action]{$traceEX1.Add('close')}))
$oldEX1.Invoke()
$newEX1.Invoke()
$newEX1.Invoke()
Check 'EX1 stale and repeated timers cannot take the next entrants' (($traceEX1 -join ',') -eq 'cancel,close,start')
foreach ($kindEX1 in 'Capture The Flag','TDM','Freeze War','Infection') {
    $sourceEX1 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot "../src/ClassicEvolution.NativeBaseline/Game/Handlers/Events/$kindEX1/Handler.cs")
    Check "EX1 $kindEX1 returns underfilled signup before announcing cancellation" (
        $sourceEX1 -match 'Handler\.MatchTimer\(' -and $sourceEX1 -match 'query\.Count\(\) < [24]\)\s*\{\s*Albetros.Game.Handler.ReturnWaitingPlayers\(\);')
}
Check 'EX1 original revive clears ghost and dead and sends 1050 to self and observers' (
    $playerFX1 -match '(?s)void ReviveNOCHECKS\(\)[^#]*?RemoveFlag1\(Effect1.Ghost\);\s+RemoveFlag1\(Effect1.Dead\);[^#]*?Transformation = 0;\s+RefreshRevivedAppearance\(\);[^#]*?SpellID = 1050,[^#]*?tosend.AddTarget\(UID, 0, true\);\s+SendToScreen\(tosend, true\);')
# Exercise the active round branch with real handlers and isolated registry entries.
$clientsEX1 = $kernel.GetField('Clients',$all).GetValue($null)
$freezeEX1 = $game.GetType('Albetros.Game.Handlers.Events.Freeze_War.Handler',$true)
$firstEX1 = [Activator]::CreateInstance($freezeEX1)
$secondEX1 = [Activator]::CreateInstance($freezeEX1)
$aEX1 = New-Raw $playerType
$bEX1 = New-Raw $playerType
$aEX1.Event = $firstEX1
$bEX1.Event = $secondEX1
if (!$clientsEX1.IsEmpty) { throw 'EX1 needs an empty fixture registry' }
try {
    if (!$clientsEX1.TryAdd([uint32]1,$aEX1) -or !$clientsEX1.TryAdd([uint32]2,$bEX1)) { throw 'EX1 fixture registration failed' }
    Check 'EX1 GM stop refuses concurrent rounds without closing either' (
        $stopEX1.Invoke($null,$null) -like 'Several events*' -and $null -ne $firstEX1.DelayedActions -and $null -ne $secondEX1.DelayedActions)
    $bEX1.Event = $firstEX1
    Check 'EX1 GM stop counts teammates as one round and destroys its timer' (
        $null -eq $stopEX1.Invoke($null,$null) -and $null -eq $firstEX1.DelayedActions -and $null -ne $secondEX1.DelayedActions)
} finally { $clientsEX1.Clear() }
Check 'EX1 idle stop is refused' ($stopEX1.Invoke($null,$null) -eq 'No event is running.')
$allowedEX1 = $playerType.GetMethod('NativeCityReviveAllowed',$all)
$afterEX1 = $deathFX14.AddSeconds(21)
# D31-DEATH. Isolate the real refill at the end of level-up from the DB writes.
& {
    $p = New-Raw $playerType
    $refill = $playerType.GetMethod('RefillAfterLevelUp',$all)
    (Find-Field $playerType '_maxLife').SetValue($p,[int]549)
    (Find-Field $playerType '_maxMana').SetValue($p,[int]210)
    $ghost = Find-Field $playerType '_transformation'
    $flags = $playerType.GetMethod('NativeDeathFlags',$all).Invoke($null,[object[]]@([uint64]0))
    $p.Health = [uint32]540
    $p.Health = [uint32]0
    [void]$refill.Invoke($p,$null)
    Check 'D31 zero HP before death flags cannot be refilled' (!$p.Alive -and $p.Health -eq 0)
    $p._stateff1 = $flags
    foreach ($mesh in 0,98,99) {
        $ghost.SetValue($p,[uint16]$mesh)
        1..3 | ForEach-Object { [void]$refill.Invoke($p,$null) }
        Check "D31 pending or ghost $mesh cannot take a second lethal hit" (!$p.Alive -and $p._stateff1 -eq $flags -and $p.Mana -eq 0 -and $p.Transformation -eq $mesh)
        if ($mesh) {
            Check "D31 ghost $mesh city revive remains eligible after cooldown" ($allowedEX1.Invoke($null,[object[]]@([uint32]$p.Health,$true,$true,[uint16]$mesh,$deathFX14,$afterEX1)))
        }
    }
    $p.Health = [uint32]1
    [void]$refill.Invoke($p,$null)
    Check 'D31 flagged HP is never topped up during revive' ($p.Health -eq 1)
    $p._stateff1 = [uint64]0
    $ghost.SetValue($p,[uint16]0)
    [void]$refill.Invoke($p,$null)
    Check 'D31 living level-up still fills both resources' ($p.Alive -and $p.Health -eq 549 -and $p.Mana -eq 210)
    foreach ($signature in 'void PublishItemExperience(', 'void LevelUp()', 'void LevelUp(byte level)') {
        $start = $playerFX1.IndexOf($signature)
        $end = $playerFX1.IndexOf('update.AddUpdate(UpdateType.HP, Health);',$start)
        $body = $playerFX1.Substring($start,$end-$start)
        Check "D31 guarded refill in $signature" ($body.Contains('RefillAfterLevelUp();') -and $body -notmatch 'Health\s*=\s*MaxHealth')
    }
}

foreach ($meshEX1 in 98,99) {
    Check "EX1 eligible ghost $meshEX1 cannot use a delayed Revive after event return" (
        $allowedEX1.Invoke($null,[object[]]@([uint32]0,$true,$true,[uint16]$meshEX1,$deathFX14,$afterEX1)) -and
        !$allowedEX1.Invoke($null,[object[]]@([uint32]0,$true,$true,[uint16]$meshEX1,[datetime]::MinValue,$afterEX1)) -and
        !$allowedEX1.Invoke($null,[object[]]@([uint32]1234,$false,$false,[uint16]0,[datetime]::MinValue,$afterEX1)))
}
& {
    $type = $game.GetType('Albetros.Game.SessionLifecycleFence`1',$true).MakeGenericType([object])
    # Reflection needs the CLR dictionary without New-Object's PSObject wrapper.
    $online = [System.Collections.Concurrent.ConcurrentDictionary[uint32,object]]::new()
    $gate = $type.GetConstructors($all)[0].Invoke([object[]]@($online,8))
    $uid = [uint32]10000042
    $old = [object]::new()
    $next = [object]::new()
    function Invoke-LG1($method,$owner,$extra) {
        $values = [object[]]@($uid,$owner)
        if ($null -ne $extra) { $values += $extra.PSObject.BaseObject }
        $type.GetMethod($method,$all).Invoke($gate,$values)
    }
    $limit = 5L * [Diagnostics.Stopwatch]::Frequency
    Check 'LG1 creation reserved' ((Invoke-LG1 TryBeginAdmission $old) -and (Invoke-LG1 BeginCreation $old))
    Invoke-LG1 EndAdmission $old
    Check 'LG1 creation owner only' (!(Invoke-LG1 TryBeginAdmission $next) -and
        !(Invoke-LG1 ClaimSecondLogin $old 0L) -and (Invoke-LG1 ClaimSecondLogin $next 0L) -eq $old)
    Invoke-LG1 EndCreation $old
    Check 'LG1 immediate retry can publish' ((Invoke-LG1 TryBeginAdmission $next) -and (Invoke-LG1 TryPublish $next))
    Invoke-LG1 EndAdmission $next
    Check 'LG1 cooldown follows account' (!(Invoke-LG1 ClaimSecondLogin $old ($limit-1)) -and
        (Invoke-LG1 ClaimSecondLogin $old $limit) -eq $next)
    Check 'LG1 cleanup starts' (Invoke-LG1 TryBeginCleanup $next)
    $online.Clear()
    Check 'LG1 retry waits for save' (!(Invoke-LG1 TryBeginAdmission $old) -and
        (Invoke-LG1 FinishCleanup $next $true) -and (Invoke-LG1 TryBeginAdmission $old))
    $reply = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('SecondLoginReply',$all)
    $encode = $game.GetType('Albetros.Game.Packet.TalkPacket',$true).GetMethod('EncodeNativeText',$all)
    foreach ($kick in $false,$true) {
        $expected = if ($kick) { 'Someone is already logged in with this account. If you think it is not you, please change the password. Log in again now.' } else { 'Please wait a few seconds and log in again.' }
        $argsLG = New-Object object[] 3
        $argsLG[0] = $reply.Invoke($null,[object[]]@($kick))
        $argsLG[1] = [uint32]99
        $argsLG[2] = [uint32]1805
        $frame = $encode.Invoke($null,$argsLG)
        Check "LG1 entrance text kick=$kick" ((U16 $frame 12) -eq 2101 -and [Text.Encoding]::ASCII.GetString($frame,47,$frame[46]) -ceq $expected)
    }
}
& {
    $trade = $game.GetType('Albetros.Game.Packet.TradePacket',$true)
    $read = $trade.GetMethod('NativeAction',$all)
    $write = $trade.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' -and $_.ReturnType -eq [byte[]] }
    $kind = $trade.GetField('Subtype').FieldType
    foreach ($name in 'Request','ShowTable','HideTable') {
        $packet = [Activator]::CreateInstance($trade)
        $trade.GetField('Target').SetValue($packet,[uint32]10000042)
        $trade.GetField('Subtype').SetValue($packet,[Enum]::Parse($kind,$name))
        $bytes = $write.Invoke($null,(,$packet))
        $expected = @{Request=1; ShowTable=3; HideTable=5}
        Check "LG1 trade $name" ((U32 $bytes 4) -eq 10000042 -and $read.Invoke($null,(,$bytes)) -eq $expected[$name])
    }
    $bad = Login-Frame 11 1056
    Check 'LG1 trade rejects short body' ($read.Invoke($null,(,$bad)) -eq -1)
    $bytes[9] = 1
    Check 'LG1 trade action keeps high byte' ($read.Invoke($null,(,$bytes)) -eq 261)
    Check 'LG1 death closes trade before rolling native loot' ($playerFX1 -match '(?s)void Kill\(Entity killer\).*?StatusEffect1 = NativeDeathFlags\(StatusEffect1\);\s*(?://[^\r\n]*\s*)?NativeTradeWindow\(0, \(int\)TradeType.Close\);.*?if \(!InEventFight\) DropItems\(killer\);' -and
        $playerFX1 -match 'PercentSuccess\(15\)\) TryNativeGroundDrop\(item, lootOwner, true\)')
    $victim = New-Raw $playerType
    $partner = New-Raw $playerType
    $table = New-Raw (Find-Field $playerType 'Trade').FieldType
    $table.Owner = $partner
    $table.Target = $victim
    $table.WindowOpen = $true
    $socket = [Net.Sockets.Socket]::new('InterNetwork','Stream','Tcp')
    try {
        foreach ($side in $victim,$partner) {
            Set-Field $side 'persistenceGate' (New-Object object)
            Set-Field $side '<Client>k__BackingField' $socket
            Set-Field $side 'Trade' $table
        }
        $playerType.GetMethod('NativeTradeWindow',$all).Invoke($victim,@([uint32]0,[int][Enum]::Parse($kind,'Close')))
        Check 'LG1 death clears the trade guard on both inventories' ($null -eq $victim.Trade -and $null -eq $partner.Trade)
    } finally { $socket.Dispose() }
}
Check 'UP1 DragonBall scroll for quality' ((Refuse-P2 $swordP2 (New-P2 7004 720028) $true) -eq 'next 601076')
$costUP1 = $playerType.GetMethod('NativeUpgradeCost', $all)
foreach ($rowUP1 in @(123033,30,0,2), @(123093,90,0,7), @(410229,110,0,31), @(601076,70,1,1), @(601077,70,1,2), @(601078,70,1,4), @(601079,70,1,5), @(601079,120,1,10)) {
    Check "UP1 Canyon cost $rowUP1" ($costUP1.Invoke($null,[object[]]@([uint32]$rowUP1[0],[int]$rowUP1[1],[bool]$rowUP1[2])) -eq $rowUP1[3])
}
foreach ($actionUP1 in 19,20) {
    [byte[]]$failureUP1 = New-Object byte[] 92
    $failureUP1[0]=84; $failureUP1[2]=241; $failureUP1[3]=3; $failureUP1[4]=77; $failureUP1[12]=$actionUP1
    [byte[]]$sentUP1 = $boothReply.Invoke($null,[object[]]@($failureUP1,[uint32]5))
    Check "UP1 refusal $actionUP1" ($sentUP1.Length -eq 100 -and [BitConverter]::ToUInt32($sentUP1,8) -eq 77 -and [BitConverter]::ToUInt32($sentUP1,12) -eq 0 -and [BitConverter]::ToUInt16($sentUP1,16) -eq $actionUP1)
    $failureUP1[8]=1
    $sentUP1 = $boothReply.Invoke($null,[object[]]@($failureUP1,[uint32]5))
    Check "UP1 success $actionUP1 to UI 0xE92" ([BitConverter]::ToUInt32($sentUP1,12) -eq 1 -and [BitConverter]::ToUInt16($sentUP1,16) -eq $actionUP1)
}
# UP1 isolated bot route, Import-Albetros itemtype and Canyon costs.
$bladeUP1 = 410005
foreach ($stepUP1 in @(410015,10,2), @(410025,15,2), @(410035,20,2), @(410036,20,1), @(410037,20,2), @(410038,20,4), @(410039,20,5), @(410049,25,3)) {
    $nextUP1 = [uint32]$stepUP1[0]
    $qualityUP1 = ($nextUP1 -eq ($bladeUP1 + 1))
    $stoneUP1 = if ($qualityUP1) { $ballP2 } else { $meteorP2 }
    if (-not $types11.ContainsKey([uint32]$bladeUP1)) { Add-Type11 ([uint32]$bladeUP1) 5 }
    if (-not $types11.ContainsKey($nextUP1)) { Add-Type11 $nextUP1 ([byte]$stepUP1[1]) }
    Check "UP1 bot blade $bladeUP1 to $nextUP1" ((Refuse-P2 (New-P2 7001 $bladeUP1) $stoneUP1 $qualityUP1) -eq "next $nextUP1" -and
        $costUP1.Invoke($null,[object[]]@($nextUP1,[int]$stepUP1[1],$qualityUP1)) -eq $stepUP1[2])
    $bladeUP1 = $nextUP1
}
# UP1: the chances that the window of the client shows (item_value_type.dat), DragonBalls for high levels, quick compose.
$rateUP1 = $rules.GetMethod('NativeUpgradeRate', $all); $loadUP1 = $rules.GetMethod('LoadUpgradeRates', $all); $ballsUP1 = $rules.GetMethod('LevelNeedsDragonBall', $all)
function Rate-UP1([uint32]$type, [int]$level, [uint32]$next, [int]$nextLevel, [bool]$quality) { [int]$rateUP1.Invoke($null, [object[]]@($type, $level, $next, $nextLevel, $quality)) }
[void]$loadUP1.Invoke($null, [object[]]@(, [string[]]@()))
Check 'UP1 without a client row the number of Canyon counts' ((Rate-UP1 601077 70 601078 70 $true) -eq 2500 -and (Rate-UP1 410219 110 410229 110 $false) -eq 323)
$unreadUP1 = $loadUP1.Invoke($null, [object[]]@(, [string[]]@('7 0 5 3000', '8 0 5 4000', '9 70 5 6000', 'x 1 2 3', '6 0 5 1')))
Check 'UP1 the row of the item as it is now counts' ($unreadUP1 -eq 2 -and (Rate-UP1 410005 5 410015 10 $false) -eq 3000 -and (Rate-UP1 123003 5 123013 10 $false) -eq 4000 -and (Rate-UP1 601075 70 601076 70 $true) -eq 6000)
[string[]]$linesUP1 = [IO.File]::ReadAllLines("$(Join-Path (Split-Path $game.Location) 'Misc')\Client5987UpgradeRates.txt")
Check 'UP1 every chance of the client is read' ($linesUP1.Count -gt 100 -and $loadUP1.Invoke($null, [object[]]@(, $linesUP1)) -eq 0)
# The bot upgrades this blade with these numbers; they have to be 100 percent in the window.
foreach ($stepUP1 in @(410005,5,410015,10,2), @(410015,10,410025,15,2), @(410025,15,410035,20,2), @(410035,20,410036,20,1), @(410036,20,410037,20,2), @(410037,20,410038,20,4), @(410038,20,410039,20,5)) {
    $gotUP1 = Rate-UP1 $stepUP1[0] $stepUP1[1] $stepUP1[2] $stepUP1[3] ($stepUP1[2] -eq $stepUP1[0] + 1)
    Check "UP1 window chance $($stepUP1[0]) to $($stepUP1[2]) is $gotUP1, bot sends $($stepUP1[4])" ($gotUP1 * $stepUP1[4] -ge 10000)
}
Check 'UP1 armor from 9 and other gear from 22 takes DragonBalls' (((130089, 130099, 410219, 410229, 900099, 160219 | ForEach-Object { [string]$ballsUP1.Invoke($null, [object[]]@([uint32]$_)) }) -join ',') -eq 'False,True,False,True,True,False' -and (Rate-UP1 410229 110 410239 115 $false) -eq 10000)
foreach ($rowUP1 in @(410229, 115), @(410239, 120)) { if (-not $types11.ContainsKey([uint32]$rowUP1[0])) { Add-Type11 ([uint32]$rowUP1[0]) ([byte]$rowUP1[1]) } }
Check 'UP1 the high level takes the DragonBall and no Meteor' ((Refuse-P2 (New-P2 7001 410229) $ballP2 $false) -eq 'next 410239' -and (Refuse-P2 (New-P2 7001 410229) $meteorP2 $false) -like 'wrong material*')
Check 'UP1 quick compose brings only the main item' ((Compose 4 @(7001)) -eq '4:7001' -and (Compose 5 @(7001)) -eq '5:7001' -and (Compose 4 @(7001, 7002)) -eq 'refused')
$quickUP1 = $rules.GetMethod('TryPlanNativeQuickCompose', $all)
function Quick-UP1([uint32]$points, [byte]$mode, [int]$roll, [uint32]$type = 601075) {
    $gearUP1 = New-P2 7001 $type;$gearUP1.Plus = [byte]2; $gearUP1.Composition = $points
    $argsUP1 = [object[]]@($gearUP1.PSObject.BaseObject, $mode, $roll, $null)
    if (-not $quickUP1.Invoke($null, $argsUP1)) { return 'refused' }
    [string](Find-Field $changeType 'Plus').GetValue($argsUP1[3]) + '/' + (Find-Field $changeType 'Progress').GetValue($argsUP1[3])
}
Check 'UP1 quick compose: 40 of 80 points are 50 percent and always used up' ((Quick-UP1 40 4 4999) -eq '3/0' -and (Quick-UP1 40 4 5000) -eq '2/0' -and (Quick-UP1 0 4 0) -eq 'refused' -and (Quick-UP1 40 5 0) -eq 'refused')
if (-not $types11.ContainsKey([uint32]300000)) { Add-Type11 300000 0 }
Check 'UP1 quick compose of a +2 mount counts against 90 points' ((Quick-UP1 45 5 4999 300000) -eq '3/0' -and (Quick-UP1 45 5 5000 300000) -eq '2/0' -and (Quick-UP1 45 4 0 300000) -eq 'refused')
# Import-Albetros itemtype, armor, blade and hood through the last level.
foreach ($baseUP1 in 130109,410239,123109) {
    $idUP1 = [uint32]$baseUP1
    if (-not $types11.ContainsKey($idUP1)) { Add-Type11 $idUP1 120 }
    foreach ($levelUP1 in 121..140) {
        $nextUP1 = [uint32]($idUP1 + 10)
        if (-not $types11.ContainsKey($nextUP1)) { Add-Type11 $nextUP1 $levelUP1 }
        $gearUP1 = New-P2 7001 $idUP1
        Check "UP1 $idUP1 to level $levelUP1 for one DragonBall" ((Refuse-P2 $gearUP1 $ballP2 $false) -eq "next $nextUP1" -and
            (Refuse-P2 $gearUP1 $meteorP2 $false) -like 'wrong material*' -and (Rate-UP1 $idUP1 ($levelUP1 - 1) $nextUP1 $levelUP1 $false) -eq 10000)
        $idUP1 = $nextUP1
    }
    Check "UP1 last row $idUP1 stops" ((Refuse-P2 (New-P2 7001 $idUP1) $ballP2 $false) -eq 'no higher level')
}
foreach ($midUP1 in 130155,131155,133155,134155) {
    Add-Type11 ($midUP1 - 10) 124
    Add-Type11 $midUP1 125
    Add-Type11 ($midUP1 + 10) 126
    Add-Type11 ($midUP1 + 1) 125
    Check "UP1 class armor $midUP1 retains its slot across level and quality changes" (
        (Refuse-P2 (New-P2 7001 ($midUP1 - 10)) $ballP2 $false) -eq "next $midUP1" -and
        (Refuse-P2 (New-P2 7001 $midUP1) $ballP2 $false) -eq "next $($midUP1 + 10)" -and
        (Refuse-P2 (New-P2 7001 $midUP1) $ballP2 $true) -eq "next $($midUP1 + 1)")
}
foreach ($rowUP1 in @(121249,126), @(121259,131), @(121269,136)) {
    if (-not $types11.ContainsKey([uint32]$rowUP1[0])) { Add-Type11 $rowUP1[0] $rowUP1[1] }
}
Check 'UP1 Sunshine to VioletBag to NiftyBag' ((Refuse-P2 (New-P2 7001 121249) $ballP2 $false) -eq 'next 121259' -and (Refuse-P2 (New-P2 7001 121259) $ballP2 $false) -eq 'next 121269')
$barberVP2 = $game.GetType('Albetros.Game.Database+ClassNpcChange',$true)
$styleVP2 = $barberVP2.GetMethod('BarberStyle',$all)
$menuVP2 = $barberVP2.GetMethod('BarberMenu',$all)
$repairVP2 = $barberVP2.GetMethod('NativeHair',$all)
$stylesVP2 = @(10..17) + @(21..25) + @(30..51)
$seenVP2 = foreach ($linkVP2 in 0..255) {
    $sVP2 = $styleVP2.Invoke($null,[object[]]@([uint32]$linkVP2))
    if ($sVP2) { $sVP2 }
    $pageVP2 = $menuVP2.Invoke($null,[object[]]@([uint32]$linkVP2,[byte]10))
    Check "VP2 page $linkVP2" ($pageVP2 -eq ($linkVP2 -in 0,3,4,10,16,22,28,34,40))
}
Check 'VP2 all 35 armet styles once' (($seenVP2 -join ',') -eq ($stylesVP2 -join ','))
foreach ($colourVP2 in 3..9) {
    foreach ($sVP2 in $stylesVP2) {
        $hairVP2 = [uint16]($colourVP2*100+$sVP2)
        Check "VP2 preserve $hairVP2" ($repairVP2.Invoke($null,@($hairVP2)) -eq $hairVP2)
    }
}
foreach ($pairVP2 in @(372,351),@(954,951),@(418,417),@(520,521),@(628,630)) {
    Check "VP2 repair $pairVP2" ($repairVP2.Invoke($null,[object[]]@([uint16]$pairVP2[0])) -eq $pairVP2[1])
}
$cutVP2 = $barberVP2.GetMethod('ForBarber',$all).Invoke($null,[object[]]@([uint32]26,[byte]10,[byte]30,[uint16]731))
Check 'VP2 link 26 preserves dye' ($barberVP2.GetField('NewHair',$all).GetValue($cutVP2) -eq 735)
$hairRawVP2 = $game.GetType('Albetros.Game.Player',$true).GetMethod('HairUpdate',$all).Invoke($null,[object[]]@([uint32]10000052,[uint16]735))
$framesVP2 = $game.GetType('Albetros.Game.Packet.UpdatePacket',$true).GetMethod('EncodeNativeUpdates',$all).Invoke($null,(,$hairRawVP2))
Check 'VP2 5987 hair update for self and observers' ($framesVP2.Length -eq 1 -and [BitConverter]::ToUInt16($framesVP2[0],2) -eq 10017 -and
    [BitConverter]::ToUInt32($framesVP2[0],8) -eq 10000052 -and [BitConverter]::ToUInt32($framesVP2[0],16) -eq 26 -and [BitConverter]::ToUInt64($framesVP2[0],20) -eq 735)
$cutMethodVP2 = $barberVP2.GetMethod('ForBarber',$all)
foreach ($linkVP2 in 46..51) {
    Check "VP2 reject unmapped salon link $linkVP2" ($null -eq $cutMethodVP2.Invoke($null,[object[]]@([uint32]$linkVP2,[byte]10,[byte]30,[uint16]731)))
}
foreach ($colourVP2 in 3..9) {
    foreach ($styleVP2 in 70..74) {
        $hairVP2 = [uint16]($colourVP2*100+$styleVP2)
        Check "VP2 repair unmapped $hairVP2 keeping dye" ($repairVP2.Invoke($null,@($hairVP2)) -eq ($colourVP2*100+51))
    }
}
$avatarVP2 = $game.GetType('Albetros.Game.Handler',$true).GetMethod('VipAvatar',$all)
foreach ($bodyVP2 in 1003,1004,2001,2002) {
    foreach ($jobVP2 in 10,60,70,80) {
        $expectedVP2 = if ($bodyVP2 -lt 2000) { 134..153 } else { 325..344 }
        if ($jobVP2 -eq 60) { $expectedVP2 = if ($bodyVP2 -lt 2000) { 129..133 } else { 320..324 } }
        if ($jobVP2 -eq 70) { $expectedVP2 += $(if ($bodyVP2 -lt 2000) { 159..163 } else { 350..354 }) }
        if ($jobVP2 -eq 80) { $expectedVP2 += $(if ($bodyVP2 -lt 2000) { 169..173 } else { 360..364 }) }
        foreach ($vipVP2 in 3,4,6) {
            $allowedVP2 = foreach ($idVP2 in 0..365) {
                if ($avatarVP2.Invoke($null,[object[]]@([uint32]$idVP2,[uint16]$bodyVP2,[byte]$jobVP2,[byte]$vipVP2))) { $idVP2 }
            }
            Check "VP2 avatars $bodyVP2 job $jobVP2 VIP $vipVP2" (($vipVP2 -lt 4 -and $null -eq $allowedVP2) -or
                ($vipVP2 -ge 4 -and ($allowedVP2 -join ',') -eq ($expectedVP2 -join ',')))
        }
    }
}
Check 'VP2 VIP face action 151' ((World 1000001 151 325 1) -eq '151/325/1/1000001' -and
    (World 1000001 151 325 6) -eq 'refused' -and (World 1000001 79 0 6) -eq '79/0/6/1000001' -and
    (World 1000002 151 325 1) -eq 'refused' -and (World 1000001 151 65861 1) -eq 'refused')
$planVP2 = $barberVP2.GetMethod('ForAvatar',$all).Invoke($null,[object[]]@([byte]10,[byte]30,[uint16]1,[uint16]134))
$payVP2 = $barberVP2.GetMethod('ValidPayment',$all)
Check 'VP2 avatar price and original balance threshold' ($payVP2.Invoke($planVP2,@([uint32]501,[uint32]1)) -and
    !$payVP2.Invoke($planVP2,@([uint32]500,[uint32]0)) -and !$payVP2.Invoke($planVP2,@([uint32]501,[uint32]501)))
foreach ($nameEV in 'flame','elitepk','ctf','tdm','freeze','infect','guildwar','arena','monthlypk') {
    foreach ($verbEV in 'start','stop') {
        $lineEV = "/event $nameEV $verbEV"
        Check "EV1 GM only $lineEV" ((Ask-Gm $lineEV) -eq 'Allowed' -and (Ask-Gm $lineEV Player) -eq 'Denied' -and (Ask-Gm $lineEV PM) -eq 'Denied')
    }
}
Check 'EV1 private listing and unknown name' ((Ask-Gm '/event' Player) -eq 'Denied' -and (Ask-Gm '/event unknown start') -eq 'Usage')
$atEV = [datetime]'2026-12-25 03:48'
foreach ($pairEV in @(@('ctf',12),@('tdm',72),@('freeze',32),@('infect',52))) {
    Check "EV1 next $($pairEV[0])" ($rules.GetMethod('NextMatch',$all).Invoke($null,[object[]]@($atEV,$pairEV[0])) -eq $atEV.AddMinutes($pairEV[1]))
}
$changeEV = $services.GetMethod('ChangeFlame',$all)
$sunEV = [datetime]'2026-12-27 22:30'
Check 'EV1 early FlameLit lasts two hours without duplicate extension' (
    $changeEV.Invoke($null,[object[]]@($true,$atEV)) -and !$changeEV.Invoke($null,[object[]]@($true,$atEV.AddMinutes(30))) -and
    $time65.Invoke($null,@($atEV.AddSeconds(7199))) -and !$time65.Invoke($null,@($atEV.AddHours(2))))
Check 'EV1 stop Sunday then reopen and stop again, next Sunday unchanged' (
    $changeEV.Invoke($null,[object[]]@($false,$sunEV)) -and !$time65.Invoke($null,@($sunEV.AddMinutes(1))) -and
    $changeEV.Invoke($null,[object[]]@($true,$sunEV.AddMinutes(2))) -and $time65.Invoke($null,@($sunEV.AddMinutes(3))) -and
    $changeEV.Invoke($null,[object[]]@($false,$sunEV.AddMinutes(4))) -and !$time65.Invoke($null,@($sunEV.AddMinutes(5))) -and
    $time65.Invoke($null,@($sunEV.AddDays(7))))
foreach ($nEV in 1..11) {
    $hintEV = $services.GetMethod('MissingRune',$all).Invoke($null,[object[]]@([uint32](729959+$nEV),'TestRune'))
    $fromEV = if ($nEV -eq 1) { 'FlameTaoist in Wind Plain' } else { "Flame Stone $($nEV-1)." }
    Check "EV1 rune $nEV source" ($hintEV.Contains("TestRune (rune $nEV of 11)") -and $hintEV.Contains($fromEV))
}
$guideEV = $rules.GetMethod('MatchGuide',$all).Invoke($null,@($atEV))
Check 'EV1 MonkZhen at 03:48' ($guideEV.Contains('Capture the Flag at 04:00') -and $guideEV.Contains('Odd hours: Team Deathmatch') -and
    $guideEV.Contains('Even hours: Capture the Flag') -and $guideEV.Contains('Freeze War at :20') -and $guideEV.Contains('Infection at :40') -and
    $guideEV.Contains('one minute') -and $guideEV.Length -le 200)
# MZ1: every page of MonkZhen has its own text and buttons; a page of the original scripts (301.npc) has about 480 characters.
$pageMZ = $rules.GetMethod('MatchPage',$all)
function Page-MZ([uint32]$option, [string]$signup = '', [bool]$alive = $true, [bool]$waiting = $false) {
    $a = [object[]]@($option, $atEV, $null, $alive, $waiting, $null); if ($signup) { $a[2] = $signup }
    $text = $pageMZ.Invoke($null, $a); $links = $a[5]
    $buttons = @(for ($n = 0; $n -lt $links.Length; $n += 2) { "$($links[$n])=$([Convert]::ToByte($links[$n + 1]))" }) -join '|'
    [pscustomobject]@{ Text = $text; Buttons = $buttons }
}
$listMZ = Page-MZ 1
Check 'MZ1 How to play lists the four events without the hours' ($listMZ.Text.StartsWith('How to play') -and $listMZ.Text -notmatch 'hours|Next:' -and
    $listMZ.Buttons -eq 'Capture the Flag=3|Team Deathmatch=4|Freeze War=5|Infection=6|Back=7')
$eventsMZ = @(@(3,'ctf','Capture the Flag','At least 4 players','1 ExpBall'), @(4,'tdm','Team Deathmatch','15 minutes','half an ExpBall'),
    @(5,'freeze','Freeze War','freeze them','1 ExpBall'), @(6,'infect','Infection','into your team','half an ExpBall'))
foreach ($eMZ in $eventsMZ) {
    $quietMZ = Page-MZ $eMZ[0]; $openMZ = Page-MZ $eMZ[0] $eMZ[1]; $otherMZ = Page-MZ $eMZ[0] $(if ($eMZ[1] -eq 'tdm') { 'ctf' } else { 'tdm' })
    $deadMZ = Page-MZ $eMZ[0] $eMZ[1] $false; $waitMZ = Page-MZ $eMZ[0] $eMZ[1] $true $true
    Check "MZ1 page of $($eMZ[2])" ($quietMZ.Text.StartsWith($eMZ[2] + ': ') -and $quietMZ.Text.Contains($eMZ[3]) -and $quietMZ.Text.Contains($eMZ[4]) -and
        $waitMZ.Text.Length -le 400 -and $quietMZ.Buttons -eq 'Back=1' -and $otherMZ.Buttons -eq 'Back=1' -and $openMZ.Buttons -eq "Join $($eMZ[2])=2|Back=1")
    Check "MZ1 $($eMZ[2]) dead or waiting" ($deadMZ.Text.StartsWith('Revive before joining.') -and $deadMZ.Buttons -eq 'Back=1' -and
        $waitMZ.Text.StartsWith('You are already waiting') -and $waitMZ.Buttons -eq 'Back=1')
}
Check 'MZ1 first page with and without a signup' ((Page-MZ 0).Buttons -eq 'How to play=1|Later=255' -and (Page-MZ 7).Text -eq $guideEV -and
    (Page-MZ 0 'freeze').Buttons -eq 'Join Freeze War=2|How to play=1|Later=255' -and (Page-MZ 2).Text.StartsWith('No signup is open now.') -and
    (Page-MZ 2 'freeze' $false).Text.Contains('Revive before joining.') -and (Page-MZ 2 'freeze' $false).Buttons -eq 'How to play=1|Later=255')
$eliteEV = $services.GetMethod('ChangeElite',$all)
$earlyEV = $atEV.AddDays(-1).AddSeconds(37)
Check 'EV1 off-day Elite PK opens once' ($eliteEV.Invoke($null,@($true,$earlyEV)) -and
    !$eliteEV.Invoke($null,@($true,$earlyEV.AddMinutes(1))) -and $roomD1.Invoke($null,@(69,$earlyEV)) -eq 0)
foreach ($bracketEV in @(@(70,2075,11),@(100,2076,9),@(120,2077,7),@(130,2078,5))) {
    $levelEV,$mapEV,$lengthEV = $bracketEV
    $closeEV = $earlyEV.AddMinutes($lengthEV)
    Check "EV1 manual Elite PK level $levelEV" ($roomD1.Invoke($null,@($levelEV,$earlyEV)) -eq $mapEV -and
        $roomD1.Invoke($null,@($levelEV,$closeEV.AddSeconds(-1))) -eq $mapEV -and $roomD1.Invoke($null,@($levelEV,$closeEV)) -eq 0)
}
Check 'EV1 Elite PK stop suppresses Friday window and allows manual restart' (
    $eliteEV.Invoke($null,@($false,$openD1)) -and $roomD1.Invoke($null,@(70,$openD1.AddSeconds(1))) -eq 0 -and
    $eliteEV.Invoke($null,@($true,$openD1.AddMinutes(1))) -and $roomD1.Invoke($null,@(130,$openD1.AddMinutes(5))) -eq 2078 -and
    $eliteEV.Invoke($null,@($false,$openD1.AddMinutes(6))) -and $roomD1.Invoke($null,@(70,$openD1.AddMinutes(7))) -eq 0 -and
    $roomD1.Invoke($null,@(70,$openD1.AddDays(7))) -eq 2075)
$mapsEV = $kernel.GetField('Maps',$all).GetValue($null)
$warMapEV = [Activator]::CreateInstance($floorMap,[object[]]@([uint32]1038,[uint32]1038))
$changeWarEV = $war68.GetMethod('ChangeRunning',$all)
$holderEV = $war68.GetField('CurrentHolder')
$priorEV = $holderEV.GetValue($null)
$wonEV = $war68.GetField('CurrentWinner')
$priorWonEV = $wonEV.GetValue($null)
$keepEV = $war68.GetField('KeepWinner',$all)
$priorKeepEV = $keepEV.GetValue($null)
$keepEV.SetValue($null,({ param($g) } -as $keepEV.FieldType)) # no database here
$mapsEV.Add([uint32]1038,$warMapEV)
try {
    $tickGW2 = $war68.GetMethod('Tick',$all)
    $runningJL3.SetValue($null,$false)
    $satGW2 = [datetime]::new(2026,12,26,12,0,0)
    $tickGW2.Invoke($null,@($satGW2))
    $dataEV = $guild68.GetType().GetField('_data',$all)
    $dataEV.SetValue($guild68,(New-Raw $dataEV.FieldType))
    $guild68.Name = 'Holder'
    $holderEV.SetValue($null,$guild68)
    $record68.Invoke($null,[object[]]@($guild68,[uint32]30,$false))
    $targetsEV = foreach ($idEV in 6700..6702) {
        $sobEV = [Activator]::CreateInstance($game.GetType('Albetros.Game.SOB',$true))
        $sobEV.UID = $idEV
        $sobEV.Health = 1
        if (!$warMapEV.Insert($sobEV)) { throw 'EV1 cannot insert Guild War objective' }
        $sobEV
    }
    Check 'EV1 stop resets gates and pole, the holder stays and wins' ($changeWarEV.Invoke($null,@($false)) -and
        !$changeWarEV.Invoke($null,@($false)) -and !$scores68.Count -and $holderEV.GetValue($null) -eq $guild68 -and
        $wonEV.GetValue($null) -eq $guild68 -and
        $targetsEV[0].Name -eq 'Holder' -and $targetsEV[0].Health -eq 20000000 -and
        $targetsEV[1].Mesh -eq 241 -and $targetsEV[2].Mesh -eq 271)
    $tickGW2.Invoke($null,@($satGW2.AddHours(1))) # manual stop survives the next tick
    $hitEV = [Activator]::CreateInstance($fight)
    foreach ($targetEV in $targetsEV) {
        $beforeEV = $targetEV.Health
        $attackV1.GetMethod('DealDamage',$all).Invoke($null,[object[]]@($hitEV,$targetsEV[0],$targetEV,[uint32]50))
        $poleEV = $targetEV.UID -eq 6700
        Check "EV1 after stop only the pole is protected ($($targetEV.UID))" (
            $targetEV.Health -eq $(if ($poleEV) { $beforeEV } else { $beforeEV - 50 }) -and
            (Measure-FX8 1038 $targetEV.UID 900 321) -eq $(if ($poleEV) { '0 0' } else { '321 0' }))
    }
    $tickGW2.Invoke($null,@($satGW2.AddHours(3)))
    $tickGW2.Invoke($null,@($satGW2.AddDays(7)))
    $startedGW2 = $runningJL3.GetValue($null)
    $tickGW2.Invoke($null,@($satGW2.AddDays(7).AddHours(3)))
    $endedGW2 = !$runningJL3.GetValue($null)
    Check 'EV1 restart once restores combat' ($changeWarEV.Invoke($null,@($true)) -and
        !$changeWarEV.Invoke($null,@($true)) -and (Measure-FX8 1038 6700 900 321) -eq '321 0')
} finally {
    $holderEV.SetValue($null,$priorEV)
    $wonEV.SetValue($null,$priorWonEV)
    $keepEV.SetValue($null,$priorKeepEV)
    $scores68.Clear()
    [void]$mapsEV.Remove([uint32]1038)
}
$arenaChangeEV = $arenaV4.GetMethod('ChangeRunning',$all)
$queueEV = $arenaV4.GetField('PlayersInWaiting',$all).GetValue($null)
$fightsEV = $arenaV4.GetField('Matches',$all).GetValue($null)
$statsTypeEV = $game.GetType('Albetros.Game.Packet.ArenaStatistics',$true)
$pairEV = @(1..4 | ForEach-Object {
    $pEV = New-Raw $playerType
    $pEV.ArenaStats = [Activator]::CreateInstance($statsTypeEV)
    $pEV.ArenaStats.ArenaPoints = 900
    $pEV.ArenaStats.AcceptBox = $true
    $pEV.ArenaStats.Status = 2
    $pEV
})
for ($iEV=0; $iEV -lt 4; $iEV++) {
    $pairEV[$iEV].ArenaStats.Opponent = $pairEV[($iEV -bxor 1)]
}
$queueEV.Add($pairEV[0])
$queueEV.Add($pairEV[1])
$duelEV = [Activator]::CreateInstance($game.GetType('Albetros.Game.QualifierMatch',$true))
$duelEV.Player1 = $pairEV[2]
$duelEV.Player2 = $pairEV[3]
$pairEV[2].QualifierMatch = $duelEV
$pairEV[3].QualifierMatch = $duelEV
$fightsEV.Add($duelEV)
Check 'EV1 arena closes once and drains both lists' ($arenaChangeEV.Invoke($null,@($false)) -and
    !$arenaChangeEV.Invoke($null,@($false)) -and !$queueEV.Count -and !$fightsEV.Count)
Check 'EV1 arena reopens once' ($arenaChangeEV.Invoke($null,@($true)) -and !$arenaChangeEV.Invoke($null,@($true)))
$duelEV.Timeout()
$arenaV4.GetMethod('DoJoinTimeout',$all).Invoke($null,@($pairEV[0],$pairEV[1]))
foreach ($pEV in $pairEV) {
    Check 'EV1 late arena callbacks leave no opponent or result' (!$pEV.QualifierMatch -and !$pEV.ArenaStats.Status -and
        !$pEV.ArenaStats.Opponent -and !$pEV.ArenaStats.AcceptBox -and $pEV.ArenaStats.ArenaPoints -eq 900 -and
        !$pEV.ArenaStats.WinsTotal -and !$pEV.ArenaStats.LossesTotal)
}
# EV1 CTF uses Albetros exp-ball units and one roster per completed match.
$ctfTypeEV = $game.GetType('Albetros.Game.Capture_The_Flag.Handler',$true)
$ctfEV = [Activator]::CreateInstance($ctfTypeEV)
$awardEV = $ctfTypeEV.GetMethod('AwardOnce',$all)
$paidEV = [System.Collections.Generic.HashSet[uint32]]::new()
$redEV = New-Raw $teamType69
$blueEV = New-Raw $teamType69
$roleEV = New-Raw $playerType
$roleEV.UID = 71
$roleEV.CtfTeam = $redEV
Check 'EV1 CTF no prize for cancellation or stale roster' (
    $awardEV.Invoke($ctfEV.PSObject.BaseObject,[object[]]@($paidEV,$null,$redEV.PSObject.BaseObject,$roleEV.PSObject.BaseObject)) -eq 0 -and
    $awardEV.Invoke($ctfEV.PSObject.BaseObject,[object[]]@($paidEV,$redEV.PSObject.BaseObject,$blueEV.PSObject.BaseObject,$roleEV.PSObject.BaseObject)) -eq 0 -and !$paidEV.Count)
Check 'EV1 CTF winner paid once' (
    $awardEV.Invoke($ctfEV.PSObject.BaseObject,[object[]]@($paidEV,$redEV.PSObject.BaseObject,$redEV.PSObject.BaseObject,$roleEV.PSObject.BaseObject)) -eq 600 -and
    $awardEV.Invoke($ctfEV.PSObject.BaseObject,[object[]]@($paidEV,$redEV.PSObject.BaseObject,$redEV.PSObject.BaseObject,$roleEV.PSObject.BaseObject)) -eq 0)
$roleEV.UID = 72
$roleEV.CtfTeam = $blueEV
Check 'EV1 CTF participation paid once' (
    $awardEV.Invoke($ctfEV.PSObject.BaseObject,[object[]]@($paidEV,$redEV.PSObject.BaseObject,$blueEV.PSObject.BaseObject,$roleEV.PSObject.BaseObject)) -eq 300 -and
    $awardEV.Invoke($ctfEV.PSObject.BaseObject,[object[]]@($paidEV,$redEV.PSObject.BaseObject,$blueEV.PSObject.BaseObject,$roleEV.PSObject.BaseObject)) -eq 0)
$activeEV = $kernel.GetField('CaptureTheFlag',$all)
$previousEV = $activeEV.GetValue($null)
try {
    $activeEV.SetValue($null,$ctfEV.PSObject.BaseObject)
    $ctfEV.ScoreLimit = 5
    $ctfEV.Red = $redEV
    $redEV.Score = 4
    $finishEV = $ctfTypeEV.GetMethod('Finish',$all)
    Check 'EV1 CTF below limit cannot settle' (!$finishEV.Invoke($ctfEV.PSObject.BaseObject,[object[]]@($redEV.PSObject.BaseObject)))
    $ctfEV.Red = $null
    Check 'EV1 CTF cancellation closes only once' ($ctfEV.Destroy() -and !$ctfEV.Destroy() -and !$activeEV.GetValue($null))
    $activeEV.SetValue($null,$ctfEV.PSObject.BaseObject)
    $ctfEV.Red = $redEV
    $redEV.Score = 5
    Check 'EV1 CTF cancelled match rejects late win' (!$finishEV.Invoke($ctfEV.PSObject.BaseObject,[object[]]@($redEV.PSObject.BaseObject)))
} finally { $activeEV.SetValue($null,$previousEV) }
$roundTypeEV = $game.GetType('Albetros.Game.Handlers.Events.EliminationMatch',$true)
$roundAwardEV = $roundTypeEV.GetMethod('AwardOnce',$all)
foreach ($modeEV in 'Freeze_War','Infection') {
    $roundEV = [Activator]::CreateInstance($game.GetType("Albetros.Game.Handlers.Events.$modeEV.Handler",$true))
    $paidRoundEV = [System.Collections.Generic.HashSet[uint32]]::new()
    $baseEV = if ($modeEV -eq 'Freeze_War') { 300 } else { 0 }
    Check "EV1 $modeEV final team bonus and participation once per UID" (
        $roundAwardEV.Invoke($roundEV.PSObject.BaseObject,[object[]]@($paidRoundEV,[uint32]11,$true)) -eq (300 + $baseEV) -and
        $roundAwardEV.Invoke($roundEV.PSObject.BaseObject,[object[]]@($paidRoundEV,[uint32]11,$false)) -eq 0 -and
        $roundAwardEV.Invoke($roundEV.PSObject.BaseObject,[object[]]@($paidRoundEV,[uint32]12,$false)) -eq $baseEV -and
        $roundAwardEV.Invoke($roundEV.PSObject.BaseObject,[object[]]@($paidRoundEV,[uint32]12,$true)) -eq 0)
    $pendingEV = $roundTypeEV.GetField('eliminated',$all).GetValue($roundEV.PSObject.BaseObject)
    [void]$pendingEV.Add([uint32]12)
    $roundEV.Destroy()
    $roundEV.Destroy()
    Check "EV1 $modeEV cancellation clears deferred awards and rejects late wins" (
        !$pendingEV.Count -and !$roundEV.DelayedActions -and !$roundEV.WinConditions($null))
}
$creditDbEV = New-Object FakeDb
$creditCmdEV = $creditDbEV.CreateCommand()
[void]$dbType.GetMethod('ConsumeFreezeCredit',$all).Invoke($null,[object[]]@($creditCmdEV,[uint32]77,[long]31))
Check 'EV1 Freeze consumes only one server credit for the returning UID' (
    $creditDbEV.Log.Count -eq 2 -and $creditDbEV.Log[0].Contains("ENGINE='InnoDB'") -and
    $creditCmdEV.CommandText -eq 'DELETE FROM bugs WHERE user_id=@w0 AND LENGTH(user_name)=0 AND bug=@w1 AND id=@w2' -and
    $creditCmdEV.Parameters[0].Value -eq 77 -and $creditCmdEV.Parameters[1].Value -eq 'freeze: participation' -and
    $creditCmdEV.Parameters[2].Value -eq 31)
# EV1 a popup answer belongs to one signup, including cancellation.
$answerEV = $rules.GetMethod('AnswerMatchInvitation',$all)
$clearEV = $rules.GetMethod('ClearMatchInvitations',$all)
$guestEV = New-Raw $playerType
$guestEV.UID = 10000043
$beforeSignupEV = $signupEX1.GetValue($null)
try {
    $signupEX1.SetValue($null,$true)
    foreach ($cancelEV in 0,255) {
        $guestEV.LastNPC = 8589
        Check "EV1 cancel $cancelEV consumes invitation" (!$answerEV.Invoke($null,@($guestEV.PSObject.BaseObject,[byte]$cancelEV)) -and !$guestEV.LastNPC)
        $guestEV.LastNPC = 8589
        Check 'EV1 duplicate OK after cancellation rejected' (!$answerEV.Invoke($null,@($guestEV.PSObject.BaseObject,[byte]1)))
        $clearEV.Invoke($null,$null)
    }
    $guestEV.LastNPC = 8589
    Check 'EV1 next signup accepts once' ($answerEV.Invoke($null,@($guestEV.PSObject.BaseObject,[byte]1)) -and !$answerEV.Invoke($null,@($guestEV.PSObject.BaseObject,[byte]1)))
    $clearEV.Invoke($null,$null)
    $signupEX1.SetValue($null,$false)
    $guestEV.LastNPC = 8589
    Check 'EV1 closed signup rejects late OK' (!$answerEV.Invoke($null,@($guestEV.PSObject.BaseObject,[byte]1)) -and !$guestEV.LastNPC)
    $guestEV.LastNPC = 4452
    Check 'EV1 stale cancellation preserves FlameTaoist' (!$answerEV.Invoke($null,@($guestEV.PSObject.BaseObject,[byte]255)) -and $guestEV.LastNPC -eq 4452)
    $dispatchEV = $rules.GetMethod('DispatchMatchInvitation',$all)
    $gateEV = $rules.GetField('eventStart',$all).GetValue($null)
    $movesEV = New-Object 'System.Collections.Generic.List[bool]'
    $enterEV = [Action]{ $movesEV.Add([Threading.Monitor]::IsEntered($gateEV)) }
    foreach ($openEV in @($false,$true,$true)) {
        $signupEX1.SetValue($null,$openEV)
        $guestEV.LastNPC = 8589
        $dispatchEV.Invoke($null,[object[]]@($guestEV.PSObject.BaseObject,[byte]1,$enterEV))
        if (!$openEV) { Check 'EV1 expired popup cannot enter' ($movesEV.Count -eq 0) }
    }
    Check 'EV1 one move under the same lock as stop and timeout' ($movesEV.Count -eq 1 -and $movesEV[0])
} finally {
    $clearEV.Invoke($null,$null)
    $signupEX1.SetValue($null,$beforeSignupEV)
}
# PU1 the pure skill of who is reborn twice in one class.
# PU1/AS1/AS2 references relative to D:\CQ GPT. Canyon is a 6090 reference, not proof of 5987 wire parity.
# ClientCandidates\Canyon6090-Evaluation\sql\dump-cq-202402181058.sql cq_action 3548150-3548982, cq_magictype 10310-10314 and 11590-11674.
# ClientCandidates\Canyon6090-Evaluation\src\Canyon.Game\States\Role.cs 361/390, BattleSystem.cs 557, StatusSet.cs 528/641,
# Items\UserPackage.cs 563 and Magics\MagicDataProcessing.cs 445-467, 677-719, 1342-1393, 4974.
# ClientCandidates\Canyon6090-Evaluation\src\Canyon.Game\Sockets\Game\Packets\MsgPlayer.cs and MsgUserAttrib.cs for status fields.
# conqer clients\-NewGeneration-\ini\MagicEffect.ini [116200] Status=145, [116700] IntoneDuration=5000 Status=28.
$pureAt = $plan.GetMethod('PureIndex',$all); $pureNo = $plan.GetMethod('PureRefusal',$all); $pureLesson = $plan.GetMethod('PureLesson',$all)
$pureIds = $plan.GetField('PureSkills',$all).GetValue($null)
function Pure-No([int]$index,[int]$count,[int]$first,[int]$previous,[int]$current) {
    $pureNo.Invoke($null,[object[]]@($index,[byte]$count,[byte]$first,[byte]$previous,[byte]$current)) }
foreach ($rowPU in @(@(10022,3,15,10315),@(10001,3,25,10311),@(400,3,45,10313),@(4972,3,55,6003),@(10000,4,135,30000),@(10000,4,145,10310))) {
    $npcPU,$optionPU,$jobPU,$idPU = $rowPU
    $indexPU = $pureAt.Invoke($null,[object[]]@([uint32]$npcPU,[uint32]$optionPU,[byte]$jobPU))
    $otherPU = if ($jobPU -eq 15) { 25 } else { 15 }
    Check "PU1 trainer $npcPU teaches $idPU to three lives of class $jobPU" ($pureIds[$indexPU] -eq $idPU -and
        $null -eq (Pure-No $indexPU 2 $jobPU $jobPU ($jobPU-3)) -and
        (Pure-No $indexPU 1 $jobPU 0 $jobPU) -like '*You need two rebirths.' -and
        (Pure-No $indexPU 2 $otherPU $jobPU $jobPU) -like 'You are not a Pure *' -and
        (Pure-No $indexPU 2 $jobPU $otherPU $jobPU) -like 'You are not a Pure *' -and
        (Pure-No $indexPU 2 0 0 $jobPU) -like '*Ask a GM*')
    Check "PU1 option $optionPU of $npcPU is no longer only a page" (-not $plan.GetMethod('ReadOnlyOption',$all).Invoke($null,
        [object[]]@([uint32]$npcPU,[uint32]$optionPU,[byte]$jobPU,[byte]120)))
}
Check 'PU1 Water and Fire are different classes' ((Pure-No 4 2 145 135 135) -and (Pure-No 5 2 145 135 145) -and
    $pureAt.Invoke($null,[object[]]@([uint32]8314,[uint32]3,[byte]65)) -eq -1)
function Pure-Save($change,[string[]]$entries = @('','',''),[int]$reborns = 2,[int]$knownSkill = 0,[int]$failHand = 0) {
    $script:dbPU = New-Object FakeDb; $dbPU.Entries = $entries; $dbPU.Reborns = $reborns; $dbPU.KnownSkill = $knownSkill; $dbPU.FailHand = $failHand
    $a = New-Object object[] 11; $a[0] = $dbPU.PSObject.BaseObject; $a[1] = [uint32]10000043
    $a[2] = [uint32]500; $a[3] = [uint32]1000; $a[4] = [uint32]500; $a[5] = [uint32]1000
    $a[6] = [Func[bool]]{ $true }; $a[8] = $change.PSObject.BaseObject; $a[10] = [uint32]0
    "$($dbType.GetMethod('ExecuteCurrencyTransaction',$all).Invoke($null,$a))/$($dbPU.Done)/$($dbPU.RolledBack)"
}
$starPU = $pureLesson.Invoke($null,[object[]]@(2,[byte]41,[byte]15))
Check 'PU1 a lesson is one saved skill and takes no money' ((Pure-Save $starPU) -eq 'Committed/True/False' -and
    @($dbPU.Log | Where-Object { $_ -like 'INSERT INTO Skills*' }).Count -eq 1 -and -not @($dbPU.Log | Where-Object { $_ -like 'UPDATE *' }).Count)
Check 'PU1 a skill that is already saved is not written twice' ((Pure-Save $starPU @('','','') 2 1) -eq 'Rejected/False/True')
$historyPU = $plan.GetMethod('ForHistory',$all).Invoke($null,[object[]]@([byte]41,[byte]15,'Tester',[byte]45,[byte]45))
Check 'PU1 missing past classes are written' ((Pure-Save $historyPU) -eq 'Committed/True/False' -and
    $dbPU.Entries[1] -eq 'rebirth: 1;45;;' -and $dbPU.Entries[2] -eq 'rebirth: 2;45;;')
$repairPU = New-Raw $playerType
foreach ($linePU in $dbPU.Entries[1],$dbPU.Entries[2]) { [void]$alexLoad.Invoke($repairPU,[object[]]@($linePU)) }
Check 'PU1 repaired classes are read at the next login' ((Find-Field $playerType 'FirstProfession').GetValue($repairPU) -eq 45 -and
    (Find-Field $playerType 'PreviousProfession').GetValue($repairPU) -eq 45)
Check 'PU1 a repair keeps old levels and skills' ((Pure-Save $historyPU @('','rebirth: 1;15;130;1045:9','rebirth: 2;25;120;1015:5;410:12')) -eq 'Committed/True/False' -and
    $dbPU.Entries[1] -eq 'rebirth: 1;45;130;1045:9' -and $dbPU.Entries[2] -eq 'rebirth: 2;45;120;1015:5;410:12')
Check 'PU1 no past classes for who is reborn once' ((Pure-Save $historyPU @('','','') 1) -eq 'Rejected/False/True')
Check 'PU1 GM command has two classes and an optional name' ((Ask-Gm '/pastjobs 45 45') -eq 'Allowed' -and
    (Ask-Gm '/pastjobs 45 45 Alex') -eq 'Allowed' -and (Ask-Gm '/pastjobs 45') -eq 'Usage' -and
    (Ask-Gm '/pastjobs 45 46') -eq 'Usage' -and (Ask-Gm '/pastjobs 45 45' 'PM') -eq 'Denied')
$mixedPU = $plan.GetMethod('ForHistory',$all).Invoke($null,[object[]]@([byte]41,[byte]15,'Tester',[byte]15,[byte]45))
Check 'PU1 history correction removes Star Arrow only when ineligible' ((Pure-Save $historyPU) -eq 'Committed/True/False' -and
    $dbPU.DeletedPure.Count -eq 5 -and 10313 -notin $dbPU.DeletedPure -and
    (Pure-Save $mixedPU) -eq 'Committed/True/False' -and $dbPU.DeletedPure.Count -eq 6 -and 10313 -in $dbPU.DeletedPure)
$keptPU = Plan-Rebirth 45 2 '10313:2' -Second -FirstJob 45
$lostPU = Plan-Rebirth 45 0 '10313:2' -Second -FirstJob 45
Check 'PU1 no retention on first rebirth or with a different or unknown first class' (
    (Ids (Plan-Rebirth 45 2 '10313:2') Removed) -eq '10313:2' -and
    (Ids (Plan-Rebirth 45 2 '10313:2' -Second -FirstJob 15) Removed) -eq '10313:2' -and
    (Ids (Plan-Rebirth 45 2 '10313:2' -Second) Removed) -eq '10313:2')
Check 'PU1 rebirth in the same class keeps the pure skill and its rank' (-not (Ids $keptPU Removed) -and -not (Ids $keptPU Reset) -and
    (Ids $lostPU Removed) -eq '10313:2')
$ranksPU = $table73.GetMethod('AddPureRanks',$all); [void]$ranksPU.Invoke($null,$null)
$heavenPU = $r73[[uint16]10310][[byte]0]; [void]$ranksPU.Invoke($null,$null)
Check 'PU1 missing ranks are added once and existing ones stay' ([object]::ReferenceEquals($heavenPU,$r73[[uint16]10310][[byte]0]) -and
    $heavenPU.Power -eq 2500 -and $heavenPU.UseMana -eq 100 -and $r73[[uint16]10310][[byte]1].Power -eq 3500 -and
    $r73[[uint16]10313][[byte]0].Power -eq 30100 -and $r73[[uint16]10313][[byte]0].UseStamina -eq 50 -and
    $r73[[uint16]30000][[byte]0].UseMana -eq 80 -and $r73[[uint16]10311][[byte]0].Sort -eq 41)
# AS1: PathOfShadow, the third status field and the rows of the knives.
$updateAS1 = $game.GetType('Albetros.Game.Packet.UpdatePacket',$true)
$addAS1 = $updateAS1.GetMethods($all) | Where-Object { $_.Name -eq 'AddUpdate' -and $_.GetParameters().Count -eq 4 }
$bytesAS1 = $updateAS1.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' -and $_.ReturnType -eq [byte[]] }
function Status-AS1([uint64[]]$thirds, [uint64]$firstFlags = 3) {
    $u = $updateAS1.GetMethod('Create',[type[]]@([uint32])).Invoke($null,[object[]]@([uint32]10000048))
    foreach ($t in $thirds) { [void]$addAS1.Invoke($u,[object[]]@([Enum]::ToObject($addAS1.GetParameters()[0].ParameterType,25),$firstFlags,[uint64]5,$t)) }
    [byte[]]$legacy = $bytesAS1.Invoke($null,[object[]]@($u))
    $script:legacyAS1 = $legacy.Length
    $script:rawStatusAS1 = $legacy.Clone()
    $frames = $updateAS1.GetMethod('EncodeNativeUpdates',$all).Invoke($null,(,$legacy))
    [byte[]]$frames[0]
}
function Check-RoundTripAS1([byte[]]$packet) {
    $read = $updateAS1.GetMethod('op_Implicit',[type[]]@([byte].MakePointerType()))
    $pin = [Runtime.InteropServices.GCHandle]::Alloc($packet,[Runtime.InteropServices.GCHandleType]::Pinned)
    try {
        $decoded = $read.Invoke($null,[object[]]@($pin.AddrOfPinnedObject()))
        [byte[]]$again = $bytesAS1.Invoke($null,[object[]]@($decoded))
        Check "AS1 10017 round trip ($($packet.Length) bytes)" ([Convert]::ToBase64String($again) -ceq [Convert]::ToBase64String($packet))
    } finally { $pin.Free() }
}
$onAS1 = Status-AS1 @(0,131072)
Check-RoundTripAS1 $rawStatusAS1
$encodeAS1 = $updateAS1.GetMethod('EncodeNativeUpdates',$all)
[BitConverter]::GetBytes([uint32]0).CopyTo($rawStatusAS1,12)
Check 'AS1 zero padding for an ordinary update beside a status is valid' ($encodeAS1.Invoke($null,(,$rawStatusAS1)).Length -eq 1)
$rawStatusAS1[52] = 1
Check 'AS1 a third value on an ordinary update rejects the entire batch' ($encodeAS1.Invoke($null,(,$rawStatusAS1)).Length -eq 0)
[Array]::Clear($rawStatusAS1,52,16)
Check 'AS1 a padded batch without any third value is malformed' ($encodeAS1.Invoke($null,(,$rawStatusAS1)).Length -eq 0)
Check 'AS1 the third value of an update stands at 20 of its 28 bytes' ($onAS1.Length -eq 80 -and [BitConverter]::ToUInt32($onAS1,12) -eq 2 -and
    [BitConverter]::ToUInt64($onAS1,36) -eq 0 -and [BitConverter]::ToUInt32($onAS1,44) -eq 25 -and [BitConverter]::ToUInt64($onAS1,48) -eq 3 -and
    [BitConverter]::ToUInt64($onAS1,56) -eq 5 -and [BitConverter]::ToUInt64($onAS1,64) -eq 131072)
$offAS1 = Status-AS1 @(0)
Check-RoundTripAS1 $rawStatusAS1
Check 'AS1 an update without it stays as it was and clears it' ($legacyAS1 -eq 40 -and $offAS1.Length -eq 52 -and [BitConverter]::ToUInt64($offAS1,36) -eq 0)
$flagAS1 = $game.GetType('Albetros.Game.Effect3',$true)
Check 'AS1 client numbers 145 to 147' ([uint64][Enum]::Parse($flagAS1,'PathOfShadow') -eq 131072 -and [uint64][Enum]::Parse($flagAS1,'BladeFlurry') -eq 262144 -and [uint64][Enum]::Parse($flagAS1,'KineticSpark') -eq 524288)
$refuseAS1 = $attackV1.GetMethod('KnifeRefusal',$all)
function Refuse-AS1([uint16]$skill,[bool]$learned,[uint32]$right,[uint32]$left,[bool]$form) { $refuseAS1.Invoke($null,[object[]]@($skill,$learned,$right,$left,$form)) }
Check 'AS1 the form needs a knife in the right hand and can always be ended' ($null -eq (Refuse-AS1 11620 $true 613019 613019 $false) -and $null -eq (Refuse-AS1 11620 $true 613019 0 $true) -and
    (Refuse-AS1 11620 $true 0 613019 $false) -like '*right hand*' -and (Refuse-AS1 11620 $true 500229 0 $false) -like '*right hand*' -and (Refuse-AS1 11620 $false 613019 0 $false) -like '*not learned*')
foreach ($idAS1 in 11590,11600,11610,11650,11660,11670) {
    Check "AS1 $idAS1 only in the form" ((Refuse-AS1 $idAS1 $true 613019 613019 $false) -eq 'Use PathOfShadow first.' -and $null -eq (Refuse-AS1 $idAS1 $true 613019 613019 $true) -and
        (Refuse-AS1 $idAS1 $true 500229 0 $false) -like 'Equip a Throwing Knife*')
}
Check 'AS1 bow skills are closed only in the form, others never' (-not @(8000,8001,8002,8003,8030,9000,10313 | Where-Object { -not (Refuse-AS1 $_ $true 613019 0 $true) -or (Refuse-AS1 $_ $true 500229 0 $false) }) -and
    $null -eq (Refuse-AS1 1045 $true 613019 0 $true))
$effectAS1 = $attackV1.GetMethod('PathOfShadowEffect',$all)
$useAS1 = $game.GetType('Albetros.Game.Packet.UseSpell',$true)
function Effect-AS1([bool]$start) {
    $e = $effectAS1.Invoke($null,[object[]]@([uint32]10000048,[uint16]300,[uint16]278,$start))
    [byte[]]$legacy = ($useAS1.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' }).Invoke($null,[object[]]@($e))
    [byte[]]$useAS1.GetMethod('EncodeNative',$all).Invoke($null,[object[]](,$legacy))
}
$startAS1 = Effect-AS1 $true; $endAS1 = Effect-AS1 $false
Check 'AS1 the start names the caster, value and place' ($startAS1[19] -eq 1 -and [BitConverter]::ToUInt32($startAS1,8) -eq 10000048 -and [BitConverter]::ToUInt16($startAS1,12) -eq 11620 -and
    [BitConverter]::ToUInt32($startAS1,20) -eq 10000048 -and [BitConverter]::ToUInt32($startAS1,24) -eq 1 -and [BitConverter]::ToUInt32($startAS1,28) -eq 0 -and
    [BitConverter]::ToUInt32($startAS1,36) -eq 10000048 -and [BitConverter]::ToUInt32($startAS1,40) -eq 300 -and [BitConverter]::ToUInt32($startAS1,44) -eq 278)
Check 'AS1 the end has no target' ($endAS1[19] -eq 0 -and [BitConverter]::ToUInt16($endAS1,8) -eq 300 -and [BitConverter]::ToUInt16($endAS1,10) -eq 278)
$table73.GetMethod('AddKnifeRanks',$all).Invoke($null,$null)
$rowsAS1 = foreach ($idAS1 in 11590,11600,11610,11620,11660,11670) {
    $setAS1 = $r73[[uint16]$idAS1]; $topAS1 = $setAS1[[byte]($setAS1.Count - 1)]
    "$idAS1 $($setAS1.Count) $($setAS1[[byte]0].Power)-$($topAS1.Power) $($setAS1[[byte]0].Percent)-$($topAS1.Percent) $($topAS1.UseStamina) $($topAS1.NeedXP) $($topAS1.Distance)"
}
Check 'AS1 rows of the six other knife skills' (($rowsAS1 -join '|') -eq '11590 5 0-0 22-30 0 0 12|11600 5 30140-30180 100-100 0 0 10|11610 1 30300-30300 100-100 0 1 20|11620 1 0-0 100-100 0 0 0|11660 5 30400-30500 100-100 15 2 15|11670 5 30250-30320 100-100 0 2 15')
$playerAS1 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Objects/Player.cs')
Check 'AS1 the form ends at death, without the right knife and in another class' ($playerAS1 -match '(?s)override void Kill\(Entity killer\).{0,400}?EndPathOfShadow\(\);' -and
    $playerAS1 -match 'void Recalculate\(\)\s*\{\s*CheckShadowKnife\(\);' -and
    $playerAS1 -match 'right == null \|\| right.UniqueID != shadowKnifeUid \|\| right.StaticID / 1000 != 613\)\s*EndPathOfShadow\(\);' -and $playerAS1 -match 'if \(otherClass\) EndPathOfShadow\(\);' -and
    $playerAS1 -match 'RemoveFlag3\(Effect3.PathOfShadow \| Effect3.BladeFlurry \| Effect3.KineticSpark\)')
# AS1: the bot reads the third status value where the server writes it.
function Forms-AS1([uint32]$uid, [object[]]$frames) {
    $w = [Activator]::CreateInstance($worldSK11, $true)
    $worldSK11.GetField('Uid', $all).SetValue($w, $uid)
    foreach ($f in $frames) { [void]$worldSK11.GetMethod('Apply', $all).Invoke($w, [object[]](, [byte[]]$f)) }
    $worldSK11.GetMethod('Forms', $all).Invoke($w, $null)
}
[byte[]]$seenOnAS1 = $onAS1.Clone(); [byte[]]$seenOffAS1 = $offAS1.Clone()
[BitConverter]::GetBytes([uint32]1000002).CopyTo($seenOnAS1, 8); [BitConverter]::GetBytes([uint32]1000002).CopyTo($seenOffAS1, 8)
Check 'AS1 bot: the caster sees the form on and off' ((Forms-AS1 10000048 @(, $onAS1)) -eq "form 10000048 third=131072`nfocus off`n" -and
    (Forms-AS1 10000048 @($onAS1, $offAS1)) -eq "form 10000048 third=0`nfocus off`n")
Check 'AS1 bot: a later arrival sees the form' ((Forms-AS1 1000001 @(, $newAS1)) -eq "form 1000001 third=0`nfocus off`nsees 1000002 third=131072`n" -and
    (Forms-AS1 1000001 @(, $plainAS1)) -eq "form 1000001 third=0`nfocus off`nsees 1000002 third=0`n")
$chargedAS1 = Status-AS1 @(131072) ($playerType.GetField('SpiritFocus',$all).GetRawConstantValue())
Check 'AS2 bot: spending Focus leaves PathOfShadow active' (
    (Forms-AS1 10000048 @(, $chargedAS1)) -eq "form 10000048 third=131072`nfocus on`n" -and
    (Forms-AS1 10000048 @($chargedAS1, $onAS1)) -eq "form 10000048 third=131072`nfocus off`n")
Check 'AS1 bot: who stands there sees it change' ((Forms-AS1 1000001 @($plainAS1, $seenOnAS1)) -like '*sees 1000002 third=131072*' -and
    (Forms-AS1 1000001 @($newAS1, $seenOffAS1)) -like '*sees 1000002 third=0*')
# AS2: MortalWound and SpiritFocus.
$damageAS2 = $game.GetType('Albetros.Game.Calculations.Damage',$true)
$factorAS2 = $damageAS2.GetMethods($all) | Where-Object { $_.Name -eq 'FocusFactor' -and $_.GetParameters().Count -eq 3 }
function Factor-AS2([double]$skill,[int]$focus,[bool]$bow) { [Math]::Round([double]$factorAS2.Invoke($null,[object[]]@($skill,$focus,$bow)),4) }
Check 'AS2 SpiritFocus multiplies a knife hit and is added to a single bow skill' ((Factor-AS2 0 250 $false) -eq 2.5 -and (Factor-AS2 4 250 $false) -eq 2.5 -and
    (Factor-AS2 5 320 $false) -eq 3.2 -and (Factor-AS2 4 250 $true) -eq 1.375 -and (Factor-AS2 4 0 $false) -eq 1)
$focusRowAS2 = $r73[[uint16]11670]; $woundRowAS2 = $r73[[uint16]11660]
Check 'AS2 charge, time and power of the rows' ($focusRowAS2[[byte]0].GetType().GetField('NativeIntone',$all).GetValue($focusRowAS2[[byte]0]) -eq 5000 -and $focusRowAS2[[byte]0].Duration -eq 60 -and $focusRowAS2[[byte]4].Duration -eq 150 -and
    $focusRowAS2[[byte]0].Power % 1000 -eq 250 -and $focusRowAS2[[byte]4].Power % 1000 -eq 320 -and $woundRowAS2[[byte]0].PowerPercent -eq 4 -and $woundRowAS2[[byte]4].PowerPercent -eq 5)
$shownAS2 = $attackV1.GetMethod('SpiritFocusEffect',$all).Invoke($null,[object[]]@([uint32]10000048,[uint16]300,[uint16]278,[uint16]4))
[byte[]]$legacyAS2 = ($useAS1.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' }).Invoke($null,[object[]]@($shownAS2))
[byte[]]$frameAS2 = $useAS1.GetMethod('EncodeNative',$all).Invoke($null,[object[]](,$legacyAS2))
Check 'AS2 the end of the charge names the caster and value 1' ($frameAS2[19] -eq 1 -and [BitConverter]::ToUInt16($frameAS2,8) -eq 300 -and [BitConverter]::ToUInt16($frameAS2,10) -eq 278 -and [BitConverter]::ToUInt16($frameAS2,12) -eq 11670 -and
    [BitConverter]::ToUInt32($frameAS2,20) -eq 10000048 -and [BitConverter]::ToUInt32($frameAS2,24) -eq 1)
$sourceAS2 = Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game'
$usesAS2 = foreach ($nameAS2 in 'PlayerToPlayer','PlayerToMonster','PlayerToSob','AIPlayers') {
    [regex]::Matches((Get-Content -Raw -LiteralPath (Join-Path $sourceAS2 "Calculations/Attack/$nameAS2.cs")),'dmg \*= FocusFactor\(attacker, spell\);').Count
}
Check 'AS2 every weapon hit of a player counts the focus' (($usesAS2 -join ',') -eq '2,2,2,2')
$handlerAS2 = Get-Content -Raw -LiteralPath (Join-Path $sourceAS2 'Handlers/Attack/Handler.cs')
Check 'AS2 an attack or skill ends the charge and uses the focus up, a buff and a miss do not' ($playerAS1 -match 'IDisposable ClaimFocus\(\)\s*\{[^{}]*lock \(gate\)\s*\{[^{}]*CancelFocus\(\);[^{}]*focusOwner = attack;' -and
    $handlerAS2 -match 'using \(user is Player \? \(\(Player\)user\)\.ClaimFocus\(\) : null\)\s+switch \(packet\.Action\)' -and
    $handlerAS2 -match 'spell\.Sort != SpellSort\.XP\) caller5987\.ConsumeFocus\(\);' -and [regex]::Matches($handlerAS2,'else if \(user is Player\) \(\(Player\)user\)\.ConsumeFocus\(\);').Count -eq 2)
Check 'AS2 moving and death end charge and focus' ($playerAS1 -match '(?s)void TickFocus\(\)\s+\{[^{}]*lock \(persistenceGate\)\s+lock \(focusGate\)\s+\{\s+if \(!Alive \|\| !FocusPlace\)\s+\{\s+CancelFocus\(\);\s+EndFocus\(\);' -and
    $playerAS1 -match 'EndPathOfShadow\(\);\s+EndFocus\(\);\s+RemoveFlag1\(Effect1.Cyclone\)')
# Exercise the actual position setters between ticks, including a return to the starting tile.
$archerAS2 = New-Raw $playerType
Set-Field $archerAS2 'effectGate' (New-Object object)
$activeAS2 = (Find-Field $playerType 'ActiveStat1').FieldType
$dictAS2 = $activeAS2.Assembly.GetType('Albetros.Core.Util.ThreadSafeDictionary`2',$true).MakeGenericType($activeAS2.GetGenericArguments())
Set-Field $archerAS2 'ActiveStat1' ([Activator]::CreateInstance($dictAS2))
Set-Field $archerAS2 'Equipment' (New-Raw (Find-Field $playerType 'Equipment').FieldType)
Set-Field $archerAS2 '_attackMin' 100
Set-Field $archerAS2 '_attackMax' 101
$archerAS2._stateff3 = 131072
$readyAS2 = Find-Field $playerType 'focusReady'
$beginAS2 = $playerType.GetMethod('BeginFocus',$all)
$startAS2 = $playerType.GetMethod('StartFocus',$all)
$strikeAS2 = $damageAS2.GetMethod('MeleeDamage',[type[]]@($playerType,$game.GetType('Albetros.Game.SOB',$true),$woundRowAS2[[byte]0].GetType()))
function Wound-AS2($target = $null) {
    $method = $strikeAS2
    if ($null -ne $target) {
        $method = $damageAS2.GetMethod('MeleeDamage',[type[]]@($playerType,$target.GetType(),$woundRowAS2[[byte]0].GetType()))
        $target = $target.PSObject.BaseObject
    }
    $claim = $playerType.GetMethod('ClaimFocus',$all).Invoke($archerAS2,$null)
    try { $method.Invoke($null,[object[]]@($archerAS2.PSObject.BaseObject,$target,$woundRowAS2[[byte]0])) }
    finally { if ($null -ne $claim) { $claim.Dispose() } }
}
Check 'AS2 ordinary rank zero MortalWound on a stake' ((Wound-AS2) -eq 400)
# Next(100,101) always rolls 100. Both paths subtract defense before skill and Focus.
$victimAS2 = New-Raw $playerType
Set-Field $victimAS2 '_physicalDefense' 90
$monsterAS2 = New-Raw $monster11
$infoAS2 = [Activator]::CreateInstance((Find-Field $monster11 'BaseMonster').FieldType)
$infoAS2.Defence = 90
Set-Field $monsterAS2 'BaseMonster' $infoAS2.PSObject.BaseObject
foreach ($targetAS2 in $victimAS2,$monsterAS2) {
    $plainAS2 = Wound-AS2 $targetAS2
    $beginAS2.Invoke($archerAS2,[object[]]@(5000))
    $startAS2.Invoke($archerAS2,[object[]]@(250,60))
    $focusedAS2 = Wound-AS2 $targetAS2
    $playerType.GetMethod('EndFocus',$all).Invoke($archerAS2,$null)
    Check "AS2 fixed MortalWound against defended $($targetAS2.GetType().Name)" ($plainAS2 -eq 40 -and $focusedAS2 -eq 100)
}
foreach ($axisAS2 in 'X','Y','MapID','Location','form') {
    $beginAS2.Invoke($archerAS2,[object[]]@(5000))
    $startAS2.Invoke($archerAS2,[object[]]@(250,60))
    $archerAS2.X = $archerAS2.X
    Check "AS2 same tile keeps charge and 250 percent damage before $axisAS2" ($readyAS2.GetValue($archerAS2) -gt 0 -and (Wound-AS2) -eq 1000)
    Check "AS2 attack cancels charge before $axisAS2" ($readyAS2.GetValue($archerAS2) -eq 0)
    $beginAS2.Invoke($archerAS2,[object[]]@(5000))
    if ($axisAS2 -eq 'form') {
        $archerAS2.Equipment.WeaponR = Item 7001 613019 0 $false $false $false
        $playerType.GetMethod('EndPathOfShadow',$all).Invoke($archerAS2,$null)
        Check 'AS2 form exit cancels only the unfinished charge' ($archerAS2._stateff3 -eq 0 -and
            $readyAS2.GetValue($archerAS2) -eq 0 -and $archerAS2._stateff1 -ne 0)
        $archerAS2.Equipment.WeaponR = Item 7002 500229 0 $false $false $false
        # Canyon cq_magictype 8000 RapidFire. Albetros stake base 100 * .5, Canyon 713-719 adds 250 - 100.
        $bowAS2 = New-Raw ($woundRowAS2[[byte]0].GetType())
        $bowAS2.ID = 8000
        $bowAS2.Sort = 1
        $bowAS2.GetType().GetMethod('SetDatabasePower',$all).Invoke($bowAS2,[object[]]@(30150))
        $shotAS2 = $damageAS2.GetMethod('ArcherDamage',[type[]]@($bowAS2.GetType(),$playerType,$game.GetType('Albetros.Game.SOB',$true)))
        foreach ($expectedAS2 in 150,75) {
            $claimAS2 = $playerType.GetMethod('ClaimFocus',$all).Invoke($archerAS2,$null)
            try {
                $hitAS2 = $shotAS2.Invoke($null,[object[]]@($bowAS2.PSObject.BaseObject,$archerAS2.PSObject.BaseObject,$null))
                Check "AS2 bow hit after form exit deals $expectedAS2" ($hitAS2 -eq $expectedAS2)
                $playerType.GetMethod('ConsumeFocus',$all).Invoke($archerAS2,$null)
                Check "AS2 focus spent after $expectedAS2" ($archerAS2._stateff1 -eq 0)
            } finally { $claimAS2.Dispose() }
        }
        $archerAS2.Equipment.WeaponR = $null
        $archerAS2._stateff3 = 131072
        continue
    } elseif ($axisAS2 -eq 'Location') {
        $pointAS2 = $archerAS2.Location
        $archerAS2.Location = [Activator]::CreateInstance($pointAS2.GetType(),[object[]]@(1,2))
        $archerAS2.Location = $pointAS2
    } else {
        $archerAS2.$axisAS2 = 1
        $archerAS2.$axisAS2 = 0
    }
    Check "AS2 $axisAS2 round trip clears both before TickFocus" ($readyAS2.GetValue($archerAS2) -eq 0 -and $archerAS2._stateff1 -eq 0 -and (Wound-AS2) -eq 400)
}
$tickAS2 = [regex]::Match($player16, '(?ms)internal void TickFocus\(\).*?^        \}').Value
Check 'AS2 TickFocus takes persistence before focus like native movement' ($tickAS2 -match 'lock \(persistenceGate\)\s*lock \(focusGate\)\s*\{\s*if \(!Alive \|\| !FocusPlace\)\s*\{[^}]*return;\s*\}[^}]*AttackProcessor\.FinishSpiritFocus\(this\)')
# Hold AddEffect1 after the real tick claims the deadline. A concurrent hit must
# wait for publication, see the bonus and consume it before returning.
Add-Type -TypeDefinition @'
using System;
using System.Reflection;
using System.Threading;
public static class FocusRaceAS2 {
    public static bool TwoHits(object player, MethodInfo strike, object spell) {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Type type = player.GetType();
        MethodInfo claim = type.GetMethod("ClaimFocus", flags);
        MethodInfo consume = type.GetMethod("ConsumeFocus", flags);
        Func<int> damage = () => Convert.ToInt32(strike.Invoke(null, new object[] { player, null, spell }));
        Exception error = null;
        int other = 0;
        using ((IDisposable)claim.Invoke(player, null)) {
            if (damage() != 1000) return false;
            Thread second = new Thread(() => {
                try {
                    using ((IDisposable)claim.Invoke(player, null)) {
                        other = damage();
                        consume.Invoke(player, null);
                    }
                } catch (Exception e) { error = e; }
            });
            second.IsBackground = true;
            second.Start();
            if (!second.Join(5000)) return false;
            if (error != null) throw error;
            if (other != 400 || damage() != 1000) return false;
            consume.Invoke(player, null);
            return damage() == 400;
        }
    }
    public static bool Run(object player, object effects, FieldInfo ready) {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Type type = player.GetType();
        Exception tickError = null, hitError = null;
        int power = 0;
        Thread tick = new Thread(() => {
            try { type.GetMethod("TickFocus", flags).Invoke(player, null); }
            catch (Exception ex) { tickError = ex; }
        });
        Thread hit = new Thread(() => {
            try {
                using ((IDisposable)type.GetMethod("ClaimFocus", flags).Invoke(player, null)) {
                    power = (int)type.GetProperty("FocusPower", flags).GetValue(player, null);
                    type.GetMethod("ConsumeFocus", flags).Invoke(player, null);
                }
            } catch (Exception ex) { hitError = ex; }
        });
        tick.IsBackground = hit.IsBackground = true;
        bool claimed, waiting = false;
        lock (effects) {
            tick.Start();
            claimed = SpinWait.SpinUntil(() => (long)ready.GetValue(player) == 0L, 5000);
            if (claimed) {
                hit.Start();
                SpinWait.SpinUntil(() => !hit.IsAlive || (hit.ThreadState & ThreadState.WaitSleepJoin) != 0, 5000);
                waiting = hit.IsAlive && (hit.ThreadState & ThreadState.WaitSleepJoin) != 0;
            }
        }
        if (!tick.Join(5000) || (claimed && !hit.Join(5000))) return false;
        if (tickError != null) throw tickError;
        if (hitError != null) throw hitError;
        return claimed && waiting && power == 250;
    }
}
'@
Set-Field $archerAS2 'persistenceGate' (New-Object object)
Set-Field $archerAS2 '_health' ([uint32]100)
$skillsAS2 = [Activator]::CreateInstance((Find-Field $playerType '_skills').FieldType)
$skillsAS2.Add([uint16]11670,[Activator]::CreateInstance($progress,[object[]]@([uint16]11670,[uint16]0,[uint32]0)))
Set-Field $archerAS2 '_skills' $skillsAS2
$effectsAS2 = (Find-Field $playerType 'effectGate').GetValue($archerAS2)
$beginAS2.Invoke($archerAS2,[object[]]@(-1))
Check 'AS2 a hit during completion sees and consumes the claimed charge' ([FocusRaceAS2]::Run($archerAS2.PSObject.BaseObject,$effectsAS2,$readyAS2) -and
    $archerAS2._stateff1 -eq 0 -and (Wound-AS2) -eq 400)
$startAS2.Invoke($archerAS2,[object[]]@(250,60))
Check 'AS2 a miss releases the claim and two overlapping hits share no bonus' ((Wound-AS2) -eq 1000 -and
    [FocusRaceAS2]::TwoHits($archerAS2.PSObject.BaseObject,$strikeAS2,$woundRowAS2[[byte]0].PSObject.BaseObject) -and $archerAS2._stateff1 -eq 0)
$ownerAS2 = Find-Field $playerType 'focusOwner'
$expireAS2 = $playerType.GetMethod('ExpireFocus',$all)
$startAS2.Invoke($archerAS2,[object[]]@(250,60))
$claimAS2 = $playerType.GetMethod('ClaimFocus',$all).Invoke($archerAS2,$null)
try {
    $expireAS2.Invoke($archerAS2,$null)
    Check 'AS2 stale expiry preserves a refreshed claim' ([object]::ReferenceEquals($ownerAS2.GetValue($archerAS2),$claimAS2) -and $archerAS2._stateff1 -ne 0)
    $playerType.GetMethod('EndFocus',$all).Invoke($archerAS2,$null)
    Check 'AS2 ending focus revokes ownership before dispatch returns' ($null -eq $ownerAS2.GetValue($archerAS2) -and $archerAS2._stateff1 -eq 0)
} finally { $claimAS2.Dispose() }
$startAS2.Invoke($archerAS2,[object[]]@(250,-1))
$claimAS2 = $playerType.GetMethod('ClaimFocus',$all).Invoke($archerAS2,$null)
try {
    Check 'AS2 expired flag cannot be reserved before timer cleanup' ($archerAS2._stateff1 -ne 0 -and $null -eq $ownerAS2.GetValue($archerAS2))
} finally { $claimAS2.Dispose() }
Check 'AS2 expired flag gives base damage before timer cleanup' ((Wound-AS2) -eq 400)
$expireAS2.Invoke($archerAS2,$null)
Check 'AS2 expired focus is removed' ($archerAS2._stateff1 -eq 0 -and (Wound-AS2) -eq 400)
$startAS2.Invoke($archerAS2,[object[]]@(250,60))
$claimAS2 = $playerType.GetMethod('ClaimFocus',$all).Invoke($archerAS2,$null)
try {
    $timersAS2 = (Find-Field $playerType 'ActiveStat1').GetValue($archerAS2)
    $flagAS2 = $playerType.GetField('SpiritFocus',$all).GetValue($null)
    $timerAS2 = $timersAS2[$flagAS2]
    $timerAS2.RemoveAt = [DateTime]::Now.AddSeconds(-1)
    $timersAS2[$flagAS2] = $timerAS2
    Check 'AS2 deadline between reservation and hit cancels damage bonus' (
        [object]::ReferenceEquals($ownerAS2.GetValue($archerAS2),$claimAS2) -and
        $strikeAS2.Invoke($null,[object[]]@($archerAS2.PSObject.BaseObject,$null,$woundRowAS2[[byte]0])) -eq 400)
} finally { $claimAS2.Dispose(); $expireAS2.Invoke($archerAS2,$null) }
$existingAS2 = $focusRowAS2[[byte]3]
$intoneAS2 = Find-Field $existingAS2.GetType() 'NativeIntone'
$weaponAS2 = Find-Field $existingAS2.GetType() 'NativeWeaponSubtype'
$intoneAS2.SetValue($existingAS2,0)
$weaponAS2.SetValue($existingAS2,[uint32]0)
$weaponAS2.SetValue($woundRowAS2[[byte]1],[uint32]0)
$table73.GetMethod('AddKnifeRanks',$all).Invoke($null,$null)
Check 'AS2 loaded ranks receive native timing and weapon without replacing the rank' (
    [object]::ReferenceEquals($existingAS2,$focusRowAS2[[byte]3]) -and
    $intoneAS2.GetValue($existingAS2) -eq 5000 -and $weaponAS2.GetValue($existingAS2) -eq 613 -and
    $weaponAS2.GetValue($woundRowAS2[[byte]1]) -eq 613 -and $existingAS2.Duration -eq 120)
# Static NewGeneration reader evidence. This checks layout, not the rendered effect.
$stageAS = 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client'
$exeAS = Join-Path $stageAS 'Conquer.exe'
Check 'AS pinned NewGeneration client' ((Get-FileHash -LiteralPath $exeAS -Algorithm SHA256).Hash -eq '2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916')
$imageAS = [IO.File]::ReadAllBytes($exeAS)
# Pinned .text VA 401000, raw 400. Both calls pass a byte count and source to 7C535C.
function StatusReader-AS([int]$va,[int]$offset) {
    $p = $va - 0x400C00
    $imageAS[$p+1] -eq 24 -and $imageAS[$p+4] -eq $offset -and
        ($va + 14 + [BitConverter]::ToInt32($imageAS,($p+10))) -eq 0x7C535C
}
Check 'AS 10014 reads 24 flag bytes at 26' (StatusReader-AS 0x7C5501 26)
# 7C6B8F multiplies the index by 28, then dispatches on the type at +16.
Check 'AS 10017 type 25 reads 24 flag bytes at 20' (
    $imageAS[0x7C6B91-0x400C00] -eq 28 -and $imageAS[0x7C6B96-0x400C00] -eq 16 -and
    [BitConverter]::ToInt32($imageAS,(0x7C94AC-0x400C00+25*4)) -eq 0x7C71DF -and (StatusReader-AS 0x7C71E9 20))
# 7D3A60 indexes the target ID, 7D3E43 reads count and advances the cursor.
Check 'AS 1105 count byte and target stride plus conditional word reads' (
    $imageAS[0x7D3E46-0x400C00] -eq 19 -and $imageAS[0x7D3A63-0x400C00] -eq 20 -and
    $imageAS[0x7D3E4C-0x400C00] -eq 32 -and $imageAS[0x7D3D9F-0x400C00] -eq 44 -and $imageAS[0x7D3DA3-0x400C00] -eq 40)
$magicAS = Get-Content -Raw -LiteralPath (Join-Path $stageAS 'ini\MagicEffect.ini')
Check 'AS NewGeneration PathOfShadow and SpiritFocus status IDs' (
    $magicAS -match '(?m)^\[116200\]\s+(?:[^\[\r\n]*\r?\n)*?Status=145\r?$' -and
    $magicAS -match '(?m)^\[116700\]\s+(?:[^\[\r\n]*\r?\n)*?Status=28\r?$')
Check 'GW1 both gates silently ignore non-officers, refresh a stale choice and page a fallen gate by role (D30-GWSTATE)' (
    $npcFX12.Contains('if ((npcID == 6701 || npcID == 6702) && !GuildWar.CanMoveGate(user)) return;') -and
    $npcFX12 -match 'var answer = user\.TryNativeGate\(npcID, \(byte\)linkBack\);\s*if \(!user\.CanAcceptSessionInput\(\)\) return;' -and
    $npcFX12 -match 'if \(answer != GuildWar\.GateAnswer\.Refused\) return;\s*\}\s*string option = user\.GateOption\(npcID\);\s*if \(option == ""\)\s*NpcServices\.Page\(' -and
    $npcFX12 -match 'else if \(option == GuildWar\.RepairOption\)\s*NpcServices\.Page\([^;]+option, 3,' -and
    $npcFX12.Contains('NpcServices.Page(user, 7, GuildWar.RepairQuestion, "Pay and repair", 4, "Not now", 255);') -and
    $npcFX12 -match 'else if \(option != null\)\s*NpcServices\.Page\([^;]+option, 2,')
if ($failed) { "NATIVE_ITEMS=$($count - $failed)/$count"; exit 1 }
# Refresh between reservation and damage. Nest dispatches to force both completion orders.
foreach ($newFirstAS2 in $false,$true) {
    $startAS2.Invoke($archerAS2,[object[]]@(250,60))
    $oldAS2 = $playerType.GetMethod('ClaimFocus',$all).Invoke($archerAS2,$null)
    try {
        $startAS2.Invoke($archerAS2,[object[]]@(300,60))
        $consumeAS2 = $playerType.GetMethod('ConsumeFocus',$all)
        if ($newFirstAS2) {
            $newAS2 = $playerType.GetMethod('ClaimFocus',$all).Invoke($archerAS2,$null)
            try {
                Check 'AS2 refreshed attack uses its own rank' ($strikeAS2.Invoke($null,[object[]]@($archerAS2.PSObject.BaseObject,$null,$woundRowAS2[[byte]0])) -eq 1200)
                $consumeAS2.Invoke($archerAS2,$null)
            } finally { $newAS2.Dispose() }
        }
        Check "AS2 original reservation survives refresh, new first $newFirstAS2" ($strikeAS2.Invoke($null,[object[]]@($archerAS2.PSObject.BaseObject,$null,$woundRowAS2[[byte]0])) -eq 1000)
        $consumeAS2.Invoke($archerAS2,$null)
        Check 'AS2 original reservation spent once' ($strikeAS2.Invoke($null,[object[]]@($archerAS2.PSObject.BaseObject,$null,$woundRowAS2[[byte]0])) -eq 400)
    } finally { $oldAS2.Dispose() }
    $remainingAS2 = if ($newFirstAS2) { 400 } else { 1200 }
    Check "AS2 old hit cannot spend new charge, new first $newFirstAS2" ((Wound-AS2) -eq $remainingAS2)
    $playerType.GetMethod('EndFocus',$all).Invoke($archerAS2,$null)
}
$knifeCheckAS1 = $playerType.GetMethod('CheckShadowKnife',$all)
$archerAS2.Equipment.WeaponR = Item 7001 613019 0 $false $false $false
$playerType.GetMethod('StartPathOfShadow',$all).Invoke($archerAS2,[object[]]@([uint32]7001))
$knifeCheckAS1.Invoke($archerAS2,$null)
Check 'AS1 original right knife keeps the form' ($archerAS2._stateff3 -eq 131072)
$archerAS2.Equipment.WeaponR = Item 7003 613019 0 $false $false $false
$knifeCheckAS1.Invoke($archerAS2,$null)
Check 'AS1 identical replacement knife ends the form' ($archerAS2._stateff3 -eq 0)
$missingAS2 = [regex]::Match($handlerAS2,'(?s)if \(Target == null \|\| \(packet\.MagicType == 11660 && packet\.TargetId == 0\)\).*?return;').Value
$castAS2 = [regex]::Match($handlerAS2,'(?s)case 11660:.*?Targ T =').Value
Check 'AS2 missing Mortal Wound targets keep Focus' (
    $missingAS2 -match 'Your target is gone' -and $missingAS2 -notmatch 'ConsumeFocus')
Check 'AS2 low stamina, death and no-PK refuse before Focus is spent' (
    $castAS2 -match '(?s)if \(!Calculations\.Damage\.CanUseSkill\(spell, user\)\)\s*\{[^{}]*return;\s*\}\s*if \(RejectMortalWoundTarget\(user, Target\)\)\s*\{[^{}]*return;\s*\}\s*if \(!ValidTarget\(user, Target\)\)' -and
    $castAS2.Split([string[]]@('if (!ValidTarget'),[StringSplitOptions]::None)[0] -notmatch 'ConsumeFocus')
Check 'AS2 Mortal Wound spends Focus on launch rejection before taking the hit cost' (
    $castAS2 -match 'if \(!ValidTarget\(user, Target\)\)\s*\{[^{}]*caller5987\.ConsumeFocus\(\);\s*RefuseKnife\([^;]+;\s*return;\s*\}\s*if \(!Calculations\.Damage\.TakeCost\(spell, user\)\)')
# HW1: which left-hand items stay beside which right-hand weapon, and the one transaction that empties both hands.
[System.Reflection.MethodInfo]$handsFitMethodHW1 = $equipType.GetMethod('HandsFit', $all)
function Hands-HW1([uint32]$right, [uint32]$left, [bool]$skill = $false) { [bool]$handsFitMethodHW1.Invoke($null, [object[]]@($right, $left, $skill)) }
Check 'HW1 a two-hander stands alone' (-not (Hands-HW1 560085 410239) -and -not (Hands-HW1 560085 601239 $true) -and -not (Hands-HW1 560085 1050000) -and -not (Hands-HW1 500003 410239))
Check 'HW1 a shield beside a two-hander needs Perseverance and never a bow' (-not (Hands-HW1 560085 900109) -and (Hands-HW1 560085 900109 $true) -and -not (Hands-HW1 500003 900109 $true))
Check 'HW1 the allowed pairs stay' ((Hands-HW1 601239 410239) -and (Hands-HW1 410239 410239) -and (Hands-HW1 410239 900109) -and (Hands-HW1 613019 613019) -and (Hands-HW1 500003 1050000) -and (Hands-HW1 0 0) -and (Hands-HW1 560085 0))
Check 'HW1 an empty right hand cannot support arrows, a shield or a second weapon' (
    -not (Hands-HW1 0 1050000) -and -not (Hands-HW1 0 900109 $true) -and -not (Hands-HW1 0 410239))
Check 'HW1 arrows go only with a bow' (-not (Hands-HW1 410239 1050000) -and -not (Hands-HW1 613019 1050000))
$databaseHW1 = $game.GetType('Albetros.Game.Database', $true)
$moveHW1 = $game.GetType('Albetros.Game.Database+ItemPositionMove', $true)
$makeHW1 = $moveHW1.GetConstructors($all) | Where-Object { $_.GetParameters().Count -eq 4 }
$planHW1 = $databaseHW1.GetMethod('ValidItemPositionPlan', $all)
# Moves as 'uid:from:to'; 1 blade in 4, 2 blade in 5, 3 spear in the bag, 4 and more fill it.
function Plan-HW1([string]$moves, [int]$others = 0, [bool]$right = $true, [bool]$fullStores = $false) {
    $rows = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'
    if ($right) { $rows.Add(1, 4) }; $rows.Add(2, 5); $rows.Add(3, 0)
    for ($n = 0; $n -lt $others; $n++) { $rows.Add([uint32](4 + $n), 0) }
    if ($fullStores) {
        for ($store = 5000; $store -le 5006; $store++) {
            for ($i = 0; $i -lt 60; $i++) { $rows.Add([uint32]($store * 100 + $i), [uint16]$store) }
        }
    }
    $parts = $moves.Split(' '); $list = [Array]::CreateInstance($moveHW1, $parts.Count)
    for ($n = 0; $n -lt $parts.Count; $n++) {
        $v = $parts[$n].Split(':')
        $list.SetValue($makeHW1.Invoke([object[]]@([uint32]$v[0], [uint16]$v[1], [uint16]$v[2], $null)), $n)
    }
    [bool]$planHW1.Invoke($null, [object[]]@($rows.PSObject.BaseObject, $list.PSObject.BaseObject)) # New-Object wraps, reflection does not unwrap
}
Check 'HW1 taking off both hands needs two spaces and orphan recovery needs one' (
    (Plan-HW1 '1:4:0 2:5:0' 37) -and -not (Plan-HW1 '1:4:0 2:5:0' 38) -and (Plan-HW1 '2:5:0' 38 $false))
Check 'HW1 only a full bag allows direct left-hand storage' ((Plan-HW1 '2:5:5000' 39) -and
    -not (Plan-HW1 '2:5:5000' 38) -and -not (Plan-HW1 '1:4:5000' 39) -and -not (Plan-HW1 '2:5:5007' 39))
Check 'HW1 past jobs check space without moving gear before commit' (
    $playerAS1 -match '(?s)internal bool RestorePastJobs.{1,500}?InvalidPureSkills\(\).Contains\(Structures.Equipment.Perseverance\)\s+&&\s+!Equipment.PlanHistoryHands\(change\)\) return false;\s+return CommitNativeCurrency' -and
    $playerAS1 -match '(?s)private void PublishClassChange.{1,800}?Skills.Remove\(id\);.{1,300}?Equipment.PublishHistoryHands\(classChange.HandMoves\);' -and
    [regex]::Matches($playerAS1,'Equipment\.SeparateNativeHands\(true\)').Count -eq 0)
Check 'HW1 one transaction takes both one-handers off' ((Plan-HW1 '3:0:4 1:4:0 2:5:0') -and (Plan-HW1 '3:0:4 1:4:0 2:5:0' 38) -and (Plan-HW1 '3:0:4 2:5:0' 0 $false))
Check 'HW1 a full bag and a half plan are refused' (-not (Plan-HW1 '3:0:4 1:4:0 2:5:0' 39) -and -not (Plan-HW1 '3:0:4 2:5:0') -and -not (Plan-HW1 '3:0:5 2:5:0 1:4:0') -and (Plan-HW1 '3:0:4 1:4:0' 39))
# DR1: a thing that falls from the body is taken off with its slot and then removed; the left hand goes with the right one.
$deleteDR1 = $moveHW1.GetConstructors($all) | Where-Object { $_.GetParameters().Count -eq 1 }
function Plan-DR1([uint16]$from, [int]$leftTo, [int]$bag, [uint16]$leftFrom = 5) {
    $rows = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'
    $rows.Add(1, $from); $rows.Add(2, $leftFrom)
    for ($n = 0; $n -lt $bag; $n++) { $rows.Add([uint32](10 + $n), 0) }
    $thing = Item 1 613019 0 $false $false $false
    $place = $itemType.GetMember('Location', $all)[0]
    if ($place -is [Reflection.PropertyInfo]) { $place.SetValue($thing, $from, $null) } else { $place.SetValue($thing, $from) }
    $list = [Array]::CreateInstance($moveHW1, $(if ($leftTo -lt 0) { 1 } else { 2 }))
    $list.SetValue($deleteDR1.Invoke([object[]]@($thing.PSObject.BaseObject)), 0)
    if ($leftTo -ge 0) { $list.SetValue($makeHW1.Invoke([object[]]@([uint32]2, $leftFrom, [uint16]$leftTo, $null)), 1) }
    [bool]$planHW1.Invoke($null, [object[]]@($rows.PSObject.BaseObject, $list.PSObject.BaseObject))
}
Check 'DR1 one worn thing falls alone' ((Plan-DR1 1 -1 40) -and (Plan-DR1 5 -1 40 4))
Check 'DR1 the left hand goes to the bag with the fallen right weapon' ((Plan-DR1 4 0 0) -and (Plan-DR1 4 0 39) -and -not (Plan-DR1 4 0 40))
Check 'DR1 a full bag sends the left hand to storage, never otherwise' ((Plan-DR1 4 5000 40) -and -not (Plan-DR1 4 5000 39) -and -not (Plan-DR1 4 5007 40))
Check 'DR1 no other thing leaves the body with a fallen one' (-not (Plan-DR1 1 0 0) -and -not (Plan-DR1 4 0 0 6) -and -not (Plan-DR1 4 25 0))
Check 'DR1 the client hears taken off with the slot, then removed, after the commit' (
    $playerAS1 -match '(?s)if \(result != Database\.ItemMoveResult\.Committed\) return;.{1,500}?if \(loc != 0\) Send\(new ItemPacket \{ Id = item\.UniqueID, Action = ItemAction\.Unequip, Data1Low = loc \}\);\s*Send\(new ItemPacket \{ Id = item\.UniqueID, Action = ItemAction\.Remove \}\);\s*if \(left != null\)')
Check 'DR1 without room for the left hand the right weapon stays, and the Confiscator takes another thing' (
    $playerAS1.Contains('if (Inventory.Count >= 40 && (storage = Warehouses.FirstFreePosition()) == 0) return null;') -and
    $playerAS1 -match '(?s)GetItemBySlot\(ItemLocation\.WeaponL\) != null && Inventory\.Count >= 40 && Warehouses\.FirstFreePosition\(\) == 0\)\s*worn = worn\.Where\(i => i\.Location != \(ushort\)ItemLocation\.WeaponR\)\.ToArray\(\);\s*if \(worn\.Length == 0\) return false;')
$worldDR1 = [Activator]::CreateInstance($worldSK11, $true)
foreach ($kindDR1 in 6, 3) {
    [byte[]]$oldDR1 = New-Object byte[] 92
    [BitConverter]::GetBytes([uint16]84).CopyTo($oldDR1, 0); [BitConverter]::GetBytes([uint16]1009).CopyTo($oldDR1, 2)
    [BitConverter]::GetBytes([uint32]77).CopyTo($oldDR1, 4); [BitConverter]::GetBytes([uint32]$kindDR1).CopyTo($oldDR1, 12)
    if ($kindDR1 -eq 6) { [BitConverter]::GetBytes([uint32]4).CopyTo($oldDR1, 8) }
    [byte[]]$sentDR1 = $boothReply.Invoke($null, [object[]]@($oldDR1, [uint32]5))
    [void]$worldSK11.GetMethod('Apply', $all).Invoke($worldDR1, [object[]](, $sentDR1))
}
Check 'DR1 bot: it notes the slot and the order once' ($worldSK11.GetMethod('Gone', $all).Invoke($worldDR1, $null) -eq "off 77 slot=4`ngone 77`n" -and
    $worldSK11.GetMethod('Gone', $all).Invoke($worldDR1, $null) -eq '')
$botDR1 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Bot/BotStart.cs')
Check 'DR1 bot: it leaves what lay there before and keeps only the thing with the right number' (
    $botDR1.Contains('if(old.Contains(g.Groups[1].Value) || !open.Any(row=>row[1]==g.Groups[2].Value) ||') -and
    $botDR1.Contains('take(1,label+": killer",lying,lost,BotDropMap(false));') -and
    $botDR1.Contains('take(0,label+": testbot1",lying,new[]{row},BotDropMap(inJail));'))
Check 'DR1 bot checks the sender and exact drop before pickup even for new lookalikes' (
    $botDR1.Contains('SELECT e.ItemUID FROM GroundItemEscrow e JOIN accounts a ON a.UID=e.SourceUID') -and
    $botDR1.Contains('e.MapID=@map AND e.X=@x AND e.Y=@y AND e.ExpiresTicks>@now') -and
    $botDR1.Contains('tile.Length!=1 || tile[0].Value!=g.Value') -and
    $botDR1 -match 'string uid=receipt\(1-who,g,map\);\s*if\(!open.Any\(row=>row\[0\]==uid && row\[1\]==g.Groups\[2\].Value\)\) continue;\s*if\(!act\(who,step\+": pick up"' -and
    $botDR1.Contains('rows(view).TryGetValue(uid,out picked)') -and
    $botDR1.Contains('rows(back).TryGetValue(row[0],out returned)') -and
    $botDR1.Contains('returned[1]==row[1] && returned[2]=="0" && !rows(senderView).ContainsKey(row[0]) && saved(returnedBag)==returnedBag'))
$dressDR1 = if ($botDR1 -match 'DeathDress=\{(.*)\};') { @([regex]::Matches($Matches[1], '\{(\d+),(\d+)\}')) } else { @() }
$fixturesDR1 = if ($botDR1 -match 'const string Fixtures="([\d,]+)"') { $Matches[1].Split(',') } else { @() }
Check 'DR1 bot: hat, necklace, armor, ring and boots fit their slots and are cleaned up' ((@($dressDR1 | ForEach-Object { $_.Groups[1].Value }) -join ',') -eq '1,2,3,6,8' -and
    @($dressDR1 | Where-Object { -not (Fits ([uint32]$_.Groups[2].Value) $_.Groups[1].Value 'Archer') -or $fixturesDR1 -notcontains $_.Groups[2].Value }).Count -eq 0)
# CF1: the Confiscator. Canyon CharacterBattle.cs 1945, ItemManager.cs 134 to 503; message 1034 and the answers of 1009 as the 5987 client reads them.
$cf1 = $game.GetType('Albetros.Game.Confiscator', $true); $keptTypeCF1 = $game.GetType('Albetros.Game.Database+Detention', $true)
function New-KeptCF1([uint32]$item = 2, [uint32]$at = 1000) {
    $d = [Activator]::CreateInstance($keptTypeCF1, $true)
    foreach ($pair in @('Id', [uint32]9), @('Item', $item), @('Loser', [uint32]101), @('Hunter', [uint32]102), @('Price', [uint32]300), @('At', $at), @('LoserName', 'Alice'), @('HunterName', 'Bob')) { $keptTypeCF1.GetField($pair[0], $all).SetValue($d, $pair[1]) }
    $d
}
$thingsCF1 = $cf1.GetMethod('Things', $all)
Check 'CF1 red loses one thing half of the time, black one, two or three' ((@(@(29,$true), @(30,$true), @(99,$false), @(100,$false), @(299,$false), @(300,$false), @(999,$false), @(1000,$false) | ForEach-Object { $thingsCF1.Invoke($null, [object[]]@([int]$_[0], [bool]$_[1])) }) -join ',') -eq '0,1,0,1,1,2,2,3')
$priceCF1 = $cf1.GetMethods($all) | Where-Object { $_.Name -eq 'Price' -and $_.GetParameters().Count -eq 6 }
function Price-CF1([uint32]$type, [int]$plus, [int]$one, [int]$two, [int]$soul = 0, [int]$refined = 0) { $priceCF1.Invoke($null, [object[]]@($type, $plus, $one, $two, $soul, $refined)) }
Check 'CF1 prices of GetDetainPrice' ((Price-CF1 410005 0 0 0) -eq 50 -and (Price-CF1 410009 9 13 13) -eq 6800 -and (Price-CF1 410005 3 255 0) -eq 125 -and
    (Price-CF1 113005 12 13 0) -eq 8550 -and (Price-CF1 113005 0 13 13) -eq 800 -and (Price-CF1 113005 0 0 0 7 5) -eq 7050)
$daysCF1 = $cf1.GetMethod('DaysOver', $all)
Check 'CF1 the window counts seven days and then says expired' ((@(0, 1, 86400, 86401, 604799, 604800, 9000000 | ForEach-Object { $daysCF1.Invoke($null, [object[]]@([uint32]1000, [uint32](1000 + $_))) }) -join ',') -eq '0,1,1,2,7,8,8')
$refuseCF1 = $cf1.GetMethod('Refusal', $all)
function Allowed-CF1([uint32]$user, [bool]$redeem, [uint32]$item, [int]$bag, [uint32]$cps, [uint32]$now, [bool]$found = $true, [bool]$bound = $false) {
    $null -eq $refuseCF1.Invoke($null, [object[]]@((New-KeptCF1 $item).PSObject.BaseObject, $user, $redeem, $found, $bound, $bag, $cps, $now))
}
Check 'CF1 the loser redeems for the price within seven days with a free place' ((Allowed-CF1 101 $true 2 39 300 605799) -and -not (Allowed-CF1 101 $true 2 39 299 2000) -and
    -not (Allowed-CF1 101 $true 2 40 300 2000) -and -not (Allowed-CF1 101 $true 2 0 300 605800) -and -not (Allowed-CF1 101 $true 0 0 300 2000) -and -not (Allowed-CF1 102 $true 2 0 300 2000))
Check 'CF1 the hunter claims the thing after seven days or the CPs at once' ((Allowed-CF1 102 $false 2 39 0 605800) -and (Allowed-CF1 102 $false 0 39 0 2000) -and
    -not (Allowed-CF1 102 $false 2 0 0 605799) -and -not (Allowed-CF1 102 $false 0 40 0 2000) -and -not (Allowed-CF1 101 $false 2 0 0 605800) -and
    -not (Allowed-CF1 102 $false 2 0 0 605800 $false) -and -not (Allowed-CF1 102 $false 2 0 0 605800 $true $true))
$frameCF1 = $cf1.GetMethod('Frame', $all); $thingCF1 = Item 2 410009 9 $true $false $false
[byte[]]$lostCF1 = $frameCF1.Invoke($null, [object[]]@((New-KeptCF1).PSObject.BaseObject, $thingCF1.PSObject.BaseObject, $false, [uint32]2000))
[byte[]]$paidCF1 = $frameCF1.Invoke($null, [object[]]@((New-KeptCF1 0).PSObject.BaseObject, $null, $true, [uint32]2000))
function Word-CF1([byte[]]$f, [int]$at) { [BitConverter]::ToUInt32($f, $at) }
Check 'CF1 message 1034 has the fields where the client reads them' ($lostCF1.Length -eq 120 -and [BitConverter]::ToUInt16($lostCF1, 0) -eq 112 -and [BitConverter]::ToUInt16($lostCF1, 2) -eq 1034 -and
    (Word-CF1 $lostCF1 4) -eq 9 -and (Word-CF1 $lostCF1 8) -eq 2 -and (Word-CF1 $lostCF1 12) -eq 410009 -and $lostCF1[20] -eq 0 -and $lostCF1[37] -eq 9 -and $lostCF1[39] -eq 1 -and
    (Word-CF1 $lostCF1 56) -eq 101 -and [Text.Encoding]::ASCII.GetString($lostCF1, 60, 6) -eq "Alice`0" -and (Word-CF1 $lostCF1 76) -eq 102 -and [Text.Encoding]::ASCII.GetString($lostCF1, 80, 4) -eq "Bob`0" -and
    (Word-CF1 $lostCF1 100) -eq 0 -and (Word-CF1 $lostCF1 104) -eq 300 -and (Word-CF1 $lostCF1 108) -eq 1)
Check 'CF1 paid CPs are an entry without a thing' ($paidCF1[20] -eq 2 -and (Word-CF1 $paidCF1 12) -eq 0 -and (Word-CF1 $paidCF1 100) -eq 300)
[byte[]]$oldCF1 = New-Object byte[] 92
[BitConverter]::GetBytes([uint16]84).CopyTo($oldCF1, 0); [BitConverter]::GetBytes([uint16]1009).CopyTo($oldCF1, 2); [BitConverter]::GetBytes([uint32]9).CopyTo($oldCF1, 4)
[BitConverter]::GetBytes([uint32]101).CopyTo($oldCF1, 8); [BitConverter]::GetBytes([uint32]32).CopyTo($oldCF1, 12); [BitConverter]::GetBytes([uint32]300).CopyTo($oldCF1, 20)
[byte[]]$sentCF1 = $boothReply.Invoke($null, [object[]]@($oldCF1, [uint32]5))
Check 'CF1 the hunter hears of the CPs at 28' ((Word-CF1 $sentCF1 8) -eq 9 -and (Word-CF1 $sentCF1 12) -eq 101 -and [BitConverter]::ToUInt16($sentCF1, 16) -eq 32 -and (Word-CF1 $sentCF1 28) -eq 300)
$worldCF1 = [Activator]::CreateInstance($worldSK11, $true)
foreach ($messageCF1 in 0, 1) { [byte[]]$oneCF1 = if ($messageCF1) { $sentCF1 } else { $lostCF1 }; [void]$worldSK11.GetMethod('Apply', $all).Invoke($worldCF1, [object[]](, $oneCF1)) }
Check 'CF1 bot: it reads the entry and sees it turn into CPs' ($worldSK11.GetMethod('Detained', $all).Invoke($worldCF1, $null) -eq "detained 9 mode=2 item=2 type=410009 loser=101 hunter=102 pay=300 price=300 days=1`n")
# The database side against FakeDb: its owner has thing 2 in the left hand and thing 3 in the other set.
$placeCF1 = $itemType.GetMember('Location', $all)[0]
if ($placeCF1 -is [Reflection.PropertyInfo]) { $placeCF1.SetValue($thingCF1, [uint16]5, $null) } else { $placeCF1.SetValue($thingCF1, [uint16]5) }
$movesCF1 = [Array]::CreateInstance($moveHW1, 1); $movesCF1.SetValue($deleteDR1.Invoke([object[]]@($thingCF1.PSObject.BaseObject)), 0)
$dbCF1 = New-Object FakeDb; $dbCF1.RejectRead = 'Position<>250'; $keptCF1 = New-KeptCF1
[void]$dbType.GetMethod('WriteItemPositions', $all).Invoke($null, [object[]]@($dbCF1.CreateCommand(), [uint32]101, $movesCF1.PSObject.BaseObject, ([Func[bool]] { $true }), $null, $keptCF1.PSObject.BaseObject))
Check 'CF1 the thing keeps its row and its owner and goes to position 250 with one entry' (@($dbCF1.Log | Where-Object { $_ -match '^UPDATE Items SET Position=250 WHERE Owner=@owner AND UID=@uid AND Position=@from' }).Count -eq 1 -and
    @($dbCF1.Log | Where-Object { $_ -match '^INSERT INTO DetainedItem' }).Count -eq 1 -and @($dbCF1.Log | Where-Object { $_ -match '^DELETE|Owner=0' }).Count -eq 0)
function Settle-CF1([bool]$redeem, [uint32]$item, [uint32]$user, [int]$bag) {
    $db = New-Object FakeDb
    try { [void]$dbType.GetMethod('SettleDetention', $all).Invoke($null, [object[]]@($db.CreateCommand(), (New-KeptCF1 $item).PSObject.BaseObject, $redeem, $user, $bag)) } catch { return 'refused' }
    @($db.Log | Where-Object { $_ -match '^(UPDATE|DELETE)' } | ForEach-Object { $_ -replace '^(UPDATE \w+ SET \w+|DELETE FROM \w+).*', '$1' }) -join '+'
}
Check 'CF1 redeem, claim of the thing and claim of the CPs change every row once' ((Settle-CF1 $true 2 101 1) -eq 'UPDATE DetainedItem SET ItemUID+UPDATE Items SET Owner' -and
    (Settle-CF1 $false 2 102 1) -eq 'DELETE FROM DetainedItem+UPDATE Items SET Owner' -and (Settle-CF1 $false 0 102 40) -eq 'DELETE FROM DetainedItem')
Check 'CF1 another player, a changed bag and a second redeem are refused' ((Settle-CF1 $true 2 102 1) -eq 'refused' -and (Settle-CF1 $false 2 101 1) -eq 'refused' -and (Settle-CF1 $true 2 101 7) -eq 'refused' -and (Settle-CF1 $true 0 101 1) -eq 'refused')
$rowsCF1 = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'; $rowsCF1.Add(2, 250); $rowsCF1.Add(3, 0); $rowsCF1.Add(4, 250)
Check 'CF1 a player with detained things can log in' ($dbType.GetMethod('ValidLoadedItemPositions', $all).Invoke($null, [object[]](, $rowsCF1.PSObject.BaseObject)))
Check 'CF1 the launcher and every table script know the new table' (@('../src/ClassicEvolution.NativeBaseline/Launcher/Program.Native5987.cs', 'Add-GroundItems.ps1', 'Add-ClanTables.ps1', 'Add-DetainedItems.ps1' | Where-Object {
    (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot $_)) -notmatch "NOT IN \('grounditemescrow','clan','clanmember','clanrelation','detaineditem'\)" }).Count -eq 0)
Check 'CF1 only a player detains, and never on PK, guild, clan or prison maps' ($playerAS1 -match '(?s)MapTypeFlags\.PrisonMap\) \|\| !\(killer is Player\)\) return;.{1,300}?if \(Confiscator\.Ready\)\s*\{\s*if \(mp\.ContainsFlag\(MapTypeFlags\.PkField\) \|\| mp\.ContainsFlag\(MapTypeFlags\.Family\)\) return;.{1,400}?TryDetain\(\(Player\)killer\)\) return;\s*return;')
# AS3: KineticSpark, BladeFlurry and DaggerStorm. Canyon MagicDataProcessing 1090, 1967, 4234-4390, MapTrap.cs, cq_traptype 1058.
$sparkAS3 = $attackV1.GetMethod('SparkDamage',$all)
Check 'AS3 each further target takes 20 percent less, never below 20' ((@(0..5 | ForEach-Object { $sparkAS3.Invoke($null,[object[]]@(1000,[int]$_)) }) -join ',') -eq '1000,800,600,400,200,200')
$flurryAS3 = $r73[[uint16]11610][[byte]0]
$onPlayersAS3 = $flurryAS3.GetType().GetMethod('AgainstPlayers',$all).Invoke($flurryAS3,$null)
Check 'AS3 BladeFlurry has 300 percent on monsters and 200 on players' ($flurryAS3.PowerPercent -eq 3 -and $onPlayersAS3.PowerPercent -eq 2 -and $flurryAS3.Duration -eq 45)
function Wire-AS3($effect) {
    [byte[]]$legacy = ($useAS1.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' }).Invoke($null,[object[]]@($effect.PSObject.BaseObject))
    , [byte[]]$useAS1.GetMethod('EncodeNative',$all).Invoke($null,[object[]](,$legacy))
}
foreach ($onAS3 in $true,$false) {
    $wireAS3 = Wire-AS3 ($attackV1.GetMethod('KineticSparkEffect',$all).Invoke($null,[object[]]@([uint32]10000048,[uint16]300,[uint16]278,[uint16]4,$onAS3)))
    Check "AS3 KineticSpark on $onAS3 names the caster and its value" ($wireAS3[19] -eq 1 -and [BitConverter]::ToUInt16($wireAS3,12) -eq 11590 -and [BitConverter]::ToUInt16($wireAS3,14) -eq 4 -and
        [BitConverter]::ToUInt32($wireAS3,20) -eq 10000048 -and [BitConverter]::ToUInt32($wireAS3,24) -eq [int]$onAS3)
}
$wireAS3 = Wire-AS3 ($attackV1.GetMethod('DaggerStormEffect',$all).Invoke($null,[object[]]@([uint32]10000048,[uint16]2)))
Check 'AS3 DaggerStorm has no target and carries the uid of the caster' ($wireAS3[19] -eq 0 -and [BitConverter]::ToUInt16($wireAS3,12) -eq 11600 -and [BitConverter]::ToUInt32($wireAS3,8) -eq 10000048)
$constAS3 = 'StormLook','StormPause','StormTimes','StormReach' | ForEach-Object { $attackV1.GetField($_,$all).GetRawConstantValue() }
Check 'AS3 the trap 1058 hits twice in four seconds within six steps' (($constAS3 -join ',') -eq '50,2000,2,6')
# The storm on the ground: 11 to show it, 12 to take it away, as the receiver at 0x7B54D9 reads them.
$trapAS3 = New-Raw $game.GetType('Albetros.Game.GroundItem',$true)
Set-Field $trapAS3 '_uid' ([uint32]900001)
Set-Field $trapAS3 'TrapLook' ([uint32]50)
Set-Field $trapAS3 '_location' ([Activator]::CreateInstance((Find-Field $trapAS3.GetType() '_location').FieldType,[object[]]@(439,384)))
$groundAS3 = $game.GetType('Albetros.Game.Packet.GroundItem',$true)
foreach ($modeAS3 in @(1,11),@(2,12)) {
    $sentAS3 = $groundAS3.GetMethod('Create',$all).Invoke($null,[object[]]@($trapAS3.PSObject.BaseObject,[uint16]$modeAS3[0]))
    [byte[]]$oldAS3 = ($groundAS3.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' -and $_.ReturnType -eq [byte[]] }).Invoke($null,[object[]]@($sentAS3))
    [byte[]]$newAS3 = $groundAS3.GetMethod('EncodeNative',$all).Invoke($null,[object[]]@($oldAS3,[uint32]55))
    Check "AS3 the storm is sent with action $($modeAS3[1])" ($newAS3.Length -eq 40 -and $newAS3[22] -eq $modeAS3[1] -and [BitConverter]::ToUInt32($newAS3,8) -eq 900001 -and
        [BitConverter]::ToUInt32($newAS3,12) -eq 50 -and [BitConverter]::ToUInt16($newAS3,16) -eq 439 -and [BitConverter]::ToUInt16($newAS3,18) -eq 384)
}
function Bytes-AS3([int]$va,[int]$count) { ($imageAS[($va-0x400C00)..($va-0x400C00+$count-1)] | ForEach-Object { $_.ToString('X2') }) -join ' ' }
function Call-AS3([int]$va) { $va + 5 + [BitConverter]::ToInt32($imageAS,($va-0x400C00+1)) }
Check 'AS3 the 5987 client dispatches the trap actions 10, 11 and 12' ((Bytes-AS3 0x7B54DD 3) -eq '83 F9 0A' -and (Bytes-AS3 0x7B57C7 12) -eq '83 E9 0B 0F 84 96 00 00 00 49 74 58')
Check 'AS3 action 11 lays the same trap as 10 from type, uid, x and y' ((Bytes-AS3 0x7B587A 8) -eq '0F B7 70 10 0F B7 78 12' -and (Bytes-AS3 0x7B588D 10) -eq '57 56 FF 72 08 8B C8 FF 72 0C' -and
    (Call-AS3 0x7B5897) -eq 0x7DED7D -and (Call-AS3 0x7B57BD) -eq 0x7DED7D)
$itemsAS3 = Get-Content -Raw -LiteralPath (Join-Path $stageAS 'ini\MapMagicItem.ini')
Check 'AS3 look 50 is the rain of daggers' ($itemsAS3 -match '(?m)^\[Type50\]\s+Start=Ia_Cir\.TME')
# The 45 seconds: over only when they are over, and the form stays.
Set-Field $archerAS2 'flurryEnds' ([DateTime]::UtcNow.AddMinutes(1).Ticks)
$archerAS2._stateff3 = 393216
$tickAS3 = $playerType.GetMethod('TickBladeFlurry',$all)
$tickAS3.Invoke($archerAS2,$null)
Check 'AS3 BladeFlurry goes on until its time is over' ($archerAS2._stateff3 -eq 393216)
Set-Field $archerAS2 'flurryEnds' ([long]1)
$tickAS3.Invoke($archerAS2,$null)
Check 'AS3 BladeFlurry ends alone' ($archerAS2._stateff3 -eq 131072 -and $archerAS2.CycloneEnded -ne 0)
$archerAS2._stateff3 = 0
Check 'AS3 no new XP circle while BladeFlurry works' ($playerAS1 -match 'if \(Alive && !ContainsFlag1\(Effect1\.StartXp\) && !ContainsFlag3\(Effect3\.BladeFlurry\)\)' -and
    $handlerAS2 -match 'else if \(!role\.ContainsFlag3\(Effect3\.BladeFlurry\)\)[^\r\n]*\s+role\.XP\+\+;')
Check 'AS3 only a throw of the server fragments, a click turns it on or off' ($handlerAS2 -match 'MagicType == 11590 && !plainAttack\) \{ ToggleKineticSpark\(caller5987\); return; \}' -and
    $handlerAS2 -match '(?s)if \(SparkFires\(attacker\)\)\s*\{.{0,400}?ProcessMagicAttack\(packet, user, true, 613\);\s*return;')
$botAS3 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Bot/BotStart.cs')
Check 'JL3 the bot has the mana for Revive before the cast and gets its attributes back' (
    $botAS3 -match '(?s)static void BotWarJail\(.*?"/job 135".*?"/spi 40".*?"/heal".*?water\[7\]>=1000.*?"skill 1100 "\+victim.*?finally.*?"/job "\+job.*?names\[i\]\+first\[i\].*?SequenceEqual\(first\.Take\(5\)\).*?kill\("JL3 second"\)')
$skillsAS3 = if ($botAS3 -match'(?s)static void BotKnifeTargets\(.*?\r?\n    \}') { $Matches[0] } else { '' }
Check 'AS3 the bot tries all six knife skills on a monster and on a player' (@('11660,null','11650,null','"skill 11670"','11610,\(\)','11600,\(\)','"skill 11590"' | Where-Object { $skillsAS3 -notmatch $_ }).Count -eq 0 -and
    $skillsAS3 -match 'all\(" on a monster"' -and $skillsAS3 -match 'all\(" on a player"')
Check 'AS3 the bot does the same after rebirth and takes it back' ([regex]::Matches($botAS3,'BotKnifeTargets\(players,').Count -eq 2 -and
    $botAS3 -match 'SET Reborns=2 WHERE UID=@owner' -and $botAS3 -match 'SET Reborns=@reborns WHERE UID=@owner')
$infoAS3 = $game.GetType('Albetros.Game.Packet.PlayerInfoPacket',$true)
$stringsAS3 = $infoAS3.GetField('StringPacker',$all).FieldType
$meAS3 = [Activator]::CreateInstance($infoAS3).PSObject.BaseObject
$namesAS3 = [Activator]::CreateInstance($stringsAS3).PSObject.BaseObject
foreach ($textAS3 in 'TestBot1','','None') { [void]$stringsAS3.GetMethod('AddString',[type[]]@([string])).Invoke($namesAS3,[object[]]@($textAS3)) }
$infoAS3.GetField('StringPacker',$all).SetValue($meAS3,$namesAS3)
$infoAS3.GetField('Metempsychosis',$all).SetValue($meAS3,[byte]2)
[byte[]]$loginAS3 = $infoAS3.GetMethod('EncodeNative',$all).Invoke($null,[object[]]@($meAS3.PSObject.BaseObject,[uint32]100))
$seenAS3 = [Activator]::CreateInstance($worldSK11,$true)
[void]$worldSK11.GetMethod('Apply',$all).Invoke($seenAS3,[object[]](,$loginAS3))
Check 'AS3 the bot reads two rebirths from the login' ($worldSK11.GetMethod('Names',$all).Invoke($seenAS3,$null) -match '(?m)^pk .* life=100 reborn=2$')
# SV1: a script that does its work and then stays open stands in for Client-Address.ps1. Windows is asked for nothing.
$folderSV1 = [string](Join-Path ([IO.Path]::GetTempPath()) ('ce-ask-' + [Guid]::NewGuid().ToString('N'))); [void][IO.Directory]::CreateDirectory($folderSV1)
$askSV1 = $program1.GetMethod('AskWindows', $all); $hashSV1 = $program1.GetMethod('FileHash', $all)
function Ask-SV1([string]$name, [string]$text, [int]$limit, [Func[bool]]$there, $stop = [Threading.CancellationToken]::None, [string]$hash = '', [switch]$missing) {
    $file = "$folderSV1\$name.ps1"; [IO.File]::WriteAllText($file, $text)
    if (-not $hash) { $hash = [string]$hashSV1.Invoke($null, [object[]]@($file)) }
    $info = New-Object Diagnostics.ProcessStartInfo "$PSHOME\powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File `"$file`"" -Property @{ UseShellExecute = $false; CreateNoWindow = $true }
    $time = [Diagnostics.Stopwatch]::StartNew()
    if ($missing) { $info.FileName = "$folderSV1\missing.exe" }
    $call = [object[]]@($info.PSObject.BaseObject, $file, $hash, $there, $limit, $stop.PSObject.BaseObject, $null)
    try { $answer = [string]$askSV1.Invoke($null, $call) } catch { $answer = $_.Exception.GetBaseException().GetType().Name }
    [pscustomobject]@{ Answer = $answer; Time = $time.ElapsedMilliseconds; File = $file; Failure = $call[6] }
}
function Free-SV1([string]$file) { try { [IO.File]::Open($file, 'Open', 'ReadWrite', 'None').Dispose(); $true } catch { $false } }
function Freed-SV1([string]$file) { for ($i = 0; $i -lt 40; $i++) { if (Free-SV1 $file) { return $true }; Start-Sleep -Milliseconds 250 }; $false }
$sleepSV1 = '[IO.File]::WriteAllText("$PSCommandPath.pid", "$PID"); Start-Sleep 90'
try {
    $yes1 = $program1.GetMethod('AddressCommand',$all).Invoke($null,[object[]]@('sample.ps1','sample'))
    $nativeYES1 = $yes1.FileName
    if ([Environment]::Is64BitOperatingSystem -and ![Environment]::Is64BitProcess) { $nativeYES1 = $nativeYES1 -replace '\\System32\\','\Sysnative\' }
    Check 'YES1 both elevation paths resolve for Windows' ($yes1.Verb -eq 'runas' -and $yes1.UseShellExecute -and
        $yes1.WorkingDirectory -eq [Environment]::SystemDirectory -and $yes1.FileName -eq "$([Environment]::SystemDirectory)\WindowsPowerShell\v1.0\powershell.exe" -and
        $yes1.FileName -notmatch 'Sysnative' -and [IO.File]::Exists($nativeYES1))
    $failedYES1 = Ask-SV1 'missing' 'exit 0' 5000 { $false } -missing
    Check 'YES1 missing program preserves the Windows error without elevation' ($failedYES1.Answer -eq 'False' -and $failedYES1.Failure -match '^Win32Exception [23]: .+' -and !$failedYES1.Failure.Contains($folderSV1))
    $doneSV1 = Ask-SV1 'done' $sleepSV1 60000 { (Test-Path "$folderSV1\done.ps1.pid") -and (Get-Item "$folderSV1\done.ps1.pid").Length -gt 0 }
    $idSV1 = [int][IO.File]::ReadAllText("$folderSV1\done.ps1.pid")
    Check 'SV1 the start goes on when the address is there, although the script stays open' ($doneSV1.Answer -eq 'True' -and $doneSV1.Time -lt 50000 -and (Get-Process -Id $idSV1 -ErrorAction SilentlyContinue))
    Check 'SV1 nobody can change the script while it is open' (-not (Free-SV1 $doneSV1.File))
    Stop-Process -Id $idSV1 -Force; Remove-Item -LiteralPath "$folderSV1\done.ps1.pid"
    Check 'SV1 the script is free when it has ended' (Freed-SV1 $doneSV1.File)
    $lateSV1 = Ask-SV1 'late' $sleepSV1 3000 { $false }
    Check 'SV1 timeout ends the wait but protects the running script' ($lateSV1.Answer -eq 'False' -and $lateSV1.Time -ge 2900 -and $lateSV1.Time -lt 20000 -and (-not (Free-SV1 $lateSV1.File)))
    $lateIdSV1 = [int][IO.File]::ReadAllText("$folderSV1\late.ps1.pid")
    Check 'SV1 a hung helper exits and releases the script within the cleanup budget' ((Freed-SV1 $lateSV1.File) -and -not (Get-Process -Id $lateIdSV1 -ErrorAction SilentlyContinue))
    Remove-Item -LiteralPath "$folderSV1\late.ps1.pid"
    $noSV1 = Ask-SV1 'no' 'exit 1' 60000 { $false }
    Check 'SV1 a No of Windows is told at once, not at the limit' ($noSV1.Answer -eq 'False' -and $noSV1.Time -lt 50000)
    $stopSV1 = New-Object Threading.CancellationTokenSource; $stopSV1.CancelAfter(1000)
    $leftSV1 = Ask-SV1 'left' $sleepSV1 5000 { $false } $stopSV1.Token
    Check 'SV1 closing the window ends the wait' ($leftSV1.Answer -eq 'OperationCanceledException' -and $leftSV1.Time -lt 4900)
    $wrongSV1 = Ask-SV1 'wrong' $sleepSV1 5000 { $true } ([Threading.CancellationToken]::None) 'AA'
    Check 'SV1 a changed script is never started' ($wrongSV1.Answer -eq 'InvalidOperationException' -and (Free-SV1 $wrongSV1.File) -and -not (Test-Path "$folderSV1\wrong.ps1.pid"))
} finally {
    foreach ($fileSV1 in @(Get-ChildItem -LiteralPath $folderSV1 -Filter '*.pid')) { Stop-Process -Id ([int][IO.File]::ReadAllText($fileSV1.FullName)) -Force -ErrorAction SilentlyContinue }
    foreach ($fileSV1 in @(Get-ChildItem -LiteralPath $folderSV1 -Filter '*.ps1')) { [void](Freed-SV1 $fileSV1.FullName) }
    Remove-Item -LiteralPath $folderSV1 -Recurse -Force -ErrorAction SilentlyContinue
}
$scriptSV1 = Get-Content -Raw -LiteralPath "$PSScriptRoot\Client-Address.ps1"
Check 'SV1 the administrator window is hidden and writes nothing' ($scriptSV1 -match '-Verb RunAs -WindowStyle Hidden -PassThru' -and $scriptSV1 -match '\$Action -NoPrompt -Silent"' -and
    $scriptSV1 -match 'if \(\$NoPrompt\) \{ if \(-not \$admin\.WaitForExit\(130000\)\) \{ exit 1 \}' -and $scriptSV1 -notmatch '-Wait\b' -and -not (& "$PSHOME\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\Client-Address.ps1" status -Silent))
$sourceSV1 = Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Launcher'
$windowSV1 = Get-Content -Raw -LiteralPath "$sourceSV1/ServerWindow.cs"
Check 'SV1 the window says what Windows asks and can be closed meanwhile' ($windowSV1 -match 'status\.Text="Windows asks for administrator rights\. Answer Yes\.";' -and
    $windowSV1 -match 'if\(askStop!=null\) \{ leaving=true; askStop\.Cancel\(\); return; \}\s+if\(busy\) return;')
Check 'SV1 Play of the players has a time limit too' ((Get-Content -Raw -LiteralPath "$sourceSV1/LauncherRoad.cs") -match 'Passage\.AwaitAddresses\(' -and
    (Get-Content -Raw -LiteralPath "$sourceSV1/LauncherRoad.cs") -notmatch 'WaitForExit\(\)')
& "$PSScriptRoot\Test-RelayGemini.ps1"
Check 'TR1 tracker and foreign changes never stop Relay' ((& "$PSScriptRoot\Test-RelayTracker.ps1") -eq 'RELAY_TRACKER=PASS')
# JM1: the ways the bot goes, checked against the maps as the server loads them.
$wayJM1 = $botSK11.GetType('BotWay', $true); $rootJM1 = [string](Resolve-Path "$PSScriptRoot\..\$relayOutput\ClassicEvolution.Native").Path
foreach ($lineJM1 in '1012 522 528 229 195 171 145 157 134 156 166 91 86 156 166 522 528', '1010 89 38 67 108 49 96 89 38', '1100 177 171 151 167 150 143 116 120 177 171',
    '1002 300 278 269 216 298 205 355 304 300 278', '1011 785 472 648 567 369 568 648 567 785 472') {
    [int[]]$placeJM1 = $lineJM1 -split ' '; $floorJM1 = $newMaps[$placeJM1[0]]
    $loadJM1 = [object[]]@($rootJM1, [uint32]$placeJM1[0], [int]0); [bool[]]$cellsJM1 = $wayJM1.GetMethod('Load', $all).Invoke($null, $loadJM1); $widthJM1 = [int]$loadJM1[2]
    Check "JM1 the bot reads map $($placeJM1[0]) with the size the server has" ($widthJM1 -eq $floorJM1.Width -and $cellsJM1.Length -eq $floorJM1.Width * $floorJM1.Height)
    for ($i = 1; $i -lt $placeJM1.Length - 2; $i += 2) {
        $xJM1 = $placeJM1[$i]; $yJM1 = $placeJM1[$i + 1]; $toXJM1 = $placeJM1[$i + 2]; $toYJM1 = $placeJM1[$i + 3]; $badJM1 = 0
        $terrainJM1 = $wayJM1.GetMethod('Terrain', $all).Invoke($null, @($rootJM1, [uint32]$placeJM1[0]))
        $foundJM1 = $wayJM1.GetMethod('Find', $all).Invoke($null, [object[]]@($cellsJM1, $widthJM1, $xJM1, $yJM1, $toXJM1, $toYJM1, $terrainJM1))
        if ($null -ne $foundJM1) { foreach ($hopJM1 in $foundJM1) {
            $farJM1 = [Math]::Max([Math]::Abs($hopJM1[0] - $xJM1), [Math]::Abs($hopJM1[1] - $yJM1)); $xJM1 = $hopJM1[0]; $yJM1 = $hopJM1[1]
            if ($farJM1 -lt 1 -or $farJM1 -gt 17 -or -not $floorJM1.Check($xJM1, $yJM1)) { $badJM1++ }
        } }
        Check "JM1 map $($placeJM1[0]): a way from $($placeJM1[$i]),$($placeJM1[$i + 1]) to $toXJM1,$toYJM1 over open ground" ($null -ne $foundJM1 -and $badJM1 -eq 0 -and $xJM1 -eq $toXJM1 -and $yJM1 -eq $toYJM1)
    }
    if ($placeJM1[0] -eq 1012) { Check 'JM1 the bot finds no way into the air between the islands' ($null -eq $wayJM1.GetMethod('Find', $all).Invoke($null, [object[]]@($cellsJM1, $widthJM1, 171, 145, 165, 141, $terrainJM1))) }
}
Check 'HW1 full stores reserve the inactive slot and one free bag space permits recovery' (
    -not (Plan-HW1 '2:5:5000' 39 $true $true) -and -not (Plan-HW1 '2:5:0' 39 $true $true) -and
    -not (Plan-HW1 '3:0:5' 39 $true $true) -and (Plan-HW1 '2:5:0' 38 $true $true))
Check 'HW1 full storage keeps both slots and reports the inactive item without sending removal' (
    (Get-Content -Raw -LiteralPath "$sourcePT1/Structures/Equipment.cs") -match
    '(?s)if \(!losingPerseverance && Owner.Inventory.Count == 40 && Owner.Warehouses.FirstFreePosition\(\) == 0\)\s*\{\s*Owner.Send\(new Packet.TalkPacket\([^;]+;\s*continue;\s*\}\s*if \(!MoveNativeEquipment')
Check 'HW1 action 75 loads skills before gear and action 76 sends them' (
    $handlerPT1 -match '(?s)case DataAction.GetItemSet:.{1,900}?!NativeLoginSkills\(false\).{1,900}?Database.LoadGears\(user\).{1,1300}?SeparateNativeHands\(\)' -and
    $handlerPT1 -match '(?s)case DataAction.GetGoodFriend:.{1,550}?!NativeLoginSkills\(true\)' -and
    $handlerPT1 -match '(?s)if \(!skillsLoaded\).{1,150}?Database.PullSkills\(user, false\).{1,180}?if \(send && !skillsSent\)')
$stateHW1 = $playerType.GetMethod('ItemMoveStateAllows', $all)
Check 'HW1 past jobs validate the recipient before reserving space for a hand move' (
    (Get-Content -Raw -LiteralPath "$sourcePT1/Structures/Equipment.cs") -match
    '(?s)internal bool CanSeparateWithoutPerseverance\(\)[^}]+if \(moves == 0\) return true;\s+if \(!Owner.CanMoveNativeItems\(\)\) return false;[^}]+FreePosition' -and
    $playerAS1 -match 'CanMoveNativeItems\(bool deathRemoval = false\)\s*\{\s*return ItemMoveStateAllows\(deathRemoval \? [^:]+: Alive,\s*Map != null, Trade != null, Shop != null && Shop.Vending\)' -and
    $playerAS1 -match 'FinishedLogin && CanMoveNativeItems\(deathRemoval\)')
Check 'HW1 ready recipient' ($stateHW1.Invoke($null, [object[]]@($true,$true,$false,$false)))
Check 'HW1 dead recipient' (-not $stateHW1.Invoke($null, [object[]]@($false,$true,$false,$false)))
Check 'HW1 recipient off map' (-not $stateHW1.Invoke($null, [object[]]@($true,$false,$false,$false)))
Check 'HW1 trading recipient' (-not $stateHW1.Invoke($null, [object[]]@($true,$true,$true,$false)))
Check 'HW1 vending recipient' (-not $stateHW1.Invoke($null, [object[]]@($true,$true,$false,$true)))
Check 'PT1 naming an invalid tile cannot select a nearby portal' ((Ask-PT1 1015 1014 707 300 278) -eq 'refused' -and
    (Ask-PT1 1015 1014 707 0 710) -eq 'refused')
$handsHW1 = [Array]::CreateInstance($moveHW1, 2)
$handsHW1.SetValue($makeHW1.Invoke([object[]]@([uint32]2,[uint16]5,[uint16]0,[uint16]100)),0)
$handsHW1.SetValue($makeHW1.Invoke([object[]]@([uint32]3,[uint16]25,[uint16]0,[uint16]100)),1)
$historyPU.GetType().GetField('HandMoves',$all).SetValue($historyPU.PSObject.BaseObject,$handsHW1.PSObject.BaseObject)
Check 'HW1 second hand conflict rolls back both moves, history and skill deletion' (
    (Pure-Save $historyPU -failHand 2) -eq 'Rejected/False/True' -and $dbPU.HandWrites -eq 2 -and $dbPU.DeletedPure.Contains([uint16]10311))
Check 'HW1 both hands commit with the corrected history' ((Pure-Save $historyPU) -eq 'Committed/True/False' -and $dbPU.HandWrites -eq 2)
$roadSV1 = Get-Content -Raw -LiteralPath "$sourceSV1/LauncherRoad.cs"
$lifeSV1 = Get-Content -Raw -LiteralPath "$sourceSV1/IntegratedAlbetrosLifecycle.cs"
Check 'SV1 consent runs inside the Play deadline' ($roadSV1 -match '(?s)var ended=Task.Run\(.{1,150}Process.Start\(info\).{1,400}Passage.AwaitAddresses')
Check 'SV1 shutdown never waits for consent and the observer keeps the pin after denied termination' (
    $lifeSV1 -match '(?s)AddressArguments\(script,RuntimePins.ClientAddressps1,request\).{1,100}Verb="runas"' -and
    $lifeSV1 -match 'stop.Register\(\(\)=>active.Reset\(\)\)' -and
    $lifeSV1 -match '(?s)var worker=new Thread\(.{1,150}Process.Start\(info\).{1,400}ended.TrySetResult\(false\);.{1,80}process.Kill\(\).{1,600}while\(!process.WaitForExit\(5000\)\).{1,350}finally \{ held.Dispose\(\); \}\s+\}\) \{ IsBackground=true' -and
    $lifeSV1 -notmatch 'process\.WaitForExit\(\s*\)')
$argsSV1 = $program1.GetMethod('AddressArguments', $all)
$requestSV1 = 'ClassicEvolutionAddress' + [Guid]::NewGuid().ToString('N')
$activeSV1 = [Threading.EventWaitHandle]::new($true,[Threading.EventResetMode]::ManualReset,$requestSV1)
$probeSV1 = [string](Join-Path $PSScriptRoot ("..\.worker-state\address probe " + [Guid]::NewGuid().ToString('N') + '.ps1')) # Reflection needs a plain string in Windows PowerShell 5.1
try {
    [IO.File]::WriteAllText($probeSV1, 'param($Action,[switch]$NoPrompt,[switch]$Silent)
if ($Action -ne "on" -or !$NoPrompt -or !$Silent) {exit 2}
try {[IO.File]::OpenWrite($PSCommandPath).Dispose(); exit 3} catch [IO.IOException] {exit 0}')
    $digestSV1 = $hashSV1.Invoke($null, [object[]]@($probeSV1))
    $commandSV1 = $argsSV1.Invoke($null, [object[]]@($probeSV1,$digestSV1,$requestSV1))
    foreach ($caseSV1 in 'live','cancelled','closed','tampered') {
        $expectedSV1 = 5
        switch ($caseSV1) {
            live { $expectedSV1 = 0 }
            cancelled { [void]$activeSV1.Reset() }
            closed { $activeSV1.Dispose() }
            tampered {
                $activeSV1 = [Threading.EventWaitHandle]::new($true,[Threading.EventResetMode]::ManualReset,$requestSV1)
                [IO.File]::WriteAllText($probeSV1, 'exit 4')
                $expectedSV1 = 1
            }
        }
        $infoSV1 = New-Object Diagnostics.ProcessStartInfo "$PSHOME\powershell.exe", $commandSV1 -Property @{ UseShellExecute = $false; CreateNoWindow = $true }
        $childSV1 = [Diagnostics.Process]::Start($infoSV1)
        try { Check "SV1 independent script pin and hash check $caseSV1 exit $expectedSV1" ($childSV1.WaitForExit(15000) -and $childSV1.ExitCode -eq $expectedSV1) }
        finally { $childSV1.Dispose() }
    }
} finally { $activeSV1.Dispose(); Remove-Item -LiteralPath $probeSV1 -ErrorAction SilentlyContinue }
Check 'HW1 swapping one or both hands checks arrows before committing' (
    (Get-Content -Raw -LiteralPath "$sourcePT1/Structures/Equipment.cs") -match
    '(?s)var left = slots\.ContainsKey\(25\) \? slots\[25\] : WeaponL;\s+if \(!NativeHandsFit\(slots.ContainsKey\(24\).{1,160}ALTWeaponL\)\) return null;\s+if \(!NativeHandsFit\(right, left\)\) return null;\s+return moves\.ToArray\(\);')
Check 'Status refresh keeps the third word just like direct effect changes' (
    (Get-Content -Raw -LiteralPath "$sourcePT1/Objects/Entity.cs") -match
    'case UpdateType\.StatusEffect:\s*\{\s*if \(!packet\.AddUpdate\(type, StatusEffect1, StatusEffect2, StatusEffect3\)\)')
$ownerAS3 = New-Raw $playerType
$homeAS3 = New-Raw $floorMap
$ownerAS3.Map = $homeAS3
$stormTypeAS3 = $attackV1.GetNestedType('Storm',$all)
$stormAS3 = New-Raw $stormTypeAS3
Set-Field $stormAS3 Owner $ownerAS3
Set-Field $stormAS3 Map $homeAS3
Set-Field $stormAS3 Visit ($playerType.BaseType.GetProperty('MapVisit',$all).GetValue($ownerAS3,$null))
$sameAS3 = $stormTypeAS3.GetProperty('OnOriginalMap',$all)
$ownerAS3.Map = $homeAS3
Check 'AS3 same map reinsertion preserves storm' ($sameAS3.GetValue($stormAS3,$null))
$ownerAS3.Map = New-Raw $floorMap
$ownerAS3.Map = $homeAS3
Check 'AS3 leaving and returning between hits cancels storm' (!$sameAS3.GetValue($stormAS3,$null))
$targetAS3 = $attackV1.GetMethod('StormTarget',$all)
$mobAS3 = New-Raw $game.GetType('Albetros.Game.Monster',$true)
$stakeAS3 = New-Raw $game.GetType('Albetros.Game.SOB',$true)
$duelistAS3 = New-Raw $game.GetType('Albetros.Game.AI',$true)
Check 'AS3 DaggerStorm accepts duel bots and excludes structures before damage and experience' (
    $targetAS3.Invoke($null,[object[]]@($duelistAS3)) -and
    $targetAS3.Invoke($null,[object[]]@($ownerAS3)) -and $targetAS3.Invoke($null,[object[]]@($mobAS3)) -and
    !$targetAS3.Invoke($null,[object[]]@($stakeAS3)) -and $handlerAS2 -match 'if \(!StormTarget\(role\) \|\| [^\r\n]+continue;\s*var hit = KnifeHit')
$duelistAS3.Map = $homeAS3
$visitAS3 = $playerType.BaseType.GetProperty('MapVisit',$all).GetValue($duelistAS3,$null)
$checkVisitAS3 = $stormTypeAS3.GetMethod('SameVisit',$all)
Check 'AS3 target still on trap map' ($checkVisitAS3.Invoke($stormAS3,[object[]]@($duelistAS3,$visitAS3)))
$duelistAS3.Map = New-Raw $floorMap
Check 'AS3 target teleported after snapshot' (!$checkVisitAS3.Invoke($stormAS3,[object[]]@($duelistAS3,$visitAS3)))
$duelistAS3.Map = $homeAS3
Check 'AS3 old snapshot stays invalid after target returns' (!$checkVisitAS3.Invoke($stormAS3,[object[]]@($duelistAS3,$visitAS3)))
$missAS3 = $program1.GetMethod('BotStormMissed',$all)
$hitAS3 = 'cast' + [Environment]::NewLine + 'hit 900001 to 123 action=2 skill=0 damage=1'
Check 'AS3 reject stake hits in either storm response' (
    !$missAS3.Invoke($null,[object[]]@($hitAS3,'wait','123')) -and
    !$missAS3.Invoke($null,[object[]]@('cast',$hitAS3,'123')) -and
    $missAS3.Invoke($null,[object[]]@($hitAS3,'wait','12')) -and $botAS3.Contains('BotStormMissed(stormCast,stormWait,stake)'))
Check 'AS3 live MortalWound spends the observed Focus' ($skillsAS3.Contains('^focus on') -and $skillsAS3.Contains('^focus off'))
foreach ($backHW1 in 421003,620003) {
    Check "HW1 backsword $backHW1 only on right with empty hand or Hossu" (
        !(Hands-HW1 410239 $backHW1) -and !(Hands-HW1 $backHW1 900109 $true) -and
        !(Hands-HW1 $backHW1 410239) -and (Hands-HW1 $backHW1 619003) -and (Hands-HW1 $backHW1 0))
}
Check 'HW1 ordinary weapons reject Hossu and two-handed offhands, knives reject shields' (
    !(Hands-HW1 410239 619003) -and !(Hands-HW1 410239 560085) -and !(Hands-HW1 613019 900109 $true))
$ownerHW1 = New-Raw $playerType
Set-Field $ownerHW1 nativeCryptographer (New-Raw (Find-Field $playerType nativeCryptographer).FieldType)
$gearHW1 = New-Raw $equipType
Set-Field $gearHW1 Owner $ownerHW1
$leftHW1 = New-Raw $itemType
$leftHW1.StaticID = 410239
$leftHW1.UniqueID = 721
$gearHW1.WeaponL = $leftHW1
$activeHW1 = $equipType.GetProperty('ActiveWeaponL',$all)
Check 'HW1 orphan remains visible by slot and UID without combat benefits' (
    $gearHW1.GetItemBySlot([Enum]::Parse($slotType,'WeaponL')).UniqueID -eq 721 -and
    $gearHW1.GetItemByUID(721).UniqueID -eq 721 -and $null -eq $activeHW1.GetValue($gearHW1,$null))
$gearHW1.WeaponR = New-Raw $itemType
$gearHW1.WeaponR.StaticID = 410239
Check 'HW1 compatible right hand restores the same left item' ($activeHW1.GetValue($gearHW1,$null).UniqueID -eq 721)
Check 'AS3 each storm target checks the original visit before targeting and after damage calculation' (
    $handlerAS2 -match 'foreach \(var target in storm\.Map\.QueryScreen[^\r\n]+Visit = e\.MapVisit[^\r\n]+\s*\{\s*if \(!storm\.OnOriginalMap\) break;\s*var role = target\.Role;\s*if \(!StormTarget\(role\) \|\| !storm\.SameVisit\(role, target\.Visit\)[^\r\n]+\s*var hit = KnifeHit[^\r\n]+\s*if \(!storm\.OnOriginalMap\) break;\s*if \(!storm\.SameVisit\(role, target\.Visit\)\) continue;\s*role\.SendToScreen')
Check 'SV1 Play revokes consent even when the address wait throws' (
    $roadSV1 -match 'Passage\.AwaitAddresses[^\r\n]+\s*\}\s*finally\s*\{\s*active\.Reset\(\);\s*owner\.ReleaseMutex\(\);\s*try \{ Require\(gate\.WaitOne\(6000\)')
$playIdSV1 = [Guid]::NewGuid()
$playEventSV1 = [Threading.EventWaitHandle]::new($true,[Threading.EventResetMode]::ManualReset,('ClassicEvolutionPlay'+$playIdSV1.ToString('N')))
try {
    foreach ($stateSV1 in 'late','between','expired','closed') {
        $calls5.Clear()
        $tickSV1 = [Environment]::TickCount
        $runSV1 = $record5
        if ($stateSV1 -eq 'late') { $tickSV1 = $tickSV1 -bxor 1073741824 }
        if ($stateSV1 -eq 'between') {
            $runSV1 = [Func[Diagnostics.ProcessStartInfo,bool]]{param($info) $calls5.Add($info); [void]$playEventSV1.Reset(); return $true}
        }
        if ($stateSV1 -eq 'closed') { $playEventSV1.Dispose() }
        $resultSV1 = $applyPlay5.Invoke($null,[object[]]@($playIdSV1,$tickSV1,$absent5,$runSV1))
        Check "SV1 Play consent $stateSV1" ($resultSV1 -eq 5 -and $calls5.Count -eq [int]($stateSV1 -eq 'between'))
    }
} finally { $playEventSV1.Dispose() }
$waitChildSV1 = $launcher3.GetMethod('WaitPlayChild',$all)
$ownerNameSV1 = 'PlayTest'+[Guid]::NewGuid().ToString('N')
$ownerSV1 = $launcher3.GetMethod('PlayMutex',$all).Invoke($null,[object[]]@($ownerNameSV1))
$eventSV1 = $launcher3.GetMethod('PlayEvent',$all).Invoke($null,[object[]]@(($ownerNameSV1+'Event')))
$readySV1 = [Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::ManualReset,($ownerNameSV1+'Ready'))
$holdSV1 = '$m=[Threading.Mutex]::OpenExisting('''+$ownerNameSV1+'''); $m.WaitOne(); [Threading.EventWaitHandle]::OpenExisting('''+$ownerNameSV1+'Ready'').Set(); Start-Sleep 90'
$ownerInfoSV1 = [Diagnostics.ProcessStartInfo]::new("$PSHOME\powershell.exe",('-NoProfile -NonInteractive -EncodedCommand '+[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($holdSV1))))
$ownerInfoSV1.UseShellExecute = $false
$ownerInfoSV1.CreateNoWindow = $true
$holderSV1 = [Diagnostics.Process]::Start($ownerInfoSV1)
try {
    foreach ($handleSV1 in $ownerSV1,$eventSV1) {
        $rulesSV1 = $handleSV1.GetAccessControl().GetAccessRules($true,$false,[Security.Principal.SecurityIdentifier])
        $rightsSV1 = if ($handleSV1 -is [Threading.Mutex]) { 'MutexRights' } else { 'EventWaitHandleRights' }
        $needSV1 = if ($handleSV1 -is [Threading.Mutex]) { [int][Security.AccessControl.MutexRights]'Modify, Synchronize' } else { [int][Security.AccessControl.EventWaitHandleRights]::Synchronize }
        Check "SV1 other administrator $rightsSV1" (@($rulesSV1 | Where-Object { $_.IdentityReference.Value -eq 'S-1-5-32-544' -and $_.AccessControlType -eq 'Allow' -and ($_.($rightsSV1) -band $needSV1) -eq $needSV1 }).Count -eq 1)
    }
    Check 'SV1 helper asks the event only for the granted right' (
        $roadSV1.Contains('EventWaitHandle.OpenExisting(request,EventWaitHandleRights.Synchronize)') -and
        $roadSV1.Contains('.ToString("N"),EventWaitHandleRights.Synchronize,out active)'))
    Check 'SV1 live launcher owns consent' ($readySV1.WaitOne(10000) -and $launcher3.GetMethod('PlayOwnerAlive',$all).Invoke($null,[object[]]@($ownerSV1)))
    foreach ($caseSV1 in 'expired','reset','crashed') {
        $activeChildSV1 = [Threading.EventWaitHandle]::new(($caseSV1 -ne 'reset'),[Threading.EventResetMode]::ManualReset)
        $sleepInfoSV1 = [Diagnostics.ProcessStartInfo]::new("$PSHOME\powershell.exe",'-NoProfile -NonInteractive -Command "Start-Sleep -Seconds 60"')
        $sleepInfoSV1.UseShellExecute = $false
        $sleepInfoSV1.CreateNoWindow = $true
        $sleepChildSV1 = [Diagnostics.Process]::Start($sleepInfoSV1)
        try {
            $startTickSV1 = [Environment]::TickCount
            if ($caseSV1 -eq 'expired') { $startTickSV1 = $startTickSV1 -bxor [int]::MinValue }
            if ($caseSV1 -eq 'crashed') { $holderSV1.Kill(); [void]$holderSV1.WaitForExit(5000) }
            $watchSV1 = [Diagnostics.Stopwatch]::StartNew()
            $okSV1 = $waitChildSV1.Invoke($null,[object[]]@($sleepChildSV1,$activeChildSV1,$startTickSV1,$ownerSV1))
            Check "SV1 address child exits promptly after $caseSV1" (!$okSV1 -and $sleepChildSV1.HasExited -and $watchSV1.ElapsedMilliseconds -lt 10000)
        } finally {
            if (!$sleepChildSV1.HasExited) { $sleepChildSV1.Kill() }
            $sleepChildSV1.Dispose()
            $activeChildSV1.Dispose()
        }
    }
} finally {
    if (!$holderSV1.HasExited) { $holderSV1.Kill() }
    $holderSV1.Dispose(); $readySV1.Dispose(); $ownerSV1.Dispose(); $eventSV1.Dispose()
}
# The real command with a harmless program, a folder of the test and no administrator rights.
$dirSV1 = Join-Path ([IO.Path]::GetTempPath()) ('Play & (test) '+[Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($dirSV1)
try {
    $stubSV1 = "$dirSV1\stub.exe"
    $makeSV1 = New-Object CodeDom.Compiler.CompilerParameters; $makeSV1.GenerateExecutable = $true; $makeSV1.OutputAssembly = $stubSV1; $makeSV1.CompilerOptions = '/target:winexe'
    [void](New-Object Microsoft.CSharp.CSharpCodeProvider).CompileAssemblyFromSource($makeSV1, [string[]]@('using System;using System.IO;static class PlayStubSV1{static int Main(string[] a){System.Threading.Thread.Sleep(700);File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..\\ran.txt"),String.Join(" ",a)+"|"+Environment.GetEnvironmentVariable("COR_PROFILER"));return a.Length==3?0:1;}}'))
    $resourceSV1 = $launcher3.Assembly.GetManifestResourceStream('PlayAddress')
    $shaSV1 = [Security.Cryptography.SHA256]::Create()
    try {
        $embeddedSV1 = [BitConverter]::ToString($shaSV1.ComputeHash($resourceSV1)).Replace('-','')
        Check 'SV1 standalone helper matches its build pin' (
            $embeddedSV1 -ceq $launcher3.Assembly.GetType('PlayPin',$true).GetField('Sha256',$all).GetRawConstantValue() -and
            $roadSV1.Contains('Environment.TickCount,PlayPin.Sha256)') -and !$roadSV1.Contains('Hash(source)'))
    } finally { $resourceSV1.Dispose(); $shaSV1.Dispose() }
    $originalSV1 = [IO.File]::ReadAllBytes($stubSV1)
    $pinSV1 = (Get-FileHash -LiteralPath $stubSV1 -Algorithm SHA256).Hash
    foreach ($caseSV1 in 'same','changed','before','collision') {
        [IO.File]::Delete("$dirSV1\ran.txt")
        [IO.File]::WriteAllBytes($stubSV1,$originalSV1)
        if ($caseSV1 -eq 'before') { [IO.File]::AppendAllText($stubSV1,'x') }
        if ($caseSV1 -eq 'collision') {
            [void][IO.Directory]::CreateDirectory("$dirSV1\copy")
            [IO.File]::WriteAllText("$dirSV1\copy\PlayAddress.exe",'preserve')
        }
        $infoSV1 = $launcher3.GetMethod('PlayCommand',$all).Invoke($null,[object[]]@($stubSV1,"$dirSV1\copy",$playIdSV1,[int]-7,$pinSV1))
        Check "SV1 only a Windows program is elevated $caseSV1" ($infoSV1.Verb -eq 'runas' -and $infoSV1.FileName -eq "$([Environment]::SystemDirectory)\cmd.exe" -and $infoSV1.Arguments.Length -lt 2000)
        if ($caseSV1 -eq 'changed') { [IO.File]::AppendAllText($stubSV1,'x') }
        $runInfoSV1 = [Diagnostics.ProcessStartInfo]::new($infoSV1.FileName,$infoSV1.Arguments)
        $runInfoSV1.UseShellExecute = $false
        $runInfoSV1.CreateNoWindow = $true
        $runInfoSV1.EnvironmentVariables['COR_PROFILER'] = 'planted'
        $cmdSV1 = [Diagnostics.Process]::Start($runInfoSV1)
        try {
            $endedSV1 = $cmdSV1.WaitForExit(30000)
            $ranSV1 = if ([IO.File]::Exists("$dirSV1\ran.txt")) { [IO.File]::ReadAllText("$dirSV1\ran.txt") } else { '' }
            $wantSV1 = if ($caseSV1 -eq 'same') { '--play-loopback '+$playIdSV1.ToString('N')+' -7|' } else { '' }
            $codeSV1 = if ($caseSV1 -eq 'same') { 0 } else { 5 }
            $cleanSV1 = if ($caseSV1 -eq 'collision') {
                [IO.File]::ReadAllText("$dirSV1\copy\PlayAddress.exe") -ceq 'preserve'
            } else { ![IO.Directory]::Exists("$dirSV1\copy") }
            Check "SV1 checks the copy and cleans only its own folder $caseSV1" ($endedSV1 -and $cmdSV1.ExitCode -eq $codeSV1 -and $ranSV1 -ceq $wantSV1 -and $cleanSV1)
        } finally {
            if (!$cmdSV1.HasExited) { $cmdSV1.Kill() }
            $cmdSV1.Dispose()
        }
    }
} finally { [IO.Directory]::Delete($dirSV1,$true) }
$startAS2.Invoke($archerAS2,[object[]]@(250,60))
$placementAS3 = $playerType.GetMethod('ClaimFocus',$all).Invoke($archerAS2,$null)
try { $powerAS3 = $playerType.GetMethod('TakeStormFocus',$all).Invoke($archerAS2,$null) }
finally { $placementAS3.Dispose() }
Check 'AS3 placement spends the charge once' ($powerAS3 -eq 250 -and (Wound-AS2) -eq 400)
$startAS2.Invoke($archerAS2,[object[]]@(300,60))
foreach ($pulseAS3 in 1,2) {
    $scopeAS3 = $playerType.GetMethod('StormFocus',$all).Invoke($archerAS2,[object[]]@($powerAS3))
    try {
        Check "AS3 pulse $pulseAS3 uses placement power" ($strikeAS2.Invoke($null,[object[]]@($archerAS2.PSObject.BaseObject,$null,$woundRowAS2[[byte]0])) -eq 1000)
    } finally { $scopeAS3.Dispose() }
}
Check 'AS3 pulses leave the next charge intact' ((Wound-AS2) -eq 1200)
$playerType.GetMethod('EndFocus',$all).Invoke($archerAS2,$null)
# CF1: BotWorld reads the sender and victim of 1022 against the monster seen in 10014.
$guardWorldCF1 = [Activator]::CreateInstance($worldSK11,$true)
$worldSK11.GetField('Uid',$all).SetValue($guardWorldCF1,[uint32]101)
$killsCF1 = $worldSK11.GetField('GuardKills',$all)
$countsCF1 = foreach ($caseCF1 in @(104,101,14), @(900,102,14), @(900,101,24), @(900,101,14)) {
    [byte[]]$spawnCF1 = New-Object byte[] 266
    [BitConverter]::GetBytes([uint16]10014).CopyTo($spawnCF1,2)
    [BitConverter]::GetBytes([uint32]$caseCF1[0]).CopyTo($spawnCF1,8)
    [BitConverter]::GetBytes([uint32]400001).CopyTo($spawnCF1,12)
    [byte[]]$hitCF1 = New-Object byte[] 40
    [BitConverter]::GetBytes([uint16]1022).CopyTo($hitCF1,2)
    [BitConverter]::GetBytes([uint32]400001).CopyTo($hitCF1,12)
    [BitConverter]::GetBytes([uint32]$caseCF1[1]).CopyTo($hitCF1,16)
    [BitConverter]::GetBytes([uint16]$caseCF1[2]).CopyTo($hitCF1,24)
    foreach ($packetCF1 in $spawnCF1,$hitCF1) { [void]$worldSK11.GetMethod('Apply',$all).Invoke($guardWorldCF1,[object[]](,$packetCF1)) }
    $killsCF1.GetValue($guardWorldCF1)
}
Check 'CF1 bot counts only its own death by a guard' (($countsCF1 -join ',') -eq '0,0,0,1')
Check 'CF1 bot sets black above decay threshold and red independently of old PK' (
    $botDR1 -match '(?s)setName\(150,"CF1 black name".*?"CF1 beside a guard".*?setName\(60,"CF1 red name"' -and
    $botDR1.Contains('SET c.Pk=@pk WHERE a.username=@name AND BINARY a.email=BINARY @mark"'))
Check 'CF1 bot requires a living player after city recovery before DR1' (
    $botDR1 -match '(?s)"CF1 guard kills without detaining equipment".*?relogin\(0,"CF1 city recovery",null\).*?BotAnswer.Life\(alive\)>0.*?return points;\s*}\s*}\s*if\(act\(0,"DR1 place"' -and
    -not $botDR1.Contains('CF1 revive at the guard'))
# EV3. Exercise the actual per-viewer decision without sockets or an active realm.
$trackEV3 = $playerType.GetMethod('TrackViewer',$all)
$leaveEV3 = $playerType.GetMethod('ClearDepartingScreen',$all)
$listsEV3 = '_screenEntity','_screenItems','_screenSob','_screenAI','_screenNpc'
function New-ViewerEV3([uint32]$id) {
    $p = New-Raw $playerType
    $p.UID = $id
    foreach ($name in $listsEV3) {
        $field = Find-Field $playerType $name
        $field.SetValue($p,[Activator]::CreateInstance($field.FieldType))
    }
    return $p
}
function Show-EV3($who,$to,[bool]$refresh=$false) {
    $trackEV3.Invoke($who,[object[]]@([uint32]$to.UID,$refresh))
}
function Meet-EV3($a,$b,$place) {
    Check "EV3 $place both appear" ((Show-EV3 $a $b) -and (Show-EV3 $b $a))
    Check "EV3 $place no duplicate on movement" (!(Show-EV3 $b $a) -and !(Show-EV3 $a $b))
}
$aEV3 = New-ViewerEV3 10000047
$bEV3 = New-ViewerEV3 10000043
$cEV3 = New-ViewerEV3 10000048
Meet-EV3 $aEV3 $bEV3 '1616'
foreach ($placeEV3 in '1507 approach stationary player','1507 same start','1002 return') {
    foreach ($pEV3 in $aEV3,$bEV3,$cEV3) {
        foreach ($nEV3 in $listsEV3) {
            $listEV3 = (Find-Field $playerType $nEV3).GetValue($pEV3)
            [void]$listEV3.Add([uint32]123)
        }
        $leaveEV3.Invoke($pEV3,@())
        foreach ($nEV3 in $listsEV3) {
            Check "EV3 $placeEV3 forget $nEV3" ((Find-Field $playerType $nEV3).GetValue($pEV3).Count -eq 0)
        }
    }
    Meet-EV3 $aEV3 $bEV3 $placeEV3
    Meet-EV3 $cEV3 $aEV3 "$placeEV3 late red"
    Meet-EV3 $cEV3 $bEV3 "$placeEV3 late blue"
    Check "EV3 $placeEV3 refresh only the requester" ((Show-EV3 $aEV3 $bEV3 $true) -and
        !(Show-EV3 $bEV3 $aEV3) -and !(Show-EV3 $aEV3 $bEV3) -and !(Show-EV3 $bEV3 $bEV3 $true))
}
# Only the first player transfers; the other stands at the edge that just one of the two screens covers.
$socketEV3 = New-Object Net.Sockets.Socket ([Net.Sockets.AddressFamily]::InterNetwork),([Net.Sockets.SocketType]::Stream),([Net.Sockets.ProtocolType]::Tcp)
function Place-EV3($who,[int]$x,[int]$y) {
    Set-Field $who '_location' ([Activator]::CreateInstance((Find-Field $playerType '_location').FieldType,[object[]]@($x,$y)))
}
function Sees-EV3($map,$who,$other) { @($map.QueryScreen($who) | ForEach-Object { $_.UID }) -contains $other.UID }
try {
    foreach ($edgeEV3 in @(18,0),@(0,18)) {
        $sideEV3 = "edge $($edgeEV3 -join '/')"
        $oldEV3 = [Activator]::CreateInstance($floorMap,[object[]]@([uint32]1002,[uint32]1002)).PSObject.BaseObject
        $awayEV3 = [Activator]::CreateInstance($floorMap,[object[]]@([uint32]1616,[uint32]1616)).PSObject.BaseObject
        $goerEV3 = New-ViewerEV3 10000051
        $stayEV3 = New-ViewerEV3 10000052
        foreach ($pEV3 in $goerEV3,$stayEV3) { Set-Field $pEV3 '<Client>k__BackingField' $socketEV3 }
        Place-EV3 $goerEV3 100 100
        Place-EV3 $stayEV3 (100 + $edgeEV3[0]) (100 + $edgeEV3[1])
        Check "EV3 $sideEV3 both enter" ($oldEV3.Insert($goerEV3) -and $oldEV3.Insert($stayEV3))
        Check "EV3 $sideEV3 only the standing player covers the pair" ((Sees-EV3 $oldEV3 $stayEV3 $goerEV3) -and !(Sees-EV3 $oldEV3 $goerEV3 $stayEV3))
        Meet-EV3 $goerEV3 $stayEV3 $sideEV3
        [void]$oldEV3.Remove($goerEV3,$true)
        $viewersEV3 = (Find-Field $playerType '_screenEntity').GetValue($stayEV3)
        Check "EV3 $sideEV3 map removal alone misses the standing player" ($viewersEV3.Contains([uint32]$goerEV3.UID))
        $leaveEV3.Invoke($goerEV3,@())
        Check "EV3 $sideEV3 standing player forgets who left" (!$viewersEV3.Contains([uint32]$goerEV3.UID))
        [void]$awayEV3.Insert($goerEV3)
        [void]$awayEV3.Remove($goerEV3,$true)
        $leaveEV3.Invoke($goerEV3,@())
        Place-EV3 $goerEV3 (99 + $edgeEV3[0]) (99 + $edgeEV3[1])
        Check "EV3 $sideEV3 return" ($oldEV3.Insert($goerEV3) -and (Sees-EV3 $oldEV3 $goerEV3 $stayEV3))
        Meet-EV3 $goerEV3 $stayEV3 "$sideEV3 return"
    }
} finally { $socketEV3.Dispose() }
Check 'EV3 skip viewers already cleared by Map.Remove' ($playerFX1 -match '&& viewer\._screenEntity\.Contains\(UID\)\)\s+viewer\.RemoveFromScreenEntityList\(UID\);')
$mapEV3 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Map.cs')
Check 'EV3 tracked insertion and reciprocal refresh on all transfers' ($mapEV3 -match 'player\.ShareScreen\(peer, false\)' -and
    [regex]::Matches($playerFX1,'DetachNativeMonsterTracking\(\);\s+ClearDepartingScreen\(\);').Count -eq 3 -and
    $playerFX1.Contains('ShareScreen(other, clearSet);') -and $playerFX1.Contains('if (other.TrackViewer(UID, refresh)) other.SendSpawn(this);'))
$spawnEV3 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Packet/[10014] SpawnPlayer.cs')
Check 'EV3 spawn includes name guild event garment and current colour and ice flags' ($spawnEV3.Contains('packet.Strings.AddString(entity.Name)') -and
    $spawnEV3.Contains('packet.GuildId = entity.GuildId') -and $spawnEV3.Contains('packet.GarmentType = entity._disguiseGarment.StaticID') -and
    $spawnEV3.Contains('packet.Effect1 = entity.StatusEffect1'))
$changeP2 = $playerType.GetMethod('SendGarmentChange',$all)
$actionP2 = $game.GetType('Albetros.Game.Packet.ItemPacket').GetField('Action',$all).FieldType
$redP2 = Item 701 181625 0 $false $false $false
$blueP2 = Item 702 181825 0 $false $false $false
$ownP2 = Item 703 181625 0 $false $false $false
$redP2.Location = $blueP2.Location = $ownP2.Location = [uint16]9
function Frames-P2($previous,$next,$personal) {
    $frames = New-Object 'System.Collections.Generic.List[byte[]]'
    $watch = [Action[byte[]]]{ param([byte[]]$frame) $frames.Add($frame) }
    $argumentsP2 = [object[]]@($previous,$next,$personal,$watch)
    for ($n = 0; $n -lt 3; $n++) {
        if ($null -ne $argumentsP2[$n]) { $argumentsP2[$n] = $argumentsP2[$n].PSObject.BaseObject }
    }
    [void]$changeP2.Invoke($null,$argumentsP2)
    $lines = @(foreach ($frame in $frames) {
        $uid = [BitConverter]::ToUInt32($frame,4)
        switch ([BitConverter]::ToUInt16($frame,2)) {
            1009 { "$([Enum]::ToObject($actionP2,[BitConverter]::ToUInt32($frame,12))) $uid $([BitConverter]::ToUInt16($frame,8))" }
            1008 { "Item $uid $([BitConverter]::ToUInt16($frame,18))" }
            default { 'unexpected' }
        }
    })
    $lines -join ','
}
Check 'P2 empty slot and repeated cleanup' ((Frames-P2 $redP2 $null $null) -eq 'Unequip 701 9,Remove 701 0' -and
    (Frames-P2 $null $null $ownP2) -eq '')
Check 'P2 team switch and restore personal garment even with matching type' (
    (Frames-P2 $blueP2 $redP2 $ownP2) -eq 'Unequip 702 9,Remove 702 0,Item 701 9' -and
    (Frames-P2 $redP2 $null $ownP2) -eq 'Unequip 701 9,Remove 701 0,Item 703 9,Equip 703 9')
$playerP2 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Objects/Player.cs')
function Test-LeaveOrderP2([string]$from,[string]$to) {
    $start = $playerP2.IndexOf($from)
    if ($start -lt 0) { return $false }
    $end = $playerP2.IndexOf($to,$start)
    if ($end -lt 0) { return $false }
    $body = $playerP2.Substring($start,$end - $start)
    $checked = $body.IndexOf('.Check(x, y)')
    $off = $body.IndexOf('SetDisguiseGarment(0)')
    $gone = $body.IndexOf('Map.Remove(this, true)')
    $checked -ge 0 -and $off -gt $checked -and $gone -gt $off -and $body.LastIndexOf('SetDisguiseGarment(') -eq $off
}
Check 'P2 garment comes off after the place check and before the leaver is removed from the old screen' (
    (Test-LeaveOrderP2 'public bool GotoDynamicMap' 'internal bool ReloadNativePlace') -and
    (Test-LeaveOrderP2 'private bool ChangeMapCore' 'public void Login()'))
$pairAS3 = $program1.GetMethod('BotStormPair',$all)
$firstAS3 = "hit 900001 to 123 action=2 skill=0 damage=10 receivedMs=2000`r`n"
$secondAS3 = $firstAS3.Replace('2000','4000')
Check 'AS3 two timed hits from one trap on the same target' (
    $skillsAS3.Contains('!BotStormPair(answer,target)') -and
    $pairAS3.Invoke($null,[object[]]@(($firstAS3+$secondAS3),'123')) -and
    !$pairAS3.Invoke($null,[object[]]@($firstAS3,'123')) -and
    !$pairAS3.Invoke($null,[object[]]@(($firstAS3+$firstAS3),'123')) -and
    !$pairAS3.Invoke($null,[object[]]@(($firstAS3+$secondAS3.Replace('900001','900002')),'123')) -and
    !$pairAS3.Invoke($null,[object[]]@(($firstAS3+$secondAS3.Replace('123','124')),'123')))
Check 'AS3 verify saved vitality on the marked peer' ($botAS3 -match 'SELECT COUNT\(\*\) FROM Characters c JOIN accounts a ON a.UID=c.UID WHERE c.UID=@peer AND a.username=@peerName AND BINARY a.email=BINARY @peerMark AND c.Vitality=@vitality";\s*if\(Convert.ToInt32\(q.ExecuteScalar\(\)\)!=1\) throw')
$atAS3 = 0
$missingAS3 = @(foreach ($partAS3 in '"/level 140"','"/vit 275"','ask("/heal")','ready1[2]==275','all(" on a monster"','{ ask("/heal"); return mob; }','testbot1 lives after the storm','"/map 300 278 1002"','"/level "+rank','change=ask("/vit "+body[2])','ask("/heal")','same=ask("stats")','if(!note(BotArcherRestored(initial,change,same,rank)','all(" on a player"') {
    $nextAS3 = $skillsAS3.IndexOf($partAS3,$atAS3,[StringComparison]::Ordinal)
    if ($nextAS3 -lt 0) { $partAS3 } else { $atAS3 = $nextAS3 }
})
# VP3: the packs 723745 to 723750, the end of a level, and pack and line in one transaction.
$lineVP3 = $game.GetType('Albetros.Game.Database+VipLine',$true)
$changeVP3 = $game.GetType('Albetros.Game.Database+VipChange',$true)
$nowVP3 = [uint32]1800000000; $monthVP3 = [uint32]2592000
function New-VipVP3([int]$level,[uint32]$end,[long]$row = 1) {
    $lineVP3.GetConstructors($all)[0].Invoke([object[]]@([byte]$level,$end,$row))
}
function Use-VipVP3($line,[int]$star) {
    $argsVP3 = [object[]]@([byte]$star,$nowVP3,$null)
    $next = $lineVP3.GetMethod('After',$all).Invoke($line.PSObject.BaseObject,$argsVP3)
    if ($null -eq $next) { "refused $($argsVP3[2].Length -gt 0)" }
    else { "$((Find-Field $lineVP3 'Kept').GetValue($next)) +$((Find-Field $lineVP3 'End').GetValue($next) - $nowVP3)" }
}
function Ask-VipVP3($line,[string]$what,[uint32]$at) { $lineVP3.GetMethod($what,$all).Invoke($line.PSObject.BaseObject,[object[]]@($at)) }
$starsVP3 = @(foreach ($typeVP3 in 723744..723751) { $lineVP3.GetMethod('Star',$all).Invoke($null,[object[]]@([uint32]$typeVP3)) }) -join ','
Check 'VP3 the six packs and no other item' ($starsVP3 -eq '0,1,2,3,4,5,6,0')
Check 'VP3 first pack, higher pack, same level and an ended level' (
    (Use-VipVP3 (New-VipVP3 0 0) 1) -eq '1 +2592000' -and
    (Use-VipVP3 (New-VipVP3 1 ($nowVP3 + 500)) 3) -eq '3 +2592000' -and
    (Use-VipVP3 (New-VipVP3 3 ($nowVP3 + $monthVP3)) 3) -eq '3 +5184000' -and
    (Use-VipVP3 (New-VipVP3 6 $nowVP3) 1) -eq '1 +2592000')
Check 'VP3 a lower pack and a level without an end are refused with a reason' (
    (Use-VipVP3 (New-VipVP3 3 ($nowVP3 + 500)) 2) -eq 'refused True' -and
    (Use-VipVP3 (New-VipVP3 3 0) 3) -eq 'refused True')
$runVP3 = New-VipVP3 3 ($nowVP3 + 100000)
$stagesVP3 = @(foreach ($laterVP3 in 0,13600,96400,99999,100000) {
    "$(Ask-VipVP3 $runVP3 'Stage' ($nowVP3 + $laterVP3))/$(Ask-VipVP3 $runVP3 'Level' ($nowVP3 + $laterVP3))"
}) -join ' '
Check 'VP3 the level ends by the clock, with one day and one hour before' ($stagesVP3 -eq '0/3 1/3 2/3 2/3 3/0' -and
    (Ask-VipVP3 (New-VipVP3 6 0) 'Level' ([uint32]::MaxValue)) -eq 6)
$parseVP3 = $lineVP3.GetMethod('Parse',$all)
$wrongVP3 = @(foreach ($textVP3 in 'vip: 7 0','vip: 3','vip: 3 1 1','vip 3 0') {
    if ($null -ne $parseVP3.Invoke($null,[object[]]@($textVP3,[long]5))) { $textVP3 }
})
Check 'VP3 the kept line is read back and a wrong one is refused' ($wrongVP3.Count -eq 0 -and
    (Find-Field $lineVP3 'End').GetValue($parseVP3.Invoke($null,[object[]]@('vip: 3 1800000000',[long]5))) -eq $nowVP3)
function Open-PackVP3([long]$row) {
    $db = New-Object FakeDb; $db.ItemRow = 5000001; $db.Used = 1 # the newest VIP line in the database is 1
    $pack = Item 5000001 723747 0 $false $false $false
    $write = $writeType.GetConstructors($all)[0].Invoke([object[]]@($pack.PSObject.BaseObject,[uint16]0,$null,$false,$null,[uint16]0,$false))
    $writes = [Array]::CreateInstance($writeType,1); $writes.SetValue($write,0)
    $rows = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'; $rows.Add([uint32]5000001,[uint16]0)
    $prior = (New-VipVP3 0 0 $row).PSObject.BaseObject; $next = (New-VipVP3 3 ($nowVP3 + $monthVP3) 0).PSObject.BaseObject
    $change = $changeVP3.GetConstructors($all)[0].Invoke([object[]]@($prior,$next)).PSObject.BaseObject
    $plan = $game.GetType('Albetros.Game.Database+ClassNpcChange',$true).GetMethod('ForVip',$all).Invoke($null,[object[]]@([byte]15,[byte]120,$change))
    $a = New-Object object[] 9; $a[0] = $db.PSObject.BaseObject; $a[1] = [uint32]10000043; $a[2] = $rows.PSObject.BaseObject
    $a[3] = $writes; $a[4] = [Func[bool]] { $true }; $a[8] = $plan.PSObject.BaseObject
    $r = $dbType.GetMethod('ExecuteInventoryTransaction',$all).Invoke($null,$a)
    $steps = @($db.Log | Where-Object { $_ -match '^(DELETE FROM Items|INSERT INTO bugs)' } | ForEach-Object { ($_ -split ' ')[0] }) -join '+'
    "$r/$($db.Done)/$($db.RolledBack)/$steps/$($null -ne (Find-Field $changeVP3 'Saved').GetValue($change))"
}
Check 'VP3 expiry reads and advances the same VIP record under the renewal lock' (
    $playerP2 -match 'void CheckVip\(\)\s*\{\s*lock \(persistenceGate\)\s*\{\s*var line = vip;[^{}]*vipStage = stage;\s*if \(stage == 3\)\s*\{[^{}]*ShowVip\(\);\s*\}\s*TellVip\(line, stage\);')
Check 'VP3 pack and level are kept together' ((Open-PackVP3 1) -eq 'Committed/True/False/DELETE+INSERT/True')
Check 'VP3 a line that is not the newest gives nothing and takes nothing' ((Open-PackVP3 0) -eq 'Rejected/False/True/DELETE/False')
Check 'AS3 testbot1 is strong and healed beside the Macaques, leaves them and gets its vitality back' ($missingAS3.Count -eq 0 -and
    $skillsAS3 -match 'ask\("wait 5000"\);[^\r\n]*\s*if\(leave!=null\) leave\(\);' -and
    $skillsAS3 -match 'if\(skill==11600 && leave!=null\) leave\(\);\s*continue;')
# BN1: no blue name for a hit or a kill on the Guild War map; one from another map stays until its time ends.
$blueBN1 = $attackV1.GetMethod('GiveBlueName', $all)
function New-FighterBN1([uint32]$map) {
    $one = [Activator]::CreateInstance($monster11, [object[]]@($mob15.BaseMonster))
    $one.Map = [Activator]::CreateInstance($floorMap, [object[]]@($map, $map))
    $one
}
# X29-12 (owner, 29 Dec): jail 6000 and 6001 give no new blue name either.
foreach ($mapBN1 in 1038, 1000, 1002, 1005, 2060, 6000, 6001) {
    foreach ($timeBN1 in 10000, 20000) {
        $oneBN1 = New-FighterBN1 $mapBN1
        [void]$blueBN1.Invoke($null, [object[]]@($oneBN1.PSObject.BaseObject, $timeBN1))
        Check "BN1 map $mapBN1 blue name for $timeBN1 ms" ($oneBN1.ContainsFlag1('BlueName') -eq ($mapBN1 -notin 1038, 6000, 6001))
    }
}
$oneBN1 = New-FighterBN1 1002
[void]$blueBN1.Invoke($null, [object[]]@($oneBN1.PSObject.BaseObject, 20000))
$oneBN1.Map = [Activator]::CreateInstance($floorMap, [object[]]@([uint32]1038, [uint32]1038))
[void]$blueBN1.Invoke($null, [object[]]@($oneBN1.PSObject.BaseObject, 90000))
$keptBN1 = $oneBN1.ContainsFlag1('BlueName')
$tick5.Invoke($null, [object[]]@([datetime]::Now.AddSeconds(30)))
Check 'BN1 a blue name brought in runs out by itself and is not renewed' ($keptBN1 -and !$oneBN1.ContainsFlag1('BlueName'))
$hitBN1 = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game/Handlers/Attack/Handler.cs')
Check 'BN1 hit and kill of a player ask the rule, only a guard gives the name directly' (
    [regex]::Matches($hitBN1, 'GiveBlueName\(role, (?:10000|20000)\);').Count -eq 2 -and
    [regex]::Matches($hitBN1, 'AddEffect1\(Effect1\.BlueName').Count -eq 3 -and
    [regex]::Matches($hitBN1, 'IsGuard\(attacked as Monster\)\)\s*\w+\.AddEffect1\(Effect1\.BlueName, 10000\);').Count -eq 2)
Check 'BN1 no PK points on the Guild War map' ($kernel.GetField('FreePk', $all).GetValue($null).Contains([uint32]1038))
# D7: who breaks the pole holds it, who holds it at the end of the war is the winner.
$guildsD7 = $game.GetType('Albetros.Game.Managers.GuildManager', $true).GetField('_guilds', $all).GetValue($null)
$usersD7 = $game.GetType('Albetros.Game.Managers.UserManager', $true).GetField('_userList', $all).GetValue($null)
function New-GuildD7([uint32]$id, [string]$name, [uint32]$ally = 0) {
    $one = New-Raw $guild68.GetType()
    $row = $guild68.GetType().GetField('_data', $all)
    $row.SetValue($one, (New-Raw $row.FieldType))
    $one.Id = $id; $one.Name = $name
    Set-Field $one '_allies' ([uint32[]]@($ally, 0, 0, 0, 0))
    Set-Field $one '_funds' ([object]::new())
    if (!$guildsD7.TryAdd($id, $one)) { throw 'D7 guild fixture' }
    $one
}
$attrD7 = $game.GetType('Albetros.Game.Structures+GuildAttr', $true)
function New-MemberD7([uint32]$uid, [uint32]$guildId, [string]$rank) {
    $one = New-Raw $playerType
    Set-Field $one 'ActiveStat1' ([Activator]::CreateInstance($oneBN1.ActiveStat1.GetType()))
    $attr = [Activator]::CreateInstance($attrD7, [object[]]@($one.PSObject.BaseObject))
    $row = $attrD7.GetField('_data', $all)
    $row.SetValue($attr, (New-Raw $row.FieldType))
    $attr.GuildId = $guildId; $attr.Rank = $rank
    $one.GuildAttribute = $attr
    if (!$usersD7.TryAdd($uid, $one)) { throw 'D7 player fixture' }
    $one
}
$winnerD7 = $war68.GetField('CurrentWinner', $all); $poleD7 = $war68.GetField('CurrentHolder', $all)
$barD7 = $war68.GetMethod('Barred', $all, $null, [type[]]@([uint32]), $null)
$endD7 = $war68.GetMethod('RoundEnd', $all)
$savedD7 = New-Object 'System.Collections.Generic.List[string]'
$writesD7 = @{}
foreach ($nameD7 in 'KeepWinner','KeepHolder','KeepVacant') { $writesD7[$nameD7] = $war68.GetField($nameD7, $all).GetValue($null) }
$mapD7 = [Activator]::CreateInstance($floorMap, [object[]]@([uint32]1038, [uint32]1038))
$mapsEV.Add([uint32]1038, $mapD7)
try {
    $faultD7 = @{ fail = $true }
    $war68.GetField('KeepWinner', $all).SetValue($null, ({ param($g) if ($faultD7.fail) { throw 'D7 winner' }; $savedD7.Add("winner=$($g.Id)") }.GetNewClosure() -as $war68.GetField('KeepWinner', $all).FieldType))
    $war68.GetField('KeepHolder', $all).SetValue($null, ({ param($n) if ($faultD7.fail) { throw 'D7 holder' }; $savedD7.Add("holder=$n") }.GetNewClosure() -as $war68.GetField('KeepHolder', $all).FieldType))
    $war68.GetField('KeepVacant', $all).SetValue($null, ({ if ($faultD7.fail) { throw 'D7 clear' }; $savedD7.Add('vacant') }.GetNewClosure() -as [Action]))
    $aD7 = New-GuildD7 7001 'FirstD7'; $bD7 = New-GuildD7 7002 'SecondD7' 7003; $cD7 = New-GuildD7 7003 'AllyD7' 7002
    $leaderA = New-MemberD7 71 7001 'GuildLeader'; $leaderB = New-MemberD7 72 7002 'GuildLeader'
    $deputyB = New-MemberD7 73 7002 'DeputyLeader'; $memberB = New-MemberD7 74 7002 'Member'
    function Titles-D7 { @(foreach ($p in $leaderA, $leaderB, $deputyB, $memberB) { "$([int]$p.ContainsFlag1('TopGuild'))$([int]$p.ContainsFlag1('TopDep'))" }) -join ' ' }
    $sobsD7 = foreach ($idD7 in 6700..6702) {
        $sobD7 = [Activator]::CreateInstance($game.GetType('Albetros.Game.SOB', $true))
        $sobD7.UID = $idD7; $sobD7.Health = 100
        if (!$mapD7.Insert($sobD7)) { throw 'D7 objective fixture' }
        $sobD7
    }
    $winnerD7.SetValue($null, $aD7); $poleD7.SetValue($null, $aD7)
    foreach ($p in $leaderA, $leaderB, $deputyB, $memberB) { [void]$war68.GetMethod('Title', $all).Invoke($null, [object[]]@($p.PSObject.BaseObject)) }
    Check 'D7 only the leader of the winner has the title' ((Titles-D7) -eq '10 00 00 00')
    Check 'D7 the holder is barred, others and a player without a guild are not' ($barD7.Invoke($null, @([uint32]7001)) -and
        !$barD7.Invoke($null, @([uint32]7002)) -and !$barD7.Invoke($null, @([uint32]7003)) -and !$barD7.Invoke($null, @([uint32]0)))
    $record68.Invoke($null, [object[]]@($bD7, [uint32]90, $false))
    [void]$endD7.Invoke($null, $null)
    Check 'D7 failed capture keeps the old holder' ($poleD7.GetValue($null) -eq $aD7 -and $sobsD7[0].Name -cne 'SecondD7' -and !$savedD7.Count)
    $faultD7.fail = $false
    [void]$endD7.Invoke($null, $null)
    Check 'D7 the fall of the pole changes the holder and not the winner' ($poleD7.GetValue($null) -eq $bD7 -and $winnerD7.GetValue($null) -eq $aD7 -and
        $sobsD7[0].Name -ceq 'SecondD7' -and (Titles-D7) -eq '10 00 00 00' -and ($savedD7 -join ',') -ceq 'holder=SecondD7')
    Check 'D7 new holder and its ally are barred, the old holder is free' ($barD7.Invoke($null, @([uint32]7002)) -and
        $barD7.Invoke($null, @([uint32]7003)) -and !$barD7.Invoke($null, @([uint32]7001)))
    $priorGW1 = $scores68[$bD7]
    $attackV1.GetMethod('DealDamage', $all).Invoke($null, [object[]]@($hitEV, $leaderB, $sobsD7[1], [uint32]50))
    Check 'GW1 the holder hits its gate without scoring' ($sobsD7[1].Health -eq 50 -and $scores68[$bD7] -eq $priorGW1)
    $faultD7.fail = $true
    Check 'D7 failed stop leaves the war running and titles unchanged' (!$changeWarEV.Invoke($null, @($false)) -and
        $war68.GetField('Running').GetValue($null) -and $winnerD7.GetValue($null) -eq $aD7 -and (Titles-D7) -eq '10 00 00 00')
    $faultD7.fail = $false
    Check 'D7 the end of the war makes the holder the winner' ($changeWarEV.Invoke($null, @($false)) -and $winnerD7.GetValue($null) -eq $bD7 -and
        $poleD7.GetValue($null) -eq $bD7 -and (Titles-D7) -eq '00 10 01 00' -and ($savedD7 -join ',') -ceq 'holder=SecondD7,winner=7002' -and
        $sobsD7[0].Name -ceq 'SecondD7' -and $sobsD7[0].Health -eq 20000000)
    [void]$changeWarEV.Invoke($null, @($true))
    $record68.Invoke($null, [object[]]@($aD7, [uint32]900, $false))
    Check 'D7 points without a fallen pole change nobody' ($changeWarEV.Invoke($null, @($false)) -and $winnerD7.GetValue($null) -eq $bD7 -and $poleD7.GetValue($null) -eq $bD7)
    $savedD7.Clear()
    $faultD7.fail = $true
    Check 'D7 failed dissolution keeps both roles' (!$war68.GetMethod('GuildGone', $all).Invoke($null, [object[]]@($bD7)) -and
        $winnerD7.GetValue($null) -eq $bD7 -and $poleD7.GetValue($null) -eq $bD7 -and (Titles-D7) -eq '00 10 01 00')
    $faultD7.fail = $false
    Check 'D7 dissolution can retry' ($war68.GetMethod('GuildGone', $all).Invoke($null, [object[]]@($bD7)))
    Check 'D7 a dissolved guild holds nothing' ($null -eq $winnerD7.GetValue($null) -and $null -eq $poleD7.GetValue($null) -and
        $sobsD7[0].Name -ceq 'NONE' -and (Titles-D7) -eq '00 00 00 00' -and ($savedD7 -join ',') -ceq 'vacant')
    [void]$changeWarEV.Invoke($null, @($true))
    $bD7.DeleteFlag = $true
    $record68.Invoke($null, [object[]]@($bD7, [uint32]90, $false))
    [void]$endD7.Invoke($null, $null)
    Check 'D7 stale damage cannot score or reclaim the pole during dissolution' (!$scores68.Count -and $null -eq $poleD7.GetValue($null))
    [void]$changeWarEV.Invoke($null, @($false))
    $bD7.DeleteFlag = $false
    Check 'D7 a war that nobody holds has no winner' ($null -eq $winnerD7.GetValue($null) -and $savedD7.Count -eq 1)
    $moveD7 = $war68.GetMethod('ToggleLeftGate', $all); $rightD7 = $war68.GetMethod('ToggleRightGate', $all)
    $sobsD7[1].Health = 1234; $sobsD7[2].Health = 4321
    [void]$moveD7.Invoke($null, $null); [void]$rightD7.Invoke($null, $null)
    $openD7 = $sobsD7[1].Mesh -eq 251 -and $sobsD7[2].Mesh -eq 287
    [void]$moveD7.Invoke($null, $null); [void]$rightD7.Invoke($null, $null)
    Check 'D7 an opened and shut gate keeps its health of 5000000' ($openD7 -and $sobsD7[1].Mesh -eq 241 -and $sobsD7[2].Mesh -eq 271 -and
        $sobsD7[1].Health -eq 1234 -and $sobsD7[2].Health -eq 4321 -and $sobsD7[1].MaxHealth -eq 5000000 -and $sobsD7[2].MaxHealth -eq 5000000)
    # GT1: a broken gate stays a target; each hit is one point in the XP circle and nothing else.
    [void]$changeWarEV.Invoke($null, @($true))
    $poleD7.SetValue($null, $bD7)
    Set-Field $leaderA 'effectGate' (New-Object object)
    Set-Field $leaderB 'effectGate' (New-Object object)
    $leaderA.Map = $mapD7
    $gateGT1 = $sobsD7[1]; $gateGT1.Health = 40
    $xpGT1 = Find-Field $playerType '_xp'; $xpGT1.SetValue($leaderA, [byte]80)
    function Hit-GT1($who) { $attackV1.GetMethod('DealDamage', $all).Invoke($null, [object[]]@($hitEV, $who.PSObject.BaseObject, $gateGT1, [uint32]50)) }
    function Exp-GT1 { $v = [object[]]@($gateGT1, [uint32]50, [uint32]0); "$($attackV1.GetMethod('StructureHit', $all).Invoke($null, $v)) $($v[2])" }
    function Cast-GT1([uint32]$damageGT1) {
        $attackV1.GetMethod('ApplyHit', $all).Invoke($null, [object[]]@($hitEV, $leaderA.PSObject.BaseObject,
            $gateGT1, $damageGT1, 'skill', $false, $false, $castGT1.PSObject.BaseObject))
    }
    $castGT1 = [System.Collections.Generic.HashSet[uint32]]::new()
    $shutGT1 = Exp-GT1
    $breakGT1 = Cast-GT1 50
    $repeatGT1 = Cast-GT1 50
    Check 'GT1 a breaking cast trains only for remaining life and cannot charge XP' ($breakGT1 -eq 40 -and $repeatGT1 -eq 0 -and $leaderA.XP -eq 80)
    Check 'GT1 the broken gate opens and stays a target with health' ($gateGT1.Mesh -eq 251 -and $gateGT1.Alive -and $gateGT1.MaxHealth -eq 5000000 -and
        $leaderA.XP -eq 80 -and $attackV1.GetMethod('ValidTarget', $all).Invoke($null, [object[]]@($leaderA.PSObject.BaseObject, $gateGT1)))
    Check 'GT1 a shut gate trains, an open one does not' ($shutGT1 -eq '40 0' -and (Exp-GT1) -eq '0 0')
    Hit-GT1 $leaderB
    $scoreGT1 = if ($scores68.ContainsKey($aD7)) { $scores68[$aD7] } else { 0 }
    $koGT1 = $leaderA.KoCount; $moneyGT1 = $leaderA.Money
    $castGT1.Clear()
    $zeroGT1 = Cast-GT1 0
    Check 'GT1 zero damage leaves the cast available' ($zeroGT1 -eq 0 -and $castGT1.Count -eq 0 -and $leaderA.XP -eq 80)
    $firstGT1 = Cast-GT1 50
    $repeatGT1 = Cast-GT1 50
    Check 'GT1 two damaging entries in that cast give one point and no training' ($firstGT1 -eq 0 -and $repeatGT1 -eq 0 -and $leaderA.XP -eq 81)
    for ($i = 0; $i -lt 18; $i++) { Hit-GT1 $leaderA }
    $nearGT1 = $leaderA.XP -eq 99 -and !$leaderA.ContainsFlag1('StartXp')
    Hit-GT1 $leaderA; $fullGT1 = $leaderA.XP -eq 100 -and $leaderA.ContainsFlag1('StartXp'); Hit-GT1 $leaderA
    Check 'GT1 twenty hits are twenty points until the circle is full' ($nearGT1 -and $fullGT1 -and $leaderA.XP -eq 100 -and $leaderB.XP -eq 1)
    Check 'GT1 a hit on the open gate gives nothing else and leaves it open' ($gateGT1.Mesh -eq 251 -and $gateGT1.Health -eq 100 -and
        $leaderA.KoCount -eq $koGT1 -and $leaderA.Money -eq $moneyGT1 -and $(if ($scores68.ContainsKey($aD7)) { $scores68[$aD7] } else { 0 }) -eq $scoreGT1)
    $leaderA.RemoveFlag1('StartXp'); $xpGT1.SetValue($leaderA, [byte]10)
    [void]$leaderA.AddFlag1('Cyclone'); Hit-GT1 $leaderA; $leaderA.RemoveFlag1('Cyclone')
    Check 'GT1 no point while the XP skill runs' ($leaderA.XP -eq 10)
    [void]$changeWarEV.Invoke($null, @($false)); Hit-GT1 $leaderA
    Check 'GW1 the stop resets the gate and the next hit lands' ($gateGT1.Mesh -eq 241 -and $gateGT1.Health -eq 4999950 -and $leaderA.XP -eq 10 -and
        $attackV1.GetMethod('ValidTarget', $all).Invoke($null, [object[]]@($leaderA.PSObject.BaseObject, $gateGT1)))
    $revisionGW1 = Find-Field $gateGT1.GetType() 'GateRevision'
    function Move-GW1($who, $stamp = $revisionGW1.GetValue($gateGT1)) {
        $broken = [bool](Find-Field $gateGT1.GetType() 'BrokenGate').GetValue($gateGT1)
        $war68.GetMethod('AnswerGate',$all).Invoke($null,[object[]]@($who.PSObject.BaseObject,$gateGT1,$stamp,$broken))
    }
    $gateGT1.Health = 3000000
    $oldGW1 = $revisionGW1.GetValue($gateGT1)
    Check 'GW1 only holder officers move a gate and stale answers never reverse it' (
        !(Move-GW1 $memberB) -and !(Move-GW1 $leaderA) -and (Move-GW1 $leaderB) -and
        !(Move-GW1 $deputyB $oldGW1) -and $gateGT1.Mesh -eq 251 -and $gateGT1.Health -eq 3000000)
    Hit-GT1 $leaderA
    $damageGW1 = (Move-GW1 $deputyB) -and $gateGT1.Health -eq 2999950
    $gateGT1.Health = 40
    Hit-GT1 $leaderA
    # D30-GWSTATE: zf5517 5030150-5030157/5030210-5030216 repair a fallen gate only by the holder leader for 100000 guild silver; a deputy cannot just shut it.
    $fallenGW1 = !(Move-GW1 $deputyB) -and $gateGT1.Mesh -eq 251 -and $gateGT1.Health -eq 100
    Hit-GT1 $leaderA
    Check 'GW1 open damage stays and a fallen gate stays fallen for the deputy until repaired' (
        $damageGW1 -and $fallenGW1 -and $gateGT1.Mesh -eq 251 -and $gateGT1.Health -eq 100 -and !$scores68.Count)
    $leaderA.Map = $null; $winnerD7.SetValue($null, $null); $poleD7.SetValue($null, $null); $savedD7.Clear()
    $addressD7 = $war68.GetMethod('OtherPublicAddress', $all)
    function Earns-D7([string]$own, [string[]]$others) { $addressD7.Invoke($null, [object[]]@([Net.IPAddress]::Parse($own), [Net.IPAddress[]]@($others | ForEach-Object { [Net.IPAddress]::Parse($_) }))) }
    Check 'D7 silver for hits needs another public address' ((Earns-D7 '8.8.8.8' @('8.8.8.8','9.9.9.9')) -and !(Earns-D7 '8.8.8.8' @('8.8.8.8')) -and
        !(Earns-D7 '8.8.8.8' @('::ffff:8.8.8.8','192.168.1.5','127.0.0.1')) -and !(Earns-D7 '10.0.0.2' @('9.9.9.9')))
    foreach ($reservedD7 in @('198.18.0.0','198.19.255.255','::ffff:198.18.1.1','192.0.0.8','192.88.99.1',
            '192.0.2.1','198.51.100.1','203.0.113.1','2001:db8::1','2001:2::1','3fff:fff::1','2002::1')) {
        Check "D7 no pole silver with $reservedD7 on either side" (!(Earns-D7 $reservedD7 @('8.8.8.8')) -and
            !(Earns-D7 '8.8.8.8' @($reservedD7)))
    }
    Check 'D7 public addresses outside reserved prefixes still qualify' ((Earns-D7 '198.17.255.255' @('198.20.0.0')) -and
        (Earns-D7 '2001:4860:4860::8888' @('2001:db8::1','2606:4700:4700::1111')) -and (Earns-D7 '192.0.0.9' @('2001:3::1')))
    $boardD7 = [Activator]::CreateInstance($game.GetType('Albetros.Game.EventScores', $true), $true)
    $viewersD7 = (Find-Field $boardD7.GetType() 'viewers').GetValue($boardD7)
    [void]$viewersD7.Add($leaderA); [void]$viewersD7.Add($leaderB)
    $dropD7 = $boardD7.GetType().GetMethod('Drop', $all)
    $filterD7 = { param($p) $p.GuildId -eq 7001 } -as $dropD7.GetParameters()[0].ParameterType
    [void]$dropD7.Invoke($boardD7, [object[]]@($filterD7.PSObject.BaseObject))
    Check 'D7 only who leaves loses the point list' ($viewersD7.Count -eq 1 -and $viewersD7.Contains($leaderB))
    $winnerD7.SetValue($null, $aD7)
    $poleD7.SetValue($null, $aD7)
    $freeD7 = $war68.GetMethod('RidesFree', $all)
    $tripD7 = $service.GetMethod('For', $all).Invoke($null, [object[]]@([uint32]101611, [uint32]1, [int16]0))
    $giftD7 = $service.GetMethod('Free', $all).Invoke($tripD7, $null)
    Check 'D7 conductor is free for the winner holding the pole and 1000 for others' ($freeD7.Invoke($null, @($aD7)) -and !$freeD7.Invoke($null, @($cD7)) -and !$freeD7.Invoke($null, @($null)) -and
        (Find-Field $service 'Cost').GetValue($tripD7) -eq 1000 -and (Find-Field $service 'Cost').GetValue($giftD7) -eq 0 -and
        (Find-Field $service 'Map').GetValue($giftD7) -eq 1214 -and $service.GetMethod('CanAfford', $all).Invoke($giftD7, @([uint32]0)))
    # Part 3: the 1109 frame as the client reads it, and the teleporters of the four conductors.
    $spawnD7 = $game.GetType('Albetros.Game.Packet.SpawnSob', $true)
    function Frame-D7([string]$name) {
        $sob = [Activator]::CreateInstance($game.GetType('Albetros.Game.SOB', $true))
        $sob.UID = 6700; $sob.MaxHP = 20000000; $sob.Health = 1234567; $sob.Mesh = 1137; $sob.Flag = 10; $sob.Name = $name
        $made = $spawnD7.GetMethod('Create', $all).Invoke($null, [object[]]@($sob.PSObject.BaseObject))
        [byte[]]$old = $spawnD7.GetMethod('op_Implicit', $all).Invoke($null, [object[]]@($made.PSObject.BaseObject))
        , [byte[]]$spawnD7.GetMethod('EncodeNative', $all).Invoke($null, [object[]](, $old))
    }
    [byte[]]$namedD7 = Frame-D7 'SecondD7'; [byte[]]$blankD7 = Frame-D7 'NONE'
    Check 'D7 the client finds name and health of the pole' ($namedD7.Length -eq 54 -and [BitConverter]::ToUInt16($namedD7, 0) -eq 46 -and [BitConverter]::ToUInt16($namedD7, 2) -eq 1109 -and
        [BitConverter]::ToUInt32($namedD7, 4) -eq 6700 -and [BitConverter]::ToUInt32($namedD7, 12) -eq 20000000 -and [BitConverter]::ToUInt32($namedD7, 16) -eq 1234567 -and
        [BitConverter]::ToUInt16($namedD7, 24) -eq 1137 -and [BitConverter]::ToUInt16($namedD7, 26) -eq 10 -and $namedD7[36] -eq 1 -and $namedD7[37] -eq 8 -and
        [Text.Encoding]::ASCII.GetString($namedD7, 38, 8) -ceq 'SecondD7' -and ($namedD7[30..35] -join '') -eq '000000')
    Check 'D7 a pole without a holder has an empty name list' ($blankD7.Length -eq 45 -and [BitConverter]::ToUInt16($blankD7, 0) -eq 37 -and $blankD7[36] -eq 0)
    $wayD7 = $game.GetType('Albetros.Game.GuildTeleporter', $true)
    function Way-D7([string]$name, [object[]]$values) { $wayD7.GetMethod($name, $all).Invoke($null, $values) }
    Check 'D7 options and items of the four teleporters' ((Way-D7 'Bought' @([uint32]101617, [uint32]21)) -eq 1 -and (Way-D7 'Bought' @([uint32]101611, [uint32]24)) -eq 4 -and
        (Way-D7 'Bought' @([uint32]101611, [uint32]25)) -eq 0 -and (Way-D7 'Bought' @([uint32]102063, [uint32]21)) -eq 0 -and
        (Way-D7 'Number' @([uint32]720021)) -eq 1 -and (Way-D7 'Number' @([uint32]720024)) -eq 4 -and (Way-D7 'Number' @([uint32]720025)) -eq 0 -and
        (@(1..4 | ForEach-Object { Way-D7 'Figure' @([int]$_) }) -join ' ') -eq '102093 102091 102097 102063')
    Check 'D7 maps without teleport take no teleporter' ((Way-D7 'MapAllows' @([uint32]0)) -and !(Way-D7 'MapAllows' @([uint32]2)) -and !(Way-D7 'MapAllows' @([uint32]64)))
    function Goal-D7 {
        $trip = $service.GetMethod('For', $all).Invoke($null, [object[]]@([uint32]101615, [uint32]1, [int16]0))
        $led = Way-D7 'Lead' @([uint32]101615, $trip.PSObject.BaseObject)
        $led = $service.GetMethod('Free', $all).Invoke($led, $null)
        (@('Map','X','Y') | ForEach-Object { (Find-Field $service $_).GetValue($led) }) -join ' '
    }
    $figureD7 = [Activator]::CreateInstance($game.GetType('Albetros.Game.Npc', $true)); $figureD7.UID = 102091
    $placeD7 = [Activator]::CreateInstance($floorMap, [object[]]@([uint32]7999, [uint32]7999)); $mapsEV.Add([uint32]7999, $placeD7)
    try {
        [void](Way-D7 'Loaded' @($figureD7.PSObject.BaseObject, [uint32]1000, [uint16]492, [uint16]669))
        $firstD7 = Goal-D7
        $wallsD7 = $kernel.GetField('DmapHandler', $all).GetValue($null).Maps

        $goalD7 = [Activator]::CreateInstance($figureD7.Location.GetType(), [object[]]@(492,669))
        Check 'D7 no placement without a walkable neighbour' ($null -eq (Way-D7 'Beside' @($placeD7.PSObject.BaseObject, [int]2, $goalD7.PSObject.BaseObject)))
        $wallsD7.Add(7999, $newMaps[1000])
        $tileD7 = Way-D7 'Beside' @($placeD7.PSObject.BaseObject, [int]2, $goalD7.PSObject.BaseObject)
        [void](Way-D7 'Move' @([int]2, [uint32]7999, [uint16]492, [uint16]669, $tileD7.PSObject.BaseObject))
        Check 'D7 the figure stands beside the conductor destination' ($firstD7 -eq '1000 492 669' -and (Goal-D7) -eq '7999 492 669' -and
            $figureD7.Location.Distance($goalD7) -eq 1 -and $placeD7.ValidLocation($figureD7.Location) -and
            [object]::ReferenceEquals($placeD7.Search([uint32]102091), $figureD7.PSObject.BaseObject))
        $figureD7.Location = $goalD7
        [void](Way-D7 'Loaded' @($figureD7.PSObject.BaseObject, [uint32]7999, [uint16]492, [uint16]669))
        [void](Way-D7 'RestoreFigures' @())
        Check 'D7 restart restores separate tiles' ((Goal-D7) -eq '7999 492 669' -and $figureD7.Location.Distance($goalD7) -eq 1)
    } finally {
        [void](Way-D7 'Loaded' @($figureD7.PSObject.BaseObject, [uint32]1000, [uint16]492, [uint16]669))
        [void]$wallsD7.Remove(7999)
        [void]$mapsEV.Remove([uint32]7999)
    }
    function Place-D7([string]$reject) {
        $db = New-Object FakeDb; if ($reject) { $db.RejectRead = $reject }
        $pay = $payType.GetConstructors($all)[0].Invoke([object[]]@([uint32]500, [uint32]1000, [uint32]500, [uint32]1000, $null))
        $write = $dbType.GetMethod('WriteTeleporterPlace', $all)
        $work = [Action[Data.IDbCommand]] { param($c) [void]$write.Invoke($null, [object[]]@($c.PSObject.BaseObject, [uint32]102091, [uint32]1002, [uint16]300, [uint16]278)) }.GetNewClosure()
        $r = $dbType.GetMethod('ExecuteWithPayment', $all).Invoke($null, [object[]]@($db.PSObject.BaseObject, [uint32]10000043, $pay.PSObject.BaseObject, $work, ([Func[bool]] { $true })))
        "$r/$($db.Done)/$(@($db.Log | Where-Object { $_ -match '^UPDATE Npcs SET Map=' }).Count)"
    }
    Check 'D7 the place is saved, and a missing figure undoes everything' ((Place-D7 '') -eq 'Committed/True/1' -and (Place-D7 'FROM Npcs') -eq 'Rejected/False/1')
    Check 'D7 a fund that is too small pays nothing' (!$aD7.GetType().GetMethod('SpendFunds', $all).Invoke($aD7, [object[]]@([uint32]100000, $false)) -and $aD7.Money -eq 0)
    Check 'D7 an empty fund gives nothing' ($aD7.GetType().GetMethod('TakeFunds', $all).Invoke($aD7, [object[]]@([uint32]10)) -eq 0 -and $aD7.Money -eq 0)
} finally {
    [void]$changeWarEV.Invoke($null, @($true))
    $winnerD7.SetValue($null, $null); $poleD7.SetValue($null, $null)
    foreach ($nameD7 in 'KeepWinner','KeepHolder','KeepVacant') { $war68.GetField($nameD7, $all).SetValue($null, $writesD7[$nameD7]) }
    $scores68.Clear(); $guildsD7.Clear(); $usersD7.Clear()
    [void]$mapsEV.Remove([uint32]1038)
}
$managerD7 = $game.GetType('Albetros.Game.Managers.GuildManager', $true)
$destroyD7 = $managerD7.GetMethod('DestroyGuild', $all)
$deleteD7 = $managerD7.GetField('SaveDeletion', $all)
$originalD7 = $deleteD7.GetValue($null)
try {
    $retryD7 = New-GuildD7 7004 'RetryD7'
    $attemptD7 = @{ count = 0 }
    $deleteD7.SetValue($null, ({ param($guild)
        $attemptD7.count++
        if ($attemptD7.count -ne 2 -or !$guild.DeleteFlag) { throw 'D7 deletion save' }
    }.GetNewClosure() -as $deleteD7.FieldType))
    $idsD7 = [object[]]@([uint32]7004, [uint32]0)
    Check 'D7 DestroyGuild rolls back a failed deletion save' (!$destroyD7.Invoke($null, $idsD7) -and
        !$retryD7.DeleteFlag -and $guildsD7.ContainsKey([uint32]7004) -and $attemptD7.count -eq 1)
    Check 'D7 DestroyGuild retries the save and finishes' ($destroyD7.Invoke($null, $idsD7) -and
        $retryD7.DeleteFlag -and !$guildsD7.ContainsKey([uint32]7004) -and $attemptD7.count -eq 2)
    $partialD7 = New-GuildD7 7005 'PartialD7'
    $partialD7.DeleteFlag = $true
    Check 'D7 DestroyGuild resumes after a saved deletion without saving twice' (
        $destroyD7.Invoke($null, [object[]]@([uint32]7005, [uint32]0)) -and
        !$guildsD7.ContainsKey([uint32]7005) -and $attemptD7.count -eq 2)
} finally {
    $deleteD7.SetValue($null, $originalD7)
    $guildsD7.Clear()
}
$offhandHW2 = $equipType.GetMethod('OffhandClassRefusal', $all)
foreach ($jobHW2 in 'Warrior','Trojan','Ninja','Archer') {
    $idHW2 = if ($jobHW2 -eq 'Archer') { 613023 } else { 410005 }
    Check "HW2 $jobHW2 can replace the right weapon" (Fits $idHW2 'WeaponR' $jobHW2)
    Check "HW2 $jobHW2 second weapon" ((Fits $idHW2 'WeaponL' $jobHW2) -eq ($jobHW2 -ne 'Warrior'))
}
Check 'HW2 Archer knives fit together' ((Hands-HW1 613043 613023) -and (Fits 613043 'WeaponR' 'Archer'))
Check 'HW2 Warrior can replace the right weapon but gets an explanation for the left knife' (
    (Fits 613043 'WeaponR' 'Warrior') -and !(Fits 613023 'WeaponL' 'Warrior') -and
    $offhandHW2.Invoke($null,[object[]]@([uint32]613023,[Enum]::Parse($sortType,'Warrior'),5)) -eq 'Only Archers can hold a throwing knife in the left hand.')
$infoAS3.GetField('Profession',$all).SetValue($meAS3,[byte]25)
$infoAS3.GetField('FirstProfession',$all).SetValue($meAS3,[byte]15)
$infoAS3.GetField('PreviousProfession',$all).SetValue($meAS3,[byte]55)
[byte[]]$loginHW2 = $infoAS3.GetMethod('EncodeNative',$all).Invoke($null,[object[]]@($meAS3.PSObject.BaseObject,[uint32]100))
$pastHW2 = $playerType.GetMethod('NativePastJobs',$all).Invoke($null,[object[]]@([uint32]10000043,[byte]15,[byte]55))
[byte[]]$rawHW2 = $bytesAS1.Invoke($null,[object[]]@($pastHW2))
$framesHW2 = $updateAS1.GetMethod('EncodeNativeUpdates',$all).Invoke($null,(,$rawHW2))
Check 'HW2 rebirth and /pastjobs update the same two classes as login' (
    ($loginHW2[75..77] -join ',') -eq '25,15,55' -and $framesHW2.Count -eq 1 -and
    [BitConverter]::ToUInt32($framesHW2[0],8) -eq 10000043 -and
    [BitConverter]::ToUInt32($framesHW2[0],12) -eq 2 -and
    [BitConverter]::ToUInt32($framesHW2[0],16) -eq 51 -and
    [BitConverter]::ToUInt32($framesHW2[0],20) -eq $loginHW2[76] -and
    [BitConverter]::ToUInt32($framesHW2[0],44) -eq 50 -and
    [BitConverter]::ToUInt32($framesHW2[0],48) -eq $loginHW2[77] -and
    ([regex]::Matches($playerAS1,'Send\(NativePastJobs\(UID, FirstProfession, PreviousProfession\)\)')).Count -eq 2)
# HW2. Follow the single-UID Use path, not the explicit destination path at 7457F2.
# 743EE5 branches over the message on success. These requirements precede hand selection.
Check 'HW2 Use checks both stat words and proficiency before choosing a hand' (
    (Call-AS3 0x6190EA) -eq 0x743DDA -and (Call-AS3 0x743EE5) -eq 0x742611 -and
    (Bytes-AS3 0x743EEA 4) -eq '3B C3 75 3A' -and (Call-AS3 0x743F21) -eq 0x613F91 -and
    (Bytes-AS3 0x742783 4) -eq '0F B7 48 40' -and (Bytes-AS3 0x74278F 6) -eq '8B 97 14 06 00 00' -and
    (Bytes-AS3 0x7427A0 4) -eq '0F B7 48 42' -and (Bytes-AS3 0x7427AC 6) -eq '8B 97 1C 06 00 00' -and
    (Call-AS3 0x74282E) -eq 0x742003 -and (Bytes-AS3 0x74201E 8) -eq '0F B6 79 3D 85 FF 7F 14' -and
    (Call-AS3 0x742063) -eq 0x73D774 -and (Call-AS3 0x74206F) -eq 0x788D3F -and
    (Bytes-AS3 0x74207F 5) -eq '39 78 08 7C 12')
# Login +75 writes hero +944. Ordinary class requirements compare family and promotion.
Check 'HW2 Use compares the current class from login' (
    (Call-AS3 0x7D7351) -eq 0x676AA3 -and (Bytes-AS3 0x676AAF 6) -eq '89 B9 44 09 00 00' -and
    (Bytes-AS3 0x74283E 4) -eq '0F B6 40 3C' -and (Bytes-AS3 0x74286A 6) -eq '8B 87 44 09 00 00' -and
    (Bytes-AS3 0x7428A2 5) -eq '39 45 F0 0F 85' -and (Bytes-AS3 0x7428B1 5) -eq '3B 55 E8 0F 8C')
# 73C1EF groups 410005 and 613023 under case 4. Only case 5 starts by reading slot 5.
Check 'HW2 Use starts blades and knives in slot 4' (
    (Call-AS3 0x744074) -eq 0x73D70B -and (Call-AS3 0x73D70E) -eq 0x73C1EF -and
    (Bytes-AS3 0x73C2D3 13) -eq '83 E8 03 74 06 48 74 07 48 75 5D 6A 04' -and
    (Bytes-AS3 0x74469A 8) -eq 'D2 41 74 00 DE 41 74 00' -and
    (Bytes-AS3 0x7441D2 12) -eq 'C7 45 D0 04 00 00 00 E9 E1 01 00 00' -and
    (Bytes-AS3 0x7441DE 2) -eq '6A 05' -and (Call-AS3 0x7441E6) -eq 0x742925)
# Both tests use (itemID % 1000000) / 1000. A missing or different right weapon skips the write.
Check 'HW2 a second 613 knife selects slot 5 before 1009 Use' (
    (Bytes-AS3 0x7443CF 3) -eq '6A 05 5E' -and (Call-AS3 0x7443E4) -eq 0x73CFB3 -and
    (Bytes-AS3 0x73CFCA 5) -eq '2D 65 02 00 00' -and (Bytes-AS3 0x7443ED 2) -eq '6A 04' -and
    (Call-AS3 0x7443F5) -eq 0x742925 -and (Call-AS3 0x744405) -eq 0x73CFB3 -and
    (Bytes-AS3 0x74440A 7) -eq '85 C0 74 03 89 75 D0' -and
    (Bytes-AS3 0x7445AF 5) -eq '6A 04 FF 75 D0' -and (Call-AS3 0x7445BD) -eq 0x75A011 -and
    (Bytes-AS3 0x75A056 7) -eq '8B 4C 24 10 89 48 0C' -and (Call-AS3 0x7445CC) -eq 0x74D8C9)
# HW2. The UID-only caller excludes the 5BACC4 special case. The normal gear
# selection table at 624036 instead sends case 4 to the two-hand lookup.
Check 'HW2 ordinary weapon selection reads both hands and accepts current Warrior 25' (
    (Call-AS3 0x6190CD) -eq 0x5BACC4 -and (Bytes-AS3 0x6190D2 4) -eq '85 C0 75 1E' -and
    (Call-AS3 0x61F3FE) -eq 0x73D70B -and (Bytes-AS3 0x61F40D 7) -eq 'FF 24 85 36 40 62 00' -and
    (Bytes-AS3 0x624042 4) -eq '29 F4 61 00' -and (Bytes-AS3 0x61F42E 4) -eq '6A 04 5E 56' -and
    (Call-AS3 0x61F438) -eq 0x742925 -and (Bytes-AS3 0x61F446 4) -eq '6A 05 5F 57' -and
    (Call-AS3 0x61F453) -eq 0x742925 -and (Call-AS3 0x61F46D) -eq 0x6740BB -and
    (Bytes-AS3 0x6740BB 6) -eq '8B 81 44 09 00 00' -and
    (Bytes-AS3 0x6740CB 10) -eq '83 F8 14 72 05 83 F8 19 76 32' -and (Bytes-AS3 0x674107 3) -eq 'B0 01 C3')
# EDI starts at 5. An occupied left slot branches to mov edi,esi (4).
# Matching ordinary blades skip every special pair and keep EDI at 5.
Check 'HW2 empty left selects 5 for two blades while a shield selects 4' (
    (Call-AS3 0x61F47D) -eq 0x73D70B -and (Bytes-AS3 0x61F482 8) -eq '3B C6 0F 85 B0 00 00 00' -and
    (Call-AS3 0x61F48D) -eq 0x73CFD5 -and (Bytes-AS3 0x61F49A 12) -eq '39 85 58 FE FF FF 0F 85 94 00 00 00' -and
    (Bytes-AS3 0x61F53A 2) -eq '8B FE' -and (Call-AS3 0x61F4A9) -eq 0x73CFB3 -and
    (Call-AS3 0x61F4CD) -eq 0x73CFB3 -and (Call-AS3 0x61F4D9) -eq 0x73CE85 -and
    (Call-AS3 0x61F4F1) -eq 0x73CEA7 -and (Call-AS3 0x61F509) -eq 0x73CEC9 -and
    (Call-AS3 0x61F52D) -eq 0x73CEC9 -and (Bytes-AS3 0x61F532 4) -eq '85 C0 74 25' -and
    (Bytes-AS3 0x61F5D7 4) -eq '85 FF 75 45' -and (Bytes-AS3 0x61F632 6) -eq '50 57 8B 4D DC E8' -and
    (Call-AS3 0x61F637) -eq 0x7457F2)
# Both login and Job update write the same current class. After requirements,
# slot 5 tests (current % 1000) / 10 in {1,4,5,6,7,8}. No past job here.
Check 'HW2 explicit slot 5 applies a narrower current class test after requirements' (
    (Call-AS3 0x7C7F53) -eq 0x676AA3 -and (Call-AS3 0x745C85) -eq 0x742611 -and
    (Bytes-AS3 0x7459B7 3) -eq '6A 05 5E' -and (Call-AS3 0x745DD5) -eq 0x73D70B -and
    (Bytes-AS3 0x7467D6 4) -eq '44 5E 74 00' -and (Bytes-AS3 0x745E44 11) -eq '39 75 6C 0F 85 F1 02 00 00 6A 04' -and
    (Call-AS3 0x745E55) -eq 0x7446E2 -and (Call-AS3 0x745E65) -eq 0x73D70B -and
    (Bytes-AS3 0x745E6A 5) -eq '83 F8 04 75 74' -and (Call-AS3 0x745E71) -eq 0x674874 -and
    (Bytes-AS3 0x674874 5) -eq 'E9 15 F8 FF FF' -and
    (Bytes-AS3 0x67408E 24) -eq '8B 81 44 09 00 00 33 D2 B9 E8 03 00 00 F7 F1 6A 0A 59 8B C2 33 D2 F7 F1' -and
    (Bytes-AS3 0x6740A6 21) -eq '83 F8 01 74 0D 83 F8 03 76 05 83 F8 08 76 03 32 C0 C3 B0 01 C3')
# Warrior falls through the special weapon checks to a local message and
# returns false. A matching 613 pair jumps to the send path even for Warrior.
Check 'HW2 Warrior blade stops before Use but paired knives reach the server' (
    (Bytes-AS3 0x745E76 4) -eq '84 C0 74 69' -and (Call-AS3 0x745EEE) -eq 0x73CFF7 -and
    (Call-AS3 0x745F56) -eq 0x73CFB3 -and (Call-AS3 0x745F66) -eq 0x73CFB3 -and
    (Bytes-AS3 0x745F6B 4) -eq '85 C0 75 4D' -and (Call-AS3 0x745FC7) -eq 0x73CE85 -and
    (Call-AS3 0x746038) -eq 0x73CEA7 -and (Call-AS3 0x74609C) -eq 0x73CEC9 -and
    (Bytes-AS3 0x7460A1 8) -eq '85 C0 0F 84 75 03 00 00' -and
    (Bytes-AS3 0x73CFEC 5) -eq '2D 63 02 00 00' -and (Bytes-AS3 0x73D00E 5) -eq '2D 64 02 00 00' -and
    (Bytes-AS3 0x73CE9C 5) -eq '2D 66 02 00 00' -and (Bytes-AS3 0x73CEBE 5) -eq '2D 68 02 00 00' -and
    (Bytes-AS3 0x73CEE0 5) -eq '2D 69 02 00 00' -and
    (Call-AS3 0x746429) -eq 0x73CFF7 -and (Call-AS3 0x746435) -eq 0x73CFB3 -and
    (Bytes-AS3 0x74643A 8) -eq '85 C0 0F 84 C8 FC FF FF' -and
    (Call-AS3 0x746134) -eq 0x6176C2 -and (Bytes-AS3 0x746139 5) -eq 'E9 00 F9 FF FF' -and
    (Bytes-AS3 0x745A44 5) -eq 'E9 58 FF FF FF' -and (Bytes-AS3 0x7459A3 6) -eq '0F 84 EE 0D 00 00' -and
    (Bytes-AS3 0x7467A7 2) -eq '32 C0' -and (Bytes-AS3 0x746455 5) -eq 'E9 55 02 00 00' -and
    (Bytes-AS3 0x7466BE 5) -eq '6A 04 FF 75 6C' -and (Call-AS3 0x7466CC) -eq 0x75A011 -and
    (Call-AS3 0x7466DB) -eq 0x74D8C9)
# TW1: use distinct synthetic bonuses to catch swapped 1040 fields without a live database.
$resolveTW = $itemType.GetMethod('ResolveAddition', $all)
$dataTW = $itemType.GetField('ItemtypeData', $all)
$baseTW = [Nullable]::GetUnderlyingType($dataTW.FieldType)
$heroTW = New-Raw $playerType
$heroTW.Equipment = New-Raw (Find-Field $playerType 'Equipment').FieldType
$heroTW.Equipment.Owner = $heroTW
function Gear-TW([uint32]$id, [byte]$gem, $stats, $bonus) {
    $gear = Item 9001 $id 12 $false $false $false
    $gear.Gem1 = $gem
    $gear.Gem2 = $gem
    $raw = [Activator]::CreateInstance($baseTW)
    foreach ($key in $stats.Keys) { $baseTW.GetField($key).SetValue($raw, [uint16]$stats[$key]) }
    $dataTW.SetValue($gear, $raw)
    $script:bonusTW = [Activator]::CreateInstance($rowType62)
    foreach ($key in $bonus.Keys) { $rowType62.GetProperty($key).SetValue($script:bonusTW, [int16]$bonus[$key], $null) }
    $lookup = { param($type,$level) if ($level -eq 12) { $script:bonusTW } } -as $source62
    [void]$resolveTW.Invoke($gear, [object[]]@($lookup.PSObject.BaseObject))
    $gear
}
$heroTW.Equipment.Fan = Gear-TW 201009 103 @{AttackMax=1200;MagicAttack=1100} @{AttackMax=1800;MagicAttack=1700}
$heroTW.Equipment.Tower = Gear-TW 202009 123 @{MagicDefense=700} @{Defense=1500;MagicDefense=1400}
$heroTW.Equipment.Necklace = Gear-TW 120269 73 @{} @{Life=2553;Agility=17}
$heroTW.CalculateAttack()
$heroTW.CalculateAttack()
$packetTW = $stat.GetMethod('Create',$all).Invoke($null,[object[]]@($heroTW))
[byte[]]$legacyTW = $stat.GetMethod('op_Implicit',$all).Invoke($null,[object[]]@($packetTW))
[byte[]]$nativeTW = $stat.GetMethod('EncodeNative',$all).Invoke($null,[object[]]@($legacyTW,[uint32]77))
Check 'TW1 fresh plus life, accuracy, Tortoise and flat talisman points survive recalculation' (
    (Find-Field $playerType 'bonusHp').GetValue($heroTW) -eq 2553 -and
    ((48,64,104,108,112,116 | ForEach-Object { [BitConverter]::ToUInt32($nativeTW,$_) }) -join '/') -eq '17/12/4000/3800/2500/3100')
Check 'TW1 5987 receiver directly pushes native Tortoise, four final stats and accuracy' (
    ((0x79AA9D,0x79AAC5,0x79AAD9,0x79AAED,0x79AB01,0x79AB15 | ForEach-Object { Bytes-AS3 $_ 3 }) -join '/') -eq
    'FF 70 40/FF 70 68/FF 70 6C/FF 70 70/FF 70 74/FF 70 30')
$neckTW = $heroTW.Equipment.Necklace
$neckTW.Plus = 0
$heroTW.Equipment.Fan = $heroTW.Equipment.Tower = $null
$heroTW.CalculateAttack()
Check 'TW1 unequip and clear plus remove bonuses' ($null -eq $neckTW.AdditionData -and
    (Find-Field $playerType 'bonusHp').GetValue($heroTW) -eq 0 -and $heroTW.EquipmentAccuracy -eq 0 -and
    $heroTW.FinalDmgPlus -eq 0 -and $heroTW.FinalMagicDmgReduct -eq 0)
$neckTW.Plus = 12
$neckTW.StaticID = 120279
Check 'TW1 type change invalidates the cached row' ($null -eq $resolveTW.Invoke($neckTW,[object[]]@($none62.PSObject.BaseObject)))
$botTW = $botSK11.GetType('BotPlayer',$true)
[byte[]]$requestTW = $botTW.GetMethod('StatusRequest',$all).Invoke($null,[object[]]@([uint32]1000321))
$argsTW = [object[]]@($requestTW,[uint32]0)
$readTW = $botTW.GetMethod('StatusValues',$all)
foreach ($iTW in 1..32) { [BitConverter]::GetBytes([uint32](1000+$iTW)).CopyTo($requestTW,8+4*$iTW) }
Check 'TW1 bot reads native life, attack, defence and final bonuses only for the requested player' (
    $stat.GetMethod('TryDecodeNativeRequest',$all).Invoke($null,$argsTW) -and $argsTW[1] -eq 1000321 -and
    $readTW.Invoke($null,[object[]]@($requestTW,[uint32]1000321)) -eq '1001 1003 1004 1005 1024 1025 1026 1027' -and
    $null -eq $readTW.Invoke($null,[object[]]@($requestTW,[uint32]1001)))
$aloneTW = $botSK11.GetType('BotAnswer',$true).GetMethod('TowerAlone',$all)
$wornTW = '6000 400 390 3235 4000 3000 3100 3100'
Check 'TW1 bot fight proves the Tower only without the necklace' (
    $aloneTW.Invoke($null,[object[]]@($wornTW,'3447 400 390 53 4000 3000 3100 3100')) -and
    -not $aloneTW.Invoke($null,[object[]]@($wornTW,$wornTW)) -and
    -not $aloneTW.Invoke($null,[object[]]@($wornTW,'3447 400 390 2192 4000 3000 3100 3100')) -and
    -not $aloneTW.Invoke($null,[object[]]@($wornTW,'3447 400 390 53 4000 3000 0 0')))
# TW1: FullBackup itemtype and refinerytype, original PacketHandler 2076.
$canWearTW = $game.GetType('Albetros.Game.Calculations.Items',$true).GetMethod('CanEquip',$all)
$readyTW = $game.GetType('Albetros.Game.Calculations.Items',$true).GetMethod('TalismanReady',$all)
foreach ($slotTW in 'Fan','Tower') {
    $idTW = if ($slotTW -eq 'Fan') { 201009 } else { 202009 }
    $otherTW = if ($slotTW -eq 'Fan') { 'Tower' } else { 'Fan' }
    Check "TW1 $slotTW quality and slot limits" ((Fits ($idTW-6) $slotTW) -and (Fits $idTW $slotTW) -and
        -not (Fits ($idTW-7) $slotTW) -and -not (Fits ($idTW+1) $slotTW) -and -not (Fits $idTW $otherTW))
    foreach ($partTW in 0,110,120,121,139,150,151,152,160,421,444,500,555,900,201,202) {
        Check "TW1 $slotTW rejects refinery subtype $partTW" (-not $fitsRefinery.Invoke($null,[object[]]@([uint32]$partTW,[uint32]$idTW)))
    }
    $gearTW = Gear-TW $idTW 0 @{} @{}
    $rowTW = $dataTW.GetValue($gearTW)
    $reqTW = $rowTW.Requirements
    $reqTW.Level = [byte]100
    $rowTW.Requirements = $reqTW
    $dataTW.SetValue($gearTW,$rowTW)
    $argsWearTW = [object[]]@($heroTW,$gearTW)
    Set-Field $heroTW '_level' ([byte]99)
    Check "TW1 $slotTW below required level" (-not $readyTW.Invoke($null,$argsWearTW))
    Set-Field $heroTW '_level' ([byte]100)
    Check "TW1 $slotTW at required level" ($canWearTW.Invoke($null,$argsWearTW) -and $readyTW.Invoke($null,$argsWearTW))
    $gearTW.CurrentDura = 0
    Check "TW1 broken $slotTW cannot be equipped from the bag" (-not $readyTW.Invoke($null,$argsWearTW))
    Check "TW1 broken $slotTW passes the shared rule of swap and upgrade" ($canWearTW.Invoke($null,$argsWearTW))
}
$gameTW = Join-Path $PSScriptRoot '../src/ClassicEvolution.NativeBaseline/Game'
Check 'TW1 both ways from the bag ask for level and durability' (
    (Get-Content -Raw -LiteralPath "$gameTW/Structures/Equipment.cs") -match '!NativeEquipSlotAllowed\(item, loc\) \|\| !Calculations\.Items\.TalismanReady\(Owner, item\)\) return null;' -and
    (Get-Content -Raw -LiteralPath "$gameTW/Packet/PacketHandler.cs") -match 'CanEquip\(user, itm\) && Calculations\.Items\.TalismanReady\(user, itm\)\)\s+user\.Equipment\.EquipItem\(')
$heroTW.Equipment.Necklace = $null
$heroTW.Equipment.Fan = Gear-TW 201009 103 @{AttackMax=1200} @{AttackMax=1800;Life=50;Dodge=3}
$heroTW.Equipment.Tower = Gear-TW 202009 123 @{MagicDefense=700} @{MagicDefense=1400;Life=50;Dodge=3}
$heroTW.Equipment.Fan.Location = 10
$heroTW.Equipment.Tower.Location = 11
foreach ($gearTW in $heroTW.Equipment.Fan,$heroTW.Equipment.Tower) {
    $rowTW = $dataTW.GetValue($gearTW)
    $rowTW.Life = [int16]100; $rowTW.Mana = [int16]30; $rowTW.Dodge = [int16]4
    $dataTW.SetValue($gearTW,$rowTW)
    $gearTW.Bless = 7
    $gearTW.Enchant = 40
    $gearTW.CurrentDura = 0
}
function Worn-TW {
    $heroTW.CalculateAttack()
    @([Math]::Round($heroTW.BlessedPercentage*100)) + @('bonusHp','bonusMana','_dodge' | ForEach-Object { (Find-Field $playerType $_).GetValue($heroTW) }) -join '/'
}
Check 'TW1 broken talismans keep Bless, Enchant, life and mana and lose dodge' ((Worn-TW) -eq '14/380/60/0')
Check 'TW1 broken talismans lose all four final bonuses' ($heroTW.FinalDmgPlus -eq 0 -and $heroTW.FinalMagicDmgPlus -eq 0 -and
    $heroTW.FinalDmgReduct -eq 0 -and $heroTW.FinalMagicDmgReduct -eq 0)
# Isolated transaction and stat checks. BotWindowGear exercises Remote Repair through the server.
$writeTW = $playerType.GetMethod('AttributeWrite',$all)
foreach ($gearTW in $heroTW.Equipment.Fan,$heroTW.Equipment.Tower) {
    $rawTW = $gearTW.PSObject.BaseObject
    $changeTW = $changeType.GetConstructors($all)[0].Invoke([object[]]@($rawTW,$rawTW.Plus,$rawTW.Composition,$rawTW.SocketProgress,$null,$null,$null,$rawTW.MaximumDura,$null,$null,$null,$null)).PSObject.BaseObject
    $rowsTW = [Array]::CreateInstance($writeType,1)
    $rowsTW.SetValue($writeTW.Invoke($null,[object[]]@($rawTW,$changeTW)).PSObject.BaseObject,0)
    $dbTW = New-Object FakeDb
    $bagTW = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'
    $a = New-Object object[] 9; $a[0] = $dbTW.PSObject.BaseObject; $a[1] = [uint32]10000043; $a[2] = $bagTW.PSObject.BaseObject
    $a[3] = $rowsTW; $a[4] = [Func[bool]] { $true }
    $savedTW = $dbType.GetMethod('ExecuteInventoryTransaction',$all).Invoke($null,$a)
    Check "TW1 worn broken $($rawTW.StaticID) is repaired in the database" ("$savedTW/$($dbTW.Done)" -eq 'Committed/True' -and
        @($dbTW.Log | Where-Object { $_ -match '^UPDATE Items SET .*Dura=@newDura.* AND Position=@position' }).Count -eq 1)
    if ("$savedTW" -eq 'Committed') { $gearTW.CurrentDura = (Find-Field $changeType 'Dura').GetValue($changeTW) }
}
Check 'TW1 repaired talismans restore base, plus, gems and dodge' ((Worn-TW) -eq '14/380/60/14' -and
    $heroTW.FinalDmgPlus -eq 4000 -and $heroTW.FinalMagicDmgReduct -eq 3100)
Check 'TW1 a saved repair sets the durability and recalculates what is worn' (
    $playerAS1 -match 'w\.Item\.CurrentDura = w\.Attributes\.Dura;' -and $playerAS1 -match 'if \(equipped\)\s*\{\s*Recalculate\(\);')
$repairTW = $botSK11.GetType('BotAnswer',$true).GetMethod('TalismansRepaired',$all)
$brokenTW = '6000 400 390 3235 0 0 0 0'
Check 'TW1 Remote Repair requires all four bonuses to disappear and return for both players' (
    $repairTW.Invoke($null,[object[]]@($wornTW,$brokenTW,$wornTW,$wornTW)) -and
    -not $repairTW.Invoke($null,[object[]]@($wornTW,$wornTW,$wornTW,$wornTW)) -and
    -not $repairTW.Invoke($null,[object[]]@($wornTW,$brokenTW,$brokenTW,$wornTW)) -and
    -not $repairTW.Invoke($null,[object[]]@($wornTW,$brokenTW,$wornTW,$brokenTW)) -and
    -not $repairTW.Invoke($null,[object[]]@($wornTW,$brokenTW,'6000 400 390 3235 4000 3000 3100 0',$wornTW)))
# The gear swap: a broken or too high Fan or Tower on either side moves with the armor.
$heroTW.Map = New-Raw $floorMap
(Find-Field $playerType 'Inventory').SetValue($heroTW,[Activator]::CreateInstance($bagType,[object[]]@(40)))
$swapTW = $heroTW.Equipment.GetType().GetMethod('PlanNativeSwap',$all)
$moveTW = $game.GetType('Albetros.Game.Database+ItemPositionMove',$true)
function Swap-TW {
    $slots = [Activator]::CreateInstance($swapTW.GetParameters()[0].ParameterType)
    $moves = $swapTW.Invoke($heroTW.Equipment,[object[]]@($slots.PSObject.BaseObject))
    if ($null -eq $moves) { return 'refused' }
    @(foreach ($move in $moves) { '{0}:{1}>{2}' -f @('Uid','From','To' | ForEach-Object { $moveTW.GetField($_,$all).GetValue($move) }) }) -join ' '
}
foreach ($partTW in @('Armor',130009,3,11),@('ALTArmor',130009,23,12),@('Fan',201009,10,13),@('ALTFan',201009,30,14),@('Tower',202009,11,15),@('ALTTower',202009,31,16)) {
    $gearTW = Gear-TW $partTW[1] 0 @{} @{}
    $gearTW.Location = $partTW[2]
    $gearTW.UniqueID = $partTW[3]
    if ($partTW[1] -ne 130009) {
        $rowTW = $dataTW.GetValue($gearTW)
        $reqTW = $rowTW.Requirements
        $reqTW.Level = [byte]100
        $rowTW.Requirements = $reqTW
        $dataTW.SetValue($gearTW,$rowTW)
    }
    $heroTW.Equipment.($partTW[0]) = $gearTW
}
$allTW = '12:23>3 11:3>23 14:30>10 13:10>30 16:31>11 15:11>31'
Check 'TW1 sound gear swaps' ((Swap-TW) -eq $allTW)
foreach ($slotTW in 'Fan','ALTFan','Tower','ALTTower') {
    $heroTW.Equipment.$slotTW.CurrentDura = 0
    Check "TW1 a broken $slotTW does not stop the gear swap" ((Swap-TW) -eq $allTW)
    $heroTW.Equipment.$slotTW.CurrentDura = 10
}
Set-Field $heroTW '_level' ([byte]99)
Check 'TW1 a Fan and Tower above the level do not stop the gear swap' ((Swap-TW) -eq $allTW)
# SF1. Pinned MsgName switch at 7A7326, RoleEffect and PlayerWave.
$pictureSF = Encode StringPacket EncodeNative ($attackV1.GetMethod('SpiritFocusPicture',$all).Invoke($null,[object[]]@([uint32]10000048))) 77
$waveSF = Encode StringPacket EncodeNative ($attackV1.GetMethod('SpiritFocusSound',$all).Invoke($null,$null)) 77
$rankSF = [regex]::Match($magicAS,'(?m)^\[116700\]([^\[]+)').Value
Check 'SF1 one role effect on the caster from the five second rank' (
    $rankSF.Contains('IntoneDuration=5000') -and $rankSF.Contains('IntoneEffect=zf2-e058') -and
    (U16 $pictureSF 2) -eq 1015 -and (U32 $pictureSF 8) -eq 10000048 -and
    $pictureSF[12] -eq 10 -and $pictureSF[13] -eq 1 -and $pictureSF[14] -eq 8 -and
    [Text.Encoding]::ASCII.GetString($pictureSF,15,8) -ceq 'zf2-e058')
$wavSF = 'sound\Gathering.wav'
$endSF = 15 + $wavSF.Length
Check 'SF1 PlayerWave requires two strings at 7A783F and decrements count at 7A78CE' (
    $imageAS[0x7A7841-0x400C00] -eq 2 -and $imageAS[0x7A78CE-0x400C00] -eq 0x4E -and
    $rankSF.Contains('SoundOfTarget=' + $wavSF) -and (U16 $waveSF 2) -eq 1015 -and (U32 $waveSF 8) -eq 0 -and
    $waveSF[12] -eq 20 -and $waveSF[13] -eq 2 -and $waveSF[14] -eq $wavSF.Length -and
    [Text.Encoding]::ASCII.GetString($waveSF,15,$wavSF.Length) -ceq $wavSF -and
    $waveSF[$endSF] -eq 1 -and $waveSF[$endSF+1] -eq 49)
# Table 7A80AD starts at action 21. Case 24 calls 668743, which removes the effect by its name.
$stopSF = Encode StringPacket EncodeNative ($attackV1.GetMethod('SpiritFocusPictureEnd',$all).Invoke($null,[object[]]@([uint32]10000048))) 77
Check 'SF1 MsgName 24 removes the charge picture from the caster' (
    [BitConverter]::ToInt32($imageAS,(0x7A80AD-0x400C00+(24-21)*4)) -eq 0x7A7AA0 -and
    $imageAS[0x7A7AD5-0x400C00] -eq 0xE8 -and
    (0x7A7ADA + [BitConverter]::ToInt32($imageAS,(0x7A7AD6-0x400C00))) -eq 0x668743 -and
    $stopSF.Length -eq $pictureSF.Length -and $stopSF[12] -eq 24 -and
    @(0..($stopSF.Length-1) | Where-Object { $stopSF[$_] -ne $pictureSF[$_] }).Count -eq 1)
Check 'SF1 a broken charge ends its picture once, in order with the beginning' (
    $player16 -match 'private void CancelFocus\(\)\s*\{\s*if \([^\r\n]*Exchange\(ref focusReady, 0\) == 0\) return;\s*SendToScreen\(AttackProcessor\.SpiritFocusPictureEnd\(UID\), true\);' -and
    $player16 -match 'void BeginFocus\(int milliseconds\)\s*\{[^{}]*lock \(focusGate\)\s*\{\s*CancelFocus\(\);[^{}]*SendToScreen\(AttackProcessor\.SpiritFocusPicture\(UID\), true\);')
# VP1. Every button of the VIP window answers. The levels are those of Cn_Res.ini STR_VIP_BACK, _TRANSPORT, _BACK_TEAM and _TRANSPORT_TEAM.
$typeVP1 = $game.GetType('Albetros.Game.PacketHandler',$true)
function Ask-VP1([string]$what, [object[]]$with) { $typeVP1.GetMethod($what,$all).Invoke($null,$with) }
Check 'VP1 levels of City and Portal Teleport, alone and with the team' (
    (@(foreach ($teamVP1 in $false,$true) { foreach ($placeVP1 in 1,5,6,31) { Ask-VP1 'VipTravelLevel' @($teamVP1,[int]$placeVP1) } }) -join ',') -eq '2,2,3,3,3,3,6,6')
Check 'VP1 the warehouse of each city names its level' (
    (@(1002,1036,1000,1020,1015,1011,1213,1038 | ForEach-Object { Ask-VP1 'WarehouseLevel' @([uint32]$_) }) -join ',') -eq '1,1,2,3,4,5,6,0')
Check 'VP1 a level too low is told' (
    (Ask-VP1 'VipLevelRefusal' @('City Teleport',[byte]2,[byte]1)) -ceq 'City Teleport needs VIP level 2. Your VIP level is 1.' -and
    $null -eq (Ask-VP1 'VipLevelRefusal' @('City Teleport',[byte]2,[byte]2)))
$waitVP1 = @(foreach ($secondsVP1 in 180,129.2,61,60,1,0,-5) { "$(Ask-VP1 'VipWait' @('X',[TimeSpan]::FromSeconds($secondsVP1)))" }) -join '|'
Check 'VP1 the time left is told' ($waitVP1 -ceq ('X is not ready yet: 3 minutes left.|X is not ready yet: 2 minutes 10 seconds left.|' +
    'X is not ready yet: 1 minute 1 second left.|X is not ready yet: 1 minute left.|X is not ready yet: 1 second left.||'))
Check 'VP1 immediate teleport retry rounds up to three minutes' (
    (Ask-VP1 'VipWait' @('City Teleport',[TimeSpan]::FromSeconds(179.5))) -ceq 'City Teleport is not ready yet: 3 minutes left.' -and
    (Ask-VP1 'VipWait' @('Portal Teleport',[TimeSpan]::FromSeconds(179))) -ceq 'Portal Teleport is not ready yet: 2 minutes 59 seconds left.')
Check 'VP1 remote repair reports only eligible gear' (
    $player16.Contains('No eligible worn items need repair.') -and
    $loginFX1.Contains('All eligible worn equipment has been repaired.'))
Check 'VP1 refusals pass the half second limit of SendMessage and leave a line' (
    $loginFX1 -match 'void RefuseVip\(string what, string refusal\)\s*\{\s*Handler\.PlayJournal\.Write\(user, "vip",[^{}]*user\.TellAlways\(refusal\);' -and
    $player16 -match 'if \(!Jailed\) return false;\s*TellAlways\(')
# CDlgVip command map in .rdata, then the dynamic button dispatch in .text.
Check 'VP1 Check and Forums have separate local handlers' (
    [BitConverter]::ToInt32($imageAS,(0x9386A0-0x401400)) -eq 1570 -and
    [BitConverter]::ToInt32($imageAS,(0x9386AC-0x401400)) -eq 0x5B67A6 -and
    [BitConverter]::ToInt32($imageAS,(0x938670-0x401400)) -eq 1571 -and
    [BitConverter]::ToInt32($imageAS,(0x93867C-0x401400)) -eq 0x5B6725)
Check 'VP1 only buttons 0 1 4 5 6 branch to dialogs, the others exit' (
    [BitConverter]::ToString($imageAS,(0x5B6E0D-0x400C00),16) -ceq '74-49-49-74-23-83-E9-03-74-16-49-74-0B-49-75-48' -and
    [BitConverter]::ToString($imageAS,(0x5B6E65-0x400C00),5) -ceq '5F-5E-C2-04-00')
$infoVP1 = [IO.File]::ReadAllText((Join-Path $stageAS 'ini\Info.ini'))
Check 'VP1 the staged VIP Forums button opens only a blank page' (
    [BitConverter]::ToInt32($imageAS,(0x5B6FDA-0x400C00)) -eq 0x93871C -and
    [Text.Encoding]::ASCII.GetString($imageAS,(0x93871C-0x401400),5) -ceq 'Forum' -and
    $infoVP1 -match '(?m)^\[HttpLink\]\r?\nForum=about:blank\r?$')
# B4. 5987 Cn_Res.ini and the original three Praying Stones.
$boxesB4 = $game.GetType('Albetros.Game.Lottery',$true).GetMethod('DailyBoxes',$all)
$rosesB4 = $game.GetType('Albetros.Game.Player',$true).GetMethod('DailyRoses',$all)
$stoneB4 = $game.GetType('Albetros.Game.Handler',$true).GetMethod('StoneMinutes',$all)
foreach ($tierB4 in 0..6) {
    Check "B4 lottery and roses VIP $tierB4" (
        $boxesB4.Invoke($null,@([byte]$tierB4)) -eq @(10,20,30,40,50,60,70)[$tierB4] -and
        $rosesB4.Invoke($null,@([byte]$tierB4)) -eq @(1,2,3,5,10,15,30)[$tierB4])
    foreach ($daysB4 in 3,7,30) {
        Check "B4 stone $daysB4 days VIP $tierB4" (
            $stoneB4.Invoke($null,@($daysB4,[byte]$tierB4)) -eq $daysB4 * @(1440,1584,1656,1728,1872,1872,1872)[$tierB4])
    }
}
$sendB4 = $game.GetType('Albetros.Game.Database',$true).GetMethod('CommitDailyRoses',$all)
foreach ($usedB4 in 0,1) {
    $dbB4 = New-Object FakeDb
    $dbB4.Used = $usedB4
    $okB4 = $sendB4.Invoke($null,[object[]]@($dbB4.PSObject.BaseObject,[uint32]1001,'Sender',[uint32]1002,'Recipient',[uint32]30))
    $rowsB4 = @($dbB4.Log -like 'INSERT INTO bugs*').Count
    Check "B4 daily claim and credit together, used $usedB4" (
        ($usedB4 -eq 0 -and $okB4 -and $dbB4.Done -and $rowsB4 -eq 2) -or
        ($usedB4 -eq 1 -and !$okB4 -and $dbB4.RolledBack -and !$dbB4.Done -and $rowsB4 -eq 0))
}
# B5 Albetros 1019 and ItemRefinery, 5987 STR_VIP_Friendadd and STR_VIP_TIME_EXTEND.
$friendsB5 = $game.GetType('Albetros.Game.Player',$true).GetMethod('FriendLimit',$all)
$termB5 = $game.GetType('Albetros.Game.Structures+ItemRefinery',$true).GetMethod('TermDays',$all)
foreach ($tierB5 in 0..6) {
    Check "B5 friend and enemy capacity VIP $tierB5" (
        $friendsB5.Invoke($null,@([byte]$tierB5)) -eq @(50,55,60,70,80,90,100)[$tierB5])
    Check "B5 refinery and purification days VIP $tierB5" (
        $termB5.Invoke($null,@([byte]$tierB5)) -eq @(7,8,9,11,14,14,14)[$tierB5])
}
$trainingB5 = $game.GetType('Albetros.Game.Player',$true).GetMethod('OfflineTrainingTime',$all)
$queryB5 = [byte[]]::new(24)
[BitConverter]::GetBytes([uint16]16).CopyTo($queryB5,0)
[BitConverter]::GetBytes([uint16]2044).CopyTo($queryB5,2)
[BitConverter]::GetBytes([uint64]::MaxValue).CopyTo($queryB5,8)
function Read-B5Training([byte]$tier,[int]$seconds,[int]$blessed) {
    return ,$trainingB5.Invoke($null,[object[]]@($queryB5,$tier,[TimeSpan]::FromSeconds($seconds),[TimeSpan]::FromSeconds($blessed)))
}
foreach ($tierB5 in 0..6) {
    $replyB5 = Read-B5Training $tierB5 10000 100000
    Check "B5 training cap VIP $tierB5" ($replyB5.Length -eq 24 -and
        [BitConverter]::ToUInt16($replyB5,0) -eq 16 -and [BitConverter]::ToUInt16($replyB5,2) -eq 2044 -and
        [BitConverter]::ToUInt32($replyB5,4) -eq 0 -and
        [BitConverter]::ToUInt64($replyB5,8) -eq @(900,960,1020,1080,1140,1260,1440)[$tierB5])
}
Check 'B5 training accrual and blessing expiry' (
    [BitConverter]::ToUInt64((Read-B5Training 6 65 6000),8) -eq 10 -and
    [BitConverter]::ToUInt64((Read-B5Training 6 600 119),8) -eq 1 -and
    [BitConverter]::ToUInt64((Read-B5Training 6 600 -1),8) -eq 0)
$queryB5[4] = 1
Check 'B5 entry is not a time query' ($null -eq (Read-B5Training 6 600 6000))
$queryB5[4] = 0
$queryB5[0] = 15
Check 'B5 reject malformed training query' ($null -eq (Read-B5Training 6 600 6000))
$elapsedB5 = $trainingB5.DeclaringType.GetMethod('TrainingElapsed',$all)
$rewardB5 = $trainingB5.DeclaringType.GetMethod('TrainingReward',$all)
$infoB5 = $trainingB5.DeclaringType.GetMethod('TrainingInfo',$all)
function Get-B5Elapsed([long]$start,[int]$budget,[int]$used,[long]$login) {
    $elapsedB5.Invoke($null,[object[]]@($start,$budget,$used,$login))
}
$tickB5 = [TimeSpan]::TicksPerMinute
Check 'B5 offline whole minutes and clock rollback' (
    (Get-B5Elapsed 1 900 0 ($tickB5 * 2)) -eq 1 -and
    (Get-B5Elapsed 100 900 0 99) -eq 0)
Check 'B5 offline cap and pending claim frozen through reconnect' (
    (Get-B5Elapsed 1 1440 0 ($tickB5 * 1500)) -eq 1440 -and
    (Get-B5Elapsed 0 900 321 ($tickB5 * 1500)) -eq 321 -and
    (Get-B5Elapsed 0 900 901 1) -eq -1 -and
    (Get-B5Elapsed 1 1441 0 2) -eq -1)
Check 'B5 offline five balls per eight hours' (
    $rewardB5.Invoke($null,[object[]]@(1)) -eq 6 -and
    $rewardB5.Invoke($null,[object[]]@(480)) -eq 3000 -and
    $rewardB5.Invoke($null,[object[]]@(1440)) -eq 9000)
$previewB5 = $infoB5.Invoke($null,[object[]]@(480,1260,107,2500000))
Check 'B5 training preview used remaining level progress' ($previewB5.Length -eq 24 -and
    [BitConverter]::ToUInt16($previewB5,0) -eq 16 -and [BitConverter]::ToUInt16($previewB5,2) -eq 2043 -and
    [BitConverter]::ToUInt16($previewB5,4) -eq 480 -and [BitConverter]::ToUInt16($previewB5,6) -eq 780 -and
    [BitConverter]::ToInt32($previewB5,8) -eq 107 -and [BitConverter]::ToInt32($previewB5,12) -eq 2500000)
$roomB5 = New-Raw $playerType
$cipherFX14.SetValue($roomB5, (New-Raw $cipherFX14.FieldType))
$roomB5.MapID = 1002
$roomB5.X = 438
$roomB5.Y = 382
$enterB5 = $playerType.GetMethod('EnterTrainingRoom',$all)
$enterB5.Invoke($roomB5,$null)
$enterB5.Invoke($roomB5,$null)
$landingB5 = [object[]]@($roomB5.PSObject.BaseObject,[uint32]0,[uint16]0,[uint16]0,[uint32]0)
$snapshotEX1.Invoke($null,$landingB5)
Check 'B5 training login and autosave preserve the original return tile' (
    $roomB5.MapID -eq 601 -and $roomB5.X -eq 61 -and $roomB5.Y -eq 54 -and
    ($landingB5[1..3] -join ' ') -eq '1002 438 382')
$roomB5.MapID = 1010
$roomB5.X = 200
$roomB5.Y = 201
$snapshotEX1.Invoke($null,$landingB5)
Check 'B5 after leaving training saves follow the player again' (($landingB5[1..3] -join ' ') -eq '1010 200 201')
Check 'B5 1152 option 5 quotes entry cost via 8 or exit via 255 after the level check' (
    $npcFX12 -match 'npcID==1152 && \(linkBack==5 \|\| linkBack==8\)\)\s*\{\s*if\(!CanEnterLabyrinth\(user.Level\)\)\s*\{[^}]*return;\s*\}\s*if\(linkBack==5\)\s*\{\s*NpcServices.Page\(user,63,LabyrinthPrice\(user.VirtuePoints\),\s*"Enter the Labyrinth",8,"Maybe later",255\);\s*return;')
$buildB5 = Join-Path $PSScriptRoot "..\$relayOutput"
$iniB5 = if ($relayOutput -eq 'build-next') { "$buildB5\Client\ini" } else { 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client\ini' }
$pinsB5 = @{
    'Cn_Res.ini' = 'D507F36916A233882B1D71875E52C4A27998B3FBAC873CE6CE6ED10F8C6F8470'
    'StrRes.ini' = 'A90576375973C3B8FA9F40C61A9E902D5C6EE078258281E78CE41A222E85A6BA'
}
foreach ($nameB5 in $pinsB5.Keys) {
    $fileB5 = Join-Path $iniB5 $nameB5
    $hashB5 = (Get-FileHash -LiteralPath $fileB5 -Algorithm SHA256).Hash
    Check "B5 $nameB5 clean bulletin output pinned for players" (
        $hashB5 -eq $pinsB5[$nameB5] -and !(Select-String -LiteralPath $fileB5 -SimpleMatch 'newgenerationco.com') -and
        @(Select-String -LiteralPath "$buildB5\ClassicEvolution.Launcher\original-client-manifest.txt" -SimpleMatch "$hashB5|ini\$nameB5").Count -eq 1)
}
$citiesB5 = 'Twin City','Market','Desert City','Ape City','Bird Island','Phoenix Castle','Stone City'
foreach ($tierB5 in 1..6) {
    $warehousesB5 = 'Remote warehouses in ' + ($citiesB5[0..$tierB5] -join ', ') + '.'
    foreach ($keyB5 in @((11327+$tierB5),(11333+$tierB5))) {
        $lineB5 = @(Select-String -LiteralPath "$iniB5\StrRes.ini" -Pattern "^$keyB5=Level $tierB5 VIP:.*Labyrinth entry costs 2,000 Virtue Points from level 70\.$")
        Check "B5 warehouse cities and Labyrinth on page $keyB5" ($lineB5.Count -eq 1 -and $lineB5[0].Line.Contains($warehousesB5))
        Check "B5 VIP barber help $keyB5" ($lineB5.Count -eq 1 -and $lineB5[0].Line.Contains('VIP cut and dye') -eq ($tierB5 -ge 4))
    }
}
Check 'B5 seven priced Labyrinth tips' (@(Select-String -LiteralPath "$iniB5\Cn_Res.ini" -Pattern '^STR_VIP_MINE_[1-7]=Labyrinth entry costs 2,000 Virtue Points from level 70\.$').Count -eq 7)
$vipCutB5 = $barberVP2.GetMethod('ForVipBarber',$all)
$vipDyeB5 = $barberVP2.GetMethod('VipBarberDye',$all)
foreach ($linkB5 in 59..95) {
    $colourB5 = 3 + [Math]::Floor(($linkB5-60)/5)
    $lookB5 = [uint16]($colourB5*100+47+($linkB5-60)%5)
    $oldB5 = if ($colourB5 -eq 3) { 410 } else { 310 }
    foreach ($tierB5 in 3,4,6) {
        $argsB5 = [object[]]@([uint32]$linkB5,[byte]$tierB5,[byte]10,[byte]30,[uint16]$oldB5)
        $planB5 = $vipCutB5.Invoke($null,$argsB5)
        if ($tierB5 -lt 4 -or $linkB5 -lt 60 -or $linkB5 -gt 94) {
            Check "B5 reject barber $linkB5 VIP $tierB5" ($null -eq $planB5)
            continue
        }
        Check "B5 VIP look $lookB5 tier $tierB5" ($null -ne $planB5 -and
            $barberVP2.GetField('NewHair',$all).GetValue($planB5) -eq $lookB5 -and
            $vipDyeB5.Invoke($null,@([uint32](50+$colourB5))) -eq (1060000+10*$colourB5) -and
            $repairVP2.Invoke($null,@($lookB5)) -eq $lookB5)
        $argsB5[4] = $lookB5
        Check "B5 no duplicate dye $lookB5" ($null -eq $vipCutB5.Invoke($null,$argsB5))
    }
}
$mallIC1 = [IO.File]::ReadAllText("$iniP12\emoneyshopv2.ini")
$stockMA1 = ($mallIC1 -split '(?m)^\[recommend\]')[0]
Check 'MA1 ToughDrill appears once immediately after the Meteor' (
    [regex]::Matches($stockMA1,'(?m)^1200005 ').Count -eq 1 -and $stockMA1 -match '(?m)^1088001 [^\n]*\n1200005 item .*Socket')
$iconsIC1 = 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client\ani\ItemMinIcon.Ani'
Check 'IC1 first mall recommendation has a 5987 icon and is sold' (
    $mallIC1 -match '(?m)^\[recommend\]\r?\nAmount=9\r?\nItem0=700073 item\|hot\r?\nItem1=725067 ' -and
    (Sells 2888 700073) -and (Select-String -LiteralPath $iconsIC1 -Pattern '^\[Item700073\]$' -Quiet))
$artIC1 = @(& "$PSScriptRoot\Measure-StatusArt.ps1" $stageAS)
$knownIC1 = @{ '33'='Income0'; '34'='Income0'; '35'='Income100' }
$gapsIC1 = @($artIC1 | Where-Object NoLooseFile)
foreach ($gapIC1 in $gapsIC1) { "IC1 no loose file, packages unchecked [$($gapIC1.Id)] $($gapIC1.NoLooseFile)" }
Check 'IC1 loose status art has no item placeholder and only anti-addiction icons may lack loose files (packages unchecked)' (
    $artIC1.Count -ge 83 -and !($artIC1 | Where-Object Defaults) -and
    !($gapsIC1 | Where-Object { $_.Art -ne $knownIC1[$_.Id] -or ($_.NoLooseFile -join ',') -ne "Data/Pic/Antiaddict/$($_.Art).dds" }))
# 10017 type 25 loops over 192 flags at 7C77A3. GameData reads column four
# into RoleData+14C (1001DAA0), queried by vtable+5C (100123E4).
$roleIC1 = [IO.File]::ReadAllBytes("$stageAS\GameData.dll")
$tipsIC1 = foreach ($rowIC1 in [IO.File]::ReadLines("$stageAS\ini\statuseffect.ini")) {
    if ($rowIC1 -match '^\s*(\d+)\s+\S+\s+\S+\s+(-?\d+)' -and [int]$Matches[2] -ge 10000) {
        "$($Matches[1])=$([int]$Matches[2]-10000)"
    }
}
Check 'IC1 generic status flag lookup selects only Dragon Flow 148' (
    (0x7C77AB+[BitConverter]::ToInt32($imageAS,(0x7C77A7-0x400C00))) -eq 0x75D7F0 -and
    [BitConverter]::ToInt32($roleIC1,(0x2E32C+0x5C-0x1600)) -eq 0x100123E4 -and
    [BitConverter]::ToString($imageAS,(0x75D7FE-0x400C00),19) -eq 'FF-52-5C-3D-10-27-00-00-7D-04-83-C8-FF-C3-05-F0-D8-FF-FF' -and
    ($tipsIC1 -join ',') -eq '148=148' -and ($artIC1 | Where-Object Id -eq 148).Art -eq 'Blooddr')
# Separate MsgUserAttrib branches compare the client language to GBK Chinese
# and jump to 7C9326 on mismatch. Original Merchant=38 uses the next table.
$gatedIC1 = foreach ($typeIC1 in 32..35) {
    $vaIC1 = [BitConverter]::ToInt32($imageAS,(0x7C94AC-0x400C00+4*$typeIC1))
    $rawIC1 = $vaIC1-0x400C00
    if ([BitConverter]::ToInt32($imageAS,($rawIC1+7)) -eq 0x8FB2C8 -and
        [BitConverter]::ToString($imageAS,($rawIC1+18),4) -eq '85-C0-0F-85' -and
        $vaIC1+26+[BitConverter]::ToInt32($imageAS,($rawIC1+22)) -eq 0x7C9326) { $typeIC1 }
}
Check 'IC1 income updates are language gated separately from merchant 38 value 255' (
    ($gatedIC1 -join ',') -eq '32,33,34,35' -and
    [BitConverter]::ToString($imageAS,(0x8FB2C8-0x401400),5) -eq 'D6-D0-CE-C4-00' -and
    [BitConverter]::ToString($imageAS,(0x7C85E7-0x400C00),3) -eq '83-E9-26' -and
    [BitConverter]::ToInt32($imageAS,(0x7C9540-0x400C00)) -eq 0x7C87F1 -and
    [BitConverter]::ToString($imageAS,(0x7C87FD-0x400C00),12) -eq '81-F9-FF-00-00-00-75-04-3B-C3-74-13' -and
    [BitConverter]::ToString($imageAS,(0x7C881C-0x400C00),2) -eq '6A-3F')
# IC1: 75E845 reads Place.Col into +0C. 7639BC compares the left list
# count against it before calling 76081A. Neither arrow uses GUI.ini [0-3].
$controlIC1 = [IO.File]::ReadAllText("$stageAS\ani\Control.ani")
$arrowsIC1 = foreach ($vaIC1 in 0x760842,0x760856) {
    $ptrIC1 = [BitConverter]::ToInt32($imageAS,($vaIC1-0x400C00))
    $nameIC1 = [Text.Encoding]::ASCII.GetString($imageAS,($ptrIC1-0x401400),13)
    if ($controlIC1 -match "(?m)^\[$nameIC1\]\r?\nFrameAmount=2\r?\nFrame0=([^\r\n]+)" -and
        [IO.File]::Exists("$stageAS\$($Matches[1])")) { $nameIC1 }
}
Check 'IC1 status expansion after five columns has both arrow textures' (
    [IO.File]::ReadAllText("$stageAS\ini\StatusTips.ini") -match '(?m)^Col=5\r?$' -and
    [BitConverter]::ToString($imageAS,(0x7639BC-0x400C00),5) -eq '3B-46-0C-7E-0D' -and
    ($arrowsIC1 -join ',') -eq 'PublicSelectU,PublicSelectD')
# +0C on the individual icon is a display mode, not a packet flag or tip ID.
$overlayIC1 = [BitConverter]::ToInt32($imageAS,(0x760AE9-0x400C00))
Check 'IC1 mode 9 requests the flashing overlay and records its frame availability' (
    [BitConverter]::ToString($imageAS,(0x760A63-0x400C00),5) -eq '83-E8-09-74-5F' -and
    [Text.Encoding]::ASCII.GetString($imageAS,($overlayIC1-0x401400),12) -eq 'Icon_Glisten' -and
    $controlIC1 -match '(?m)^\[Icon_Glisten\]\r?\nFrameAmount=(\d+)')
"IC1 Icon_Glisten frames=$($Matches[1])"
# [0-3] gives only a rectangle in both layouts. Compare with NewGeneration before blaming the GUI swap.
$rectIC1 = foreach ($fileIC1 in 'D:\CQ GPT\conqer clients\-NewGeneration-\ini\GUI.ini',"$stageAS\ini\GUI.ini","$stageAS\ini\GUI800X600.ini") {
    if ([IO.File]::ReadAllText($fileIC1) -match '(?m)^\[0-3\]\r?\nx=(\d+)\r?\ny=(\d+)\r?\nw=20\r?\nh=20\s*\[') { "$($Matches[1]),$($Matches[2])" }
}
Check 'IC1 GUI 0-3 has no animation and retains the original rectangle' (($rectIC1 -join '/') -eq '610,650/610,650/464,490')
# 75E526 forwards argument two to 75D55C (+0C). Decode the preceding key push
# (register, imm8 or imm32). The Soul Shackle call pushes EBX, cleared at 7C6AC6.
$codeIC1 = [Text.Encoding]::GetEncoding(28591).GetString($imageAS)
$modesIC1 = foreach ($hitIC1 in [regex]::Matches($codeIC1,'[\xE8\xE9](?=...[\x00\xFF])','Singleline')) {
    $pIC1 = $hitIC1.Index
    if ($pIC1+0x400C05+[BitConverter]::ToInt32($imageAS,($pIC1+1)) -ne 0x75E526) { continue }
    $argIC1 = $pIC1-7
    if ($imageAS[$argIC1-2] -eq 0x6A) { $argIC1 -= 2 }
    elseif ($imageAS[$argIC1-5] -eq 0x68) { $argIC1 -= 5 }
    else { $argIC1-- }
    if ($imageAS[$argIC1-2] -eq 0x6A) { $imageAS[$argIC1-1] }
    elseif ($argIC1+0x400C00 -eq 0x7C86D6 -and $imageAS[$argIC1-1] -eq 0x53) { 'EBX' }
    else { 'unknown' }
}
Check 'IC1 direct status mode calls omit 9 and new icons start in mode 3' (
    ($modesIC1 -join ',') -eq '8,10,10,3,11,11,11,3,10,6,5,5,EBX,11,0,0,0' -and
    (Call-AS3 0x75E57F) -eq 0x75D55C -and (Call-AS3 0x761492) -eq 0x75D55C -and
    [BitConverter]::ToString($imageAS,(0x76148E-0x400C00),4) -eq '6A-FF-6A-03')
$relayUS3 = [IO.File]::ReadAllText("$PSScriptRoot\Relay.ps1")
Check 'US3 Relay moves part three and later behind waiting units' (
    $relayUS3.Contains('$rest = if ($part -lt 3) { $before + [string[]]@($next) + $after } else { $before + $after + [string[]]@($next) }'))
Check 'IC1 StatusTips 33-35 report no loose file, packages unchecked' (
    ($gapsIC1.Id -join ',') -eq '33,34,35' -and !($gapsIC1 | Where-Object { $_.PackagesChecked -ne $false }))
$openingMP = $services.GetMethod('MonthlyPkOpening',$all)
$noticeMP = $services.GetMethod('MonthlyPkNotice',$all)
$groupMP = $services.GetMethod('MonthlyPkGroup',$all)
$firstMP = [datetime]::new(2027,1,1,20,30,0)
$callsMP = -31..5 | Where-Object { $noticeMP.Invoke($null,[object[]]@($firstMP.AddMinutes($_))) }
Check 'MP1 first evening, three calls and five minutes to enter' (
    ($callsMP -join ',') -eq '-30,-5,0' -and
    $openingMP.Invoke($null,[object[]]@($firstMP.AddDays(-1))) -eq $firstMP -and
    $openingMP.Invoke($null,[object[]]@($firstMP.AddSeconds(299))) -eq $firstMP -and
    $openingMP.Invoke($null,[object[]]@($firstMP.AddMinutes(5))) -eq $firstMP.AddMonths(1))
Check 'MP1 four groups and verified practice as second choice' (
    ((1,99,100,119,120,129,130,140 | ForEach-Object { $groupMP.Invoke($null,[object[]]@([int]$_)) }) -join ',') -eq '1-99,1-99,100-119,100-119,120-129,120-129,130+,130+' -and
    $npcFX12.Contains('"Monthly PK Tournament", 2, "Practice against myself", 1'))
$changeMP = $services.GetMethod('ChangeMonthly',$all)
$signupMP = $services.GetMethod('MonthlySignup',$all)
$manualMP = $firstMP.AddDays(-2)
Check 'MP1 manual signup lasts five minutes and cannot be extended by another start' (
    $changeMP.Invoke($null,[object[]]@($true,$manualMP)) -and
    !$changeMP.Invoke($null,[object[]]@($true,$manualMP.AddMinutes(1))) -and
    $signupMP.Invoke($null,[object[]]@($manualMP.AddSeconds(299))) -eq $manualMP -and
    $signupMP.Invoke($null,[object[]]@($manualMP.AddMinutes(5))) -eq [datetime]::MinValue)
Check 'MP1 GM stop closes the scheduled signup for this month only' (
    $signupMP.Invoke($null,[object[]]@($firstMP)) -eq $firstMP -and
    $changeMP.Invoke($null,[object[]]@($false,$firstMP.AddMinutes(1))) -and
    $signupMP.Invoke($null,[object[]]@($firstMP.AddMinutes(2))) -eq [datetime]::MinValue -and
    $signupMP.Invoke($null,[object[]]@($firstMP.AddMonths(1))) -eq $firstMP.AddMonths(1))
$phaseMP = $services.GetMethod('MonthlyPhase',$all)
Check 'MP1 two entrants can fight at the bell and only a survivor wins' (
    $phaseMP.Invoke($null,[object[]]@($firstMP,$firstMP.AddSeconds(299),$false,2)) -eq 'waiting' -and
    $phaseMP.Invoke($null,[object[]]@($firstMP,$firstMP.AddMinutes(5),$false,2)) -eq 'fight' -and
    $phaseMP.Invoke($null,[object[]]@($firstMP,$firstMP.AddMinutes(5),$false,1)) -eq 'insufficient' -and
    $phaseMP.Invoke($null,[object[]]@($firstMP,$firstMP.AddMinutes(6),$true,1)) -eq 'champion' -and
    $phaseMP.Invoke($null,[object[]]@($firstMP,$firstMP.Date.AddDays(1),$true,2)) -eq 'timeout')
$titleMP = $services.GetMethod('MonthlyTitle',$all)
Check 'MP1 only the current champion holds the title for thirty days' (
    $titleMP.Invoke($null,[object[]]@([uint32]7,[uint32]7,[uint32]100,[uint32]2592099)) -and
    !$titleMP.Invoke($null,[object[]]@([uint32]7,[uint32]7,[uint32]100,[uint32]2592100)) -and
    !$titleMP.Invoke($null,[object[]]@([uint32]8,[uint32]7,[uint32]100,[uint32]101)))
$gemMP = $services.GetMethod('MonthlyGem',$all)
Check 'MP1 Super Dragon or Phoenix only after choosing a gem' (
    $gemMP.Invoke($null,@([uint32]5)) -eq 700013 -and $gemMP.Invoke($null,@([uint32]6)) -eq 700003 -and
    $gemMP.Invoke($null,@([uint32]4)) -eq 0)
$riseJM1 = $kernel.GetMethod('NativeJumpHeight', $all)
Check 'JM1 a rise of exactly 200 is allowed on foot and too high in flight' (
    $riseJM1.Invoke($null,@(1038,212,140,216,140,$false)) -and -not $riseJM1.Invoke($null,@(1038,212,140,216,140,$true)))
Check 'JM1 Dreamland accepts the logged rise of 80 but refuses the peak of 5000 between two lower islands' (
    $riseJM1.Invoke($null,@(1012,234,205,229,195,$false)) -and -not $riseJM1.Invoke($null,@(1012,135,123,147,123,$false)))
$waterPU2 = $r73[[uint16]30000]; $firePU2 = $r73[[uint16]10310][[byte]4]
$firePU2.UseMana = 5000; $firePU2.UseStamina = 100
[void]$ranksPU.Invoke($null,$null)
Check 'PU2 correct FullBackup HeavenBlade costs and load AzureShield ranks' (
    $firePU2.Power -eq 10000 -and $firePU2.Percent -eq 70 -and $firePU2.UseMana -eq 100 -and $firePU2.UseStamina -eq 30 -and
    $waterPU2[[byte]0].Duration -eq 30 -and $waterPU2[[byte]4].Duration -eq 60 -and $waterPU2[[byte]4].UseMana -eq 405)
$castPU2 = $monster11.BaseType.GetMethod('CastAzure',$all)
$hitPU2 = $monster11.BaseType.GetMethod('AbsorbAzure',$all)
$castPU2.Invoke($guard5,[object[]]@($waterPU2[[byte]0]))
Check 'PU2 Azure absorbs 1200 over two hits and passes the excess through' (
    $hitPU2.Invoke($guard5,@([uint32]700)) -eq 0 -and $guard5.ContainsFlag2('AzureShield') -and
    $hitPU2.Invoke($guard5,@([uint32]550)) -eq 50 -and !$guard5.ContainsFlag2('AzureShield'))
$snapshotAS3 = $program1.GetNestedType('KnifeState',[Reflection.BindingFlags]'NonPublic')
$fixtureAS3 = [Activator]::CreateInstance($snapshotAS3,$true)
$rememberAS3 = $snapshotAS3.GetMethod('RememberLevel',$all)
Check 'AS3 and TW1 keep the first level and experience for logout restore' (
    $rememberAS3.Invoke($fixtureAS3,@("stats 12 32 4 7 9 300 300 0 0`r`nexperience 5040`r`nstate TestBot1 class=45 level=11 life=300/300")) -eq 11 -and
    $rememberAS3.Invoke($fixtureAS3,@("stats 20 40 8 3 0 300 300 0 0`nexperience 6384`nstate TestBot1 class=45 level=14 life=300/300")) -eq 14 -and
    $snapshotAS3.GetField('WindowLevel',$all).GetValue($fixtureAS3) -eq 11 -and
    $snapshotAS3.GetField('WindowExperience',$all).GetValue($fixtureAS3) -eq 5040)
$earlyBT = $snapshotAS3.GetMethod('NeedsLevelOnly',$all)
Check 'JL1 interruption restores the saved level and XP before either snapshot' (
    $earlyBT.Invoke($fixtureAS3,@($false)) -and $earlyBT.Invoke($fixtureAS3,@($true)) -and
    !$earlyBT.Invoke([Activator]::CreateInstance($snapshotAS3,$true),@($false)) -and
    $botAS3.Contains('if(mine && knifeState.NeedsLevelOnly(knifeSkills!=null))') -and
    $botAS3.Contains('string fields=BindAttributes(q);'))
$mapBT = $program1.GetMethod('BotDropMap',$all)
Check 'CF1 jail return and original drop bind pickup and escrow to the same map' (
    $mapBT.Invoke($null,@($true)) -eq 6000 -and $mapBT.Invoke($null,@($false)) -eq 1004 -and
    $botAS3.Contains('q.Parameters.AddWithValue("@map",map);') -and
    $botAS3.Contains('goTo(who,step+": to the thing",g.Groups[3].Value,g.Groups[4].Value,map)'))
Check 'AS3 caps level before monster combat and restores it before PvP' (
    $skillsAS3 -match '(?s)"/level 140".*?all\(" on a monster".*?"/level "\+rank.*?all\(" on a player"')
Check 'PT1 verifies arrival then reads the Conductress from the full state before talking' (
    $botAS3 -match 'map=1015 x=791 y=568 .*"/map 791 568 1015".*&&\s+act\(0,"PT1 beside Conductress","\^npc 10056 ",new\[\]\{"state"\}\) &&\s+act\(0,"PT1 page of Conductress".*"npc 10056"')
Check 'AS2 verifies plain attack strength after Focus is ready and immediately before MortalWound' (
    $botAS3 -match 'SF1 ready on arrival.*\s*(?://[^\n]*\s*)*act\(0,"AS2 restore strength before focused hit".*Attack: 414-447 .*"/str 275".*\s+double focused=wound\("AS2 MortalWound with SpiritFocus"')
$sparkOffAS3 = $program1.GetMethod('BotSparkOff',$all)
foreach ($damageAS3 in 0,1) {
    $probeAS3 = @{ clicks=0; accepted=$null }
    $askAS3 = [Func[string,string]]{ param($line)
        if ($line -eq 'form') {
            $third = if ($probeAS3.clicks) { 131072 } else { 655360 }
            return "form 45 third=$third`r`nstate TestBot1 map=1039 x=473 y=522 level=10 life=300/300 money=4000 cp=0 bag=1"
        }
        if ($line -eq 'skill 11590') { $probeAS3.clicks++ }
        if ($line -eq 'wait 1500') { return "hit 45 to 45 action=24 skill=11590 damage=$damageAS3" }
        return 'state TestBot1 map=1039 x=473 y=522 level=10 money=4000 cp=0 bag=1'
    }
    $noteAS3 = [Func[bool,string,string,bool]]{ param($ok,$step,$answer) $probeAS3.accepted=$ok; return $ok }
    $sparkOffAS3.Invoke($null,[object[]]@($askAS3,$noteAS3,'45','off'))
    Check "AS3 one click with delayed KineticSpark damage=$damageAS3" ($probeAS3.clicks -eq 1 -and $probeAS3.accepted -eq ($damageAS3 -eq 0))
    $begunAS3 = $askAS3.Invoke('skill 11590')
    $activeAS3 = $program1.GetMethod('BotSparkToggle',$all).Invoke($null,[object[]]@($askAS3,$noteAS3,'45','on',$begunAS3,$true))
    Check "AS3 throws require Spark activation damage=$damageAS3" ($activeAS3 -eq ($damageAS3 -eq 1) -and $probeAS3.clicks -eq 2)
}
$surviveAS3 = $program1.GetMethod('BotStormSurvival',$all)
$aliveAS3 = "pk 10000045 points=0 name=white life=25 reborn=0`r`nstate TestBot1 map=1020 class=45 level=140 life=25/6756 mana=0"
Check 'AS3 requires survival and retained life capacity after the storm' (
    $surviveAS3.Invoke($null,@($aliveAS3)) -and
    !$surviveAS3.Invoke($null,@($aliveAS3.Replace('/6756','/300'))) -and
    !$surviveAS3.Invoke($null,@($aliveAS3.Replace('life=25','life=0'))))
Check 'AS3 records death before timed city revive and verifies a living return to Twin City' (
    $skillsAS3 -match '(?s)note\(BotStormSurvival\(alive\).*?if\(BotAnswer.Life\(alive\)==0\)\s*\{\s*ask\("wait 20000"\).*?if\(!act\(0,[^\n]+life=\[1-9\][^\n]+"cityrevive"[^\n]+return;.*?away from the Macaques[^\n]+map=1002 x=300 y=278 .*?life=\[1-9\][^\n]+return;\s*exitFailed=false;')
Check 'AS3 only city revival recasts and verifies PathOfShadow before further knife attacks' (
    $skillsAS3 -match '(?s)bool revived=false;.*?"cityrevive"[^\n]+return;\s*revived=true;\s*\}.*?away from the Macaques.*?if\(revived\)\s*\{.*?"skill 11620".*?third=131072.*?exitFailed=true;' -and
    $skillsAS3 -match '(?s)strike\(label\+": DaggerStorm".*?if\(exitFailed\) return;.*?cast\("skill 11590"\)')
$sparkFormAS3 = $program1.GetMethod('BotSparkForm',$all)
$liveSparkAS3 = "form 45 third=655360`r`nstate TestBot1 map=1020 x=797 y=598 level=14 life=300/300 money=4000 cp=0 bag=0"
Check 'AS3 Spark off requires a living knife user and a real flag transition' (
    $sparkFormAS3.Invoke($null,@($liveSparkAS3,'45',$true)) -and
    !$sparkFormAS3.Invoke($null,@($liveSparkAS3.Replace('life=300','life=0'),'45',$true)) -and
    !$sparkFormAS3.Invoke($null,@($liveSparkAS3,'45',$false)) -and
    !$sparkFormAS3.Invoke($null,@($liveSparkAS3.Replace('655360','0'),'45',$false)))
$restoreAS3 = $program1.GetMethod('BotArcherRestored',$all)
$healthyAS3 = "stats 0 32 4 0 0 252 252 0 0`r`nstate TestBot1 map=1002 x=300 y=278 class=45 level=11 life=252/252 mana=0 money=4000 cp=0 bag=1"
$deadAS3 = "text 2005 SYSTEM: /vit: not possible now.`r`nstats 10 34 5 0 0 0 300 0 0`r`nstate TestBot1 map=1020 x=797 y=598 class=45 level=14 life=0/300 mana=0 money=4000 cp=0 bag=0"
Check 'AS3 requires a living restored Archer before PvP even when a rejected command returns state' (
    $restoreAS3.Invoke($null,@($healthyAS3,$healthyAS3,$healthyAS3,11)) -and
    !$restoreAS3.Invoke($null,@($healthyAS3,$deadAS3,$healthyAS3,11)) -and
    !$restoreAS3.Invoke($null,@($healthyAS3,$healthyAS3,$deadAS3,11)) -and
    !$restoreAS3.Invoke($null,@($healthyAS3,$healthyAS3,$healthyAS3.Replace('32 4 ','32 5 '),11)))
$arrivalAS3 = $program1.GetMethod('BotArenaArrival',$all)
$arenaAS3 = "text 2005 SYSTEM: Teleport successful." + [Environment]::NewLine + $healthyAS3.Replace('1002 x=300 y=278','1005 x=51 y=71')
Check 'AS3 arena requires an accepted teleport and a living bot on the requested tile' (
    $arrivalAS3.Invoke($null,@($arenaAS3,51,71)) -and
    !$arrivalAS3.Invoke($null,@($arenaAS3,52,71)) -and
    !$arrivalAS3.Invoke($null,@($arenaAS3.Replace('life=252','life=0'),51,71)) -and
    !$arrivalAS3.Invoke($null,@($arenaAS3.Replace('successful.','rejected: invalid destination or character state.'),51,71)))
$stakeMoveAS3 = $program1.GetMethod('BotMapArrival',$all)
$tileAS3 = '1039 x=473 y=522'
$backAS3 = $arenaAS3.Replace('1005 x=51 y=71',$tileAS3)
Check 'AS3 stake return requires a living arrival and rejects stale success' (
    $stakeMoveAS3.Invoke($null,@($backAS3,$tileAS3)) -and
    !$stakeMoveAS3.Invoke($null,@($backAS3.Replace('life=252','life=0'),$tileAS3)) -and
    !$stakeMoveAS3.Invoke($null,@(($backAS3+[Environment]::NewLine+$deadAS3),$tileAS3)))
Check 'AS3 records death and revives before moving back to the stake' (
    $botAS3 -match '(?s)AS3 alive before stake return.*?if\(life==0\).*?wait 20000.*?cityrevive.*?BotMapArrival\(move,.*?if\(!returned\) goto RestoreKnives;.*?BotSparkForm\(stakeForm,own,false\).*?AS2 charge before changing weapons')
$readyAS2 = $program1.GetMethod('BotFocusReady',$all)
$formAS2 = "form 45 third=131072`nfocus on`nstate TestBot1 map=1039 x=473 y=522 level=14 life=300/300 money=4000 cp=0 bag=0"
Check 'AS2 requires active Focus on a living knife user at the stake before form exit' (
    $readyAS2.Invoke($null,@($formAS2,'45','473 522')) -and
    !$readyAS2.Invoke($null,@($formAS2.Replace('focus on','focus off'),'45','473 522')) -and
    !$readyAS2.Invoke($null,@(($formAS2+"`n"+$deadAS3),'45','473 522')))
$returnedAS1 = $program1.GetMethod('BotKnivesReturned',$all)
$bagAS1 = $formAS2.Replace('bag=0','bag=2') + "`nitem 4540 type=613019 place=0 amount=0`nitem 4541 type=613019 place=0 amount=0"
Check 'AS1 right removal must return both original knives and empty both hands' (
    $returnedAS1.Invoke($null,@($bagAS1,'4540','4541')) -and
    !$returnedAS1.Invoke($null,@($bagAS1,'4540','4542')) -and
    !$returnedAS1.Invoke($null,@(($bagAS1+"`nitem 4515 type=410005 place=5 amount=0"),'4540','4541')))
Check 'HW2 SpikedKnife fits Archer 45 and refuses Warrior 25 offhand' (
    $knifeJobHW2 -ge 40 -and $knifeJobHW2 -le 45 -and (Fits 613019 'WeaponR' 'Archer') -and
    $offhandHW2.Invoke($null,[object[]]@([uint32]613019,[Enum]::Parse($sortType,'Warrior'),5)) -eq 'Only Archers can hold a throwing knife in the left hand.')
$singleHW2 = $program1.GetMethod('BotSingleKnife',$all)
$heldHW2 = $bagAS1.Replace('bag=2','bag=1').Replace('4540 type=613019 place=0','4540 type=613019 place=4')
Check 'HW2 Warrior keeps the Archer knife and the distinct refused knife stays in the bag' (
    $singleHW2.Invoke($null,@($heldHW2,'4540','4541')) -and
    !$singleHW2.Invoke($null,@($heldHW2,'4541','4540')) -and
    !$singleHW2.Invoke($null,@($heldHW2.Replace('613019 place=4','410003 place=4'),'4540','4541')))
$refusalHW2 = $program1.GetMethod('BotKnifeRefusal',$all)
$beforeHW2 = $heldHW2.Replace('bag=1','bag=2').Replace('amount=0','amount=0 plus=0') + "`nitem 4557 type=410003 place=0 amount=0 plus=0"
Check 'HW2 refusing the spare knife preserves the displaced blade and both knives' (
    $refusalHW2.Invoke($null,@($beforeHW2,$beforeHW2,'4540','4541')) -and
    !$refusalHW2.Invoke($null,@($beforeHW2,$beforeHW2.Replace('4557 type','4558 type'),'4540','4541')))
$changeHW2 = $program1.GetMethod('BotKnifeJobChange',$all)
$archerHW2 = $beforeHW2.Replace('level=14','class=45 level=14')
$warriorHW2 = $archerHW2.Replace('class=45','class=25')
Check 'HW2 the Archer must become a Warrior with the same knife and bag before refusal' (
    $changeHW2.Invoke($null,@($archerHW2,$warriorHW2,'4540','4541')) -and
    !$changeHW2.Invoke($null,@($archerHW2,$archerHW2,'4540','4541')) -and
    !$changeHW2.Invoke($null,@($archerHW2,$warriorHW2.Replace('4557 type','4558 type'),'4540','4541')))
Check 'AS3 requires a living return from the pheasants before restoring level and vitality' (
    $skillsAS3 -match '(?s)all\(" on a monster".*?string shelter=ask\("/map 300 278 1002"\);\s*if\(!note\(BotMapArrival\(shelter,"1002 x=300 y=278"\),[^\r\n]+return;\s*act\(0,label\+": original level".*?change=ask\("/vit "')
$slotsTW1 = $program1.GetMethod('BotWindowSlots',$all)
$coatTW1 = "item 1477 type=132006 place=0 amount=0 plus=0`nstate TestBot1 bag=1 worn=1"
Check 'TW1 requires free slots and preserves the exact starter coat in the bag' (
    $slotsTW1.Invoke($null,@('state TestBot1 bag=0 worn=1',$null)) -and
    $slotsTW1.Invoke($null,@($coatTW1,'1477')) -and
    !$slotsTW1.Invoke($null,@($coatTW1,'1478')) -and
    !$slotsTW1.Invoke($null,@($coatTW1.Replace('place=0','place=3'),'1477')) -and
    !$slotsTW1.Invoke($null,@($coatTW1.Replace('bag=1','bag=2'),'1477')))
Check 'TW1 restores the original coat before clearing test items' (
    $botAS3 -match '(?s)TW1 starter coat off.*?BotWindowSlots\(free,coat\).*?wear\(133003,3,.*?item!=coat.*?BotAnswer.Thing\(restored,132006,3\)==coat.*?TW1 empty bag.*?BotAnswer.Things\(end\)==state.Items')
Check 'AS1 binds the saved blade offline and checks its UID on return' (
    $botAS3 -match '(?s)leave\(0,"AS1 logout before binding blade".*?knifeSkills=BotKnifeSkills\(databasePassword,ids\[0\],null,knifeState\).*?enter\(0,"AS1 login with bound blade".*?BotKnives\(players' -and
    $botAS3.Contains('worn==state.Blade.ToString()'))
Check 'AS3 verifies original binding even after an interrupted login' (
    $botAS3 -match '(?s)void BindBlade.*?Owner=@owner AND UID=@blade AND ID=410005.*?SELECT Free FROM Items.*?restore\?bladeFree:1.*?UPDATE Items SET Free=@free.*?SELECT COUNT\(\*\) FROM Items.*?AND Free=@free' -and
    $botAS3 -match 'if\(before!=null\) state.Restore\(q,owner\);\s*state.BindBlade\(q,owner,before!=null\);')
$whirlPU2 = $r73[[uint16]10315]; $counterPU2 = $r73[[uint16]6003]
$whirlPU2[[byte]0].UseStamina = 50; $counterPU2[[byte]2].Power = 1
[void]$ranksPU.Invoke($null,$null)
Check 'PU2 DragonWhirl costs 30 across five ranks and Perseverance allows a shield only with a non-bow two-hander' (
    !(0..4 | Where-Object { $whirlPU2[[byte]$_].UseStamina -ne 30 }) -and
    (0..4 | ForEach-Object { $whirlPU2[[byte]$_].Range }) -join ',' -eq '3,3,4,4,5' -and
    $whirlPU2[[byte]4].Power -eq 30115 -and $r73[[uint16]10311][[byte]0].Sort -eq 41 -and
    (Hands-HW1 560085 900109 $true) -and !(Hands-HW1 500003 900109 $true))
Check 'PU2 Counter-Kill replaces FullBackup power 1 and uses the same retaliation for magic, bows and melee' (
    ((0..4 | ForEach-Object { $counterPU2[[byte]$_].Power }) -join ',') -eq '30020,30028,30036,30042,30050' -and
    $counterPU2[[byte]2].Percent -eq 30 -and (Alex-Field $counterPU2[[byte]2] NativeColdTime) -eq 15000 -and
    ([regex]::Matches($hitBN1,'if \((t.Hit && )?TryCounterKill\(')).Count -eq 3)
$starPU2 = $r73[[uint16]10313]
Check 'PU2 StarArrow aims half a second and spends one arrow and 50 stamina before rolling 90 percent' (
    !(0..4 | Where-Object { $sPU2 = $starPU2[[byte]$_]
        $sPU2.UseArrows -ne 1 -or $sPU2.UseStamina -ne 50 -or $sPU2.Percent -ne 90 -or (Alex-Field $sPU2 NativeIntone) -ne 500 }) -and
    ((0..4 | ForEach-Object { $starPU2[[byte]$_].Power }) -join ',') -eq '30100,30104,30108,30113,30120' -and
    $hitBN1 -match '(?s)case 10313:.{0,600}?bow.StaticID / 1000 != 500.*?starAim\(Target\).*?if \(!Calculations.Damage.TakeCost\(spell, user\)\) return;\s*if \(!Calculations.Damage.PercentSuccess\(spell.Percent\)\)')
$landPU2 = $attackV1.GetMethod('StarLanding',$all)
$freePU2 = [Func[int,int,bool]]{param($x,$y) $x -ne 17}
$stopPU2 = $landPU2.Invoke($null,[object[]]@(10,10,14,10,$freePU2))
$diagPU2 = $landPU2.Invoke($null,[object[]]@(10,10,8,12,$freePU2))
Check 'PU2 StarArrow stops before a wall and pushes at most four diagonal steps' (
    $stopPU2.X -eq 16 -and $stopPU2.Y -eq 10 -and $diagPU2.X -eq 4 -and $diagPU2.Y -eq 16)
$targetPU2 = $attackV1.GetMethod('StarTarget',$all)
$pushPU2 = $attackV1.GetMethod('PushStarTarget',$all)
# Stationary targets must return before looking up the shooter's map.
foreach ($fixedPU2 in $stakeAS3,$duelistAS3) {
    $pushPU2.Invoke($null,[object[]]@($null,$fixedPU2.PSObject.BaseObject))
}
$damagePU2 = $shotAS2.Invoke($null,[object[]]@($starPU2[[byte]4].PSObject.BaseObject,$archerAS2.PSObject.BaseObject,$stakeAS3.PSObject.BaseObject))
Check 'PU2 StarArrow accepts stakes and duel bots without pushing and deals bow damage to a stake' (
    $hitBN1 -match 'if \(!StarTarget\(Target\)' -and $damagePU2 -gt 0 -and
    $targetPU2.Invoke($null,[object[]]@($stakeAS3)) -and $targetPU2.Invoke($null,[object[]]@($duelistAS3)))
$tripJL2 = $service.GetMethod('For',$all).Invoke($null,[object[]]@([uint32]1000,[uint32]1,[int16]0))
$payJL2 = $service.GetMethod('CanAfford',$all)
Check 'JL2 CPAdmin takes exactly 1000 silver for the Training Ground' (
    (Find-Field $service 'Map').GetValue($tripJL2) -eq 1039 -and $payJL2.Invoke($tripJL2,@([uint32]1000)) -and
    -not $payJL2.Invoke($tripJL2,@([uint32]999)) -and $services.GetMethod('Handles',$all).Invoke($null,@([uint32]1000)))
Check 'JL2 PrizeOfficer offers a real claim and GM gifts need a recipient' (
    $services.GetMethod('Handles',$all).Invoke($null,@([uint32]1001)) -and $npcFX12.Contains('"Claim my prize.", 1') -and
    (Typed '/gift 1088000 Alex') -eq 'Allowed' -and (Typed '/gift 1088000') -eq 'Usage')
Check 'EV2 MonkZhen individual signups at 03:48' (
    (Page-MZ 3).Text.Contains('Next signup at 04:00') -and (Page-MZ 4).Text.Contains('Next signup at 05:00') -and
    (Page-MZ 5).Text.Contains('Next signup at 04:20') -and (Page-MZ 6).Text.Contains('Next signup at 04:40') -and
    (Page-MZ 4 'tdm').Text.Contains('Signup is open!'))
$tdmEV2 = New-Raw $game.GetType('Albetros.Game.Handlers.Events.TDM.Handler',$true)
$teamEV2 = $game.GetType('Albetros.Game.Handlers.Events.TDM.Team',$true)
foreach ($colorEV2 in 'Red','Blue','White','Black') { $tdmEV2.$colorEV2 = New-Raw $teamEV2 }
$tdmEV2.Red.Score = 12; $tdmEV2.Blue.Score = 2; $tdmEV2.White.Score = 5; $tdmEV2.Black.Score = 12
$leaderEV2 = $tdmEV2.GetType().GetMethod('TimeoutLeader',$all).Invoke($tdmEV2.PSObject.BaseObject,$null)
$memberEV2 = New-Raw $playerType
$memberEV2.Event = $tdmEV2; $memberEV2.EventTeam = $tdmEV2.Red
$qualifyEV2 = $game.GetType('Albetros.Game.Kernel').GetMethod('AutomaticEventSettlementQualified',$all)
$argsEV2 = [object[]]@($memberEV2.PSObject.BaseObject,$tdmEV2.PSObject.BaseObject,$leaderEV2.PSObject.BaseObject)
$wonEV2 = $qualifyEV2.Invoke($null,$argsEV2)
$memberEV2.EventTeam = $tdmEV2.White
Check 'EV2 TDM timeout keeps first highest score and rejects stale winner' ($wonEV2 -and !$qualifyEV2.Invoke($null,$argsEV2))
$steedRS1 = $attackV1.GetMethod('SteedCanDismount',$all)
function CanDismount-RS1([byte]$a,[uint32]$ap,[byte]$b,[uint32]$bp) { $steedRS1.Invoke($null,[object[]]@($a,$ap,$b,$bp)) }
Check 'RS1 Canyon plus steps and progress only at +12' ((CanDismount-RS1 12 0 3 10) -and !(CanDismount-RS1 3 10 12 0) -and
    (CanDismount-RS1 3 0 3 10) -and (CanDismount-RS1 12 7 12 7) -and !(CanDismount-RS1 12 6 12 7))
$rangeRS1 = $table73.GetMethod('SpellDistance',$all)
Check 'RS1 both fixed skills keep ten tiles and allow Market' ((SkillBlocked 1036 7002 0) -eq $false -and !(SkillBlocked 1036 7003 0) -and
    $rangeRS1.Invoke($null,[object[]]@([uint16]7002,[uint16]10)) -eq 10 -and $rangeRS1.Invoke($null,[object[]]@([uint16]7003,[uint16]10)) -eq 10)
Check 'PM1 updates and repairs preserve R.Button overrides and deletions' ($keptPM1 -and
    @($pathsPM1 | Where-Object { $refusal3.Invoke($null,[object[]]@([string]$_)) -ne 'it belongs to the player' }).Count -eq 0)
# 5987 commands 401..410 in order: PK, Party, Trade, Skills, Items, Options, Quest, Team, Message, Chat.
$callsPM1 = 0x625206,0x625285,0x625275,0x625265,0x62522A,0x6252A1,0x625304,0x6252F4,0x6252E4,0x6252D4
Check 'PM1 native R.Button dispatch and shared HotKey%d%d save and reload format' (
    (($callsPM1 | ForEach-Object { if ((Bytes-AS3 $_ 1) -eq 'E8') { (Call-AS3 $_).ToString('X') } }) -join ',') -eq '5298C6,4DB120,4DC591,53EEC2,4DC4D2,4DAF62,4DB91F,4DAFAE,4DAF0A,57F180' -and
    (Call-AS3 0x60D304) -eq 0x66D2E5 -and (Call-AS3 0x619935) -eq 0x66E395 -and
    (Bytes-AS3 0x66D301 5) -eq '68 D8 86 94 00' -and (Bytes-AS3 0x66E3AC 5) -eq '68 D8 86 94 00' -and
    [Text.Encoding]::ASCII.GetString($imageAS,0x5472D8,10) -ceq 'HotKey%d%d')
Check 'PM1 custom, default and absent PK bindings reopen independently of Party' (
    ($reloadPM1 -join ',') -eq '581,71,1096,71,4294967295,71' -and
    (Bytes-AS3 0x66D312 4) -eq '83 7D 10 FF' -and (Bytes-AS3 0x66D326 2) -eq '6A 00' -and
    (Bytes-AS3 0x66E3F3 2) -eq '6A FF')
# Trace the stock list before changing server policy. Capture and Revenge are adjacent.
$orderPM1 = foreach ($iPM1 in 0..4) {
    $entryPM1 = 0x529B01 + 9 * $iPM1
    if ((Bytes-AS3 $entryPM1 1) -eq '6A' -and (Call-AS3 ($entryPM1+4)) -eq 0x529A70) { $imageAS[$entryPM1-0x400C00+1] }
}
Check 'PM1 stock key increments list index and sends through the same routine as direct selection' (
    ($orderPM1 -join ',') -eq '0,1,2,3,4' -and (Bytes-AS3 0x52993E 9) -eq '8B 45 FC 40 3B 45 F8 7C 07' -and
    (Call-AS3 0x529951) -eq 0x529880 -and (Call-AS3 0x52995A) -eq 0x5297DB -and (Call-AS3 0x529866) -eq 0x5297DB)
$peersPM1 = $keysPM1[1..9] -join ','
Check 'PM1 Win32 rebind and delete survive process exit and update with all nine other bindings intact' (
    (Bytes-AS3 0x66D35C 6) -eq 'FF 15 34 62 8E 00' -and
    [Text.Encoding]::ASCII.GetString($imageAS,([BitConverter]::ToInt32($imageAS,0x4E4E34)-0x1400+2),26) -ceq 'WritePrivateProfileStringA' -and
    ($roundsPM1 -join '|') -eq "1096,$peersPM1|581,$peersPM1|1096,$peersPM1|-1,$peersPM1")
Check 'PM1 Hotkey UI edits the saved table and shows None for an unbound PK slot' (
    (Bytes-AS3 0x4BD962 12) -eq '6B C9 0A 03 CA 89 04 8D 08 40 A2 00' -and
    (Call-AS3 0x4BDE46) -eq 0x66E395 -and (Call-AS3 0x619935) -eq 0x66E395 -and
    (Bytes-AS3 0x4BDF28 7) -eq '89 04 B5 08 40 A2 00' -and
    (Bytes-AS3 0x4BE04C 8) -eq '83 0C 85 08 40 A2 00 FF' -and
    (Bytes-AS3 0x60D2ED 5) -eq 'BF 08 40 A2 00' -and
    (Bytes-AS3 0x4BDBD1 12) -eq '8B 1C BD 08 40 A2 00 83 FB FF 75 33' -and
    (Bytes-AS3 0x4BDBFE 5) -eq '68 5B 27 00 00' -and
    (Select-String -LiteralPath "$stageAS\ini\StrRes.ini" -Pattern '^10075=None$' -Quiet))
Check 'PM1 Restore undoes unsaved edits, keeps saved deletion and rejects a Party conflict' (
    ($editsPM1 -join '|') -eq ((-1,-1,581,581,581,581,-1,-1 | ForEach-Object { "$_,$peersPM1" }) -join '|'))
# 5987 MFC WM_COMMAND / BN_CLICKED rows (raw offsets), Party through Chat excluding Message.
$buttonsPM1 = 0,0x50EC80,0x50EBD8,0x51FAA0,0x50EB90,0x50EBA8,0x50EBC0,0x50EBF0,0,0x52CF60
$matchedPM1 = foreach ($slotPM1 in 1,2,3,4,5,6,7,9) {
    $rowPM1 = $buttonsPM1[$slotPM1]
    $fieldsPM1 = 0,4,8,12,16,20 | ForEach-Object { [BitConverter]::ToInt32($imageAS,($rowPM1+$_)) }
    if ($fieldsPM1[0] -eq 0x111 -and !$fieldsPM1[1] -and $fieldsPM1[2] -eq $fieldsPM1[3] -and
        $fieldsPM1[4] -eq 0x39 -and $fieldsPM1[5] -eq (Call-AS3 $callsPM1[$slotPM1])) { $fieldsPM1[2] }
}
Check 'PM1 Party Trade Skills Items Options Quest Team Chat keys call their button handlers' (
    ($matchedPM1 -join ',') -eq '1024,1010,1028,1007,1008,1009,1011,1095')
# 5987 dispatch subtracts 3164 before indexing the second Message route.
$messagePM1 = [BitConverter]::ToInt32($imageAS,(0x62408A-0x400C00+4*(3309-3164)))
Check 'PM1 Message key and command 3309 toggle the same window' (
    (Bytes-AS3 0x61F6BB 5) -eq '05 A4 F3 FF FF' -and (Bytes-AS3 0x61F6CB 7) -eq 'FF 24 85 8A 40 62 00' -and
    (Bytes-AS3 $messagePM1 7) -eq '8D 8B B8 17 00 00 E8' -and (Bytes-AS3 0x6252DE 7) -eq '8D 8E B8 17 00 00 E8' -and
    (Call-AS3 ($messagePM1+6)) -eq (Call-AS3 $callsPM1[8]) -and (Bytes-AS3 0x4DAF37 9) -eq '84 C0 74 03 57 EB 02 6A 05')
Check 'PM1 PK menu event 10015 forwards its selection and the key forwards its list value to the same sender' (
    [BitConverter]::ToInt32($imageAS,0x51B214) -eq 0x529854 -and (Bytes-AS3 0x529857 7) -eq '81 7D 08 1F 27 00 00' -and
    (Bytes-AS3 0x529861 6) -eq '75 08 FF 75 10 E8' -and (Bytes-AS3 0x529956 5) -eq 'FF 30 8B CB E8' -and
    (Call-AS3 0x529866) -eq (Call-AS3 0x52995A) -and (Bytes-AS3 0x529826 5) -eq '6A 01 FF 75 08' -and (Call-AS3 0x529832) -eq 0x694DBB)
$layoutsPM1 = foreach ($iniPM1 in 'GUI.ini','GUI800X600.ini') {
    if ([IO.File]::ReadAllText("$stageAS\ini\$iniPM1") -match '(?m)^\[579-4165\]\r?\ncomment=IDD_DIALOG_MINIMAPAREA_PANEL-IDC_MAP_BTN_LEAVEWORDS\r?$') { $iniPM1 }
}
$clickPM1 = [BitConverter]::ToInt32($imageAS,0x50F82C)
Check 'PM1 both layouts map Message click 4165 to the same command 3309 checked against HotKey38' (
    @($layoutsPM1).Count -eq 2 -and
    (Bytes-AS3 0x910418 20) -eq '11 01 00 00 00 00 00 00 45 10 00 00 45 10 00 00 39 00 00 00' -and
    (Bytes-AS3 $clickPM1 8) -eq '6A 00 68 ED 0C 00 00 E8' -and (Call-AS3 ($clickPM1+7)) -eq 0x667ACF -and
    (Bytes-AS3 0x667AD8 16) -eq 'FF 74 24 08 FF 74 24 08 68 64 04 00 00 50 FF 15')
Check 'PM1 5987 save and reload advance ten columns per menu through the same 100 slots' (
    (Bytes-AS3 0x61991F 5) -eq 'BF 08 40 A2 00' -and
    (Bytes-AS3 0x60D309 23) -eq 'FF 45 FC 83 C7 04 83 7D FC 0A 7C E0 FF 45 F4 81 FF 98 41 A2 00 7C D2' -and
    (Bytes-AS3 0x61993C 23) -eq 'FF 45 E4 83 C7 04 83 7D E4 0A 7C E0 FF 45 E0 81 FF 98 41 A2 00 7C D1')
$emptyPM1 = @(-1) * 9
Check 'PM1 all ten menus reopen after repair with only the last slot bound and the first deleted' (
    ($firstSlotsPM1 -join ',') -eq (($keysPM1 | ForEach-Object { $_; $emptyPM1 }) -join ',') -and
    ($lastSlotsPM1 -join ',') -eq (($keysPM1 | ForEach-Object { $emptyPM1; $_ }) -join ','))
# AT1: 5987 CMsgAllot 0x7A65AE, tick then four zero bytes before the deltas.
function Allocate-AT1([uint32[]]$delta) {
    $frame = Frame-FX2 28 12 0 $delta
    [BitConverter]::GetBytes([uint32]123456).CopyTo($frame, 4)
    $argsAT1 = [object[]]@($frame, [uint32]10000047, $null)
    if (-not $readFX2.Invoke($null, $argsAT1)) { return 'decode failed' }
    Spend-FX2 $argsAT1[2] 449 176
}
Check 'AT1 Status spends 449 together or split and rejects excess or overflow' (
    (Allocate-AT1 @(449,0,0,0)) -eq '625,6,7,8,0' -and (Allocate-AT1 @(100,110,120,119)) -eq '276,116,127,127,0' -and
    (Allocate-AT1 @(0,0,450,0)) -eq 'refused' -and (Allocate-AT1 @(4294967295,2,0,0)) -eq 'refused')
Check 'AT1 maximum spirit keeps usable mana within its field' ((Most-FX2 0 65535) -eq '135/196605 25/65535')
# FT1. Fixed rolls and a guaranteed spell isolate flat points from Bless and ordinary attack.
$heroFT = New-Raw $playerType
$heroFT.Equipment = New-Raw (Find-Field $playerType 'Equipment').FieldType
$heroFT.Equipment.Owner = $heroFT
Set-Field $heroFT 'mapID' ([uint32]1039)
$spellFT = New-Raw $woundRowAS2[[byte]0].GetType()
$spellFT.Power = 10000
$spellFT.Percent = 100
$entityFT = $playerType.BaseType
$meleeFT = $damageAS2.GetMethod('MeleeDamage',[type[]]@($entityFT,$entityFT,$spellFT.GetType()))
$magicFT = $damageAS2.GetMethod('MagicDamage',[type[]]@($spellFT.GetType(),$entityFT,$entityFT))
function Hits-FT1($from,$to) {
    Set-Field $from '_attackMin' 10000
    Set-Field $from '_attackMax' 10001
    $a = $from.PSObject.BaseObject
    $b = $to.PSObject.BaseObject
    $meleeFT.Invoke($null,[object[]]@($a,$b,$null))
    $magicFT.Invoke($null,[object[]]@($spellFT.PSObject.BaseObject,$a,$b))
}
function Read-FT1 {
    $heroFT.CalculateAttack()
    $frame = $stat.GetMethod('Create',$all).Invoke($null,[object[]]@($heroFT))
    $bytes = $stat.GetMethod('op_Implicit',$all).Invoke($null,[object[]]@($frame))
    $wire = $stat.GetMethod('EncodeNative',$all).Invoke($null,[object[]]@($bytes,[uint32]77))
    foreach ($offset in 68,104,108,112,116) { [BitConverter]::ToUInt32($wire,$offset) }
    foreach ($target in $stakeAS3,$monsterAS2,$victimAS2) { Hits-FT1 $heroFT $target }
    Hits-FT1 $victimAS2 $heroFT
}
$bareFT = (Read-FT1) -join '/'
$heroFT.Equipment.Fan = Gear-TW 201009 103 @{AttackMax=1200;MagicAttack=1100} @{AttackMax=1800;MagicAttack=1700}
$heroFT.Equipment.Tower = Gear-TW 202009 123 @{MagicDefense=700} @{Defense=1500;MagicDefense=1400}
$heroFT.Equipment.Fan.Bless = $heroFT.Equipment.Tower.Bless = 1
Check 'FT1 native finals and physical/magic hits on stake, monster, player and back through Bless and Tower' (
    ((Read-FT1) -join '/') -eq '2/4000/3800/2500/3100/14000/13800/13910/13800/13910/13800/7300/6700')
$heroFT.Equipment.Fan = $heroFT.Equipment.Tower = $null
Check 'FT1 removal restores all hits and native Status after recalculation' (
    $bareFT -eq '0/0/0/0/0/10000/10000/9910/10000/9910/10000/10000/10000' -and
    ((Read-FT1) -join '/') -eq $bareFT -and $playerAS1 -match 'CalculateBattlePower\(\);\s+if \(UsesNative5987Game && FinishedLogin[\s\S]{0,300}Send\(StatWindow.Create\(this\)\)')
# OH1. Replay 5987 Use 1596/410339 slot 5 after 1579/410339, then reverse.
$heroOH = New-Raw $playerType
$heroOH.Inventory = [Activator]::CreateInstance($bagType,[object[]]@(40))
$gearOH = New-Raw $equipType
$gearOH.Owner = $heroOH
$gearOH.WeaponR = Item 1579 410339 0 $false $false $false
$gearOH.WeaponR.Location = 4
foreach ($uidOH in 1596..1635) {
    $pieceOH = Item $uidOH 410339 0 $false $false $false
    [void]$heroOH.Inventory.Add([uint32]$uidOH,$pieceOH)
}
$chooseOH = $equipType.GetMethod('OneHandDestination',$all)
$publishOH = $equipType.GetMethod('PublishEquipped',$all)
function Destination-OH([string]$job,[int]$rank) {
    $chooseOH.Invoke($gearOH,[object[]]@([Enum]::Parse($slotType,'WeaponL'),[uint32]410339,[Enum]::Parse($sortType,$job),$rank))
}
Check 'OH1 promoted Trojan keeps left and first promotion replaces right' (
    (Destination-OH Trojan 2) -eq 'WeaponL' -and (Destination-OH Trojan 1) -eq 'WeaponR')
function Exchange-OH([uint32]$incoming,[uint32]$outgoing) {
    $slotOH = Destination-OH Archer 5
    $newOH = $heroOH.Inventory[$incoming]
    $oldOH = $gearOH.WeaponR
    $publishOH.Invoke($gearOH,[object[]]@($newOH.PSObject.BaseObject,$slotOH.PSObject.BaseObject,$oldOH.PSObject.BaseObject))
    return ($heroOH.Inventory.Count -eq 40 -and !$heroOH.Inventory.ContainsKey($incoming) -and
        $heroOH.Inventory[$outgoing].Location -eq 0 -and $heroOH.Inventory[$outgoing].UniqueID -eq $outgoing -and
        $gearOH.WeaponR.UniqueID -eq $incoming -and $gearOH.WeaponR.Location -eq 4 -and $null -eq $gearOH.WeaponL)
}
Check 'OH1 full bag trades distinct blade UIDs both ways' ((Exchange-OH 1596 1579) -and (Exchange-OH 1579 1596))
function Enter-VP5([byte]$level, [uint32]$points, [bool]$failMap) {
    $type = $game.GetType('Albetros.Game.Database+PaidNpcService',$true)
    $trip = $type.GetMethod('FreeTravelFor',$all).Invoke($null,@([uint32]1152,[uint32]8))
    if (!$type.GetMethod('PrepareLabyrinth',$all).Invoke($trip,@($level,$points))) { return "Refused/$points" }
    $db = New-Object FakeDb
    if ($failMap) { $db.RejectRead = 'AND Map=@map' }
    $a = [object[]]@($db.PSObject.BaseObject,[uint32]10000043,[uint32]500,[uint32]1000,[uint32]500,[uint32]1000,[Func[bool]] { $true },$trip.PSObject.BaseObject,$null,$null,[uint32]0)
    $result = $game.GetType('Albetros.Game.Database',$true).GetMethod('ExecuteCurrencyTransaction',$all).Invoke($null,$a)
    if (!($db.Log -match 'UPDATE Characters SET VirtuePoints=@newVirtue WHERE UID=@owner AND VirtuePoints=@oldVirtue')) { return 'Missing debit' }
    if ($db.RolledBack -and !$db.Done) { return "$result/$points" }
    "$result/$($type.GetField('Map',$all).GetValue($trip))/$($type.GetProperty('VirtueAfter',$all).GetValue($trip,$null))"
}
Check 'VP5 Simon checks level and balance before charging' ((Enter-VP5 69 2000 $false) -eq 'Refused/2000' -and (Enter-VP5 70 1999 $false) -eq 'Refused/1999')
Check 'VP5 Simon saves entry with debit or rolls both back' ((Enter-VP5 70 2000 $false) -eq 'Committed/1351/0' -and (Enter-VP5 70 2000 $true) -eq 'Rejected/2000')
$clickVW1 = [byte[]]::new(40)
$clickVW1[0] = 32
$clickVW1[2] = 0x68
$clickVW1[3] = 4
$clickVW1[8] = 5
Check 'VW1 5987 city click requires VIP 2' ((@(foreach ($tierVW1 in 1,2,6) {
    $pointB2.Invoke($null,[object[]]@($clickVW1,[byte]$tierVW1))
}) -join ',') -eq '0,5,5')
$clickVW1[31] = 1
Check 'VW1 5987 rejects dirty travel padding' ($pointB2.Invoke($null,[object[]]@($clickVW1,[byte]6)) -eq 0)
$openVW1 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('VipWindowOpen',$all)
Check 'VW1 remote VIP Rights refresh preserves local dialogs and warehouse access checks' (
    $openVW1.Invoke($null,[object[]]@([uint32]12,$false)) -and
    -not $openVW1.Invoke($null,[object[]]@([uint32]12,$true)) -and
    -not $openVW1.Invoke($null,[object[]]@([uint32]8,$false)))
$frameFR1 = $game.GetType('Albetros.Game.Player',$true).GetMethod('DailyRoseFrame',$all)
$offerFR1 = $frameFR1.Invoke($null,[object[]]@([byte]6,0))
Check 'FR1 VIP6 QueryFlower offers 30 free roses' ($offerFR1.Length -eq 68 -and
    [BitConverter]::ToUInt16($offerFR1,0) -eq 60 -and [BitConverter]::ToUInt16($offerFR1,2) -eq 1150 -and
    [BitConverter]::ToUInt32($offerFR1,4) -eq 2 -and [BitConverter]::ToUInt32($offerFR1,16) -eq 30 -and
    [Text.Encoding]::ASCII.GetString($offerFR1,60,8) -eq 'TQServer')
$spentFR1 = $frameFR1.Invoke($null,[object[]]@([byte]6,1))
Check 'FR1 spent or unreadable claim never offers another gift' ([BitConverter]::ToUInt32($spentFR1,16) -eq 0 -and
    $null -eq $frameFR1.Invoke($null,[object[]]@([byte]6,-1)))
$displayHB = $playerType.GetMethod('BlessingDisplaySeconds',$all)
$startHB = [datetime]::new(2026,12,27,2,38,19,[DateTimeKind]::Utc)
$minutesHB = $stoneB4.Invoke($null,[object[]]@(3,[byte]4))
$endHB = $startHB.AddHours(1).AddMinutes($minutesHB)
Check 'HB1 VIP4 lasts 93.6h and English 5987 shows Dec 31 01:14 on use and relog' (
    $minutesHB -eq 5616 -and $displayHB.Invoke($null,@($startHB,$endHB)) -eq 369360 -and
    $displayHB.Invoke($null,@($startHB.AddDays(1),$endHB)) -eq 282960)
Check 'HB1 Pacific daylight time in March before Europe changes clocks' (
    $displayHB.Invoke($null,@([datetime]::new(2026,3,15,0,0,0,[DateTimeKind]::Utc),[datetime]::new(2026,3,16,1,0,0))) -eq 115200)
$sessionCF2 = $game.GetType('Albetros.Game.Confiscator+Session',$true)
$sendCF2 = $sessionCF2.GetMethod('SendOnce',$all)
$seenCF2 = New-Object 'System.Collections.Generic.List[int]'
foreach ($loginCF2 in 1,2) {
    $listCF2 = [Activator]::CreateInstance($sessionCF2,$true)
    foreach ($idCF2 in 5,5,5,5,6) {
        [void]$sendCF2.Invoke($listCF2,[object[]]@([uint32]$idCF2,[System.Action]{ $seenCF2.Add($idCF2) }))
    }
    $sessionCF2.GetMethod('Close',$all).Invoke($listCF2,[object[]]@([uint32]7))
    [void]$sendCF2.Invoke($listCF2,[object[]]@([uint32]7,[System.Action]{ $seenCF2.Add(7) }))
}
Check 'CF2 three reopens add nothing, new ids appear once per login and stale queries cannot reopen closed ids' (($seenCF2 -join ',') -eq '5,6,5,6')
[void]$worldSK11.GetMethod('Apply',$all).Invoke($worldCF1,[object[]](,$paidCF1))
Check 'CF2 bot catches a repeated 1034 for the same id after payment' ($worldSK11.GetField('DuplicateDetention',$all).GetValue($worldCF1))
function Get-VipTimeVT1([int]$level,[uint32]$end,[bool]$login) {
    $line = New-VipVP3 $level $end
    $lineVP3.GetMethod('TimeLeft',$all).Invoke($line.PSObject.BaseObject,[object[]]@($nowVP3,$login))
}
$endVT1 = [uint32]($nowVP3 + $monthVP3 - 60)
$dateVT1 = [DateTimeOffset]::FromUnixTimeSeconds($endVT1).LocalDateTime.ToString('d MMM yyyy HH:mm',[cultureinfo]::InvariantCulture)
Check 'VT1 VIP Rights shows pack time in server local time or a permanent grant' (
    (Get-VipTimeVT1 3 $endVT1 $false) -ceq "VIP 3: 29 days 23 hours left, until $dateVT1." -and
    (Get-VipTimeVT1 6 0 $false) -ceq 'VIP 6: no end date.' -and !(Get-VipTimeVT1 0 0 $false) -and !(Get-VipTimeVT1 3 $nowVP3 $false))
Check 'VT1 login only for active timed VIP below three days' (
    !(Get-VipTimeVT1 6 0 $true) -and !(Get-VipTimeVT1 3 ($nowVP3+259200) $true) -and
    (Get-VipTimeVT1 3 ($nowVP3+259199) $true) -like 'VIP 3: 2 days 23 hours left,*' -and
    (Get-VipTimeVT1 3 ($nowVP3+3660) $true) -like 'VIP 3: 1 hour 1 minute left,*')
function Held-JL4([uint32]$map, [uint32]$previous, [int]$points) { $wayFX12.GetMethod('Held',$all).Invoke($null,[object[]]@($map,$previous,$points)) }
$sentenceJL4 = Next-FX12 1000 1000 6000 100
$trainingJL4 = Next-FX12 $sentenceJL4 6000 1039 99
Check 'JL4 black stays through training and red until white, red visitor free' (
    (Held-JL4 6000 1000 100) -and (Held-JL4 1039 $trainingJL4 99) -and (Held-JL4 6000 (Next-FX12 $trainingJL4 1039 6000 30) 30) -and
    -not (Held-JL4 6000 $sentenceJL4 29) -and -not (Held-JL4 6000 (Next-FX12 1002 1002 6000 99) 99))
Check 'JL4 no silver exit for black names' ($null -eq $service.GetMethod('For',$all).Invoke($null,[object[]]@([uint32]42,[uint32]3,[int16]150)) -and
    $service.GetField('Cost',$all).GetValue($service.GetMethod('For',$all).Invoke($null,[object[]]@([uint32]42,[uint32]3,[int16]29))) -eq 0)
$deathJL4 = $playerType.GetMethod('JailOnDeath',$all)
function Sent-JL4([uint32]$map,[int]$pk,[bool]$pvp,[bool]$match,[bool]$war) {
    $deathJL4.Invoke($null,[object[]]@($map,$pk,$pvp,$match,$war))
}
Check 'JL4 black PvP death goes straight to jail except in matches and war' (
    (Sent-JL4 1000 100 $true $false $false) -and !(Sent-JL4 1000 99 $true $false $false) -and
    !(Sent-JL4 1000 100 $false $false $false) -and !(Sent-JL4 700 100 $true $true $false) -and !(Sent-JL4 1038 100 $true $false $true))
$oldJL4 = $mapsFX12[[uint32]6000]
try {
    $mapsFX12[[uint32]6000] = $jailRowJL4
    $tileJL4 = (Out-JL1 6000 0) -split ' '
    $guestJL4 = New-Raw $playerType
    $cipherFX14.SetValue($guestJL4,(New-Raw $cipherFX14.FieldType))
    $guestJL4.MapID = 2060; $guestJL4.PreviousMap = $sentenceJL4; $guestJL4.PreviousMapUSEINTOURNIES = 6000
    $guestJL4.PreviousX = $tileJL4[1]; $guestJL4.PreviousY = $tileJL4[2]
    (Find-Field $playerType '_pk').SetValue($guestJL4,[int16]30)
    $argsJL4 = [object[]]@($guestJL4.PSObject.BaseObject,[uint32]0,[uint16]0,[uint16]0,[uint32]0)
    $snapshotEX1.Invoke($null,$argsJL4)
    Check 'JL4 red prisoner cannot travel from CTF and reconnects in jail' (
        !$playerType.GetMethod('MayTravel',$all).Invoke($guestJL4.PSObject.BaseObject,[object[]]@([uint32]1002)) -and
        ($argsJL4[1..3] -join ' ') -eq ($tileJL4 -join ' ') -and $argsJL4[1] -eq 6000)
} finally { if ($null -eq $oldJL4) { [void]$mapsFX12.Remove([uint32]6000) } else { $mapsFX12[[uint32]6000] = $oldJL4 } }
Check 'GW2 cold start is off and Saturday opens and settles' (!$wasJL3 -and $startedGW2 -and $endedGW2)
Check 'GW2 death on 1038 exits before loot and confiscation' ($playerP2 -match 'void DropItems\(Entity killer\)\s*\{\s*if \(MapID == 1038\) return;')
$completionGW3 = [regex]::Match($loginFX1,'(?s)void HandleNativeCompletion\(.*?NATIVE_LOGIN_COMPLETION').Value
Check 'GW3 authenticated 97 sends membership and title before acknowledgement' (
    $completionGW3 -match '(?s)AdvanceNativeCompletion.*?DataAction\.GetSynAttr\)\s*\{[^{}]*user\.GuildAttribute\.SendInfoToClient\(\).*?SendGuildName\(user.GuildId\).*?GuildWar.Title\(user\).*?UpdateType.StatusEffect.*?user.Send\(status\).*?user.Send\(new DataPacket')
Check 'GW3 first screen carries winner flags and sends the guild name to the viewer' (
    $loginFX1 -match '(?s)user.ShowNameColour\(\);.{0,200}GuildWar.Title\(user\).{0,6000}user.UpdateBroadcastSet\(true\)' -and
    $playerP2 -match 'other.ShowCountryTo\(this\);\s*SendGuildName\(other.GuildId\)')
Check 'GC1 GM sets validate class, optional all and item limits' (
    (Ask-Gm '/gear Monk 12 7 255') -eq 'Allowed' -and (Ask-Gm '/weapons ALL 0 0') -eq 'Allowed' -and
    -not @('/gear','/gear all','/gear fire 13','/weapons 1 2','/weapons all 1 3 256','/weapons all all','/gear water 1 3 5 7' | Where-Object { (Ask-Gm $_) -ne 'Usage' }) -and
    (Ask-Gm '/gear fire' 'Player') -eq 'Denied' -and (Ask-Gm '/weapons' 'PM') -eq 'Denied')
$idsGC1 = $rules.GetMethod('NativeKitIds', $all)
function KitGC1([string]$line) {
    $words = $line.Split(' ')
    $idsGC1.Invoke($null, [object[]]@($words[0], $words)) -join ' '
}
$setsGC1 = @{trojan='118309 130309 410439 410439'; warrior='111309 131309 410439 900309 560439'; archer='113309 133309 500429 613429 613429'
    ninja='112309 135309 601439 601439'; monk='143309 136309 610439 610439'; water='114309 134309 421439'; fire='114309 134309 421439'}
$weaponsGC1 = '410439 420439 421439 430439 440439 450439 460439 480439 481439 490439 500429 510439 511439 530439 540439 560439 561439 580439 601439 610439 613429 900309'
Check 'GC1 exact class sets, paired weapons and extended list' (
    -not @($setsGC1.Keys | Where-Object {
        $pair = if ($_ -in 'water','fire') { '121269 152279' } else { '120269 150269' }
        (Ask-Gm "/gear $_") -ne 'Allowed' -or (KitGC1 "/gear $_") -ne "$($setsGC1[$_]) $pair 160249 201009 202009"
    }) -and (KitGC1 '/weapons') -eq $weaponsGC1 -and (KitGC1 '/weapons all') -eq "$weaponsGC1 611439 612439 617439")
$gc2Good = '/dc','/bp','/rates','/systime','/report Gate stuck','/expball 600','/effect 0','/effect 63','/effect off','/disguise 0','/disguise 181625','/drop','/statustest','/chat 2000'
$gc2Bad = '/dc now','/bp 1','/rates x','/systime 1','/report','/expball 0','/expball 2147483648','/effect 64','/effect off 1','/disguise 410439','/drop 1','/statustest 1','/chat 65535','/chat 100000'
$addGC2 = -not $types.ContainsKey([uint32]181625)
if ($addGC2) { Add-Type5987 181625 0 0 }
try {
    Check 'GC2 only GMs can use the old commands' (-not @($gc2Good | Where-Object { (Ask-Gm $_) -ne 'Allowed' -or (Ask-Gm $_ 'PM') -ne 'Denied' }))
} finally { if ($addGC2) { [void]$types.Remove([uint32]181625) } }
if ($addGC2) { $gc2Bad += '/disguise 181625' }
Check 'GC2 rejects invalid words before dispatch' (-not @($gc2Bad | Where-Object { (Ask-Gm $_) -ne 'Usage' }))
$matchGC2 = [Activator]::CreateInstance($ctfTypeEV)
$matchGC2.Map = [Activator]::CreateInstance($floorMap,[object[]]@([uint32]2060,[uint32]2060))
$ctorGC2 = $teamType69.GetConstructors()[0]
$sideGC2 = $ctorGC2.GetParameters()[0].ParameterType
$matchGC2.Red = $ctorGC2.Invoke(@([Enum]::Parse($sideGC2,'Red'),$matchGC2.RedSpawns[0],[uint32]10001,$matchGC2.PSObject.BaseObject))
$matchGC2.Blue = $ctorGC2.Invoke(@([Enum]::Parse($sideGC2,'Blue'),$matchGC2.BlueSpawns[0],[uint32]10002,$matchGC2.PSObject.BaseObject))
$carrierGC2 = New-Raw $playerType
$carrierGC2.ActiveStat2 = [Activator]::CreateInstance($guard5.ActiveStat2.GetType())
$carrierGC2.Map = $matchGC2.Map; $carrierGC2.MapID = 2060; $carrierGC2.X = 90; $carrierGC2.Y = 91
$carrierGC2.CtfTeam = $matchGC2.Red; $matchGC2.Red.Members.Add($carrierGC2)
$carrierGC2.CaptureFlagOwner = 'Blue'; $carrierGC2.AddFlag2('CaryingFlag')
$dropGC2 = $teamType69.GetMethod('TryDrop',$all)
$groundGC2 = $matchGC2.Blue.GroundFlag
$priorGC2 = $activeEV.GetValue($null)
try {
    $activeEV.SetValue($null,$null)
    Check 'GC2 stale match cannot take the carried flag' (
        !$dropGC2.Invoke($matchGC2.Red,@($carrierGC2.PSObject.BaseObject)) -and $carrierGC2.ContainsFlag2('CaryingFlag') -and !$matchGC2.Map.Objects.Contains($groundGC2))
    $activeEV.SetValue($null,$matchGC2.PSObject.BaseObject)
    $placedGC2 = $dropGC2.Invoke($matchGC2.Red,@($carrierGC2.PSObject.BaseObject))
    $matchGC2.Red.Capture($carrierGC2)
    Check 'GC2 dropped enemy flag cannot also score' ($placedGC2 -and $matchGC2.Map.Objects.Contains($groundGC2) -and
        $groundGC2.X -eq 90 -and $groundGC2.Y -eq 91 -and $groundGC2.Health -eq $groundGC2.MaxHealth -and
        !$carrierGC2.ContainsFlag2('CaryingFlag') -and $carrierGC2.CaptureFlagOwner -eq 'NONE' -and !$matchGC2.Red.Score)
} finally { $activeEV.SetValue($null,$priorGC2) }
$goodGC3 = '/loweritem 1','/loweritem 12','/reborn','/steed 255 128 0'
$badGC3 = '/loweritem 0','/loweritem 13','/loweritem 21','/reborn 1','/steed 1 2','/steed 0 256 1','/steed x 1 2','/steed 0 0 -1'
Check 'GC3 GM only and strict slots, arity and RGB' (
    -not @($goodGC3 | Where-Object { (Ask-Gm $_) -ne 'Allowed' -or (Ask-Gm $_ 'PM') -ne 'Denied' }) -and
    -not @($badGC3 | Where-Object { (Ask-Gm $_) -ne 'Usage' }))
$lowerGC3 = $rules.GetMethod('RebornItemType',$all)
Check 'GC3 original weapon and ring rebirth levels preserve quality and steed packs RGB' (
    $lowerGC3.Invoke($null,@([uint32]410439,[uint16]4)) -eq 410029 -and
    $lowerGC3.Invoke($null,@([uint32]150269,[uint16]6)) -eq 150019 -and
    (New-Raw $playerType).GenerateSteedColor(255,128,1) -eq 0xff8001)
Check 'GC4 /mob requires GM, positive mesh and one bounded name' (
    (Ask-Gm '/mob 100 Tiger') -eq 'Allowed' -and (Ask-Gm '/mob 100 Tiger' Player) -eq 'Denied' -and
    -not @('/mob 0 Tiger','/mob 4294967296 Tiger','/mob 1','/mob 1 A B','/mob 1 A!','/mob 1 ABCDEFGHIJKLMNOPQ' |
        Where-Object { (Ask-Gm $_) -ne 'Usage' }))
$mapGC4 = [Activator]::CreateInstance($floorMap,[object[]]@([uint32]700,[uint32]700))
$gmGC4 = New-Raw $playerType
$gmGC4.Map = $mapGC4
$callGC4 = $rules.GetMethod('SummonNativeBoss',$all)
$aGC4 = $callGC4.Invoke($null,@($gmGC4.PSObject.BaseObject,[uint32]100,'Tiger'))
$bGC4 = $callGC4.Invoke($null,@($gmGC4.PSObject.BaseObject,[uint32]100,'Tiger'))
$killsGC4 = $kernel.GetField('MobsKilled',$all)
$beforeGC4 = $killsGC4.GetValue($null)
$aGC4.Kill($null)
$aGC4.Kill($null)
$aGC4.Revive()
Check 'GC4 summoned bosses have separate IDs and one kill each without respawn' (
    $aGC4.UID -ne $bGC4.UID -and $bGC4.Boss -and $bGC4.Health -eq 5000000 -and
    $killsGC4.GetValue($null) -eq ($beforeGC4 + 1) -and !$aGC4.Alive -and !$active11.Contains($aGC4) -and
    $mapGC4.Objects.Count -eq 1 -and $mapGC4.Objects.Contains($bGC4))
Check 'GC5 only GMs can replace or immediately start CTF without arguments' (
    -not @('/createctf','/startctf' | Where-Object {
        (Ask-Gm $_) -ne 'Allowed' -or (Ask-Gm $_ Player) -ne 'Denied' -or (Ask-Gm "$_ extra") -ne 'Usage'
    }))
$controlGC5 = $rules.GetMethod('ControlCtf',$all)
$oldGC5 = [Activator]::CreateInstance($ctfTypeEV)
$oldGC5.Map = [Activator]::CreateInstance($floorMap,[object[]]@([uint32]2060,[uint32]2060))
$oldGC5.Red = $ctorGC2.Invoke(@([Enum]::Parse($sideGC2,'Red'),$oldGC5.RedSpawns[0],[uint32]10001,$oldGC5.PSObject.BaseObject))
$activeEV.SetValue($null,$oldGC5.PSObject.BaseObject)
$openedGC5 = $controlGC5.Invoke($null,@($true))
$freshGC5 = $activeEV.GetValue($null)
$waitingGC5 = $freshGC5.WaitingPeriod
$shortGC5 = $controlGC5.Invoke($null,@($false))
Check 'GC5 replacement ends old match and immediate short start consumes signup' (
    $null -eq $openedGC5 -and !$oldGC5.Red -and $waitingGC5 -and !$freshGC5.WaitingPeriod -and
    $shortGC5 -like '*4 players*' -and !$activeEV.GetValue($null) -and !$signupEX1.GetValue($null) -and
    !$rules.GetField('closeSignup',$all).GetValue($null))
Check 'GC5 trial table takes no arguments and requires GM' (
    (Ask-Gm '/table') -eq 'Allowed' -and (Ask-Gm '/table extra') -eq 'Usage' -and (Ask-Gm '/table' Player) -eq 'Denied')
$tableGC5 = [Activator]::CreateInstance($game.GetType('Albetros.Game.Table',$true))
$tableGC5.BetType = 'NoLimit'
$frameGC5 = $rules.GetMethod('TrialTableFrame',$all).Invoke($null,@($tableGC5.PSObject.BaseObject))
Check 'GC5 empty TexasTableIndex10 matches 5987 CMsgTexasNpcInfo' (
    $frameGC5.Length -eq 60 -and [BitConverter]::ToUInt16($frameGC5,0) -eq 52 -and
    [BitConverter]::ToUInt16($frameGC5,2) -eq 2172 -and [BitConverter]::ToUInt32($frameGC5,4) -eq 101941 -and
    [BitConverter]::ToUInt32($frameGC5,20) -eq 0x6e232f -and [BitConverter]::ToUInt32($frameGC5,26) -eq 9 -and
    [BitConverter]::ToUInt32($frameGC5,38) -eq 10000 -and $frameGC5[51] -eq 0)
$trialsGC6 = '/test 1000','/test spell 1000','/up1 HP -1','/up1 0 100','/option','/offset -80','/sob 100 1 0','/activate 4294967295','/arena 2 0','/nobility 3000000 60 -1'
Check 'GC6 client trials require GM in Talk' (-not @($trialsGC6 | Where-Object {
    (Ask-Gm $_) -ne 'Allowed' -or (Ask-Gm $_ Player) -ne 'Denied' -or (Ask-Gm $_ GM $false) -ne 'Unavailable' }))
$badGC6 = '/test 65536','/test other 1','/up1 HP,Mana 2','/up1 HP 9223372036854775808','/option x','/offset 2147483648','/sob 1 2 -1','/activate -1','/arena 0 1 2','/nobility 1 2','/nobility 1 -2 3','/nobility 1 2 2147483648'
Check 'GC6 malformed trials return usage' (-not @($badGC6 | Where-Object { (Ask-Gm $_) -ne 'Usage' }))
$ownGC6 = [Activator]::CreateInstance($game.GetType('Albetros.Game.Packet.NobilityInfoString',$true))
$ownGC6.UserId = 1000001; $ownGC6.Donation = 5000000000
$pairGC6 = $nobility63.GetMethod('CreateTrial',$all).Invoke($null,@($ownGC6.PSObject.BaseObject,[uint32]3000000,[uint32]60,-1))
$iconGC6 = Encode Nobility2Packet EncodeNative ($pairGC6[0])
$rowGC6 = Encode Nobility2Packet EncodeNative ($pairGC6[1])
Check 'GC6 rank goes to self info and leaves the second silver row intact' (
    (U16 $iconGC6 4) -eq 3 -and [Text.Encoding]::ASCII.GetString($iconGC6,122,$iconGC6[121]) -eq '1000001 5000000000 0 -1' -and
    (U16 $rowGC6 4) -eq 4 -and [BitConverter]::ToInt64($rowGC6,8) -eq 3000000 -and (U32 $rowGC6 20) -eq 60 -and (U32 $rowGC6 24) -eq 0)
Check 'GC7 IRC actions require GM Talk' (-not @('/irc status','/irc stop','/irc start' | Where-Object {
    (Ask-Gm $_) -ne 'Allowed' -or (Ask-Gm $_ Player) -ne 'Denied' -or (Ask-Gm $_ GM $false) -ne 'Unavailable' }))
Check 'GC7 rejects unknown actions and extra words' (-not @('/irc','/irc join','/irc start host','/irc stop now' | Where-Object { (Ask-Gm $_) -ne 'Usage' }))
$gateTS1 = [Activator]::CreateInstance($typeType)
Check 'TS1 five per city gate and no override for hair dye' (-not @(foreach ($idTS1 in 1060020..1060024 + @(1060030)) {
    $typeType.GetField('Id',$all).SetValue($gateTS1,[uint32]$idTS1)
    if ($gateTS1.StackLimit -ne $(if ($idTS1 -eq 1060030) { 0 } else { 5 })) { $idTS1 }
}))
$oldTS1 = Item 5000002 1060020 0 $false $false $false
$costTS1 = [object[]]@([uint32]1060020,[uint32]100,[uint32]5,[int]40,[uint32]0)
Check 'TS1 old singleton counts and full bag reaches stack planning at full price' (
    $itemType.GetProperty('StackUnits',$all).GetValue($oldTS1.PSObject.BaseObject,$null) -eq 1 -and
    $game.GetType('Albetros.Game.Handler').GetMethod('TryNativeShopCost',$all).Invoke($null,$costTS1) -and $costTS1[4] -eq 500)
$whCW1 = $game.GetType('Albetros.Game.Structures+Warehouse',$true)
$posCW1 = $whCW1.GetMethod('WhToPos').Invoke($null,[object[]]@([uint32]7762))
$reloadCW1 = $whCW1.GetMethod('PosToWH').Invoke($null,[object[]]@([uint32]$posCW1))
Check 'CW1 poker deposits reload in Market storage' ($posCW1 -eq 5006 -and $reloadCW1 -eq 44)
$bagCW1 = [Activator]::CreateInstance($whCW1,[object[]]@((New-Raw $game.GetType('Albetros.Game.Player',$true)).PSObject.BaseObject))
$itemCW1 = New-Raw $game.GetType('Albetros.Game.Structures+ItemInfo',$true)
$itemCW1.UniqueID = [uint32]7762001
$bagCW1.LoadItem($itemCW1,$reloadCW1)
Check 'CW1 poker sees the Market item and counts it against the same limit' (
    $bagCW1.Get(7762001,7762) -eq $itemCW1 -and $bagCW1.RoomFor(7762,59) -and !$bagCW1.RoomFor(7762,60))
$levelMN1 = $service.GetMethod('MineLevel',$all)
Check 'MN1 only the right answer enters the local mine' ((Goes 125 2) -eq '1025 32 70' -and (Goes 126 2) -eq '1026 138 103' -and
    (Goes 127 2) -eq '1027 138 103' -and (Goes 125 1) -eq 'nowhere' -and (Goes 127 3) -eq 'nowhere' -and (Goes 4293 2) -eq '1028 148 113')
Check 'MN1 assistants offer the quiz and enforce Canyon levels' ((@(125,126,127,4293 | ForEach-Object {
    $levelMN1.Invoke($null,@([uint32]$_)) }) -join ',') -eq '40,70,70,0' -and
    $services.GetMethod('Handles',$all).Invoke($null,@([uint32]125)) -and $npcFX12.Contains('"No problem.", 1') -and $npcFX12.Contains('proverb, 2'))
$readNE1 = $game.GetType('Albetros.Game.CanyonTasks',$true).GetMethod('Read',$all)
$walkNE1 = @{}
foreach ($idNE1 in 350050,600055,30104) {
    foreach ($stateNE1 in 0,1,2,3) {
        $hasNE1 = [Func[uint32,bool]]{ param($item) $stateNE1 -eq 3 -and $item -ne 721127 }
        $queueNE1 = New-Object System.Collections.Queue
        $queueNE1.Enqueue(0)
        while ($queueNE1.Count) {
            $optNE1 = $queueNE1.Dequeue()
            $keyNE1 = "$idNE1/$stateNE1/$optNE1"
            if ($walkNE1.ContainsKey($keyNE1)) { continue }
            $pageNE1 = $readNE1.Invoke($null,@([uint32]$idNE1,$optNE1,$stateNE1,[int](68+$stateNE1),($stateNE1 -ge 2),$hasNE1))
            if (!$pageNE1 -or (!$pageNE1.Text -and !$pageNE1.Writes)) { throw "Broken Canyon task $keyNE1" }
            $walkNE1[$keyNE1] = $pageNE1.Writes
            for ($iNE1=1; $iNE1 -lt $pageNE1.Links.Count; $iNE1+=2) {
                if ($pageNE1.Links[$iNE1] -ne 255) { $queueNE1.Enqueue($pageNE1.Links[$iNE1]) }
            }
        }
    }
}
Check 'NE1 all offered tasks resolve and only three paths charge' (($walkNE1.Values.Where({$_}).Count -eq 3) -and
    $walkNE1['350050/3/1'] -match '1047/0 502/1088000' -and $walkNE1['600055/3/12'] -match '502/1088001 502/1088002 1024/0' -and
    $walkNE1['30104/3/1'] -match '502/721125 501/721127')
$resetNE1 = $game.GetType('Albetros.Game.Database+ClassNpcChange',$true).GetMethod('ForReallot',$all)
$argsNE1 = @([byte]135,[byte]70,[byte]1,[uint16[]](10,20,30,40,5))
$nextNE1 = $resetNE1.Invoke($null,$argsNE1)
$argsNE1[1] = [byte]69
Check 'NE1 Water Taoist keeps all points at 70 and cannot pay at 69' (
    ($nextNE1.GetType().GetField('NextStats',$all).GetValue($nextNE1) -join ',') -eq '0,2,3,5,95' -and !$resetNE1.Invoke($null,$argsNE1))
$missingNE4 = 700061
function Read-CelestinePage([int]$option) {
    $readNE1.Invoke($null,@([uint32]20005,$option,0,1,$false,[Func[uint32,bool]]{ param($item) $item -ne $missingNE4 }))
}
$pagesNE4 = foreach ($stepNE4 in 0..9) {
    $pageNE4 = Read-CelestinePage $stepNE4
    if (!$pageNE4.Text -or $pageNE4.Writes) { throw "Broken Celestine page $stepNE4" }
    $pageNE4.Links | Where-Object { $_ -is [int] -and $_ -ne 255 }
}
Check 'NE4 missing gem walks the rebirth and water clues without payment' (($pagesNE4 -join ',') -eq '1,2,3,4,5,6,7,8,9')
$missingNE4 = 721258
$dryNE4 = Read-CelestinePage 0
$missingNE4 = 0
Check 'NE4 Celestine needs water and all seven normal gems for one stone' (!$dryNE4.Writes -and $dryNE4.Text -match 'without the CleanWater' -and
    (Read-CelestinePage 0).Writes.Trim() -eq '502/700001 502/700011 502/700021 502/700031 502/700041 502/700051 502/700061 502/721258 501/721259')
& {
    $stoneFX = $playerType.GetMethod('PlanStoneMaterials',$all)
    $fitFX = $playerType.GetMethod('QuestRewardFits',$all)
    $silverFX = $playerType.GetMethod('QuestSilverFits',$all)
    $callsFX = New-Object 'System.Collections.Generic.List[uint32]'
    $planFX = [Func[uint32,bool]]{ param($id) $callsFX.Add($id); return $id -ne $missingFX }
    $missingFX = 721258
    $textFX = $stoneFX.Invoke($null,@($planFX))
    Check 'FX-NE1 missing CleanWater rejects the seven-gem plan before commitment' (
        $textFX -match 'without the CleanWater' -and ($callsFX -join ',') -eq '700001,700011,700021,700031,700041,700051,700061,721258')
    $callsFX.Clear()
    $missingFX = 700011
    $gemFX = $stoneFX.Invoke($null,@($planFX))
    Check 'FX-NE1 missing gem stops before water' ($gemFX -match 'seven normal gems' -and $callsFX.Count -eq 2)
    $missingFX = 0
    Check 'FX-NE1 complete materials pass planning' (!$stoneFX.Invoke($null,@($planFX)))
    Check 'FX-NE1 planned row boundaries including empty and full' (
        !$fitFX.Invoke($null,@(41)) -and $fitFX.Invoke($null,@(40)) -and
        $fitFX.Invoke($null,@(0)) -and $fitFX.Invoke($null,@(39)))
    foreach ($amountFX in 1000,5000) {
        $capFX = 1000000000 - $amountFX
        Check "FX-NE1 $amountFX silver cap inclusive" (
            $silverFX.Invoke($null,@([uint32]$capFX,[uint32]$amountFX)) -and
            !$silverFX.Invoke($null,@([uint32]($capFX+1),[uint32]$amountFX)))
    }
}
# FX-NE1: Canyon 20005, 30102 and 30103 refusals come from the plan alone. No database and no live bag:
# synthetic item types are put in Kernel.Itemtypes for this block and the previous entries are restored.
& {
    $typesNE1 = $kernel.GetField('Itemtypes',$all).GetValue($null)
    $capNE1 = [uint32]$bagType.Assembly.GetType('Albetros.Core.Common',$true).GetField('MAX_USERMONEY',$all).GetValue($null)
    $planNE1 = $playerType.GetMethod('PlanCanyonExchange',$all)
    $countNE1 = $playerType.GetMethod('NativeBagCountAfter',$all)
    $listNE1 = [Collections.Generic.List`1].MakeGenericType($writeType)
    $moneyNE1 = Find-Field $playerType '_money'
    $idsNE1 = @(700001,700011,700021,700031,700041,700051,700061,721258,721259,721125,721126,721127,721128,721129,150116,729990)
    $savedNE1 = @{}
    foreach ($idNE1 in $idsNE1) {
        if ($typesNE1.ContainsKey([uint32]$idNE1)) { $savedNE1[$idNE1] = $typesNE1[[uint32]$idNE1]; [void]$typesNE1.Remove([uint32]$idNE1) }
        $tNE1 = [Activator]::CreateInstance($typeType)
        foreach ($vNE1 in @('Id',[uint32]$idNE1), @('Name',"item$idNE1")) { $typeType.GetField($vNE1[0],$all).SetValue($tNE1,$vNE1[1]) }
        $typesNE1.Add([uint32]$idNE1,$tNE1)
    }
    $heroNE1 = New-Raw $playerType
    $script:uidNE1 = 990000
    function Bag-NE1([uint32[]]$kinds, [uint32]$lockedKind = 0, [bool]$suspicious = $false) {
        $heroNE1.Inventory = [Activator]::CreateInstance($bagType,[object[]]@(40))
        foreach ($kNE1 in $kinds) {
            $script:uidNE1++
            $iNE1 = Item $script:uidNE1 $kNE1 0 $false ($kNE1 -eq $lockedKind) $suspicious
            if ($kNE1 -eq $lockedKind) { $lockedKind = 0 }
            $dataTW.SetValue($iNE1,$typesNE1[[uint32]$kNE1])
            [void]$heroNE1.Inventory.Add([uint32]$script:uidNE1,$iNE1)
        }
    }
    function State-NE1 { "$($heroNE1.Inventory.Count)/$($moneyNE1.GetValue($heroNE1))/" + (@($heroNE1.Inventory.Values | Sort-Object UniqueID | ForEach-Object { "$($_.UniqueID):$($_.StaticID):$($_.Amount)" }) -join ',') }
    function Plan-NE1([uint32]$npc, [string]$plan, [uint32]$silver) {
        $wNE1 = [Activator]::CreateInstance($listNE1)
        $beforeNE1 = State-NE1
        $aNE1 = [object[]]@($npc,$plan,$silver,$wNE1,$null)
        $okNE1 = [bool]$planNE1.Invoke($heroNE1,$aNE1)
        [pscustomobject]@{ Ok = $okNE1; Why = [string]$aNE1[4]; Writes = $wNE1; Same = ($beforeNE1 -ceq (State-NE1))
            Rows = [int]$countNE1.Invoke($null,[object[]]@($heroNE1.Inventory.Count,$wNE1)) }
    }
    try {
        $gemsNE1 = [uint32[]]@(700001,700011,700021,700031,700041,700051,700061)
        Set-Field $heroNE1 _level ([byte]70); $moneyNE1.SetValue($heroNE1,[uint32]0)

        $locksNE1 = foreach ($kindNE1 in 700011,721258,721127,721129,721126,721128) {
            if ($kindNE1 -in 700011,721258) {
                Bag-NE1 ($gemsNE1 + [uint32]721258) $kindNE1
                $rNE1 = Plan-NE1 20005 '' 0
            } elseif ($kindNE1 -in 721127,721129) {
                Bag-NE1 @($kindNE1) $kindNE1
                $silverNE1 = if ($kindNE1 -eq 721127) { 1000 } else { 5000 }
                $rNE1 = Plan-NE1 30102 "502/$kindNE1 money += $silverNE1 " $silverNE1
            } else {
                Bag-NE1 @(721126,721128) $kindNE1
                $rNE1 = Plan-NE1 30103 '' 0
            }
            !$rNE1.Ok -and $rNE1.Same -and $rNE1.Why -ceq "Unlock item$kindNE1 first."
        }
        Check 'FX-NE1 locked materials name the item to unlock and keep bag and silver' ($locksNE1.Count -eq 6 -and $locksNE1 -notcontains $false)
        Bag-NE1 @(721127,721127) 721127
        $rNE1 = Plan-NE1 30102 '502/721127 money += 1000 ' 1000
        Check 'FX-NE1 only the unlocked spare is selected' ($rNE1.Ok -and $rNE1.Same -and $rNE1.Writes.Count -eq 1 -and
            $writeType.GetField('Item',$all).GetValue($rNE1.Writes[0]).UniqueID -eq $script:uidNE1)
        Bag-NE1 @(721127) 0 $true
        $rNE1 = Plan-NE1 30102 '502/721127 money += 1000 ' 1000
        Check 'FX-NE1 suspicious material is present but unusable' (!$rNE1.Ok -and $rNE1.Same -and $rNE1.Writes.Count -eq 0 -and
            $rNE1.Why -ceq 'I cannot use item721127 for this exchange.')

        Bag-NE1 $gemsNE1
        $rNE1 = Plan-NE1 20005 '' 0
        Check 'FX-NE1 seven gems without CleanWater name the CleanWater and keep the bag' (!$rNE1.Ok -and $rNE1.Same -and
            $rNE1.Why -ceq $playerType.GetField('CanyonCleanWater',$all).GetRawConstantValue())
        Bag-NE1 ($gemsNE1[0..5] + [uint32]721258)
        $rNE1 = Plan-NE1 20005 '' 0
        Check 'FX-NE1 a missing gem names the gems' (!$rNE1.Ok -and $rNE1.Same -and $rNE1.Why -ceq $playerType.GetField('CanyonGems',$all).GetRawConstantValue())

        Bag-NE1 ($gemsNE1 + [uint32]721258 + [uint32[]](@(729990) * 32))
        $rNE1 = Plan-NE1 20005 '' 0
        Check 'FX-NE1 a full bag still fits the CelestialStone after eight items are used' ($heroNE1.Inventory.Count -eq 40 -and
            $rNE1.Ok -and !$rNE1.Why -and $rNE1.Same -and $rNE1.Writes.Count -eq 9 -and $rNE1.Rows -eq 33)

        Bag-NE1 ([uint32[]](@(729990) * 40))
        $rNE1 = Plan-NE1 30102 '501/721126 ' 0
        Check 'FX-NE1 only a confirmed full bag asks for room' (!$rNE1.Ok -and $rNE1.Same -and $rNE1.Rows -eq 41 -and
            $rNE1.Why -ceq 'Make room in your bag for item721126.')

        Bag-NE1 ($gemsNE1 + [uint32]721258)
        $stoneNE1 = $typesNE1[[uint32]721259]; [void]$typesNE1.Remove([uint32]721259)
        try { $rNE1 = Plan-NE1 20005 '' 0 } finally { $typesNE1.Add([uint32]721259,$stoneNE1) }
        Check 'FX-NE1 missing reward metadata is neutral, not a full bag' (!$rNE1.Ok -and $rNE1.Same -and
            $rNE1.Why -ceq $playerType.GetField('CanyonRewardUnavailable',$all).GetRawConstantValue())

        Bag-NE1 @([uint32]721127)
        $rNE1 = Plan-NE1 30102 '501/721126 ' 0
        Bag-NE1 @([uint32]721126,[uint32]721128,[uint32]721129)
        $sNE1 = Plan-NE1 30103 '' 0
        Check 'FX-NE1 a duplicate quest item is named and nothing is taken' (!$rNE1.Ok -and $rNE1.Same -and $rNE1.Why -ceq 'You already carry an item for this task.' -and
            !$sNE1.Ok -and $sNE1.Same -and $sNE1.Why -ceq 'You already have item721129.')
        Bag-NE1 @([uint32]721126)
        $rNE1 = Plan-NE1 30103 '' 0
        Check 'FX-NE1 missing bandit items are named' (!$rNE1.Ok -and $rNE1.Same -and $rNE1.Why -ceq 'Bring item721126 and item721128.')

        Bag-NE1 @()
        Set-Field $heroNE1 _level ([byte]69)
        $rNE1 = Plan-NE1 30102 '501/721126 ' 0
        Set-Field $heroNE1 _level ([byte]70)
        $sNE1 = Plan-NE1 30102 '501/721126 ' 0
        Check 'FX-NE1 level 69 is refused and level 70 gets the item' (!$rNE1.Ok -and $rNE1.Same -and
            $rNE1.Why -ceq $playerType.GetField('CanyonLevel',$all).GetRawConstantValue() -and $sNE1.Ok -and $sNE1.Writes.Count -eq 1 -and $sNE1.Rows -eq 1)

        $silverNE1 = foreach ($pairNE1 in @(@(1000,721127,'502/721127 money += 1000 '),@(5000,721129,'502/721129 money += 5000 '))) {
            Bag-NE1 @([uint32]$pairNE1[1])
            $moneyNE1.SetValue($heroNE1,[uint32]($capNE1 - $pairNE1[0]))
            $atNE1 = Plan-NE1 30102 $pairNE1[2] $pairNE1[0]
            $moneyNE1.SetValue($heroNE1,[uint32]($capNE1 - $pairNE1[0] + 1))
            $overNE1 = Plan-NE1 30102 $pairNE1[2] $pairNE1[0]
            "$($atNE1.Ok)/$($overNE1.Ok)/$($overNE1.Same)/$($overNE1.Why -ceq $playerType.GetField('CanyonSilverCap',$all).GetRawConstantValue())"
        }
        Check "FX-NE1 both silver awards reach the cap exactly and refuse one above ($($silverNE1 -join ' '))" (($silverNE1 -join ' ') -eq 'True/False/True/True True/False/True/True')
    }
    finally {
        foreach ($idNE1 in $idsNE1) {
            [void]$typesNE1.Remove([uint32]$idNE1)
            if ($savedNE1.ContainsKey($idNE1)) { $typesNE1.Add([uint32]$idNE1,$savedNE1[$idNE1]) }
        }
    }
}
# RS1. Enter Handle with a real native frame and a connected loopback session.
$listenRS1 = New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback),0
$peerRS1 = New-Object Net.Sockets.TcpClient
$socketRS1 = $null
if (!$clientsEX1.IsEmpty) { throw 'RS1 needs an empty fixture registry' }
try {
    $listenRS1.Start()
    $peerRS1.Connect([Net.IPAddress]::Loopback,$listenRS1.LocalEndpoint.Port)
    $socketRS1 = $listenRS1.AcceptSocket()
    $mapRS1 = [Activator]::CreateInstance($floorMap,[object[]]@([uint32]1002,[uint32]1002))
    $casterRS1 = New-Raw $playerType
    $targetRS1 = New-Raw $playerType
    $casterRS1.UID = 1000001; $targetRS1.UID = 1000002
    Set-Field $casterRS1 '<Client>k__BackingField' $socketRS1
    Set-Field $targetRS1 '<Client>k__BackingField' $peerRS1.Client
    foreach ($pRS1 in $casterRS1,$targetRS1) {
        foreach ($gateRS1 in 'nativeSendGate','effectGate','persistenceGate') { Set-Field $pRS1 $gateRS1 (New-Object object) }
        Set-Field $pRS1 nativeCryptographer ($playerType.GetMethod('CreateNative5987Cryptographer',$all).Invoke($null,$null))
        Set-Field $pRS1 _health ([uint32]100)
        Set-Field $pRS1 ActiveStat1 ([Activator]::CreateInstance($dictAS2))
        foreach ($fieldRS1 in '_statusList','_skills') {
            Set-Field $pRS1 $fieldRS1 ([Activator]::CreateInstance((Find-Field $playerType $fieldRS1).FieldType))
        }
        $pRS1.GuildAttribute = New-Raw $attrD7
        $pRS1.Equipment = New-Raw (Find-Field $playerType Equipment).FieldType
        $pRS1.Equipment.Steed = New-Raw (Find-Field $pRS1.Equipment.GetType() Steed).FieldType
        $pRS1.Map = $mapRS1; $pRS1.MapID = 1002; $pRS1.X = 300; $pRS1.Y = 278
        $pRS1.Exchanging = $false; $pRS1.FinishedLogin = $true
        [void]$mapRS1.Objects.Add($pRS1)
        if (!$clientsEX1.TryAdd($pRS1.UID,$pRS1)) { throw 'RS1 registration failed' }
    }
    $casterRS1.X = 299
    $dispatchRS1 = [Activator]::CreateInstance($game.GetType('Albetros.Game.PacketHandler'),[object[]]@($casterRS1.PSObject.BaseObject))
    $casterRS1.AddFlag1('Riding')
    foreach ($idRS1 in [uint16]7002,[uint16]7003) {
        $rowRS1 = New-Raw $cross73.GetType()
        $rowRS1.ID = $idRS1; $rowRS1.Distance = 10
        $ranksRS1 = [Activator]::CreateInstance($r73[[uint16]11980].GetType())
        [void]$ranksRS1.Add([byte]0,$rowRS1)
        if (!$r73.Add($idRS1,$ranksRS1)) { throw 'RS1 needs an unused spell slot' }
        $casterRS1.Skills.Add($idRS1,[Activator]::CreateInstance($progress,[object[]]@($idRS1,[uint16]0,[uint32]0)))
        $casterRS1.NextAttack = [datetime]::MinValue
        $targetRS1.AddFlag1('Riding')
        $dispatchRS1.Handle([Client1022]::Magic($casterRS1.UID,$targetRS1.UID,300,278,$idRS1,0))
        Check "RS1 native 1022 skill $idRS1 dismounts only the target" ($casterRS1.ContainsFlag1('Riding') -and !$targetRS1.ContainsFlag1('Riding'))
        $r73.Remove($idRS1)
    }
    Check 'SK3 Dash refusal, rollback, paid movement and free training' (& "$PSScriptRoot\Test-SK3.ps1" -Caster $casterRS1)
} finally {
    $clientsEX1.Clear()
    if ($socketRS1) { $socketRS1.Close() }
    $peerRS1.Close(); $listenRS1.Stop()
}
[void](Most-FX2 0 65535)
$manFX2.Health = $manFX2.MaxHealth
$saveAT1 = [object[]]@($manFX2.PSObject.BaseObject,[uint32]0,[uint16]0,[uint16]0,[uint32]0)
$snapshotEX1.Invoke($null,$saveAT1)
$rowAT1 = @{ Health = [int]$saveAT1[4] }
$loginAT1 = New-Raw $playerType
$readAT1 = [Func[string,uint32]]{ param($column) [uint32]$rowAT1[$column] }
$dbType.GetMethod('LoadHealth',$all).Invoke($null,[object[]]@($loginAT1.PSObject.BaseObject,$readAT1))
Check 'AT1 login restores all 196605 saved life' ($loginAT1.Health -eq 196605 -and $loadW9.Contains('LoadHealth(user, reader.ReadUInt32)'))
$manFX2.Mana = 65400
$attackV1.GetMethod('RestoreMana',$all).Invoke($null,[object[]]@($manFX2.PSObject.BaseObject,[uint32]310))
Check 'AT1 Meditation caps 65400 plus 310 without wrapping' ($manFX2.Mana -eq 65535)

# OH1. Exercise the move gate. FinishedLogin stays false to stop before SQL.
Set-Field $heroOH nativeCryptographer (New-Raw (Find-Field $playerType nativeCryptographer).FieldType)
Set-Field $heroOH persistenceGate (New-Object object)
$heroOH.Profs = [Activator]::CreateInstance($playerType.GetField('Profs').FieldType)
$bladeOH = $heroOH.Inventory[[uint32]1596]
$bladeOH.CurrentDura = 0
$rowOH = [Activator]::CreateInstance($baseTW)
$reqOH = $rowOH.Requirements
$reqOH.Level = 70
$reqOH.WeaponSkill = 2
$rowOH.Requirements = $reqOH
$dataTW.SetValue($bladeOH,$rowOH)
$moveOH = $equipType.GetMethod('MoveNativeEquipment',$all)
$whyOH = $equipType.GetField('MoveRefusal',$all)
$argsOH = [object[]]@($bladeOH.PSObject.BaseObject,[Enum]::Parse($slotType,'WeaponR'),$true,$false,$false)
$gateOH = $kernel.GetField('worldGate',$all).GetValue($null)
$gateOH.EnterWriteLock()
try {
    $whyOH.SetValue($gearOH,'not evaluated')
    [void]$moveOH.Invoke($gearOH,$argsOH)
    Check 'OH1 absent proficiency passes even below level at zero durability' (
        $null -eq $whyOH.GetValue($gearOH) -and $canWearTW.Invoke($null,[object[]]@($heroOH,$bladeOH)))
    $skillOH = [Activator]::CreateInstance($game.GetType('Albetros.Game.Structures+ProficiencySpellStructure',$true))
    $skillOH.Level = 1
    $heroOH.Profs.Add([uint16]410,$skillOH)
    [void]$moveOH.Invoke($gearOH,$argsOH)
    Check 'OH1 known low proficiency refuses the blade' ($whyOH.GetValue($gearOH) -eq 'This weapon requires proficiency level 2.')
} finally { $gateOH.ExitWriteLock() }

function Read-MoonSpring([uint32]$npc, [int]$option, [int[]]$bag, [int]$level = 70) {
    $owns = [Func[uint32,bool]]{ param($item) $bag -contains $item }
    $readNE1.Invoke($null,@($npc,$option,0,$level,$false,$owns))
}
$deedNE4 = foreach ($step in 0..5) {
    $moon = Read-MoonSpring 30102 $step @()
    if ($step -lt 5 -and $moon.Links[1] -ne ($step+1)) { throw "Moon Spring page $step" }
    $moon.Writes
}
Check 'NE4 VillageHead offers one TrustDeed from level 70' (($deedNE4 -join '') -eq '501/721126 ' -and
    (Read-MoonSpring 30102 0 @() 69).Links[1] -eq 255 -and (Read-MoonSpring 30102 0 @(721126)).Links[1] -eq 255)
Check 'NE4 StoneBandit needs deed and sword, VillageHead pays for promise or reply' (
    (Read-MoonSpring 30103 0 @(721126)).Links[1] -eq 1 -and (Read-MoonSpring 30103 0 @(721126,721128)).Links[1] -eq 2 -and
    (Read-MoonSpring 30103 2 @(721126,721128)).Writes -eq '502/721126 502/721128 501/721129 ' -and
    (Read-MoonSpring 30102 8 @(721129)).Writes -eq '502/721129 money += 5000 ' -and
    (Read-MoonSpring 30102 7 @(721127)).Writes -eq '502/721127 money += 1000 ')

$linkNE2 = $service.GetMethod('CaptainLink',$all)
$stopsNE2 = foreach ($levelNE2 in 27,28,48,68,88,103,120,130) {
    $npcNE2 = [uint32]$(if ($levelNE2 -eq 120) { 2005 } else { 6144 })
    $choiceNE2 = $linkNE2.Invoke($null,@($npcNE2,[int]$levelNE2))
    $rideNE2 = $service.GetMethod('FreeTravelFor',$all).Invoke($null,@($npcNE2,[uint32]$choiceNE2))
    if ($rideNE2) { (Find-Field $service 'Map').GetValue($rideNE2) } else { 0 }
}
$dressNE2 = $game.GetType('Albetros.Game.NpcServices',$true).GetMethod('SolarDress',$all)
Check 'NE2 level routes and SolarSaint dress choices' (($stopsNE2 -join ' ') -eq '1002 1011 1020 1000 1015 1000 1000 0' -and
    ((1..4 | ForEach-Object { $dressNE2.Invoke($null,@([uint32]$_)) }) -join ' ') -eq '137020 137030 137040 0' -and
    $linkNE2.Invoke($null,@([uint32]2005,[int]88)) -eq 0 -and $linkNE2.Invoke($null,@([uint32]2005,[int]120)) -eq 16)
try {
    $winnerD7.SetValue($null,$aD7); $poleD7.SetValue($null,$bD7)
    $returnFX7 = $service.GetMethod('For',$all).Invoke($null,@([uint32]102091,[uint32]1,[int16]0))
    Check 'FX7 pole changes free riders before the winner changes, return costs 500' ($freeD7.Invoke($null,@($bD7)) -and
        !$freeD7.Invoke($null,@($aD7)) -and (Find-Field $service 'Cost').GetValue($returnFX7) -eq 500)
} finally { $winnerD7.SetValue($null,$null); $poleD7.SetValue($null,$null) }

$gateNE2 = $game.GetType('Albetros.Game.NpcServices',$true).GetMethod('DisCityOpen',$all)
$monNE2 = [datetime]::new(2026,12,28,20,0,0)
$daysNE2 = 0..6 | Where-Object { $gateNE2.Invoke($null,@($monNE2.AddDays($_),110)) }
Check 'NE2 Dis City server days, level and inclusive last minute' (($daysNE2 -join ',') -eq '0,2,4' -and
    !$gateNE2.Invoke($null,@($monNE2,109)) -and !$gateNE2.Invoke($null,@($monNE2.AddSeconds(-1),110)) -and
    $gateNE2.Invoke($null,@($monNE2.AddSeconds(359),110)) -and !$gateNE2.Invoke($null,@($monNE2.AddMinutes(6),110)))
$bridgesNE2 = foreach ($iNE2 in 0..7) {
    $tripNE2 = $service.GetMethod('DisCity',$all).Invoke($null,@([int]$iNE2))
    (('Map','X','Y','PreviousMap' | ForEach-Object { (Find-Field $service $_).GetValue($tripNE2) }) -join '/')
}
Check 'NE2 Canyon 8003651-58 land on DisCity1 with Ape City return' (($bridgesNE2 -join ' ') -eq '4021/320/501/1020 4021/370/440/1020 4021/420/392/1020 4021/470/343/1020 4021/269/503/1020 4021/216/450/1020 4021/166/400/1020 4021/116/350/1020')

$monkNE1 = $resetNE1.Invoke($null,@([byte]65,[byte]70,[byte]1,[uint16[]](10,20,30,40,5)))
Check 'NE1 Monk resets to Canyon profession 6 and keeps all points' (
    ($monkNE1.GetType().GetField('NextStats',$all).GetValue($monkNE1) -join ',') -eq '3,1,4,2,95')
$quoteNP4 = $playerType.GetMethod('StabilizerQuote',$all)
Check 'NP4 refinery shows the balance after permanent credit' (
    $quoteNP4.Invoke($null,@($false,'Ring',(Get-SolidifyCost $false 4 2),110)) -like '*Refine > Stabilize*Ring needs 120 points*10 more.*')
Check 'NP4 purification asks for temporary gear when none qualifies' (
    $quoteNP4.Invoke($null,@($true,$null,0,0)) -like '*Soul > Stabilize*temporary purification*Permanent Stones*')
$bigNP4 = $playerType.GetMethod('BigStonesFor',$all)
Check 'NP4 refinery uses a big stone and five small before overpaying' (
    $bigNP4.Invoke($null,@((Get-SolidifyCost $false 4),5,2)) -eq 1 -and $bigNP4.Invoke($null,@(150,4,2)) -eq 2)
Check 'NP4 soul needs all six small stones when no big stone is available' (
    $bigNP4.Invoke($null,@((Get-SolidifyCost $true 3),6,0)) -eq 0 -and $bigNP4.Invoke($null,@(60,5,0)) -eq -1)
$diceNP2 = $game.GetType('Albetros.Game.PacketHandler',$true)
$joinNP2 = $diceNP2.GetMethod('IsDiceRequest',$all)
$fNP2 = Login-Frame 20 1015 # MsgName: 15 bytes through name length, Ana, two reserved bytes
[BitConverter]::GetBytes([uint32]9999).CopyTo($fNP2,8)
$fNP2[12]=17; $fNP2[13]=1; $fNP2[14]=3; [Text.Encoding]::ASCII.GetBytes('Ana').CopyTo($fNP2,15)
$okNP2 = $joinNP2.Invoke($null,(,$fNP2)); $fNP2[12]=18
$quitNP2 = $joinNP2.Invoke($null,(,$fNP2)); $fNP2[8]=0
Check 'NP2 join and quit only at DiceKing' ($okNP2 -and $quitNP2 -and !$joinNP2.Invoke($null,(,$fNP2)))
$rollNP2 = $diceNP2.GetMethod('DiceFrame',$all).Invoke($null,[object[]][byte[]]@(6,0,1,4,6))
Check 'NP2 native dice result' ($rollNP2.Length -eq 28 -and [BitConverter]::ToUInt16($rollNP2,2) -eq 1113 -and [BitConverter]::ToUInt32($rollNP2,8) -eq 9999 -and $rollNP2[4] -eq 6 -and ($rollNP2[16..18] -join ',') -eq '1,4,6')
$chipNP2 = $diceNP2.GetMethod('DiceChip',$all)
$betNP2 = [byte[]]$rollNP2.Clone()
$betNP2[4]=0; $betNP2[5]=1; $betNP2[12]=1
[BitConverter]::GetBytes([uint32]1000).CopyTo($betNP2,16)
$acceptNP2 = $chipNP2.Invoke($null,(,$betNP2)); $betNP2[16]++
Check 'NP2 accepts Big chip and rejects altered value' ($acceptNP2 -and !$chipNP2.Invoke($null,(,$betNP2)))
$balanceNP2 = $diceNP2.GetMethod('DiceBalance',$all)
Check 'NP2 sums 10 and 11, insufficient funds, cap and invalid faces' (
    $balanceNP2.Invoke($null,@([uint32]1100,[uint32]1000,[uint32]100,1,3,6)) -eq 2000 -and
    $balanceNP2.Invoke($null,@([uint32]1100,[uint32]1000,[uint32]100,1,4,6)) -eq 200 -and
    $balanceNP2.Invoke($null,@([uint32]1000,[uint32]1000,[uint32]100,1,3,6)) -eq -1 -and
    $balanceNP2.Invoke($null,@([uint32]1000000000,[uint32]100,[uint32]0,1,3,6)) -eq -1 -and
    $balanceNP2.Invoke($null,@([uint32]200,[uint32]100,[uint32]100,2,2,2)) -eq 0 -and
    $balanceNP2.Invoke($null,@([uint32]199,[uint32]100,[uint32]100,2,2,2)) -eq -1 -and
    $balanceNP2.Invoke($null,@([uint32]200,[uint32]100,[uint32]0,0,4,6)) -eq -1 -and
    $balanceNP2.Invoke($null,@([uint32]200,[uint32]100,[uint32]0,1,7,2)) -eq -1 -and
    $balanceNP2.Invoke($null,@([uint32]200,[uint32]100,[uint32]0,1,2,7)) -eq -1)
& {
    $bad = 0
    $smallWins = 0
    $bigWins = 0
    $triples = 0
    foreach ($a in 1..6) { foreach ($b in 1..6) { foreach ($c in 1..6) {
        $sum = $a + $b + $c
        $triple = $a -eq $b -and $b -eq $c
        $small = !$triple -and $sum -ge 4 -and $sum -le 10
        $big = !$triple -and $sum -ge 11 -and $sum -le 17
        if ($triple) { $triples++ }
        if ($small) { $smallWins++ }
        if ($big) { $bigWins++ }
        foreach ($pair in @(@(100,0),@(0,100),@(100,100),@(1000,100),@(100,1000),@(0,0))) {
            $expected = 2000 - $pair[0] - $pair[1]
            if ($small) { $expected += 2 * $pair[0] }
            if ($big) { $expected += 2 * $pair[1] }
            $got = $balanceNP2.Invoke($null,@([uint32]2000,[uint32]$pair[0],[uint32]$pair[1],$a,$b,$c))
            if ($got -ne $expected) { $bad++ }
        }
    } } }
    Check 'NP2 216 rolls and six stake pairs including equal bets on triples' (
        $bad -eq 0 -and $smallWins -eq 105 -and $bigWins -eq 105 -and $triples -eq 6)
}
$yangNE9 = $game.GetType('Albetros.Game.NpcServices',$true).GetMethod('YangReward',$all)
$pairsNE9 = foreach ($rollNE9 in 0..3) {
    $pickNE9 = $yangNE9.Invoke($null,@([byte]10,$rollNE9))
    "$($pickNE9.GetType().GetField('Skill',$all).GetValue($pickNE9))/$($pickNE9.GetType().GetField('Weapon',$all).GetValue($pickNE9))"
}
Check 'NE9 Yang Canyon skill and weapon pairs' (($pairsNE9 -join ',') -eq '1250/510005,5050/530005,1300/540005,5020/580005')
Check 'NE9 Yang accepts novice Warriors but excludes Archers and promoted Trojans' ($yangNE9.Invoke($null,@([byte]20,0)) -and !$yangNE9.Invoke($null,@([byte]40,0)) -and !$yangNE9.Invoke($null,@([byte]11,0)))
$stableST1 = $game.GetType('Albetros.Game.NpcServices',$true)
$packsST1 = foreach ($iST1 in 9..19) { $stableST1.GetMethod('StablePack',$all).Invoke($null,@([uint32]$iST1)) }
Check 'ST1 mall packs by tier and colour with invalid choices excluded' (($packsST1 -join ',') -eq '0,723855,723856,723859,723860,723861,723862,723863,723864,723865,0')
$namesST1 = foreach ($idST1 in 5518,5519,5520,5591,5592,5593,5594) { [string]$stableST1.GetMethod('StableDisplay',$all).Invoke($null,@([uint32]$idST1)) }
Check 'ST1 six displays and seller at mesh 7650' (($namesST1 -join ',') -like 'Blazehoof,Zebra*,AgateSteed,Nightmare,RedSteed*,,TawnySteed*')
$mainST1 = Item 81 300000 1 $false $false $false
$minorST1 = Item 82 300000 1 $false $false $false
foreach ($mountST1 in $mainST1,$minorST1) { $dataTW.SetValue($mountST1.PSObject.BaseObject,[Activator]::CreateInstance($baseTW)) }
$mainST1.SocketProgress = 0xfb7c00
$minorST1.SocketProgress = 0x00fb7c
$pairST1 = [object[]]@($mainST1.PSObject.BaseObject,$minorST1.PSObject.BaseObject,[byte]3,$null)
$plannedST1 = $game.GetType('Albetros.Game.Handler').GetMethod('TryPlanNativeComposition',$all).Invoke($null,$pairST1)
Check 'ST1 keeper accepts two steeds and blends each channel with separate floors' ($stableST1.GetMethod('Handles',$all).Invoke($null,@([uint32]5482)) -and $plannedST1 -and
    $changeType.GetField('SocketProgress',$all).GetValue($pairST1[3]) -eq 0xe1880c -and $changeType.GetField('Progress',$all).GetValue($pairST1[3]) -eq 10)
$previewST1 = $game.GetType('Albetros.Game.NpcServices+LineagePreview',$true)
$quoteST1 = $previewST1.GetConstructors($all)[0].Invoke([object[]]@($pairST1[0],$pairST1[1],$pairST1[3]))
$matchST1 = $previewST1.GetMethod('Matches',$all)
$freshST1 = $matchST1.Invoke($quoteST1,$pairST1[0..1])
$minorST1.Plus = 3
Check 'ST1 changed spare invalidates keeper confirmation' ($freshST1 -and !$matchST1.Invoke($quoteST1,$pairST1[0..1]))
$marksFX13 = $game.GetType('Albetros.Game.SpaceMark',$true)
$buyFX13 = $marksFX13.GetMethod('CanBuy',$all)
Check 'FX13 only Water 132 through 135 can buy' ((@(100,130,131,132,133,134,135,140 | Where-Object { $buyFX13.Invoke($null,@([uint32]$_)) }) -join ',') -eq '132,133,134,135')
$mapsFX13 = $kernel.GetField('DmapHandler',$all).GetValue($null).Maps
if (!$mapsFX13.ContainsKey(1001)) {
    $fileFX13 = [IO.File]::OpenRead((Join-Path (Split-Path $game.Location) 'Map\Map\smap\1001.smap'))
    try { $mapsFX13[1001] = $mapsFX13.GetType().GetGenericArguments()[1].GetMethod('Read',$all).Invoke($null,@($fileFX13.PSObject.BaseObject,[int]1001)) } finally { $fileFX13.Dispose() }
}
$locateFX13 = $marksFX13.GetMethod('Locate',$all)
$badFX13 = @(foreach ($idFX13 in 10031..10041 + @(10043)) {
    $spellFX13 = @(25,26,27,28,29,38,31,32,33,34,35,0,37)[$idFX13-10031] + 1060000
    $markFX13 = $marksFX13.GetMethod('Seller',$all).Invoke($null,@([uint32]$idFX13))
    $landFX13 = [object[]]@($false,$null,$null)
    $shopFX13 = [object[]]@($true,$null,$null)
    if ($markFX13 -ne $marksFX13.GetMethod('Destination',$all).Invoke($null,@([uint32]$spellFX13)) -or
        !$locateFX13.Invoke($markFX13,$landFX13) -or !$locateFX13.Invoke($markFX13,$shopFX13) -or
        ($idFX13 -eq 10033 -and ($landFX13[1] -ne 776 -or $landFX13[2] -ne 483)) -or
        [Math]::Max([Math]::Abs([int]$landFX13[1]-$shopFX13[1]),[Math]::Abs([int]$landFX13[2]-$shopFX13[2])) -gt 2) { $idFX13 }
})
Check "FX13 twelve scrolls land beside their sellers ($badFX13)" (!$badFX13.Count)
$flowerDropNE6 = $game.GetType('Albetros.Game.Monster',$true).GetMethod('FlowerDrop',$all)
$badFlowerNE6 = @(foreach ($actionNE6 in 5035500,5035520,5035540,5035560) {
    $partsNE6 = foreach ($rollNE6 in 0..7) { $flowerDropNE6.Invoke($null,@([uint32]$actionNE6,$rollNE6)) }
    if (($partsNE6 -join ',') -ne '722733,722733,722734,722735,722737,722737,722738,722739') { $actionNE6 }
})
Check 'NE6 four monster actions weight both petals twice' (!$badFlowerNE6.Count -and !$flowerDropNE6.Invoke($null,@([uint32]530140,0)))
$stalkNE6 = $playerType.GetMethod('FlowerForStalk',$all)
Check 'NE6 Carl and matching stalk colors' ($services.GetMethod('Handles',$all).Invoke($null,@([uint32]3610)) -and
    $stalkNE6.Invoke($null,@([uint32]722735)) -eq 722732 -and $stalkNE6.Invoke($null,@([uint32]722739)) -eq 722736 -and !$stalkNE6.Invoke($null,@([uint32]722734)))
$silverWT1 = $services.GetMethod('WindSilver',$all)
Check 'WT1 first hand-in pays once and fails closed' ($silverWT1.Invoke($null,@(86,0)) -eq 2000 -and $silverWT1.Invoke($null,@(106,1)) -eq 0 -and $silverWT1.Invoke($null,@(90,-1)) -eq 0 -and $silverWT1.Invoke($null,@(107,0)) -eq 0)
$itemsWT1 = [IO.File]::ReadAllLines("$misc\Client5987Itemtypes.txt")
Check 'WT1 client paper and quest amulet' (($itemsWT1 -match '^711444@@RicePaper@@') -and ($itemsWT1 -match '^720985@@TransformationAmulet@@') -and $services.GetField('WindAmulet',$all).GetRawConstantValue() -eq 720985)
$entrySP1 = $services.GetMethod('SkyEntryError',$all)
Check 'SP1 Daniel allows retries until completion and refuses unknown progress' ($services.GetMethod('Handles',$all).Invoke($null,@([uint32]30055)) -and $null -eq $entrySP1.Invoke($null,@(0)) -and $entrySP1.Invoke($null,@(1)) -match 'tomorrow' -and $entrySP1.Invoke($null,@(-1)) -match 'cannot')
$floorSP1 = $services.GetMethod('SkyFloor',$all)
Check 'SP1 five opponents per landing only' (((2999..3025 | ForEach-Object { $floorSP1.Invoke($null,@([uint32]$_)) }) -join '') -eq '011111222223333344444555550')
$battleSP1 = $services.GetMethod('SkyBattle',$all)
Check 'SP1 level gates and reversed positions' ($battleSP1.Invoke($null,@([uint32]3002,105)) -eq 3 -and $battleSP1.Invoke($null,@([uint32]3004,110)) -eq -1 -and $battleSP1.Invoke($null,@([uint32]3024,70)) -eq 20)
$guardSP1 = $services.GetMethod('SkyGuardToken',$all)
Check 'SP1 25 guards and five final tokens' (@(30005..30051 | Where-Object { $guardSP1.Invoke($null,@([uint32]$_)) }).Count -eq 25 -and ((30046..30050 | ForEach-Object { $guardSP1.Invoke($null,@([uint32]$_)) }) -join ',') -eq '721104,721105,721106,721107,721108')
$sourceNE8 = $service.GetMethod('FreeTravelSource',$all)
Check 'NE8 public 2054 to captain city landing' ($services.GetMethod('Handles',$all).Invoke($null,@([uint32]7764)) -and $sourceNE8.Invoke($null,@([uint32]7764,[uint32]2054,[uint32]2054,[uint32]1000001)) -and -not $sourceNE8.Invoke($null,@([uint32]7764,[uint32]2054,[uint32]2055,[uint32]1000001)) -and (Goes 7764 1) -eq (Goes 2002 10) -and (Goes 7764 1) -like '1002 *' -and (Goes 7764 170) -eq 'nowhere')
$timeNE8 = $services.GetMethod('BossTime',$all)
$nowNE8 = [DateTime]::Now
Check 'NE8 live status and remaining revive time rounded up' ($timeNE8.Invoke($null,@($true,$nowNE8,$nowNE8)) -eq 'alive' -and $timeNE8.Invoke($null,@($false,$nowNE8.AddMilliseconds(1200),$nowNE8)) -eq 'back in 2s')
$socketCT1 = @(Select-String -LiteralPath "$iniB5\Cn_Res.ini" -Pattern '^STR_(WEAPON_OPEN_HOLE_TIP_NORMAL|EQUIP_HAVE_TWO_HOLE|OPEN_HOLE_(SUC|FAIL|USE_DIM_FAIL)|WEAPON_USE_(ONE|FIVE)_DRONG|EQU_USE_(12_DRONG|7_DIM|1_GORDEN))=')
Check 'CT1 Socket tips and results are plain text' ($socketCT1.Count -eq 10 -and !($socketCT1.Line -match '</?color') -and $socketCT1.Line -contains 'STR_OPEN_HOLE_SUC=Successfully made a socket!')
$dialogsCT1 = @(Select-String -LiteralPath "$iniB5\Cn_Res.ini" -Pattern '^STR_(DLG(EQUIP|QUALITY)UPGRADE_TIPS_CHANGE|REDUCEDMG_PROMPT_PUT_GEM(_NOT_GIFT)?|MOUNTAPPEND_EXP_(ORG|AFTER_APPEND)|EMONEY_SHOP_(NO_)?REMAIN_SPACE|AUTO_(HANGUP_DESC|PICKUP_CONDITION))=')
Check 'CT1 plain dialogs keep format arguments' ($dialogsCT1.Count -eq 10 -and !($dialogsCT1.Line -match '</?color') -and $dialogsCT1.Line -contains 'STR_MOUNTAPPEND_EXP_AFTER_APPEND=%d(+%d)/%d' -and $dialogsCT1.Line -contains 'STR_EMONEY_SHOP_REMAIN_SPACE=Inventory Space: %d')
Check 'CT1 rich attack tooltip keeps colour' (Select-String -Quiet -LiteralPath "$iniB5\Cn_Res.ini" -Pattern '^STR_ITEM_TIP_LOW_LEVEL_GOD_EQUIP_ATTACK=.*<color=.*</color>')
$lk1 = $game.GetType('Albetros.Game.Lottery',$true)
$sunLK1,$ladyLK1 = $lk1.GetMethod('Attendants',$all).Invoke($null,@())
Check 'LK1 Lottery Center attendants off the entrance' ($sunLK1.UID -eq 3953 -and $sunLK1.MapID -eq 700 -and $sunLK1.X -eq 34 -and $sunLK1.Y -eq 47 -and $sunLK1.Mesh -eq 1440 -and $ladyLK1.UID -eq 924 -and $ladyLK1.MapID -eq 700 -and $ladyLK1.X -eq 40 -and $ladyLK1.Y -eq 50 -and $ladyLK1.Mesh -eq 9236)
Check 'LK1 gem exchange and remaining boxes' ($playerType.GetMethod('IsNativeNpcRecipeOption',$all).Invoke($null,[object[]]@([uint32]3953,[uint32]1)) -and $lk1.GetMethod('Rules',$all).Invoke($null,[object[]]@(7,10)) -match '27 CPs.*3 tries left today')
$bindJL1 = $snapshotAS3.GetMethod('BindAttributes',$all)
$cmdJL1 = [Activator]::CreateInstance($bindJL1.GetParameters()[0].ParameterType)
try {
    $fieldsJL1 = $bindJL1.Invoke($fixtureAS3,@($cmdJL1))
    $valuesJL1 = foreach ($keyJL1 in '@s0','@s1','@s2','@s3','@s4','@rank','@xp') { $cmdJL1.Parameters[$keyJL1].Value }
    Check 'JL1 binds the original attributes, points, level and XP after a later level change' (
        $fieldsJL1 -eq 'Strength=@s0,Agility=@s1,Vitality=@s2,Spirit=@s3,StatPoints=@s4,Level=@rank,Experience=@xp' -and
        ($valuesJL1 -join ',') -eq '12,32,4,7,9,11,5040')
} finally { $cmdJL1.Dispose() }
Check 'JL1 cannot begin with a partial snapshot' ($rememberAS3.Invoke([Activator]::CreateInstance($snapshotAS3,$true),@("experience 5040`nstate TestBot1 level=11 life=300/300")) -eq 0)
Check 'INTERACT keeps displaced dialogs until cleanup and scopes a decline to its recipient' (
    $handlerPT1.Contains('c.Redirects.Count == 0') -and $handlerPT1.Contains('peer.Redirects.Remove(user.UID)') -and
    -not $handlerPT1.Contains('a.Redirects = null'))
Check 'D30 VIP refuses a null grant before planning a pack debit' (
    $player16 -cmatch 'var next = vip\.After\(star, Database\.UnixNow\(\), out refusal\);\s+if \(next == null\) return null;\s+change = new Database\.VipChange\(vip, next\);\s+return new\[\] \{ new Database\.InventoryWrite\(pack,')
$spotBS1 = [object[]]@([uint32]1762,[uint16]527,[uint16]328,60,$null)
[void]$city.GetMethod('Nearest',$all).Invoke($null,$spotBS1)
Check 'BS1 six Grotto floors and the nearest SnowBanshee landing' (
    -not @(1762,1927,1999,2054,2055,2056 | Where-Object { !$newMaps.ContainsKey([int]$_) }) -and
    $spotBS1[1] -eq 538 -and $spotBS1[2] -eq 334 -and (Free-On 1762 538 334))
$frameBS2 = $spawnType.GetMethod('EncodeLiveMonster',$all).Invoke($null,@($bGC4))
$beforeBS2 = $killsGC4.GetValue($null)
Check 'BS2 GM boss commands, full spawn HP and reward-free removal' (
    (Ask-Gm '/boss 3589') -eq 'Allowed' -and (Ask-Gm '/boss all' PM) -eq 'Denied' -and
    (Ask-Gm '/boss SnowBanshee kill') -eq 'Allowed' -and [BitConverter]::ToUInt32($frameBS2,94) -eq 5000000 -and
    $monster11.GetMethod('DismissBoss',$all).Invoke($bGC4,@()) -and !$bGC4.Alive -and
    !$mapGC4.Objects.Contains($bGC4) -and $killsGC4.GetValue($null) -eq $beforeBS2)
$typesBS2 = $kernel.GetField('BaseMonsters',$all).GetValue($null)
$infoBS2 = $bGC4.BaseMonster
$infoBS2.Name = 'SnowBanshee'
Set-Field $infoBS2 'Id' ([uint32]3589)
$typesBS2[[uint32]3589] = $infoBS2.PSObject.BaseObject
$gmBS2 = New-ManV1 1500
$gmBS2.Name = 'TestBot1'
$gmBS2.Permission = 'GM'
$socketBS2 = [Net.Sockets.Socket]::new('InterNetwork','Stream','Tcp')
try {
    Set-Field $gmBS2 '<Client>k__BackingField' $socketBS2
    $summonsBS2 = foreach ($caseBS2 in @(1762,8192,538,334),@(1000,8192,500,650),@(1011,24576,566,563),@(1002,8,300,278)) {
        $idBS2 = [uint32]$caseBS2[0]
        $rowBS2 = [Activator]::CreateInstance($rowFX12)
        $rowBS2.MapID = $rowBS2.DocID = $idBS2
        $rowBS2.Type = [uint32]$caseBS2[1]
        $mapsFX12[$idBS2] = $rowBS2.PSObject.BaseObject
        $arenaBS2 = [Activator]::CreateInstance($floorMap,[object[]]@($idBS2,$idBS2))
        $gmBS2.Map = $arenaBS2
        $tileBS2 = [object[]]@($idBS2,[uint16]$caseBS2[2],[uint16]$caseBS2[3],60,$null)
        [void]$city.GetMethod('Nearest',$all).Invoke($null,$tileBS2)
        Set-Field $gmBS2 '_location' ([Activator]::CreateInstance($gmBS2.Location.GetType(),[object[]]@([int]$tileBS2[1],[int]$tileBS2[2])))
        foreach ($nameBS2 in 'SnowBanshee','all') {
            $rules.GetMethod('BossCommand',$all).Invoke($null,[object[]]@($gmBS2.PSObject.BaseObject,[string[]]@('boss',$nameBS2)))
        }
        @($arenaBS2.Objects | Where-Object { $_.Alive -and $_.BaseMonster.Name -eq 'SnowBanshee' -and
            [Math]::Max([Math]::Abs([int]$_.X-$gmBS2.X),[Math]::Abs([int]$_.Y-$gmBS2.Y)) -eq 5 }).Count -eq 2
    }
    Check 'BS2 named and all summons stand five steps away on 1762, 1000, 1011 and 1002' ($summonsBS2.Count -eq 12 -and $summonsBS2 -notcontains $false)
} finally { $socketBS2.Dispose() }
$simonLB = $game.GetType('Albetros.Game.Player').GetMethod('SimonReward',$all)
$boxLB = $game.GetType('Albetros.Game.Handler').GetMethod('AncestorPrize',$all)
$gemsLB = foreach ($drawLB in 0..7) { $simonLB.Invoke($null,[object[]]@([uint32]13,$drawLB)) }
Check 'LB1 Simon gives 2 or 4 Meteors, a weighted normal gem or an AncestorBox' (
    ($simonLB.Invoke($null,@([uint32]11,0)) -join ',') -eq '1088001,1088001' -and
    ($simonLB.Invoke($null,@([uint32]12,0)) -join ',') -eq '1088001,1088001,1088001,1088001' -and
    ($gemsLB -join ',') -eq '700051,700061,700031,700041,700001,700011,700021,700051' -and
    ($simonLB.Invoke($null,@([uint32]14,0)) -join ',') -eq '721540')
$prizesLB = foreach ($drawLB in 0..7) { $boxLB.Invoke($null,[object[]]@($drawLB)) -join ',' }
Check 'LB1 AncestorBox has all eight Canyon draws' (($prizesLB -join '|') -eq '1088001,1088001,1088001|1088001,1088001,1088001,1088001,1088001|1088000|700031|700001|700011|700062|700022')
$rowsLB = $game.GetType('Albetros.Game.Database').GetMethod('LabyrinthGenerators',$all).Invoke($null,$null)
$totalsLB = @(0,0,0,0)
for ($iLB=0; $iLB -lt $rowsLB.GetLength(0); $iLB++) {
    $totalsLB[($rowsLB[$iLB,0]-1351)] += $rowsLB[$iLB,5]
}
Check 'LB1 Canyon regular spawn capacities before existing map overrides' ($rowsLB.GetLength(0) -eq 651 -and ($totalsLB -join ',') -eq '927,1600,1619,2136')
$dropLB = $game.GetType('Albetros.Game.Monster').GetMethod('LabyrinthDrop',$all)
$drawsLB = foreach ($pairLB in @(@(1351,20),@(1351,25),@(1352,35),@(1352,40),@(1353,50),@(1353,55),@(1354,100),@(1354,20))) {
    $paramsLB = [object[]]@([uint32]$pairLB[0],[uint32](1050000+$pairLB[1]),0)
    $itemLB = $dropLB.Invoke($null,$paramsLB)
    if ($itemLB) { "$itemLB/$($paramsLB[2])" } else { '-' }
}
Check 'LB1 floor-specific diamonds and tokens with Canyon denominators' (($drawsLB -join ',') -eq '721533/50,721537/150,721534/70,721538/150,721535/100,721539/150,721536/250,-')
$portraitRC1 = $game.GetType('Albetros.Game.NpcServices',$true).GetMethod('Portrait',$all)
$encodeRC1 = $game.GetType('Albetros.Game.Packet.NpcReply',$true).GetMethod('EncodeNativeDialog',$all)
$picRC1 = $portraitRC1.Invoke($null,@([uint16]183))
$frameRC1 = $encodeRC1.Invoke($null,@($picRC1,[uint32]1))
Check 'RC1 NPC portrait travels in Data with no answer option' ($frameRC1 -and [BitConverter]::ToUInt16($frameRC1,12) -eq 183 -and $frameRC1[14] -eq 255 -and $frameRC1[15] -eq 4)
Check 'RC1 no request for NpcFace/0.dds' ($null -eq $portraitRC1.Invoke($null,@([uint16]0)))
$missingRC1 = foreach ($buttonRC1 in 'AllBtn','OtherBtn') {
    $patternRC1 = "(?m)^\[Xinshop_$buttonRC1\](\r?\nFrameAmount=3(?:\r?\nFrame\d=[^\r\n]+){3})"
    $sourceRC1 = [regex]::Match($framesRC1,$patternRC1)
    if (!$sourceRC1.Success -or !$framesRC1.Contains("[Shop_$buttonRC1]" + $sourceRC1.Groups[1].Value)) { $buttonRC1 }
}
Check 'RC1 both legacy shop buttons use all three 5987 frames' (!$missingRC1)
$coatDY1 = $playerType.GetMethod('MissingBlackCoat',$all)
$artDY1 = & "$PSScriptRoot\Measure-DyeArt.ps1"
Check 'DY1 starter coat lacks black art while 133015 has all four textures and icon' ($coatDY1.Invoke($null,@([uint32]132009)) -and !$coatDY1.Invoke($null,@([uint32]133015)))
Check 'DY1 payment guard matches known 5987 coat gaps' ($artDY1.Count -gt 0 -and !@($artDY1 | Where-Object {
    $coatDY1.Invoke($null,@([uint32]$_.Id)) -ne (!$_.Icon -or $_.Missing -like '*texture*')
}).Count)
$shopDY1 = $game.GetType('Albetros.Game.NpcServices',$true)
$mappedDY1 = $shopDY1.GetMethod('BlackCoatMapped',$all)
$limitedDY1 = $shopDY1.GetMethod('LimitedRoomColors',$all)
Check 'DY1 black offer warns on unresolved coats' (!@($artDY1 | Where-Object {
    $mappedDY1.Invoke($null,@([uint32]$_.Id)) -ne ($_.Icon -and !$_.Missing)
}).Count)
$roomDY1 = & "$PSScriptRoot\Measure-DyeArt.ps1" -Slot Armor,Helmet,Shield -Color (3..9)
Check 'DY1 room warnings match mapped coat gaps and all seven helmet and shield samples resolve' (
    @($roomDY1 | Where-Object { $_.Id -in 111003,900003,900113 -and $_.Icon -and !$_.Missing }).Count -eq 21 -and
    !@($roomDY1 | Where-Object { $_.Slot -eq 'Armor' -and
        ($_.Missing -like '*texture*') -ne ($_.Color -gt 3 -and $limitedDY1.Invoke($null,@([uint32]$_.Id)))
    }).Count)
$saleSU1 = $playerType.GetMethod('StatueSaleRefusal', $all)
Check 'SU1 StatueScroll needs 50000 personal silver and a free slot' (
    $saleSU1.Invoke($null,@([uint32]49999,39)) -like '*50000 silver*' -and
    $null -eq $saleSU1.Invoke($null,@([uint32]50000,39)) -and
    $saleSU1.Invoke($null,@([uint32]50000,40)) -like '*bag is full*' -and
    $playerP2.Contains('TryNativeShopBuy(720020, 1, false, StatuePrice, 0)'))
Check 'SU1 warns before offering the paid choice' (
    $npcFX12 -match 'npcID == 380 && linkBack == 2\)\s*\{\s*NpcServices.Page\(user, 123, "You cannot place statues yet\. Buy a StatueScroll for 50,000 silver anyway\?",\s*"Yeah\.", 3, "No, thanks\.", 255')
$useSU1 = $game.GetType('Albetros.Game.Handler',$true).GetMethod('StatueUseRefusal',$all)
$rankSU1 = $useSU1.GetParameters()[1].ParameterType
Check 'SU1 checks guild map and rank before placement' (
    $useSU1.Invoke($null,@([uint32]1002,$rankSU1::GuildLeader)) -like '*guild map*' -and
    $useSU1.Invoke($null,@([uint32]1038,$rankSU1::None)) -like '*Guild Leader*' -and
    $null -eq $useSU1.Invoke($null,@([uint32]1038,$rankSU1::GuildLeader)))
$laySU1 = $useSU1.DeclaringType.GetMethod('StatueLayFrame',$all).Invoke($null,@())
Check 'SU1 5987 LayNpc opens the statue window with region 3 and look 1130' (
    $laySU1.Length -eq 28 -and [BitConverter]::ToString($laySU1,0,4) -eq '14-00-EF-07' -and
    [BitConverter]::ToString($laySU1,8,12) -eq '03-00-00-00-6A-04-00-00-05-00-09-00')
$readCL3 = $clanWire.GetMethod('RequestedFlag',$all)
$showCL3 = $clanWire.GetMethod('UnoccupiedFlag',$all)
[byte[]]$clickCL3 = New-Object byte[] 144
$clickCL3[0] = 136
$clickCL3[2] = 33
$clickCL3[3] = 5
$clickCL3[4] = 6
[BitConverter]::GetBytes([uint32]101889).CopyTo($clickCL3,12)
$uidCL3 = $readCL3.Invoke($null,(,$clickCL3))
$clickCL3[4] = 1
Check 'CL3 reads the flag at 12 and rejects cancel and wrong map' (
    $uidCL3 -eq 101889 -and $readCL3.Invoke($null,(,$clickCL3)) -eq 0 -and
    $null -eq $showCL3.Invoke($null,@($uidCL3,[uint32]1011,[uint16]7910,[uint16]100)))
$leadCL3 = $showCL3.Invoke($null,@($uidCL3,[uint32]1002,[uint16]7910,[uint16]100))
$soloCL3 = $showCL3.Invoke($null,@([uint32]101903,[uint32]1000,[uint16]7982,[uint16]0))
Check 'CL3 Wind Plain leader and Desert visitor see unowned Canyon pools' (
    $leadCL3.Length -eq 144 -and [BitConverter]::ToString($leadCL3,0,8) -eq '88-00-21-05-06-00-00-00' -and
    [BitConverter]::ToUInt32($leadCL3,8) -eq $uidCL3 -and [BitConverter]::ToUInt32($leadCL3,12) -eq $uidCL3 -and
    $leadCL3[16] -eq 5 -and $leadCL3[93] -eq 1 -and [BitConverter]::ToUInt32($leadCL3,120) -eq 0 -and
    [BitConverter]::ToUInt32($leadCL3,100) -eq 722458 -and [BitConverter]::ToUInt32($leadCL3,104) -eq 722458 -and
    $soloCL3[16] -eq 2 -and $soloCL3[93] -eq 0 -and [BitConverter]::ToUInt32($soloCL3,100) -eq 722478)
$clickCL3[4] = 0
[BitConverter]::GetBytes([uint32]101887).CopyTo($clickCL3,8)
[BitConverter]::GetBytes([uint32]999999).CopyTo($clickCL3,120)
$noticeCL3 = $clansType.GetMethod('ChallengeNotice',$all)
Check 'CL3 challenge uses identity at 8 and enforces Canyon age and zero fee' (
    $readCL3.Invoke($null,(,$clickCL3)) -eq 101887 -and
    $noticeCL3.Invoke($null,@([uint16]100,[uint32]1,[uint32]86400)) -like '*24 hours*' -and
    $noticeCL3.Invoke($null,@([uint16]100,[uint32]1,[uint32]86401)) -like '*no challenge fee*' -and
    $noticeCL3.Invoke($null,@([uint16]10,[uint32]1,[uint32]86401)) -like '*Clan Leader*')
$scheduleCL3 = $clansType.GetMethod('WarSchedule',$all)
Check 'CL3 Clan Manager shows five minutes for entry and the 21:00 close' (
    $scheduleCL3.Invoke($null,@([datetime]'2027-01-01T20:30:00')) -like '*ends at 20:35*' -and
    $scheduleCL3.Invoke($null,@([datetime]'2027-01-01T20:35:00')) -like '*closed*21:00*' -and
    $scheduleCL3.Invoke($null,@([datetime]'2027-01-01T21:00:00')) -like '*next*20:00*')
$guildGU = $game.GetType('Albetros.Game.Structures+Guild',$true)
$battleGU = $game.GetType('Albetros.Game.Structures+GuildAttr',$true).GetMethod('BattleDonation',$all)
$scoresGU = foreach ($gapGU in 0,1,10,11,20,21,30,31) { $battleGU.Invoke($null,@($gapGU,[uint32]0)) }
Check 'GU1 Canyon PK level gaps and excluded guild map' (
    ($scoresGU -join ',') -eq '10,5,5,3,3,2,2,1' -and $battleGU.Invoke($null,@(0,[uint32]128)) -eq 0)
$partsGU = [int[]]@(1,20,0,-10,0,1,2,4,8,999)
Check 'GU1 all four flowers count once with signed PK and no previous total' (
    $guildGU.GetMethod('DonationTotal',$all).Invoke($null,(,$partsGU)) -eq 26)
$rankGU = $game.GetType('Albetros.Game.Structures+Guild+DonationRow',$true)
$boardGU = $guildGU.GetMethod('DonationBoard',$all)
$rowsGU = [Activator]::CreateInstance($boardGU.GetParameters()[1].ParameterType)
foreach ($iGU in 0..12) {
    $rGU = [Activator]::CreateInstance($rankGU,$true)
    $rGU.Name = "Donor$iGU"
    $rGU.Rank = 990
    $rGU.Points = [int[]]@(1,($iGU*20),0,0,0,0,0,0,0,(1+$iGU*20))
    $rowsGU.Add($rGU)
}
$fGU = $boardGU.Invoke($null,[object[]]@([byte]9,$rowsGU))
Check 'GU1 total ranking caps at ten and puts the largest donor first' (
    $fGU.Length -eq 700 -and $fGU[4] -eq 9 -and $fGU[6] -eq 10 -and
    [BitConverter]::ToInt32($fGU,60) -eq 241 -and [Text.Encoding]::ASCII.GetString($fGU,64,7) -eq 'Donor12' -and
    [BitConverter]::ToInt32($fGU,128) -eq 221)
$openGU = $guildType.GetMethod('NewRecruitNotice',$all)
$reqGU = [byte[]]@(12,0,179,8,2,0,0,0,6,0,0,0,0,0,0,0,0,0,0,0)
$adGU = $openGU.Invoke($null,[object[]]@($reqGU,[uint32]6))
Check 'GU2 Recruit opens the new notice for guild 6 only' (
    $adGU.Length -eq 292 -and [BitConverter]::ToUInt16($adGU,2) -eq 2225 -and
    [BitConverter]::ToUInt32($adGU,4) -eq 6 -and $null -eq $openGU.Invoke($null,[object[]]@($reqGU,[uint32]7)))
$costGU = $guildGU.GetMethod('ArsenalCost',$all)
Check 'GU3 Canyon unlock tiers and duplicate rejection' (
    ($costGU.Invoke($null,[object[]]@(0,7)) -eq 5000000) -and ($costGU.Invoke($null,[object[]]@(129,2)) -eq 10000000) -and
    ($costGU.Invoke($null,[object[]]@(31,5)) -eq 15000000) -and ($costGU.Invoke($null,[object[]]@(127,7)) -eq 20000000) -and
    ($costGU.Invoke($null,[object[]]@(128,7)) -eq 0))
$polesGU = $guildGU.GetMethod('ArsenalInfo',$all).Invoke($null,[object[]]@(129,0))
Check 'GU3 GU4 empty headgear and tower open with zero shared BP' (
    $polesGU.Length -eq 224 -and [BitConverter]::ToUInt16($polesGU,2) -eq 2201 -and [BitConverter]::ToInt32($polesGU,16) -eq 0 -and
    $polesGU[20] -eq 8 -and $polesGU[44] -eq 1 -and $polesGU[68] -eq 0 -and $polesGU[192] -eq 7 -and $polesGU[212] -eq 1)
$boostGU = $guildGU.GetMethod('BoostCost',$all)
Check 'GU4 open slot, full upgrade price, duplicate and locked refusal' (
    $boostGU.Invoke($null,[object[]]@(1,0,0,1)) -eq 60000000 -and $boostGU.Invoke($null,[object[]]@(1,0,1,2)) -eq 100000000 -and
    $boostGU.Invoke($null,[object[]]@(1,0,2,2)) -eq 0 -and $boostGU.Invoke($null,[object[]]@(1,1,0,1)) -eq 0)
$slotsGU = $guildGU.GetMethod('DecodeBoosts',$all).Invoke($null,[object[]]@('1:20,2:20,2:20,2:20,2:20,2:20,2:10,0:0',127))
$totalGU = $guildGU.GetMethod('ActivePower',$all).Invoke($null,[object[]]@($slotsGU,[long]10,$polesGU))
$shareGU = $guildGU.GetMethod('RankShare',$all)
Check 'GU4 strongest five, expiry and rank fractions' (
    $totalGU -eq 10 -and $polesGU[32] -eq 1 -and $polesGU[56] -eq 2 -and $polesGU[176] -eq 0 -and
    $shareGU.Invoke($null,[object[]]@($totalGU,990)) -eq 9 -and $shareGU.Invoke($null,[object[]]@($totalGU,210)) -eq 1)
$localGU = $handlerW10.GetMethod('LocalGuildRewards',$all)
$requestGU = [byte[]]::new(100); $requestGU[0]=92; $requestGU[2]=39; $requestGU[3]=4; $requestGU[4]=1; $requestGU[6]=1; $requestGU[10]=1
$replyGU = $localGU.Invoke($null,[object[]]@($requestGU,'TestGuild'))
$requestGU[6]=3
Check 'GU5 local CTF explains payout and names Guild War winner only for event one' (
    $replyGU -like '*EXP directly*TestGuild*' -and $null -eq $localGU.Invoke($null,[object[]]@($requestGU,'TestGuild')))
Check 'GU6 alternate appointment keeps name and rank' ((Read-Guild (Guild-Frame 34 990 @('Tester'))) -eq '28/990/70/Tester')
$relationGU = $handlerW10.GetMethod('GuildRelationError',$all)
Check 'GU6 duplicate alliance refused but either side can clear a one-sided alliance' (
    $relationGU.Invoke($null,@(7,$true,$true,$false)) -like '*already allies*' -and
    $null -eq $relationGU.Invoke($null,@(8,$false,$true,$false)) -and
    $null -eq $relationGU.Invoke($null,@(8,$true,$false,$false)))
Check 'GU6 enemy requires a free relation on both sides' (
    $relationGU.Invoke($null,@(9,$false,$true,$false)) -like '*alliance*' -and
    $relationGU.Invoke($null,@(9,$false,$false,$true)) -like '*already*' -and
    $null -eq $relationGU.Invoke($null,@(9,$false,$false,$false)))
# D6. Reuse GC2's isolated match after removing its synthetic drop.
$priorD6 = $activeEV.GetValue($null)
try {
    $activeEV.SetValue($null,$matchGC2.PSObject.BaseObject)
    $matchGC2.ScoreLimit = 5
    $redD6 = $matchGC2.Red
    $blueD6 = $matchGC2.Blue
    [void]$matchGC2.Map.Remove($groundGC2,$true)
    Set-Field $carrierGC2 '_health' ([uint32]100)
    Set-Field $carrierGC2 'ActiveStat1' ([Activator]::CreateInstance($oneBN1.ActiveStat1.GetType()))
    $hitD6 = $attackV1.GetMethod('DealDamage',$all)
    $hitD6.Invoke($null,[object[]]@($hitEV,$carrierGC2.PSObject.BaseObject,$blueD6.Flag.PSObject.BaseObject,[uint32]5000))
    $takenD6 = !$blueD6.FlagAtBase -and $carrierGC2.CaptureFlagOwner -eq 'Blue'
    $fellD6 = $teamType69.GetMethod('DropOnDeath',$all).Invoke($redD6.PSObject.BaseObject,@($carrierGC2.PSObject.BaseObject))
    $hitD6.Invoke($null,[object[]]@($hitEV,$carrierGC2.PSObject.BaseObject,$groundGC2.PSObject.BaseObject,[uint32]20000))
    $carrierGC2.X = $redD6.Flag.X + 8; $carrierGC2.Y = $redD6.Flag.Y
    $redD6.Capture($carrierGC2)
    Check 'D6 recovered flag stays carried eight tiles out' ($takenD6 -and $fellD6 -and !$redD6.Score -and
        !$matchGC2.Map.Objects.Contains($groundGC2) -and $carrierGC2.ContainsFlag2('CaryingFlag'))
    $carrierGC2.X = $redD6.Flag.X + 7
    $redD6.Capture($carrierGC2)
    $redD6.Capture($carrierGC2)
    Check 'D6 delivery restores blue and scores once' ($redD6.Score -eq 1 -and $blueD6.FlagAtBase -and
        $matchGC2.Map.Objects.Contains($blueD6.Flag) -and $carrierGC2.CaptureFlagOwner -eq 'NONE' -and !$carrierGC2.ContainsFlag2('CaryingFlag'))
} finally { $activeEV.SetValue($null,$priorD6) }
$listD6 = $handlerW10.GetMethod('LocalCtfList',$all)
$pageD6 = $queryW10.Clone(); $pageD6[4] = 9
$rowsD6 = $listD6.Invoke($null,[object[]]@($pageD6,$matchGC2.PSObject.BaseObject))
Check 'D6 CTF window shows captured flag and team sizes without guild cash' (
    $rowsD6.Length -eq 110 -and [BitConverter]::ToUInt16($rowsD6,0) -eq 102 -and [BitConverter]::ToInt32($rowsD6,14) -eq 2 -and
    [Text.Encoding]::ASCII.GetString($rowsD6,30,3) -eq 'Red' -and [BitConverter]::ToInt32($rowsD6,46) -eq 1 -and
    [BitConverter]::ToInt32($rowsD6,50) -eq 1 -and [BitConverter]::ToInt64($rowsD6,54) -eq 0 -and
    [BitConverter]::ToInt32($rowsD6,62) -eq 0 -and [Text.Encoding]::ASCII.GetString($rowsD6,66,4) -eq 'Blue')
$pageD6[4] = 1
$emptyD6 = $listD6.Invoke($null,[object[]]@($pageD6,$null))
Check 'D6 guild history clears stale counts and explains both EXP awards' (
    [BitConverter]::ToInt64($emptyD6,10) -eq 0 -and [BitConverter]::ToInt32($emptyD6,18) -eq 0 -and $replyGU -like '*1 ExpBall for winners*half*')
$winnerD2 = $services.GetMethod('EliteFirstWins',$all)
Check 'D2 timeout uses damage then battle power then lower character ID' (
    $winnerD2.Invoke($null,@([long]41,[long]40,1,2,[uint32]9,[uint32]8)) -and
    !$winnerD2.Invoke($null,@([long]40,[long]40,1,2,[uint32]8,[uint32]9)) -and
    $winnerD2.Invoke($null,@([long]40,[long]40,2,2,[uint32]8,[uint32]9)))
$entrantD2.Map = New-Raw ($game.GetType('Albetros.Game.NpcServices+EliteFinal',$true))
$entrantD2.MapID = 700
$snapshotEX1.Invoke($null,$landingD2)
Check 'D2 disconnect in the final saves the original signup tile' (
    $entrantD2.MapID -eq 700 -and ($landingD2[1..3] -join ' ') -eq '1002 300 281')
$typeD3 = $game.GetType('Albetros.Game.PacketHandler',$true)
$saveD3 = $typeD3.GetMethod('SaveEliteStandings',$all)
$readD3 = $typeD3.GetMethod('ReadEliteStandings',$all)
$dirD3 = [IO.Directory]::CreateDirectory([IO.Path]::Combine([IO.Path]::GetTempPath(),[guid]::NewGuid().ToString())).FullName
try {
    $qD3 = [byte[]]::new(40)
    $qD3[0]=32; $qD3[2]=175; $qD3[3]=8; $qD3[8]=2
    $argsD3 = [object[]]@($dirD3,2,[uint32[]](11..18),[uint32[]](21..28),[string[]]('A','B','C','D','E','F','G','H'))
    $saveD3.Invoke($null,$argsD3)
    $rD3 = $readD3.Invoke($null,[object[]]@($dirD3,$qD3))
    Check 'D3 top eight from disk' ($rD3.Length -eq 328 -and $rD3[16] -eq 8 -and $rD3[56] -eq 11 -and $rD3[284] -eq 7 -and $rD3[288] -eq 72 -and $rD3[304] -eq 28 -and $rD3[308] -eq 18)
    $argsD3[2]=[uint32[]](99,98); $argsD3[3]=[uint32[]](31,32); $argsD3[4]=[string[]]('Winner','Second')
    $saveD3.Invoke($null,$argsD3)
    $pairD3 = $readD3.Invoke($null,[object[]]@($dirD3,$qD3))
    $qD3[8]=1
    Check 'D3 final replaces old ranks only in its own group' (
        $pairD3[56] -eq 99 -and $pairD3[92] -eq 98 -and $pairD3[128] -eq 0 -and
        ($readD3.Invoke($null,[object[]]@($dirD3,$qD3)))[56] -eq 0)
} finally {
    [IO.File]::Delete([IO.Path]::Combine($dirD3,'ElitePk-2.rank'))
    [IO.Directory]::Delete($dirD3)
}
$drawD3 = $game.GetType('Albetros.Game.NpcServices+EliteBracket',$true)
$resultD3 = $services.GetMethod('EliteWinnerId',$all)
Check 'D3 sole entrant advances despite lower power or score' (
    $resultD3.Invoke($null,@($false,$true,[long]9,[long]0,5,1,[uint32]1,[uint32]2)) -eq 2 -and
    $resultD3.Invoke($null,@($true,$false,[long]0,[long]9,1,5,[uint32]1,[uint32]2)) -eq 1)
foreach ($sizeD3 in 2..16) {
    $bD3 = [Activator]::CreateInstance($drawD3,[object[]]@(,([uint32[]](1..$sizeD3))))
    $doneD3 = $false
    $podiumD3 = @()
    for ($roundD3=0; !$doneD3 -and $roundD3 -lt 5; $roundD3++) {
        $seedsD3 = $drawD3.GetField('Seeds',$all).GetValue($bD3)
        $halfD3 = [int]($seedsD3.Length / 2)
        if ($halfD3 -eq 1) { $podiumD3 = @($seedsD3) + $podiumD3 }
        for ($iD3=$halfD3-1; $iD3 -ge 0; $iD3--) {
            if ($seedsD3[$iD3+$halfD3]) {
                $winD3 = $seedsD3[$iD3]
                if ($halfD3 -eq 1 -and $podiumD3.Count -eq 2 -and $sizeD3 -ge 4) {
                    # Both semifinal losers absent. Higher battle power decides and the final still runs.
                    $winD3 = $resultD3.Invoke($null,@($false,$false,[long]0,[long]0,1,2,$seedsD3[1],$seedsD3[0]))
                }
                $doneD3 = $drawD3.GetMethod('Settle',$all).Invoke($bD3,@($iD3,$winD3))
            }
        }
    }
    $placesD3 = $drawD3.GetField('Places',$all).GetValue($bD3)
    Check "D3 $sizeD3 entrants reverse finish order and playoff" ($doneD3 -and
        $placesD3.Count -eq [Math]::Min(8,$sizeD3) -and ($placesD3 -notcontains 0) -and
        @($placesD3 | Sort-Object -Unique).Count -eq $placesD3.Count -and
        $podiumD3.Count -eq $(if ($sizeD3 -ge 4) {4} else {2}) -and
        ($placesD3[0..($podiumD3.Count-1)] -join ',') -eq ($podiumD3 -join ','))
}
foreach ($hallCA1 in [uint32[]]@(1858,1860)) {
    $roomCA1 = [Activator]::CreateInstance($floorMap,[object[]]@($hallCA1,$hallCA1))
    $currencyCA1 = [int]($hallCA1 -eq 1860)
    $badCA1 = @(0..19 | Where-Object {
        $indexCA1 = 20 * $currencyCA1 + $_
        $tableCA1 = $roomCA1.Search([uint32](101942 + $indexCA1))
        $wireCA1 = $rules.GetMethod('TrialTableFrame',$all).Invoke($null,@($tableCA1.PSObject.BaseObject))
        [BitConverter]::ToUInt16($wireCA1,16) -ne (62 + 17 * ($_ % 5)) -or
        [BitConverter]::ToUInt16($wireCA1,18) -ne (68 + 16 * [Math]::Floor($_ / 5)) -or
        [BitConverter]::ToUInt32($wireCA1,26) -ne $indexCA1 -or [BitConverter]::ToUInt32($wireCA1,34) -ne $currencyCA1 -or
        [BitConverter]::ToUInt32($wireCA1,38) -ne 10000 -or $wireCA1[51] -ne 0
    })
    $floorCountCA3 = if ($hallCA1 -eq 1858) { 1 } else { 3 }
    Check "CA1 hall $hallCA1 has 20 empty tables in its currency" ($roomCA1.Objects.Count -eq (20 + $floorCountCA3) -and !$badCA1.Count)
}
$holdCA2 = $game.GetType('Albetros.Game.Holdem',$true)
function RankCA2([string]$cards) {
    $holdCA2.GetMethod('Best',$all).Invoke($null,(,[string[]]($cards -split ' ')))
}
$scoresCA2 = @('Ac Kd 9h 7s 5d 3c 2h','Ac Ad 9h 7s 5d 3c 2h','Ac Ad 9h 9s 5d 3c 2h',
    'Ac Ad Ah 7s 5d 3c 2h','Ac 4d 9h 7s 5d 3c 2h','Ac Kc 9c 7c 5c 3d 2h','Ac Ad Ah 7s 7d 7c 2h',
    'Ac Ad Ah As 5d 3c 2h','Ac 4c 9h 7s 5c 3c 2c','Ac Kc Qc Jc Tc 3d 2h') | ForEach-Object { RankCA2 $_ }
Check 'CA2 best five of seven, wheel below six, suits equal' (
    (($scoresCA2 | ForEach-Object { $_ -shr 20 }) -join '') -eq '0123456789' -and
    $scoresCA2[4] -lt (RankCA2 '6c 4d 9h Ks 5d 3c 2h') -and $scoresCA2[9] -eq (RankCA2 '2c 3c As Ks Qs Js Ts'))
$potsCA2 = $holdCA2.GetMethod('Showdown',$all).Invoke($null,[object[]]@([int[]](8,5,5,9),[uint32[]](10,20,20,20),[bool[]](0,0,0,1)))
Check 'CA2 all-in wins main, tied side split excludes fold, hostess deals practice only' (
    $potsCA2.Count -eq 2 -and $potsCA2[0].Amount -eq 40 -and ($potsCA2[0].Winners -join ',') -eq '0' -and
    $potsCA2[1].Amount -eq 30 -and ($potsCA2[1].Winners -join ',') -eq '1,2' -and
    (ReadPokerGuideCA1 6298 5).Options.Option -contains 6 -and
    ((ReadPokerGuideCA1 6299 6).MsgLines -join '') -match 'Practice only.*Main pot 30000.*Side pot 20000')
# Replay the last AS3 move at the deadline without starting a bot.
$talkSave = $program1.GetNestedType('BotTalk',$all)
$peerSave = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($talkSave)
$queueSave = New-Object 'System.Collections.Concurrent.BlockingCollection[string]'
$queueSave.Add('state TestBot1 map=1002 x=310 y=413 class=45 money=4000 cp=0 bag=2')
$queueSave.Add('.')
$talkSave.GetField('lines',$all).SetValue($peerSave,$queueSave)
$talkSave.GetField('limit',$all).SetValue($peerSave,120000)
$script:seenSave = '1002 302 404 4000 0'
$talkSave.GetField('ObserveSave',$all).SetValue($peerSave,[Action[string]]{param($reply)
    $script:seenSave = $program1.GetMethod('BotPossessions',$all).Invoke($null,[object[]]@($reply))
})
$clockSave = New-Object Diagnostics.Stopwatch
[Diagnostics.Stopwatch].GetField('elapsed',$all).SetValue($clockSave,[long](1500 * [Diagnostics.Stopwatch]::Frequency))
$expiredSave = $false
try { $null = $talkSave.GetMethod('Answer',$all).Invoke($peerSave,[object[]]@($clockSave.PSObject.BaseObject,[Threading.CancellationToken]::None)) }
catch { $expiredSave = $_.Exception.GetBaseException() -is [TimeoutException] }
Check 'BOT saved compares the completed move and still fails the expired step' ($expiredSave -and $script:seenSave -eq '1002 310 413 4000 0')
$typeCA3 = $game.GetType('Albetros.Game.SpinMachine',$true)
$machinesCA3 = $typeCA3.GetField('Machines',$all).GetValue($null)
$pricesCA3 = foreach ($mCA3 in $machinesCA3) { $typeCA3.GetProperty('Price',$all).GetValue($mCA3,$null) }
Check 'CA3 SlotNpc base stakes' (($pricesCA3 -join ',') -eq '10000 silver,3 CPs,10 CPs,100 CPs')
$returnsCA3 = foreach ($mCA3 in $machinesCA3) {
    $payCA3 = [Delegate]::CreateDelegate([Func[int,uint32]],$mCA3,$typeCA3.GetMethod('Prize',$all))
    [long]$totalCA3 = 0
    for ($iCA3 = 0; $iCA3 -lt 100000; $iCA3++) { $totalCA3 += $payCA3.Invoke($iCA3) }
    "$($payCA3.Invoke(0))/$totalCA3"
}
Check 'CA3 jackpot and 97% gross return over every ticket' (($returnsCA3 -join ',') -eq '10000000/970000000,9000/291000,30000/970000,300000/9700000')
$floorCA3 = foreach ($hallCA3 in [uint32[]]@(1858,1860)) {
    $roomCA3 = [Activator]::CreateInstance($floorMap,[object[]]@($hallCA3,$hallCA3))
    foreach ($idCA3 in [uint32[]]@(9817,9826,9827,9828)) {
        $npcCA3 = $roomCA3.Search($idCA3)
        if ($npcCA3) { "$hallCA3/$idCA3/$($npcCA3.Mesh)/$($npcCA3.Flag)/$($npcCA3.X)/$($npcCA3.Y)" }
    }
}
Check 'CA3 dialog machines by hall, model and aisle' (($floorCA3 -join ',') -eq '1858/9817/19770/2/64/61,1860/9826/19780/2/64/61,1860/9827/19790/2/69/61,1860/9828/19800/2/74/61')
$returnCA4 = $game.GetType('Albetros.Game.Handler',$true).GetMethod('RouletteReturn',$all)
$areasCA4 = @(0..37) + @(111,112,121,122,123,131,132,133,141,142,151,152)
$badCA4 = foreach ($areaCA4 in $areasCA4) {
    $sumCA4 = 0
    foreach ($ballCA4 in 0..37) {
        $winCA4 = $returnCA4.Invoke($null,[object[]]@($areaCA4,$ballCA4))
        $sumCA4 += $winCA4
        if ($winCA4 -and ($ballCA4 -in 0,37) -and $areaCA4 -ne $ballCA4) { $areaCA4 }
    }
    if ($sumCA4 -ne 36) { $areaCA4 }
}
Check 'CA4 every area returns 36 over 38 pockets and both zeros are exact only' ($null -eq $badCA4 -and
    $returnCA4.Invoke($null,@(151,12)) -eq 2 -and $returnCA4.Invoke($null,@(132,35)) -eq 3)
$betsCA4 = foreach ($menuCA4 in 22..35) {
    foreach ($linkCA4 in (ReadPokerGuideCA1 6298 $menuCA4).Options) {
        if ($linkCA4.Option -ge 60 -and $linkCA4.Option -lt 255) { $linkCA4.Option - 60 }
    }
}
Check 'CA4 both hostess practice menus and double zero spin' (
    (ReadPokerGuideCA1 6298 21).MsgLines[0] -match 'silver' -and (ReadPokerGuideCA1 6299 21).MsgLines[0] -match 'CPs' -and
    $betsCA4.Count -eq 50 -and !(Compare-Object $areasCA4 $betsCA4) -and (ReadPokerGuideCA1 6299 97).MsgLines[0] -match '00\. Ball')
$wheelTypeCA4 = $game.GetType('Albetros.Game.Handler+PracticeWheel',$true)
$wheelCA4 = [Activator]::CreateInstance($wheelTypeCA4,$true)
$readCA4 = $wheelTypeCA4.GetMethod('ReadTable',$all)
function ReadWheelCA4([uint32]$whoCA4,[int]$choiceCA4,[long]$timeCA4) {
    $readCA4.Invoke($wheelCA4,[object[]]@($null,$whoCA4,$choiceCA4,$timeCA4))
}
foreach ($idCA4 in 1..4) { $null = ReadWheelCA4 $idCA4 51 0 }
$linksCA4 = foreach ($menuCA4 in 36..49) {
    foreach ($linkCA4 in (ReadWheelCA4 1 $menuCA4 1).Options) {
        if ($linkCA4.Option -ge 98) { $linkCA4.Option - 98 }
    }
}
$null = ReadWheelCA4 1 249 2
$null = ReadWheelCA4 2 250 3
$null = ReadWheelCA4 3 135 4
Check 'CA4 shared menu covers all areas and locks the first bet' (
    $linksCA4.Count -eq 50 -and !(Compare-Object $areasCA4 $linksCA4) -and
    (ReadWheelCA4 1 250 29999).MsgLines[0] -match '3 bets, 1s left.*Your bet: Red')
$lateCA4 = ReadWheelCA4 4 98 30000
$watchCA4 = ReadWheelCA4 5 50 30001
$backCA4 = ReadWheelCA4 3 50 31000
Check 'CA4 late bet refused and spectator sees same ball as returning player' (
    $lateCA4.MsgLines[0] -match 'not placed' -and $watchCA4.MsgLines[1] -match 'Last ball: .*Winners: [01]/3\.' -and
    $backCA4.MsgLines[1].StartsWith($watchCA4.MsgLines[1]) -and $backCA4.MsgLines[1] -match 'Your 00 returned (0|36) practice chips')
$roomCA5 = ReadPokerGuideCA1 6298 52
$vipCA5 = ReadPokerGuideCA1 6299 52
Check 'CA5 both hostesses route to lessons and quote their own floor stakes' (
    ($roomCA5.Options.Option -join ',') -eq '3,7,12,53,255' -and
    ($roomCA5.MsgLines -join '') -match '40000.*10000 silver' -and ($vipCA5.MsgLines -join '') -match '3, 10 and 100 CPs')
$gamesCA5 = ReadPokerGuideCA1 6299 53
Check 'CA5 free roulette and Market dice have distinct limits and a way back' (
    ($gamesCA5.Options.Option -join ',') -eq '21,50,52,255' -and
    ($gamesCA5.MsgLines -join '') -match 'one chip.*36 chips.*Market.*4-10.*11-17.*Triples')
$hallCA5 = [Activator]::CreateInstance($floorMap,[object[]]@([uint32]1858,[uint32]1858))
$marketCA5 = [Activator]::CreateInstance($game.GetType('Albetros.Game.Npc',$true))
$marketCA5.UID = 9999; $marketCA5.ID = 123; $marketCA5.Mesh = 456; $marketCA5.Flag = 7
$copyCA5 = $diceNP2.GetMethod('HallDiceKing',$all)
$dealerCA5 = $copyCA5.Invoke($null,@($hallCA5,$marketCA5))
Check 'CA5 Poker Room keeps Market dice identity and appearance once beside slots' (
    $dealerCA5.UID -eq 9999 -and $dealerCA5.ID -eq 123 -and $dealerCA5.Mesh -eq 456 -and $dealerCA5.Flag -eq 7 -and
    $dealerCA5.X -eq 69 -and $dealerCA5.Y -eq 61 -and $hallCA5.Insert($dealerCA5) -and
    $null -eq $copyCA5.Invoke($null,@($hallCA5,$marketCA5)))
$seatCA5 = New-Raw $diceNP2
$betsCA5 = $diceNP2.GetField('diceBets',$all).GetValue($null)
$stakeCA5 = New-Raw ($game.GetType('Albetros.Game.PacketHandler+DiceStake',$true))
$stakeCA5.GetType().GetField('Chips',$all).SetValue($stakeCA5,[uint32[]]@(1000,0))
$spinCA5 = $diceNP2.GetMethod('AllowsSilverSpin',$all)
try {
    $betsCA5.Add($seatCA5,$stakeCA5)
    Check 'CA5 a spin must leave enough for pending dice chips even after a loss' (
        !$spinCA5.Invoke($seatCA5,@([uint32]999,[uint32]10000999)) -and
        $spinCA5.Invoke($seatCA5,@([uint32]1000,[uint32]10001000)))
} finally { [void]$betsCA5.Remove($seatCA5) }
Check 'NG1 NPC tour uses the GM gate' ((Ask-Gm '/npc next' PM) -eq 'Denied' -and (Ask-Gm '/npc GM NPC') -eq 'Allowed')
$figuresNG1 = [Array]::CreateInstance($npc11,6)
$iNG1 = 0
foreach ($idNG1 in 1,2000,2,5336,8314,174) {
    $nNG1 = New-Npc11 (100 + $iNG1) $idNG1
    $nNG1.Mesh = if ($idNG1 -eq 2000) { 1640 } else { 10 }
    $figuresNG1.SetValue($nNG1.PSObject.BaseObject,$iNG1++)
}
$figuresNG1[5].Flag = 16
$routeNG1 = $rules.GetMethod('TourOrder',$all).Invoke($null,(,$figuresNG1))
function Find-StopNG1([uint32]$uid,[string]$query) {
    $rules.GetMethod('TourIndex',$all).Invoke($null,[object[]]@($routeNG1.PSObject.BaseObject,$uid,$query))
}
Check 'NG1 skips flags, statues and hidden teachers and resumes by UID' ($routeNG1.Count -eq 3 -and
    (Find-StopNG1 1 next) -eq 1 -and (Find-StopNG1 1 back) -eq 2 -and (Find-StopNG1 2000 '') -eq 1 -and
    (Find-StopNG1 0 '2000') -eq 1 -and (Find-StopNG1 0 cloudsaint) -eq 1)
$exitP3 = [object[]]@([uint32]1010,[uint32]1015,[uint16]714,[uint16]578)
[void]$playerType.GetMethod('StarterExit',$all).Invoke($null,$exitP3)
$packP3 = $game.GetType('Albetros.Game.Database+PaidNpcService').GetMethod('NovicePackFor',$all).Invoke($null,[object[]]@([uint32]10010,[uint32]1))
Check 'P3 level one with a normal coat on a walkable starter tile' ($newMaps[1010].Check(61,109) -and
    $playerP2 -match 'Profession = \(byte\)packet.Job;\s+Level = 1;' -and $loadW9.Contains('coat.StaticID!=132005') -and $loadW9.Contains('@p15,1010,61,109'))
Check 'P3 scroll and novice pack land on the same open Twin City tile' (($exitP3[1..3] -join ' ') -eq '1002 300 278' -and
    (('Map','X','Y' | ForEach-Object { $packP3.GetType().GetField($_,$all).GetValue($packP3) }) -join ' ') -eq '1002 300 278' -and $newMaps[1002].Check(300,278))
$routeCL4 = $clansType.GetMethod('RequestAction',$all)
$transferCL4 = $clanWire.GetMethod('Strings',$all).Invoke($null,[object[]]@(21,[uint32]0,[string[]]@('7777')))
Check 'CL4 leader recruits, outsider applies and transfer uses text with zero ID' (
    $routeCL4.Invoke($null,@(11,$true)) -eq 9 -and $routeCL4.Invoke($null,@(11,$false)) -eq 11 -and
    $routeCL4.Invoke($null,@(12,$true)) -eq 12 -and (Read-Clan $transferCL4) -like '21/0/*/7777')
$rowsCL4 = (Find-Field $clanType 'Members').GetValue($house)
$nextCL4 = [Activator]::CreateInstance($clanMember,$true)
foreach ($v in @('Uid',[uint32]78), @('Name','7777'), @('Rank',[uint16]100)) { (Find-Field $clanMember $v[0]).SetValue($nextCL4,$v[1]) }
(Find-Field $clanMember 'Rank').SetValue($person,[uint16]10)
[void]$rowsCL4.TryAdd([uint32]77,$person)
[void]$rowsCL4.TryAdd([uint32]78,$nextCL4)
[byte[]]$listCL4 = $clansType.GetMethod('Roster',$all).Invoke($null,[object[]]@($house.PSObject.BaseObject))
Check 'CL2 both offline members remain listed with new leader first and former leader donation intact' (
    $listCL4[16] -eq 2 -and [Text.Encoding]::ASCII.GetString($listCL4,20,4) -eq '7777' -and
    $listCL4[40] -eq 100 -and $listCL4[76] -eq 10 -and $listCL4[78] -eq 0 -and [BitConverter]::ToUInt32($listCL4,88) -eq 250000)
function Test-ClanProtectionCL2([uint32]$flags, $targetClan) {
    $zoneCL2 = [Activator]::CreateInstance($rowFX12)
    (Find-Field $rowFX12 'Type').SetValue($zoneCL2,$flags)
    $attackV1.GetMethod('ProtectedClanTarget',$all).Invoke($null,[object[]]@($zoneCL2.PSObject.BaseObject,$house.PSObject.BaseObject,$targetClan.PSObject.BaseObject))
}
$otherCL2 = [Activator]::CreateInstance($clanType,$true)
(Find-Field $clanType 'Id').SetValue($otherCL2,[uint32]6)
[void](Find-Field $clanType 'Enemies').GetValue($house).TryAdd([uint32]6,$true)
Check 'CL2 family map protects own members but not declared enemies' (
    (Test-ClanProtectionCL2 1024 $house) -and -not (Test-ClanProtectionCL2 1024 $otherCL2))
(Find-Field $clanType 'Enemies').GetValue($house).Clear()
[void](Find-Field $clanType 'Allies').GetValue($house).TryAdd([uint32]6,$true)
Check 'CL2 Team mode protects allied clans only on family maps' (
    (Test-ClanProtectionCL2 1024 $otherCL2) -and -not (Test-ClanProtectionCL2 0 $otherCL2))
$nameFX5 = $game.GetType('Albetros.Game.Handler').GetMethod('NativeTitleName',[Reflection.BindingFlags]'Static,NonPublic')
$titleFX5 = $nameFX5.GetParameters()[0].ParameterType
Check 'FX5 NewGeneration title list covers 11-19 and identifies unlisted GM title' (
    $nameFX5.Invoke($null,@([Enum]::Parse($titleFX5,'11'))) -eq 'Golden Racer' -and
    $nameFX5.Invoke($null,@([Enum]::Parse($titleFX5,'19'))) -eq 'Elite PK Top 8(High)' -and
    $nameFX5.Invoke($null,@([Enum]::Parse($titleFX5,'21'))) -like 'GameMaster*not listed*')
Check 'FX3 visit closes trade before moving into the target instance and FX4 refresh follows login' (
    $playerP2 -match '(?s)bool TryNativeVisit.*?NativeTradeWindow\(0, \(int\)TradeType.Close\).*?ChangeMapCore\(x, y, map, false, true, false, instance, true\)' -and
    $completionGW3 -match '(?s)action == 132.*?RefreshGuildDisplay\(\).*?Clans.Publish\(user\).*?ReplayTitle\(\)')
$eventsFX3 = foreach ($modeFX3 in 'Capture The Flag','Freeze War','Infection','TDM') {
    Get-Content -LiteralPath (Join-Path $PSScriptRoot "../src/ClassicEvolution.NativeBaseline/Game/Handlers/Events/$modeFX3/Handler.cs") | Select-String 'I.MapID == 1616'
}
Check 'FX3 visitors stay out of all team draws and Monthly PK and have a Twin City exit' (
    $eventsFX3.Count -eq 5 -and !($eventsFX3 -notmatch '!I.NativeVisitor') -and
    $npcFX12.Contains('p.Map == room && !p.NativeVisitor') -and
    $playerP2 -match '(?s)NativeVisitor = true;.*?monthlyX = EliteReturnX = 300;\s+monthlyY = EliteReturnY = 278;.*?MapID = map;.*?NativeVisitor = false;')
$selectFX5 = $game.GetType('Albetros.Game.Packet.TitlePacket').GetMethod('Selection',[Reflection.BindingFlags]'Static,NonPublic')
$wireFX5 = $selectFX5.Invoke($null,[object[]]@([uint32]1234567,[Enum]::Parse($titleFX5,'19')))
Check 'FX5 5987 title selection identifies the visible actor and follows spawn' (
    $wireFX5.Length -eq 20 -and [BitConverter]::ToUInt16($wireFX5,0) -eq 12 -and
    [BitConverter]::ToUInt16($wireFX5,2) -eq 1130 -and [BitConverter]::ToUInt32($wireFX5,4) -eq 1234567 -and
    ($wireFX5[8..11] -join ',') -eq '19,3,0,0' -and
    $playerP2 -match '(?s)if \(SendWire\(packet\)\).*?Send\(TitlePacket.Selection\(seen, worn\)\)')
$teamSK7 = [Activator]::CreateInstance($teamClass)
$teamSK7.Leader = New-ManV1 2700
$casterSK7 = New-ManV1 1000
$deadSK7 = New-ManV1 0
$farSK7 = New-ManV1 100
Set-Field $farSK7 '_location' ([Activator]::CreateInstance((Find-Field $playerType '_location').FieldType,[object[]]@(19,0)))
$teamSK7.Members.Add($farSK7)
$teamSK7.Members.Add($casterSK7)
$teamSK7.Members.Add($deadSK7)
foreach ($pSK7 in @($teamSK7.Leader,$casterSK7,$deadSK7,$farSK7)) { $pSK7.Team = $teamSK7 }
[object[]]$castSK7 = $casterSK7,[uint16]1000,([Activator]::CreateInstance($game.GetType('Albetros.Game.Packet.UseSpell',$true)))
$healSK7 = $game.GetType('Albetros.Game.AttackProcessor',$true).GetMethod('HealTeam',$all)
Check 'SK7 Nectar includes leader and caster once and skips the dead' ($healSK7.Invoke($null,$castSK7) -and
    $castSK7[2].TargetCount -eq 2 -and $teamSK7.Leader.Health -eq 3000 -and $casterSK7.Health -eq 2000 -and
    $deadSK7.Health -eq 0 -and $farSK7.Health -eq 100)
$stowSK5 = $equipType.GetMethod('StowQuiver',$all)
Check 'SK5 replacing a bow stows even a compatible quiver and knives cannot keep it' (
    $stowSK5.Invoke($null,[object[]]@([uint32]500003,[uint32]1050002)) -and
    -not (Hands-HW1 613019 1050002) -and (Hands-HW1 500003 1050002))
$roarSK2 = $attackV1.GetMethod('RoarGain',$all)
$chanceSK6 = $attackV1.GetMethod('PoisonStarChance',$all)
$drugSK6 = $game.GetType('Albetros.Game.Handler').GetMethod('PoisonStarDrug',$all)
$castSK6 = [regex]::Match($hitBN1,'(?s)case 6002:\s*\{(.*?)case 6004:').Groups[1].Value
Check 'SK6 Poison Star delays misses and flags only landed hits on innocent players' (
    $castSK6 -match 'NextAttack = DateTime.Now.AddMilliseconds\(nextSpellDelay\);\s*caller5987.SendSystemMsg\("Poison Star missed\."\);\s*return;' -and
    $castSK6 -match 'if \(landed\)\s*\{\s*if \(!victim.ContainsFlag1\(Effect1.BlueName\) && !victim.ContainsFlag1\(Effect1.BlackName\)\)\s*GiveBlueName\(caller5987, 10000\);')
Check 'SK2/6 Roar caps XP within two screens and Poison Star checks battle power and medicines' (
    $roarSK2.Invoke($null,@(40,36)) -eq 20 -and $roarSK2.Invoke($null,@(97,1)) -eq 3 -and $roarSK2.Invoke($null,@(40,37)) -eq 0 -and
    $chanceSK6.Invoke($null,@(100,105)) -eq 75 -and $chanceSK6.Invoke($null,@(100,121)) -eq 0 -and
    $drugSK6.Invoke($null,@([uint32]725066)) -and $drugSK6.Invoke($null,@([uint32]1000000)) -and !$drugSK6.Invoke($null,@([uint32]1060020)))
$archerAS2.Equipment.WeaponR = Item 7002 500229 0 $false $false $false
$playerType.GetMethod('BeginIntensify',$all).Invoke($archerAS2,@(5000))
$playerType.GetMethod('StartIntensify',$all).Invoke($archerAS2,@(250,80))
$claimSK4 = $playerType.GetMethod('ClaimFocus',$all).Invoke($archerAS2,$null)
try {
    $powerSK4 = $playerType.GetProperty('FocusPower',$all)
    $beforeSK4 = $powerSK4.GetValue($archerAS2,$null)
    $playerType.GetMethod('MarkBowHit',$all).Invoke($archerAS2,$null)
    Check 'SK4 Intensify affects only the first bow hit' ($beforeSK4 -eq 0 -and $powerSK4.GetValue($archerAS2,$null) -eq 250 -and $powerSK4.GetValue($archerAS2,$null) -eq 0)
} finally { $claimSK4.Dispose(); $playerType.GetMethod('EndFocus',$all).Invoke($archerAS2,$null) }
function Invite-P4([uint32]$captain, $team) {
    [bool]$teamAsk.Invoke($null,[object[]]@($inviteWish,$captain,[uint32]78,$team))
}
Check 'P4 a retry and a second captain cannot replace a pending team question' (
    (Invite-P4 77 $teamOne) -and -not (Invite-P4 77 $teamOne) -and -not (Invite-P4 79 $teamTwo) -and
    -not (Team-Took $inviteWish 79 78 $teamTwo) -and (Team-Took $inviteWish 77 78 $teamOne))
Team-Asks $inviteWish
$teamClass.GetMethod('Decline',$all).Invoke($null,[object[]]@([uint32]77,[uint32]78,$teamOne))
Check 'P4 No cancels acceptance and delays only the declined captain' (
    -not (Team-Took $inviteWish 77 78 $teamOne) -and -not (Invite-P4 77 $teamOne) -and
    (Invite-P4 79 $teamTwo) -and (Team-Took $inviteWish 79 78 $teamTwo))
[void]$teamClass.GetMethod('Forget',$all).Invoke($null,[object[]]@([uint32]78))
# IT1/IT2. Reuse the two temporary rows without a permanent layer.
$bladeIT = New-Raw $gear61.GetType()
$bladeIT.StaticID = 410339
$art61.Type = 800014
$art61.Time = $temp61.Time = [uint32]([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() + 604800)
$bladeIT.ArtifactData = $effect61
$bladeIT.RefineryData = $gear61.RefineryData
Set-Field $bladeIT.ArtifactData 'Under' $null
Set-Field $bladeIT.RefineryData 'Under' $null
$dropIT = New-Raw $trapAS3.GetType()
Set-Field $dropIT '_uid' ([uint32]900001)
Set-Field $dropIT '_location' ((Find-Field $trapAS3.GetType() '_location').GetValue($trapAS3))
$dropIT.Information = $bladeIT
$showIT = $groundAS3.GetMethod('Create',$all).Invoke($null,[object[]]@($dropIT.PSObject.BaseObject,[uint16]1))
$rawIT = ($groundAS3.GetMethods($all) | Where-Object { $_.Name -eq 'op_Implicit' -and $_.ReturnType -eq [byte[]] }).Invoke($null,[object[]]@($showIT))
$floorIT = $groundAS3.GetMethod('EncodeNative',$all).Invoke($null,[object[]]@($rawIT,[uint32]55))
$namesIT = [IO.File]::ReadAllLines((Join-Path (Split-Path $game.Location) 'Misc\Client5987Names.txt'))
Check 'IT1 floor preserves UID and blade with separate soul name' ([BitConverter]::ToUInt32($floorIT,8) -eq 900001 -and [BitConverter]::ToUInt32($floorIT,12) -eq 410339 -and [BitConverter]::ToUInt32($floorIT,23) -eq 800014 -and
    ($namesIT -match '^410339@@.+') -and ($namesIT -match '^800014@@.+'))
$pairIT = $create61.Invoke($null,[object[]]@($bladeIT.PSObject.BaseObject))
$wireIT = $info61.GetMethod('op_Implicit',$all).Invoke($null,[object[]]@($pairIT))
Check 'IT2 two seven-day bonuses at +24, second percentage empty' ($wireIT.Length -eq 80 -and [BitConverter]::ToUInt32($wireIT,48) -eq 800014 -and
    (@(8,40 | Where-Object { [BitConverter]::ToUInt32($wireIT,$_+20) -eq 0 -and [BitConverter]::ToUInt32($wireIT,$_+24) -in (604795..604800) }).Count -eq 2))
$casterSK1 = New-Raw $playerType
Set-Field $casterSK1 'effectGate' (New-Object object)
Set-Field $casterSK1 'ActiveStat1' ([Activator]::CreateInstance($oneBN1.ActiveStat1.GetType()))
$casterSK1.Map = [Activator]::CreateInstance($floorMap, [object[]]@([uint32]1039, [uint32]1039))
$casterSK1.AddEffect1('Shield',30000,$true)
$paySK1 = $playerType.BaseType.GetMethod('TryPayCast',$all)
$spellSK1 = New-Raw ($playerType.Assembly.GetType('Albetros.Game.SpellInformation'))
$spellSK1.NeedXP = 1
$castsSK1 = foreach ($idSK1 in 1010,1125,8030,1040) {
    $spellSK1.ID = $idSK1
    Set-Field $casterSK1 '_xp' ([byte]100)
    $casterSK1.AddEffect1('StartXp',20000,$true)
    $paySK1.Invoke($casterSK1.PSObject.BaseObject,[object[]]@($spellSK1.PSObject.BaseObject))
    $paySK1.Invoke($casterSK1.PSObject.BaseObject,[object[]]@($spellSK1.PSObject.BaseObject))
}
Check 'SK1 Lightning Volcano Arrow Rain Roar each need a fresh circle and Shield survives' (
    ($castsSK1 -join ',') -eq 'True,False,True,False,True,False,True,False' -and $casterSK1.XP -eq 0 -and
    !$casterSK1.ContainsFlag1('StartXp') -and $casterSK1.ContainsFlag1('Shield') -and !$casterSK1.ActiveStat1.ContainsKey('StartXp'))
Check 'SK1 area attacks and Roar refuse repeats before effects' (
    $codeV1 -match '(?s)case 1010:.*?case 1125:.*?case 8030:[^}]+if \(!user.TryPayCast\(spell\)\) return;\s+IEnumerable<ILocatableObject> posTargets' -and
    $codeV1 -match 'case 1040:[^}]+!caller.TrySpendXp\(\)\) return;[^}]+var callersTeam')
Check 'DB1 owner startup only and full case-insensitive username key' (
    $lifeSV1.Contains('if(!bots && owner!=null) CheckAccountNames(password,owner)') -and
    $lifeSV1.Contains("RIGHT(COLLATION_NAME,3)='_ci'") -and $lifeSV1.Contains('ADD UNIQUE KEY ce_username (username), AUTO_INCREMENT="+next'))
Check 'DB1 locked backup before selection, character first then oldest UID, atomic swap' (
    $lifeSV1 -match '(?s)LOCK TABLES accounts WRITE, characters READ.*?INSERT INTO "\+snapshot\+" SELECT \* FROM accounts.*?COALESCE\(MIN\(characters.UID\),MIN\("\+snapshot\+".UID\)\).*?COUNT\(DISTINCT username\).*?RENAME TABLE accounts TO .*?original_accounts, .*? TO .*?\.accounts')
$loginLG2 = [Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $game.Location) 'Albetros.Login.exe'))
$typeLG2 = $loginLG2.GetType('Albetros.Login.LoginServer+ChangeAttempts',$true)
$triesLG2 = [Activator]::CreateInstance($typeLG2,$true)
$nowLG2 = [DateTime]::UtcNow
$failedLG2 = 1..5 | ForEach-Object { $typeLG2.GetMethod('Failed',$all).Invoke($triesLG2,@($nowLG2)) }
$lockedLG2 = $typeLG2.GetMethod('Locked',$all)
Check 'LG2 fifth failure locks for five minutes' (($failedLG2 -join ',') -eq 'False,False,False,False,True' -and
    $lockedLG2.Invoke($triesLG2,@($nowLG2.AddSeconds(299))) -and !$lockedLG2.Invoke($triesLG2,@($nowLG2.AddMinutes(5))))
$uidLG2 = [uint32]::MaxValue
$signalLG2 = $playerType::AccountSignal($uidLG2)
$secondLG2 = $playerType::AccountSignal($uidLG2)
try {
    $playerType::RevokeAccount($uidLG2)
    Check 'LG2 revocation reaches both account handles' ($signalLG2.WaitOne(0) -and $secondLG2.WaitOne(0))
} finally { $signalLG2.Dispose(); $secondLG2.Dispose() }
$shiftNB1 = $manager63.GetMethod('Displaced',$all)
$titleNB1 = $manager63.GetMethod('TitleFor',$all)
Check 'NB1 a later donor passes the old tie but only joins the new tie' ($shiftNB1.Invoke($null,@(3000000L,3000000L,6000000L,[uint32]1,[uint32]2)) -and !$shiftNB1.Invoke($null,@(6000000L,3000000L,6000000L,[uint32]1,[uint32]2)))
function Get-PlacesNB2([long[]]$totals) {
    $ahead = $manager63.GetMethod('Ahead',$all)
    for ($i = $totals.Length - 1; $i -ge 0; $i--) {
        $position = 0
        for ($j = 0; $j -lt $totals.Length; $j++) {
            if ($ahead.Invoke($null,@($totals[$j],[uint32]($j+1),$totals[$i],[uint32]($i+1)))) { $position++ }
        }
        [pscustomobject]@{ Id=$i+1; Place=$position+1; Total=$totals[$i]; Title=[int]$titleNB1.Invoke($null,@($totals[$i],$position)) }
    }
}
$rowsNB2 = Get-PlacesNB2 (1000000000,30000000,30000000,5000000,5000000,5000000,4000000,4000000,3000001,3000000,3000000,3000000,3000000,3000000,3000000,3000000) | Sort-Object Place
$sizeNB2 = $manager63.GetMethod('PageSize',$all)
$idsNB2 = foreach ($pageNB2 in 0,1) { $rowsNB2 | Select-Object -Skip ($pageNB2*10) -First ($sizeNB2.Invoke($null,@(16,$pageNB2))) -ExpandProperty Id }
Check 'NB2 screenshot has sixteen distinct places over two pages and one King, two Knights and thirteen Commoners' (($idsNB2 -join ',') -eq (1..16 -join ',') -and
    ($rowsNB2.Place -join ',') -eq (1..16 -join ',') -and ($rowsNB2.Title -join ',') -eq ((@(12,1,1) + @(0)*13) -join ','))
$tiesNB2 = Get-PlacesNB2 (@(600000000)*51) | Sort-Object Place
$joinNB2 = Get-PlacesNB2 (30000000,30000000,6000000,6000000) | Sort-Object Place
$passNB2 = Get-PlacesNB2 (30000000,30000000,6000000,6000001) | Sort-Object Place
Check 'NB2 tied cutoffs, six pages, earlier row wins ties until passed by one silver' (($tiesNB2.Id -join ',') -eq (1..51 -join ',') -and
    ($tiesNB2.Title[2,3,14,15,49,50] -join ',') -eq '12,9,9,7,7,5' -and $manager63.GetMethod('GetPageMax',$all).Invoke($null,@(51)) -eq 6 -and
    $sizeNB2.Invoke($null,@(51,5)) -eq 1 -and $joinNB2[2].Id -eq 3 -and $joinNB2[2].Title -eq 0 -and $joinNB2[3].Title -eq 0 -and
    $passNB2[2].Id -eq 4 -and $passNB2[2].Title -eq 0 -and $passNB2[3].Title -eq 0 -and
    !$shiftNB1.Invoke($null,@(3000000L,3000000L,6000000L,[uint32]2,[uint32]1)) -and $shiftNB1.Invoke($null,@(6000000L,3000000L,6000000L,[uint32]2,[uint32]1)) -and
    $shiftNB1.Invoke($null,@(6000000L,3000000L,6000001L,[uint32]1,[uint32]2)))
Check 'NB1 zero-based places demote King to Prince and Duke to Earl with current BP' ((2,3,14,15,49,50 | ForEach-Object { [int]$titleNB1.Invoke($null,@(600000000L,[int]$_)) }) -join ',' -eq '12,9,9,7,7,5')
if ($failed) { "NATIVE_ITEMS=$($count - $failed)/$count"; exit 1 }
$ranksNB1 = foreach ($rankNB1 in 12,9,7,5,0) {
    Put Nobility $rankNB1
    [byte[]]$legacyNB1 = $spawnType.GetMethod('op_Implicit',$all).Invoke($null,@($box))
    [byte[]]$frameNB1 = $spawnType.GetMethod('EncodeNativePlayer',$all).Invoke($null,(, $legacyNB1))
    [BitConverter]::ToUInt32($frameNB1,141)
}
Check 'NB1 spawn and inspection keep King, Prince, Duke and demotions' (($ranksNB1 -join ',') -eq '12,9,7,5,0')
Check 'NB1 5987 reads rank into the figure setter' ([BitConverter]::ToString($imageAS,(0x7C5C9D - 0x400C00),14) -eq 'FF-B2-8D-00-00-00-8B-01-FF-90-2C-01-00-00')
$pageBC = $game.GetType('Albetros.Game.Threads.Broadcast').GetMethod('Page',$all)
$queueBC = [Activator]::CreateInstance($pageBC.GetParameters()[0].ParameterType)
foreach ($ownerBC in 9,7,7,7,7,7,7) {
    $entryBC = New-Raw $game.GetType('Albetros.Game.Threads.Broadcast+Entry')
    $entryBC.GetType().GetField('Owner',$all).SetValue($entryBC,[uint32]$ownerBC)
    $entryBC.GetType().GetField('Name',$all).SetValue($entryBC,'Nick')
    $entryBC.GetType().GetField('Text',$all).SetValue($entryBC,'Hi')
    $queueBC.Add($entryBC)
}
$rowsBC = @($pageBC.Invoke($null,@($queueBC,[uint32]7,[uint32]0)))
Check 'BC1 own rows retain global position across 2051 chunks' ($rowsBC.Count -eq 2 -and [BitConverter]::ToUInt16($rowsBC[0],2) -eq 2051 -and [BitConverter]::ToUInt32($rowsBC[0],16) -eq 1 -and $rowsBC[1][8] -eq 5 -and $rowsBC[1][10] -eq 1 -and $rowsBC[1][16] -eq 6 -and $rowsBC[1][24] -eq 78 -and $rowsBC[1][44] -eq 72)
Check 'BC2 Service chat reaches the decoder' ((Heard 2014) -eq '2014/revive')
$shelbyNE10 = $game.GetType('Albetros.Game.Database+ClassNpcChange',$true)
$meteorNE10 = $shelbyNE10.GetMethod('ForMeteor',$all)
$exactNE10 = $meteorNE10.Invoke($null,@([byte]10,[byte]70,[uint32]5000))
Check 'NE10 Shelby accepts exactly 5000 VP and rejects 4999' (
    $null -eq $meteorNE10.Invoke($null,@([byte]10,[byte]70,[uint32]4999)) -and
    $shelbyNE10.GetProperty('ShelbyBalance',$all).GetValue($exactNE10,$null) -eq 5000)
Check 'NE10 one confirmation grants a Meteor through the inventory transaction' (
    $npcFX12.Contains('Exchange(ref user.ShelbyOffer, 0)') -and $npcFX12.Contains('offered && user.TryShelbyMeteor()') -and
    $playerFX1 -match 'TryShelbyMeteor\(\)[^}]+CommitNativeInventoryWrites[\s\S]{1,500}AppendNativeNpcReward\(writes, 1088001\)')
$expNE10 = $shelbyNE10.GetMethod('ForShelbyExp',$all)
$planNE10 = $expNE10.Invoke($null,@([byte]10,[byte]129,[uint32]15000,'Test'))
Check 'NE10 Shelby EXP requires 15000 VP below level 130' (
    $null -ne $planNE10 -and $null -eq $expNE10.Invoke($null,@([byte]10,[byte]130,[uint32]15000,'Test')) -and
    $null -eq $expNE10.Invoke($null,@([byte]10,[byte]129,[uint32]14999,'Test')))
$claimNE10 = $shelbyNE10.GetProperty('Journal',$all).GetValue($planNE10,$null)
Check 'NE10 Shelby EXP confirmation has its own one-per-day claim' (
    $npcFX12.Contains('offer == 2 && user.TryShelbyExp()') -and
    $claimNE10.GetType().GetField('Limit',$all).GetValue($claimNE10) -eq 1 -and
    $claimNE10.GetType().GetField('Since',$all).GetValue($claimNE10) -eq [uint32]([DateTime]::Today.ToUniversalTime() - [datetime]'1970-01-01').TotalSeconds)
$itemFL1 = $game.GetType('Albetros.Game.Player',$true).GetMethod('IsFlowerItem',$all)
$sizesFL1 = foreach ($idFL1 in 751001,752009,753099,754999,751010,755009) {
    if ($itemFL1.Invoke($null,@([uint32]$idFL1))) { $idFL1 }
}
Check 'FL1 original flower item sizes and bounds' (($sizesFL1 -join ',') -eq '751001,752009,753099,754999')
$rainFL1 = $game.GetType('Albetros.Game.PacketHandler',$true).GetMethod('FlowerRain',$all)
$effectsFL1 = foreach ($sizeFL1 in 1,9,99,999) {
    $rawFL1 = $rainFL1.Invoke($null,@([uint32]10000044,[uint32]3,[uint32]$sizeFL1))
    if ($null -eq $rawFL1) { continue }
    $frameFL1 = Encode StringPacket EncodeNative $rawFL1 77
    if ((U16 $frameFL1 2) -eq 1015 -and (U32 $frameFL1 8) -eq 10000044 -and $frameFL1[12] -eq 10 -and
        [Text.Encoding]::ASCII.GetString($frameFL1,15,$frameFL1[14]) -ceq 'tulip-flower-rain') { $sizeFL1 }
}
Check 'FL1 native tulip rain on the visible character' (($effectsFL1 -join ',') -eq '9,99,999')
$totalsFL1 = [uint32[]](10,1,20,2,30,3,40,4)
$viewFL1 = $handlerW10.GetMethod('ReceivedFlowerFrame',$all).Invoke($null,@([uint32]1003,$totalsFL1))
$textFL1 = $handlerW10.GetMethod('FlowerSummary',$all).Invoke($null,@('Rose3',$totalsFL1))
Check 'FL1 self and inspection pair lifetime and today for all four kinds' (
    $viewFL1.Length -eq 68 -and (U16 $viewFL1 2) -eq 1150 -and (U32 $viewFL1 4) -eq 2 -and (U32 $viewFL1 8) -eq 1003 -and
    ((0..7 | ForEach-Object { U32 $viewFL1 (16 + 4 * $_) }) -join ',') -eq '10,1,20,2,30,3,40,4' -and
    $textFL1 -like 'Rose3 *red roses 10/1, white roses 20/2, orchids 30/3, tulips 40/4.')
$leadersFL1 = $game.GetType('Albetros.Game.Handler',$true).GetMethod('FlowerLeaders',$all)
Check 'FL1 OrchidGoddess final partial page keeps overall places' (
    $leadersFL1.Invoke($null,@($listW10.PSObject.BaseObject,10)) -ceq '11. Rose11 (12989)   12. Rose12 (12988)')
[byte[]]$legacyWH1 = [Client1022]::Text('hello', 2001)
[BitConverter]::GetBytes([uint32]2012002).CopyTo($legacyWH1,16)
[BitConverter]::GetBytes([uint32]11003).CopyTo($legacyWH1,20)
$encodeWH1 = $game.GetType('Albetros.Game.Packet.TalkPacket',$true).GetMethod('EncodeNativeGameplayChat',$all)
[byte[]]$wireWH1 = $encodeWH1.Invoke($null,[object[]]@($legacyWH1,[uint32]1,[uint32]1234))
Check 'WH1 whisper preserves hearer and speaker portraits' (
    [BitConverter]::ToUInt32($wireWH1,20) -eq 2012002 -and [BitConverter]::ToUInt32($wireWH1,24) -eq 11003 -and $wireWH1[28] -eq 7)
$scatterAS1 = '"^hit "+own+" to "+stake+" action=24 skill=8001 damage=[1-9]",cast("skill 8001 "+stake).Concat(new[]{"wait 1800"}).ToArray()'
Check 'AS1 both post-form Scatter casts allow delayed damage on the same stake without recasting' (
    ([regex]::Matches($botAS3,[regex]::Escape($scatterAS1))).Count -eq 2)
$rankWH1 = $details63.Invoke($null,[object[]]@([uint32]1,[uint32]125,130,'','Oak','Ana',[uint32]9,[uint32]2140011004))
Check 'WH1 transformed prince keeps family and mate with no guild' ($rankWH1 -eq '1 125 130 #None #Oak Ana 9 1' -and
    (Select-String -Quiet -LiteralPath "$stageAS\ini\peerage.ini" -Pattern '^\[91\]$') -and
    (Select-String -Quiet -LiteralPath "$stageAS\ini\peerage.ini" -Pattern '^\[92\]$'))
$devilSK12 = [Activator]::CreateInstance($golemV1.GetType(), [object[]]@([uint32]217, [uint32]4000, [byte]80, 'NightDevil'))
$devilSK12.AttackRange = 7; $devilSK12.AttackSpeed = 500
$manSK12 = New-ManV1 1500
$delaySK12 = $playerType.GetMethod('MeleeDelay', $all)
$castSK12 = $beginV1.Invoke($manSK12.PSObject.BaseObject, [object[]]@($devilSK12.PSObject.BaseObject, 35))
Check 'SK12 Night Devil 2030 reaches seven tiles every 500 ms' ($castSK12 -and $manSK12.AttackRange -eq 7 -and $delaySK12.Invoke($manSK12.PSObject.BaseObject,$null) -eq 500)
[void]$expireV1.Invoke($manSK12.PSObject.BaseObject, [object[]]@([DateTime]::Now.AddSeconds(36)))
$normalSK12 = $delaySK12.Invoke($manSK12.PSObject.BaseObject,$null)
Check 'SK12 expiry restores ordinary reach and speed' ($manSK12.AttackRange -eq 2 -and $normalSK12 -ge 800 -and $normalSK12 -lt 1000)
Check 'JL6 black PvP death transfers only outside jail' ((Sent-JL4 1000 150 $true $false $false) -and
    !(Sent-JL4 6000 150 $true $false $false) -and !(Sent-JL4 6001 150 $true $false $false))
$deadJL6 = New-Raw $playerType
$deadJL6._stateff1 = $playerType.GetMethod('NativeDeathFlags',$all).Invoke($null,[object[]]@([uint64]0))
$hpJL6 = $playerType.GetMethod('NativeCityReviveHealth',$all).Invoke($null,[object[]]@([uint32]540))
$oldJL6 = $mapsFX12[[uint32]6000]
try {
    $mapsFX12[[uint32]6000] = $jailRowJL4
    Check 'JL6 held ghost can revive once in jail after countdown' ((Held-JL4 6000 $sentenceJL4 150) -and
        (Out-JL1 6000 $sentenceJL4) -match '^6000 ' -and
        !$allowedEX1.Invoke($null,@([uint32]0,$true,$true,[uint16]98,$deathFX14,$deathFX14)) -and
        $allowedEX1.Invoke($null,@([uint32]0,$deadJL6.ContainsFlag1('Dead'),$deadJL6.ContainsFlag1('Ghost'),[uint16]98,$deathFX14,$afterEX1)) -and
        $hpJL6 -eq 540 -and !$allowedEX1.Invoke($null,@([uint32]$hpJL6,$false,$false,[uint16]0,$deathFX14,$afterEX1)))
} finally { if ($null -eq $oldJL6) { [void]$mapsFX12.Remove([uint32]6000) } else { $mapsFX12[[uint32]6000] = $oldJL6 } }
Check 'JL7 Warden 140 releases to the requested native city tile for free' (($landingJL3 -join ' ') -eq '1002 300 268 0')
$manualJL7 = [datetime]::new(2027,1,1,21,0,0)
$wrongJL7 = foreach ($minuteJL7 in 0,5,6,29,30,35,36,59) {
    $lastJL7 = $manualJL7.AddMinutes($minuteJL7 + 1).AddTicks(-1)
    if ($pardonJL3.Invoke($null,[object[]]@($true,$lastJL7)) -ne ($minuteJL7 -in 0,5,30,35)) { $minuteJL7 }
}
Check 'JL7 manual war includes the entire last minute of both pardons' ($null -eq $wrongJL7)
$botPardonJL3 = $program1.GetMethod('BotWarPardon',$all)
$denialJL3 = "page 00-05 and 30-35`noption 255 I see."
$wrongJL3 = foreach ($dayJL3 in 0..6) {
    foreach ($minuteJL3 in 0..59) {
        $atJL3 = $manualJL7.AddDays($dayJL3).AddMinutes($minuteJL3)
        $openJL3 = $minuteJL3 -in (0..5 + 30..35)
        if ($botPardonJL3.Invoke($null,[object[]]@('option 2 Thanks.',$atJL3)) -ne $openJL3 -or
            $botPardonJL3.Invoke($null,[object[]]@($denialJL3,$atJL3)) -eq $openJL3) { $atJL3 }
    }
}
Check 'JL3 live Warden uses the tested manual war rule across the request' ($null -eq $wrongJL3 -and
    $botAS3 -match '(?s)static void BotWarJail\(.*?warden\("JL3 running"\).*?note\(BotGood\(reply\) && \(BotWarPardon\(reply,before\) \|\| BotWarPardon\(reply,afterReply\)\),\s*"JL3 Warden follows pardon hours"')
$badReplyJL3 = foreach ($partJL3 in '00-05','30-35','option 255 I see.') {
    if ($botPardonJL3.Invoke($null,[object[]]@($denialJL3.Replace($partJL3,''),$manualJL7.AddMinutes(16)))) { $partJL3 }
}
Check 'JL3 requires both minute ranges and the refusal option' ($null -eq $badReplyJL3)
$validJL8 = $attackV1.GetMethod('ValidTarget',$all)
$rejectJL8 = $attackV1.GetMethod('RejectMortalWoundTarget',$all)
function Hit-JL8([uint32]$map,[int]$points,[string]$mode,[string]$rank='Player',[switch]$knife,[switch]$dead) {
    $a = New-Raw $playerType; $b = New-Raw $playerType
    $a.UID = 1000001; $b.UID = 1000002; $a.AttackMode = $mode
    $a.Map = [Activator]::CreateInstance($floorMap,[object[]]@($map,$map))
    $b.Map = $a.Map; $a.MapID = $map; $b.MapID = $map
    Set-Field $b _statusList ([Activator]::CreateInstance((Find-Field $playerType '_statusList').FieldType))
    Set-Field $b _health ([uint32]100)
    $b.Permission = $rank; $b.PkPoints = $points
    $b._stateff1 = $colourFX1.Invoke($null,[object[]]@([uint64]0,$points))
    $b.FinishedLogin = $true
    if ($knife) {
        if ($dead) { Set-Field $b _health ([uint32]0) }
        return !$rejectJL8.Invoke($null,[object[]]@($a.PSObject.BaseObject,$b.PSObject.BaseObject))
    }
    $validJL8.Invoke($null,[object[]]@($a.PSObject.BaseObject,$b.PSObject.BaseObject))
}
Check 'JL8 Twin City black targets follow PK mode and jail rules' ((Hit-JL8 1002 100 Capture) -and
    (Hit-JL8 1002 150 Pk) -and !(Hit-JL8 1002 100 Peace) -and (Sent-JL4 1002 100 $true $false $false))
Check 'JL8 city bystanders and GMs stay safe and market stays protected' (!(Hit-JL8 1002 0 Pk) -and
    !(Hit-JL8 1002 99 Pk) -and !(Hit-JL8 1002 100 Pk GM) -and !(Hit-JL8 1036 100 Pk))
$flagsJL8 = $rowFX12.GetMethod('ContainsFlag').GetParameters()[0].ParameterType
$mapTableJL8 = $kernel.GetField('CQMAP',$all)
$oldMapsJL8 = $mapTableJL8.GetValue($null)
$testMapsJL8 = [Activator]::CreateInstance($mapTableJL8.FieldType)
foreach ($idJL8 in 1002,1011) {
    $blockedJL8 = [Activator]::CreateInstance($rowFX12)
    $rowFX12.GetField('Type').SetValue($blockedJL8,[uint32][Enum]::Parse($flagsJL8,'PkDisable'))
    $rowFX12.GetField('MapID').SetValue($blockedJL8,[uint32]$idJL8)
    $testMapsJL8.Add([uint32]$idJL8,$blockedJL8.PSObject.BaseObject)
}
try {
    $mapTableJL8.SetValue($null,$testMapsJL8.PSObject.BaseObject)
    Check 'JL8 Mortal Wound bypasses PkDisable only for living black targets in Twin City' (
        (Hit-JL8 1002 100 Capture -knife) -and !(Hit-JL8 1002 99 Pk -knife) -and
        !(Hit-JL8 1002 100 Pk -knife -dead) -and !(Hit-JL8 1011 100 Pk -knife))
} finally { $mapTableJL8.SetValue($null,$oldMapsJL8.PSObject.BaseObject) }
$handlerFB1 = $game.GetType('Albetros.Game.PacketHandler',$true)
$requestFB1 = $handlerFB1.GetMethod('FriendShareRequest',$all)
$wordsFB1 = (Select-String -LiteralPath "$iniB5\Cn_Res.ini" -Pattern '^STR_SUGGEST_BACEBOOK_BIND=' | Select-Object -First 1).Line.Split('=')[1]
Check 'FB1 only the exact 5987 friend prompt opens sharing' ($requestFB1.Invoke($null,@($wordsFB1)) -and !$requestFB1.Invoke($null,@("$wordsFB1 Hi")))
$reserveFB1 = $handlerFB1.GetMethod('ReserveFriendShare',$all)
$nowFB1 = [datetime]::UtcNow
Check 'FB1 share cooldown is per sender and ends at 30 seconds' (
    $reserveFB1.Invoke($null,@([uint32]101,$nowFB1)) -and !$reserveFB1.Invoke($null,@([uint32]101,$nowFB1.AddSeconds(29))) -and
    $reserveFB1.Invoke($null,@([uint32]102,$nowFB1)) -and $reserveFB1.Invoke($null,@([uint32]101,$nowFB1.AddSeconds(30))))
$dialogFB1 = New-Raw $handlerFB1
Set-Field $dialogFB1 'nativeNpcGate' (New-Object object)
Set-Field $dialogFB1 'shareFriend' ([uint32]101)
[void]$handlerFB1.GetMethod('HandleNativeNpcAnswer',$all).Invoke($dialogFB1.PSObject.BaseObject,[object[]]@(, $close))
Check 'FB1 closing sharing clears the selected friend' ((Find-Field $handlerFB1 'shareFriend').GetValue($dialogFB1.PSObject.BaseObject) -eq 0)
$releaseFB1 = $handlerFB1.GetMethod('ReleaseFriendShare',$all)
[void]$releaseFB1.Invoke($null,@([uint32]102,$nowFB1))
[void]$releaseFB1.Invoke($null,@([uint32]101,$nowFB1))
Check 'FB1 failed delivery permits retry without clearing a newer share' ($reserveFB1.Invoke($null,@([uint32]102,$nowFB1)) -and !$reserveFB1.Invoke($null,@([uint32]101,$nowFB1.AddSeconds(31))))
$guildFB1 = $handlerFB1.GetMethod('CanShareGuild',$all)
Check 'FB1 invite requires the offered guild and recruiting rank' (
    $guildFB1.Invoke($null,@([uint32]7,[uint32]7,$rankSU1::HonorarySupervisor)) -and
    !$guildFB1.Invoke($null,@([uint32]7,[uint32]7,$rankSU1::Member)) -and !$guildFB1.Invoke($null,@([uint32]7,[uint32]8,$rankSU1::GuildLeader)))
$recipientFB1 = $handlerFB1.GetMethod('FriendShareRecipient',$all)
Check 'FB1 guild invite reaches only the selected friend while location can reach all' (
    $recipientFB1.Invoke($null,@([byte]235,[uint32]1,[uint32]1)) -and !$recipientFB1.Invoke($null,@([byte]235,[uint32]1,[uint32]2)) -and
    $recipientFB1.Invoke($null,@([byte]233,[uint32]1,[uint32]2)))
$applicantFB1 = New-Raw $playerType
$applicantFB1.SetApply('JoinGuild',[uint32]101)
$takeFB1 = $handlerFB1.GetMethod('TakeGuildApplication',$all)
Check 'FB1 only the requested recruiter can accept a pending guild application once' (
    !$takeFB1.Invoke($null,@($applicantFB1.PSObject.BaseObject,[uint32]102)) -and
    $takeFB1.Invoke($null,@($applicantFB1.PSObject.BaseObject,[uint32]101)) -and
    !$takeFB1.Invoke($null,@($applicantFB1.PSObject.BaseObject,[uint32]101)))
if ($failed) { "NATIVE_ITEMS=$($count - $failed)/$count"; exit 1 }
$priorNB2 = $manager63.GetMethod('RankedTotal',$all).Invoke($null,(, $null))
Check 'NB2 a first ranked row displaces unlisted players tied at or below the old 4M donation' (
    $shiftNB1.Invoke($null,@(4000000L,$priorNB2,7000000L,[uint32]0,[uint32]61)) -and
    $shiftNB1.Invoke($null,@(3000000L,$priorNB2,7000000L,[uint32]0,[uint32]61)))
$linesNB3 = $manager63.GetMethod('RankLines',$all)
$fourNB3 = $linesNB3.Invoke($null,@([long[]]$rowsNB2.Total,5000000L,3,$false))
$newNB3 = $linesNB3.Invoke($null,@([long[]]$rowsNB2.Total,0L,-1,$true))
$outNB3 = $linesNB3.Invoke($null,@([long[]]($tiesNB2.Total[0..49]),40000000L,50,$false))
$emptyNB3 = $linesNB3.Invoke($null,@([long[]]@(),0L,-1,$true))
$unlistedNB3 = $linesNB3.Invoke($null,@([long[]]($tiesNB2.Total[0..49]),40000000L,-1,$false))
Check 'NB3 public /ranks (Unavailable before NB3) shows live cutoffs and personal progress' (
    (Ask-Gm '/ranks' Player) -eq 'Allowed' -and (Ask-Gm '/nobility 3000000 60 -1' Player) -eq 'Denied' -and
    $fourNB3[0] -like '*place 4, donated 5,000,000*' -and $fourNB3[1] -like 'King +12 BP #1-3: 500,000,000 total, 495,000,000 more*' -and
    $fourNB3[2] -like 'Prince +9 BP #1-15:*395,000,000 more*' -and $fourNB3[3] -like 'Duke *295,000,000 more*' -and
    $newNB3[0] -like '*not in the list*' -and $newNB3[2] -like 'Princess *400,000,000 more*' -and $newNB3[3] -like 'Duchess +7 BP #1-50: 300,000,000 total*')
Check 'NB3 full and empty lists, fixed titles and NpcTalk line limits' (
    $unlistedNB3[0] -like '*not in the list*' -and $unlistedNB3[6] -like 'Knight *yours*' -and
    $outNB3[0] -like '*place 51,*' -and $outNB3[3] -like '*600,000,001 total, 560,000,001 more*' -and $outNB3[6] -like 'Knight *yours*' -and
    $emptyNB3.Count -eq 7 -and $emptyNB3[1] -like 'Queen *500,000,000 total*' -and $emptyNB3[4] -like 'Countess +5 BP: 200,000,000 total*' -and
    $emptyNB3[5] -like 'Baroness +3 BP: 100,000,000 total*' -and $emptyNB3[6] -like 'Lady +1 BP: 30,000,000 total*' -and
    !@($fourNB3 + $newNB3 + $outNB3 + $emptyNB3 | Where-Object { !$_.Length -or $_.Length -ge 255 }))
$titlesNB4 = foreach ($placeNB4 in 1,3,4,15,16,50,51) {
    $bpNB4 = foreach ($sumNB4 in 29999999,30000000,100000000,200000000,299999999,300000000,400000000,500000000) {
        [int]$titleNB1.Invoke($null,@([long]$sumNB4,($placeNB4-1)))
    }
    $bpNB4 -join ','
}
$pagesNB4 = foreach ($countNB4 in 0,10,11,50,51,123) {
    $maxNB4 = $manager63.GetMethod('GetPageMax',$all).Invoke($null,@($countNB4))
    $maxNB4,$sizeNB2.Invoke($null,@($countNB4,($maxNB4-1))),$sizeNB2.Invoke($null,@($countNB4,$maxNB4)) -join '/'
}
Check 'NB4 title floors at every place boundary and final/extra page sizes' (
    ($titlesNB4 -join '/') -eq '0,1,3,5,5,7,9,12/0,1,3,5,5,7,9,12/0,1,3,5,5,7,9,9/0,1,3,5,5,7,9,9/0,1,3,5,5,7,7,7/0,1,3,5,5,7,7,7/0,1,3,5,5,5,5,5' -and
    ($pagesNB4 -join ',') -eq '0/0/0,1/10/0,2/1/0,5/10/0,6/1/0,13/3/0')
$gapsNB4 = foreach ($cutNB4 in 0,200000000,600000000) {
    [long[]]$leadersNB4 = @($cutNB4) * 50
    if (!$cutNB4) { $leadersNB4 = @() }
    if ($cutNB4 -eq 600000000) { $leadersNB4 = @(600000000)*3 + @(500000000)*12 + @(400000000)*35 }
    $dialogNB4 = $linesNB3.Invoke($null,@($leadersNB4,5000000L,50,$false))
    $packetNB4 = $nobility63.GetMethod('RemainingFrame',$all).Invoke($null,@(5000000L,$leadersNB4))
    foreach ($iNB4 in 1..3) {
        $gapNB4 = [BitConverter]::ToInt64($packetNB4,(8+16*(6-$iNB4)))
        if ($dialogNB4[$iNB4].EndsWith($gapNB4.ToString('N0',[cultureinfo]::InvariantCulture)+' more.   ')) { $gapNB4 }
    }
}
Check 'NB4 2064 and /ranks agree for empty, low and high cutoffs' (($gapsNB4 -join ',') -eq '495000000,395000000,295000000,495000000,395000000,295000000,595000001,495000001,395000001')
$seatD30 = New-Raw $diceNP2
$seatD30.user = New-Raw $playerType
$seatD30.user.Name = 'DiceTest'
$captureD30 = $playerType.GetField('SendCapture',$all)
$messagesD30 = New-Object 'System.Collections.Generic.List[string]'
$readD30 = { param($who,$packet) $messagesD30.Add([Text.Encoding]::Default.GetString($packet)) } -as $captureD30.FieldType
$priorD30 = $captureD30.GetValue($null)
$listenD30 = New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback),0
$peerD30 = New-Object Net.Sockets.TcpClient
$socketD30 = $null
try {
    $listenD30.Start()
    $peerD30.Connect([Net.IPAddress]::Loopback,$listenD30.LocalEndpoint.Port)
    $socketD30 = $listenD30.AcceptSocket()
    Set-Field $seatD30.user '<Client>k__BackingField' $socketD30
    Set-Field $seatD30.user nativeCryptographer ($playerType.GetMethod('CreateNative5987Cryptographer',$all).Invoke($null,$null))
    $seatD30.user.FinishedLogin = $true
    $captureD30.SetValue($null,$readD30)
    $noticeD30 = $diceNP2.GetMethod('DiceNotice',$all)
    $resultD30 = $diceNP2.GetMethod('DiceSettlementNotice',$all)
    $seatD30.user.lastTalk = [Albetros.Core.Native]::timeGetTime().AddMilliseconds(-1000)
    $noticeD30.Invoke($seatD30,@('First notice'))
    $resultD30.Invoke($seatD30,@('Settlement notice'))
    $noticeD30.Invoke($seatD30,@('Repeated refusal'))
    Check 'D30 immediate settlement keeps ordinary notices throttled' ($messagesD30.Count -eq 2 -and $messagesD30[0].Contains('First notice') -and $messagesD30[1].Contains('Settlement notice'))
    $socketD30.Disconnect($false)
    $resultD30.Invoke($seatD30,@('Disconnected'))
    Check 'D30 capture excludes disconnected recipients' ($messagesD30.Count -eq 2)
} finally {
    $captureD30.SetValue($null,$priorD30)
    if ($socketD30) { $socketD30.Close() }
    $peerD30.Close()
    $listenD30.Stop()
}
$d30Sunday = [datetime]::new(2027,1,3,11,59,59)
Check 'D30-JAILFLOW Sunday Warden holds until war stops or the hour turns' (
    -not $pardonJL3.Invoke($null,[object[]]@($true,$d30Sunday)) -and
    $pardonJL3.Invoke($null,[object[]]@($false,$d30Sunday)) -and
    $pardonJL3.Invoke($null,[object[]]@($true,$d30Sunday.AddSeconds(1))))
$costSK3 = $table73.GetMethod('StaminaOf',$all)
Check 'SK3 Dash costs 20 and Poison Star retains 35' (
    $costSK3.Invoke($null,[object[]]@([uint16]1051,[byte]0)) -eq 20 -and
    $costSK3.Invoke($null,[object[]]@([uint16]6002,[byte]0)) -eq 35)
$whatBOT11 = $server1.GetType('PlayWatch',$true).GetMethod('What',$all)
Check 'BOT11 reports unknown interactions and ignores Market drops' (
    $whatBOT11.Invoke($null,[object[]]@('Game','Unknown interaction type: ReflectWeapon')) -ceq 'unknown interaction ReflectWeapon' -and
    $null -eq $whatBOT11.Invoke($null,[object[]]@('Game','PLAY item action=Drop id=53 type=410339 NOTHING_CHANGED player=7 map=1036 at=202,183')))
$hudD29 = powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\Test-D29-HUD.ps1"
Check 'D29-HUD low HP overlay covers the resized window without overwriting client files' ($LASTEXITCODE -eq 0 -and $hudD29 -contains 'D29-HUD PASS')
$skyD29 = powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\Test-D29-SKY1.ps1"
Check 'D29-SKY1 covers 52 sky layers through 4K in fresh staging' ($LASTEXITCODE -eq 0 -and $skyD29 -contains 'D29-SKY1: all passed' -and ($skyD29 -like 'PASS no black at any edge of 52 layers,*'))
Check 'D29-SKY1 additional map edges' ($skyD29 -contains 'PASS 9 additional layers cover the walkable edges through 4K' -and $skyD29 -contains 'PASS 1930 rolling sky covers the sparse foreground')
$flowersD32 = powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\Test-D32-FLOWERWIN.ps1"
Check 'D32-FLOWERWIN places Confirm and separates labels in both layouts' ($LASTEXITCODE -eq 0 -and $flowersD32 -contains 'D32-FLOWERWIN: all passed')
$flagsD32 = powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\Test-D32-JOBFLAGS.ps1"
Check 'D32-JOBFLAGS removes three signs and preserves five in fresh staging' ($LASTEXITCODE -eq 0 -and $flagsD32 -contains 'D32-JOBFLAGS: all passed')
Set-Field $heroCO1 _profession ([byte]135)
$gearCO1.WeaponR = Item 5 421339 0 $false $false $false
$soloD31 = $coolCO1.Invoke($heroCO1,@($nowCO1.AddSeconds(15),$true))
$gearCO1.WeaponL = Item 6 619008 0 $false $false $false
Check 'D31-COOL Super backsword covers an empty hand but not an Elite Hossu' ($soloD31 -eq 0x018700e6 -and
    $coolCO1.Invoke($heroCO1,@($nowCO1.AddSeconds(20),$true)) -eq 0x008700e6)
$packXF = powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\Test-XPFLOWER.ps1"
$passXF = $LASTEXITCODE -eq 0 -and $packXF -contains 'XPFLOWER=PASS 4/4'
if (-not $passXF) { $packXF -match 'FAIL' }
Check 'XPFLOWER XP skill times, missing XP lessons, flower rank commands and names' $passXF
if ($failed) { "NATIVE_ITEMS=$($count - $failed)/$count"; exit 1 }
"NATIVE_ITEMS=$count/$count PASS"
