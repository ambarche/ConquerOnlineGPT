$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$d='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe'
& {
Push-Location (Join-Path $b 'LoginRecoveryProbe')
try { & $d run -c Release; if($LASTEXITCODE -ne 0){throw 'Client probe failed'} } finally {Pop-Location}
& (Join-Path $env:WINDIR 'SysWOW64\WindowsPowerShell\v1.0\powershell.exe') -NoProfile -ExecutionPolicy Bypass -File (Join-Path $b 'Check-LoginRecoveryServer.ps1')
if($LASTEXITCODE -ne 0){throw 'Server probe failed'}
foreach($p in @('Start-LoginRecoveryServer.ps1','Start-LoginRecovery5517.ps1','Activate-LoginRecoveryServer.ps1','Start-LoginRecoveryVerification.ps1')){
$t=$null;$e=$null
[void][System.Management.Automation.Language.Parser]::ParseFile((Join-Path $b $p),[ref]$t,[ref]$e)
if($e.Count){throw ($e|Out-String)}
"PARSER_PASS $p"
}
$c=Join-Path $b 'Candidate-LoginRecovery'
& $d exec --runtimeconfig (Join-Path $c 'OpenConquer.Client.runtimeconfig.json') --depsfile (Join-Path $c 'OpenConquer.Client.deps.json') (Join-Path $c 'OpenConquer.Client.Tests.dll')
if($LASTEXITCODE -ne 0){throw 'Signed realm probe failed'}
} | Tee-Object (Join-Path $b 'LoginRecoveryProbe.log')
