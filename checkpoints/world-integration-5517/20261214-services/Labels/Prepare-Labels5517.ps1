$ErrorActionPreference='Stop'
$base=$PSScriptRoot
$w=Join-Path $base 'Integrated5517-20261214B'
$from=$w
$to=Join-Path $base 'Integrated5517-20261214C'
if((Test-Path $to) -or (Test-Path "$base\Candidate-Integrated5517-20261214C") -or (Test-Path "$base\Start-IntegratedLabels5517Sandbox.ps1")){throw 'Existing candidate or launcher'}
if((Get-FileHash "$from\CandidateReceipt.json").Hash -ne '62A06AB8A72800A73F974037B6A6CA6346DD9F9DFDC5C5E650F656644EE530FD'){throw 'Parent drift'}
foreach($dir in 'Before','Server','ProbeProject','Catalog','Logs','Patch'){New-Item -ItemType Directory -Path "$to\$dir" -Force|Out-Null}
foreach($d in 'LocalArt','Input'){
 & robocopy.exe "$from\$d" "$to\$d" /E /COPY:DAT /R:1 /W:1 /XJ /NFL /NDL /NJH /NJS /NP|Out-Null
 if($LASTEXITCODE -ge 8){throw "Copy failed $d"}
}
foreach($f in 'Server\Albetros.Game.exe','Server\StartAlbetros.Loopback5517.exe','ProbeProject\Program.cs','ProbeProject\VisualProbe.csproj','Before\Start-NpcHudMonsterVitalsSandbox.ps1','Apply-Integrated5517.ps1','Index-Shops.ps1','Extend-RoleMotion.ps1'){Copy-Item -LiteralPath "$from\$f" -Destination "$to\$f";if((Get-FileHash "$from\$f").Hash -ne (Get-FileHash "$to\$f").Hash){throw "Copy drift $f"}}
Copy-Item "$base\STATUS.md" "$to\Before\STATUS.md"
Copy-Item "$from\CandidateReceipt.json" "$to\Before\CandidateReceipt-B.json"
"BRANCH_COPY_PASS $to"
