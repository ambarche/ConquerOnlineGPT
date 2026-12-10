$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$old='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-CHAT-5517-01'
$next='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-LOGIN-RECOVERY-5517'
$prev='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\REUSE-MOVEMENT-03'
$stage=Join-Path $b 'LoginRecoveryServer'
$client=Join-Path $b 'Candidate-LoginRecovery'
$dotnet='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe'
$csc='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\sdk\10.0.403\Roslyn\bincore\csc.dll'
if((Test-Path $next) -or (Test-Path $client)){throw 'Candidate already staged; inspect before retry.'}
$oldHash='109FC8CCC919B1071714FEF005BB1051D0D243BF01B05982A46AB15DCC8622A7'
$game=Join-Path $stage 'Build\Albetros.Game.exe'
$gameHash=(Get-FileHash -LiteralPath $game).Hash
$ownerSrc=Join-Path $stage 'Program.IsolatedLoopback5517.cs'
$ownerExe=Join-Path $stage 'Build\StartAlbetros.Loopback5517.exe'
$t=[IO.File]::ReadAllText((Join-Path $prev 'Deployment\Program.IsolatedLoopback5517.cs'))
if(([regex]::Matches($t,$oldHash)).Count -ne 2){throw 'Unexpected owner pin count'}
$t=$t.Replace($oldHash,$gameHash)
$utf8=[Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText($ownerSrc,$t,$utf8)
$rsp=[IO.File]::ReadAllText((Join-Path $prev 'Deployment\Launcher.rsp')).Replace((Join-Path 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-REUSE-MOVEMENT-03' 'StartAlbetros.Loopback5517.exe'),$ownerExe).Replace((Join-Path $prev 'Deployment\Program.IsolatedLoopback5517.cs'),$ownerSrc)
$rspFile=Join-Path $stage 'Launcher.rsp'
[IO.File]::WriteAllText($rspFile,$rsp,$utf8)
& $dotnet $csc "@$rspFile" 2>&1 | Tee-Object (Join-Path $stage 'LauncherBuild.log')
if($LASTEXITCODE -ne 0){throw 'Launcher compilation failed'}
& robocopy.exe $old $next /E /COPY:DAT /R:1 /W:1 /XF launch-loopback5517.log /NFL /NDL /NJH /NJS /NP | Out-Host
if($LASTEXITCODE -ge 8){throw 'Runtime clone failed'}
foreach($role in @('Game','Login')){Copy-Item -LiteralPath $game -Destination (Join-Path $next "Albetros.$role\bin\Debug\Albetros.Game.exe") -Force}
Copy-Item -LiteralPath $ownerExe -Destination (Join-Path $next 'StartAlbetros.Loopback5517.exe') -Force
Copy-Item -LiteralPath (Join-Path $b 'Candidate-ChatHudBinding') -Destination $client -Recurse
Copy-Item -LiteralPath (Join-Path $b 'Source\src\OpenConquer.Client\bin\Release\net10.0\OpenConquer.Client.dll') -Destination (Join-Path $client 'OpenConquer.Client.dll') -Force
Push-Location $next
try{& (Join-Path $next 'StartAlbetros.Loopback5517.exe') --loopback-check | Tee-Object (Join-Path $stage 'LauncherCheck.log');if($LASTEXITCODE -ne 0){throw 'Server candidate integrity failed'}}finally{Pop-Location}
[ordered]@{GameSHA256=$gameHash;OwnerSHA256=(Get-FileHash -LiteralPath $ownerExe).Hash;ClientSHA256=(Get-FileHash -LiteralPath (Join-Path $client 'OpenConquer.Client.dll')).Hash;Runtime=$next;LiveActivated=$false} | ConvertTo-Json | Tee-Object (Join-Path $stage 'CandidateReceipt.json')
