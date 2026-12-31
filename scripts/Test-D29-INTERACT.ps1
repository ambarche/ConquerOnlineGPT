# D29-INTERACT (X29-08) regression: Pure Kiss, Hug and Hold Hands are message 1022 actions 46 to 50, Canyon's
# CoupleActionRequest, Confirm, Refuse, Start and End (MsgInteract.cs 454-590). The server now keeps the consent as
# Canyon does: a request is stored on the player asked, bound to the asker, the map, both positions and the action;
# only the player asked confirms (47) or refuses (48) it, once; a confirmed pair alone starts (49, at most one cell
# apart) and ends (50). Stop also cancels outstanding requests without broadcasting. A request needs Canyon's view, max(|dx|,|dy|) < 18. Albetros had no case for 48, so a refusal
# never reached the asker. Calls the real CoupleDecide of the built Game server with separate players, including an
# unrelated third one, and reads which players each answer goes to: Other = only the player named, Screen = everyone
# on the sender's screen but the sender (Player.SendToScreen false, as Albetros sends 47), Both = sender and partner.
# Not covered: delivery over a real socket, the client's animation, its own wait and Stop Action buttons, what a third
# player sees, and whether the 5987 client echoes the action in 47 and 49 [UNVERIFIED, needs two live 5987 clients].
# Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-INTERACT.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$ph = $game.GetTypes() | ? { $_.GetMethod('CoupleDecide', $all) } | Select -First 1
$decide = $ph.GetMethod('CoupleDecide', $all); $coupleOf = $ph.GetMethod('Couple', $all); $line = $ph.GetMethod('InteractLine', $all)
$routeType = $ph.GetNestedType('CoupleRoute', $all)
$player = $game.GetTypes() | ? { $_.FullName -eq 'Albetros.Game.Player' } | Select -First 1
$mapProp = $player.GetProperty('Map', $all); $mapType = $mapProp.PropertyType
$mapMade = if ($mapType.IsAbstract -or $mapType.IsInterface) { ($game.GetTypes() + $mapType.Assembly.GetTypes()) | ? { $mapType.IsAssignableFrom($_) -and -not $_.IsAbstract -and -not $_.IsInterface } | Select -First 1 } else { $mapType }
function Field([Type]$t, [string]$n) { while ($t) { $f = $t.GetField($n, $all); if ($f) { return $f }; $t = $t.BaseType }; $null }
$loc = Field $player '_location'
function Place($r, $map, [int]$x, [int]$y) {
    $p = $loc.GetValue($r); $pt = $p.GetType(); $pt.GetField('X', $all).SetValue($p, [Convert]::ChangeType($x, $pt.GetField('X', $all).FieldType)); $pt.GetField('Y', $all).SetValue($p, [Convert]::ChangeType($y, $pt.GetField('Y', $all).FieldType)); $loc.SetValue($r, $p)
    if ($mapProp.CanWrite) { $mapProp.SetValue($r, $map) } else {
        $t = $player; $done = $false
        while ($t -and -not $done) { foreach ($f in $t.GetFields($all)) { if ($mapType.IsAssignableFrom($f.FieldType)) { $f.SetValue($r, $map); $done = $true; break } }; $t = $t.BaseType }
    }
}
function Role($map, [int]$x, [int]$y) { $r = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($player); Place $r $map $x $y; $r }
function New-Map { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($mapMade) }
function Say($user, $other, [int]$action, [uint32]$data = 0) { [string]$decide.Invoke($null, @($user, $other, $action, $data)) }
function State($p) { $coupleOf.Invoke($null, @($p)) }
function Get($p, [string]$n) { $s = State $p; $s.GetType().GetField($n, $all).GetValue($s) }
function Same($a, $b) { [object]::ReferenceEquals($a, $b) }

$m = New-Map; $m2 = New-Map
$a = Role $m 100 100; $b = Role $m 101 100; $c = Role $m 100 101
Check "D29-INTERACT the players stand on the test map ($(Same $mapProp.GetValue($a) $m))" (Same $mapProp.GetValue($a) $m)
Check 'D29-INTERACT nobody can ask, answer, start or end with themselves' (@(46..50 | ? { (Say $a $a $_) -ne 'None' }).Count -eq 0)
# Range: Canyon rejects >= 18 with max(|dx|,|dy|).
$far = @(@(117, 100, 'Other'), @(118, 100, 'None'), @(119, 100, 'None'), @(117, 117, 'Other'), @(118, 83, 'None'), @(83, 83, 'Other'), @(82, 100, 'None'))
$bad = @($far | ? { $t = Role $m $_[0] $_[1]; $r = Say $a $t 46; $r -ne $_[2] })
Check 'D29-INTERACT a request reaches 17 cells, straight or diagonal, and not 18 or 19' ($bad.Count -eq 0)
$t = Role $m2 100 100
Check 'D29-INTERACT the same cell on another map is out of reach' ((Say $a $t 46) -eq 'None')

