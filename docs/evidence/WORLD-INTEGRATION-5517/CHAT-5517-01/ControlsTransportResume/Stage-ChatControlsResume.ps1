$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$old='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-CHAT-INTEGRATED-QA'
$next='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-CHAT-CONTROLS-RESUME'
$prior=Join-Path $b 'ChatCompleteServer'
$stage=Join-Path $b 'ChatControlsResumeServer'
$client=Join-Path $b 'Candidate-ChatControlsResume'
if(Test-Path $next){throw 'runtime already exists; inspect before retry'}
$game=Join-Path $stage 'Build\Albetros.Game.exe'
$gameHash=(Get-FileHash -LiteralPath $game).Hash
$oldHash=(Get-Content -Raw "$prior\CandidateReceipt.json" | ConvertFrom-Json).GameSHA256
$ownerSrc=Join-Path $stage 'Program.IsolatedLoopback5517.cs'
$ownerExe=Join-Path $stage 'Build\StartAlbetros.Loopback5517.exe'
$t=[IO.File]::ReadAllText("$prior\Program.IsolatedLoopback5517.cs")
if(([regex]::Matches($t,$oldHash)).Count -ne 2){throw 'Unexpected owner pin count'}
$enc=[Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText($ownerSrc,$t.Replace($oldHash,$gameHash),$enc)
$rsp=[IO.File]::ReadAllText("$prior\Launcher.rsp").Replace($prior,$stage)
[IO.File]::WriteAllText("$stage\Launcher.rsp",$rsp,$enc)
$d='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe'
$csc='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\sdk\10.0.403\Roslyn\bincore\csc.dll'
& $d $csc "@$stage\Launcher.rsp" 2>&1 | Tee-Object "$stage\LauncherBuild.log"
if($LASTEXITCODE -ne 0){throw 'Launcher compile failed'}
& robocopy.exe $old $next /E /COPY:DAT /R:1 /W:1 /XF launch-loopback5517.log /NFL /NDL /NJH /NJS /NP | Out-Host
if($LASTEXITCODE -ge 8){throw 'Runtime clone failed'}
foreach($role in @('Game','Login')){Copy-Item -LiteralPath $game -Destination (Join-Path $next "Albetros.$role\bin\Debug\Albetros.Game.exe") -Force}
Copy-Item -LiteralPath $ownerExe -Destination "$next\StartAlbetros.Loopback5517.exe" -Force
Push-Location $next
try{& "$next\StartAlbetros.Loopback5517.exe" --loopback-check | Tee-Object "$stage\LauncherCheck.log";if($LASTEXITCODE -ne 0){throw 'integrity failed'}}finally{Pop-Location}
& $d exec --runtimeconfig "$client\OpenConquer.Client.runtimeconfig.json" --depsfile "$client\OpenConquer.Client.deps.json" "$client\OpenConquer.Client.Tests.dll" 2>&1 | Tee-Object "$b\ChatControlsResumeCatalog.log"
if($LASTEXITCODE -ne 0){throw 'catalog preflight failed'}
[ordered]@{GameSHA256=$gameHash;OwnerSHA256=(Get-FileHash -LiteralPath $ownerExe).Hash;ClientSHA256=(Get-FileHash -LiteralPath "$client\OpenConquer.Client.dll").Hash;Runtime=$next;LiveActivated=$false} | ConvertTo-Json | Tee-Object "$stage\CandidateReceipt.json"
