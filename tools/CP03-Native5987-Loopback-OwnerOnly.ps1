[CmdletBinding()]
param([Parameter(Mandatory=$true)][ValidateSet('Apply','Cleanup')][string]$Mode,[string]$LoopbackAlias)
$ErrorActionPreference='Stop'
$aliasIp='184.175.115.24'; $loginIp='169.254.68.168'; $ports=@(9959,9960)
$state=Join-Path $env:LOCALAPPDATA 'ClassicEvolution\CP03\loopback-184.175.115.24.json'
$identity=[Security.Principal.WindowsIdentity]::GetCurrent()
$principal=New-Object Security.Principal.WindowsPrincipal($identity)
if(-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Run elevated as authorized owner; no UAC bypass.'}
function ShowRules { (& netsh.exe interface portproxy show v4tov4 | Out-String) }
function ConfirmRules([string]$rules){foreach($p in $ports){if($rules -notmatch "(?m)^\s*184\.175\.115\.24\s+$p\s+169\.254\.68\.168\s+$p\s*$"){throw "Missing or changed owned portproxy: $p"}}}
if($Mode -eq 'Apply'){
 if([string]::IsNullOrWhiteSpace($LoopbackAlias)){throw 'Specify -LoopbackAlias for an existing isolated loopback adapter.'}
 if(Test-Path -LiteralPath $state){throw 'Owned receipt exists: cleanup first.'}
 $adapter=Get-NetAdapter -Name $LoopbackAlias -ErrorAction Stop
 if($adapter.InterfaceDescription -notmatch 'KM-TEST Loopback'){throw 'Refusing non-loopback adapter.'}
 if(Get-NetIPAddress -AddressFamily IPv4 -IPAddress $aliasIp -ErrorAction SilentlyContinue){throw 'Alias IP already exists.'}
 $old=ShowRules
 foreach($p in $ports){if($old -match "(?m)^\s*184\.175\.115\.24\s+$p\s+"){throw "Portproxy $p already exists."}}
 $ownedIp=$false; $added=@()
 try {
  New-NetIPAddress -InterfaceIndex $adapter.ifIndex -IPAddress $aliasIp -PrefixLength 32 -SkipAsSource $true -ErrorAction Stop|Out-Null
  $ownedIp=$true
  foreach($p in $ports){& netsh.exe interface portproxy add v4tov4 "listenaddress=$aliasIp" "listenport=$p" "connectaddress=$loginIp" "connectport=$p" | Out-Null;if($LASTEXITCODE){throw "netsh add failed: $p"};$added+= $p}
  ConfirmRules (ShowRules)
  $parent=Split-Path $state; New-Item -ItemType Directory -Force $parent|Out-Null
  [pscustomobject]@{Alias=$LoopbackAlias;IfIndex=$adapter.ifIndex;Address=$aliasIp;Connect=$loginIp;Ports=$ports} | ConvertTo-Json -Compress | Set-Content -LiteralPath $state -Encoding UTF8
  'OWNER_APPLY_PASS; run -Mode Cleanup to reverse owned changes.'
 }catch{
  foreach($p in $added){& netsh.exe interface portproxy delete v4tov4 "listenaddress=$aliasIp" "listenport=$p" | Out-Null}
  if($ownedIp){Remove-NetIPAddress -InterfaceIndex $adapter.ifIndex -IPAddress $aliasIp -Confirm:$false -ErrorAction SilentlyContinue}
  throw
 }
}else{
 if(-not (Test-Path -LiteralPath $state)){throw 'No owned receipt; refusing unrelated cleanup.'}
 $receipt=Get-Content -LiteralPath $state -Raw|ConvertFrom-Json
 if($receipt.Address -ne $aliasIp -or $receipt.Connect -ne $loginIp -or @($receipt.Ports).Count -ne 2 -or $receipt.Ports[0] -ne 9959 -or $receipt.Ports[1] -ne 9960){throw 'Receipt mismatch.'}
 $adapter=Get-NetAdapter -InterfaceIndex $receipt.IfIndex -ErrorAction Stop
 if($adapter.Name -ne $receipt.Alias -or $adapter.InterfaceDescription -notmatch 'KM-TEST Loopback'){throw 'Loopback receipt changed.'}
 ConfirmRules (ShowRules)
 $ip=Get-NetIPAddress -InterfaceIndex $receipt.IfIndex -IPAddress $aliasIp -AddressFamily IPv4 -ErrorAction Stop
 if($ip.PrefixLength -ne 32){throw 'Alias prefix changed.'}
 foreach($p in $ports){& netsh.exe interface portproxy delete v4tov4 "listenaddress=$aliasIp" "listenport=$p" | Out-Null;if($LASTEXITCODE){throw "netsh delete failed: $p"}}
 Remove-NetIPAddress -InterfaceIndex $receipt.IfIndex -IPAddress $aliasIp -Confirm:$false -ErrorAction Stop
 Remove-Item -LiteralPath $state -Force
 'OWNER_CLEANUP_PASS'
}