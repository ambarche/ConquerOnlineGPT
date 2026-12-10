$ErrorActionPreference='Stop'
$b=$PSScriptRoot
foreach($p in @('Start-ChatHudServer.ps1','Start-ChatHud5517.ps1','Start-ChatHudVerification.ps1')){
$t=$null;$e=$null
[void][System.Management.Automation.Language.Parser]::ParseFile((Join-Path $b $p),[ref]$t,[ref]$e)
if($e.Count){throw ($e|Out-String)}
Write-Output "PARSER_PASS $p"
}
& (Join-Path $b 'Start-ChatHudServer.ps1') -InspectOnly
$runtime='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-REUSE-MOVEMENT-03'
Push-Location $runtime
try{
& (Join-Path $runtime 'StartAlbetros.Loopback5517.exe') --loopback-check
if($LASTEXITCODE -ne 0){throw "Reviewed owner check failed: $LASTEXITCODE"}
}finally{Pop-Location}
Write-Output 'STARTUP_FIX_STATIC_AND_COLD_INSPECT_PASS'
