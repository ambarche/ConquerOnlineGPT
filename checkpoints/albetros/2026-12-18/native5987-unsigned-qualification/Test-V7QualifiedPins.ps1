$ErrorActionPreference='Stop'
$root='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$build=Join-Path $root 'Build-v7-UnsignedQualified-20261218'
$client='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client'
$fixture='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\negative-fixtures'
New-Item -ItemType Directory -Path $fixture -Force|Out-Null
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'))
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$type=$asm.GetType('Launcher',$true)
$accept=$type.GetMethod('AcceptOriginalTrustResult',$flags)
$verify=$type.GetMethod('VerifyOriginalExecutableTrust',$flags)
if(-not $accept -or -not $verify){throw 'Trust gate not found'}
function Accept([int]$result,[string]$path,[string]$rel) {
 $args=New-Object 'object[]' 3
 $args[0]=[int]$result;$args[1]=[string]$path;$args[2]=[string]$rel
 return [bool]$script:accept.Invoke($null,$args)
}
function ActualVerify([string]$path,[string]$rel) {
 $args=New-Object 'object[]' 2
 $args[0]=[string]$path;$args[1]=[string]$rel
 $null=$script:verify.Invoke($null,$args)
}
$pass=0;$total=0
function Assert([bool]$cond,[string]$name) {
 $script:total++
 if(-not $cond){throw "FAIL $name"}
 $script:pass++; "PASS $name"
}
$expire=[Convert]::ToInt32('800B0101',16)
$nosig=[Convert]::ToInt32('800B0100',16)
$badDigest=[Convert]::ToInt32('80096010',16)
$revoked=[Convert]::ToInt32('800B010C',16)
$exe=Join-Path $client 'Conquer.exe'
$badExe='D:\CQ GPT\ClientCandidates\5987-ReadOnlyQualification\Conquer.exe'
Assert (Accept $expire $exe 'Conquer.exe') 'pinned_expired_entry'
Assert (-not (Accept $expire $badExe 'Conquer.exe')) 'modified_conquer_rejected'
Assert (-not (Accept 0 $exe 'Conquer.exe')) 'wrong_signer_result_rejected'
Assert (-not (Accept $revoked $exe 'Conquer.exe')) 'revoked_rejected'
$approved=@('C3_CORE_DLL.dll','DataThread.dll','graphic.dll','GraphicData.dll','msvcp60.dll','Role3D.dll','TqPackage.dll','TqPackageWdf.dll','Microsoft.VC90.MFC\mfcm90.dll')
foreach($rel in $approved) {
 $f=Join-Path $client $rel
 Assert (Accept $nosig $f $rel) "eligible_$rel"
 Assert (-not (Accept $badDigest $f $rel)) "eligible_bad_digest_$rel"
}
$assist=Join-Path $client 'Assist.dll'
Assert (-not (Accept $nosig $assist 'Assist.dll')) 'unqualified_assist_rejected'
$badAssist=Join-Path $fixture 'Assist.dll'
Copy-Item $assist $badAssist -Force
$bytes=[IO.File]::ReadAllBytes($badAssist)
$bytes[$bytes.Length-32]=$bytes[$bytes.Length-32] -bxor 1
[IO.File]::WriteAllBytes($badAssist,$bytes)
Assert ((Get-FileHash $badAssist -Algorithm SHA256).Hash -ne (Get-FileHash $assist -Algorithm SHA256).Hash) 'assist_mutation_real'
Assert (-not (Accept $nosig $badAssist 'Assist.dll')) 'modified_assist_rejected'
$badPinned=Join-Path $fixture 'C3_CORE_DLL.dll'
Copy-Item (Join-Path $client 'C3_CORE_DLL.dll') $badPinned -Force
$bytes=[IO.File]::ReadAllBytes($badPinned);$bytes[$bytes.Length-32]=$bytes[$bytes.Length-32] -bxor 1;[IO.File]::WriteAllBytes($badPinned,$bytes)
Assert (-not (Accept $nosig $badPinned 'C3_CORE_DLL.dll')) 'modified_eligible_pin_rejected'
Assert (-not (Accept $nosig (Join-Path $client 'Net.dll') 'Net.dll')) 'hook_import_net_not_whitelisted'
Assert (-not (Accept $nosig $assist 'CSV1Hook.dll')) 'banned_hook_name_rejected'
ActualVerify $exe 'Conquer.exe';Assert $true 'actual_winverifytrust_expired_conquer'
ActualVerify (Join-Path $client 'C3_CORE_DLL.dll') 'C3_CORE_DLL.dll';Assert $true 'actual_winverifytrust_unsigned_whitelist'
$rejected=$false;$why=''
try { ActualVerify $assist 'Assist.dll' } catch { $rejected=$true; $why=$_.Exception.ToString() }
Assert ($rejected -and $why -match '800B0100') 'actual_unqualified_assist_rejected'
$rejected=$false;$why=''
try { ActualVerify $badAssist 'Assist.dll' } catch { $rejected=$true; $why=$_.Exception.ToString() }
Assert ($rejected -and $why -match '800B0100') 'actual_modified_assist_rejected'
$expected=(Get-FileHash (Join-Path $build 'original-client-manifest.txt') -Algorithm SHA256).Hash
$actual=$asm.GetType('OriginalClientPin').GetField('ManifestHash',[Reflection.BindingFlags]'Public,NonPublic,Static').GetRawConstantValue()
Assert ($expected -eq $actual) 'full_manifest_pinned_to_binary'
"V7_TRUST_TESTS=$pass/$total"
