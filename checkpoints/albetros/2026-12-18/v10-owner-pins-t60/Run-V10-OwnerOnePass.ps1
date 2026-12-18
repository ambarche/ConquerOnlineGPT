$ErrorActionPreference='Stop'
$ev='D:\CQ GPT\ClientCandidates\5987-ArchiveReference\StaticEvidence-20261218'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218'
$src=Join-Path $cp 'Source-v10-BatchVerify-20261218'
$build=Join-Path $cp 'Build-v10-BatchVerify-20261218'
$log=Join-Path $ev 'V10-Owner-OnePass-Result.log'
$summary=New-Object 'System.Collections.Generic.List[string]'
$prep=& py -3.13 (Join-Path $ev 'Prepare-V10-OwnerApprovedPins.py') 2>&1
if($LASTEXITCODE){$prep|Select-Object -Last 5;throw 'Owner pin qualification failed'}
$summary.Add('PIN_QUALIFICATION='+($prep|Where-Object {$_ -like 'QUALIFIED_PINS=*'}|Select-Object -First 1))
$compiler=& dotnet 'C:\Program Files\dotnet\sdk\9.0.321\Roslyn\bincore\csc.dll' ('@'+(Join-Path $src 'Launcher.rsp')) 2>&1
$compiler|Set-Content (Join-Path $ev 'V10-OwnerBuild.log')
if($LASTEXITCODE){$compiler|Select-Object -Last 6;throw 'Launcher build failed'}
$launcher=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
if(-not(Test-Path $launcher)){throw 'Launcher compiler produced no output'}
$summary.Add('V10_X86_BUILD=PASS')
$csc='C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
$tests=Join-Path $ev 'V10-OwnerPins-Fixture.exe'
$compile=& $csc /nologo /warnaserror+ /platform:x86 /target:exe /optimize+ ("/out:"+$tests) (Join-Path $ev 'V10-OwnerPins-Fixture.cs') 2>&1
$compile|Set-Content (Join-Path $ev 'V10-OwnerFixture-Build.log')
if($LASTEXITCODE){$compile|Select-Object -Last 5;throw 'Fixture compile failed'}
$fixture=Join-Path $stage 'negative-fixtures\V10-OwnerPins'
$actualTests=& $tests $build (Join-Path $stage 'Client') $fixture 2>&1
$actualTests|Set-Content (Join-Path $ev 'V10-OwnerFixture-Test.log')
if($LASTEXITCODE){$actualTests|Select-Object -Last 5;throw 'Trust fixture failed'}
if(-not ($actualTests -match '^V10_ASSERTIONS=10/10$')){throw 'Fixture did not report 10/10'}
$summary.Add('V10_TRUST_AND_AGGREGATION=10/10_PASS')
$aggregated=Join-Path $build 'verify-all-failures.txt'
if(Test-Path $aggregated){Remove-Item -LiteralPath $aggregated -Force}
$process=Start-Process -FilePath $launcher -WorkingDirectory $build -ArgumentList '--check' -Wait -PassThru
$exit=$process.ExitCode
$failures=if(Test-Path $aggregated){@(Get-Content -LiteralPath $aggregated)}else{@()}
$report=Join-Path $build 'launcher-result.log'
$logger=if(Test-Path $report){@(Get-Content $report -Tail 3)}else{@()}
$actualFailureNames=@(foreach($file in @('Assist.dll','DataThread.dll','msvcp60.dll','Microsoft.VC90.MFC\mfcm90.dll','Net.dll','Chat.dll','GameData.dll','ndist.dll','NdSafeDll.dll','NDSound.dll','RoleView.dll')){
 if([string]::Join([Environment]::NewLine,$failures).Contains($file)){$file}
})
$summary.Add('V10_VERIFY_EXIT='+$exit)
$summary.Add('V10_ALL_FAILURES='+$failures.Count)
$summary.Add('V10_EXPECTED_FAILURE_NAMES='+$actualFailureNames.Count+'/11')
if($exit -ne 0 -or $failures.Count -ne 0) {
 $summary.Add('V10_PROMOTED=NO')
} else {
 $summary.Add('V10_PROMOTED=ELIGIBLE_FOLLOWING_ALL_GATES')
}
$summary.Add('V10_SHA256='+(Get-FileHash $launcher -Algorithm SHA256).Hash)
$summary.Add('ACTIVE_SERVERS=UNCHANGED')
$summary|Set-Content -LiteralPath $log
$summary|Select-Object -First 9
if($exit -ne 0 -and $failures.Count -eq 0){$logger|Select-Object -Last 2}
