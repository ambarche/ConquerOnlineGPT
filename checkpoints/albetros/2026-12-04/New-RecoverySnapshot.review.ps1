# Recovery database only. No restore, no grant changes, no server launch.
# Classify only table definitions, not player/account row contents.
function Get-ClaimMarkerShape([string]$path) {
    $counts=@{accounts=0;characters=0}
    $markers=@{accounts=0;characters=0}
    $table=$null
    foreach($line in [IO.File]::ReadLines($path)) {
        if($line -match '(?i)^CREATE TABLE\s+\x60?(accounts|characters)\x60?\s*\(') {
            $table=$Matches[1].ToLowerInvariant()
            $counts[$table]++
        } elseif($table) {
            if($line -match '(?i)^\s*\x60?NovicePackClaimed\x60?\s+') { $markers[$table]++ }
            if($line -match '^\)\s*(ENGINE=|;)') { $table=$null }
        }
    }
    if($table -or $counts.accounts -ne 1 -or $counts.characters -ne 1 -or $markers.accounts -gt 1 -or $markers.characters -gt 1) {return 'UNKNOWN'}
    if($markers.accounts -eq 1 -and $markers.characters -eq 1) {return 'DUAL_MARKER'}
    if($markers.accounts -eq 0 -and $markers.characters -eq 0) {return 'PRE_MARKER'}
    return 'PARTIAL_MARKER'
}

$ErrorActionPreference = 'Stop'
$dir = 'D:\CQ GPT\Albetros-Validation\Task02-DatabaseRecovery-20261129'
$schema = 'albetros_recovery_task02_20261129'
$bin = 'C:\Program Files\MySQL\MySQL Server 8.4\bin'
$mysql = Join-Path $bin 'mysql.exe'
$dump = Join-Path $bin 'mysqldump.exe'
foreach ($tool in @($mysql, $dump)) {
    if ((Get-AuthenticodeSignature -LiteralPath $tool).Status -ne 'Valid') {
        throw 'MySQL tool signature not valid'
    }
}
if ((Get-FileHash -LiteralPath $dump).Hash -ne '9027AAACE2F94D823E5390156428B28518FF3C93E0B9B9970F7F886859C5EC06') {
    throw 'mysqldump hash changed'
}
if (@(Get-Process -Name Albetros.Game,Albetros.Login,mysqldump -ErrorAction SilentlyContinue).Count -ne 0) {
    throw 'Game/Login or another dump process is running'
}
$common = @('--no-defaults','--host=127.0.0.1','--port=3306','--user=root','--password','--ssl-mode=REQUIRED')
Write-Host 'Enter authorized local MySQL root password privately for read-only inventory.'
$sql = "SELECT ENGINE, COUNT(*) AS table_count FROM information_schema.TABLES WHERE TABLE_SCHEMA='$schema' AND TABLE_TYPE='BASE TABLE' GROUP BY ENGINE; SELECT COUNT(*) AS enabled_events FROM information_schema.EVENTS WHERE EVENT_SCHEMA='$schema' AND STATUS='ENABLED';"
& $mysql @common "--database=$schema" "--execute=$sql"
if ($LASTEXITCODE -ne 0) { throw 'Engine/event inventory failed' }
Write-Host 'Confirm the recovery schema is quiescent: no writers, scheduled jobs/events or DDL for the entire dump.'
if ((Read-Host 'Type YES only if independently confirmed') -cne 'YES') { throw 'Backup cancelled' }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$file = Join-Path $dir "RecoverySnapshot-$stamp.sql"
$partial = "$file.partial"
$receipt = "$file.receipt.json"
foreach ($path in @($file,$partial,$receipt)) {
    if (Test-Path -LiteralPath $path) { throw 'Output already exists' }
}
Write-Host 'Enter authorized local MySQL root password privately for the dump.'
& $dump @common --lock-tables --quick --no-tablespaces --routines --events --triggers --set-gtid-purged=OFF "--result-file=$partial" $schema
$code = $LASTEXITCODE
Write-Host "BACKUP_EXIT_CODE=$code"
if ($code -ne 0 -or !(Test-Path -LiteralPath $partial)) { throw 'Backup failed; retain partial only' }
if ((Get-Item -LiteralPath $partial).Length -le 0) { throw 'Empty dump' }
$tail = Get-Content -LiteralPath $partial -Tail 12
if (!($tail -match '^-- Dump completed on ')) { throw 'Expected dump completion marker not found; retain partial' }
$claimMarkerShape=Get-ClaimMarkerShape $partial
Move-Item -LiteralPath $partial -Destination $file
$record = [ordered]@{
    schema=$schema
    file=[IO.Path]::GetFileName($file)
    bytes=(Get-Item -LiteralPath $file).Length
    sha256=(Get-FileHash -LiteralPath $file).Hash
    backupExitCode=$code
    quiescenceOwnerAttested=$true
    completedUtc=[DateTime]::UtcNow.ToString('o')
    claimMarkerShape=$claimMarkerShape
    restoreAllowed=$false
    restoreVerified=$false
}
$record | ConvertTo-Json | Set-Content -LiteralPath $receipt -Encoding UTF8
$record | ConvertTo-Json
Write-Host 'BACKUP_CREATED; never replay over a migrated realm; isolated restore and history reconciliation still required.'