# Read-only inspection of the staged artifacts and the two-viewport test log. No service or DB is started.
$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$r=Split-Path -Parent $w
$c=Join-Path $r 'Candidate-Integrated5517-20261214D'
function Assert-Artifact([string]$Path,[string]$Expected) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing file $Path" }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash -ne $Expected) { throw "SHA256 mismatch $Path" }
}
$receipt="$w\CandidateReceipt.json"
Assert-Artifact $receipt 'D6321F97C95BAD67CD70255395D013607955D6E64FFBDFB787594821AD207F32'
$q=Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json
if ($q.Candidate -ne $c) { throw "Unexpected candidate $($q.Candidate)" }
Assert-Artifact "$r\Start-IntegratedCenters5517Sandbox.ps1" 'AC9B9E3DBC48B29279788EAF2C8007F92451A7DFE75F5012455C0828707B7A84'
Assert-Artifact "$w\Input\IntegratedGuest.ps1" 'A15A3DD6FC0DFF9120389EE92F81BB59A8CDC67618FF50F187C3BC88FC3EA10B'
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
    @{Run='Run-20261214-211737-340';Guest='153C1F05BD495B3CE030FA67C523D9F94FCCC96B16FF141ECD30693A8312A54A';Server='3CDDDFFC4D4E17B5AF0FA0BA0514729AF572839B4F259CF64973A84320728171';Checks='28,28'}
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
