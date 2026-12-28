# DU3 rollback: takes back what Claude Duet decided on changes that are not released yet, and switches Duet off.
# Run with Relay stopped and BEFORE RelayDuet.ps1 and RelayReview.ps1 are reverted (the old RelayReview.ps1 stops on Approved=duet).
#   Approved=duet         goes, so Claude Code checks the change again. Approvals of codex and claude stay as they are.
#   FaultBy=duet          stays as a refusal (a refusal never releases anything); with -ClearFaults it goes and the change is checked again.
#   Judged or Fix by duet never settle: a FIXED of Duet (not possible since DU2) is taken back in any case.
#   Changes that Duet WROTE stay pending for Codex: they are never relabelled. While any is pending, the old RelayReview.ps1 and
#   Work.ps1 cannot read reviews.json, so the code revert has to wait until Codex checked them and they were released (REVERT=wait).
#   Duet's claims, ready tasks and copies under dev\ go to the archive; its @duet lines in units.txt stay for a writer or the owner.
# Released builds and release.txt are not touched. -DryRun only counts.
param([string]$Repo = (Split-Path -Parent $PSScriptRoot), [switch]$ClearFaults, [switch]$DryRun)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\RelayRelease.ps1"
. "$PSScriptRoot\RelayReview.ps1"
$state = [IO.Path]::Combine($Repo,'.worker-state')
# A running Relay keeps .worker-state\watch-<its process id>.
foreach ($flag in [IO.Directory]::GetFiles($state,'watch-*')) {
    if ([IO.Path]::GetFileName($flag) -match '^watch-(\d+)$') {
        $process = Get-Process -Id ([int]$Matches[1]) -ErrorAction SilentlyContinue
        if ($process -and $process.ProcessName -match '^(powershell|pwsh)$') { throw "Relay is running (process $($Matches[1])). Stop it first." }
    }
}
$counts = [ordered]@{ approvals=0; faults=0; settled=0; written=0 }
$guard = Open-ReleaseLock $Repo
try {
    $batch = Get-PendingRelease $Repo
    if ($batch) {
        $items = @($batch.Items)
        foreach ($item in $items) {
            if ($item.Writer -eq 'duet') { $counts.written++ }
            if ($item.Approved -eq 'duet') { $item.Approved = $null; $counts.approvals++ }
            if ($item.FaultBy -eq 'duet') {
                if ($item.Judged -or ($ClearFaults -and $item.Fix)) {
                    # The younger change no longer mends anything: its own check stays, it just does not settle this one.
                    $item.Judged = $false; $item.Fix = $null; $counts.settled++
                }
                if ($ClearFaults) { $item.Fault = $null; $item.FaultBy = $null; $counts.faults++ }
            }
        }
        if (!$DryRun -and ($counts.approvals -or $counts.faults -or $counts.settled)) { Write-PendingRelease $Repo $items $batch.Old }
    }
    if (!$DryRun) {
        # Duet off, and its open offers, claims and answers into the archive.
        $duet = [IO.Path]::Combine($state,'duet')
        $config = [IO.Path]::Combine($duet,'config.json')
        if ([IO.File]::Exists($config)) { [IO.File]::WriteAllText($config,(@{ Enabled=$false; RolledBack=(Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ') } | ConvertTo-Json)) }
        $archive = [IO.Path]::Combine($duet,'archive')
        foreach ($place in 'inbox','working','outbox','dev\claims','dev\ready','dev\work') {
            $dir = [IO.Path]::Combine($duet,($place -replace '\\',[IO.Path]::DirectorySeparatorChar))
            if (![IO.Directory]::Exists($dir)) { continue }
            [void][IO.Directory]::CreateDirectory($archive)
            $tag = $place -replace '\\','-'
            foreach ($file in [IO.Directory]::GetFiles($dir,'*.json')) {
                [IO.File]::Move($file,[IO.Path]::Combine($archive,"$([IO.Path]::GetFileNameWithoutExtension($file))-$([guid]::NewGuid().ToString('N').Substring(0,6))-rollback-$tag.json"))
            }
            foreach ($sub in [IO.Directory]::GetDirectories($dir)) {
                [IO.Directory]::Move($sub,[IO.Path]::Combine($archive,"$([IO.Path]::GetFileName($sub))-$([guid]::NewGuid().ToString('N').Substring(0,6))-rollback-$tag"))
            }
        }
    }
} finally { $guard.Dispose() }
"DUET_UNDO approvals=$($counts.approvals) faults=$($counts.faults) settled=$($counts.settled) written=$($counts.written) REVERT=$(if ($counts.written) { 'wait' } else { 'ok' })$(if ($DryRun) { ' (dry run, nothing written)' })"
