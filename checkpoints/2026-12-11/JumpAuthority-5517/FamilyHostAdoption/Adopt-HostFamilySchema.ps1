[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$schema='albetros_recovery_task02_20261129'
$base=Split-Path -Parent $PSScriptRoot
$runtime=Join-Path $base 'JumpAuthority-20261211\Runtime'
$backupRoot='D:\CQ GPT\Albetros-Validation\Task02-DatabaseRecovery-20261129'
$bin='C:\Program Files\MySQL\MySQL Server 8.4\bin'
$dump=Join-Path $bin 'mysqldump.exe'
$ddlPath=Join-Path $PSScriptRoot 'ClanMembership.review.sql'
$utf8=New-Object Text.UTF8Encoding($false)
function Assert-RealmStopped {
    if (@(Get-Process -Name Albetros.Game,Albetros.Login,StartAlbetros.Loopback5517,mysqldump -ErrorAction SilentlyContinue).Count -or
        @(Get-NetTCPConnection -State Listen -LocalPort 5816,9959,9960 -ErrorAction SilentlyContinue).Count) {
        throw 'Stop the realm and other dumps normally before schema adoption.'
    }
}
if ($env:COMPUTERNAME -ine 'AMBAROSKI' -or $PSScriptRoot -ine 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\ChatControlsResumeServer') {
    throw 'Host migration is restricted to the designated Ambaroski recovery realm.'
}
Assert-RealmStopped
if (!(Get-NetTCPConnection -State Listen -LocalPort 3306 -ErrorAction SilentlyContinue)) {throw 'Configured MySQL service is not listening.'}
if ((Get-AuthenticodeSignature -LiteralPath $dump).Status -ne 'Valid' -or
    (Get-FileHash -LiteralPath $dump).Hash -ne '9027AAACE2F94D823E5390156428B28518FF3C93E0B9B9970F7F886859C5EC06') {throw 'Reviewed mysqldump integrity failure.'}
if ((Get-FileHash -LiteralPath $ddlPath).Hash -ne 'D344771256FCFEB9BCBF98BED7790CD6A3C4033F5328E8D71F1B8137CD23B14A') {throw 'Reviewed Family DDL changed.'}
$provider=Join-Path $runtime 'MySql.Data.dll'
if ((Get-FileHash -LiteralPath $provider).Hash -ne '5A2B1859C64F4DB13705705E97F8437556C354A1C5FFD58A1CAFBCB56B22F347') {throw 'Reviewed MySQL provider integrity failure.'}
$null=[Reflection.Assembly]::LoadFrom($provider)
$builder=New-Object MySql.Data.MySqlClient.MySqlConnectionStringBuilder
$builder.Server='127.0.0.1';$builder.Port=3306;$builder.Database=$schema
$builder.UserID='root';$builder.SslMode=[MySql.Data.MySqlClient.MySqlSslMode]::Required
$builder.Pooling=$false;$builder.ConnectionTimeout=5
$secret=Read-Host 'MySQL root password (private, not the game/runtime password)' -AsSecureString
$ptr=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($secret)
try {$builder.Password=[Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr);$connection=New-Object MySql.Data.MySqlClient.MySqlConnection($builder.ConnectionString)}
finally {[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr);$builder.Password='';$secret.Dispose()}
function Read-FamilySql([string]$Statement) {
    $cmd=$connection.CreateCommand();$cmd.CommandText=$Statement;$cmd.CommandTimeout=30
    try {
        $reader=$cmd.ExecuteReader()
        try {
            while($reader.Read()){
                $fields=@(for($i=0;$i -lt $reader.FieldCount;$i++){if($reader.IsDBNull($i)){''}elseif($reader.GetValue($i) -is [bool]){[string][int]$reader.GetBoolean($i)}else{[string]$reader.GetValue($i)}})
                $fields -join [char]9
            }
        } finally {$reader.Dispose()}
    } finally {$cmd.Dispose()}
}
function Invoke-FamilyDdl([string]$Statement) {
    $cmd=$connection.CreateCommand();$cmd.CommandText=$Statement;$cmd.CommandTimeout=60
    try {$null=$cmd.ExecuteNonQuery()}finally{$cmd.Dispose()}
}
function Assert-Quiescent {
    Assert-RealmStopped
    if (@(Read-FamilySql "SELECT 1 FROM information_schema.PROCESSLIST WHERE DB='$schema' AND ID<>CONNECTION_ID()").Count) {throw 'Another session is using the recovery schema.'}
    if ((Read-FamilySql "SELECT COUNT(*) FROM information_schema.EVENTS WHERE EVENT_SCHEMA='$schema' AND STATUS='ENABLED'") -ne '0') {throw 'Enabled recovery events require reconciliation before backup.'}
}
$locked=$false
try {
    $connection.Open()
    $identity=@(Read-FamilySql 'SELECT DATABASE(),CURRENT_USER()')
    if ($identity.Count -ne 1 -or $identity[0] -notmatch ('^'+[regex]::Escape($schema)+'\troot@(?:localhost|127\.0\.0\.1)$')) {throw 'Unexpected recovery database or root identity.'}
    $tls=@(Read-FamilySql "SHOW SESSION STATUS LIKE 'Ssl_cipher'")
    if ($tls.Count -ne 1 -or ($tls[0] -split [char]9).Count -ne 2 -or !($tls[0] -split [char]9)[1]) {throw 'TLS not negotiated.'}
    if ((Read-FamilySql "SELECT GET_LOCK('CCE.FamilyAdoption.20261211',0)") -ne '1') {throw 'Another Family adoption holds the lock.'}
    $locked=$true
    if ((Read-FamilySql "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA='$schema' AND TABLE_NAME NOT IN ('cq_family','cq_family_attr')") -ne '42' -or
        (Read-FamilySql "SELECT COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA='$schema'") -ne '19') {throw 'Unexpected base schema inventory; no DDL applied.'}
    Assert-Quiescent
    . (Join-Path $PSScriptRoot 'Assert-ChatFamilySchema.ps1')
    $existing=@(Read-FamilySql "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA='$schema' AND TABLE_NAME IN ('cq_family','cq_family_attr') ORDER BY TABLE_NAME")
    if ($existing.Count -eq 2) {
        'FAMILY_SCHEMA_ALREADY_COMPATIBLE'
        return
    }
    Write-Host "Target: 127.0.0.1:3306 / $schema; existing compatible Family tables: $($existing.Count)."
    Write-Host 'Only missing Family tables will be created. No game data, grants or credentials will be changed.'
    if ((Read-Host 'Confirm no external schema writers or scheduled jobs. Type YES to back up and adopt') -cne 'YES') {throw 'Migration cancelled.'}
    Assert-Quiescent
    $dir=Join-Path $backupRoot ('FamilyAdoption-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    $null=New-Item -ItemType Directory -Path $dir
    # Backup may contain account data: limit access to this Windows user and SYSTEM.
    $acl=New-Object Security.AccessControl.DirectorySecurity
    $acl.SetAccessRuleProtection($true,$false)
    foreach($sid in @([Security.Principal.WindowsIdentity]::GetCurrent().User,(New-Object Security.Principal.SecurityIdentifier('S-1-5-18')))){
        $rule=New-Object Security.AccessControl.FileSystemAccessRule($sid,'FullControl','ContainerInherit,ObjectInherit','None','Allow')
        $acl.AddAccessRule($rule)
    }
    Set-Acl -LiteralPath $dir -AclObject $acl
    $backup=Join-Path $dir 'BeforeFamily.sql'
    $partial="$backup.partial"
    Write-Host 'Enter MySQL root password again privately for mysqldump.'
    & $dump --no-defaults --no-login-paths --host=127.0.0.1 --port=3306 --user=root --password --ssl-mode=REQUIRED --lock-tables --quick --no-tablespaces --routines --events --triggers --skip-add-drop-table --set-gtid-purged=OFF "--result-file=$partial" $schema
    if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $partial) -or (Get-Item -LiteralPath $partial).Length -le 0 -or !(Get-Content -LiteralPath $partial -Tail 12 | Where-Object {$_ -match '^-- Dump completed on '})){throw 'Backup failed or incomplete; no DDL applied.'}
    Move-Item -LiteralPath $partial -Destination $backup
    $hash=(Get-FileHash -LiteralPath $backup).Hash
    $receipt=[ordered]@{Schema=$schema;File='BeforeFamily.sql';Bytes=(Get-Item -LiteralPath $backup).Length;SHA256=$hash;CreatedUtc=[DateTime]::UtcNow.ToString('o');RestoreVerified=$false;Adoption='PENDING'}
    $receiptPath=Join-Path $dir 'Receipt.json'
    [IO.File]::WriteAllText($receiptPath,($receipt|ConvertTo-Json),$utf8)
    Write-Host "BACKUP_PASS $backup SHA256=$hash"
    Assert-Quiescent
    if((Get-FileHash -LiteralPath $backup).Hash -ne $hash){throw 'Backup changed before DDL.'}
    Assert-FamilyTable 'cq_family' $family $false
    Assert-FamilyTable 'cq_family_attr' $members $false
    $ddl=[IO.File]::ReadAllText($ddlPath)
    # Exact reviewed additive DDL; provider executes the two CREATE statements separately.
    foreach($statement in @($ddl -split ';' | Where-Object {$_.Trim()})){Invoke-FamilyDdl $statement}
    Assert-FamilyTable 'cq_family' $family $true
    Assert-FamilyTable 'cq_family_attr' $members $true
    $receipt.Adoption='PASS'
    [IO.File]::WriteAllText($receiptPath,($receipt|ConvertTo-Json),$utf8)
    Write-Host "FAMILY_SCHEMA_ADOPTION_PASS receipt=$receiptPath"
} finally {
    if($locked){try {$null=Read-FamilySql "SELECT RELEASE_LOCK('CCE.FamilyAdoption.20261211')"}catch{}}
    $connection.Dispose()
}
