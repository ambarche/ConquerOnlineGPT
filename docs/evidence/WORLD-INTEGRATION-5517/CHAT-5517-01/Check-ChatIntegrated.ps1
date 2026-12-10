$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$d='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe'
Push-Location (Join-Path $b 'ChatIntegratedProbe')
try{& $d run -c Release 2>&1 | Tee-Object "$b\ChatIntegratedClientProbe.log";if($LASTEXITCODE){throw 'Client probe failed'}}finally{Pop-Location}
& (Join-Path $env:WINDIR 'SysWOW64\WindowsPowerShell\v1.0\powershell.exe') -NoProfile -ExecutionPolicy Bypass -File "$b\Check-ChatIntegratedServer.ps1" 2>&1 | Tee-Object "$b\ChatIntegratedServerProbe.log"
if($LASTEXITCODE){throw 'Server probe failed'}
$c=Join-Path $b 'Candidate-ChatIntegratedQA'
& $d exec --runtimeconfig "$c\OpenConquer.Client.runtimeconfig.json" --depsfile "$c\OpenConquer.Client.deps.json" "$c\OpenConquer.Client.Tests.dll" 2>&1 | Tee-Object "$b\ChatIntegratedCatalogPreflight.log"
if($LASTEXITCODE){throw 'Signed realm check failed'}
