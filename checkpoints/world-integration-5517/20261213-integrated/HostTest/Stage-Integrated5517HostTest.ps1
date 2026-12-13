$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$w="$r\Integrated5517-20261213"
$old="$r\JumpAuthority-20261211\Runtime"
$dest="$w\HostRuntime-Integrated5517"
$c="$r\Candidate-Integrated5517-20261213"
$run='Run-20261213-005730-348'
$log="$w\$run\SandboxRun.log"
$enc=[Text.UTF8Encoding]::new($false)
function Pin($p,$h){if((Get-FileHash -LiteralPath $p).Hash -ne $h){throw "Pin mismatch: $p"}}
function Read($p){[IO.File]::ReadAllText($p).Replace([string][char]13,'')}
$receipt=Get-Content "$w\CandidateReceipt.json" -Raw|ConvertFrom-Json
if($receipt.Candidate -ne $c -or $receipt.Game -ne '32949B46B986DCA385CEF77C15A1D68A608E5314B4A3A6DDDF8FCE546AA8C362' -or $receipt.Client.'OpenConquer.Client.dll' -ne 'F5582588FB1B34F83F38988162AB1198D7B313C91E59C1D25C8AAACD136A4EBE'){throw 'Unexpected receipt'}
Pin $log 'CCCDF286D122544CEE4FEDCE18ED693A575A27C7F0383B2FFC028A0169437080'
$l=Read $log
foreach($s in 'NPC VISUAL GRAPHICAL TOTAL 68 PASS','NPC VISUAL GRAPHICAL TOTAL 28 PASS','SANDBOX_EXIT=0','PASS corrected guest server and script input pins'){if(!$l.Contains($s)){throw "Missing evidence: $s"}}
if($l.Contains('SANDBOX_EXIT=1')){throw 'Failed sandbox'}
$start=Read "$r\Start-Integrated5517Sandbox.ps1"
$guest=Read "$w\Input\IntegratedGuest.ps1"
foreach($f in $receipt.Client.PSObject.Properties){
 Pin "$c\$($f.Name)" $f.Value
 Pin "$w\Input\GraphicalRuntime\$($f.Name)" $f.Value
}
foreach($f in 'OpenConquer.Client.dll','OpenConquer.Platform.dll','OpenConquer.Networking.dll','OpenConquer.Rendering.dll'){if(!$start.Contains($receipt.Client.$f)){throw "Sandbox launch pin missing: $f"}}
Pin "$w\Input\GraphicalRuntime\OpenConquer.Client.Tests.dll" $receipt.Probe
if(!$start.Contains($receipt.Probe)){throw 'Sandbox probe pin missing'}
foreach($pair in @(@{Name='Albetros.Game.exe';Hash=$receipt.Game},@{Name='StartAlbetros.Loopback5517.exe';Hash=$receipt.Launcher})){
 Pin "$w\Server\$($pair.Name)" $pair.Hash
 Pin "$w\Input\ServerCorrection\$($pair.Name)" $pair.Hash
 if(!$guest.Contains($pair.Hash)){throw 'Guest server pin missing'}
}
foreach($f in $receipt.NpcScriptHashes.PSObject.Properties){Pin "$w\Input\ServerCorrection\$($f.Name)" $f.Value;if(!$guest.Contains($f.Value)){throw 'Guest NPC pin missing'}}
Pin "$old\StartAlbetros.Loopback5517.exe" '7184B51F54776D8544365DDC8363C30090110EC2F3E7B6970CAB8BA978EE368E'
Pin "$old\Albetros.Game\bin\Debug\Albetros.Game.exe" '4D8C346D387134DBA34D93D3FF2FB0B7F50E130851ECEA4EBA88E7D17BDFC624'
$login='46DA7F8C77CC34FC567BCBDAC8F1E141046D6A508DD101C28E91D78611E37D2E'
Pin "$old\Albetros.Login\bin\Debug\Albetros.Login.exe" $login
if(Test-Path $dest){throw 'Host runtime already staged; inspect first'}
& robocopy.exe $old $dest /E /COPY:DAT /R:1 /W:1 /NFL /NDL /NJH /NJS /NP /XF launch-loopback5517.log IsolatedRuntimeReceipt.json Albetros.Game.pdb | Out-Null
if($LASTEXITCODE -ge 8){throw 'Host staging copy failed'}
foreach($role in 'Game','Login'){Copy-Item "$w\Server\Albetros.Game.exe" "$dest\Albetros.$role\bin\Debug\Albetros.Game.exe" -Force;Pin "$dest\Albetros.$role\bin\Debug\Albetros.Game.exe" $receipt.Game}
Copy-Item "$w\Server\StartAlbetros.Loopback5517.exe" "$dest\StartAlbetros.Loopback5517.exe" -Force
foreach($f in $receipt.NpcScriptHashes.PSObject.Properties){Copy-Item "$w\Input\ServerCorrection\$($f.Name)" "$dest\Albetros.Game\bin\Debug\NPCs\$($f.Name)" -Force;Pin "$dest\Albetros.Game\bin\Debug\NPCs\$($f.Name)" $f.Value}
Pin "$dest\Albetros.Login\bin\Debug\Albetros.Login.exe" $login
& "$dest\StartAlbetros.Loopback5517.exe" --loopback-check
if($LASTEXITCODE -ne 0){throw 'Owner preflight failed'}
# Separate receipt: bounded owner-directed live diagnostic only; do not promote full-package qualification.
$receipt|Add-Member -NotePropertyName BoundedSandboxEvidence -NotePropertyValue $true
$receipt.SandboxRun=$run
$receipt.SandboxLogHash=(Get-FileHash $log).Hash
$receipt.HostRuntime=$dest
$receipt.Scope='Owner-requested bounded live test; full package SandboxQualified=false and HostAccepted=false retained.'
$receipt|ConvertTo-Json -Depth 5|Set-Content "$w\HostTestReceipt.json" -Encoding UTF8
$q=[ordered]@{SandboxExit=0;GraphicalPass=96;Run=$run;SandboxLogHash=$receipt.SandboxLogHash;ClientSha256=$receipt.Client.'OpenConquer.Client.dll';RenderingSha256=$receipt.Client.'OpenConquer.Rendering.dll';NetworkingSha256=$receipt.Client.'OpenConquer.Networking.dll';GameSha256=$receipt.Game;LauncherSha256=$receipt.Launcher;LoginSha256=$login;HostAccepted=$false;Scope=$receipt.Scope}
$q|ConvertTo-Json|Set-Content "$w\HostTestQualification.json" -Encoding UTF8
$server=Read "$r\Start-NpcHudCityGateServer.ps1"
$server=$server.Replace('NpcHudCorrection-20261212\HostRuntime-CityGate5517','Integrated5517-20261213\HostRuntime-Integrated5517').Replace('NpcHudCorrection-20261212\CityGateCandidateReceipt.json','Integrated5517-20261213\HostTestReceipt.json').Replace('$correction.SandboxQualified','$correction.BoundedSandboxEvidence').Replace('5A50EBDB463D6EF56D0B418ECDD6BC5E83AA70530215BC0BE3169362421FBA95',$receipt.Launcher).Replace('46A69FFE6F0C905768D7A0811597288DA17FA05E49CFB134972A5325DF9E6C42',$receipt.Game).Replace('Start-NpcHudCityGate5517.ps1','Start-Integrated5517HostTest.ps1')
[IO.File]::WriteAllText("$r\Start-Integrated5517HostServer.ps1",$server,$enc)
$client=Read "$r\Start-NpcHudCityGate5517.ps1"
$client=$client.Replace('Candidate-NpcHudCorrection5517-CityGate','Candidate-Integrated5517-20261213').Replace('07177C53DDA2EB00F601A6E45CC39262C24E2873A36780AC96010855CF4500E3',$q.ClientSha256).Replace('9C0C191048637140EBBC29BE70AD937AEF181E5856F3281B5765DE4AE2F837B0',$q.NetworkingSha256).Replace('91F6D3FF5E305EFFFA7FACA0B2967CECECCB479D5E0DB8D2B0CDC0E9016DE6FC',$receipt.Client.'OpenConquer.Platform.dll').Replace('NpcHudCorrection-20261212\Qualification-CityGate.json','Integrated5517-20261213\HostTestQualification.json').Replace('NpcHudCorrection-20261212\HostRuntime-CityGate5517','Integrated5517-20261213\HostRuntime-Integrated5517').Replace("'NpcHudCorrection-20261212\' +", "'Integrated5517-20261213\' +").Replace('$q.GraphicalPass -ne 32','$q.GraphicalPass -ne 96').Replace('Start-NpcHudCityGateServer.ps1','Start-Integrated5517HostServer.ps1').Replace('CITYGATE_HOST_PREFLIGHT_PASS','INTEGRATED5517_HOST_PREFLIGHT_PASS').Replace('City gate graphical test count mismatch.','Integrated graphical test count mismatch.')
[IO.File]::WriteAllText("$r\Start-Integrated5517HostTest.ps1",$client,$enc)
foreach($p in "$r\Start-Integrated5517HostTest.ps1","$r\Start-Integrated5517HostServer.ps1"){$tok=$null;$err=$null;$null=[Management.Automation.Language.Parser]::ParseFile($p,[ref]$tok,[ref]$err);if($err){throw "Parser failed $p $err"}}
"HOST_RUNTIME_STAGED=$dest"
& "$r\Start-Integrated5517HostTest.ps1" -PreflightOnly
