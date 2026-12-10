param(
    [Parameter(Mandatory)][string]$Game,
    [Parameter(Mandatory)][string]$Pipe,
    [Parameter(Mandatory)][ValidatePattern('^chat_gameplay_[0-9a-f]{12}$')][string]$Schema,
    [switch]$AfterRestart
)
$ErrorActionPreference = 'Stop'
$gameAssembly = [Reflection.Assembly]::LoadFrom($Game)
$provider = [Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $Game) 'MySql.Data.dll'))
$connectionType = $provider.GetType('MySql.Data.MySqlClient.MySqlConnection', $true)
$store = $gameAssembly.GetType('Albetros.Game.LegacyClanChat', $true)
$packets = $gameAssembly.GetType('Albetros.Game.LegacyFamilyPackets', $true)
$handler = $gameAssembly.GetType('Albetros.Game.PacketHandler', $true)
$staticFlags = [Reflection.BindingFlags]'Static, NonPublic'
$fieldFlags = [Reflection.BindingFlags]'Instance, NonPublic'
$connection = "Server=localhost;Protocol=pipe;Pipe Name=$Pipe;Database=$Schema;Uid=root;SslMode=Disabled;Pooling=false;"
$ready = [Func[bool]]{ $true }
$script:checks = 0
function Check([bool]$Value, [string]$Label) {
    if (!$Value) { throw $Label }
    $script:checks++
    "PASS $Label"
}
function Scalar([string]$Query) {
    $db = [Activator]::CreateInstance($connectionType, [object[]]@($connection))
    try {
        $db.Open()
        $command = $db.CreateCommand()
        try {
            $command.CommandText = $Query
            $command.ExecuteScalar()
        } finally { $command.Dispose() }
    } finally { $db.Dispose() }
}
function Invoke-Family([string]$Name, [object[]]$CallArguments) {
    $store.GetMethod($Name, $staticFlags).Invoke($null, [object[]](@($connection) + $CallArguments))
}
function Create([uint32]$Uid, [string]$Name, [uint32]$Silver, [Func[bool]]$Guard = $ready) {
    (Invoke-Family 'CreateFamily' @($Uid, $Name, $Silver, $Guard)).ToString()
}
function FamilyId([uint32]$Uid) {
    $row = Invoke-Family 'FamilyFor' @($Uid)
    if ($row) { $row.GetType().GetField('Family', $fieldFlags).GetValue($row) } else { [uint32]0 }
}
function Join([uint32]$Family, [uint32]$Leader, [uint32]$Member) {
    (Invoke-Family 'JoinFamily' @($Family, $Leader, $Member, $ready)).ToString()
}
function Remove([uint32]$Family, [uint32]$Actor, $Name) {
    $params = [object[]]@($connection, $Family, $Actor, $Name, $ready, $null)
    $result = $store.GetMethod('RemoveFamilyMember', $staticFlags).Invoke($null, $params)
    [pscustomobject]@{ Status = $result.ToString(); Removed = $params[5] }
}
function Dissolve([uint32]$Family, [uint32]$Leader) {
    (Invoke-Family 'DissolveFamily' @($Family, $Leader, $ready, $null)).ToString()
}

