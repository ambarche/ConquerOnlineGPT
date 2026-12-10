[CmdletBinding()]
param([switch]$ServerOnly)
$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$logs=Join-Path $b "LoginRecoveryVerification\$stamp"
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$stdout=Join-Path $logs 'Startup.log'
$stderr=Join-Path $logs 'Startup-errors.log'
try {
    if (!$ServerOnly -and (Get-Process OpenConquer.Client -ErrorAction SilentlyContinue)) {
        throw 'Close the existing client normally first.'
    }
    & (Join-Path $b 'Activate-LoginRecoveryServer.ps1')
    & (Join-Path $b 'Start-LoginRecoveryServer.ps1')
} catch {
    $message=$_.Exception.Message
    Set-Content -LiteralPath $stderr -Value $message
    Write-Host "[FAIL] $message" -ForegroundColor Red
    Write-Host "Logs: $logs"
    exit 1
}
if ($ServerOnly) {
    Write-Host 'SERVER_ONLY_READY (Game/Login); realm host is checked when the client launches.'
    exit 0
}
$launcher=Start-Process powershell.exe -ArgumentList '-NoProfile -ExecutionPolicy Bypass -File ".\Start-LoginRecovery5517.ps1" -RequireServerReady' -WorkingDirectory $b -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
for($i=0;$i -lt 60;$i++){
    $launcher.Refresh()
    if($launcher.HasExited -or (Select-String -LiteralPath $stdout -Pattern '^Client PID: \d+' -Quiet -ErrorAction SilentlyContinue)){break}
    Start-Sleep -Seconds 1
}
Write-Host '=== STARTUP ==='
Get-Content -LiteralPath $stdout -Tail 30 -ErrorAction SilentlyContinue
Get-Content -LiteralPath $stderr -Tail 30 -ErrorAction SilentlyContinue
Write-Host '=== PROCESSES ==='
Get-Process -Name Albetros.Game,Albetros.Login,OpenConquer.Client -ErrorAction SilentlyContinue | Format-Table Id,ProcessName,Responding
Write-Host '=== LISTENERS ==='
Get-NetTCPConnection -State Listen -LocalAddress 127.0.0.1 -LocalPort 443,9959,9960,5816 -ErrorAction SilentlyContinue | Format-Table LocalAddress,LocalPort,OwningProcess
Write-Host '=== RETAINED BUILD / TEST EVIDENCE (not rerun) ==='
Get-Content (Join-Path $b 'LoginRecoveryClientBuild.log') -Tail 6
Get-Content (Join-Path $b 'LoginRecoveryProbe.log') -Tail 15
$launchText=Get-Content -LiteralPath $stdout -ErrorAction SilentlyContinue
$runLine=$launchText | Where-Object { $_ -like 'Client stderr:*' } | Select-Object -Last 1
$pidLine=$launchText | Where-Object { $_ -match '^Client PID: \d+$' } | Select-Object -Last 1
$launcher.Refresh()
if(!$runLine -or !$pidLine) {
    if($launcher.HasExited){
        Write-Host "[FAIL] Client launcher exited ($($launcher.ExitCode)); original error is in $stderr" -ForegroundColor Red
        exit 1
    }
    Write-Host "[PENDING] Client launcher still running; no process stopped. Logs: $logs" -ForegroundColor Yellow
    exit 2
}
$clientId=[int]($pidLine.Substring('Client PID:'.Length).Trim())
$runLog=$runLine.Substring('Client stderr:'.Length).Trim()
$client=Get-Process -Id $clientId -ErrorAction SilentlyContinue
if(!$client -or !$client.Path -or ![string]::Equals($client.Path,(Join-Path $b 'Candidate-LoginRecovery\OpenConquer.Client.exe'),[StringComparison]::OrdinalIgnoreCase)){
    Write-Host "[FAIL] Client PID $clientId is not the active reviewed client. Logs: $logs" -ForegroundColor Red
    exit 1
}
Write-Host "CLIENT_STARTED PID=$clientId"
Write-Host "=== LIVE LOG: $runLog ==="
Write-Host 'Leave the server console open. Ctrl+C here stops log display only.'
Get-Content -LiteralPath $runLog -Tail 40 -Wait | Where-Object {$_ -match 'CCE_CHAT|CCE_LOGIN|CCE_WORLD|Exception|Error'}
