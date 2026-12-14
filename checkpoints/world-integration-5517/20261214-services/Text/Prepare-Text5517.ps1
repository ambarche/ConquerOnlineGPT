$ErrorActionPreference='Stop'
$base=$PSScriptRoot
$w=Join-Path $base 'Integrated5517-20261214D'
$from=$w
$to=Join-Path $base 'Integrated5517-20261214E'
if((Test-Path $to) -or (Test-Path "$base\Candidate-Integrated5517-20261214E") -or (Test-Path "$base\Start-IntegratedText5517Sandbox.ps1")){throw 'Existing candidate or launcher'}
if((Get-FileHash "$from\CandidateReceipt.json").Hash -ne 'D6321F97C95BAD67CD70255395D013607955D6E64FFBDFB787594821AD207F32'){throw 'Parent drift'}
foreach($dir in 'Before','Server','ProbeProject','Catalog','Logs','Patch'){New-Item -ItemType Directory -Path "$to\$dir" -Force|Out-Null}
foreach($d in 'LocalArt','Input'){
 & robocopy.exe "$from\$d" "$to\$d" /E /COPY:DAT /R:1 /W:1 /XJ /NFL /NDL /NJH /NJS /NP|Out-Null
 if($LASTEXITCODE -ge 8){throw "Copy failed $d"}
}
foreach($f in 'Server\Albetros.Game.exe','Server\StartAlbetros.Loopback5517.exe','ProbeProject\Program.cs','ProbeProject\VisualProbe.csproj','Before\Start-NpcHudMonsterVitalsSandbox.ps1','Apply-Integrated5517.ps1','Index-Shops.ps1','Extend-RoleMotion.ps1'){Copy-Item -LiteralPath "$from\$f" -Destination "$to\$f";if((Get-FileHash "$from\$f").Hash -ne (Get-FileHash "$to\$f").Hash){throw "Copy drift $f"}}
Copy-Item "$base\STATUS.md" "$to\Before\STATUS.md"
Copy-Item "$from\CandidateReceipt.json" "$to\Before\CandidateReceipt-D.json"
"BRANCH_COPY_PASS $to"