if ($AfterRestart) {
    Check ((Scalar "SELECT del_flag FROM cq_family WHERE name='FixtureClanA'") -eq 1) 'dissolution flag persists across restart'
    Check ((FamilyId 101) -eq 0 -and (FamilyId 104) -gt 0 -and (FamilyId 106) -eq (FamilyId 104)) 'membership changes survive restart'
    Check ((Scalar 'SELECT Money FROM characters WHERE UID=101') -eq 500000) 'founding silver remains settled after restart'
    "FAMILY RESTART TOTAL $script:checks PASS"
} else {
    Check ((Create 105 'LowLevel' 900000) -eq 'Rejected') 'founding enforces database level'
    Check ((Create 101 'Invalid Name' 1000000) -eq 'Rejected') 'founding applies verified name constraints'
    Check ((Create 101 'FixtureClanA' 499999) -eq 'Rejected') 'founding rejects insufficient silver'
    $script:guardCalls = 0
    $guard = [Func[bool]]{ $script:guardCalls++; $script:guardCalls -lt 3 }
    Check ((Create 101 'AbortClan' 1000000 $guard) -eq 'Rejected' -and $script:guardCalls -eq 3) 'session loss aborts a prepared founding'
    Check ((Scalar "SELECT COUNT(*) FROM cq_family WHERE name='AbortClan'") -eq 0 -and
        (Scalar 'SELECT Money FROM characters WHERE UID=101') -eq 1000000 -and (FamilyId 101) -eq 0) 'rollback restores family, membership, and currency state'
    Check ((Create 101 'FixtureClanA' 1000000) -eq 'Committed' -and (Create 104 'FixtureClanB' 1000000) -eq 'Committed') 'two founders commit separate families'
    $a = FamilyId 101
    $b = FamilyId 104
    Check ($a -gt 0 -and $b -gt 0 -and $a -ne $b) 'membership ownership resolves distinct family IDs'
    Check ((Scalar 'SELECT Money FROM characters WHERE UID=101') -eq 500000 -and
        (Scalar 'SELECT money FROM cq_family_attr WHERE id=101') -eq 250000 -and
        (Scalar "SELECT money FROM cq_family WHERE id=$a") -eq 250000 -and
        (Scalar 'SELECT `rank` FROM cq_family_attr WHERE id=101') -eq 100) 'founder fee, donation, and leader role settle in one transaction'
    Check ((Create 106 'FixtureClanA' 1000000) -eq 'Rejected' -and (FamilyId 106) -eq 0) 'duplicate clan name cannot charge another founder'
    Check ((Join $a 104 102) -eq 'Rejected' -and (Join $a 101 105) -eq 'Rejected') 'joining requires original level and current leader authority'
    Check ((Join $a 101 102) -eq 'Committed' -and (FamilyId 102) -eq $a -and (FamilyId 103) -eq $a -and
        (Scalar 'SELECT `rank` FROM cq_family_attr WHERE id=103') -eq 11) 'core member and verified spouse join atomically'
    Check ((Join $b 104 102) -eq 'Rejected' -and (FamilyId 102) -eq $a) 'one character cannot join two clans'
    Check (((Invoke-Family 'Lookup' @([uint32]102)) -join ',') -eq '101,102,103') 'Clan chat ACL resolves only current family members'
    Check ((Dissolve $a 101) -eq 'Rejected') 'dissolution rejects another core member'
    Check ((Remove $a 103 $null).Status -eq 'Rejected' -and (Remove $a 101 $null).Status -eq 'Rejected') 'spouse and leader cannot leave through member quit'
    Check ((Remove $a 102 'FixtureOne').Status -eq 'Rejected') 'non-leader cannot remove anyone'
    $kicked = Remove $a 101 'FixtureTwo'
    Check ($kicked.Status -eq 'Committed' -and ($kicked.Removed -join ',') -eq '102,103' -and (FamilyId 103) -eq 0) 'leader kick removes core member and spouse together'
    Check ((Join $a 101 102) -eq 'Committed' -and (Remove $a 102 $null).Status -eq 'Committed') 'member can rejoin with authority and then leave'
    Check ((FamilyId 102) -eq 0 -and (FamilyId 103) -eq 0) 'leave revokes both memberships'

    $barrier = [Threading.Barrier]::new(2)
    $pool = [runspacefactory]::CreateRunspacePool(1, 2)
    $pool.Open()
    $workers = @()
    $workerScript = @'
param($assemblyPath,$conn,$family,$leader,$barrier)
$ErrorActionPreference='Stop'
$asm = [Reflection.Assembly]::LoadFrom($assemblyPath)
$type = $asm.GetType('Albetros.Game.LegacyClanChat',$true)
$member = $type.GetMethod('JoinFamily',[Reflection.BindingFlags]'Static, NonPublic')
if (!$barrier.SignalAndWait(10000)) { throw 'Concurrent fixture barrier timeout.' }
$permit = [Func[bool]]{ $true }
$args2 = [object[]]@($conn,[uint32]$family,[uint32]$leader,[uint32]106,$permit)
$member.Invoke($null,$args2).ToString()
'@
    try {
        foreach ($inputPair in @(@($a, 101), @($b, 104))) {
            $worker = [powershell]::Create()
            $worker.RunspacePool = $pool
            $null = $worker.AddScript($workerScript).AddArgument($Game).AddArgument($connection).AddArgument($inputPair[0]).AddArgument($inputPair[1]).AddArgument($barrier)
            $workers += [pscustomobject]@{ Worker = $worker; Task = $worker.BeginInvoke() }
        }
        $results = @($workers | ForEach-Object { $_.Worker.EndInvoke($_.Task) })
        Check (($results -eq 'Committed').Count -eq 1 -and (Scalar 'SELECT COUNT(*) FROM cq_family_attr WHERE id=106') -eq 1) 'concurrent joins settle at most one family for the applicant'
    } finally {
        foreach ($worker in $workers) { $worker.Worker.Dispose() }
        $pool.Dispose()
        $barrier.Dispose()
    }

    if ((FamilyId 106) -eq $a) {
        Check ((Remove $a 106 $null).Status -eq 'Committed' -and (Join $b 104 106) -eq 'Committed') 'race winner can leave and accept a later invitation'
    }
    for ($uid = 110; $uid -lt 115; $uid++) {
        if ((Join $a 101 $uid) -ne 'Committed') { throw 'Filling the verified clan capacity failed.' }
    }
    Check ((Join $a 101 115) -eq 'Rejected') 'seventh core member is rejected'
    for ($uid = 110; $uid -lt 115; $uid++) {
        if ((Remove $a $uid $null).Status -ne 'Committed') { throw 'Fixture member leave failed.' }
    }
    Check ((Dissolve $a 101) -eq 'Committed' -and (FamilyId 101) -eq 0 -and (FamilyId 104) -eq $b) 'leader dissolves only their own empty clan'
    Check ((Join $a 101 105) -eq 'Rejected') 'deleted clan rejects replayed acceptance'
    "FAMILY GAMEPLAY TOTAL $script:checks PASS"
    exit
}

