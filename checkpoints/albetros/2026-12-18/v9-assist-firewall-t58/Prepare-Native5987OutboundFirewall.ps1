[CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
param([ValidateSet('Check','Apply','Cleanup')][string]$Action='Check')
$ErrorActionPreference='Stop'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218'
$exe=Join-Path $stage 'Client\Conquer.exe'
$pin='79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223'
$alias='184.175.115.24'
$r4='CE5987-Staged-BlockRemoteIPv4'
$r6='CE5987-Staged-BlockInternetIPv6'
$rules=@($r4,$r6)
$journal=Join-Path $stage 'firewall-owned-state.json'
$ports=@(9959,9960,5816)
function OwnedRules { @(foreach($n in $rules){Get-NetFirewallRule -PolicyStore PersistentStore -Name $n -ErrorAction SilentlyContinue}) }
function AliasIsLocal {
 $ips=@(Get-NetIPAddress -IPAddress $alias -AddressFamily IPv4 -ErrorAction SilentlyContinue)
 if($ips.Count -ne 1){return $false}
 $adapter=Get-NetAdapter -InterfaceIndex $ips[0].InterfaceIndex -ErrorAction SilentlyContinue
 return ($null -ne $adapter -and $adapter.InterfaceDescription -match 'Loopback|KM-TEST')
}
function Connected([string]$ip,[int]$port) {
 $tcp=New-Object Net.Sockets.TcpClient
 try{$a=$tcp.BeginConnect($ip,$port,$null,$null);if(-not $a.AsyncWaitHandle.WaitOne(600)){return $false};$tcp.EndConnect($a);return $true}
 catch{return $false}
 finally{$tcp.Dispose()}
}
function CheckPorts {
 $present=AliasIsLocal
 foreach($p in $ports){
  'LOCAL_127_'+$p+'='+$(if(Connected '127.0.0.1' $p){'CONNECTED'}else{'UNAVAILABLE'})
  if($present){'ALIAS_'+$p+'='+$(if(Connected $alias $p){'CONNECTED'}else{'UNAVAILABLE'})}
  else{'ALIAS_'+$p+'=NOT_CONFIGURED'}
 }
}
function NeedAdmin {
 $pr=New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
 if(-not $pr.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Admin required for Apply/Cleanup'}
}
function ValidateRule([string]$name) {
 $found=@(Get-NetFirewallRule -Name $name -PolicyStore PersistentStore -ErrorAction SilentlyContinue)
 if($found.Count -ne 1){throw 'Owned rule missing or duplicated'}
 $rule=$found[0];$application=$rule|Get-NetFirewallApplicationFilter
 if($rule.Direction -ne 'Outbound' -or $rule.Action -ne 'Block' -or $application.Program -ne $exe){throw 'Rule path or direction modified'}
}
if(-not(Test-Path $exe -PathType Leaf)){throw 'Staged Conquer.exe missing'}
if((Get-FileHash $exe -Algorithm SHA256).Hash -ne $pin){throw 'Staged Conquer.exe hash mismatch'}
if($Action -eq 'Check'){
 'VIRUSTOTAL=UNKNOWN'
 'RULES_PRESENT='+@(OwnedRules).Count
 'JOURNAL_PRESENT='+(Test-Path $journal)
 CheckPorts
 'CHECK_ONLY=NO_CONFIGURATION_CHANGES'
 return
}
NeedAdmin
if($Action -eq 'Apply'){
 if(Test-Path $journal){throw 'Owned journal already exists'}
 if(@(OwnedRules).Count){throw 'Rule collision'}
 if(-not (AliasIsLocal)){throw 'Dedicated loopback alias required'}
 foreach($p in $ports){
  if(-not(Connected '127.0.0.1' $p)){throw "127.0.0.1:$p unavailable"}
  if(-not(Connected $alias $p)){throw "$($alias):$p unavailable"}
 }
 if(-not $PSCmdlet.ShouldProcess($exe,'Create app-only outbound block outside 127/8 and alias')){return}
 # Blocks all other IPv4 destinations (stricter than internet-only).
 $range4=@('0.0.0.0-126.255.255.255','128.0.0.0-184.175.115.23','184.175.115.25-255.255.255.255')
 $state=@{Exe=$exe;SHA256=$pin;Rules=$rules}
 [IO.File]::WriteAllText($journal,($state|ConvertTo-Json -Compress),(New-Object Text.UTF8Encoding($false)))
 try {
  New-NetFirewallRule -Name $r4 -DisplayName $r4 -Direction Outbound -Action Block -Program $exe -RemoteAddress $range4 -Profile Any -ErrorAction Stop|Out-Null
  New-NetFirewallRule -Name $r6 -DisplayName $r6 -Direction Outbound -Action Block -Program $exe -RemoteAddress Internet6 -Profile Any -ErrorAction Stop|Out-Null
  ValidateRule $r4;ValidateRule $r6
  'APPLY_COMPLETE'
 }catch{
  foreach($r in $rules){Get-NetFirewallRule -Name $r -PolicyStore PersistentStore -ErrorAction SilentlyContinue|Remove-NetFirewallRule -ErrorAction SilentlyContinue}
  Remove-Item $journal -Force -ErrorAction SilentlyContinue
  throw
 }
 return
}
if(-not(Test-Path $journal)){throw 'No script-owned firewall journal'}
$state=Get-Content $journal -Raw|ConvertFrom-Json
if($state.Exe -ne $exe -or $state.SHA256 -ne $pin){throw 'Journal mismatch'}
ValidateRule $r4;ValidateRule $r6
if(-not $PSCmdlet.ShouldProcess($exe,'Remove only script-owned firewall rules')){return}
foreach($r in $rules){Remove-NetFirewallRule -Name $r -PolicyStore PersistentStore -ErrorAction Stop}
Remove-Item $journal -Force
'CLEANUP_COMPLETE'
