$ErrorActionPreference='Stop'
$base=$PSScriptRoot
$w=Join-Path $base 'Integrated5517-20261214C'
$from=$w
$to=Join-Path $base 'Integrated5517-20261214D'
if((Test-Path $to) -or (Test-Path "$base\Candidate-Integrated5517-20261214D") -or (Test-Path "$base\Start-IntegratedCenters5517Sandbox.ps1")){throw 'Existing candidate or launcher'}
if((Get-FileHash "$from\CandidateReceipt.json").Hash -ne '96569D617865BC1633AD68CA99F1B62C8C035B5F636ED8DC5B66D40CB19F7B96'){throw 'Parent drift'}
foreach($dir in 'Before','Server','ProbeProject','Catalog','Logs','Patch'){New-Item -ItemType Directory -Path "$to\$dir" -Force|Out-Null}
foreach($d in 'LocalArt','Input'){
 & robocopy.exe "$from\$d" "$to\$d" /E /COPY:DAT /R:1 /W:1 /XJ /NFL /NDL /NJH /NJS /NP|Out-Null
 if($LASTEXITCODE -ge 8){throw "Copy failed $d"}
}
foreach($f in 'Server\Albetros.Game.exe','Server\StartAlbetros.Loopback5517.exe','ProbeProject\Program.cs','ProbeProject\VisualProbe.csproj','Before\Start-NpcHudMonsterVitalsSandbox.ps1','Apply-Integrated5517.ps1','Index-Shops.ps1','Extend-RoleMotion.ps1'){Copy-Item -LiteralPath "$from\$f" -Destination "$to\$f";if((Get-FileHash "$from\$f").Hash -ne (Get-FileHash "$to\$f").Hash){throw "Copy drift $f"}}
Copy-Item "$base\STATUS.md" "$to\Before\STATUS.md"
Copy-Item "$from\CandidateReceipt.json" "$to\Before\CandidateReceipt-C.json"
"BRANCH_COPY_PASS $to"
