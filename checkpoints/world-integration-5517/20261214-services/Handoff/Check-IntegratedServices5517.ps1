# Read-only inspection of the qualified test pair and existing service logs. No service or DB is started.
$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$r=Split-Path -Parent $w
$c=Join-Path $r 'Candidate-Integrated5517-20261214B'
function Assert-Artifact([string]$Path,[string]$Expected) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing file $Path" }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash -ne $Expected) { throw "SHA256 mismatch $Path" }
}
$receipt="$w\CandidateReceipt.json"
Assert-Artifact $receipt '62A06AB8A72800A73F974037B6A6CA6346DD9F9DFDC5C5E650F656644EE530FD'
$q=Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json
if ($q.Candidate -ne $c) { throw "Unexpected candidate $($q.Candidate)" }
Assert-Artifact "$r\Start-IntegratedServices5517Sandbox.ps1" 'F536B796CE60274DF2A4C12CB7D1EFAA3CB2289363B5D61E58C193BA88812525'
Assert-Artifact "$w\Input\IntegratedGuest.ps1" '9EBDD50C558BE9380BF60EFD97B9D6613DECC37E07B1767E62E3473713A1D66C'
foreach($f in $q.Client.PSObject.Properties) {
    Assert-Artifact "$c\$($f.Name)" $f.Value
    Assert-Artifact "$w\Input\GraphicalRuntime\$($f.Name)" $f.Value
}
foreach($dir in 'GraphicalRuntime','GraphicalProbe') {
    Assert-Artifact "$w\Input\$dir\OpenConquer.Client.Tests.dll" $q.Probe
}
foreach($dir in 'Server','Input\ServerCorrection') {
    Assert-Artifact "$w\$dir\Albetros.Game.exe" $q.Game
    Assert-Artifact "$w\$dir\StartAlbetros.Loopback5517.exe" $q.Launcher
}
foreach($f in $q.NpcScriptHashes.PSObject.Properties) { Assert-Artifact "$w\Input\ServerCorrection\$($f.Name)" $f.Value }
"ARTIFACT_PINS_PASS candidate=$c"
"CLIENT=$($q.Client.'OpenConquer.Client.dll') GAME=$($q.Game) LAUNCHER=$($q.Launcher)"
"SandboxQualified=$($q.SandboxQualified) HostAccepted=$($q.HostAccepted) HostRuntime=$($q.HostRuntime)"
$evidence=@(
    @{Run='Run-20261214-142957-335';Guest='B55BBFD54C85347F51762C7916161C7B8979D8C6347450D2629F7190892A9538';Server='33A282B90BB296B5307E5E5B271394CC6104ED34DCCDECF839B6FD9C6FECA845';Checks='23'},
    @{Run='Run-20261214-143204-789';Guest='53476BCE164CA16038655CB01659DC857B5EFE923AA219A6A224CDD85D1B26B1';Server='23B4A200FCFB816B466FEEBDA136DFCBD29560CC577EA125F475AD5C1F53AADA';Checks='24,13,20,19,25'}
)
foreach($item in $evidence) {
    $folder="$w\$($item.Run)"
    $log="$folder\SandboxRun.log"
    Assert-Artifact $log $item.Guest
    Assert-Artifact "$folder\launch-loopback5517.log" $item.Server
    $lines=Get-Content -LiteralPath $log
    $counts=@(foreach($line in $lines) {if($line -match 'NPC VISUAL GRAPHICAL TOTAL (\d+) PASS$'){$Matches[1]}})
    if (($counts -join ',') -ne $item.Checks -or $lines[-1] -notmatch 'SANDBOX_EXIT=0$') {throw "Runtime evidence mismatch $log"}
    "RECEIPT_PASS $($item.Run) checks=$($item.Checks) exit=0"
}
$names='Albetros.Game','Albetros.Login','OpenConquer.Client','StartAlbetros.Loopback5517'
$procs=@(Get-Process -Name $names -ErrorAction SilentlyContinue)
"HOST_PROCESSES=$($procs.Count)"
foreach($proc in $procs) {
    if(!$proc.Path) { "PID=$($proc.Id) $($proc.Name) path unavailable"; continue }
    "PID=$($proc.Id) $($proc.Path) SHA256=$((Get-FileHash -LiteralPath $proc.Path).Hash)"
}
$ports=@(Get-NetTCPConnection -State Listen | Where-Object { $_.LocalPort -in 443,5816,9959,9960,3306 })
foreach($port in $ports) { "LISTEN $($port.LocalAddress):$($port.LocalPort) PID=$($port.OwningProcess)" }
$last=Get-ChildItem -LiteralPath $w -Directory -Filter 'Run-*' | Sort-Object Name -Descending | Select-Object -First 1
if($last) {
    "LATEST_GUEST=$($last.FullName)"
    foreach($file in 'SandboxRun.log','launch-loopback5517.log') {
        $log=Join-Path $last.FullName $file
        if(Test-Path -LiteralPath $log) {
            Select-String -LiteralPath $log -Pattern 'GRAPHICAL TOTAL|SANDBOX_EXIT=|GAME_GRACEFUL_STOP_CONFIRMED|SESSION_CLEANUP_STEPS_|GRAPHICAL FAIL|CCE_PACKET_FAILURE' | Select-Object -Last 6 | ForEach-Object { $_.Line }
        }
    }
}
