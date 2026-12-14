param([switch]$Run)
$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$r=Split-Path $w
$c="$r\Candidate-Integrated5517-20261214B"
$ref="$r\NpcHudFullCorrection-20261212"
$prev="$r\Candidate-NpcHudMonsterVitals5517"
$receipt=Get-Content "$ref\CandidateReceipt.json" -Raw|ConvertFrom-Json
$enc=[Text.UTF8Encoding]::new($false)
function Pin($p,$hash){if((Get-FileHash -LiteralPath $p).Hash -ne $hash){throw "Pin mismatch $p"}}
function PinReplace($s,$before,$after){
 if([regex]::Matches($s,[regex]::Escape($before)).Count -ne 1){throw "Missing unique previous pin $before"}
 $s.Replace($before,$after)
}
foreach($pin in $receipt.Client.psobject.Properties){Pin "$prev\$($pin.Name)" $pin.Value}
if (!(Test-Path $c)){
 & robocopy.exe $prev $c /E /COPY:DAT /R:1 /W:1 /NFL /NDL /NJH /NJS /NP|Out-Null
 if($LASTEXITCODE -ge 8){throw "Stage copy failed"}
}
if(Get-Process -Name OpenConquer.Client -ErrorAction SilentlyContinue |Where-Object {$_.Path -eq "$c\OpenConquer.Client.exe"}){throw 'Candidate already active'}
$start=[IO.File]::ReadAllText("$w\Before\Start-NpcHudMonsterVitalsSandbox.ps1").Replace("'NpcHudFullCorrection-20261212'","'Integrated5517-20261214B'")
$key='$clientPins = [ordered]@{'
$start=PinReplace $start $key ($key+[Environment]::NewLine+"    'OpenConquer.Platform.dll'='$($receipt.Client.'OpenConquer.Platform.dll')'")
foreach($module in 'OpenConquer.Client','OpenConquer.Networking','OpenConquer.Platform','OpenConquer.Rendering'){
 foreach($ext in 'dll','pdb'){
  $name="$module.$ext";$p="$r\Source\src\$module\bin\Release\net10.0\$name"
  Copy-Item $p "$c\$name" -Force
  Copy-Item $p "$w\Input\GraphicalRuntime\$name" -Force
  if($ext -eq 'dll'){
   $hash=(Get-FileHash -LiteralPath $p).Hash
   $start=PinReplace $start $receipt.Client.$name $hash
   $receipt.Client.$name=$hash
  }
 }
}
foreach($pin in $receipt.Client.psobject.Properties){Pin "$c\$($pin.Name)" $pin.Value}
$env:DOTNET_CLI_HOME="$r\..\dotnet-home"
& "$r\..\dotnet\dotnet.exe" build "$w\ProbeProject\VisualProbe.csproj" -c Release --nologo *> "$w\ProbeBuild.log"
$code=$LASTEXITCODE;Get-Content "$w\ProbeBuild.log" -Tail 19;if($code){exit $code}
$probe="$w\ProbeProject\bin\Release\net10.0\OpenConquer.Client.Tests.dll"
$probeHash=(Get-FileHash $probe).Hash
$start=PinReplace $start $receipt.Probe $probeHash
$receipt.Probe=$probeHash
foreach($d in 'GraphicalRuntime','GraphicalProbe'){Copy-Item $probe "$w\Input\$d\OpenConquer.Client.Tests.dll" -Force}
$guest=[IO.File]::ReadAllText("$w\Input\ChatSandboxGuest.ps1")
foreach($name in 'Game','Launcher'){
 $file=if($name -eq 'Game'){'Albetros.Game.exe'}else{'StartAlbetros.Loopback5517.exe'}
 $p="$w\Server\$file";$hash=(Get-FileHash $p).Hash
 Copy-Item $p "$w\Input\ServerCorrection\$file" -Force
 $guest=PinReplace $guest $receipt.$name $hash
 $receipt.$name=$hash
}
$start=$start.Replace('C:\ChatInput\ChatSandboxGuest.ps1','C:\ChatInput\IntegratedGuest.ps1')
[IO.File]::WriteAllText("$w\Input\IntegratedGuest.ps1",$guest,$enc)
[IO.File]::WriteAllText("$r\Start-IntegratedServices5517Sandbox.ps1",$start,$enc)
foreach($p in "$r\Start-IntegratedServices5517Sandbox.ps1","$w\Input\IntegratedGuest.ps1"){$tok=$null;$err=$null;$null=[Management.Automation.Language.Parser]::ParseFile($p,[ref]$tok,[ref]$err);if($err){throw "Parser failed $p $err"}}
$receipt.Candidate=$c
$receipt.Scope='Internal integrated 5517 candidate. No host authorization or acceptance implied.'
$receipt|ConvertTo-Json -Depth 5|Set-Content "$w\CandidateReceipt.json" -Encoding UTF8
"STAGE_PASS game=$($receipt.Game) client=$($receipt.Client.'OpenConquer.Client.dll') launcher=$($receipt.Launcher) probe=$probeHash"
if($Run){& "$r\Start-IntegratedServices5517Sandbox.ps1"}
