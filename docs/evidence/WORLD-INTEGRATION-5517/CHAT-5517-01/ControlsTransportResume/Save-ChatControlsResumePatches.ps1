$ErrorActionPreference='Stop'
$b=$PSScriptRoot
function New-ChatDiff($old,$new,$rel){
 $d=@(& git -c core.autocrlf=false diff --no-index --ignore-cr-at-eol -- $old $new 2>$null)
 if($LASTEXITCODE -ne 1){throw "diff failure $rel"}
 $d[0]="diff --git a/$rel b/$rel"
 for($i=1;$i -lt $d.Length;$i++){
 if($d[$i] -like '--- *' -and $d[$i] -ne '--- /dev/null'){$d[$i]="--- a/$rel"}
 if($d[$i] -like '+++ *'){$d[$i]="+++ b/$rel"}
 }
 return $d
}
$client=@()
foreach($rel in @('src/OpenConquer.Client/World/WorldServicesView.cs','src/OpenConquer.Client/World/ClientWorld.cs','src/OpenConquer.Client/UI/Hud/Rendering/ChatHudLayout.cs','src/OpenConquer.Client/UI/Hud/Rendering/MainHudChatArtwork.cs')){
 $client+=New-ChatDiff (Join-Path "$b\ChatControlsResumeBackup" (Split-Path $rel -Leaf)) (Join-Path "$b\Source" $rel) $rel
}
$server=@()
foreach($f in @('Player.cs','PacketHandler.cs')){
 $server+=New-ChatDiff "$b\ChatCompleteServer\$f" "$b\ChatControlsResumeServer\$f" $f
}
$enc=New-Object Text.UTF8Encoding($false)
[IO.File]::WriteAllLines("$b\ChatControlsResumeClient.patch",$client,$enc)
[IO.File]::WriteAllLines("$b\ChatControlsResumeServer.patch",$server,$enc)
& git -C "$b\Source" apply --reverse --check --ignore-space-change "$b\ChatControlsResumeClient.patch"
if($LASTEXITCODE -ne 0){throw 'client reverse check failed'}
& git -C "$b\ChatControlsResumeServer" apply --reverse --check --ignore-space-change "$b\ChatControlsResumeServer.patch"
if($LASTEXITCODE -ne 0){throw 'server reverse check failed'}
'CLIENT_AND_SERVER_PATCH_REVERSE_CHECK PASS'
