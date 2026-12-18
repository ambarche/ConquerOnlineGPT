[CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
param(
 [ValidateSet('Check','Apply','Cleanup')][string]$Action='Check',
 [string]$InterfaceAlias='',
 [switch]$AcknowledgeUnverifiedEndpoint
)
$ErrorActionPreference='Stop'
$ip='184.175.115.24'
$target='127.0.0.1'
$ports=@(9959,9960)
$state=Join-Path $env:LOCALAPPDATA 'ClassicEvolution\CP03\Native5987Loopback-state.json'
$stage='D:\CQ GPT\ClientCandidates\5987-PinnedStage-20261217\Conquer.exe'
$pin='79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223'
function AssertServerListeners {
 foreach($port in $ports){
  $items=@(Get-NetTCPConnection -State Listen -LocalAddress $target -LocalPort $port -ErrorAction SilentlyContinue)
  if($items.Count -ne 1){throw "Expected exactly one native Login listener at ${target}:$port"}
  $owner=Get-Process -Id $items[0].OwningProcess -ErrorAction Stop
  if($owner.ProcessName -ne 'Albetros.Login'){throw "Unexpected listener owner on port $port"}
 }
}
function ProxyLines { @(netsh interface portproxy show v4tov4) }
function ProxyEntry([int]$port) {
 $pattern='^\s*'+[regex]::Escape($ip)+'\s+'+$port+'\s+'+[regex]::Escape($target)+'\s+'+$port+'\s*$'
 return @(ProxyLines | Where-Object {$_ -match $pattern}).Count -eq 1
}
function CheckAdmin {
 $identity=[Security.Principal.WindowsIdentity]::GetCurrent()
 $principal=New-Object Security.Principal.WindowsPrincipal($identity)
 if(-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Elevation required; do not bypass UAC'}
}
function ExistingIp { @(Get-NetIPAddress -AddressFamily IPv4 -IPAddress $ip -ErrorAction SilentlyContinue) }
if($Action -eq 'Check') {
 'UNVERIFIED: native Server.dat endpoint contents have not been qualified.'
 'APPROVED_PIN='+$pin
 'CURRENT_ALIAS_COUNT='+@(ExistingIp).Count
 'PORTPROXY_CONNECT_TARGET='+$target
 'PORTPROXY_ENTRIES=';ProxyLines
 'SCRIPT_NETWORK_CHANGES=NONE'
 return
}
CheckAdmin
if($Action -eq 'Apply') {
 if(-not $AcknowledgeUnverifiedEndpoint){throw 'Use -AcknowledgeUnverifiedEndpoint only after owner reviews native Server.dat mapping'}
 if(-not (Test-Path $stage -PathType Leaf) -or (Get-FileHash $stage -Algorithm SHA256).Hash -ne $pin){throw 'Staged executable hash mismatch'}
 if(-not $InterfaceAlias){throw 'Explicit Loopback -InterfaceAlias required'}
 $adapter=Get-NetAdapter -Name $InterfaceAlias -ErrorAction Stop
 if($adapter.InterfaceDescription -notmatch 'Loopback|KM-TEST'){throw 'Only a dedicated Windows loopback adapter is allowed'}
 if($adapter.Status -ne 'Up'){throw 'Loopback adapter must be Up'}
 if((Get-Service iphlpsvc).Status -ne 'Running'){throw 'IP Helper service is required; do not start it automatically'}
 AssertServerListeners
 if(Test-Path $state){throw 'Existing owner state requires Cleanup/reconciliation'}
 if(@(ExistingIp).Count -ne 0){throw 'Alias address exists; refusing to take ownership'}
 foreach($port in $ports){
  if(@(ProxyLines | Where-Object {$_ -match ('^\s*'+[regex]::Escape($ip)+'\s+'+$port+'\s+')}).Count){throw "Existing proxy on $port"}
 }
 if(-not $PSCmdlet.ShouldProcess("$InterfaceAlias / $ip / 9959,9960",'Create temporary loopback alias and local Login portproxies')){return}
 $dir=Split-Path $state -Parent
 New-Item -ItemType Directory -Path $dir -Force | Out-Null
 $journal=[pscustomobject]@{InterfaceIndex=[int]$adapter.ifIndex;Address=$ip;Target=$target;Ports=$ports;State='Applying'}
 [IO.File]::WriteAllText($state,($journal|ConvertTo-Json -Compress),(New-Object Text.UTF8Encoding($false)))
 try {
  New-NetIPAddress -InterfaceIndex $adapter.ifIndex -IPAddress $ip -PrefixLength 32 -AddressFamily IPv4 -SkipAsSource $true -PolicyStore ActiveStore -ErrorAction Stop | Out-Null
  foreach($port in $ports){
   & netsh interface portproxy add v4tov4 "listenaddress=$ip" "listenport=$port" "connectaddress=$target" "connectport=$port" | Out-Null
   if($LASTEXITCODE -ne 0 -or -not (ProxyEntry $port)){throw "Portproxy verification failed for $port"}
  }
  $journal.State='Applied'
  [IO.File]::WriteAllText($state,($journal|ConvertTo-Json -Compress),(New-Object Text.UTF8Encoding($false)))
  'ALIAS_PORTPROXY_APPLIED; no firewall rules or server changes; run -Action Cleanup afterward.'
 } catch {
  foreach($port in $ports){if(ProxyEntry $port){& netsh interface portproxy delete v4tov4 "listenaddress=$ip" "listenport=$port" | Out-Null}}
  if(@(ExistingIp).Count -eq 1){Remove-NetIPAddress -InterfaceIndex $adapter.ifIndex -IPAddress $ip -Confirm:$false -ErrorAction SilentlyContinue}
  if(@(ExistingIp).Count -eq 0){Remove-Item $state -Force -ErrorAction SilentlyContinue}
  throw
 }
 return
}
if(-not (Test-Path $state)){throw 'No script-owned journal. Refusing to change network settings.'}
$j=Get-Content $state -Raw | ConvertFrom-Json
if($j.Address -ne $ip -or $j.Target -ne $target -or @($j.Ports).Count -ne 2 -or $j.Ports[0] -ne 9959 -or $j.Ports[1] -ne 9960){throw 'State journal mismatch'}
$found=@(ExistingIp)
if($found.Count -gt 1 -or ($found.Count -eq 1 -and $found[0].InterfaceIndex -ne $j.InterfaceIndex)){throw 'Alias is owned by a different interface'}
foreach($port in $ports){
 if(@(ProxyLines | Where-Object {$_ -match ('^\s*'+[regex]::Escape($ip)+'\s+'+$port+'\s+') -and -not (ProxyEntry $port)}).Count){throw "Proxy $port differs from journal"}
}
if(-not $PSCmdlet.ShouldProcess("$ip / 9959,9960",'Remove only script-owned portproxies and loopback alias')){return}
foreach($port in $ports){if(ProxyEntry $port){& netsh interface portproxy delete v4tov4 "listenaddress=$ip" "listenport=$port" | Out-Null;if($LASTEXITCODE -ne 0){throw "Cleanup failed on proxy $port"}}}
if($found.Count -eq 1){Remove-NetIPAddress -InterfaceIndex $j.InterfaceIndex -IPAddress $ip -Confirm:$false -ErrorAction Stop}
Remove-Item $state -Force -ErrorAction Stop
'ALIAS_PORTPROXY_CLEANED'