$a = Role $m 100 100; $b = Role $m 101 100; $c = Role $m 100 101
Check 'D29-INTERACT a request goes only to the player asked and is stored on them' ((Say $a $b 46 7) -eq 'Other' -and (Same (Get $b 'Asker') $a) -and (Get $b 'Asked') -eq 7 -and $null -eq (Get $c 'Asker'))
Check 'D29-INTERACT an unrelated third player can neither confirm nor refuse it' ((Say $c $a 47) -eq 'None' -and (Say $c $a 48) -eq 'None' -and (Same (Get $b 'Asker') $a))
Check 'D29-INTERACT the player asked cannot answer someone who never asked them' ((Say $b $c 47) -eq 'None' -and (Same (Get $b 'Asker') $a))
Check 'D29-INTERACT a confirm naming another action is refused and used up' ((Say $b $a 47 9) -eq 'None' -and $null -eq (Get $b 'Asker') -and $null -eq (Get $a 'Partner'))
[void](Say $a $b 46 7)
Check 'D29-INTERACT a confirm goes to the screen of the one who confirms, and pairs both on the asked action' ((Say $b $a 47 7) -eq 'Screen' -and (Same (Get $a 'Partner') $b) -and (Same (Get $b 'Partner') $a) -and (Get $a 'Action') -eq 7)
Check 'D29-INTERACT the same confirm again does nothing' ((Say $b $a 47 7) -eq 'None' -and (Say $b $a 48) -eq 'None')
Check 'D29-INTERACT while A and B are a pair, a third player cannot ask either of them' ((Say $c $a 46) -eq 'None' -and (Say $c $b 46) -eq 'None')
Check 'D29-INTERACT a pair cannot be started or ended by an unrelated player' ((Say $c $a 49) -eq 'None' -and (Say $c $a 50) -eq 'None')
Check 'D29-INTERACT a start naming another action is refused' ((Say $a $b 49 9) -eq 'None' -and -not (Get $a 'Started'))
Check 'D29-INTERACT a pair one cell apart starts, for both, once' ((Say $a $b 49 7) -eq 'Both' -and (Get $a 'Started') -and (Get $b 'Started') -and (Say $b $a 49) -eq 'None')
Check 'D29-INTERACT an end goes to both and frees both' ((Say $b $a 50) -eq 'Both' -and $null -eq (Get $a 'Partner') -and $null -eq (Get $b 'Partner') -and (Say $a $b 50) -eq 'None' -and (Say $a $b 49) -eq 'None')

$a = Role $m 100 100; $b = Role $m 103 100
[void](Say $a $b 46 3)
Check 'D29-INTERACT a refusal goes back only to the asker, once, and a later confirm finds nothing' ((Say $b $a 48) -eq 'Other' -and $null -eq (Get $b 'Asker') -and (Say $b $a 48) -eq 'None' -and (Say $b $a 47) -eq 'None' -and $null -eq (Get $a 'Partner'))
[void](Say $a $b 46 3); Check 'Named action is accepted before distance check' ((Say $b $a 47 3) -eq 'Screen')
Check 'D29-INTERACT a pair more than one cell apart cannot start, and the pair ends' ((Say $a $b 49 3) -eq 'None' -and $null -eq (Get $a 'Partner') -and $null -eq (Get $b 'Partner'))

$a = Role $m 100 100; $b = Role $m 101 100
[void](Say $a $b 46); Place $a $m 102 100
Check 'D29-INTERACT the asker moved: the answer is stale, refused and used up' ((Say $b $a 47) -eq 'None' -and $null -eq (Get $b 'Asker'))
[void](Say $a $b 46); Place $b $m 101 101
Check 'D29-INTERACT the one asked moved: their answer is stale' ((Say $b $a 48) -eq 'None')
[void](Say $a $b 46); Place $b $m2 101 100
Check 'D29-INTERACT the one asked changed map: their answer is stale' ((Say $b $a 47) -eq 'None')
$a = Role $m 100 100; $b = Role $m 101 100; [void](Say $a $b 46)
$a2 = Role $m 100 100
Check 'D29-INTERACT a new login of the asker (a new player object) does not inherit the request' ((Say $b $a2 47) -eq 'None')
$a = Role $m 100 100; $b = Role $m 101 100; $c = Role $m 102 100
[void](Say $a $b 46); [void](Say $b $a 47); Place $b $m2 101 100
Check 'D29-INTERACT a pair whose partner left the map frees the other, who can ask again' ((Say $a $c 46) -eq 'Other' -and $null -eq (Get $a 'Partner'))

