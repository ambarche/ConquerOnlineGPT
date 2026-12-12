[CmdletBinding()]
param([switch]$RequireServerReady, [switch]$SwitchFromPrevious, [switch]$PreflightOnly)
$ErrorActionPreference = 'Stop'
$b = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$c = Join-Path $b 'WORLD-INTEGRATION-5517\Candidate-NpcHudCorrection5517-CityGate'
$dest = Join-Path $b 'WORLD-INTEGRATION-03-AvailableMaps'
$expected = '9BCDBC52BC6BB984CA6C01E78043501DCE7110770A6323F63948805BA2717A94'
$expectedClient = '07177C53DDA2EB00F601A6E45CC39262C24E2873A36780AC96010855CF4500E3'
if ((Get-FileHash -LiteralPath "$dest\manifest.json" -Algorithm SHA256).Hash -ne $expected) { throw 'Manifest changed; verify content again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Client.dll" -Algorithm SHA256).Hash -ne $expectedClient) { throw 'Client DLL changed; review candidate again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Client.exe" -Algorithm SHA256).Hash -ne '827541675DEDBEA37A7BBF8203349913F3DEE50F1C5154210E5CC4E6CE8A2859') { throw 'Client executable changed; review candidate again' }
$expectedRenderer = 'D0889F4D69E55E8803BCE4204DECDFC8ED384A29C77362D650A760FCBC90A7F5'
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Rendering.dll" -Algorithm SHA256).Hash -ne $expectedRenderer) { throw 'Renderer DLL changed; review candidate again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Networking.dll" -Algorithm SHA256).Hash -ne '9C0C191048637140EBBC29BE70AD937AEF181E5856F3281B5765DE4AE2F837B0') { throw 'Networking DLL changed; review candidate again' }
$receipt = Join-Path $PSScriptRoot 'NpcHudCorrection-20261212\Qualification-CityGate.json'
if (!(Test-Path -LiteralPath $receipt)) { throw 'Original NPC visual candidate not qualified; keep previous launcher.' }
$q = Get-Content -Raw -LiteralPath $receipt | ConvertFrom-Json
if ($q.RenderingSha256 -ne $expectedRenderer -or $q.GameSha256 -ne (Get-FileHash (Join-Path $PSScriptRoot 'NpcHudCorrection-20261212\HostRuntime-CityGate5517\Albetros.Game\bin\Debug\Albetros.Game.exe')).Hash -or $q.LoginSha256 -ne (Get-FileHash (Join-Path $PSScriptRoot 'NpcHudCorrection-20261212\HostRuntime-CityGate5517\Albetros.Login\bin\Debug\Albetros.Login.exe')).Hash -or $q.SandboxExit -ne 0 -or $q.ClientSha256 -ne (Get-FileHash -LiteralPath "$c\OpenConquer.Client.dll").Hash -or $q.NetworkingSha256 -ne (Get-FileHash -LiteralPath "$c\OpenConquer.Networking.dll").Hash) { throw 'Sandbox qualification receipt does not match candidate.' }
if (Get-Process -Name 'OpenConquer.Client' -ErrorAction SilentlyContinue) { throw 'Close the existing OpenConquer client normally first.' }
# Use the existing non-exportable signing key and renewed certificate.
$realm = Join-Path $b 'REUSE-MOVEMENT-09\StableRealm'
$dotnet = Join-Path $b 'dotnet\dotnet.exe'
$hostDll = Join-Path $realm 'Host\bin\Release\net10.0\PrivateRealmHost.dll'
$authority = Join-Path $realm 'Public\authority.json'
$probe = Join-Path $c 'OpenConquer.Client.Tests.dll'
function Assert-Hash([string]$Path, [string]$ExpectedHash) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $ExpectedHash) { throw "Integrity check failed: $Path" }
}
Assert-Hash $dotnet '1E881EC1786C31BA712D052258B4AD4202AC155DF5965794030037878ABB822F'
Assert-Hash $hostDll 'CAB08F9DFC71B752744F9A658A421EDB7D39398E4B53621783082141D9164FE6'
Assert-Hash $authority 'C3F52B86FB4047F7A3F461FFE4F7BB992F73CA6D07EC86D593AF32D23B0FE986'
Assert-Hash (Join-Path $realm 'RealmTlsPublic\local-root.cer') 'DDD405ED4FBE869515B8272C7542920F0D897B8A31670EEAF54D8AAEA14CA834'
Assert-Hash $probe '458CBE407B8113F8995CE664D89593DE2B1B4FE037085A646A343A2AD137597F'
Assert-Hash (Join-Path $c 'OpenConquer.Content.dll') '27CB3157935EDA54712FCC653B895BCB98B632F2533C32A345554670080A19E5'
Assert-Hash (Join-Path $c 'OpenConquer.Platform.dll') '91F6D3FF5E305EFFFA7FACA0B2967CECECCB479D5E0DB8D2B0CDC0E9016DE6FC'
$root = $PSScriptRoot
$oldRuntime = Join-Path $root 'JumpAuthority-20261211\Runtime'
$newRuntime = Join-Path $root 'NpcHudCorrection-20261212\HostRuntime-CityGate5517'
$oldOwner = Join-Path $oldRuntime 'StartAlbetros.Loopback5517.exe'
$newOwner = Join-Path $newRuntime 'StartAlbetros.Loopback5517.exe'
Assert-Hash $newOwner $q.LauncherSha256
$runLog = Join-Path $root ('NpcHudCorrection-20261212\' + $q.Run + '\SandboxRun.log')
Assert-Hash $runLog $q.SandboxLogHash
if ($q.GraphicalPass -ne 32) { throw 'City gate graphical test count mismatch.' }
& $newOwner --loopback-check
if ($LASTEXITCODE -ne 0) { throw 'New owner integrity preflight failed.' }
if ($PreflightOnly -and $SwitchFromPrevious) { throw 'Use preflight or switch, not both.' }
if (!$PreflightOnly -and $SwitchFromPrevious) {
    if ($RequireServerReady) { throw 'Do not combine switch with RequireServerReady.' }
    $oldProcesses = @(Get-Process -Name 'Albetros.Game','Albetros.Login','StartAlbetros.Loopback5517' -ErrorAction SilentlyContinue)
    $oldProcess = @($oldProcesses | Where-Object { $_.Path -eq $oldOwner })
    if ($oldProcess.Count -eq 1) {
        $expectedOld = @($oldOwner, (Join-Path $oldRuntime 'Albetros.Game\bin\Debug\Albetros.Game.exe'), (Join-Path $oldRuntime 'Albetros.Login\bin\Debug\Albetros.Login.exe'))
        if ($oldProcesses.Count -ne 3 -or @($oldProcesses | Where-Object { $_.Path -notin $expectedOld }).Count -ne 0) { throw 'Unexpected running process; no stop attempted.' }
        Assert-Hash $oldOwner '7184B51F54776D8544365DDC8363C30090110EC2F3E7B6970CAB8BA978EE368E'
        Assert-Hash $expectedOld[1] '4D8C346D387134DBA34D93D3FF2FB0B7F50E130851ECEA4EBA88E7D17BDFC624'
        Assert-Hash $expectedOld[2] '46DA7F8C77CC34FC567BCBDAC8F1E141046D6A508DD101C28E91D78611E37D2E'
        if (!(Get-NetTCPConnection -State Listen -LocalPort 3306 -ErrorAction SilentlyContinue)) { throw 'MySQL is not listening; old server preserved.' }
        Write-Host 'The old runtime is preserved for rollback. The new server requires your existing runtime MySQL password in its own interactive console.'
        if ((Read-Host 'Type SWITCH to save and stop the previous realm') -cne 'SWITCH') { throw 'Switch cancelled; old realm preserved.' }
        $previousLog = Join-Path $oldRuntime 'launch-loopback5517.log'
        $before = @(Select-String -LiteralPath $previousLog -Pattern 'GAME_GRACEFUL_STOP_CONFIRMED' -SimpleMatch).Count
        & $oldOwner --stop-local
        if ($LASTEXITCODE -ne 0) { throw 'Previous owner did not accept graceful stop.' }
        if (!$oldProcess[0].WaitForExit(120000)) { throw 'Previous owner did not exit; no process force-killed.' }
        $after = @(Select-String -LiteralPath $previousLog -Pattern 'GAME_GRACEFUL_STOP_CONFIRMED' -SimpleMatch).Count
        if ($oldProcess[0].ExitCode -ne 0 -or $after -ne ($before+1) -or @(Get-NetTCPConnection -State Listen -LocalPort 5816,9959,9960 -ErrorAction SilentlyContinue).Count -ne 0) { throw 'Graceful save/stop or free port verification failed; no new realm started.' }
        Write-Host 'OLD_REALM_GRACEFUL_STOP_PASS'
    }
}
if (!$PreflightOnly) { & (Join-Path $root 'Start-NpcHudCityGateServer.ps1') -RequireReady:$RequireServerReady }
$listeners = @(Get-NetTCPConnection -State Listen -LocalPort 443 -ErrorAction SilentlyContinue)
if ($listeners.Count -eq 0) {
    if (![System.Security.Cryptography.CngKey]::Exists('CCE.LocalRealm.Recovery.20261128')) { throw 'Existing realm signing key unavailable; do not rotate automatically.' }
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
    $hostProcess = Start-Process -FilePath $dotnet -ArgumentList ('"' + $hostDll + '" "' + (Join-Path $realm 'Public') + '"') -WorkingDirectory (Split-Path $hostDll) -RedirectStandardOutput (Join-Path $realm "Host-$stamp.log") -RedirectStandardError (Join-Path $realm "Host-$stamp.err.log") -PassThru
    for ($i=0; $i -lt 40; $i++) {
        if ($hostProcess.HasExited) { throw "Realm host failed to start. See StableRealm/Host-$stamp.err.log" }
        if (Get-NetTCPConnection -State Listen -LocalAddress 127.0.0.1 -LocalPort 443 -ErrorAction SilentlyContinue | Where-Object OwningProcess -eq $hostProcess.Id) { break }
        Start-Sleep -Milliseconds 250
    }
}
# Verify via the actual candidate's TLS/signature/freshness implementation.
# Do not kill another process occupying 443 or bypass validation.
& $dotnet exec --runtimeconfig (Join-Path $c 'OpenConquer.Client.runtimeconfig.json') --depsfile (Join-Path $c 'OpenConquer.Client.deps.json') $probe
if ($LASTEXITCODE -ne 0) { throw 'Signed realm preflight failed; client not launched.' }
if ($PreflightOnly) { Write-Host 'CITYGATE_HOST_PREFLIGHT_PASS (no old realm stop or live activation)'; return }
Write-Host "New candidate: $c"
Get-Process -Name 'Albetros.Game','Albetros.Login','StartAlbetros.Loopback5517' -ErrorAction SilentlyContinue | Select-Object Name,Id,Path | Format-Table -AutoSize
Get-NetTCPConnection -State Listen -LocalPort 443,5816,9959,9960,3306 -ErrorAction SilentlyContinue | Format-Table LocalAddress,LocalPort,OwningProcess
Write-Host "New server log: $newRuntime\launch-loopback5517.log"

$run = Join-Path $PSScriptRoot ('WorldEntryRuns\' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $run -ErrorAction Stop | Out-Null
$stdout = Join-Path $run 'Client-WorldEntry.stdout.log'
$stderr = Join-Path $run 'Client-WorldEntry.log'
$payload = Join-Path $dest 'payload'
$arguments = '--content-root "' + $payload + '"'
Write-Host "Client stdout: $stdout"
Write-Host "Client stderr: $stderr"
# Native stderr is diagnostic data, not a PowerShell error stream.
$process = Start-Process -FilePath "$c\OpenConquer.Client.exe" -WorkingDirectory $c -ArgumentList $arguments -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
Write-Host "Client PID: $($process.Id)"
$null = $process.Handle
$process.WaitForExit()
$code = $process.ExitCode
[ordered]@{ PID = $process.Id; ExitCode = $code; CompletedUtc = [DateTime]::UtcNow.ToString('o') } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'Exit.json') -Encoding UTF8
Write-Host "Client exit code: $code"
exit $code
