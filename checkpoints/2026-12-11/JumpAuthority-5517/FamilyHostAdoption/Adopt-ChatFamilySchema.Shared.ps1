[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$FixtureDirectory,
    [Parameter(Mandatory)][ValidatePattern('^CCEChat[a-zA-Z0-9]{1,20}$')][string]$Pipe,
    [Parameter(Mandatory)][ValidatePattern('^(?:chat_[a-z0-9_]{1,40}|albetros_recovery_task02_20261129)$')][string]$Schema,
    [Parameter(Mandatory)][string]$BackupFile
)

$ErrorActionPreference = 'Stop'
$mysqlBin = 'C:\Program Files\MySQL\MySQL Server 8.4\bin'
$mysql = Join-Path $mysqlBin 'mysql.exe'
$mysqldump = Join-Path $mysqlBin 'mysqldump.exe'
$fixture = (Get-Item -LiteralPath $FixtureDirectory).FullName
$expectedData = [IO.Path]::GetFullPath((Join-Path $fixture 'data')).TrimEnd('\', '/')
$backupPath = [IO.Path]::GetFullPath($BackupFile)
if ((Split-Path -Parent $backupPath) -ine $fixture -or (Test-Path -LiteralPath $backupPath)) {
    throw 'Use a new backup file within the isolated fixture directory.'
}

$options = @('--no-defaults', '--no-login-paths', '--protocol=PIPE', "--socket=$Pipe", '--user=root',
    '--batch', '--raw', '--skip-column-names')
function Read-FixtureSql([string]$Statement) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $rows = @($Statement | & $mysql @options 2>&1)
        if ($LASTEXITCODE -ne 0) { throw ($rows -join [Environment]::NewLine) }
        $rows
    } finally {
        $ErrorActionPreference = $old
    }
}

$server = @(Read-FixtureSql "SELECT @@GLOBAL.skip_networking, @@GLOBAL.named_pipe, @@GLOBAL.datadir")
if ($server.Count -ne 1) { throw 'Unable to verify isolated MySQL instance.' }
$settings = $server[0] -split "`t"
$actualData = [IO.Path]::GetFullPath($settings[2]).TrimEnd('\', '/')
if ($settings[0] -ne '1' -or $settings[1] -ne '1' -or $actualData -ine $expectedData) {
    throw 'MySQL is not the selected named-pipe-only fixture.'
}
if (@(Read-FixtureSql "SELECT 1 FROM information_schema.PROCESSLIST WHERE DB='$Schema' AND ID<>CONNECTION_ID()").Count -gt 0) {
    throw 'Stop the isolated realm before adopting its Family schema.'
}

function Read-FamilySql([string]$Statement) { Read-FixtureSql $Statement }
. (Join-Path $PSScriptRoot 'Assert-ChatFamilySchema.ps1')
$dumpOptions = @('--no-defaults', '--no-login-paths', '--protocol=PIPE', "--socket=$Pipe", '--user=root',
    '--single-transaction', '--set-gtid-purged=OFF', '--no-tablespaces', '--routines', '--events',
    '--skip-add-drop-table', "--result-file=$backupPath", $Schema)
& $mysqldump @dumpOptions
if ($LASTEXITCODE -ne 0 -or (Get-Item -LiteralPath $backupPath).Length -eq 0) { throw 'Isolated schema backup failed.' }
$backupHash = (Get-FileHash -LiteralPath $backupPath).Hash
"PASS pre-adoption backup SHA256=$backupHash"

$ddl = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ClanMembership.review.sql') -Raw
$null = Read-FixtureSql ("USE " + $Schema + ";`n" + $ddl)
Assert-FamilyTable 'cq_family' $family $true
Assert-FamilyTable 'cq_family_attr' $members $true
"PASS adopted compatible InnoDB Family tables in $Schema"