# These transitions use Player setters, not direct writes to the position field.
function PairFixture {
    $script:a = Role $m 100 100
    $script:b = Role $m 101 100
    $script:c = Role $m 100 101
    $script:a.UID = 11
    $script:b.UID = 22
    $script:c.UID = 33
    if ((Say $a $b 46 7) -ne 'Other') { throw 'Failed to start isolated pair' }
}
PairFixture
$a.X = 103
$a.X = 100
Check 'Moving away and returning invalidates the request' ((Say $b $a 47 7) -eq 'None')
PairFixture
$null = Say $a $b 50
Check 'Requester Stop cancels pending consent' ((Say $b $a 47 7) -eq 'None')
PairFixture
$null = Say $b $a 50
Check 'Recipient Stop cancels pending consent' ((Say $b $a 47 7) -eq 'None')
PairFixture
$cross = Say $b $a 46 7
$accept = Say $b $a 47 7
$begin = Say $a $b 49 7
$end = Say $a $b 50
Check 'Crossed requests leave no second consent after Stop' ($cross -eq 'Other' -and $accept -eq 'Screen' -and $begin -eq 'Both' -and $end -eq 'Both' -and (Say $a $b 47 7) -eq 'None')
PairFixture
$null = Say $b $a 47 7
$null = Say $a $b 49 7
$b.X = 145
Check 'Movement frees both players immediately' ($null -eq (Get $a 'Partner') -and $null -eq (Get $b 'Partner') -and (Say $c $a 46 7) -eq 'Other')
PairFixture
$b.Map = $m2
$b.Map = $m
Check 'Map exit and re-entry invalidate consent' ((Say $b $a 47 7) -eq 'None')
PairFixture
$a.X = 100
$b.Map = $m
$null = Say $c $b 50
Check 'Unchanged position and unrelated Stop preserve consent' ((Say $b $a 47 7) -eq 'Screen')
PairFixture
$null = Say $a $c 46 7
Check 'A replacement request drops the previous target' ((Say $b $a 47 7) -eq 'None' -and (Say $c $a 47 7) -eq 'Screen')

# Exercise the production dispatcher with isolated recipients. Screen fan-out itself still needs client QA.
$send = $ph.GetMethod('DeliverCouple', $all)
$packetType = $send.GetParameters()[2].ParameterType
$actType = $packetType.GetField('Action').FieldType
$names = @(46..50 | ForEach-Object { [Enum]::GetName($actType, [Enum]::ToObject($actType, $_)) })
Check 'Current project action enum agrees with the handler' (($names -join ',') -eq 'InteractRequest,InteractConfirm,Interact,InteractUnknown,InteractStop')
$deliveries = New-Object 'System.Collections.Generic.List[string]'
$record = [Management.Automation.LanguagePrimitives]::ConvertTo({
    param($recipient, $pkt, $screen)
    $deliveries.Add(('{0}/{1}/{2}/{3}' -f $recipient.UID, $pkt.SenderId, $pkt.TargetId, $screen))
}, $send.GetParameters()[4].ParameterType)
function Dispatch($from, $to, [int]$n) {
    $deliveries.Clear()
    $packet = [Activator]::CreateInstance($packetType)
    $packet.Action = [Enum]::ToObject($actType, $n)
    $packet.SenderId = 999
    $packet.TargetId = $to.UID
    $packet.Effect = 7
    $route = $decide.Invoke($null, @($from, $to, $n, [uint32]7))
    $null = $send.Invoke($null, @($from, $to, $packet, $route, $record))
    $deliveries -join ','
}
PairFixture
$null = Say $a $b 50
Check 'Only the intended recipient gets the invitation with authenticated sender' ((Dispatch $a $b 46) -eq '22/11/22/False')
Check 'No delivery for an unrelated reply' ((Dispatch $c $a 47) -eq '')
Check 'Decline reaches original requester only and cannot replay' ((Dispatch $b $a 48) -eq '11/22/11/False' -and (Dispatch $b $a 48) -eq '')
$null = Dispatch $a $b 46
Check 'Accept selects the replying player screen once' ((Dispatch $b $a 47) -eq '22/22/11/True' -and (Dispatch $b $a 47) -eq '')
Check 'Start routes both directions once' ((Dispatch $a $b 49) -eq '11/11/22/False,22/22/11/False' -and (Dispatch $b $a 49) -eq '')
Check 'Stop routes both directions once' ((Dispatch $b $a 50) -eq '22/22/11/False,11/11/22/False' -and (Dispatch $a $b 50) -eq '')
PairFixture
$null = Say $b $a 47 7
(Field $player 'disconnectStarted').SetValue($b, [int]1)
Check 'Disconnect prevents start and releases partner' ((Say $a $b 49 7) -eq 'None' -and (Say $c $a 46 7) -eq 'Other')

