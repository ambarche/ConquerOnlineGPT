$ErrorActionPreference='Stop'
$base='C:\Program Files\MySQL\MySQL Server 8.4'
$root=Join-Path $PSScriptRoot ('ChatControlsResumeServer\SqlFixture-'+[Guid]::NewGuid().ToString('N'))
$data=Join-Path $root 'data'
New-Item -ItemType Directory -Path $data -Force | Out-Null
$pipe='CCEChat'+[Guid]::NewGuid().ToString('N').Substring(0,12)
$mysqld=Join-Path $base 'bin\mysqld.exe'
$mysql=Join-Path $base 'bin\mysql.exe'
$admin=Join-Path $base 'bin\mysqladmin.exe'
$common=@('--no-defaults','--no-login-paths','--protocol=PIPE',"--socket=$pipe",'--user=root')
$init=Start-Process $mysqld -ArgumentList @('--no-defaults','--initialize-insecure',('--basedir="'+$base+'"'),('--datadir="'+$data+'"')) -Wait -PassThru -RedirectStandardError (Join-Path $root 'init.err') -WindowStyle Hidden
if($init.ExitCode -ne 0){throw 'isolated init failed'}
function Start-Fixture {
 $script:proc=Start-Process $mysqld -ArgumentList @('--no-defaults','--skip-networking','--enable-named-pipe',"--socket=$pipe",'--mysqlx=OFF',('--basedir="'+$base+'"'),('--datadir="'+$data+'"'),('--log-error="'+(Join-Path $root 'server.err')+'"')) -PassThru -WindowStyle Hidden
 for($i=0;$i -lt 40;$i++){
   Start-Sleep -Milliseconds 500
   if($script:proc.HasExited){throw 'isolated server exited'}
   $old=$ErrorActionPreference; $ErrorActionPreference='Continue'
   try { & $admin @common ping 2>$null | Out-Null; $ready=($LASTEXITCODE -eq 0) } finally { $ErrorActionPreference=$old }
   if($ready){return}
 }
 throw 'isolated pipe readiness timeout'
}
function Stop-Fixture {
 if($script:proc -and !$script:proc.HasExited){
   & $admin @common shutdown
   if($LASTEXITCODE -ne 0){throw 'isolated shutdown failed'}
   if(!$script:proc.WaitForExit(15000)){throw 'isolated shutdown timeout'}
 }
}
try {
 Start-Fixture
 $sql=@'
CREATE DATABASE chat_fixture;
USE chat_fixture;
CREATE TABLE characters (UID INT NOT NULL PRIMARY KEY);
CREATE TABLE chatlogging (id INT AUTO_INCREMENT PRIMARY KEY, Sender VARCHAR(16), Receiver VARCHAR(16), Msg VARCHAR(255), ChatType INT, Time VARCHAR(64));
INSERT INTO characters VALUES (101),(102),(103),(104),(105),(106);
'@
 $sql+=[Environment]::NewLine+(Get-Content -Raw (Join-Path $PSScriptRoot 'ChatControlsResumeServer\ClanMembership.review.sql'))+[Environment]::NewLine
 $sql+=@'
INSERT INTO cq_family (id,name,del_flag) VALUES (1,'One',0),(2,'Two',0),(3,'Deleted',1);
INSERT INTO cq_family_attr (id,family_id,`rank`) VALUES (101,1,100),(102,1,10),(103,2,100),(105,3,100),(106,1,0),(999,1,10);
'@
 $sql | & $mysql @common
 if($LASTEXITCODE -ne 0){throw 'fixture SQL failed'}
 Write-Output 'ISOLATED_MYSQL_SCHEMA PASS'
 $migration='USE chat_fixture;'+[Environment]::NewLine+(Get-Content -Raw (Join-Path $PSScriptRoot 'ChatControlsResumeServer\ClanMembership.review.sql'))
 $migration | & $mysql @common
 if($LASTEXITCODE -ne 0){throw 'idempotent migration failed'}
 $before=& $mysql @common --batch --skip-column-names -e "SELECT COUNT(*) FROM chat_fixture.cq_family_attr"
 if($LASTEXITCODE -ne 0 -or [int]$before -ne 6){throw 'existing rows not preserved'}
 Write-Output 'ISOLATED_SCHEMA_REAPPLICATION_PRESERVES_ROWS PASS'
 $cs="Server=localhost;Protocol=pipe;Pipe Name=$pipe;Database=chat_fixture;Uid=root;SslMode=Disabled;Pooling=false;"
 $x86=Join-Path $env:WINDIR 'SysWOW64\WindowsPowerShell\v1.0\powershell.exe'
 & $x86 -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Check-ChatResumeLifecycle.ps1') -FixtureConnection $cs
 if($LASTEXITCODE -ne 0){throw 'fixture probe failed'}
 Stop-Fixture
 Start-Fixture
 $count=& $mysql @common --batch --skip-column-names -e "SELECT COUNT(*) FROM chat_fixture.chatlogging WHERE Sender='Fixture' AND ChatType=2014 AND Msg LIKE '%quote test'"
 if($LASTEXITCODE -ne 0 -or [int]$count -ne 1){throw 'persistence after restart failed'}
 Write-Output 'ISOLATED_SERVICE_RESTART_PERSISTENCE PASS'
 $membership=& $mysql @common --batch --skip-column-names -e "SELECT family_id FROM chat_fixture.cq_family_attr WHERE id=102"
 if($LASTEXITCODE -ne 0 -or [int]$membership -ne 1){throw 'clan membership restart persistence failed'}
 Write-Output 'ISOLATED_CLAN_MEMBERSHIP_RESTART_PERSISTENCE PASS'
} finally { Stop-Fixture }
Write-Output 'ISOLATED_MYSQL_CLEAN_SHUTDOWN PASS'
