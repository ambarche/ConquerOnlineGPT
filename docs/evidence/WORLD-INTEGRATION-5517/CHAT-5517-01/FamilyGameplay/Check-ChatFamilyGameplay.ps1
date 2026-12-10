param(
    [Parameter(Mandatory)][string]$FixtureDirectory,
    [ValidatePattern('^chat_gameplay_[0-9a-f]{12}$')][string]$ResumeSchema
)
$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$overlay = Join-Path $base 'ChatControlsResumeServer'
$adopt = Join-Path $overlay 'Adopt-ChatFamilySchema.ps1'
$root = (Get-Item -LiteralPath $FixtureDirectory).FullName
if ((Split-Path -Parent $root) -ine $overlay -or (Split-Path -Leaf $root) -notmatch '^FamilySchemaFixture-[0-9a-f]{32}$') {
    throw 'Select the isolated Family fixture directory from the schema receipt.'
}
$data = (Get-Item -LiteralPath (Join-Path $root 'data')).FullName
if (!(Test-Path -LiteralPath (Join-Path $data 'auto.cnf'))) { throw 'Isolated fixture data directory is missing.' }
$receipt = Get-Content -Raw -LiteralPath "$overlay\Build-Family\CandidateReceipt.json" | ConvertFrom-Json
$game = Join-Path $receipt.Runtime 'Albetros.Game\bin\Debug\Albetros.Game.exe'
if ((Get-FileHash -LiteralPath $game).Hash -ne $receipt.GameSHA256) { throw 'Staged Game hash differs from its receipt.' }
$x86 = Join-Path $env:WINDIR 'SysWOW64\WindowsPowerShell\v1.0\powershell.exe'
$tag = [Guid]::NewGuid().ToString('N').Substring(0, 12)
$schema = if ($ResumeSchema) { $ResumeSchema } else { "chat_gameplay_$tag" }
$pipe = "CCEChat$tag"
$install = 'C:\Program Files\MySQL\MySQL Server 8.4'
$mysqld = Join-Path $install 'bin\mysqld.exe'
$mysql = Join-Path $install 'bin\mysql.exe'
$admin = Join-Path $install 'bin\mysqladmin.exe'
$common = @('--no-defaults', '--no-login-paths', '--protocol=PIPE', "--socket=$pipe", '--user=root')

function Start-GameplayFixture {
    $serverLog = Join-Path $root "FamilyGameplay-$tag.err"
    $script:instance = Start-Process -FilePath $mysqld -ArgumentList @(
        '--no-defaults', '--skip-networking', '--enable-named-pipe', "--socket=$pipe", '--mysqlx=OFF',
        ('--basedir="' + $install + '"'), ('--datadir="' + $data + '"'), ('--log-error="' + $serverLog + '"')) -PassThru -WindowStyle Hidden
    for ($attempt = 0; $attempt -lt 40; $attempt++) {
        Start-Sleep -Milliseconds 500
        if ($script:instance.HasExited) { throw "Fixture process exited. See $serverLog." }
        $old = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            & $admin @common ping 2>$null | Out-Null
            $ready = $LASTEXITCODE -eq 0
        } finally { $ErrorActionPreference = $old }
        if ($ready) { return }
    }
    throw "Family fixture named pipe did not become ready. See $serverLog."
}
function Stop-GameplayFixture {
    if ($script:instance -and !$script:instance.HasExited) {
        & $admin @common shutdown
        if ($LASTEXITCODE -ne 0 -or !$script:instance.WaitForExit(15000)) { throw 'Could not shut down the isolated Family fixture.' }
    }
}

try {
    Start-GameplayFixture
    $actualData = & $mysql @common --batch --raw --skip-column-names -e "SELECT @@GLOBAL.datadir"
    if ($LASTEXITCODE -ne 0 -or [IO.Path]::GetFullPath($actualData).TrimEnd('\', '/') -ine $data) {
        throw 'Unexpected data directory for the Family gameplay fixture.'
    }
    $probe = Join-Path $base 'ChatFamilyGameplayProbe.ps1'
    if ($ResumeSchema) {
        & $x86 -NoProfile -ExecutionPolicy Bypass -File $probe -Game $game -Pipe $pipe -Schema $schema -AfterRestart
        if ($LASTEXITCODE -ne 0) { throw 'Family gameplay restart probe failed.' }
    } else {
        $sql = "CREATE DATABASE $schema;`nUSE $schema;`n" + @'
CREATE TABLE characters (
  UID INT UNSIGNED NOT NULL PRIMARY KEY,
  Name VARCHAR(18) NOT NULL UNIQUE,
  Spouse VARCHAR(18) NOT NULL DEFAULT 'None',
  Level TINYINT UNSIGNED NOT NULL,
  Money INT NOT NULL DEFAULT 1000000
) ENGINE=InnoDB;
INSERT INTO characters (UID,Name,Spouse,Level) VALUES
 (101,'FixtureOne','None',50),(102,'FixtureTwo','FixtureMate',50),(103,'FixtureMate','FixtureTwo',50),
 (104,'FixtureLeadB','None',50),(105,'FixtureLow','None',49),(106,'FixtureRace','None',50),
 (110,'FixtureTen','None',50),(111,'FixtureEleven','None',50),(112,'FixtureTwelve','None',50),
 (113,'FixtureThirteen','None',50),(114,'FixtureFourteen','None',50),(115,'FixtureFifteen','None',50);
'@
        $sql | & $mysql @common
        if ($LASTEXITCODE -ne 0) { throw 'Could not seed isolated Family gameplay identities.' }
        & $adopt -FixtureDirectory $root -Pipe $pipe -Schema $schema -BackupFile (Join-Path $root "BeforeGameplay-$tag.sql")
        & $x86 -NoProfile -ExecutionPolicy Bypass -File $probe -Game $game -Pipe $pipe -Schema $schema
        if ($LASTEXITCODE -ne 0) { throw 'Family gameplay probe failed.' }
        Stop-GameplayFixture
        Start-GameplayFixture
        & $x86 -NoProfile -ExecutionPolicy Bypass -File $probe -Game $game -Pipe $pipe -Schema $schema -AfterRestart
        if ($LASTEXITCODE -ne 0) { throw 'Family gameplay restart probe failed.' }
    }
} finally {
    Stop-GameplayFixture
}
'PASS Family gameplay fixture shut down gracefully'
"ISOLATED_GAMEPLAY_SCHEMA $schema"
