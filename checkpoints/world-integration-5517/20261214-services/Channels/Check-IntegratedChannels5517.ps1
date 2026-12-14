# Read-only inspection of the staged artifacts and the two-viewport test log. No service or DB is started.
$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$r=Split-Path -Parent $w
$c=Join-Path $r 'Candidate-Integrated5517-20261214E'
function Assert-Artifact([string]$Path,[string]$Expected) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing file $Path" }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash -ne $Expected) { throw "SHA256 mismatch $Path" }
}
$enc=[Text.UTF8Encoding]::new($false)
function Assert-SourceHash([string]$file,[string]$expected) {
    $s=[IO.File]::ReadAllText($file).Replace([string][char]13,'').TrimEnd([char]10)+[char]10
    $sha=[Security.Cryptography.SHA256]::Create()
    try {$actual=[BitConverter]::ToString($sha.ComputeHash($enc.GetBytes($s))).Replace('-','')}finally{$sha.Dispose()}
    if($actual -ne $expected){throw "Source mismatch $file"}
}
Assert-Artifact "$w\ProbeProject\ChannelParticipants.cs" 'CD0036635A0158DE19398419CA6415A03914475D8B4F45B2D4FAB27946978163'
Assert-Artifact "$w\Before\CandidateReceipt-E.json" '4D8CF8652F6AA6BD04A16221922A59F4AA0559510C51270C50E25439741E2064'
Assert-SourceHash "$w\ProbeProject\Program.cs" 'EFCC18065B2FC640BEA2C5997F815A872CFBA2E576E079F761FB7D265800E196'
Assert-SourceHash "$w\Input\ChatSandboxGuest.ps1" '61FADFA9006F04CFA919E51C0684553AAD1EBD761DA1CD3CB4DBE3F1E9D3F11F'
Assert-SourceHash "$w\Before\ChannelView\ProbeProject\Program.cs" 'ded4dd78e11d593c2a44b69f09af948d83af56d8b7595189e346972547ebac5d'
Assert-SourceHash "$w\Before\ChannelView\Input\ChatSandboxGuest.ps1" '2d6c9d2649deb70bb2f85b9782bfbcadb7c7ed53c3936099bd79df4f8520be35'
"CHANNEL_SOURCES_AND_BACKUPS_PASS"
$receipt="$w\CandidateReceipt.json"
Assert-Artifact $receipt 'EF9C32AE8F927A4E90CDBA6F17FB1973E7268D51F495DA62E1C1ECF5BDE88393'
$q=Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json
if ($q.Candidate -ne $c) { throw "Unexpected candidate $($q.Candidate)" }
Assert-Artifact "$r\Start-IntegratedChannels5517Sandbox.ps1" 'C0C7CEADD74583CA371FB9EEEEFE3699CA20DD0A11E68A8000040EC9CE075D2D'
Assert-Artifact "$w\Input\IntegratedGuest.ps1" 'AD7FEE8EC2B47EF2794CEC2003873B1E684F0F3711EB74115534FF91C44C0C7F'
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
    @{Run='Run-20261214-213232-142';Guest='139F9E9E65DB69AAEA0C04CA46C24213D0ACC2FE760F7F5B833530BE884176EC';Server='30501266C8E4CEEC2521389B9CE51CCF94C3D54AD83DBDCD206EF535960C9AC9';Checks='71,71'}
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
