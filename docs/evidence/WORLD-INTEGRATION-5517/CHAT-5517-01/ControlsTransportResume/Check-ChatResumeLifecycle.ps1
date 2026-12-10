param([string]$FixtureConnection='')
$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFrom('D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-CHAT-CONTROLS-RESUME\Albetros.Game\bin\Debug\Albetros.Game.exe')
$flags=[Reflection.BindingFlags]'Static, NonPublic'
$handler=$asm.GetType('Albetros.Game.PacketHandler',$true)
$decode=$handler.GetMethod('TryDecodeLegacyChat',$flags)
$permission=$handler.GetMethod('IsLegacyServiceRecipient',$flags)
$permissionType=$permission.GetParameters()[0].ParameterType
$script:n=0
function Check([bool]$ok,[string]$label){if(!$ok){throw $label};$script:n++;Write-Output "PASS $label"}
function Make-Chat([uint32]$channel,[string]$sender,[string]$recipient,[string]$words){
    $values=@($sender,$recipient,'',$words)
    $body=32
    foreach($v in $values){$body+=$v.Length}
    $a=New-Object byte[] ($body+8)
    [BitConverter]::GetBytes([uint16]$body).CopyTo($a,0)
    [BitConverter]::GetBytes([uint16]1004).CopyTo($a,2)
    [BitConverter]::GetBytes($channel).CopyTo($a,8)
    $a[24]=4;$pos=25
    foreach($v in $values){$a[$pos++]=[byte]$v.Length;[Text.Encoding]::ASCII.GetBytes($v).CopyTo($a,$pos);$pos+=$v.Length}
    [Text.Encoding]::ASCII.GetBytes('TQServer').CopyTo($a,$body)
    return ,$a
}
foreach($channel in @(2000,2001,2003,2004,2006,2009,2021,2014)){
    $f=Make-Chat $channel 'Spoof' 'Target' 'Hello'
    $args2=[object[]]@([byte[]]$f[0..($f.Length-1)],'Actual',$null)
    Check ($decode.Invoke($null,$args2)) "channel $channel decodes"
    Check ($args2[2].Speaker -eq 'Actual') "channel $channel sender is authoritative"
    $want=if($channel -eq 2001){'Target'}else{'ALLUSERS'}
    Check ($args2[2].Hearer -eq $want) "channel $channel recipient normalized"
}
$f=Make-Chat 2005 'Spoof' 'Target' 'Fake system'
Check (!$decode.Invoke($null,[object[]]@([byte[]]$f[0..($f.Length-1)],'Actual',$null))) 'player System spoof rejected'
$f=Make-Chat 2000 'Spoof' 'Target' 'Hello';$f[25]=250
Check (!$decode.Invoke($null,[object[]]@([byte[]]$f[0..($f.Length-1)],'Actual',$null))) 'truncated string rejected'
$f=Make-Chat 2000 'Spoof' 'Target' 'Hello';$f[$f.Length-9]=1
Check (!$decode.Invoke($null,[object[]]@([byte[]]$f[0..($f.Length-1)],'Actual',$null))) 'bad padding rejected'
$f=Make-Chat 2000 'Spoof' 'Target' ' '
Check (!$decode.Invoke($null,[object[]]@([byte[]]$f[0..($f.Length-1)],'Actual',$null))) 'empty whitespace rejected'
foreach($value in @(0,1,2,3,4,5,255)){
    Check ($permission.Invoke($null,[object[]]@([Enum]::ToObject($permissionType,[uint32]$value))) -eq ($value -eq 5)) "service permission $value exact"
}
$teamType=$asm.GetType('Albetros.Game.TeamClass',$true)
$playerType=$asm.GetType('Albetros.Game.Player',$true)
$leader=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($playerType)
$member=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($playerType)
$outsider=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($playerType)
$leader.UID=1;$member.UID=2;$outsider.UID=3
$team=[Activator]::CreateInstance($teamType);$team.Leader=$leader;$team.Members.Add($member);$leader.Team=$team;$member.Team=$team
$snapshot=$teamType.GetMethod('Snapshot',[Reflection.BindingFlags]'Instance,NonPublic')
$detach=$teamType.GetMethod('Detach',[Reflection.BindingFlags]'Instance,NonPublic')
Check (@($snapshot.Invoke($team,[object[]]@($member))).Count -eq 2) 'member snapshot includes leader exactly once'
Check (@($snapshot.Invoke($team,[object[]]@($outsider))).Count -eq 0) 'outsider snapshot empty'
$null=$detach.Invoke($team,[object[]]@($member))
Check ($null -eq $member.Team -and $team.Members.Count -eq 0 -and $leader.Team -eq $team) 'member logout detaches without dismissing leader'
$member.Team=$team;$team.Members.Add($member)
$field=$playerType.GetField('ActiveStat1')
$generic=$field.FieldType.GetGenericArguments()
$core=$field.FieldType.Assembly
$dictType=@($core.GetTypes() | Where-Object { $_.Name -eq 'ThreadSafeDictionary`2' })[0]
$field.SetValue($leader,[Activator]::CreateInstance($dictType.MakeGenericType($generic)))
$null=$detach.Invoke($team,[object[]]@($leader))
Check ($null -eq $leader.Team -and $null -eq $member.Team -and $team.Members.Count -eq 0) 'leader logout dismisses membership'
if($FixtureConnection){
    $clan=$asm.GetType('Albetros.Game.LegacyClanChat',$true)
    $lookup=$clan.GetMethod('Lookup',$flags);$store=$clan.GetMethod('StoreService',$flags)
    $members=@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]101)))
    Check (($members -join ',') -eq '101,102') 'actual MySQL clan member isolation'
    Check (@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]103))).Count -eq 1) 'other clan separate'
    Check (@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]104))).Count -eq 0) 'no clan returns empty'
    Check (@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]105))).Count -eq 0) 'deleted clan returns empty'
    Check ($store.Invoke($null,[object[]]@($FixtureConnection,'Fixture',"Service ' quote test"))) 'parameterized service persistence'
    Check (!$store.Invoke($null,[object[]]@($FixtureConnection,'Fixture',' '))) 'blank service not persisted'
    # Direct database mutations are fixture setup, not a production Clan lifecycle API.
    $driver=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $asm.Location -Parent) 'MySql.Data.dll'))
    $connection=[Activator]::CreateInstance($driver.GetType('MySql.Data.MySqlClient.MySqlConnection'),[object[]]@($FixtureConnection))
    $connection.Open()
    try {
        function Change-FixtureMembership([string]$statement) {
            $cmd=$connection.CreateCommand()
            try { $cmd.CommandText=$statement; [void]$cmd.ExecuteNonQuery() } finally { $cmd.Dispose() }
        }
        Change-FixtureMembership 'UPDATE cq_family_attr SET family_id=2 WHERE id=102'
        Check ((@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]101))) -join ',') -eq '101') 'clan move immediately revokes old audience'
        Check ((@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]102))) -join ',') -eq '102,103') 'clan move resolves new audience'
        Change-FixtureMembership 'DELETE FROM cq_family_attr WHERE id=102'
        Check (@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]102))).Count -eq 0) 'clan leave removes audience'
        Change-FixtureMembership 'INSERT INTO cq_family_attr (id,family_id,rank) VALUES (102,1,10)'.Replace(',rank)',',`rank`)')
        Check ((@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]101))) -join ',') -eq '101,102') 'clan rejoin resolves membership'
        Change-FixtureMembership 'UPDATE cq_family SET del_flag=1 WHERE id=1'
        Check (@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]101))).Count -eq 0) 'dissolved clan revokes audience'
        Change-FixtureMembership 'UPDATE cq_family SET del_flag=0 WHERE id=1'
        Check ((@($lookup.Invoke($null,[object[]]@($FixtureConnection,[uint32]101))) -join ',') -eq '101,102') 'restored fixture clan resolves audience'
    } finally { $connection.Dispose() }

}
Write-Output "SERVER TOTAL $script:n PASS"
