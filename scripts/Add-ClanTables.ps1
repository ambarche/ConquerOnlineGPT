# Run by the owner through Add-ClanTables.cmd. Adds the three tables of the clans, only in the test realm: backup first,
# then checkpoints\albetros\Clan.sql. Nothing that is there already is changed.
# The root password is typed by the owner, goes only to the MySQL tools on this PC and is not written anywhere.
param([switch]$Plan, [switch]$GuildArsenal)
$ErrorActionPreference = 'Stop'; Set-StrictMode -Version Latest
$schema = 'ce_cp03_native5987_test'; $bin = 'C:\Program Files\MySQL\MySQL Server 8.4\bin'
$sql = Join-Path (Split-Path $PSScriptRoot) 'checkpoints\albetros\Clan.sql'
$backups = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'ClassicEvolution\CP03\DatabaseBackups' # outside git and outside the read-only folders
foreach ($file in "$bin\mysql.exe", "$bin\mysqldump.exe", $sql) { if (-not (Test-Path -LiteralPath $file)) { throw "Missing: $file" } }
$create = (([IO.File]::ReadAllText($sql) -split "`r?`n") | Where-Object { $_ -notmatch '^\s*--' }) -join "`n"
$parts = @($create -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
if ($parts.Count -ne 3 -or $parts[0] -notmatch '^CREATE TABLE clan \(' -or $parts[1] -notmatch '^CREATE TABLE clanmember \(' -or $parts[2] -notmatch '^CREATE TABLE clanrelation \(') { throw 'Clan.sql is not the expected three statements' }
if ($GuildArsenal) {
    $boost = "ADD COLUMN arsenal_boost VARCHAR(192) NOT NULL DEFAULT ''"
    $alterGuild = "ALTER TABLE guild ADD COLUMN arsenal_mask TINYINT UNSIGNED NOT NULL DEFAULT 0, ADD COLUMN arsenal_day DATE NULL, $boost;"
    if ($Plan) { "PLAN backup of $schema; $alterGuild"; exit 0 }
} elseif ($Plan) { "PLAN backup of $schema; CREATE TABLE clan, clanmember, clanrelation"; exit 0 }
if (Get-Process Albetros.Game, Albetros.Login -ErrorAction SilentlyContinue) { 'The servers are running. Press Stop Server in the launcher first, then start this again.'; exit 1 }
$secret = Read-Host 'MySQL root password' -AsSecureString
$word = (New-Object Net.NetworkCredential('', $secret)).Password; $secret.Dispose()
function Start-Tool([string]$program, [string]$more, [string]$text, [string]$to) {
    $i = New-Object Diagnostics.ProcessStartInfo; $i.FileName = "$bin\$program"
    $i.Arguments = "--no-defaults --protocol=TCP --host=127.0.0.1 --port=3306 --ssl-mode=REQUIRED --user=root $more"
    $i.UseShellExecute = $false; $i.RedirectStandardInput = $true; $i.RedirectStandardOutput = $true; $i.RedirectStandardError = $true
    $i.EnvironmentVariables['MYSQL_PWD'] = $word; $p = [Diagnostics.Process]::Start($i); $e = $p.StandardError.ReadToEndAsync()
    if ($to) { $s = [IO.File]::Open($to, 'CreateNew', 'Write', 'None'); $o = $p.StandardOutput.BaseStream.CopyToAsync($s) } else { $o = $p.StandardOutput.ReadToEndAsync() }
    if ($text) { $p.StandardInput.Write($text + "`n") }; $p.StandardInput.Close()
    # The copy first: when it fails (disk full), the tool would wait for ever for somebody to read.
    if ($to) { try { if (-not $o.Wait(240000)) { throw 'time' } } catch { $p.Kill(); throw 'The backup could not be written. Nothing was changed.' } finally { $s.Dispose() } }
    if (-not $p.WaitForExit(60000)) { $p.Kill(); throw "MySQL did not answer in time ($program). Close other windows that use this database and start this again." }
    if ($p.ExitCode) { $m = [regex]::Match($e.Result, 'ERROR (\d+)|error: (\d+)').Value; throw "MySQL refused ($program $m). Nothing more was done." }
    if (-not $to) { $o.Result.Trim() }
}
function Ask([string]$q) { Start-Tool 'mysql.exe' "--connect-timeout=10 --batch --raw --skip-column-names --database=$schema" ("SET SESSION lock_wait_timeout=20; " + $q) '' }
try {
    $ready = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('clan','clanmember','clanrelation') AND ENGINE='InnoDB';"
    if ((Ask 'SELECT DATABASE();') -ne $schema) { throw 'Wrong database' }
    # Tables that are there already stay as they are; after an interrupted run only the missing ones are made.
    $names = 'clan', 'clanmember', 'clanrelation'
    $have = @((Ask "SELECT LOWER(TABLE_NAME) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('clan','clanmember','clanrelation');") -split "`r?`n" | Where-Object { $_ })
    if ($GuildArsenal) {
        $columns = "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='guild' AND column_name IN ('arsenal_mask','arsenal_day');"
        $existing = Ask $columns
        $columns = $columns.Replace("'arsenal_day'", "'arsenal_day','arsenal_boost'")
        $total = Ask $columns
        if ($total -eq '3') { 'Arsenal columns already exist. Nothing changed.'; exit 0 }
        if ($existing -eq '2') { $alterGuild = "ALTER TABLE guild $boost;" }
        elseif ($total -ne '0') { throw 'Incomplete Arsenal schema. Nothing changed.' }
    } elseif ($have.Count -eq 3) { 'The tables of the clans are there already. Nothing was changed.'; exit 0 }
    $tables = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) NOT IN ('grounditemescrow','clan','clanmember','clanrelation','detaineditem');"
    if ((Ask $tables) -ne '42') { throw 'This is not the test realm that was expected (42 tables).' }
    [void][IO.Directory]::CreateDirectory($backups); $copy = Join-Path $backups ("{0}-{1:yyyyMMdd-HHmmss}-before-clans.sql" -f $schema, [DateTime]::UtcNow)
    if ($GuildArsenal) { $copy = $copy.Replace('-before-clans.sql','-before-guild.sql') }
    'Backup...'; Start-Tool 'mysqldump.exe' "--lock-tables --routines --events --triggers --no-tablespaces --set-gtid-purged=OFF --databases $schema" '' $copy
    if ((Get-Item -LiteralPath $copy).Length -lt 1MB -or -not (@(Get-Content -LiteralPath $copy -Tail 8) -match '^-- Dump completed on ')) { throw 'The backup is not complete. Nothing was changed.' }
    "Backup ready: $copy"
    if ($GuildArsenal) {
        [void](Ask $alterGuild)
        if ((Ask $columns) -ne '3') { throw 'Guild Arsenal columns not ready.' }
        'DONE. Guild Arsenal is ready. Start the server from the launcher.'
        exit 0
    }
    foreach ($n in 0..2) { if ($have -notcontains $names[$n]) { [void](Ask ($parts[$n] + ';')) } }
    if ((Ask $ready) -ne '3') { throw 'The tables are not ready.' }
    'DONE. The clans have their tables. Open the launcher and press Start Server.'
} catch { "STOPPED: $($_.Exception.Message)"; exit 1 } finally { $word = $null }
