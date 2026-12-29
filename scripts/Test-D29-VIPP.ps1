# D29-VIPP: VP3 counted "pack 1 given" as PASS although the server answered "/itemid: not possible now".
# The bot step now needs the server's "Created new item" line, and a refused /itemid writes why the insert failed.
# Evidence: bot-fail-20261229-010046.txt 00:40:01 and QA-85378d26 launch log 23:40:01 "PLAY command /itemid 723745 refused".
# Why the server refuses 723745 stays [UNVERIFIED]: its itemtype row is in the live database only. Starts no bot, server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-VIPP.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$native = Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native" | Resolve-Path
$game = [Reflection.Assembly]::LoadFrom((Join-Path $native 'Albetros.Game.exe'))
$server = [Reflection.Assembly]::LoadFrom((Join-Path $native 'ClassicEvolution.Server.exe'))
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }

$given = [string]$server.GetType('Program', $true).GetField('VipPackGiven', $all).GetValue($null)
$made = "text 2005 SYSTEM: Created new item: 1-StarVIPPack`nstate TestBot1 map=1002 x=300 y=278 bag=1"
$refused = "text 2005 SYSTEM: /itemid: not possible now.`nstate TestBot1 map=1002 x=300 y=278 bag=0"
Check 'D29-VIPP a made pack counts as given' ([regex]::IsMatch($made, $given, 'Multiline'))
Check 'D29-VIPP the refusal of 00:40:01 is no longer given' (!([regex]::IsMatch($refused, $given, 'Multiline')))
Check 'D29-VIPP other server text is not taken for a made item' (!([regex]::IsMatch("text 2005 SYSTEM: Created new item: `n", $given, 'Multiline')) -and !([regex]::IsMatch("text 2011 SYSTEM: Infection match will start", $given, 'Multiline')))

$b = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Bot\BotStart.cs'))
$vp = $b.Substring($b.IndexOf('static void BotVipPacks(')); $vp = $vp.Substring(0, $vp.IndexOf('"VP3 empty bag at the end"'))
Check 'D29-VIPP a refused pack ends VP3 at "given", the steps after it do not pass' ($vp.Contains('if(!act(0,label+": given",VipPackGiven,new[]{"/itemid "+type})) return;'))
Check 'D29-VIPP "in the bag" shows the bag it read' ($vp.Contains('if(!note(pack!=null,label+": in the bag",bag0)) return;'))
Check 'D29-VIPP packs 1, 3, 2, 3, the levels, the refused pack and the days are unchanged' ($vp.Contains('int[] packs={1,3,2,3},levels={1,3,3,3},days={30,30,30,60};') -and $vp.Contains('(packs[i]==2)') -and $vp.Contains('Math.Abs(left-days[i])<0.1'))

$handler = $game.GetType('Albetros.Game.Handler', $true)
$why = $handler.GetMethod('ItemIdRefusal', $all)
$itemType = $game.GetType('Albetros.Game.Structures+ItemInfo', $true)
$typeType = $game.GetType('Albetros.Game.Structures+Itemtype', $true)
$pack = New-Raw $itemType
foreach ($pair in @('UniqueID', [uint32]5001), @('StaticID', [uint32]723745)) {
    $m = $itemType.GetMember($pair[0], $all)[0]; if ($m -is [Reflection.PropertyInfo]) { $m.SetValue($pack, $pair[1], $null) } else { $m.SetValue($pack, $pair[1]) }
}
$none = [string]$why.Invoke($null, [object[]]@($pack, 3))
Check "D29-VIPP a refusal without an itemtype row says so ($none)" ($none -match '^type=723745 uid=5001 amount=\d+ dura=\d+/\d+ closed=False bag=3 itemtype=missing$')
$row = [Activator]::CreateInstance($typeType)
foreach ($v in @('Id', 723745), @('Name', '1-StarVIPPack'), @('StackLimit', 1), @('AmountLimit', 1)) {
    $m = $typeType.GetMember($v[0], $all)[0]
    if ($m -is [Reflection.PropertyInfo]) { $m.SetValue($row, [Convert]::ChangeType($v[1], $m.PropertyType), $null) } else { $m.SetValue($row, [Convert]::ChangeType($v[1], $m.FieldType)) }
}
$itemType.GetField('ItemtypeData', $all).SetValue($pack, $row)
$full = [string]$why.Invoke($null, [object[]]@($pack, 0))
Check "D29-VIPP a refusal with its row names stack, amount limit, monopoly and class ($full)" ($full -match 'stack=1 amount_limit=1 monopoly=\d+ profession=\d+$' -and $full -match ' bag=0 ')
$c = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Commands.cs'))
Check 'D29-VIPP both native item commands log the refusal and still refuse' ([regex]::Matches($c, '(?s)if \(!user\.InsertNativeInventoryItem\(item\)\)\s*\{\s*//[^\n]*\s*PlayJournal\.Write\(user, "itemid_refused", ItemIdRefusal\(item, user\.Inventory\.Count\)\);\s*return false;').Count -eq 2)

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
