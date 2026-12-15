$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$w="$r\Integrated5517-20261214G"
$old="$r\JumpAuthority-20261211\Runtime"
$dest="$w\HostRuntime-Integrated5517"
$c="$r\Candidate-Integrated5517-20261214G"
$run='Run-20261214-213905-628'
$log="$w\$run\SandboxRun.log"
$enc=[Text.UTF8Encoding]::new($false)
function Pin($p,$h){if((Get-FileHash -LiteralPath $p).Hash -ne $h){throw "Pin mismatch: $p"}}
function Read($p){[IO.File]::ReadAllText($p)}
$q=Get-Content "$w\CandidateReceipt.json" -Raw|ConvertFrom-Json
if($q.Candidate -ne $c -or $q.Game -ne '7D549A41C175BDEE53058D84D47F458D514645252C8680D3BA45E25CF7D90A5D' -or $q.Client.'OpenConquer.Client.dll' -ne 'B6D3F478F8FF00D770AB27995BFD5EFE189CBEF3FB025625624A712ABDCDF753'){throw 'Unexpected candidate receipt'}
Pin $log '987F66A43D0531C290C31B0CB7E239F64223368853C8E8A61E8E35320A9FED7E'
$l=Read $log
foreach($s in 'NPC VISUAL GRAPHICAL TOTAL 55 PASS','SANDBOX_EXIT=0','PASS corrected guest server and script input pins'){if(!$l.Contains($s)){throw "Missing evidence: $s"}}
if ($l.Contains('SANDBOX_EXIT=1') -or ([regex]::Matches($l,'NPC VISUAL GRAPHICAL TOTAL 55 PASS')).Count -ne 2) {throw 'Failed or incomplete Sandbox'}
$start=Read "$r\Start-IntegratedModes5517Sandbox.ps1"
$guest=Read "$w\Input\IntegratedGuest.ps1"
foreach($f in $q.Client.PSObject.Properties){Pin "$c\$($f.Name)" $f.Value;Pin "$w\Input\GraphicalRuntime\$($f.Name)" $f.Value}
foreach($f in 'OpenConquer.Client.dll','OpenConquer.Platform.dll','OpenConquer.Networking.dll','OpenConquer.Rendering.dll'){if(!$start.Contains($q.Client.$f)){throw "Missing guest client pin $f"}}
Pin "$w\Input\GraphicalRuntime\OpenConquer.Client.Tests.dll" $q.Probe
if(!$start.Contains($q.Probe)){throw 'Guest probe pin missing'}
foreach($f in @(@{Name='Albetros.Game.exe';Hash=$q.Game},@{Name='StartAlbetros.Loopback5517.exe';Hash=$q.Launcher})){Pin "$w\Server\$($f.Name)" $f.Hash;Pin "$w\Input\ServerCorrection\$($f.Name)" $f.Hash;if(!$guest.Contains($f.Hash)){throw 'Guest server pin missing'}}
foreach($f in $q.NpcScriptHashes.PSObject.Properties){Pin "$w\Input\ServerCorrection\$($f.Name)" $f.Value;if(!$guest.Contains($f.Value)){throw 'Guest script pin missing'}}
Pin "$old\StartAlbetros.Loopback5517.exe" '7184B51F54776D8544365DDC8363C30090110EC2F3E7B6970CAB8BA978EE368E'
Pin "$old\Albetros.Game\bin\Debug\Albetros.Game.exe" '4D8C346D387134DBA34D93D3FF2FB0B7F50E130851ECEA4EBA88E7D17BDFC624'
$login='46DA7F8C77CC34FC567BCBDAC8F1E141046D6A508DD101C28E91D78611E37D2E'
Pin "$old\Albetros.Login\bin\Debug\Albetros.Login.exe" $login
if(Get-Process -Name 'Albetros.Game','Albetros.Login','StartAlbetros.Loopback5517','OpenConquer.Client' -ErrorAction SilentlyContinue){throw 'Close running realm/client normally before staging'}
if(Test-Path $dest){throw 'Host runtime already exists; inspect before staging'}
& robocopy.exe $old $dest /E /COPY:DAT /R:1 /W:1 /NFL /NDL /NJH /NJS /NP /XF launch-loopback5517.log IsolatedRuntimeReceipt.json Albetros.Game.pdb | Out-Null
if($LASTEXITCODE -ge 8){throw 'Host staging copy failed'}
foreach($role in 'Game','Login'){Copy-Item "$w\Server\Albetros.Game.exe" "$dest\Albetros.$role\bin\Debug\Albetros.Game.exe" -Force;Pin "$dest\Albetros.$role\bin\Debug\Albetros.Game.exe" $q.Game}
Copy-Item "$w\Server\StartAlbetros.Loopback5517.exe" "$dest\StartAlbetros.Loopback5517.exe" -Force
Pin "$dest\StartAlbetros.Loopback5517.exe" $q.Launcher
foreach($f in $q.NpcScriptHashes.PSObject.Properties){Copy-Item "$w\Input\ServerCorrection\$($f.Name)" "$dest\Albetros.Game\bin\Debug\NPCs\$($f.Name)" -Force;Pin "$dest\Albetros.Game\bin\Debug\NPCs\$($f.Name)" $f.Value}
Pin "$dest\Albetros.Login\bin\Debug\Albetros.Login.exe" $login
& "$dest\StartAlbetros.Loopback5517.exe" --loopback-check
if($LASTEXITCODE){throw 'Owner preflight failed'}
$q|Add-Member -NotePropertyName BoundedSandboxEvidence -NotePropertyValue $true
$q.SandboxRun=$run;$q.SandboxLogHash=(Get-FileHash $log).Hash;$q.HostRuntime=$dest
$q.Scope='Owner requested bounded gameplay test; full qualification and host acceptance remain false.'
$q|ConvertTo-Json -Depth 5|Set-Content "$w\HostTestReceipt.json" -Encoding UTF8
$qual=[ordered]@{SandboxExit=0;GraphicalPass=110;Run=$run;SandboxLogHash=$q.SandboxLogHash;ClientSha256=$q.Client.'OpenConquer.Client.dll';RenderingSha256=$q.Client.'OpenConquer.Rendering.dll';NetworkingSha256=$q.Client.'OpenConquer.Networking.dll';GameSha256=$q.Game;LauncherSha256=$q.Launcher;LoginSha256=$login;HostAccepted=$false;Scope=$q.Scope}
$qual|ConvertTo-Json|Set-Content "$w\HostTestQualification.json" -Encoding UTF8
$server=(Read "$r\Start-Integrated5517HostServer.ps1").Replace('Integrated5517-20261213','Integrated5517-20261214G').Replace('1E4AE8C143453ABC3ABF479982E48C22A66BA277FFBE4C8FFD36C8298782EFB8',$q.Launcher).Replace('32949B46B986DCA385CEF77C15A1D68A608E5314B4A3A6DDDF8FCE546AA8C362',$q.Game).Replace('Start-Integrated5517HostTest.ps1','Start-IntegratedModes5517HostTest.ps1')
$client=(Read "$r\Start-Integrated5517HostTest.ps1").Replace('Integrated5517-20261213','Integrated5517-20261214G').Replace('F5582588FB1B34F83F38988162AB1198D7B313C91E59C1D25C8AAACD136A4EBE',$qual.ClientSha256).Replace('D0889F4D69E55E8803BCE4204DECDFC8ED384A29C77362D650A760FCBC90A7F5',$qual.RenderingSha256).Replace('$q.GraphicalPass -ne 96','$q.GraphicalPass -ne 110').Replace('Start-Integrated5517HostServer.ps1','Start-IntegratedModes5517HostServer.ps1')
# Cold-start only for this host test: do not stop any unrelated or old realm.
$client=$client.Replace("if ("+'!$PreflightOnly -and $SwitchFromPrevious'+") {","if ("+'!$PreflightOnly -and $SwitchFromPrevious'+") {")
Pin "$c\OpenConquer.Client.Tests.dll" '458CBE407B8113F8995CE664D89593DE2B1B4FE037085A646A343A2AD137597F'
foreach($pair in @(@{Path="$r\Start-IntegratedModes5517HostServer.ps1";Text=$server},@{Path="$r\Start-IntegratedModes5517HostTest.ps1";Text=$client})){
 if(Test-Path $pair.Path){throw "Existing launcher: $($pair.Path)"}
 $tok=$null;$err=$null;$null=[Management.Automation.Language.Parser]::ParseInput($pair.Text,[ref]$tok,[ref]$err)
 if($err.Count){throw "Parser failure $err"}
 [IO.File]::WriteAllText($pair.Path,$pair.Text,$enc)
}
"HOST_RUNTIME_STAGED=$dest"
& "$r\Start-IntegratedModes5517HostTest.ps1" -PreflightOnly
