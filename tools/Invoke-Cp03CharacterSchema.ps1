# CP03 character-load prerequisites. Default: offline plan/fixture; -Interactive: isolated migration.
[CmdletBinding()]
param([switch]$Interactive)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root='D:\CQ GPT'
$validation=Join-Path $root 'Albetros-Validation'
$work=Join-Path $validation 'SessionIntegration-20261209\LauncherCandidate\CP03'
$schema='ce_cp03_native5987_test'
$user='ce_cp03_local'
$mysql='C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe'
$dump='C:\Program Files\MySQL\MySQL Server 8.4\bin\mysqldump.exe'
$utf=New-Object Text.UTF8Encoding($false)
$state=[ordered]@{Status='UNVERIFIED';Step='Preflight';Fixture='NOT_RUN';Schema='NOT_CHECKED';Backup='NOT_RUN';Migration='NOT_RUN';Reason=''}
$runtimeSecret=$null;$adminSecret=$null
$null=New-Item -ItemType Directory -Force -Path $work
function Fail([string]$code){throw [InvalidOperationException]::new($code)}
function HashFile([string]$p){if(!(Test-Path -LiteralPath $p -PathType Leaf)){Fail 'INPUT_MISSING'};(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash}
function Save-Result{
    $json=$state|ConvertTo-Json -Compress
    [IO.File]::WriteAllText((Join-Path $work 'character-schema-result.json'),$json,$utf)
    $json
}
function Assert-Stopped {
    if(@(Get-NetTCPConnection -State Listen -ErrorAction Stop|Where-Object LocalPort -in 5816,9959,9960).Count){Fail 'PORT_IN_USE'}
    $processes=@(Get-CimInstance Win32_Process -Filter "Name='Albetros.Game.exe' OR Name='Albetros.Login.exe' OR Name='ClassicEvolution.IntegratedLauncher.exe'")
    if($processes.Count){Fail 'SERVER_PROCESS_PRESENT'}
}
function Read-Secret([string]$prompt){
    $s=Read-Host $prompt -AsSecureString
    try{[Net.NetworkCredential]::new('',$s).Password}finally{$s.Dispose()}
}
function Invoke-Db([string]$identity,[string]$secret,[string]$sql,[string]$backupPath=''){
    if($identity -notin @($user,'root') -or [string]::IsNullOrEmpty($secret)){Fail 'CREDENTIAL_REQUIRED'}
    $i=New-Object Diagnostics.ProcessStartInfo
    $i.FileName=if($backupPath){$dump}else{$mysql}
    $i.Arguments="--no-defaults --no-login-paths --protocol=TCP --host=127.0.0.1 --port=3306 --ssl-mode=REQUIRED --user=$identity"
    if($backupPath){
        if($identity -ne 'root'){Fail 'BACKUP_IDENTITY_REJECTED'}
        # Lock only target tables (legacy seed includes nontransactional tables).
        # No global lock, no all-databases, no system schemas or grants exported.
        $i.Arguments+=" --lock-tables --routines --events --triggers --no-tablespaces --set-gtid-purged=OFF --column-statistics=0 --databases $schema"
    }else{$i.Arguments+=" --batch --raw --skip-column-names --binary-mode --default-character-set=utf8mb4 --database=$schema"}
    $i.UseShellExecute=$false;$i.RedirectStandardInput=$true;$i.RedirectStandardOutput=$true;$i.RedirectStandardError=$true
    $i.EnvironmentVariables['MYSQL_PWD']=$secret
    $p=New-Object Diagnostics.Process;$p.StartInfo=$i
    $stream=$null;$started=$false
    try{
        if(!$p.Start()){Fail 'MYSQL_PROCESS_START_FAILED'}
        $started=$true;$i.EnvironmentVariables.Remove('MYSQL_PWD')
        $err=$p.StandardError.ReadToEndAsync()
        if($backupPath){
            $stream=[IO.File]::Open($backupPath,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
            $out=$p.StandardOutput.BaseStream.CopyToAsync($stream)
        }else{$out=$p.StandardOutput.ReadToEndAsync()}
        if(!$backupPath){
            $bytes=$utf.GetBytes($sql+[Environment]::NewLine)
            $p.StandardInput.BaseStream.Write($bytes,0,$bytes.Length)
        }
        $p.StandardInput.Close()
        if(!$p.WaitForExit(240000)){$p.Kill();$p.WaitForExit();Fail 'MYSQL_TIMEOUT'}
        if($backupPath){$out.GetAwaiter().GetResult();$stream.Flush()}else{$stdout=$out.GetAwaiter().GetResult()}
        $stderr=$err.GetAwaiter().GetResult()
        if($p.ExitCode -ne 0){
            if($stderr -match '\bERROR\s+([0-9]+)\b'){Fail ('MYSQL_ERROR_'+$Matches[1])}
            if($stderr -match '\bGot error:\s*([0-9]+)\b'){Fail ('MYSQL_ERROR_'+$Matches[1])}
            Fail 'MYSQL_COMMAND_FAILED'
        }
        if(!$backupPath){return $stdout.Trim()}
    }finally{
        if($started -and !$p.HasExited){$p.Kill();$p.WaitForExit()}
        if($stream){$stream.Dispose()}
        $p.Dispose()
    }
}
function Get-Action([string[]]$columns,[long[]]$counts){
    $expected=@('C:donation:bigint:0:NO:0','C:language:varchar:8:NO:xxx')
    if($columns.Count -eq 2 -and !@(Compare-Object ($expected|Sort-Object) ($columns|Sort-Object) -CaseSensitive).Count){return 'ALREADY_MATCHES'}
    if($columns.Count){Fail 'CHARACTER_SCHEMA_PARTIAL_OR_INCOMPATIBLE'}
    if($counts.Count -ne 4 -or @($counts|Where-Object {$_ -ne 0}).Count){Fail 'NONEMPTY_REALM_REVIEW_REQUIRED'}
    'MIGRATE'
}
try{
    $review=Join-Path $validation 'SessionIntegration-20261209\WORLD-INTEGRATION-01\CharacterSchema.review.sql'
    if((HashFile $review) -ne '450E064F1A8F632042DEF5F48CC73CCBFC9202021573386FB16C3763A464EE3D'){Fail 'MIGRATION_REVIEW_HASH_MISMATCH'}
    $seed=Join-Path $validation 'PORT-02-DatabaseSetup-20261129\Initialize-NewRealm.sql'
    if((HashFile $seed) -ne 'DBB13DA6405583084F230A99E5D5FA9C6AC364549B75DAC4CB9562EFB3B3C568'){Fail 'SQL_SOURCE_HASH_MISMATCH'}
    $seedText=[IO.File]::ReadAllText($seed)
    $objects=@([regex]::Matches($seedText,'(?im)^\s*CREATE TABLE\s+\x60?([A-Za-z0-9_]+)\x60?')|ForEach-Object {'T:'+$_.Groups[1].Value})
    $routines=@([regex]::Matches($seedText,'(?im)^\s*CREATE PROCEDURE\s+\x60?([A-Za-z0-9_]+)\x60?')|ForEach-Object {'P:'+$_.Groups[1].Value})
    if($objects.Count -ne 42 -or $routines.Count -ne 19){Fail 'SQL_SOURCE_OBJECT_COUNT_MISMATCH'}
    $expected=@($objects+$routines|Sort-Object)
    foreach($role in 'Game','Login'){
        foreach($name in @("config_$($env:COMPUTERNAME).cfg",'config_default.cfg')){
            $path=Join-Path $root "Albetros1.1 source\Albetros.$role\bin\Debug\$name"
            $matches=@(Select-String -LiteralPath $path -Pattern '^String:Database.Name = ([A-Za-z0-9_]+)$')
            if($matches.Count -ne 1){Fail 'ACTIVE_SCOPE_CONFIG_INVALID'}
            if($matches[0].Matches[0].Groups[1].Value -eq $schema){Fail 'ACTIVE_SCHEMA_REJECTED'}
        }
    }
    if($schema -notmatch '^ce_cp03_[a-z0-9_]+_test$' -or $schema -in @('5310','albetros_recovery_task02_20261129')){Fail 'SCHEMA_SCOPE_REJECTED'}
    foreach($p in @($mysql,$dump)){if(!(Test-Path -LiteralPath $p -PathType Leaf)){Fail 'MYSQL_TOOL_MISSING'}}
    $state.Step='Fixture'
    if((Get-Action @() @(0,0,0,0)) -ne 'MIGRATE'){Fail 'FIXTURE_FAILED'}
    if((Get-Action @('C:donation:bigint:0:NO:0','C:language:varchar:8:NO:xxx') @(1,1,0,0)) -ne 'ALREADY_MATCHES'){Fail 'FIXTURE_FAILED'}
    try{$null=Get-Action @('C:language:varchar:8:NO:xxx') @(0,0,0,0);Fail 'FIXTURE_FAILED'}catch{if($_.Exception.Message -ne 'CHARACTER_SCHEMA_PARTIAL_OR_INCOMPATIBLE'){throw}}
    try{$null=Get-Action @() @(0,1,0,0);Fail 'FIXTURE_FAILED'}catch{if($_.Exception.Message -ne 'NONEMPTY_REALM_REVIEW_REQUIRED'){throw}}
    $state.Fixture='PASS:4'
    if(!$Interactive){$state.Status='PREPARED';$state.Step='Credentials';$state.Reason='PRIVATE_CREDENTIAL_REQUIRED';Save-Result;exit 0}
    Assert-Stopped
    $state.Step='RuntimeIdentity'
    $runtimeSecret=Read-Secret 'Existing isolated ce_cp03_local password'
    $identity=Invoke-Db $user $runtimeSecret "SELECT CONCAT(CURRENT_USER(),'|',DATABASE(),'|',CURRENT_ROLE());"
    if($identity -cne "$user@127.0.0.1|$schema|NONE"){Fail 'DB_IDENTITY_MISMATCH'}
    $objectSql="SELECT CONCAT('T:',TABLE_NAME) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_type='BASE TABLE'; SELECT CONCAT('P:',ROUTINE_NAME) FROM information_schema.routines WHERE routine_schema=DATABASE() AND routine_type='PROCEDURE';"
    $actual=@((Invoke-Db $user $runtimeSecret $objectSql) -split '\r?\n'|Sort-Object)
    if(@(Compare-Object $expected $actual -CaseSensitive).Count){Fail 'SCHEMA_OBJECT_MISMATCH'}
    $columnSql="SELECT CONCAT('C:',LOWER(COLUMN_NAME),':',CASE WHEN EXTRA<>'' OR (DATA_TYPE='bigint' AND (LOWER(COLUMN_TYPE) LIKE '%unsigned%' OR LOWER(COLUMN_TYPE) LIKE '%zerofill%')) THEN 'INVALID' ELSE LOWER(DATA_TYPE) END,':',COALESCE(CHARACTER_MAXIMUM_LENGTH,0),':',IS_NULLABLE,':',COALESCE(COLUMN_DEFAULT,'NULL')) FROM information_schema.columns WHERE table_schema=DATABASE() AND LOWER(TABLE_NAME)='characters' AND LOWER(COLUMN_NAME) IN ('language','donation');"
    $countSql='SELECT COUNT(*) FROM accounts; SELECT COUNT(*) FROM characters; SELECT COUNT(*) FROM nobility; SELECT COUNT(*) FROM dyna_rank_rec;'
    $state.Step='CharacterSchemaAudit'
    $columns=@((Invoke-Db $user $runtimeSecret $columnSql) -split '\r?\n'|Where-Object {$_})
    $counts=@((Invoke-Db $user $runtimeSecret $countSql) -split '\r?\n'|ForEach-Object {[long]$_})
    $action=Get-Action $columns $counts
    if($action -eq 'ALREADY_MATCHES'){
        $state.Status='PASS';$state.Step='Complete';$state.Schema='PASS';$state.Migration='ALREADY_MATCHES';Save-Result;exit 0
    }
    $state.Schema='LEGACY_COLUMNS_ABSENT'
    $state.Step='AdminCredential'
    $adminSecret=Read-Secret 'MySQL root password (one-time isolated backup and ALTER only)'
    $adminIdentity=Invoke-Db 'root' $adminSecret "SELECT CONCAT(CURRENT_USER(),'|',DATABASE(),'|',CURRENT_ROLE());"
    if($adminIdentity -notmatch ('^root@[^|]+\|'+[regex]::Escape($schema)+'\|NONE$')){Fail 'ADMIN_IDENTITY_MISMATCH'}
    Assert-Stopped
    $state.Step='Backup'
    $backupDir=Join-Path $work 'PrivateDatabaseBackups'
    $null=New-Item -ItemType Directory -Force -Path $backupDir
    $backup=Join-Path $backupDir ($schema+'-'+[DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')+'.sql')
    Invoke-Db 'root' $adminSecret '' $backup
    $f=Get-Item -LiteralPath $backup
    if($f.Length -lt 1024){Fail 'BACKUP_EMPTY'}
    $backupTail=Get-Content -LiteralPath $backup -Tail 8
    if(!@($backupTail -match '^-- Dump completed on ').Count){Fail 'BACKUP_INCOMPLETE'}
    $state.Backup='PASS';$state['BackupSHA256']=HashFile $backup
    Assert-Stopped
    $state.Step='BeforeAlter'
    $cols=@((Invoke-Db 'root' $adminSecret $columnSql) -split '\r?\n'|Where-Object {$_})
    $counts=@((Invoke-Db 'root' $adminSecret $countSql) -split '\r?\n'|ForEach-Object {[long]$_})
    if((Get-Action $cols $counts) -ne 'MIGRATE'){Fail 'SCHEMA_CHANGED_AFTER_BACKUP'}
    $state.Step='AlterCharacter'
    $state.Migration='ATTEMPTED'
    $null=Invoke-Db 'root' $adminSecret ("ALTER TABLE "+$schema+".characters ADD COLUMN Language VARCHAR(8) NOT NULL DEFAULT 'xxx', ADD COLUMN Donation BIGINT NOT NULL DEFAULT 0;")
    $adminSecret=$null
    $state.Step='Readback'
    $cols=@((Invoke-Db $user $runtimeSecret $columnSql) -split '\r?\n'|Where-Object {$_})
    $actual=@((Invoke-Db $user $runtimeSecret $objectSql) -split '\r?\n'|Sort-Object)
    if((Get-Action $cols @(0,0,0,0)) -ne 'ALREADY_MATCHES' -or @(Compare-Object $expected $actual -CaseSensitive).Count){Fail 'POST_MIGRATION_SCHEMA_MISMATCH'}
    $state.Status='PASS';$state.Step='Complete';$state.Schema='PASS';$state.Migration='APPLIED';Save-Result
}catch{
    $state.Reason=if($_.Exception.Message -match '\A[A-Z][A-Z0-9_]+\z'){$_.Exception.Message}else{$state.Step.ToUpperInvariant()+'_FAILED'}
    Save-Result;exit 1
}finally{$runtimeSecret=$null;$adminSecret=$null}
