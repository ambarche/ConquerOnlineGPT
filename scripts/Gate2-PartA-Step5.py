from pathlib import Path
R=Path('D:/CQ GPT/ConquerOnlineGPT-CP03')
source=R/'src/ClassicEvolution.NativeBaseline/Launcher/OriginalBaseline.cs'
test=R/'scripts/Gate2-PinAssertions.ps1'
assist=Path('D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client/Assist.dll')
import hashlib
sha=hashlib.sha256(assist.read_bytes()).hexdigest().upper()
if sha!='11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568':
 raise SystemExit('Assist SHA identity drift; reject')
s=source.read_text(encoding='utf-8-sig')
if 'ApprovedSandboxPackedAssist' not in s:
 marker='static void VerifyOriginalExecutableTrust(string path,string relative)'
 helper='''// Owner-approved sandbox-only legacy packed Assist DLL. Never a host exception.
static bool IsApprovedWindowsSandboxGuest()
{
  try {
    var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
    if(identity==null || !identity.IsAuthenticated || identity.User==null) return false;
    return identity.Name.EndsWith(@"\\WDAGUtilityAccount",StringComparison.OrdinalIgnoreCase)
      && identity.User.Value.EndsWith("-504",StringComparison.Ordinal)
      && Directory.Exists(@"C:\\Users\\WDAGUtilityAccount");
  } catch { return false; }
}
static bool ApprovedSandboxPackedAssist(string path,string relative)
{
  return String.Equals(relative,"Assist.dll",StringComparison.OrdinalIgnoreCase)
    && IsApprovedWindowsSandboxGuest()
    && Matches(path,"11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568");
}

'''
 if s.count(marker)!=1:raise SystemExit('WVT method position drift')
 s=s.replace(marker,helper+marker,1)
 old='(unchecked((uint)result)==0x800B0100u && ApprovedLegacyUnsignedOfficialFile(path,relative))'
 new=old+' || (unchecked((uint)result)==0x800B0100u && ApprovedSandboxPackedAssist(path,relative))'
 if s.count(old)!=1:raise SystemExit('WVT gate drift')
 s=s.replace(old,new,1)
 source.write_text(s,encoding='utf-8')
else:raise SystemExit('Step5 source already changed')
ps=r'''[CmdletBinding()]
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
$unverified=@('Chat.dll','GameData.dll','RoleView.dll')
Case 'unproven_3_rejected' (-not (@($unverified|Where-Object {Allowed $expired (Join-Path $stage $_) $_}).Count -gt 0))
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
    Case 'modified_Assist_digest_rejected' ($expected -ne $tampered -and -not (Allowed $assist $fake 'Assist.dll'))
} finally { if(Test-Path $fake){Remove-Item -LiteralPath $fake -Force} }
Case 'other_named_file_not_assist' (-not (Allowed $assist (Join-Path $stage 'Assist.dll') 'Net.dll'))
if($results.Count -ne 10 -or @($results|Where-Object {-not $_.pass}).Count){
   $results|Where-Object {-not $_.pass}|ForEach-Object {'FAIL '+$_.name}
   throw 'Owner Part A Assist/negative test failed'
}
$results|ConvertTo-Json -Depth 3 |Set-Content -LiteralPath (Join-Path $build 'Gate2.PinAssertions.json') -Encoding UTF8
Write-Output 'PART_A_STEP5_NEGATIVE_ASSERTIONS=10/10 HOST_ASSIST_REJECTED CHANGED_ASSIST_REJECTED'
'''
test.write_text(ps,encoding='utf-8')
print('STEP5_SOURCE_AND_TEST_WRITTEN; ASSIST_SANDBOX_ONLY; NO_EXECUTION')
