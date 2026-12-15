[CmdletBinding()]
param([switch]$InspectOnly, [switch]$RequireReady)
$ErrorActionPreference = 'Stop'
$runtime = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214G\HostRuntime-Integrated5517'
$owner = Join-Path $runtime 'StartAlbetros.Loopback5517.exe'
$gameExe = Join-Path $runtime 'Albetros.Game\bin\Debug\Albetros.Game.exe'
$loginExe = Join-Path $runtime 'Albetros.Login\bin\Debug\Albetros.Login.exe'
$serverLog = Join-Path $runtime 'launch-loopback5517.log'
$pins = @(
    @{Path=$owner; Hash='F4D5E9EEC5BEC67EFC8984FCC6461DD5F7028B676A0BCBEFD28870BC68C4E8F7'},
    @{Path=$gameExe; Hash='7D549A41C175BDEE53058D84D47F458D514645252C8680D3BA45E25CF7D90A5D'},
    @{Path=$loginExe; Hash='46DA7F8C77CC34FC567BCBDAC8F1E141046D6A508DD101C28E91D78611E37D2E'}
)
foreach ($pin in $pins) {
    if ((Get-FileHash -LiteralPath $pin.Path -Algorithm SHA256).Hash -ne $pin.Hash) {
        throw "Reviewed server integrity check failed: $($pin.Path)"
    }
}

# Recheck corrected script files against the same Sandbox-qualified inputs.
$correction = Get-Content -Raw -LiteralPath 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214G\HostTestReceipt.json' | ConvertFrom-Json
if (!$correction.BoundedSandboxEvidence -or $correction.Game -ne (Get-FileHash $gameExe).Hash -or $correction.Launcher -ne (Get-FileHash $owner).Hash) { throw 'Correction receipt mismatch.' }
foreach ($script in $correction.NpcScriptHashes.PSObject.Properties) {
    if ((Get-FileHash -LiteralPath (Join-Path $runtime ('Albetros.Game\bin\Debug\NPCs\' + $script.Name))).Hash -ne $script.Value) { throw "Corrected NPC script pin mismatch: $($script.Name)" }
}
function Get-ReviewedServerState {
    $game = @(Get-Process -Name 'Albetros.Game' -ErrorAction SilentlyContinue)
    $login = @(Get-Process -Name 'Albetros.Login' -ErrorAction SilentlyContinue)
    $supervisor = @(Get-Process -Name 'StartAlbetros.Loopback5517' -ErrorAction SilentlyContinue)
    foreach ($item in @(@{Processes=$game;Path=$gameExe},@{Processes=$login;Path=$loginExe},@{Processes=$supervisor;Path=$owner})) {
        if ($item.Processes.Count -gt 1) { throw "Multiple processes for $($item.Path); no process stopped." }
        foreach ($p in $item.Processes) {
            if (!$p.Path -or ![string]::Equals($p.Path,$item.Path,[StringComparison]::OrdinalIgnoreCase)) {
                throw "Unexpected process PID $($p.Id). Expected $($item.Path); no process stopped."
            }
        }
    }
    $listeners = @(Get-NetTCPConnection -State Listen -LocalPort 5816,9959,9960 -ErrorAction SilentlyContinue)
    $ready = $true
    foreach ($entry in @(@{Port=5816;Processes=$game},@{Port=9959;Processes=$login},@{Port=9960;Processes=$login})) {
        $bound = @($listeners | Where-Object LocalPort -eq $entry.Port)
        foreach ($listen in $bound) {
            if ($entry.Processes.Count -ne 1 -or $listen.OwningProcess -ne $entry.Processes[0].Id -or $listen.LocalAddress -ne '127.0.0.1') {
                throw "Conflicting or non-loopback listener on $($entry.Port), PID $($listen.OwningProcess). No process stopped."
            }
        }
        if ($bound.Count -eq 0) { $ready = $false }
    }
    $state = if ($ready -and $game.Count -eq 1 -and $login.Count -eq 1) { 'READY' }
        elseif ($supervisor.Count -eq 1) { 'STARTING' }
        elseif ($game.Count -eq 0 -and $login.Count -eq 0 -and $listeners.Count -eq 0) { 'STOPPED' }
        else { 'PARTIAL' }
    [pscustomobject]@{State=$state;Game=$game;Login=$login;Owner=$supervisor;Listeners=$listeners}
}

function Show-Ready($state) {
    Write-Host "SERVER_READY Game PID=$($state.Game[0].Id) Login PID=$($state.Login[0].Id)" -ForegroundColor Green
    $state.Listeners | Sort-Object LocalPort | Format-Table LocalAddress,LocalPort,OwningProcess | Out-Host
    Write-Host "Server log: $serverLog"
    Get-Content -LiteralPath $serverLog -Tail 12 -ErrorAction SilentlyContinue | Out-Host
}
$state = Get-ReviewedServerState
Write-Host "SERVER_STATE=$($state.State)"
if ($InspectOnly) { return }
if ($state.State -eq 'READY') { Show-Ready $state; return }
if ($RequireReady) { throw 'Server pair is not ready. Run Start-IntegratedModes5517HostTest.ps1 in interactive PowerShell.' }
if ($state.State -eq 'PARTIAL') {
    throw 'Partial server pair without its reviewed supervisor. Preserve the running process; inspect the server log before recovery.'
}
$priorLogLines = if (Test-Path -LiteralPath $serverLog) { @(Get-Content -LiteralPath $serverLog).Count } else { 0 }
if ($state.State -eq 'STOPPED') {
    if (!(Get-NetTCPConnection -State Listen -LocalPort 3306 -ErrorAction SilentlyContinue)) {
        throw 'MySQL listener 3306 is not available. Start the configured MySQL service first.'
    }
    Write-Host 'Opening the reviewed server console. Enter TEST, then your existing runtime MySQL password in that window.' -ForegroundColor Cyan
    Write-Host 'Keep that server console open. No password is stored or forwarded by this script.'
    $started = Start-Process -FilePath $owner -ArgumentList '--loopback' -WorkingDirectory $runtime -PassThru
} else {
    Write-Host 'Reviewed server owner already running; complete its local console prompts if needed.'
    $started = $state.Owner[0]
}
$deadline = [DateTime]::UtcNow.AddMinutes(5)
while ([DateTime]::UtcNow -lt $deadline) {
    $state = Get-ReviewedServerState
    if ($state.State -eq 'READY') { Show-Ready $state; return }
    $started.Refresh()
    if ($started.HasExited) {
        $fresh = @(Get-Content -LiteralPath $serverLog -ErrorAction SilentlyContinue | Select-Object -Skip $priorLogLines)
        $fresh | Select-Object -Last 20 | Out-Host
        $failure = $fresh | Where-Object { $_ -match 'STARTUP_FAIL|MYSQL_FAIL|STARTUP_CANCELLED' } | Select-Object -Last 1
        if (!$failure) { $failure = 'No fresh startup diagnostic. Inspect executable launch and console.' }
        throw "Server owner exited before readiness (exit $($started.ExitCode)): $failure. Log: $serverLog"
    }
    Start-Sleep -Seconds 1
}
throw "Server readiness still pending. No process stopped. Finish the local server prompts, then rerun the same command. Log: $serverLog"
