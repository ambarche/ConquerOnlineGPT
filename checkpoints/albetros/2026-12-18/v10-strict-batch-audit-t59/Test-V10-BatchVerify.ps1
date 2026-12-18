$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$build=Join-Path $cp 'Build-v10-BatchVerify-20261218'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218'
$client=Join-Path $stage 'Client'
$fixture=Join-Path $stage 'negative-fixtures\V10-BatchTrust'
New-Item -ItemType Directory -Path $fixture -Force|Out-Null
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'))
$type=$assembly.GetType('Launcher',$true)
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$accept=$type.GetMethod('AcceptOriginalTrustResult',$flags)
$tree=$type.GetMethod('CheckOriginalTree',$flags)
if(-not $accept -or -not $tree){throw 'Compiled security methods missing'}
function Accept([int]$result,[string]$path,[string]$relative){
 $args=New-Object 'object[]' 3
 $args[0]=$result;$args[1]=$path;$args[2]=$relative
 return [bool]$script:accept.Invoke($null,$args)
}
$total=0;$pass=0
function Check([string]$name,[bool]$test){
 $script:total++
 if(-not $test){throw "FAIL $name"}
 $script:pass++
 "PASS $name"
}
$nosig=[Convert]::ToInt32('800B0100',16)
$expired=[Convert]::ToInt32('800B0101',16)
Check 'original_conquer_expired_digest_pin' (Accept $expired (Join-Path $client 'Conquer.exe') 'Conquer.exe')
Check 'assist_requires_unreported_virus_total_owner_approval' (-not(Accept $nosig (Join-Path $client 'Assist.dll') 'Assist.dll'))
Check 'C3_CORE_unsigned_not_qualified' (-not(Accept $nosig (Join-Path $client 'C3_CORE_DLL.dll') 'C3_CORE_DLL.dll'))
Check 'DataThread_process_import_rejected' (-not(Accept $nosig (Join-Path $client 'DataThread.dll') 'DataThread.dll'))
Check 'hooked_Net_unsigned_rejected' (-not(Accept $nosig (Join-Path $client 'Net.dll') 'Net.dll'))
Check 'CSV1Hook_rejected_even_with_signed_status' (-not(Accept 0 (Join-Path $client 'Assist.dll') 'CSV1Hook.dll'))
Check 'NewGeneration_launcher_rejected_even_signed' (-not(Accept 0 (Join-Path $client 'Assist.dll') '-NewGeneration-.exe'))
Check 'valid_existing_signed_dependency_accepted' (Accept 0 (Join-Path $client 'AntiRobotClient.dll') 'AntiRobotClient.dll')
$files=@('C3_CORE_DLL.dll','DataThread.dll','Assist.dll','version.dat','Server.dat')
$manifest=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($name in $files){
 $src=Join-Path $client $name
 Copy-Item $src (Join-Path $fixture $name) -Force
 $manifest.Add($name,(Get-FileHash $src -Algorithm SHA256).Hash)
}
$modified=Join-Path $fixture 'C3_CORE_DLL.dll'
$raw=[IO.File]::ReadAllBytes($modified)
$raw[$raw.Length-20]=$raw[$raw.Length-20] -bxor 1
[IO.File]::WriteAllBytes($modified,$raw)
$repair=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$errors=''
try{
 $args=New-Object 'object[]' 3
 $args[0]=$fixture;$args[1]=$manifest;$args[2]=$repair
 $null=$tree.Invoke($null,$args)
}catch{$errors=$_.Exception.ToString()}
$report=Join-Path $build 'verify-all-failures.txt'
$diagnostic=if(Test-Path $report){Get-Content $report -Raw}else{''}
Check 'batch_reports_modified_file_and_multiple_unsigned' ($errors -match 'Verify files found' -and
 $diagnostic -match 'integrity check failed: C3_CORE_DLL.dll' -and
 $diagnostic -match 'trust check failed: DataThread.dll' -and
 $diagnostic -match 'trust check failed: Assist.dll')
$mh=(Get-FileHash (Join-Path $build 'original-client-manifest.txt') -Algorithm SHA256).Hash
$compiled=$assembly.GetType('OriginalClientPin').GetField('ManifestHash',[Reflection.BindingFlags]'Public,NonPublic,Static').GetRawConstantValue()
Check 'full_stage_manifest_matches_compiled_pin' ($mh -eq $compiled)
'TOTAL_ASSERTIONS='+$pass+'/'+$total
'NO_LIVE_CLIENT_EXECUTION'