$script:checks = 0
$decode = $packets.GetMethod('TryRead', $staticFlags)
foreach ($action in @(1,4,9,10,11,12,22,23)) {
    $frame = [byte[]]::new(88)
    [BitConverter]::GetBytes([uint16]80).CopyTo($frame,0)
    [BitConverter]::GetBytes([uint16]1312).CopyTo($frame,2)
    [BitConverter]::GetBytes([uint32]$action).CopyTo($frame,4)
    [BitConverter]::GetBytes([uint32]102).CopyTo($frame,8)
    [Text.Encoding]::ASCII.GetBytes('FixtureTwo').CopyTo($frame,18)
    if (!$decode.Invoke($null, [object[]]@($frame, $null))) { throw "Verified 1312 subaction $action failed to decode." }
}
Check $true 'all eight qualified 1312 request actions decode'
[BitConverter]::GetBytes([uint32]21).CopyTo($frame,4)
Check (!$decode.Invoke($null, [object[]]@($frame, $null))) 'unqualified transfer remains disabled'
Check (!$decode.Invoke($null, [object[]]@([byte[]]$frame[0..10], $null))) 'bounded Family decoder rejects incomplete frames'
$dialog = $handler.GetMethod('TryReadFamilyDialogAnswer', $staticFlags)
$answer = [byte[]]::new(27)
[BitConverter]::GetBytes([uint16]19).CopyTo($answer,0)
[BitConverter]::GetBytes([uint16]2032).CopyTo($answer,2)
$answer[10]=1; $answer[11]=101; $answer[12]=1; $answer[13]=2; $answer[14]=65; $answer[15]=66
$args3 = [object[]]@($answer, [byte]0, '')
Check ($dialog.Invoke($null, $args3) -and $args3[2] -eq 'AB') 'legacy ClanOfficer edit answer decodes bounded ASCII'
$answer[13]=16
Check (!$dialog.Invoke($null, [object[]]@($answer, [byte]0, ''))) 'legacy ClanOfficer rejects oversized edit'

"FAMILY CODEC TOTAL $script:checks PASS"
