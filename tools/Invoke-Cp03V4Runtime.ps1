# Qualify the new v4 Login/Launcher against the accepted v3 Game; no rebuild or DDL.
[CmdletBinding()]
param([switch]$Interactive)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$work='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$build=Join-Path $work 'Build-v4'
$exe=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
$log=Join-Path $build 'launch-native5987.log'
$state=[ordered]@{Status='UNVERIFIED';Step='Preflight';Account='NOT_CHECKED';Start='NOT_RUN';Stop='NOT_RUN';Play='UNVERIFIED';Reason='';Last5LogLines=@()}
$utf=New-Object Text.UTF8Encoding($false)
$before=0;$started=$false;$password=$null;$process=$null
function Fail([string]$code){throw [InvalidOperationException]::new($code)}
function Pin($path,$expected){
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){Fail 'PINNED_FILE_MISSING'}
    if((Get-FileHash -LiteralPath $path).Hash -ne $expected){Fail 'PIN_MISMATCH'}
}
function FreePorts {
    if(@(Get-NetTCPConnection -State Listen -ErrorAction Stop|Where-Object LocalPort -in 5816,9959,9960).Count){Fail 'PORT_IN_USE'}
}
function SafeLine([string]$line){
    if($line -match '^\S+ (CP03_START_FAIL [A-Z_]+ [A-Z0-9_]+|CP03_STOP_FAIL [A-Z0-9_]+|CP03_PHASE [A-Z_]+|CP03_START_READY|CP03_START_STOP_PASS|CP03_START_STOP_UNVERIFIED|GAME_GRACEFUL_STOP_CONFIRMED|RUNTIME_DATABASE_PASS|STARTUP_PASS Game 5816; Login 9959/9960\. Gameplay not verified\.|(?:Game|Login): (?:CP03_GAME_STAGE [A-Z_]+|CP03_GAME_EXCEPTION_[A-Z0-9_]+|DB_SCOPE_[A-Z_]+|GRACEFUL_STOP_PASS|SERVER_OUTPUT_REDACTED|CONFIG_LOADED|DEPENDENCY_MISSING|MYSQL_CHILD_ERROR))$'){return $Matches[1]}
    '[redacted non-whitelisted line]'
}
function SaveResult {
    if($started -and (Test-Path -LiteralPath $log)){
        $state.Last5LogLines=@(Get-Content -LiteralPath $log|Select-Object -Skip $before|Select-Object -Last 5|ForEach-Object {SafeLine $_})
    }
    $json=$state|ConvertTo-Json -Compress -Depth 4
    [IO.File]::WriteAllText((Join-Path $work 'v4-runtime-result.json'),$json,$utf)
    $json
}
try {
    $receipt=Get-Content -LiteralPath (Join-Path $work 'account-v4-build.json') -Raw|ConvertFrom-Json
    $account=Get-Content -LiteralPath (Join-Path $work 'test-account-result.json') -Raw|ConvertFrom-Json
    if($receipt.Build -ne 'PASS' -or $receipt.Fixture -ne 'PASS:14' -or $account.Provision -ne 'PASS' -or $account.ToolSHA256 -ne $receipt.ToolSHA256){Fail 'ACCOUNT_ACCEPTANCE_MISSING'}
    Pin $exe $receipt.LauncherSHA256
    Pin (Join-Path $work 'Runtime-v4\Login\Albetros.Login.exe') $receipt.LoginSHA256
    Pin (Join-Path $work 'Runtime-v3\Game\Albetros.Game.exe') $receipt.GameSHA256
    $file=Get-Item -LiteralPath (Join-Path $work 'Runtime-v4\Login\cp03-test-account.dpapi')
    if($file.Length -lt 1 -or $file.Length -gt 4096 -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)){Fail 'LOCAL_CREDENTIAL_FILE_INVALID'}
    $state.Account='PASS:provision receipt and local file present'
    $state['LauncherSHA256']=$receipt.LauncherSHA256
    $state['LoginSHA256']=$receipt.LoginSHA256
    $state['GameSHA256']=$receipt.GameSHA256
    FreePorts
    if(@(Get-CimInstance Win32_Process -Filter "Name='Albetros.Game.exe' OR Name='Albetros.Login.exe' OR Name='ClassicEvolution.IntegratedLauncher.exe'").Count){Fail 'SERVER_PROCESS_PRESENT'}
    $state.Step='Credentials'
    if($Interactive){$secure=Read-Host 'Existing isolated ce_cp03_local password' -AsSecureString}
    else {
        $credential=Join-Path $env:LOCALAPPDATA 'ClassicEvolution\CP03\ce_cp03_native5987_test.dpapi'
        if(!(Test-Path -LiteralPath $credential -PathType Leaf)){$state.Status='PREPARED';$state.Reason='PRIVATE_CREDENTIAL_REQUIRED';SaveResult;exit 0}
        $item=Get-Item -LiteralPath $credential
        if($item.Length -gt 16384 -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){Fail 'LOCAL_CREDENTIAL_FILE_INVALID'}
        $secure=ConvertTo-SecureString ([IO.File]::ReadAllText($credential))
    }
    try{$password=[Net.NetworkCredential]::new('',$secure).Password}finally{$secure.Dispose()}
    if(!$password){Fail 'PRIVATE_CREDENTIAL_REQUIRED'}
    FreePorts
    $state.Step='Lifecycle'
    if(Test-Path -LiteralPath $log){$before=@(Get-Content -LiteralPath $log).Count}
    $info=New-Object Diagnostics.ProcessStartInfo
    $info.FileName=$exe;$info.Arguments='--cp03-start-stop';$info.WorkingDirectory=$build;$info.UseShellExecute=$false
    $info.EnvironmentVariables['CE_CP03_SMOKE_PASSWORD']=$password
    $process=New-Object Diagnostics.Process;$process.StartInfo=$info
    try {
        if(!$process.Start()){Fail 'LAUNCHER_START_FAILED'}
        $started=$true
    }finally{$info.EnvironmentVariables.Remove('CE_CP03_SMOKE_PASSWORD');$password=$null}
    if(!$process.WaitForExit(240000)){Fail 'LAUNCHER_TIMEOUT_NO_FORCED_STOP'}
    if(!(Test-Path -LiteralPath $log)){Fail 'LAUNCHER_LOG_MISSING'}
    $lines=@(Get-Content -LiteralPath $log|Select-Object -Skip $before)
    $failure=@($lines|Where-Object {$_ -match '^\S+ CP03_START_FAIL [A-Z_]+ [A-Z0-9_]+$'}|Select-Object -First 1)
    if($failure.Count -and $failure[0] -match 'CP03_START_FAIL ([A-Z_]+) ([A-Z0-9_]+)$'){$state.Step=$Matches[1];$state.Start='FAIL';Fail $Matches[2]}
    foreach($marker in @('RUNTIME_DATABASE_PASS','Game: CP03_GAME_STAGE WORLD_READY','STARTUP_PASS Game 5816; Login 9959/9960. Gameplay not verified.','CP03_START_READY')){
        if(!@($lines|Where-Object {$_ -match ('^\S+ '+[regex]::Escape($marker)+'$')}).Count){Fail 'START_RECEIPT_MISSING'}
    }
    $state.Start='PASS';$state.Step='Stop'
    foreach($marker in @('Game: GRACEFUL_STOP_PASS','GAME_GRACEFUL_STOP_CONFIRMED','CP03_START_STOP_PASS')){
        if(!@($lines|Where-Object {$_ -match ('^\S+ '+[regex]::Escape($marker)+'$')}).Count){Fail 'STOP_RECEIPT_MISSING'}
    }
    if($process.ExitCode -ne 0){Fail 'LAUNCHER_EXIT_NONZERO'}
    FreePorts
    $state.Stop='PASS';$state.Status='PASS';$state.Step='Complete';SaveResult
}catch {
    $state.Reason=if($_.Exception.Message -match '\A[A-Z][A-Z0-9_]+\z'){$_.Exception.Message}else{$state.Step.ToUpperInvariant()+'_FAILED'}
    SaveResult;exit 1
}finally{if($process){$process.Dispose()};$password=$null}
