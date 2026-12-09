$ErrorActionPreference = 'Stop'
$base = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\MOVEMENT-5517-01'
$old = 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-20261209'
$stage = 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-MOVEMENT-5517-02'
$db = 'albetros_recovery_task02_20261129'
$mysql = 'C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe'
$dump = 'C:\Program Files\MySQL\MySQL Server 8.4\bin\mysqldump.exe'
$oldOwner = Join-Path $old 'StartAlbetros.Loopback5517.exe'
$newOwner = Join-Path $stage 'StartAlbetros.Loopback5517.exe'
$oldLog = Join-Path $old 'launch-loopback5517.log'
$newLog = Join-Path $stage 'launch-loopback5517.log'
$run = Join-Path $PSScriptRoot ('ActivationRuns\' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $run | Out-Null
function Require-Hash($path, $hash) {
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $hash) { throw "Hash mismatch: $path" }
}
function TargetListeners {
    @(Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object { $_.LocalPort -in 5816,9959,9960 })
}
function Read-Character {
    Write-Host 'Enter the existing runtime MySQL password (local prompt).'
    $rows = @(& $mysql --protocol=TCP --host=127.0.0.1 --ssl-mode=REQUIRED --user=albetros_recovery_local -p --batch --skip-column-names --database=$db --execute="SELECT UID,Name,Map,X,Y,Online FROM characters WHERE UID=10000041 AND Name='test';")
    if ($LASTEXITCODE -ne 0 -or $rows.Count -ne 1) { throw 'Character persistence read failed.' }
    return [string]$rows[0]
}
Require-Hash $newOwner '966E7FCC742EE7F0DDF8E6D15E1344FA3A3A89C282CB1150C1C87AE105BDB2A4'
Require-Hash (Join-Path $stage 'Albetros.Game\bin\Debug\Albetros.Game.exe') 'C5B75A199326C4AFED8C90FAF40868672BFB931012360339F1657D55C5C4009E'
Require-Hash (Join-Path $old 'Albetros.Game\bin\Debug\Albetros.Game.exe') '48D5B14A896A4DD8FFBF086A8395BC336D66B3917CC79B3EA587F3E82AAF45B6'
Require-Hash (Join-Path $base 'Candidate\OpenConquer.Client.dll') 'ADDFD0C9BBD16BBC851A1367A3B0E63D9459AF7508A4414ABFC21FDB2D462C36'
Require-Hash (Join-Path $base 'Candidate\OpenConquer.Rendering.dll') '78D060BBF847EC36F6DC10017A27EAEEE50E83D0818D1C77B1E80AF9F3649D3C'
& $newOwner --loopback-check
if ($LASTEXITCODE -ne 0) { throw 'Staged integrity check failed.' }
if (Test-Path $newLog) { throw 'Staged runtime has a prior launch log; review it before another activation.' }
if (Get-Process -Name OpenConquer.Client -ErrorAction SilentlyContinue) { throw 'Close the client normally first.' }
$game = @(Get-Process -Name Albetros.Game -ErrorAction SilentlyContinue)
$login = @(Get-Process -Name Albetros.Login -ErrorAction SilentlyContinue)
$owner = @(Get-Process -Name StartAlbetros.Loopback5517 -ErrorAction SilentlyContinue)
if ($game.Count -ne 1 -or $login.Count -ne 1 -or $owner.Count -ne 1 -or
    $game[0].Path -ne (Join-Path $old 'Albetros.Game\bin\Debug\Albetros.Game.exe') -or
    $login[0].Path -ne (Join-Path $old 'Albetros.Login\bin\Debug\Albetros.Login.exe') -or
    $owner[0].Path -ne $oldOwner -or $owner[0].SessionId -ne [Diagnostics.Process]::GetCurrentProcess().SessionId) {
    throw 'Unexpected runtime ownership; no stop requested.'
}
$ids = @($game[0].Id,$login[0].Id,$owner[0].Id)
if (@(Get-NetTCPConnection -State Established -ErrorAction SilentlyContinue | Where-Object { $_.OwningProcess -in $ids -and $_.LocalPort -in 5816,9959,9960 }).Count) {
    throw 'Active client connections; close them normally first.'
}
$before = Read-Character
$before | Set-Content -LiteralPath (Join-Path $run 'CharacterBefore.tsv') -Encoding UTF8
$fields = $before -split "`t"
if ($fields.Count -ne 6 -or $fields[0] -ne '10000041' -or $fields[1] -ne 'test' -or $fields[2] -ne '1002' -or $fields[3] -ne '514' -or $fields[4] -ne '346' -or $fields[5] -ne '0') {
    throw 'Saved character differs from last observed position / offline state. Review before stopping.'
}
Write-Host 'PERSISTENCE_BEFORE_PASS'
Write-Host 'Enter MySQL root password to verify backup access.'
& $mysql --protocol=TCP --host=127.0.0.1 --ssl-mode=REQUIRED --user=root -p --database=$db --execute="SELECT DATABASE(); SHOW COLUMNS FROM characters WHERE Field IN ('Language','Donation');"
if ($LASTEXITCODE -ne 0) { throw 'Backup credential preflight failed.' }
if ((Read-Host 'Type ACTIVATE to stop the original runtime gracefully') -ne 'ACTIVATE') { throw 'Cancelled; original runtime unchanged.' }
# Recheck after credential entry, before issuing the stop signal.
if (Get-Process -Name OpenConquer.Client -ErrorAction SilentlyContinue) { throw 'Client started during preflight.' }
if (@(Get-NetTCPConnection -State Established -ErrorAction SilentlyContinue | Where-Object { $_.OwningProcess -in $ids -and $_.LocalPort -in 5816,9959,9960 }).Count) { throw 'Active session appeared during preflight.' }
$lineCount = @(Get-Content -LiteralPath $oldLog).Count
& $oldOwner --stop-local
if ($LASTEXITCODE -ne 0) { throw 'Graceful stop signal failed.' }
$deadline = (Get-Date).AddSeconds(135)
do {
    Start-Sleep -Milliseconds 500
    $remaining = @(Get-Process -Id $ids -ErrorAction SilentlyContinue)
} while ($remaining.Count -gt 0 -and (Get-Date) -lt $deadline)
$newLines = @(Get-Content -LiteralPath $oldLog | Select-Object -Skip $lineCount)
$newLines | Set-Content -LiteralPath (Join-Path $run 'GracefulStop.log') -Encoding UTF8
if ($remaining.Count -gt 0 -or @(TargetListeners).Count -gt 0 -or -not ($newLines -match 'Game: GRACEFUL_STOP_PASS$') -or -not ($newLines -match 'GAME_GRACEFUL_STOP_CONFIRMED$')) {
    throw 'Graceful shutdown not confirmed. Do not force-kill or start a second server.'
}
Write-Host 'GRACEFUL_STOP_CONFIRMED'
$after = Read-Character
$after | Set-Content -LiteralPath (Join-Path $run 'CharacterAfter.tsv') -Encoding UTF8
if ($after -ne $before) { throw 'Persistence changed during shutdown; review before activation.' }
Write-Host 'PERSISTENCE_AFTER_PASS'
# Backup stays local; never commit a database dump.
$backup = Join-Path $run 'RecoveryDatabase.sql'
Write-Host 'Enter MySQL root password for the offline database backup.'
& $dump --protocol=TCP --host=127.0.0.1 --ssl-mode=REQUIRED --user=root -p --single-transaction --routines --events --triggers --no-tablespaces --set-gtid-purged=OFF "--result-file=$backup" --databases $db
if ($LASTEXITCODE -ne 0 -or !(Test-Path $backup) -or (Get-Item $backup).Length -eq 0) { throw 'Database backup failed. Original runtime retained; do not activate.' }
if (-not (Get-Content -LiteralPath $backup -Tail 10 | Select-String -SimpleMatch '-- Dump completed on')) { throw 'Dump completion marker missing.' }
[ordered]@{Database=$db;Bytes=(Get-Item $backup).Length;SHA256=(Get-FileHash $backup).Hash;Character=$after;GracefulStop=$true;BackupComplete=$true} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'BackupReceipt.json') -Encoding UTF8
Write-Host 'DATABASE_BACKUP_PASS'
if (@(TargetListeners).Count) { throw 'Ports occupied; activation cancelled.' }
Write-Host 'In the NEW server console type TEST, then enter the existing runtime MySQL password.'
$launch = Start-Process -FilePath $newOwner -WorkingDirectory $stage -ArgumentList '--loopback' -PassThru
$null = $launch.Handle
$deadline = (Get-Date).AddMinutes(5)
$ready = $false
do {
    Start-Sleep -Seconds 1
    if ($launch.HasExited) { throw 'New launcher exited. Inspect its console/log; original runtime retained.' }
    if (Test-Path $newLog) {
        $ready = [bool](Get-Content -LiteralPath $newLog -Tail 30 | Select-String -SimpleMatch 'STARTUP_PASS Game 5816; Login 9959/9960')
    }
} while (!$ready -and (Get-Date) -lt $deadline)
if (!$ready) { throw 'New startup not confirmed. Inspect new console; do not start original simultaneously.' }
$g = @(Get-Process -Name Albetros.Game -ErrorAction SilentlyContinue)
$l = @(Get-Process -Name Albetros.Login -ErrorAction SilentlyContinue)
if ($g.Count -ne 1 -or $l.Count -ne 1 -or $g[0].Path -ne (Join-Path $stage 'Albetros.Game\bin\Debug\Albetros.Game.exe') -or $l[0].Path -ne (Join-Path $stage 'Albetros.Login\bin\Debug\Albetros.Login.exe')) { throw 'Unexpected new process ownership.' }
$ports = @(TargetListeners)
foreach ($port in 5816,9959,9960) {
    $pidExpected = if ($port -eq 5816) {$g[0].Id} else {$l[0].Id}
    if (@($ports | Where-Object {$_.LocalPort -eq $port -and $_.OwningProcess -eq $pidExpected -and $_.LocalAddress -eq '127.0.0.1'}).Count -ne 1) { throw "Listener ownership mismatch: $port" }
}
Require-Hash $g[0].Path 'C5B75A199326C4AFED8C90FAF40868672BFB931012360339F1657D55C5C4009E'
[ordered]@{Runtime=$stage;GamePID=$g[0].Id;LoginPID=$l[0].Id;LauncherPID=$launch.Id;StartupPass=$true;LiveMovementVerified=$false} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'ActivationReceipt.json') -Encoding UTF8
Write-Host 'PAIRED_SERVER_STARTUP_PASS'
& (Join-Path $base 'Start-MovementWorldClient.ps1')
exit $LASTEXITCODE
