# CP03 v4: use the qualified local credential account tool without changing SQL logging.
[CmdletBinding()]
param([switch]$Interactive)
$ErrorActionPreference='Stop'
$root='D:\CQ GPT'
$work=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$login=Join-Path $work 'Runtime-v4\Login'
$exe=Join-Path $work 'AccountTool-v4\Cp03TestAccount.exe'
$receiptPath=Join-Path $work 'account-v4-build.json'
$state=[ordered]@{Status='UNVERIFIED';Step='Build';Build='NOT_RUN';Fixture='NOT_RUN';Provision='NOT_RUN';Reason='';ToolSHA256=''}
function Save-Result {
    $json=$state|ConvertTo-Json -Compress
    [IO.File]::WriteAllText((Join-Path $work 'test-account-result.json'),$json,(New-Object Text.UTF8Encoding($false)))
    $json
}
function Hash($p){if(!(Test-Path -LiteralPath $p -PathType Leaf)){throw 'BUILD_INPUT_MISSING'};(Get-FileHash -LiteralPath $p).Hash}
function Pin($p,$h){if((Hash $p) -ne $h){throw 'BUILD_INPUT_HASH_MISMATCH'}}
try{
    if(!(Test-Path -LiteralPath $receiptPath)){
        & (Join-Path $PSScriptRoot 'Build-Cp03LocalAccountRuntime.ps1')|Out-Null
    }
    $receipt=Get-Content -LiteralPath $receiptPath -Raw|ConvertFrom-Json
    if($receipt.Build -ne 'PASS' -or $receipt.Fixture -ne 'PASS:14'){throw 'V4_BUILD_NOT_QUALIFIED'}
    Pin (Join-Path $PSScriptRoot 'Cp03TestAccount.cs') $receipt.AccountSourceSHA256
    Pin (Join-Path $PSScriptRoot 'Cp03LocalGameCredential.cs') $receipt.HelperSHA256
    Pin (Join-Path $PSScriptRoot 'Build-Cp03LocalAccountRuntime.ps1') $receipt.BuildScriptSHA256
    Pin $exe $receipt.ToolSHA256
    Pin (Join-Path $login 'Albetros.Login.exe') $receipt.LoginSHA256
    Pin (Join-Path $work 'Build-v4\ClassicEvolution.IntegratedLauncher.exe') $receipt.LauncherSHA256
    Pin (Join-Path $work 'Runtime-v3\Game\Albetros.Game.exe') $receipt.GameSHA256
    $state.Build='PASS';$state.Fixture='PASS:14';$state.ToolSHA256=$receipt.ToolSHA256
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
    # Inherit the local console; do not redirect, capture or persist user input.
    & $exe --provision $login
    if($LASTEXITCODE -ne 0){throw 'ACCOUNT_PROVISION_NOT_QUALIFIED'}
    $state.Status='PASS';$state.Step='Complete';$state.Provision='PASS';Save-Result
}catch{
    $state.Reason=if($_.Exception.Message -match '\A[A-Z][A-Z0-9_]+\z'){$_.Exception.Message}else{$state.Step.ToUpperInvariant()+'_FAILED'}
    Save-Result;exit 1
}
