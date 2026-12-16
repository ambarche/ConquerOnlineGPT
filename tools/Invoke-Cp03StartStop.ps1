# CP03: isolated provisioning and the actual Integrated Launcher lifecycle.
[CmdletBinding()]
param([switch]$Interactive)
$ErrorActionPreference='Stop'
$root='D:\CQ GPT\Albetros-Validation'
$session=Join-Path $root 'SessionIntegration-20261209'
$original=Join-Path $session 'LauncherCandidate'
$work=Join-Path $original 'CP03'
$src=Join-Path $work 'Source'
$build=Join-Path $work 'Build'
$stage=Join-Path $session 'PairStaging-20261209\Candidate'
$schema='ce_cp03_native5987_test'
$user='ce_cp03_local'
$mysql='C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe'
$csc='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object System.Text.UTF8Encoding($false,$true)
$null=New-Item -ItemType Directory -Force -Path $src,$build
$result=Join-Path $work 'result.json'
$state=[ordered]@{Status='UNVERIFIED';Step='Prepare';Build='NOT_RUN';Schema='NOT_CREATED';Start='NOT_RUN';Stop='NOT_RUN';Play='UNVERIFIED';Reason='';LauncherSHA256=''}
function Save-Result { $json=$state|ConvertTo-Json -Compress; [IO.File]::WriteAllText($result,$json,$utf); $json }
function Assert-Hash($Path,$Expected){if((Get-FileHash -LiteralPath $Path).Hash -ne $Expected){throw "Unexpected hash: $([IO.Path]::GetFileName($Path))"}}
function Replace-One([string]$Text,[string]$Old,[string]$New){
    if([regex]::Matches($Text,[regex]::Escape($Old)).Count -ne 1){throw 'Launcher/source contract changed'}
    return $Text.Replace($Old,$New)
}
function Write-Text($Path,$Text){[IO.File]::WriteAllText($Path,$Text,$utf)}
function Ports-Free {
    if(@(Get-NetTCPConnection -State Listen -ErrorAction Stop|Where-Object LocalPort -in 5816,9959,9960).Count){throw 'Target ports occupied; no process stopped'}
}
function Local-Secret([string]$Prompt){
    $s=Read-Host $Prompt -AsSecureString
    try { return [Net.NetworkCredential]::new('',$s).Password } finally {$s.Dispose()}
}
function Invoke-MySql([string]$Identity,[string]$Secret,[string]$Sql){
    if($Identity -notin @('root',$user) -or !$Secret){throw 'Missing explicit local credential'}
    $info=New-Object Diagnostics.ProcessStartInfo
    $info.FileName=$mysql
    $info.Arguments="--no-defaults --no-login-paths --protocol=TCP --host=127.0.0.1 --port=3306 --ssl-mode=REQUIRED --batch --raw --skip-column-names --binary-mode --default-character-set=utf8mb4 --user=$Identity"
    $info.UseShellExecute=$false
    $info.RedirectStandardInput=$true
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    $info.EnvironmentVariables['MYSQL_PWD']=$Secret
    $p=New-Object Diagnostics.Process
    $p.StartInfo=$info
    try {
        if(!$p.Start()){throw 'MySQL client did not start'}
        $info.EnvironmentVariables.Remove('MYSQL_PWD')
        $out=$p.StandardOutput.ReadToEndAsync()
        $err=$p.StandardError.ReadToEndAsync()
        $bytes=$utf.GetBytes($Sql+[Environment]::NewLine); $p.StandardInput.BaseStream.Write($bytes,0,$bytes.Length)
        $p.StandardInput.Close()
        if(!$p.WaitForExit(240000)){ $p.Kill();$p.WaitForExit();throw 'MySQL client timeout; schema may be partial' }
        $stdout=$out.GetAwaiter().GetResult()
        $null=$err.GetAwaiter().GetResult()
        if($p.ExitCode -ne 0){throw "MySQL failed (exit $($p.ExitCode)); raw SQL/error output not recorded"}
        return $stdout.Trim()
    } finally {$p.Dispose()}
}
$admin=$null;$runtimePassword=$null
try {
    Assert-Hash $csc 'CF32CB7E8E5691B962E1B6F92B03D87409DD9E7AFBED71C5BF77B8203CC56EE1'
    $sqlPath=Join-Path $root 'PORT-02-DatabaseSetup-20261129\Initialize-NewRealm.sql'
    Assert-Hash $sqlPath 'DBB13DA6405583084F230A99E5D5FA9C6AC364549B75DAC4CB9562EFB3B3C568'
    $sql=[IO.File]::ReadAllText($sqlPath,$utf)
    if([regex]::Matches($sql,'(?im)^\s*CREATE TABLE\s+').Count -ne 42 -or
       [regex]::Matches($sql,'(?im)^\s*CREATE PROCEDURE\s+').Count -ne 19){throw 'SQL object count changed'}
    $seed=@('cq_map','droprules','events','eventspawns','itemaddition','itemtype','levexp','message','mobspawns','mobspawnsold','monsterinfos','monsterinfosold','news','npcs','npcscript','patch_notes','portals','refinerytype','sobs','spellinfo','website','websitefaq','websitenews')
    $rows=[regex]::Matches($sql,'(?im)^\s*INSERT INTO\s+\x60?([A-Za-z0-9_]+)\x60?(?=\s|\()')
    foreach($m in $rows){if($m.Groups[1].Value -notin $seed){throw 'Unexpected seed table'}}
    if([regex]::Matches($sql,'(?im)^\s*INSERT INTO\s+').Count -ne 46216 -or $rows.Count -ne 46216){throw 'SQL seed count changed'}
    if($sql -match '(?im)^\s*(DROP\s+DATABASE|GRANT\s|REVOKE\s|ALTER\s+USER|CREATE\s+USER|CREATE\s+DEFINER|SOURCE\s+[^:]+;)' ){throw 'Unexpected administrative SQL'}
    $sql=Replace-One $sql 'CREATE DATABASE albetros_portable_gmtest;' "CREATE DATABASE $schema;"
    $sql=Replace-One $sql 'USE albetros_portable_gmtest;' "USE $schema;"
    if([regex]::Matches($sql,'(?im)^\s*USE\s+').Count -ne 1 -or [regex]::Matches($sql,'(?im)^\s*CREATE DATABASE\s+').Count -ne 1){throw 'Unexpected schema switching'}
    $sql=[regex]::Replace($sql,'(?im)^CREATE PROCEDURE ',("CREATE DEFINER = '$user'@'127.0.0.1' PROCEDURE "))
    $state.Step='Build'
    foreach($role in @('Game','Login')){
        $d=Join-Path $stage $role
        Assert-Hash (Join-Path $d "config_$($env:COMPUTERNAME).cfg") 'A9FB3E7CA633A1853D19269528BD2962050A19C042A375543F2ABFD1C0CAD097'
        Assert-Hash (Join-Path $d "$($env:COMPUTERNAME).cfg.xml") 'CDBB7A6930E800DCAAEC8AB94CDE8A4B8F51BFB3F478BC3436269F80B965F36D'
    }
    $names=@('Launcher.cs','IntegratedAlbetrosLifecycle.cs','OriginalBaseline.cs','NewGenerationProfile.cs','NewGenerationInstallation.cs','OriginalRepair.cs','BoundPort.cs','PrivateEndpoint.cs','BlockedInstallationPins.cs','Program.Native5987.cs')
    foreach($name in $names){Copy-Item -LiteralPath (Join-Path $original $name) -Destination (Join-Path $src $name) -Force}
    $p=Join-Path $src 'Program.Native5987.cs'
    $t=[IO.File]::ReadAllText($p)
    $t=$t.Replace('albetros_recovery_task02_20261129',$schema).Replace('albetros_recovery_local',$user)
    $t=Replace-One $t 'const string Runtime=@"D:\CQ GPT\Albetros1.1 source";' ('const string Runtime=@"'+$stage+'";')
    $t=Replace-One $t 'Path.Combine(Runtime,"Albetros."+role,@"bin\Debug")' 'Path.Combine(Runtime,role)'
    $t=Replace-One $t '633A3C821F418DEC30E17C889818185D4E233C91A634ACAA4C76AA34AE0D868A' 'A9FB3E7CA633A1853D19269528BD2962050A19C042A375543F2ABFD1C0CAD097'
    $t=Replace-One $t '205CEBAB875D712661D34B21041A90B183A2FD87BC64E796EE3CB612524222A6' 'CDBB7A6930E800DCAAEC8AB94CDE8A4B8F51BFB3F478BC3436269F80B965F36D'
    Write-Text $p $t
    $p=Join-Path $src 'Launcher.cs'
    $t=[IO.File]::ReadAllText($p)
    $marker='using(var guard=new FileStream(Path.Combine(Root,"launcher.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){'
    $t=Replace-One $t $marker ($marker+[Environment]::NewLine+'            if(args.Length==1&&args[0]=="--cp03-start-stop")return Program.Cp03Smoke();')
    Write-Text $p $t
    $smoke=@'
using System;
partial class Program {
    internal static int Cp03Smoke() {
        string pass=Environment.GetEnvironmentVariable("CE_CP03_SMOKE_PASSWORD");
        Environment.SetEnvironmentVariable("CE_CP03_SMOKE_PASSWORD",null);
        if(String.IsNullOrEmpty(pass))return 2;
        bool started=false, stopped=false;
        try {
            StartServerPair(pass,"Champions_EU","520");
            started=IntegratedReady();
            if(started)Log("CP03_START_READY");
        } catch(Exception e){Log("CP03_START_FAIL "+e.GetType().Name);}
        finally {
            pass=null;
            try {if(HasIntegratedChildren)stopped=StopServerPair();}catch(Exception e){Log("CP03_STOP_FAIL "+e.GetType().Name);}
        }
        if(started&&stopped&&!HasIntegratedChildren&&!Port(5816)&&!Port(9959)&&!Port(9960)){
            Log("CP03_START_STOP_PASS");return 0;
        }
        Log("CP03_START_STOP_UNVERIFIED");return 1;
    }
}
'@
    $extra=Join-Path $src 'Cp03Smoke.cs'
    Write-Text $extra $smoke
    $exe=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
    $rspLines=Get-Content -LiteralPath (Join-Path $original 'Build\Launcher.rsp') -TotalCount 50
    $rsp=@(foreach($line in $rspLines){
        if($line.StartsWith('/out:')){'/out:"'+$exe+'"'}
        elseif($line.StartsWith('"'+$original+'\')){$line.Replace($original+'\',$src+'\')}
        else{$line}
    })+@('"'+$extra+'"')
    $rspPath=Join-Path $work 'Launcher.rsp'
    Write-Text $rspPath (($rsp -join [Environment]::NewLine)+[Environment]::NewLine)
    $compilerOutput=& $csc "@$rspPath" 2>&1
    if($LASTEXITCODE -ne 0){$compilerOutput|Select-Object -Last 12|Write-Output;throw 'Integrated launcher compile failed'}
    foreach($dll in Get-ChildItem -LiteralPath (Join-Path $stage 'Game') -File -Filter '*.dll'){
        Copy-Item -LiteralPath $dll.FullName -Destination (Join-Path $build $dll.Name) -Force
        Assert-Hash (Join-Path $build $dll.Name) (Get-FileHash -LiteralPath $dll.FullName).Hash
    }
    Copy-Item -LiteralPath (Join-Path $stage 'Game\Albetros.Game.exe.config') -Destination ($exe+'.config') -Force
    $state.Build='PASS'
    $state.LauncherSHA256=(Get-FileHash -LiteralPath $exe).Hash
    $state.Step='Credentials'
    if(!$Interactive){$state.Status='BLOCKED';$state.Reason='Local MySQL root credential and new isolated runtime password required';Save-Result;exit 2}
    if(!(Test-Path -LiteralPath $mysql)){throw 'MySQL client not found'}
    Ports-Free
    $admin=Local-Secret 'MySQL root password (local only)'
    $runtimePassword=Local-Secret 'NEW isolated ce_cp03_local password (20-128 letters/digits/_/-)'
    if(!$admin -or $runtimePassword -notmatch '^[A-Za-z0-9_-]{20,128}$'){throw 'Missing or invalid explicit credentials'}
    $state.Step='Provision'
    $existing=Invoke-MySql 'root' $admin "SELECT COUNT(*) FROM information_schema.schemata WHERE schema_name='$schema'; SELECT COUNT(*) FROM mysql.user WHERE User='$user';"
    if((($existing -split '\r?\n') -join ',') -ne '0,0'){throw 'Target schema or account exists; refusing overwrite (backup/review required)'}
    # New schema only: no prior target to back up. Never drop an existing schema/account.
    $state.Schema='PROVISIONING'
    $null=Invoke-MySql 'root' $admin "CREATE USER '$user'@'127.0.0.1' IDENTIFIED WITH caching_sha2_password BY '$runtimePassword' REQUIRE SSL;"
    $null=Invoke-MySql 'root' $admin $sql
    $null=Invoke-MySql 'root' $admin "GRANT SELECT, INSERT, UPDATE, DELETE, EXECUTE ON $schema.* TO '$user'@'127.0.0.1';"
    $admin=$null
    $counts=Invoke-MySql $user $runtimePassword "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='$schema' AND table_type='BASE TABLE'; SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema='$schema' AND routine_type='PROCEDURE'; SELECT COUNT(*) FROM $schema.accounts; SELECT COUNT(*) FROM $schema.characters;"
    if((($counts -split '\r?\n') -join ',') -ne '42,19,0,0'){throw 'Schema or empty-account qualification failed'}
    $state.Schema='PASS:42 tables/19 procedures/0 accounts/0 characters'
    $state.Step='Lifecycle'
    Ports-Free
    $log=Join-Path $build 'launch-native5987.log'
    $before=if(Test-Path -LiteralPath $log){@(Get-Content -LiteralPath $log).Count}else{0}
    $info=New-Object Diagnostics.ProcessStartInfo
    $info.FileName=$exe
    $info.Arguments='--cp03-start-stop'
    $info.WorkingDirectory=$build
    $info.UseShellExecute=$false
    $info.EnvironmentVariables['CE_CP03_SMOKE_PASSWORD']=$runtimePassword
    $p=New-Object Diagnostics.Process
    $p.StartInfo=$info
    try {
        if(!$p.Start()){throw 'Integrated launcher did not start'}
        $info.EnvironmentVariables.Remove('CE_CP03_SMOKE_PASSWORD')
        $p.WaitForExit()
        $lines=@(Get-Content -LiteralPath $log|Select-Object -Skip $before)
        if(@($lines -match 'CP03_START_READY').Count -and @($lines -match 'STARTUP_PASS').Count){$state.Start='PASS'}
        if(@($lines -match 'GAME_GRACEFUL_STOP_CONFIRMED').Count -and @($lines -match 'CP03_START_STOP_PASS').Count){$state.Stop='PASS'}
        if($p.ExitCode -ne 0 -or $state.Start -ne 'PASS' -or $state.Stop -ne 'PASS'){throw 'Lifecycle smoke not qualified; inspect local log'}
        Ports-Free
    } finally {$p.Dispose()}
    $state.Status='PASS';$state.Step='Complete';Save-Result
} catch {
    $state.Status='UNVERIFIED'
    $state.Reason=if($state.Step -in @('Prepare','Build')){$_.Exception.Message}else{$_.Exception.GetType().Name}
    if($state.Step -in @('Provision','Credentials')){$state.Status='BLOCKED'}
    Save-Result;exit 1
} finally {$admin=$null;$runtimePassword=$null}
