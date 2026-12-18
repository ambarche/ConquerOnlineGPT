$ErrorActionPreference='Stop'
$ev='D:\CQ GPT\ClientCandidates\5987-ArchiveReference\StaticEvidence-20261218'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$build=Join-Path $cp 'Build-v10-BatchVerify-20261218'
$src=Join-Path $cp 'Source-v10-BatchVerify-20261218'
$result=Join-Path $ev 'V10-BatchResult.txt'
$messages=New-Object 'System.Collections.Generic.List[string]'
$stdout=& py -3.13 (Join-Path $ev 'Prepare-V10-BatchVerify.py') 2>&1
if($LASTEXITCODE){$stdout|Select-Object -Last 5;throw 'V10 source generation failed'}
$messages.Add('GENERATOR=PASS')
$rsp=Join-Path $src 'Launcher.rsp'
$compile=& dotnet 'C:\Program Files\dotnet\sdk\9.0.321\Roslyn\bincore\csc.dll' ('@'+$rsp) 2>&1
$compile | Set-Content (Join-Path $ev 'V10-Build.log')
if($LASTEXITCODE){$compile|Select-Object -Last 5;throw 'V10 compiler failed'}
$exe=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
if(-not(Test-Path $exe)){throw 'V10 compiled EXE missing'}
$messages.Add('V10_BUILD=PASS')
$test=Join-Path $ev 'Test-V10-BatchVerify.ps1'
$tokens=$null;$errors=$null
[System.Management.Automation.Language.Parser]::ParseFile($test,[ref]$tokens,[ref]$errors)|Out-Null
if($errors.Count){throw 'Test script parse failed'}
$tests=& "$env:windir\SysWOW64\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File $test 2>&1
$tests | Set-Content (Join-Path $ev 'V10-Tests.log')
if($LASTEXITCODE){$tests|Select-Object -Last 6;throw 'V10 trust/aggregation tests failed'}
if(($tests -join [Environment]::NewLine) -notmatch 'TOTAL_ASSERTIONS=10/10'){throw 'V10 assertion summary mismatch'}
$messages.Add('V10_ASSERTIONS=10/10')
$verify=Start-Process -FilePath $exe -WorkingDirectory $build -ArgumentList '--check' -PassThru -Wait
$all=Join-Path $build 'verify-all-failures.txt'
if(-not (Test-Path $all)){throw 'No batch Verify failure report generated; inspect launcher-result.log'}
$failed=@(Get-Content $all)
$expect=@(Get-Content (Join-Path $ev 'V10-Unsigned-Audit.json') -Raw | ConvertFrom-Json)
foreach($entry in $expect){
 if(-not($failed -match [regex]::Escape($entry.relative))){throw ('Incomplete Verify failures: '+$entry.relative)}
}
$messages.Add('V10_VERIFY_EXIT='+$verify.ExitCode)
$messages.Add('VERIFY_ALL_FAILURE_COUNT='+$failed.Count)
$messages.Add('VERIFY_ALL_NOTSIGNED_LISTED='+$expect.Count+'/'+$expect.Count)
$messages.Add('CLIENT_EXECUTED=NO')
$messages.Add('PROMOTED=NO')
$messages.Add('BUILD_SHA256='+(Get-FileHash $exe -Algorithm SHA256).Hash)
$messages|Set-Content -LiteralPath $result
$messages|Select-Object -First 9
