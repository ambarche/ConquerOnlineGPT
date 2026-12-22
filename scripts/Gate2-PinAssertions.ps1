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
# Start contract: same argument as the old launcher, pinned Server.dat, and no contact with an address that is not on this PC.
$pin=$assembly.GetType('OriginalClientPin',$true); $anyStatic=$flags -bor [Reflection.BindingFlags]::Public
function Pin([string]$name) { return $pin.GetField($name,$anyStatic).GetRawConstantValue() }
$local=$kind.GetMethod('RequireLocalEndpoint',$flags)
function Refusal([string]$address,[int[]]$ports) {
   try { [void]$local.Invoke($null,[object[]]@($address,$ports)); return '' } catch { return $_.Exception.GetBaseException().Message }
}
Case 'start_arguments' ((Pin 'Arguments') -ceq 'blacknull' -and (Pin 'EndpointConfiguration') -ceq 'Server.dat' -and (Pin 'EndpointAddress') -ceq '184.175.115.24')
$files=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
$files.Add('Server.dat',(Get-FileHash (Join-Path $stage 'Server.dat') -Algorithm SHA256).Hash)
$endpoint=$kind.GetMethod('VerifyNewGenerationEndpoint',$flags); $accepted=$true
try { [void]$endpoint.Invoke($null,[object[]]@($stage,$files.PSObject.BaseObject)) } catch { $accepted=$false }
Case 'endpoint_file_accepted' ($accepted -and @(Select-String -LiteralPath (Join-Path (Split-Path $stage) 'original-client-manifest.txt') -SimpleMatch ($files['Server.dat']+'|Server.dat')).Count -eq 1)
$listener=New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback),0
$listener.Start(); $port=$listener.LocalEndpoint.Port
Case 'local_login_accepted' ((Refusal '127.0.0.1' @($port)) -eq '')
$listener.Stop()
Case 'closed_login_port_rejected' ((Refusal '127.0.0.1' @($port)) -like '*does not answer*')
$timer=[Diagnostics.Stopwatch]::StartNew()
Case 'foreign_address_rejected' ((Refusal '203.0.113.7' @(9959,9960)) -like '*is not set up on this PC*' -and $timer.ElapsedMilliseconds -lt 1000)
$login=[Reflection.Assembly]::LoadFrom((Join-Path $build 'Albetros.Login.exe')).GetType('Albetros.Login.LoginServer',$true)
$second=[Activator]::CreateInstance($login,[object[]]@($port,'127.0.0.2'))
Case 'login_listens_on_second_address' ((Refusal '127.0.0.2' @($port)) -eq '' -and (Refusal '127.0.0.1' @($port)) -like '*does not answer*')
if($results.Count -ne 18 -or @($results|Where-Object {-not $_.pass}).Count){
   $results|Where-Object {-not $_.pass}|ForEach-Object {'FAIL '+$_.name}
   throw 'Owner Part A Assist/negative test failed'
}
$results|ConvertTo-Json -Depth 3 |Set-Content -LiteralPath (Join-Path $build 'Gate2.PinAssertions.json') -Encoding UTF8
Write-Output 'PIN_ASSERTIONS=18/18 HOST_ASSIST_REJECTED CHANGED_ASSIST_REJECTED'
