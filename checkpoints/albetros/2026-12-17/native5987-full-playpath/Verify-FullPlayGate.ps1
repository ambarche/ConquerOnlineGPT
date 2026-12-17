$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$build=Join-Path $cp 'Build-v6-FullPlay-20261217';$stage='D:\CQ GPT\ClientCandidates\5987-FullPlayStage-20261217\Client'
$good=[string](Join-Path $stage 'Conquer.exe');$bad=[string]'D:\CQ GPT\ClientCandidates\5987-ReadOnlyQualification\Conquer.exe'
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'))
$flags=[Reflection.BindingFlags]'NonPublic,Static';$t=$asm.GetType('Launcher',$true)
$verify=$t.GetMethod('VerifyOriginalExecutableTrust',$flags);$accept=$t.GetMethod('AcceptOriginalTrustResult',$flags)
if($null -eq $verify -or $null -eq $accept){throw 'Real trust gate absent'}
function Accept([int]$code,[string]$path,[string]$rel){$a=New-Object 'object[]' 3;$a[0]=[int]$code;$a[1]=[string]$path;$a[2]=[string]$rel;return [bool]$script:accept.Invoke($null,$a)}
function Verify([string]$path){$a=New-Object 'object[]' 2;$a[0]=[string]$path;$a[1]=[string]'Conquer.exe';$null=$script:verify.Invoke($null,$a)}
$pass=0;$total=0
function Assert([bool]$v,[string]$name){$script:total++;if(-not $v){throw "FAIL $name"};$script:pass++;"PASS $name"}
$exp=[Convert]::ToInt32('800B0101',16);$digest=[Convert]::ToInt32('80096010',16);$rev=[Convert]::ToInt32('800B010C',16);$unsigned=[Convert]::ToInt32('800B0100',16)
Assert (Accept $exp $good 'Conquer.exe') 'pinned_expired_accept'
Assert (-not (Accept 0 $good 'Conquer.exe')) 'success_code_rejected_strict'
Assert (-not (Accept $digest $good 'Conquer.exe')) 'bad_digest_code_rejected'
Assert (-not (Accept $rev $good 'Conquer.exe')) 'revoked_code_rejected'
Assert (-not (Accept $unsigned $good 'Conquer.exe')) 'not_signed_code_rejected'
Assert (-not (Accept $exp $bad 'Conquer.exe')) 'incorrect_hash_rejected'
Assert (-not (Accept $exp $good 'plugins\Conquer.exe')) 'nested_executable_rejected'
Verify $good;Assert $true 'real_winverifytrust_reference_accept'
$rejected=$false;$why='';try{Verify $bad}catch {$rejected=$true;$why=$_.Exception.ToString()}
Assert ($rejected -and $why -match '80096010') 'real_winverifytrust_hashmismatch_rejected'
$manifest=Join-Path $build 'original-client-manifest.txt';$hash=(Get-FileHash $manifest -Algorithm SHA256).Hash
$pin=$asm.GetType('OriginalClientPin').GetField('ManifestHash',[Reflection.BindingFlags]'Public,NonPublic,Static').GetRawConstantValue()
Assert ($hash -eq $pin) 'manifest_hash_pinned_in_binary'
$entry=(Get-Content $manifest | Where-Object {$_ -match '\|Conquer\.exe$'})
Assert (($entry -split '\|')[0] -eq (Get-FileHash $good -Algorithm SHA256).Hash) 'entry_hash_in_manifest'
"TRUST_GATE=$pass/$total"