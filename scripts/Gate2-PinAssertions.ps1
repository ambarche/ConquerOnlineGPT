[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$build='D:\CQ GPT\ConquerOnlineGPT-CP03\build\ClassicEvolution.Native'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client'
$assembly=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
if(-not(Test-Path -LiteralPath $assembly)){throw 'Launcher build missing'}
$loaded=[Reflection.Assembly]::LoadFrom($assembly)
$kind=$loaded.GetType('Launcher',$true)
$flags=[Reflection.BindingFlags]::NonPublic -bor [Reflection.BindingFlags]::Static
$expired=$kind.GetMethod('ApprovedLegacyExpiredCertificateFile',$flags)
$unsigned=$kind.GetMethod('ApprovedLegacyUnsignedOfficialFile',$flags)
if(-not $expired -or -not $unsigned){throw 'Approved pin methods not compiled into launcher'}
$results=@()
function AssertPin([string]$label,[object]$method,[string]$path,[string]$relative,[bool]$expect) {
    $actual=[bool]$method.Invoke($null,[object[]]@($path,$relative))
    $script:results+= [pscustomobject]@{case=$label;pass=($actual -eq $expect);expected=$expect;actual=$actual}
}
foreach($name in @('Conquer.exe','Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll')){
    AssertPin ('expired_allowed_'+$name) $expired (Join-Path $stage $name) $name $true
}
AssertPin 'Net_NOT_allowed_by_expired_pin' $expired (Join-Path $stage 'Net.dll') 'Net.dll' $false
$fake=Join-Path $build 'trust_negative_tampered.tmp'
try {
    [IO.File]::WriteAllBytes($fake,[byte[]](1,2,3,4,5,6))
    AssertPin 'tampered_Conquer_NOT_allowed' $expired $fake 'Conquer.exe' $false
} finally { if(Test-Path $fake){Remove-Item $fake -Force} }
AssertPin 'DataThread_official_unsigned' $unsigned (Join-Path $stage 'DataThread.dll') 'DataThread.dll' $true
AssertPin 'engine_official_unsigned' $unsigned (Join-Path $stage 'C3_CORE_DLL.dll') 'C3_CORE_DLL.dll' $true
AssertPin 'Net_NOT_allowed_by_unsigned_pin' $unsigned (Join-Path $stage 'Net.dll') 'Net.dll' $false
$count=@($results|Where-Object pass).Count
if($results.Count -ne 10 -or $count -ne 10){
   $results|Where-Object {-not $_.pass}|ForEach-Object {'FAIL '+$_.case}
   throw ('Strict launcher pin policy '+$count+'/'+$results.Count)
}
$out=Join-Path $build 'Gate2.PinAssertions.json'
$results|ConvertTo-Json -Depth 4|Set-Content -LiteralPath $out -Encoding UTF8
'PIN_POLICY_ASSERTIONS=10/10; NEGATIVE_TAMPER_AND_NET=PASS'
