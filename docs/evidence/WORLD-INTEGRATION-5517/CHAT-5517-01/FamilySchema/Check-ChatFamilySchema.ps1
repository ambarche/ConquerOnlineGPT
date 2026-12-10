$ErrorActionPreference = 'Stop'
$install = 'C:\Program Files\MySQL\MySQL Server 8.4'
$mysqld = Join-Path $install 'bin\mysqld.exe'
$mysql = Join-Path $install 'bin\mysql.exe'
$mysqladmin = Join-Path $install 'bin\mysqladmin.exe'
$overlay = Join-Path $PSScriptRoot 'ChatControlsResumeServer'
$adopt = Join-Path $overlay 'Adopt-ChatFamilySchema.ps1'
$tag = [Guid]::NewGuid().ToString('N')
$root = Join-Path $overlay ("FamilySchemaFixture-" + $tag)
$data = Join-Path $root 'data'
$pipe = 'CCEChat' + $tag.Substring(0, 12)
$common = @('--no-defaults', '--no-login-paths', '--protocol=PIPE', "--socket=$pipe", '--user=root')
New-Item -ItemType Directory -Path $data | Out-Null

function Read-Sql([string]$Statement) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $result = @($Statement | & $mysql @common --batch --raw --skip-column-names 2>&1)
        if ($LASTEXITCODE -ne 0) { throw ($result -join [Environment]::NewLine) }
        $result
    } finally {
        $ErrorActionPreference = $old
    }
}

function Start-Fixture {
    $script:fixtureProcess = Start-Process -FilePath $mysqld -ArgumentList @(
        '--no-defaults', '--skip-networking', '--enable-named-pipe', "--socket=$pipe", '--mysqlx=OFF',
        ('--basedir="' + $install + '"'), ('--datadir="' + $data + '"'),
        ('--log-error="' + (Join-Path $root 'Server.err') + '"')) -PassThru -WindowStyle Hidden
    for ($attempt = 0; $attempt -lt 40; $attempt++) {
        Start-Sleep -Milliseconds 500
        if ($script:fixtureProcess.HasExited) { throw "Fixture process exited. See $root\Server.err." }
        $old = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            & $mysqladmin @common ping 2>$null | Out-Null
            $ready = $LASTEXITCODE -eq 0
        } finally {
            $ErrorActionPreference = $old
        }
        if ($ready) { return }
    }
    throw "Fixture named pipe did not become ready. See $root\Server.err."
}

function Stop-Fixture {
    if ($script:fixtureProcess -and !$script:fixtureProcess.HasExited) {
        & $mysqladmin @common shutdown
        if ($LASTEXITCODE -ne 0 -or !$script:fixtureProcess.WaitForExit(15000)) { throw 'Could not shut down the isolated MySQL process.' }
    }
}

$initOptions = @('--no-defaults', '--initialize-insecure', ('--basedir="' + $install + '"'), ('--datadir="' + $data + '"'))
$init = Start-Process -FilePath $mysqld -ArgumentList $initOptions -Wait -PassThru -WindowStyle Hidden -RedirectStandardError (Join-Path $root 'Initialize.err')
if ($init.ExitCode -ne 0) { throw "Isolated initialization failed. See $root\Initialize.err." }

$backup = Join-Path $root 'BeforeAdoption.sql'
$reapplyBackup = Join-Path $root 'BeforeReapplication.sql'
try {
    Start-Fixture
    $null = Read-Sql @'
CREATE DATABASE chat_family;
CREATE TABLE chat_family.characters (UID INT UNSIGNED NOT NULL PRIMARY KEY, Name VARCHAR(15) NOT NULL) ENGINE=InnoDB;
INSERT INTO chat_family.characters VALUES (101,'FixtureOne'),(102,'FixtureTwo');
CREATE DATABASE chat_incompatible;
CREATE TABLE chat_incompatible.characters LIKE chat_family.characters;
CREATE TABLE chat_incompatible.cq_family (id INT NOT NULL PRIMARY KEY) ENGINE=InnoDB;
'@
    & $adopt -FixtureDirectory $root -Pipe $pipe -Schema chat_family -BackupFile $backup
    $null = Read-Sql @'
INSERT INTO chat_family.cq_family (id,name,leader_id,leader_name) VALUES (1,'FixtureClan',101,'FixtureOne');
INSERT INTO chat_family.cq_family_attr (id,family_id,`rank`) VALUES (101,1,100),(102,1,10);
'@
    & $adopt -FixtureDirectory $root -Pipe $pipe -Schema chat_family -BackupFile $reapplyBackup
    $membership = @(Read-Sql 'SELECT id,family_id,`rank` FROM chat_family.cq_family_attr ORDER BY id')
    if (($membership -join ';') -ne "101`t1`t100;102`t1`t10") { throw 'Reapplication changed test memberships.' }
    'PASS schema reapplication preserves test rows'

    $rejected = $false
    $invalidBackup = Join-Path $root 'RejectedSchema.sql'
    try {
        & $adopt -FixtureDirectory $root -Pipe $pipe -Schema chat_incompatible -BackupFile $invalidBackup
    } catch {
        if ($_.Exception.Message -ne 'Incompatible cq_family.id column type or nullability in chat_incompatible.') { throw }
        "PASS expected compatibility rejection: $($_.Exception.Message)"
        $rejected = $true
    }
    $otherTable = @(Read-Sql "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA='chat_incompatible' AND TABLE_NAME='cq_family_attr'")
    if (!$rejected -or (Test-Path -LiteralPath $invalidBackup) -or $otherTable.Count -ne 0) { throw 'Incompatible schema was modified or backed up.' }
    'PASS incompatible schema rejected before any DDL'

    $null = Read-Sql 'CREATE DATABASE chat_restore'
    $restore = Start-Process -FilePath $mysql -ArgumentList ($common + @('--database=chat_restore')) -Wait -PassThru -WindowStyle Hidden -RedirectStandardInput $backup -RedirectStandardError (Join-Path $root 'Restore.err')
    if ($restore.ExitCode -ne 0) { throw "Isolated backup restore failed. See $root\Restore.err." }
    $rows = @(Read-Sql 'SELECT UID,Name FROM chat_restore.characters ORDER BY UID')
    $familyTables = @(Read-Sql "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA='chat_restore' AND TABLE_NAME IN ('cq_family','cq_family_attr')")
    if (($rows -join ';') -ne "101`tFixtureOne;102`tFixtureTwo" -or $familyTables.Count -ne 0) { throw 'Restore does not reproduce the pre-adoption schema and rows.' }
    'PASS backup restored into a fresh schema with prior rows'

    Stop-Fixture
    Start-Fixture
    $after = @(Read-Sql 'SELECT id,family_id,`rank` FROM chat_family.cq_family_attr ORDER BY id')
    if (($after -join ';') -ne ($membership -join ';')) { throw 'Membership fixture rows changed across restart.' }
    'PASS adopted schema and membership fixture rows after restart'
} finally {
    Stop-Fixture
}
'PASS graceful shutdown of named-pipe-only fixture'
Get-FileHash -LiteralPath $backup, $reapplyBackup | ForEach-Object {
    'BACKUP_SHA256 {0} {1}' -f $_.Hash, (Split-Path -Leaf $_.Path)
}
"FIXTURE_DIRECTORY $root"
