$ErrorActionPreference='Stop'
$b=$PSScriptRoot
if(Get-Process OpenConquer.Client -ErrorAction SilentlyContinue){throw 'Close the existing client normally first.'}
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$logs=Join-Path $b "ChatHudVerification\$stamp"
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$stdout=Join-Path $logs 'Startup.log'
$stderr=Join-Path $logs 'Startup-errors.log'
$launcher=Start-Process powershell.exe -ArgumentList '-NoProfile -ExecutionPolicy Bypass -File ".\Start-ChatHud5517.ps1"' -WorkingDirectory $b -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
for($i=0;$i -lt 40;$i++){
 Start-Sleep -Seconds 1
 $launcher.Refresh()
 if($launcher.HasExited -or (Select-String -LiteralPath $stdout -Pattern 'Client PID:' -Quiet -ErrorAction SilentlyContinue)){break}
}
Write-Host '=== STARTUP ==='
Get-Content -LiteralPath $stdout -Tail 20
Get-Content -LiteralPath $stderr -Tail 30
Write-Host '=== PROCESSES ==='
Get-Process -Name Albetros.Game,Albetros.Login,OpenConquer.Client -ErrorAction SilentlyContinue | Format-Table Id,ProcessName,Responding
Write-Host '=== LISTENERS ==='
Get-NetTCPConnection -State Listen -LocalAddress 127.0.0.1 -LocalPort 443,9959,5816 -ErrorAction SilentlyContinue | Format-Table LocalAddress,LocalPort,OwningProcess
Write-Host '=== BUILD / NEW TESTS ==='
Get-Content (Join-Path $b 'ChatHudBuild.log') -Tail 6
Get-Content (Join-Path $b 'ChatHudFunctionalProbe.log') -Tail 15
$launchText=Get-Content -LiteralPath $stdout
$runLine=$launchText | Where-Object { $_ -like 'Client stderr:*' } | Select-Object -Last 1
if(!$runLine){throw "Client startup not verified. Logs: $logs"}
$runLog=$runLine.Substring('Client stderr:'.Length).Trim()
Write-Host "=== LIVE LOG: $runLog ==="
Write-Host 'Leave this PowerShell window open while testing; Ctrl+C stops log display only.'
Get-Content -LiteralPath $runLog -Tail 40 -Wait | Where-Object {$_ -match 'CCE_CHAT|CCE_LOGIN|CCE_WORLD admitted|Exception|Error'}
