param([switch]$PreflightOnly)
$ErrorActionPreference = 'Stop'
$activationLock = [IO.File]::Open((Join-Path $PSScriptRoot 'Activation.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
try {
$base = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\MOVEMENT-5517-01'
$old = 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-REUSE-MOVEMENT-02'
$stage = 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-REUSE-MOVEMENT-03'
$db = 'albetros_recovery_task02_20261129'
$dumpTool = 'C:\Program Files\MySQL\MySQL Server 8.4\bin\mysqldump.exe'
$evidence = $PSScriptRoot
$stopProof = Join-Path $evidence 'GracefulStop.log'
$oldLog = Join-Path $old 'launch-loopback5517.log'
$newLog = Join-Path $stage 'launch-loopback5517.log'
$newOwner = Join-Path $stage 'StartAlbetros.Loopback5517.exe'
$expected = "10000041`ttest`t1002`t529`t354`t0"

function Require-Hash([string]$path, [string]$hash) {
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $hash) {
        throw "Hash mismatch: $path"
    }
}
function TargetListeners {
    @(Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object {$_.LocalPort -in 5816,9959,9960})
}
function Assert-Stopped {
    if (@(Get-Process -Name Albetros.Game,Albetros.Login,StartAlbetros.Loopback5517,OpenConquer.Client -ErrorAction SilentlyContinue).Count -or @(TargetListeners).Count) {
        throw 'Expected all game processes stopped and target ports free. No process was terminated.'
    }
}
function Read-CharacterFromDump([string]$path) {
    if (!(Get-Content -LiteralPath $path -Tail 10 | Select-String -SimpleMatch '-- Dump completed on')) {
        throw 'Dump completion marker missing.'
    }
    $found = $null
    $pattern = '^INSERT INTO `characters` \((?<cols>[^)]*)\) VALUES \((?<vals>.*)\);$'
    # mysqldump --complete-insert --skip-extended-insert: exactly one tuple per line.
    foreach ($hit in (Select-String -LiteralPath $path -Encoding UTF8 -Pattern '^INSERT INTO `characters` ')) {
        $m = [regex]::Match($hit.Line, $pattern)
        if (!$m.Success) { throw 'Unexpected characters INSERT format; do not start server.' }
        $cols = @($m.Groups['cols'].Value.Split(',') | ForEach-Object { $_.Trim().Trim([char]96) })
        $raw = $m.Groups['vals'].Value
        $tokens = [regex]::Matches($raw, "\G(?<v>'(?:\\.|''|[^'\\])*'|[^,'\r\n]+)(?:,|$)")
        $consumed = 0
        foreach ($token in $tokens) { $consumed += $token.Length }
        if ($consumed -ne $raw.Length -or $tokens.Count -ne $cols.Count) { throw 'Invalid characters row in dump.' }
        $values = @{}
        for ($j = 0; $j -lt $cols.Count; $j++) {
            if ($values.ContainsKey($cols[$j])) { throw 'Duplicate dump column.' }
            $values[$cols[$j]] = $tokens[$j].Groups['v'].Value.Trim()
        }
        if ($values['UID'] -ne '10000041') { continue }
        if ($null -ne $found) { throw 'Duplicate target character row.' }
        foreach ($key in 'UID','Name','Map','X','Y','Online','Language','Donation') {
            if (!$values.ContainsKey($key)) { throw "Missing dump column: $key" }
        }
        if ($values['Name'] -ne "'test'") { throw 'Character identity mismatch.' }
        foreach ($key in 'Map','X','Y','Online') {
            if ($values[$key] -notmatch '^\d+$') { throw "Invalid numeric dump field: $key" }
        }
        $found = @($values['UID'],'test',$values['Map'],$values['X'],$values['Y'],$values['Online']) -join "`t"
    }
    if ($null -eq $found) { throw 'Target character missing in database backup.' }
    return $found
}
function Verify-Backup([string]$dir) {
    $receipt = Get-Content -LiteralPath (Join-Path $dir 'BackupReceipt.json') -Raw | ConvertFrom-Json
    $file = Join-Path $dir 'RecoveryDatabase.sql'
    if ($receipt.Database -ne $db -or $receipt.StopEvidenceSHA256 -ne (Get-FileHash -LiteralPath $stopProof).Hash -or
        $receipt.BackupComplete -ne $true -or $receipt.Character -ne $expected) { throw 'Backup receipt does not match this shutdown.' }
    Require-Hash $file $receipt.SHA256
    if ((Get-Item -LiteralPath $file).Length -ne $receipt.Bytes -or (Read-CharacterFromDump $file) -ne $expected) { throw 'Backup character mismatch.' }
    return $file
}
function Assert-NewRuntime {
    $g = @(Get-Process -Name Albetros.Game -ErrorAction SilentlyContinue)
    $l = @(Get-Process -Name Albetros.Login -ErrorAction SilentlyContinue)
    $o = @(Get-Process -Name StartAlbetros.Loopback5517 -ErrorAction SilentlyContinue)
    if ($g.Count -ne 1 -or $l.Count -ne 1 -or $o.Count -ne 1 -or
        $g[0].Path -ne (Join-Path $stage 'Albetros.Game\bin\Debug\Albetros.Game.exe') -or
        $l[0].Path -ne (Join-Path $stage 'Albetros.Login\bin\Debug\Albetros.Login.exe') -or $o[0].Path -ne $newOwner) {
        throw 'Unexpected new runtime process ownership.'
    }
    if (!(Test-Path -LiteralPath $newLog) -or !(Get-Content -LiteralPath $newLog | Select-String -SimpleMatch 'STARTUP_PASS Game 5816; Login 9959/9960')) {
        throw 'New runtime startup not confirmed.'
    }
    $ports = @(TargetListeners)
    foreach ($port in 5816,9959,9960) {
        $pidExpected = if ($port -eq 5816) {$g[0].Id} else {$l[0].Id}
        if (@($ports | Where-Object {$_.LocalPort -eq $port -and $_.OwningProcess -eq $pidExpected -and $_.LocalAddress -eq '127.0.0.1'}).Count -ne 1) {
            throw "Listener ownership mismatch: $port"
        }
    }
    Require-Hash $g[0].Path '109FC8CCC919B1071714FEF005BB1051D0D243BF01B05982A46AB15DCC8622A7'
    return [ordered]@{Runtime=$stage;GamePID=$g[0].Id;LoginPID=$l[0].Id;LauncherPID=$o[0].Id;StartupPass=$true;LiveMovementVerified=$false}
}
Require-Hash $newOwner '0F74AC8C35630EE97BC45E7DBE06ACA68D339535923EB2ADBF5444982A90E97F'
Require-Hash (Join-Path $stage 'Albetros.Game\bin\Debug\Albetros.Game.exe') '109FC8CCC919B1071714FEF005BB1051D0D243BF01B05982A46AB15DCC8622A7'
Require-Hash (Join-Path $stage 'Albetros.Login\bin\Debug\Albetros.Game.exe') '109FC8CCC919B1071714FEF005BB1051D0D243BF01B05982A46AB15DCC8622A7'
Require-Hash (Join-Path $old 'Albetros.Game\bin\Debug\Albetros.Game.exe') 'A22C29C6C67C5075CD129D6401910BC2BFDD13425BD1BCD0AAF15066D2D650B1'
Require-Hash (Join-Path $base 'Candidate\OpenConquer.Client.dll') 'ADDFD0C9BBD16BBC851A1367A3B0E63D9459AF7508A4414ABFC21FDB2D462C36'
Require-Hash (Join-Path $base 'Candidate\OpenConquer.Rendering.dll') '78D060BBF847EC36F6DC10017A27EAEEE50E83D0818D1C77B1E80AF9F3649D3C'
Require-Hash 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-03-AvailableMaps\manifest.json' '9BCDBC52BC6BB984CA6C01E78043501DCE7110770A6323F63948805BA2717A94'
$oldOwner = Join-Path $old 'StartAlbetros.Loopback5517.exe'
Require-Hash $oldOwner '0272B3799D0F125F60317BFFE1C22082C25376F26B26B621F5084B1C94688FFA'
$lastRun = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\REUSE-MOVEMENT-01\Deployment\WorldEntryRuns\20261209-193202-687'
$exitInfo = Get-Content -LiteralPath (Join-Path $lastRun 'Exit.json') -Raw | ConvertFrom-Json
$lastPosition = Get-Content -LiteralPath (Join-Path $lastRun 'Client-WorldEntry.log') | Where-Object { $_ -match '^CCE_WALK server_position=' } | Select-Object -Last 1
if ($exitInfo.ExitCode -ne 0 -or $lastPosition -ne 'CCE_WALK server_position=529,354') { throw 'Previous clean client exit/position evidence differs; review first.' }
$before = $expected
& $newOwner --loopback-check
if ($LASTEXITCODE -ne 0) { throw 'Staged integrity check failed.' }
if ((Get-Service -Name MySQL84).Status -ne 'Running') { throw 'MySQL service not running.' }
if (Get-Process -Name OpenConquer.Client -ErrorAction SilentlyContinue) { throw 'Close existing client normally first.' }
$g = @(Get-Process -Name Albetros.Game -ErrorAction SilentlyContinue)
$l = @(Get-Process -Name Albetros.Login -ErrorAction SilentlyContinue)
$o = @(Get-Process -Name StartAlbetros.Loopback5517 -ErrorAction SilentlyContinue)
$oldRunning = $o.Count -eq 1 -and $o[0].Path -eq $oldOwner
if ($oldRunning) {
    if ($g.Count -ne 1 -or $l.Count -ne 1 -or $g[0].Path -ne (Join-Path $old 'Albetros.Game\bin\Debug\Albetros.Game.exe') -or
        $l[0].Path -ne (Join-Path $old 'Albetros.Login\bin\Debug\Albetros.Login.exe') -or $o[0].SessionId -ne [Diagnostics.Process]::GetCurrentProcess().SessionId) {
        throw 'Unexpected original runtime ownership.'
    }
    if ((Test-Path -LiteralPath $stopProof) -or (Test-Path -LiteralPath $newLog)) { throw 'Prior activation evidence exists while original runtime is running; review before proceeding.' }
    $ids = @($g[0].Id,$l[0].Id,$o[0].Id)
    if (@(Get-NetTCPConnection -State Established -ErrorAction SilentlyContinue | Where-Object {$_.OwningProcess -in $ids -and $_.LocalPort -in 5816,9959,9960}).Count) { throw 'Active player connections; no stop requested.' }
    $oldTail = Get-Content -LiteralPath $oldLog -Tail 1
    if ($oldTail -notmatch '^2026-12-09T18:34:11.*Client disconnection$') { throw 'Server log has changed since last verified client exit; review before stop.' }
    'REUSE_PREFLIGHT_PASS: original runtime active, no client, staged pins verified.'
    if ($PreflightOnly) { return }
    if ((Read-Host 'Type ACTIVATE to gracefully stop the previous 5517 runtime') -ne 'ACTIVATE') { throw 'Cancelled; runtime unchanged.' }
    if (Get-Process -Name OpenConquer.Client -ErrorAction SilentlyContinue) { throw 'Client started during preflight.' }
    if (@(Get-NetTCPConnection -State Established -ErrorAction SilentlyContinue | Where-Object {$_.OwningProcess -in $ids -and $_.LocalPort -in 5816,9959,9960}).Count) { throw 'Active player connection appeared.' }
    if ((Get-Content -LiteralPath $oldLog -Tail 1) -ne $oldTail) { throw 'Original runtime log changed during preflight.' }
    & $oldOwner --stop-local
    if ($LASTEXITCODE -ne 0) { throw 'Graceful stop request failed.' }
    $deadline = (Get-Date).AddSeconds(135)
    do {
        Start-Sleep -Milliseconds 500
        $remaining = @(Get-Process -Id $ids -ErrorAction SilentlyContinue)
    } while ($remaining.Count -gt 0 -and (Get-Date) -lt $deadline)
    Assert-Stopped
}
# Recover confirmed shutdown from the original log, including retry after a failed credential prompt.
$all = @(Get-Content -LiteralPath $oldLog)
$lastDisconnect = -1
for ($i=0; $i -lt $all.Count; $i++) { if ($all[$i] -match '^2026-12-09T18:34:11.*Client disconnection$') { $lastDisconnect=$i } }
if ($lastDisconnect -lt 0 -or $lastDisconnect -ge $all.Count-1) { throw 'No shutdown after the verified session.' }
$proof = @($all | Select-Object -Skip ($lastDisconnect+1))
if (!($proof -match 'Game: GRACEFUL_STOP_PASS$') -or !($proof -match 'GAME_GRACEFUL_STOP_CONFIRMED$') -or
    $proof[-1] -notmatch 'GAME_GRACEFUL_STOP_CONFIRMED$' -or ($proof -match 'phase=connect|STARTUP_PASS|GRACEFUL_STOP_UNCONFIRMED|GRACEFUL_STOP_TIMEOUT')) {
    throw 'Original graceful shutdown evidence not confirmed.'
}
if (Test-Path -LiteralPath $stopProof) {
    if (($proof -join "`n") -ne ((Get-Content -LiteralPath $stopProof) -join "`n")) { throw 'Shutdown evidence changed.' }
} elseif (!$PreflightOnly) {
    $proof | Set-Content -LiteralPath $stopProof -Encoding UTF8
}
'GRACEFUL_STOP_CONFIRMED'
$runs = Join-Path $PSScriptRoot 'ResumeRuns'
$prior = @(Get-ChildItem -LiteralPath $runs -Directory -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'BackupReceipt.json') })
$alreadyRunning = @(Get-Process -Name Albetros.Game,Albetros.Login,StartAlbetros.Loopback5517 -ErrorAction SilentlyContinue).Count -gt 0
if ($alreadyRunning) {
    $activation = Assert-NewRuntime
    if (!$prior.Count) { throw 'New runtime running without a recorded backup; review before client launch.' }
    # When the new server is live, validate the historical backup, not current character coordinates.
    $run = $prior[0].FullName
    $null = Verify-Backup $run
    if ($PreflightOnly) { 'PAIRED_RUNTIME_PREFLIGHT_PASS'; return }
} else {
    Assert-Stopped
    if (Test-Path -LiteralPath $newLog) { throw 'New runtime has a prior startup log; review before another activation.' }
    'RESUME_PREFLIGHT_PASS: original server stopped; no second shutdown necessary.'
    if ($PreflightOnly) { return }
    if ($prior.Count) {
        $run = $prior[0].FullName
        $null = Verify-Backup $run
        'VERIFIED_BACKUP_REUSED'
    } else {
        $run = Join-Path $runs (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
        New-Item -ItemType Directory -Path $run -Force | Out-Null
        # Restrict backup and receipts to the current Windows user and SYSTEM.
        $acl = New-Object System.Security.AccessControl.DirectorySecurity
        $acl.SetAccessRuleProtection($true,$false)
        foreach ($sid in @([Security.Principal.WindowsIdentity]::GetCurrent().User, (New-Object Security.Principal.SecurityIdentifier('S-1-5-18')))) {
            $rule = New-Object Security.AccessControl.FileSystemAccessRule($sid,'FullControl','ContainerInherit,ObjectInherit','None','Allow')
            $acl.AddAccessRule($rule)
        }
        Set-Acl -LiteralPath $run -AclObject $acl
        $backup = Join-Path $run 'RecoveryDatabase.sql'
        Assert-Stopped
        Write-Host 'Enter MySQL ROOT password ONCE for the local offline database backup.'
        & $dumpTool --protocol=TCP --host=127.0.0.1 --ssl-mode=REQUIRED --user=root -p --single-transaction --routines --events --triggers --no-tablespaces --set-gtid-purged=OFF --complete-insert --skip-extended-insert --hex-blob "--result-file=$backup" --databases $db
        if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $backup) -or (Get-Item -LiteralPath $backup).Length -eq 0) { throw 'Database backup failed. Re-run resume; no server was started.' }
        Assert-Stopped
        $saved = Read-CharacterFromDump $backup
        if ($saved -ne $before) { throw 'Post-shutdown database character differs from last confirmed server-position log. Backup retained; no server started.' }
        $saved | Set-Content -LiteralPath (Join-Path $run 'CharacterAfter.tsv') -Encoding UTF8
        [ordered]@{Database=$db;Bytes=(Get-Item -LiteralPath $backup).Length;SHA256=(Get-FileHash -LiteralPath $backup).Hash;Character=$saved;StopEvidenceSHA256=(Get-FileHash -LiteralPath $stopProof).Hash;BackupComplete=$true;GracefulStop=$true;PersistenceVerified=$true} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'BackupReceipt.json') -Encoding UTF8
        'DATABASE_BACKUP_PASS'
        'PERSISTENCE_AFTER_PASS'
    }
    Assert-Stopped
    Write-Host 'In the NEW server window type TEST, then the existing RUNTIME MySQL password ONCE.'
    $launch = Start-Process -FilePath $newOwner -WorkingDirectory $stage -ArgumentList '--loopback' -PassThru
    $null = $launch.Handle
    $deadline = (Get-Date).AddMinutes(5)
    $ready = $false
    do {
        Start-Sleep -Seconds 1
        if ($launch.HasExited) { throw 'Server launcher exited. If password was wrong, rerun this resume command; valid backup is retained.' }
        if (Test-Path -LiteralPath $newLog) {
            $ready = [bool](Get-Content -LiteralPath $newLog -Tail 40 | Select-String -SimpleMatch 'STARTUP_PASS Game 5816; Login 9959/9960')
        }
    } while (!$ready -and (Get-Date) -lt $deadline)
    if (!$ready) { throw 'Startup not confirmed; inspect new server console. No process was killed.' }
    $activation = Assert-NewRuntime
}
$activation | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'ActivationReceipt.json') -Encoding UTF8
'PAIRED_SERVER_STARTUP_PASS'
& (Join-Path $PSScriptRoot 'Start-ReuseWorldClient.ps1')
exit $LASTEXITCODE
} finally { $activationLock.Dispose() }
