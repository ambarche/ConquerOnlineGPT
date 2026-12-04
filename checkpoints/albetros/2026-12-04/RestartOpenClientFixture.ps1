param([string]$Wrapper)
$ErrorActionPreference='Stop'
$lines=Get-Content -LiteralPath $Wrapper
$cmds=@($lines|Where-Object {$_ -like 'powershell.exe -NoProfile -Command *'}|ForEach-Object {$_.Substring($_.IndexOf('"')+1).TrimEnd('"')})
if($cmds.Count -ne 2){throw 'Preflight extraction failed'}
function Get-Process {param($Name,$ErrorAction) if(@($Name|Where-Object {$_ -in $script:running}).Count){return 1}}
function Get-NetTCPConnection {param($State,$LocalPort,$ErrorAction) if($script:busy){return 1}}
$n=0
foreach($scenario in @(@{p=@('Conquer');b=$false;ok=$true},@{p=@();b=$false;ok=$true},@{p=@('Albetros.Game');b=$false;ok=$false},@{p=@('Albetros.Login');b=$false;ok=$false},@{p=@('StartAlbetros*');b=$false;ok=$false},@{p=@('Conquer');b=$true;ok=$false})){
 $script:running=$scenario.p;$script:busy=$scenario.b
 $ok=$true;try{& ([scriptblock]::Create($cmds[0]))}catch{$ok=$false}
 if($ok -ne $scenario.ok){throw 'Preflight scenario failed'};$n++
}
# Exercise the open-client branch in an isolated child process: exit is intentional.
$mock="function Get-Process {param("+[char]36+"Name,"+[char]36+"ErrorAction) return 1}; function powershell.exe {throw 'must not modify client config'}; "
$output=& powershell.exe -NoProfile -Command ($mock+$cmds[1])
if($LASTEXITCODE -ne 0 -or $output -notmatch 'AWAY_CONFIG_PRESERVED'){throw 'Running client branch failed'};$n++
Write-Output "RESTART_OPEN_CLIENT_FIXTURE_PASS $n"
