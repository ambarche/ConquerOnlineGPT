# CH1: what is saved and not released yet, one item for each change, the oldest first (.worker-state\reviews.json).
#   Approved  the agent that checked it, never its writer      Fault  why it was refused
#   Fix       the younger change that mends it or takes it out  Fixes  the change that this one mends or takes out
#   Judged    the checker found the fault gone at Fix           Tries  failed repairs, counted at the first change of the chain
#   FaultBy   who refused it (missing before DU2)                Approved and FaultBy say who decided, so a rollback can find them
# Every change keeps its own tested build in release-<commit>, so an older one can be released while younger ones wait.
# Needs RelayRelease.ps1. Everything that writes is called under the release lock.
function New-ReviewItem($commit,$writer,$pins) {
    [pscustomobject]@{ Commit=$commit; Writer=$writer; Pins=$pins; Approved=$null; Fault=$null; FaultBy=$null; Fix=$null; Fixes=$null; Judged=$false; Tries=0; Note=$null }
}
# Who wrote and who checked a commit, as Work.ps1 finish recorded it there. Nothing: not recorded.
function Get-SavedTeam($root,$commit) {
    $ErrorActionPreference = 'Continue' # git writes to stderr when it does not know the commit
    $text = (& git.exe -C $root log -1 --format=%B $commit 2>$null) -join "`n"
    if ($text -cmatch '(?m)^Team: driver=\w+ write=(codex|claude|duet) review=(codex|claude|pending)\s*$') {
        $by = if ($Matches[2] -ne 'pending' -and $Matches[2] -ne $Matches[1]) { $Matches[2] }
        [pscustomobject]@{ Writer=$Matches[1]; Approved=$by }
    }
}
function Get-PendingRelease($root) {
    $file = "$root\.worker-state\reviews.json"
    if (![IO.File]::Exists($file)) { return }
    $saved = [IO.File]::ReadAllText($file) | ConvertFrom-Json -ErrorAction Stop
    if ($saved.Commit -notmatch '^[a-f0-9]{40}$' -or !$saved.Items) { throw 'Invalid pending release' }
    $old = $saved.Old
    $items = @()
    foreach ($one in $saved.Items) {
        if ($one.Commit -notmatch '^[a-f0-9]{40}$' -or $one.Writer -notin 'codex','claude','duet') { throw 'Invalid pending review' }
        if ($one.Approved -and ($one.Approved -notin 'codex','claude','duet' -or $one.Approved -eq $one.Writer)) { throw 'A writer cannot approve its own change' }
        # Claude Duet is the same model as Claude Code, so it checks only what Codex wrote (RelayDuet.ps1).
        if ($one.Approved -eq 'duet' -and $one.Writer -ne 'codex') { throw 'Duet checks only changes that Codex wrote' }
        # A change of Duet is checked by Codex only: Claude Code is the same model.
        if ($one.Approved -and $one.Writer -eq 'duet' -and $one.Approved -ne 'codex') { throw 'Only Codex checks a change of Duet' }
        $item = New-ReviewItem $one.Commit $one.Writer $one.Pins
        foreach ($name in 'Approved','Fault','FaultBy','Fix','Fixes','Note') { $item.$name = $one.$name }
        $item.Judged = [bool]$one.Judged
        $item.Tries = [int]$one.Tries
        # Until 26 December a refusal was about the whole pile. It goes as a note to the check of each change.
        if ($one.Refusal) { $old = $one.Refusal }
        $twin = $items | Where-Object { $_.Commit -eq $item.Commit } | Select-Object -First 1
        # The old list had no approvals, and it named a repair under the author of the refused change.
        $team = if ($twin -or !$one.PSObject.Properties['Approved']) { Get-SavedTeam $root $item.Commit }
        if ($twin) {
            # A repair without a check stood there a second time, under its own writer. One change is one item.
            foreach ($name in 'Pins','Approved','Fault','FaultBy','Fix','Fixes','Judged','Tries','Note') { if (!$twin.$name) { $twin.$name = $item.$name } }
            $twin.Writer = $item.Writer
            $item = $twin
        } else { $items += $item }
        if ($team) {
            $item.Writer = $team.Writer
            if (!$item.Approved -or $item.Approved -eq $item.Writer) { $item.Approved = $team.Approved }
        }
        if ($item.Fault -or $item.Approved -eq $item.Writer) { $item.Approved = $null }
        if (!$item.Fault) { $item.FaultBy = $null }
    }
    # Before, a checked change on top of the pile was only its newest commit. Its commit says who wrote and who checked it.
    if ($items.Commit -notcontains $saved.Commit) {
        $team = Get-SavedTeam $root $saved.Commit
        if (!$team) { throw "Nobody recorded who wrote $($saved.Commit), so it cannot be released" }
        $item = New-ReviewItem $saved.Commit $team.Writer $saved.Pins
        $item.Approved = $team.Approved
        $items += $item
    }
    if (!$items[-1].Pins) { $items[-1].Pins = $saved.Pins }
    [pscustomobject]@{ Commit=$items[-1].Commit; Pins=$items[-1].Pins; Old=$old; Items=$items }
}
function Write-PendingRelease($root,$items,$old) {
    $file = "$root\.worker-state\reviews.json"
    [object[]]$items = @($items | ForEach-Object { $_ })
    if (!$items.Count) { [IO.File]::Delete($file); return }
    $text = @{ Commit=$items[-1].Commit; Pins=$items[-1].Pins; Old=$old; Items=$items } | ConvertTo-Json -Depth 4
    [IO.File]::WriteAllText("$file.tmp",$text)
    if ([IO.File]::Exists($file)) { [IO.File]::Replace("$file.tmp",$file,"$file.bak") }
    else { [IO.File]::Move("$file.tmp",$file) }
}
# Settled at place $at: checked, or mended by a younger change up to that place that is settled there itself.
function Test-Settled($items,$item,[int]$at) {
    $ids = @($items | ForEach-Object { $_.Commit })
    $from = -1
    while ($item) {
        $place = [Array]::IndexOf($ids,$item.Commit)
        if ($place -le $from -or $place -gt $at) { return $false }
        if ($item.Approved) { return $true }
        if (!$item.Fault -or !$item.Fix) { return $false }
        $from = $place
        $next = [Array]::IndexOf($ids,$item.Fix)
        $item = if ($next -ge 0) { $items[$next] }
    }
    return $false
}
function Get-ReviewRoot($items,$item) {
    for ($step = 0; $item.Fixes -and $step -lt $items.Count; $step++) {
        $before = $items | Where-Object { $_.Commit -eq $item.Fixes } | Select-Object -First 1
        if (!$before) { break } # already released
        $item = $before
    }
    $item
}
# Releases the newest change up to which everything is settled, with the build that was tested at that commit.
function Publish-Settled($root) {
    $ErrorActionPreference = 'Stop'
    $batch = Get-PendingRelease $root
    if (!$batch) { return }
    $dir = "$root\.worker-state"
    $items = @($batch.Items)
    for ($at = $items.Count-1; $at -ge 0; $at--) {
        $commit = $items[$at].Commit
        if (!$items[$at].Pins -or ![IO.File]::Exists("$dir\release-$commit\pins.json")) { continue }
        if (@($items[0..$at] | Where-Object { !(Test-Settled $items $_ $at) }).Count) { continue }
        if ((Get-ReleaseHash "$dir\release-$commit\pins.json") -ne $items[$at].Pins) { throw 'Changed pending release receipt' }
        Save-Release $root $commit -Staged
        $items = @($items | Select-Object -Skip ($at+1))
        Write-PendingRelease $root $items $batch.Old
        break
    }
    # A build that holds a refused change can never be released. The newest one always stays.
    $keep = @{}
    if ([IO.File]::Exists("$dir\release.txt")) { $keep[[IO.File]::ReadAllText("$dir\release.txt")] = $true }
    $ids = @($items | ForEach-Object { $_.Commit })
    for ($at = 0; $at -lt $items.Count; $at++) {
        $dead = @($items[0..$at] | Where-Object { $_.Fault -and (!$_.Fix -or [Array]::IndexOf($ids,$_.Fix) -gt $at) })
        if (!$dead.Count -or $at -eq $items.Count-1) { $keep[$ids[$at]] = $true }
    }
    foreach ($path in [IO.Directory]::GetDirectories($dir,'release-*')) {
        if ([IO.Path]::GetFileName($path) -match '^release-([a-f0-9]{40})$' -and !$keep[$Matches[1]]) { Remove-ReleaseFolder $root $path }
    }
}
# $repair: the refused change that this one mends. codex and claude come from a Relay that was started before 26 December.
function Save-TestedUnit($root,[ValidatePattern('^[a-f0-9]{40}$')]$commit,$writer,$review,$pins,$repair='none') {
    $ErrorActionPreference = 'Stop'
    if ($review -eq $writer) { throw 'A writer cannot approve its own change' }
    if ($writer -eq 'duet' -and $review -notin 'codex','pending') { throw 'Only Codex checks a change of Duet' }
    $batch = Get-PendingRelease $root
    if (!$batch -and $review -in 'codex','claude') { Save-Release $root $commit; return }
    $items = @()
    if ($batch) { $items += $batch.Items }
    $new = New-ReviewItem $commit $writer $pins
    if ($review -in 'codex','claude') { $new.Approved = $review }
    if ($repair -match '^[a-f0-9]{40}$') {
        $target = $items | Where-Object { $_.Commit -eq $repair } | Select-Object -First 1
        if (!$target.Fault -or $target.Fix) { throw 'No refused change for this repair' }
        $target.Fix = $commit
        $new.Fixes = $repair
    }
    $dir = "$root\.worker-state"
    [IO.Directory]::Move("$dir\release-tested","$dir\release-$commit")
    Write-PendingRelease $root ($items + $new) $batch.Old
    Publish-Settled $root
}
# $newest: the newest change when the check began. FIXED means that the fault is gone there.
function Set-ReviewResult($root,$commit,$by,$verdict,$text,$newest) {
    $ErrorActionPreference = 'Stop'
    $batch = Get-PendingRelease $root
    $item = $batch.Items | Where-Object { $_.Commit -eq $commit } | Select-Object -First 1
    if (!$item -or $item.Approved -or $item.Fault) { throw 'The change was changed during its check' }
    if ($by -notin 'codex','claude','duet' -or $by -eq $item.Writer) { throw 'A writer cannot approve its own change' }
    if ($by -eq 'duet' -and $item.Writer -ne 'codex') { throw 'Duet checks only changes that Codex wrote' }
    if ($item.Writer -eq 'duet' -and $by -ne 'codex') { throw 'Only Codex checks a change of Duet' }
    # Duet judges one saved commit by its diff: no FIXED (that needs the files of a later commit) and no repairs (chains stay with Claude Code and Codex).
    if ($by -eq 'duet' -and ($verdict -cnotin 'APPROVE','REJECT' -or $item.Fixes)) { throw 'Duet only approves or refuses a first check' }
    if ($verdict -ceq 'APPROVE') { $item.Approved = $by }
    elseif ($verdict -cin 'REJECT','FIXED') {
        $item.Fault = $text; $item.FaultBy = $by
        if ($verdict -ceq 'FIXED' -and $newest -ne $commit -and $batch.Items.Commit -contains $newest) { $item.Fix = $newest; $item.Judged = $true }
        elseif ($item.Fixes) { (Get-ReviewRoot $batch.Items $item).Tries++ }
    } else { throw 'Unknown verdict' }
    Write-PendingRelease $root $batch.Items $batch.Old
    Publish-Settled $root
}
# A repair that was not saved. With an answer the writer calls the refusal wrong, then the other agent looks once more.
function Add-RepairTry($root,$commit,$answer) {
    $ErrorActionPreference = 'Stop'
    $batch = Get-PendingRelease $root
    $item = $batch.Items | Where-Object { $_.Commit -eq $commit } | Select-Object -First 1
    if (!$item.Fault -or $item.Fix) { return }
    (Get-ReviewRoot $batch.Items $item).Tries++
    if ($answer) { $item.Note = "Refused before for: $($item.Fault)`nThe writer answers: $answer"; $item.Fault = $null; $item.FaultBy = $null }
    Write-PendingRelease $root $batch.Items $batch.Old
}
# The first refused change that two repairs did not mend while others wait behind it. Chain: it and its repairs, the oldest first.
function Get-LateRepair($batch) {
    $items = @($batch.Items)
    foreach ($item in $items) {
        if (!$item.Fault -or $item.Fix) { continue }
        $first = Get-ReviewRoot $items $item
        if ($first.Tries -lt 2) { continue }
        $chain = @($items | Where-Object { (Get-ReviewRoot $items $_).Commit -eq $first.Commit } | ForEach-Object { $_.Commit })
        $behind = @($items | Select-Object -Skip ([Array]::IndexOf(@($items.Commit),$first.Commit)) | Where-Object { $chain -notcontains $_.Commit })
        if ($behind.Count) { return [pscustomobject]@{ First=$first; Last=$item; Chain=$chain } }
    }
}
# After taking out: the faults that were found mended by then are looked at again, the mending may have gone too.
# When it did not work ($why), the writers get two more tries.
function Set-TakeOut($root,$first,$last,$why) {
    $ErrorActionPreference = 'Stop'
    $batch = Get-PendingRelease $root
    foreach ($item in $batch.Items) {
        if ($item.Commit -eq $first) { $item.Tries = 0 }
        if ($why) { if ($item.Commit -eq $last) { $item.Fault += "`nRelay could not take it out by itself: $why Mend it, or take it out by hand and keep the younger changes." } }
        elseif ($item.Judged) { $item.Fault = $null; $item.FaultBy = $null; $item.Fix = $null; $item.Judged = $false }
    }
    Write-PendingRelease $root $batch.Items $batch.Old
}
function Get-WaitingText($batch) {
    if (!$batch) { return 'WAITING: nothing, every saved change is checked' }
    $items = @($batch.Items)
    $parts = @(foreach ($agent in 'codex','claude') {
        $open = @($items | Where-Object { !$_.Approved -and !$_.Fault -and $_.Writer -ne $agent -and !($agent -eq 'claude' -and $_.Writer -eq 'duet') })
        if ($open.Count) { "$($open.Count) for the check of $agent (first $($open[0].Commit.Substring(0,8)))" }
    })
    $refused = @($items | Where-Object { $_.Fault -and !$_.Fix } | ForEach-Object { $_.Commit.Substring(0,8) })
    if ($refused.Count) { $parts += "$($refused.Count) for a repair ($($refused -join ', '))" }
    $done = @($items | Where-Object { $_.Approved -or $_.Fix }).Count
    if ($done) { $parts += "$done checked or mended ones for those before them" }
    "WAITING: $($parts -join '; ')"
}
