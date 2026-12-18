$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$build=Join-Path $cp 'Build-v9-AssistPinned-20261218'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218'
$client=Join-Path $stage 'Client'
$manifest=Join-Path $build 'original-client-manifest.txt'
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'))
$type=$asm.GetType('Launcher',$true)
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$accept=$type.GetMethod('AcceptOriginalTrustResult',$flags)
$verify=$type.GetMethod('VerifyOriginalExecutableTrust',$flags)
if(-not $accept -or -not $verify){throw 'Compiled gate methods missing'}
function Accept([int]$result,[string]$path,[string]$rel) {
 $a=New-Object 'object[]' 3;$a[0]=$result;$a[1]=$path;$a[2]=$rel
 return [bool]$script:accept.Invoke($null,$a)
}
function Verify([string]$path,[string]$rel) {
 $a=New-Object 'object[]' 2;$a[0]=$path;$a[1]=$rel
 $null=$script:verify.Invoke($null,$a)
}
$pin='11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568'
$exe=Join-Path $client 'Assist.dll'
if((Get-FileHash $exe -Algorithm SHA256).Hash -ne $pin){throw 'Assist changed'}
$mh=(Get-FileHash $manifest -Algorithm SHA256).Hash
$pinInBinary=$asm.GetType('OriginalClientPin').GetField('ManifestHash',[Reflection.BindingFlags]'Public,NonPublic,Static').GetRawConstantValue()
if($mh -ne $pinInBinary){throw 'Manifest pin not embedded'}
$badPath=Join-Path $stage 'negative-fixtures\Assist.dll'
New-Item -ItemType Directory (Split-Path $badPath -Parent) -Force|Out-Null
Copy-Item -LiteralPath $exe -Destination $badPath -Force
$bytes=[IO.File]::ReadAllBytes($badPath)
$bytes[$bytes.Length-33]=$bytes[$bytes.Length-33] -bxor 1
[IO.File]::WriteAllBytes($badPath,$bytes)
$nosig=[Convert]::ToInt32('800B0100',16)
$expire=[Convert]::ToInt32('800B0101',16)
$digest=[Convert]::ToInt32('80096010',16)
$pass=0;$total=0
function Check([string]$name,[bool]$value) {
 $script:total++
 if(-not $value){throw "FAIL $name"}
 $script:pass++
 "PASS $name"
}
Check 'correct_assist_pin' (Accept $nosig $exe 'Assist.dll')
Verify $exe 'Assist.dll';Check 'actual_unsigned_assist_verified' $true
Check 'modified_assist_hash_rejected' (-not(Accept $nosig $badPath 'Assist.dll'))
$rejected=$false
try{Verify $badPath 'Assist.dll'}catch{$rejected=$true}
Check 'modified_assist_real_rejected' $rejected
Check 'other_unsigned_rejected' (-not(Accept $nosig (Join-Path $client 'C3_CORE_DLL.dll') 'C3_CORE_DLL.dll'))
Check 'CSV1Hook_rejected' (-not(Accept 0 $exe 'CSV1Hook.dll'))
Check 'CSV3Hook_rejected' (-not(Accept 0 $exe 'CSV3Hook.dll'))
Check 'NewGeneration_exe_rejected' (-not(Accept 0 $exe '-NewGeneration-.exe'))
Check 'bad_digest_rejected' (-not(Accept $digest $exe 'Assist.dll'))
Check 'Conquer_expired_pin_retained' (Accept $expire (Join-Path $client 'Conquer.exe') 'Conquer.exe')
'ASSIST_GATE_ASSERTIONS='+$pass+'/'+$total
'MANIFEST_PIN=PASS'
