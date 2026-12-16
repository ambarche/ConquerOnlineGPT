# Build and qualify the isolated CP03 account tool; no server startup or schema mutation.
[CmdletBinding()]
param([switch]$Interactive)
$ErrorActionPreference='Stop'
$root='D:\CQ GPT'
$session=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209'
$work=Join-Path $session 'LauncherCandidate\CP03'
$runtime=Join-Path $work 'Runtime-v3\Game'
$dest=Join-Path $work 'AccountTool'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$source=Join-Path $PSScriptRoot 'Cp03TestAccount.cs'
$state=[ordered]@{Status='UNVERIFIED';Step='Build';Build='NOT_RUN';Fixture='NOT_RUN';Provision='NOT_RUN';Reason=''}
function Save-Result { $json=$state|ConvertTo-Json -Compress;[IO.File]::WriteAllText((Join-Path $work 'test-account-result.json'),$json,(New-Object Text.UTF8Encoding($false)));$json }
function Pin($p,$h){if((Get-FileHash -LiteralPath $p).Hash -ne $h){throw 'INPUT_HASH_MISMATCH'}}
try{
    Pin $compiler 'CF32CB7E8E5691B962E1B6F92B03D87409DD9E7AFBED71C5BF77B8203CC56EE1'
    Pin (Join-Path $runtime 'Albetros.Game.exe') '0E1A9BEA1321B45A6834CC9B74E576EB7215E3CA6D56BEFF98D70F45A09BEC10'
    Pin (Join-Path $runtime 'MySql.Data.dll') '5A2B1859C64F4DB13705705E97F8437556C354A1C5FFD58A1CAFBCB56B22F347'
    $null=New-Item -ItemType Directory -Force -Path $dest
    $manifest=Get-Content -LiteralPath (Join-Path $session 'SessionBuildInputs.json') -Raw|ConvertFrom-Json
    $refs=@()
    foreach($name in 'mscorlib.dll','System.dll','System.Core.dll','System.Data.dll'){
        $row=@($manifest.Rows|Where-Object {$_.Role -eq 'Game' -and $_.Kind -eq 'Reference' -and [IO.Path]::GetFileName($_.LocalPath) -eq $name})
        if($row.Count -ne 1){throw 'FRAMEWORK_REFERENCE_MISSING'}
        Pin $row[0].LocalPath $row[0].ExpectedSHA256
        $refs+=('/reference:'+$row[0].LocalPath)
    }
    foreach($dll in Get-ChildItem -LiteralPath $runtime -File -Filter '*.dll'){
        Copy-Item -LiteralPath $dll.FullName -Destination (Join-Path $dest $dll.Name) -Force
        Pin (Join-Path $dest $dll.Name) (Get-FileHash -LiteralPath $dll.FullName).Hash
    }
    $exe=Join-Path $dest 'Cp03TestAccount.exe'
    $argsList=@('/noconfig','/nostdlib+','/target:exe','/platform:x86','/deterministic+',('/out:'+$exe),('/reference:'+(Join-Path $dest 'MySql.Data.dll')))+$refs+@($source)
    $messages=& $compiler @argsList 2>&1
    if($LASTEXITCODE -ne 0){$messages|Select-Object -Last 8|Write-Host;throw 'ACCOUNT_BUILD_FAILED'}
    Copy-Item -LiteralPath (Join-Path $runtime 'Albetros.Game.exe.config') -Destination ($exe+'.config') -Force
    $state.Build='PASS';$state['ToolSHA256']=(Get-FileHash -LiteralPath $exe).Hash
    $state.Step='Fixture'
    $check=& $exe --self-test
    if($LASTEXITCODE -ne 0 -or ($check -join '') -ne 'ACCOUNT_POLICY_FIXTURE_PASS:6'){throw 'ACCOUNT_FIXTURE_FAILED'}
    $state.Fixture='PASS:6'
    if(!$Interactive){$state.Status='PREPARED';$state.Step='Credentials';$state.Reason='PRIVATE_CREDENTIAL_REQUIRED';Save-Result;exit 0}
    $state.Step='Preflight'
    foreach($role in 'Game','Login'){
        foreach($n in @("config_$($env:COMPUTERNAME).cfg",'config_default.cfg')){
            $p=Join-Path $root "Albetros1.1 source\Albetros.$role\bin\Debug\$n"
            $m=@(Select-String -LiteralPath $p -Pattern '^String:Database.Name = ([A-Za-z0-9_]+)$')
            if($m.Count -ne 1 -or $m[0].Matches[0].Groups[1].Value -eq 'ce_cp03_native5987_test'){throw 'ACTIVE_SCOPE_REJECTED'}
        }
    }
    if(@(Get-CimInstance Win32_Process -Filter "Name='Albetros.Game.exe' OR Name='Albetros.Login.exe' OR Name='ClassicEvolution.IntegratedLauncher.exe'").Count){throw 'SERVER_PROCESS_PRESENT'}
    $state.Step='Provision'
    # No command-line/environment secrets; compiled tool requests masked console input.
    & $exe --provision
    if($LASTEXITCODE -ne 0){throw 'ACCOUNT_PROVISION_NOT_QUALIFIED'}
    $state.Status='PASS';$state.Step='Complete';$state.Provision='PASS';Save-Result
}catch{
    $state.Reason=if($_.Exception.Message -match '\A[A-Z][A-Z0-9_]+\z'){$_.Exception.Message}else{$state.Step.ToUpperInvariant()+'_FAILED'}
    Save-Result;exit 1
}
