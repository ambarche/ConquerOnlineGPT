$ErrorActionPreference='Stop'
$old='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-CHAT-5517-01'
$next='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-LOGIN-RECOVERY-5517'
$owner=Join-Path $old 'StartAlbetros.Loopback5517.exe'
$oldLog=Join-Path $old 'launch-loopback5517.log'
$game=@(Get-Process Albetros.Game -ErrorAction SilentlyContinue)
$login=@(Get-Process Albetros.Login -ErrorAction SilentlyContinue)
$supervisor=@(Get-Process StartAlbetros.Loopback5517 -ErrorAction SilentlyContinue)
if($game.Count -eq 0 -and $login.Count -eq 0 -and $supervisor.Count -eq 0){return}
if($supervisor.Count -eq 1 -and $supervisor[0].Path -eq (Join-Path $next 'StartAlbetros.Loopback5517.exe')){return}
if($game.Count -ne 1 -or $login.Count -ne 1 -or $supervisor.Count -ne 1 -or
   $game[0].Path -ne (Join-Path $old 'Albetros.Game\bin\Debug\Albetros.Game.exe') -or
   $login[0].Path -ne (Join-Path $old 'Albetros.Login\bin\Debug\Albetros.Login.exe') -or
   $supervisor[0].Path -ne $owner -or
   $supervisor[0].SessionId -ne [Diagnostics.Process]::GetCurrentProcess().SessionId){
    throw 'Unexpected or partial runtime. No process stopped.'
}
& (Join-Path $PSScriptRoot 'Start-ChatRoutingServer.ps1') -RequireReady
$newOwner=Join-Path $next 'StartAlbetros.Loopback5517.exe'
if((Get-FileHash -LiteralPath $newOwner).Hash -ne '4B53F0AFC184160B18BD79AD724DE51C6850E6E621C9F4122E6ACF50E0427FE5'){throw 'New owner hash mismatch.'}
& $newOwner --loopback-check
if($LASTEXITCODE -ne 0){throw 'New server candidate preflight failed.'}
if(Get-Process OpenConquer.Client -ErrorAction SilentlyContinue){throw 'Close your client normally first.'}
$ids=@($game[0].Id,$login[0].Id,$supervisor[0].Id)
if(@(Get-NetTCPConnection -State Established -ErrorAction SilentlyContinue | Where-Object {$_.OwningProcess -in $ids -and $_.LocalPort -in 5816,9959,9960}).Count){throw 'Active player connections; no shutdown requested.'}
$before=@(Get-Content -LiteralPath $oldLog).Count
Write-Host 'Applying new Chat server through the reviewed graceful shutdown owner.'
& $owner --stop-local
if($LASTEXITCODE -ne 0){throw 'Graceful stop request failed.'}
$deadline=[DateTime]::UtcNow.AddSeconds(135)
do{
    Start-Sleep -Milliseconds 500
    $remaining=@(Get-Process -Id $ids -ErrorAction SilentlyContinue)
}while($remaining.Count -gt 0 -and [DateTime]::UtcNow -lt $deadline)
if($remaining.Count -or @(Get-NetTCPConnection -State Listen -LocalPort 5816,9959,9960 -ErrorAction SilentlyContinue).Count){throw 'Old server not stopped; no forced termination.'}
$proof=@(Get-Content -LiteralPath $oldLog | Select-Object -Skip $before)
if(!($proof -match 'Game: GRACEFUL_STOP_PASS$') -or !($proof -match 'GAME_GRACEFUL_STOP_CONFIRMED$')){throw 'Fresh graceful save confirmation absent. Do not launch replacement.'}
$proofPath=Join-Path $PSScriptRoot 'LoginRecoveryServer\GracefulActivation.log'
$proof | Set-Content -LiteralPath $proofPath -Encoding UTF8
Write-Host 'GAME_GRACEFUL_STOP_CONFIRMED'