PairFixture
$second = Say $a $b 46 9
Check 'Repeating a pending invite cannot change its action' ($second -eq 'None' -and (Get $b 'Asked') -eq 7 -and (Say $b $a 47 7) -eq 'Screen' -and (Get $a 'Action') -eq 7 -and (Say $a $b 49 9) -eq 'None')
Check 'An empty start keeps the named action and starts once' ((Say $a $b 49 0) -eq 'Both' -and (Get $a 'Action') -eq 7 -and (Say $a $b 49 7) -eq 'None')
PairFixture
Check 'Identical invite is resent and empty replies use the stored action' ((Say $a $b 46 7) -eq 'Other' -and (Say $b $a 47 0) -eq 'Screen' -and (Say $a $b 49 0) -eq 'Both' -and (Get $a 'Action') -eq 7 -and (Get $b 'Action') -eq 7)
PairFixture
$otherTarget = Say $a $c 46 8
$backToFirst = Say $a $b 46 9
Check 'A B then A C then A B cannot use the delayed empty consent' ($otherTarget -eq 'Other' -and $backToFirst -eq 'Other' -and (Say $b $a 47 0) -eq 'None' -and $null -eq (Get $a 'Partner') -and $null -eq (Get $b 'Asker'))
PairFixture
Check 'A competing asker cannot erase the displaced dialog history' (
    (Say $c $b 46 8) -eq 'Other' -and (Say $a $b 46 9) -eq 'Other' -and
    (Say $b $a 47 0) -eq 'None' -and $null -eq (Get $a 'Partner'))
PairFixture
Check 'A third player declining preserves the first dialog history and explicit consent still works' (
    (Say $a $c 46 8) -eq 'Other' -and (Say $c $a 48 0) -eq 'Other' -and
    (Say $a $b 46 9) -eq 'Other' -and (Say $b $a 47 0) -eq 'None' -and
    (Say $a $b 46 9) -eq 'Other' -and (Say $b $a 47 9) -eq 'Screen')
PairFixture
Check 'Declining without Effect is allowed but cannot grant consent' ((Say $b $a 48 0) -eq 'Other' -and (Say $b $a 47 7) -eq 'None')
PairFixture
$drop = $ph.GetMethod('BeginCoupleDisconnect',$all)
$ending = [object[]]@($b,[int]0)
Check 'Disconnect after invitation drops both links once' ($drop.Invoke($null,$ending) -and $ending[1] -eq 1 -and !( $drop.Invoke($null,$ending)) -and $null -eq (Get $a 'Target') -and $null -eq (Get $b 'Asker'))
(Field $player 'disconnectStarted').SetValue($b,$ending[1])
Check 'Disconnect before invitation prevents a late link' ((Say $a $b 46 7) -eq 'None' -and $null -eq (Get $a 'Target'))
$l = $line.Invoke($null, @([int]48, [uint32]11, [uint32]22, [uint32]5, [Enum]::Parse($routeType, 'Other')))
Check "D29-INTERACT each couple action is journaled with the server's decision ($l)" ($l -eq 'couple action=48 refuse sender=11 target=22 effect=5 route=other')
$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
$i = $src.LastIndexOf('case InteractAction.InteractRequest:'); $body = $src.Substring($i, $src.IndexOf('Unknown interaction type', $i) - $i)
Check 'D29-INTERACT all five couple actions go through CoupleDecide, and nothing is sent when it says None' ($body.Contains('var route = CoupleDecide(user, other, (int)receive.Action, receive.Effect);') -and ([regex]::Matches($body, 'case InteractAction\.(InteractRequest|InteractConfirm|Interact|InteractUnknown|InteractStop):')).Count -eq 5 -and -not $body.Contains('if (obj == null) return;'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
