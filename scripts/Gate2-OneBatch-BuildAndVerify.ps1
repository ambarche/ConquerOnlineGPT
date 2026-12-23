[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$repo='D:\CQ GPT\ConquerOnlineGPT-CP03'
$out=Join-Path $repo 'build\ClassicEvolution.Native'
$buildScript=Join-Path $repo 'scripts\Build-ClassicEvolutionBaseline.ps1'
$policyScript=Join-Path $repo 'scripts\Gate2-PinAssertions.ps1'
$fileScript=Join-Path $repo 'scripts\Gate2-PartA-FileStatus.py'
$launcherOut=Join-Path $repo 'build\ClassicEvolution.Launcher'
$launcher=Join-Path $launcherOut 'ClassicEvolution.Launcher.exe'
$ps32='C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe'
foreach($script in @($buildScript,$policyScript,$PSCommandPath)) {
    $tokens=$null;$parseErrors=$null
    [System.Management.Automation.Language.Parser]::ParseFile($script,[ref]$tokens,[ref]$parseErrors)|Out-Null
    if($parseErrors.Count){throw ('PowerShell ParseFile failed: '+$script+': '+$parseErrors[0].Message)}
}
if(-not(Test-Path $ps32)){throw '32-bit PowerShell is required for x86 launcher test'}
$existing=@(Get-CimInstance Win32_Process -Filter "Name='ClassicEvolution.Launcher.exe'" |
    Where-Object {$_.ExecutablePath -eq $launcher})
if($existing.Count){throw 'The isolated launcher already has an active process. No concurrent Verify.'}
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $buildScript
if($LASTEXITCODE -ne 0){throw 'Gate1 rebuilt Game/Login/Launcher failed'}
& $ps32 -NoProfile -ExecutionPolicy Bypass -File $policyScript
if($LASTEXITCODE -ne 0){throw 'Strict approved pin assertions failed'}
& py -3.13 $fileScript
if($LASTEXITCODE -ne 0){throw 'Per-file approved pin proof failed'}
$exitCode=$null;$failure=''
$launched=$false
try {
    $p=Start-Process -FilePath $launcher -WorkingDirectory $launcherOut-ArgumentList '--check' -PassThru -Wait
    $exitCode=$p.ExitCode
    $launched=$true
} catch {
    $failure=$_.Exception.Message
}
$log=Join-Path $launcherOut 'launcher-result.log'
$tail=@()
if(Test-Path -LiteralPath $log){
    $tail=@([IO.File]::ReadAllLines($log) | Select-Object -Last 5)
}
$ready=$launched -and $exitCode -eq 0
$res=[ordered]@{
  Unit='Gate2 single batch';Program='ClassicEvolution.Launcher.exe --check'
  LauncherCheckExecuted=$launched;LauncherCheckExit=$exitCode
  VerifyFilesPASS=$ready;PerFilePolicyFile='docs/inventory/gate2-eleven-file-status-20261222.json'
  LauncherLogTail=$tail;LaunchException=$failure
  ClientExeExecuted=$false;LiveServerStarted=$false;TrustPolicyBypassed=$false
}
$res|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $out 'Gate2.VerifyFiles.Result.json') -Encoding UTF8
Write-Output ('ACTUAL_LAUNCHER_VERIFY_FILES='+$(if($ready){'PASS'}else{'FAIL'})+' EXIT='+$exitCode)
if($failure){Write-Output ('VERIFY_LAUNCH_ERROR='+$failure)}
foreach($line in $tail|Select-Object -Last 3) {
    Write-Output ('LAUNCHER_LOG='+$line)
}
Write-Output 'CLIENT_NOT_STARTED=YES; GATE2_FINAL_PENDING_OWNER_NET_AND_REVOKED_DEPENDENCIES'
