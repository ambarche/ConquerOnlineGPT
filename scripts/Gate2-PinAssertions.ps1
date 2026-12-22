[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$root='D:\CQ GPT\ConquerOnlineGPT-CP03'
$build=Join-Path $root 'build\ClassicEvolution.Native'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client'
$exe=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
$hostName=[Security.Principal.WindowsIdentity]::GetCurrent().Name
if($hostName.EndsWith('\WDAGUtilityAccount',[StringComparison]::OrdinalIgnoreCase)){
  throw 'This negative test must run on the HOST, not Sandbox'
}
$assembly=[Reflection.Assembly]::LoadFrom($exe)
$kind=$assembly.GetType('Launcher',$true)
$flags=[Reflection.BindingFlags]::Static -bor [Reflection.BindingFlags]::NonPublic
$expired=$kind.GetMethod('ApprovedLegacyExpiredCertificateFile',$flags)
$unsigned=$kind.GetMethod('ApprovedLegacyUnsignedOfficialFile',$flags)
$assist=$kind.GetMethod('ApprovedSandboxPackedAssist',$flags)
$isGuest=$kind.GetMethod('IsApprovedWindowsSandboxGuest',$flags)
if(-not ($expired -and $unsigned -and $assist -and $isGuest)){throw 'Compiled trust gates missing'}
$results=New-Object 'System.Collections.Generic.List[object]'
function Case([string]$name,[bool]$condition) {
   $script:results.Add([pscustomobject]@{name=$name;pass=$condition})
}
function Allowed($method,[string]$path,[string]$name) {
   return [bool]$method.Invoke($null,[object[]]@($path,$name))
}
Case 'Conquer_exact_SHA' (Allowed $expired (Join-Path $stage 'Conquer.exe') 'Conquer.exe')
Case 'NdSafeDll_official6090' (Allowed $expired (Join-Path $stage 'NdSafeDll.dll') 'NdSafeDll.dll')
$patch5986=@('Chat.dll','GameData.dll','RoleView.dll')
Case 'patch5986_3_exact_SHA' (@($patch5986|Where-Object {Allowed $expired (Join-Path $stage $_) $_}).Count -eq 3)
Case 'patch5986_swapped_names_rejected' (@(foreach($file in $patch5986){foreach($name in $patch5986){if($file -ne $name -and (Allowed $expired (Join-Path $stage $file) $name)){$name}}}).Count -eq 0)
Case 'Net_rejected' (-not (Allowed $unsigned (Join-Path $stage 'Net.dll') 'Net.dll'))
Case 'DataThread_official6090' (Allowed $unsigned (Join-Path $stage 'DataThread.dll') 'DataThread.dll')
Case 'engine_official6090' (Allowed $unsigned (Join-Path $stage 'C3_CORE_DLL.dll') 'C3_CORE_DLL.dll')
Case 'Assist_host_rejected' (-not (Allowed $assist (Join-Path $stage 'Assist.dll') 'Assist.dll'))
Case 'host_not_sandbox_guest' (-not [bool]$isGuest.Invoke($null,[object[]]@()))
$fake=Join-Path $build 'Assist.changed.tmp'
try {
    [IO.File]::WriteAllBytes($fake,[byte[]](1,2,3,4,5,6,7))
    $expected=(Get-FileHash (Join-Path $stage 'Assist.dll') -Algorithm SHA256).Hash
    $tampered=(Get-FileHash $fake -Algorithm SHA256).Hash
    Case 'patch5986_modified_rejected' (@($patch5986|Where-Object {Allowed $expired $fake $_}).Count -eq 0)
    Case 'modified_Assist_digest_rejected' ($expected -ne $tampered -and -not (Allowed $assist $fake 'Assist.dll'))
} finally { if(Test-Path $fake){Remove-Item -LiteralPath $fake -Force} }
Case 'other_named_file_not_assist' (-not (Allowed $assist (Join-Path $stage 'Assist.dll') 'Net.dll'))
if($results.Count -ne 12 -or @($results|Where-Object {-not $_.pass}).Count){
   $results|Where-Object {-not $_.pass}|ForEach-Object {'FAIL '+$_.name}
   throw 'Owner Part A Assist/negative test failed'
}
$results|ConvertTo-Json -Depth 3 |Set-Content -LiteralPath (Join-Path $build 'Gate2.PinAssertions.json') -Encoding UTF8
Write-Output 'PIN_ASSERTIONS=12/12 HOST_ASSIST_REJECTED CHANGED_ASSIST_REJECTED'
