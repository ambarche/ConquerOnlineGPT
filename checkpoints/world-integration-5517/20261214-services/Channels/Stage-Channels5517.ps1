param([switch]$Run)
$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$base=Split-Path $w
function Pin($path,$expected){ if((Get-FileHash -LiteralPath $path).Hash -ne $expected){throw "Pin mismatch $path"} }
function ReplaceOnce($s,$before,$after){
 if([regex]::Matches($s,[regex]::Escape($before)).Count -ne 1){throw "Missing unique pin $before"}
 $s.Replace($before,$after)
}
$parent="$w\Before\CandidateReceipt-E.json"
Pin $parent '4D8CF8652F6AA6BD04A16221922A59F4AA0559510C51270C50E25439741E2064'
$q=Get-Content $parent -Raw|ConvertFrom-Json
if($q.Candidate -ne "$base\Candidate-Integrated5517-20261214E"){throw 'Different candidate'}
foreach($f in $q.Client.PSObject.Properties) {
 Pin "$($q.Candidate)\$($f.Name)" $f.Value
 Pin "$w\Input\GraphicalRuntime\$($f.Name)" $f.Value
}
foreach($dir in 'Server','Input\ServerCorrection'){
 Pin "$w\$dir\Albetros.Game.exe" $q.Game
 Pin "$w\$dir\StartAlbetros.Loopback5517.exe" $q.Launcher
}
foreach($f in $q.NpcScriptHashes.PSObject.Properties){Pin "$w\Input\ServerCorrection\$($f.Name)" $f.Value}
Pin "$w\ProbeProject\VisualProbe.csproj" 'EA4535B4609FDA3B1198F72A72BF7C9A5AD4A870A08B69DDB2D8685E1A69B51C'
Pin "$w\ProbeProject\ChannelParticipants.cs" 'CD0036635A0158DE19398419CA6415A03914475D8B4F45B2D4FAB27946978163'
Pin "$w\Before\Start-IntegratedText5517Sandbox.ps1" '03F3E11F75F41D79F05EF0FE3174B6C20DD4FEEACD54435351CE8C7E3995967D'
"UNCHANGED_CLIENT_GAME_LAUNCHER_PASS $($q.Candidate)"
$env:DOTNET_CLI_HOME="$base\..\dotnet-home"
& "$base\..\dotnet\dotnet.exe" build "$w\ProbeProject\VisualProbe.csproj" -c Release --nologo *> "$w\ProbeBuild.log"
$code=$LASTEXITCODE;Get-Content "$w\ProbeBuild.log" -Tail 16;if($code){exit $code}
$probe="$w\ProbeProject\bin\Release\net10.0\OpenConquer.Client.Tests.dll"
$probeHash=(Get-FileHash $probe).Hash
$start=[IO.File]::ReadAllText("$w\Before\Start-IntegratedText5517Sandbox.ps1")
$start=ReplaceOnce $start "'Integrated5517-20261214E'" "'Integrated5517-20261214F'"
$start=ReplaceOnce $start $q.Probe $probeHash
$q.Probe=$probeHash
foreach($dir in 'GraphicalRuntime','GraphicalProbe'){
 Copy-Item $probe "$w\Input\$dir\OpenConquer.Client.Tests.dll" -Force
 Pin "$w\Input\$dir\OpenConquer.Client.Tests.dll" $probeHash
}
$guest=[IO.File]::ReadAllText("$w\Input\ChatSandboxGuest.ps1")
$old=Get-Content "$base\NpcHudFullCorrection-20261212\CandidateReceipt.json" -Raw|ConvertFrom-Json
foreach($n in 'Game','Launcher'){$guest=ReplaceOnce $guest $old.$n $q.$n}
$enc=[Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText("$w\Input\IntegratedGuest.ps1",$guest,$enc)
[IO.File]::WriteAllText("$base\Start-IntegratedChannels5517Sandbox.ps1",$start,$enc)
foreach($p in "$base\Start-IntegratedChannels5517Sandbox.ps1","$w\Input\IntegratedGuest.ps1"){
 $tok=$null;$err=$null;$null=[Management.Automation.Language.Parser]::ParseFile($p,[ref]$tok,[ref]$err);if($err){throw "Parser failed $p $err"}
}
$q.Scope='Eight-channel graphical verification only. Original candidate E unchanged. No host authorization.'
$q|ConvertTo-Json -Depth 5|Set-Content "$w\CandidateReceipt.json" -Encoding UTF8
"STAGE_PASS game=$($q.Game) client=$($q.Client.'OpenConquer.Client.dll') launcher=$($q.Launcher) probe=$probeHash"
if($Run){& "$base\Start-IntegratedChannels5517Sandbox.ps1"}
