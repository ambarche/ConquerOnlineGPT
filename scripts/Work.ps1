<#
The one way to change this project. Codex, Claude and Gemini all use it, in this folder, on the owner's PC.

  Work.ps1 status
  Work.ps1 begin  -Agent codex -Text "what will change"
  Work.ps1 finish -Agent codex -Text "what changed" -Writer codex -Review claude
  Work.ps1 undo   -Agent codex -Text "why it failed"
  Work.ps1 find   -Text "part of a file name or path"
  Work.ps1 index
  Work.ps1 tracker

begin   takes the lock, so only one agent changes files at a time.
finish  builds, commits and uploads. A failed build commits nothing.
undo    puts the last good version back; the failed change is kept in git stash.
takeout (Relay) takes saved changes back in the folder, -Text "<commit> <commit>", the youngest first. finish saves that as a new commit.
tracker saves independent edits separately. Use TrackerState.ps1 . -Expected <line> -To <state> for unit edits.
#>
param(
    [Parameter(Position = 0)][ValidateSet('status', 'begin', 'finish', 'undo', 'resume', 'takeout', 'find', 'index', 'tracker')][string]$Action = 'status',
    [ValidateSet('codex', 'claude', 'gemini', 'duet')][string]$Agent,
    [string]$Text,
    [ValidateSet('codex', 'claude', 'gemini', 'pending')][string]$Review,
    # duet: Claude Duet's task, brought in by Relay (RelayDuetWork.ps1). Only Codex checks it.
    [ValidateSet('codex', 'claude', 'gemini', 'duet')][string]$Writer,
    [switch]$TakeOver,
    [ValidatePattern('^[a-fA-F0-9]{64}$')][string]$RelayTested,
    # The refused change that this one mends (Relay).
    [Alias('RepairAuthor')][ValidatePattern('^(none|codex|claude|[a-f0-9]{40})$')][string]$Repair = 'none'
)
$repo = Split-Path -Parent $PSScriptRoot
$state = Join-Path $repo '.worker-state'
$lock = Join-Path $state 'driver.json'
$index = Join-Path $state 'index.tsv'
$idleMinutes = 60
$utf8 = New-Object Text.UTF8Encoding $false

function Stop-Work([string]$message) { [Console]::Out.WriteLine("STOP: $message"); exit 1 }
function Invoke-Git {
    $output = & git.exe -C $repo -c core.quotepath=false -c core.safecrlf=false @args
    if ($LASTEXITCODE -ne 0) { Stop-Work "git $($args -join ' ') failed." }
    $output
}
function Test-UnitTracker {
    (Get-Driver) -and (& "$PSScriptRoot\TrackerState.ps1" $repo -Owned)
}
function Get-Changes([switch]$ExcludeTracker) {
    $unitTracker = !$ExcludeTracker -and (Test-UnitTracker)
    @(Invoke-Git status --porcelain --untracked-files=all | Where-Object { $unitTracker -or $_.Substring(3) -ne 'TRACKER.md' })
}
function Get-TrackerChange { Invoke-Git status --porcelain --untracked-files=all | Where-Object { $_.Substring(3) -eq 'TRACKER.md' } }
# Somebody may have staged it. The file itself stays as it is.
function Reset-TrackerIndex { if ((Get-TrackerChange) -match '^[^ ?]') { Invoke-Git reset --quiet '--' TRACKER.md } }
function Get-Driver { if (Test-Path -LiteralPath $lock) { [IO.File]::ReadAllText($lock) | ConvertFrom-Json } }
function Lock-Work([string]$unit) {
    # CreateNew fails if the file exists, so two agents can never both get the lock.
    try { $file = [IO.File]::Open($lock, 'CreateNew', 'Write', 'None') }
    catch [IO.IOException] { Stop-Work 'Another agent took the lock at this moment. Run status.' }
    $data = @{ trackerId = [guid]::NewGuid().ToString("N"); agent = $Agent; unit = $unit; since = (Get-Date).ToString('yyyy-MM-dd HH:mm') } | ConvertTo-Json
    $bytes = $utf8.GetBytes($data)
    $file.Write($bytes, 0, $bytes.Length)
    $file.Close()
}
function Get-ChangedPaths { @(Get-Changes | ForEach-Object { $_.Substring(3) -split ' -> ' } | ForEach-Object { $_.Trim('"') }) }
function Get-IdleMinutes {
    $files = @($lock) + @(Get-ChangedPaths | ForEach-Object { Join-Path $repo $_ })
    $last = $files | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { (Get-Item -LiteralPath $_ -Force).LastWriteTime } | Sort-Object | Select-Object -Last 1
    [int]((Get-Date) - $last).TotalMinutes
}
function Assert-Driver {
    $driver = Get-Driver
    if (-not $driver) { Stop-Work 'Nobody has started. Run begin first.' }
    if ($driver.agent -ne $Agent) { Stop-Work "$($driver.agent) is working on: $($driver.unit). Only that agent can do this." }
    $driver
}
function Save-Commit([string]$message) {
    $file = Join-Path $state 'commit.txt'
    [IO.File]::WriteAllText($file, $message, $utf8)
    Invoke-Git commit --quiet --file $file
}
# Notes as sentences, one on each line; the character 1 stands for the end of a line. Units share the long lines in docs.
function Split-Notes([string]$text) {
    $text = $text.Replace("`r`n", "`n")
    if (-not $text.EndsWith("`n")) { $text += "`n" }
    $text.Replace("`n", "$([char]1)`n") -replace '(?<=[.;])(?= )|(?<=(?:^|\n)- )(?=[^\n])|(?<=[^\n])(?=\x01)', "`n"
}
# Takes the sentences and rows that a commit wrote into a file of notes back, and keeps what is younger beside them.
# False: one of them was changed again or is not clear, so nothing is written.
function Undo-Notes([string]$name, [string]$id) {
    $path = Join-Path $repo $name
    if (-not (Test-Path -LiteralPath $path)) { return $true }
    $temp = Join-Path $state 'takeout-notes'
    Invoke-Git diff --no-color --no-ext-diff --no-renames --text --unified=1000000 "--output=$temp.diff" "$id^" $id '--' $name
    $was = New-Object Text.StringBuilder
    $new = New-Object Text.StringBuilder
    $inside = $false
    foreach ($line in [IO.File]::ReadAllText("$temp.diff", $utf8).Split("`n")) {
        if (-not $inside) { $inside = $line.StartsWith('@@ '); continue }
        if (-not $line -or $line[0] -eq '\') { continue }
        if ($line[0] -ne '+') { [void]$was.Append($line.Substring(1)).Append("`n") }
        if ($line[0] -ne '-') { [void]$new.Append($line.Substring(1)).Append("`n") }
    }
    $wasText = Split-Notes $was.ToString()
    $newText = Split-Notes $new.ToString()
    [IO.File]::WriteAllText("$temp.was", $wasText, $utf8)
    [IO.File]::WriteAllText("$temp.new", $newText, $utf8)
    & git.exe -C $repo -c core.autocrlf=false -c core.safecrlf=false diff --no-index --no-color --no-ext-diff --text --unified=0 "--output=$temp.diff" '--' "$temp.was" "$temp.new"
    if ($LASTEXITCODE -gt 1) { return $false }
    $wasParts = $wasText.Split("`n")
    $newParts = $newText.Split("`n") # the last one is empty
    $text = $utf8.GetString([IO.File]::ReadAllBytes($path))
    $end = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
    $now = "`n" + (Split-Notes $text)
    $saved = "`n" + $newText
    $edits = New-Object Collections.Stack
    $lastEnd = 0
    foreach ($line in [IO.File]::ReadAllText("$temp.diff", $utf8).Split("`n")) {
        if ($line -notmatch '^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@') { continue }
        $wasAt = [int]$Matches[1]; $wasCount = if ($Matches[2]) { [int]$Matches[2] } else { 1 }
        $newAt = [int]$Matches[3]; $newCount = if ($Matches[4]) { [int]$Matches[4] } else { 1 }
        # Git names the line before when a side is empty.
        if ($newCount) { $newAt-- }
        $gone = @(if ($wasCount) { $wasParts[($wasAt - 1)..($wasAt + $wasCount - 2)] })
        $mine = @($newParts | Select-Object -Skip $newAt -First $newCount)
        $left = @($newParts | Select-Object -Skip ([Math]::Max(0, $newAt - 2)) -First ([Math]::Min(2, $newAt)))
        $right = @($newParts | Select-Object -Skip ($newAt + $newCount) -First 2 | Where-Object { $_ })
        # A sentence appended to the last line can move its terminator. Accept
        # that only when the entire preceding text still matches in place.
        if ($newCount -and $right.Count -eq 1 -and $right[0] -ceq [string][char]1 -and
            $now.StartsWith($saved.Substring(0, $saved.Length - 2), [StringComparison]::Ordinal)) {
            $right = @()
        }
        $parts = $left + $mine + $right
        if (-not $parts.Count) { return $false }
        $find = "`n" + ($parts -join "`n") + "`n"
        # Never retry with less context. A duplicate may have survived a rewrite.
        foreach ($version in $saved, $now) {
            $at = $version.IndexOf($find, [StringComparison]::Ordinal)
            if ($at -lt 0 -or $version.IndexOf($find, $at + 1, [StringComparison]::Ordinal) -ge 0) { return $false }
        }
        $start = $at + (($left + @('')) -join "`n").Length + 1
        $length = (($mine + @('')) -join "`n").Length
        if ($start -lt $lastEnd) { return $false }
        $lastEnd = $start + $length
        $edits.Push(@{ Start=$start; Length=$length; Put=(($gone + @('')) -join "`n") })
    }
    # Adjacent hunks can share context. Validate all before changing any offsets.
    foreach ($edit in $edits) {
        $now = $now.Remove($edit.Start, $edit.Length).Insert($edit.Start, $edit.Put)
    }
    $text = ($now.Substring(1) -replace '(?<!\x01)\n', '').Replace("$([char]1)`n", $end)
    [IO.File]::WriteAllText($path, $text, $utf8)
    Invoke-Git add '--' $name
    return $true
}
# The items of the tracker whose state a commit changed.
function Get-TrackerMoves([string]$id) {
    $file = Join-Path $state 'takeout-notes.diff'
    Invoke-Git diff --no-color --no-ext-diff --unified=0 "--output=$file" "$id^" $id '--' TRACKER.md
    $body = ([IO.File]::ReadAllText($file, $utf8) -split '(?m)^@@ ', 2)[1]
    if (-not $body) { return }
    $word = '(?<=[ \t])(?:PLANNED|IN WORK|FIXED-UNTESTED|TESTED OK)(?=[ \t]*$)' # as in TrackerState.ps1
    $lines = @($body.Split("`n") | ForEach-Object { $_.TrimEnd("`r") })
    $was = @($lines | Where-Object { $_.StartsWith('-') } | ForEach-Object { $_.Substring(1).TrimStart([char]0xFEFF) })
    foreach ($line in $lines) {
        if (-not $line.StartsWith('+')) { continue }
        $new = $line.Substring(1).TrimStart([char]0xFEFF)
        $old = $was | Where-Object { $_ -cne $new -and $_ -cmatch $word -and ($_ -creplace $word, '#') -ceq ($new -creplace $word, '#') } | Select-Object -First 1
        if ($old) { [pscustomobject]@{ before = $old; after = $new; to = [regex]::Match($old, $word).Value } }
    }
}

if ($Action -in 'begin', 'finish', 'undo', 'resume', 'takeout') {
    if (-not $Agent) { Stop-Work 'Say who you are: -Agent codex, claude or gemini.' }
    if (-not $Text) { Stop-Work 'Say what this is about: -Text "...".' }
}
New-Item -ItemType Directory -Force -Path $state | Out-Null

switch ($Action) {
    'status' {
        $driver = Get-Driver
        if ($driver) { "WORKING: $($driver.agent) since $($driver.since) on: $($driver.unit)" } else { 'FREE: nobody is changing files.' }
        $changes = Get-Changes
        if ($changes) { 'Unfinished changes:'; $changes } else { 'No unfinished changes.' }
        if ((Get-TrackerChange) -and !(Test-UnitTracker)) { 'TRACKER.md has changed; it is saved by itself (Work.ps1 tracker).' }
        "Not uploaded yet: $(Invoke-Git rev-list --count origin/main..HEAD) commits"
        'Last finished work:'
        Invoke-Git log -3 '--format=  %h %ad %s' '--date=format:%m-%d %H:%M'
    }
    'begin' {
        if ((Invoke-Git branch --show-current) -ne 'main') { Stop-Work 'This folder must be on main.' }
        $driver = Get-Driver
        $changes = Get-Changes
        if ($driver -and -not $TakeOver) {
            $idle = Get-IdleMinutes
            if ($idle -lt $idleMinutes) {
                Stop-Work "$($driver.agent) holds the work since $($driver.since), last activity $idle minutes ago, on: $($driver.unit). Ask the owner whether that window has stopped. If yes, or if it was you, repeat with -TakeOver."
            }
        }
        if (-not $driver -and $changes -and -not $TakeOver) {
            $changes
            Stop-Work 'These changes belong to nobody. Ask the owner. To adopt them, repeat with -TakeOver.'
        }
        if ($driver) { Remove-Item -LiteralPath $lock }
        Lock-Work $Text
        & git.exe -C $repo fetch --quiet origin +refs/heads/main:refs/remotes/origin/main
        if ($LASTEXITCODE -ne 0) { 'NOTE: GitHub is not reachable. Work continues here.' }
        $behind = [int](Invoke-Git rev-list --count HEAD..origin/main)
        if ($behind) {
            Remove-Item -LiteralPath $lock
            Stop-Work "GitHub has $behind commits that are not on this PC, so somebody changed it there. Ask the owner before you touch anything."
        }
        "STARTED: $Agent on: $Text"
        if ($changes) { "These changes were already here$(if ($driver) { " from $($driver.agent), unit: $($driver.unit)" }). Finish them or undo them first:"; $changes }
    }
    'finish' {
        $null = Assert-Driver
        if (-not (Get-Changes)) { Remove-Item -LiteralPath $lock; 'RELEASED: there was nothing to save.'; break }
        if (-not $Writer -or -not $Review) { Stop-Work 'Say who wrote it and who checked it: -Writer codex -Review claude (or -Review pending).' }
        if ($Review -eq $Writer) { Stop-Work "$Writer wrote it, so another agent has to check it." }
        if ($Writer -eq 'duet' -and $Review -notin 'codex','pending') { Stop-Work 'Duet wrote it, so Codex has to check it (or -Review pending).' }
        if (Test-Path -LiteralPath "$state\direct\active.json") {
            . "$PSScriptRoot\RelayDuetWork.ps1"
            $busyFiles = @(Get-DirectDuetFiles $repo)
            $overlap = @(Get-ChangedPaths | Where-Object { $busyFiles -contains $_ })
            if ($overlap) { Stop-Work "Duet is editing $overlap. Keep separate and continue another unit." }
        }
        # Relay already built and ran the full checks in build-next. Never rebuild over a playing owner.
        if ($RelayTested) {
            $tested = "$state\release-tested"
            if (!(Test-Path -LiteralPath "$tested\ClassicEvolution.Native\Build.Result.json") -or
                (Get-FileHash -LiteralPath "$tested\pins.json").Hash -ne $RelayTested) { Stop-Work 'Missing or changed staged build receipt.' }
        } elseif ((Get-ChangedPaths) -match '^src/ClassicEvolution\.NativeBaseline/|^scripts/.*Baseline') {
            & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Build-ClassicEvolutionBaseline.ps1')
            if ($LASTEXITCODE -ne 0) { Stop-Work 'The build failed. Nothing was committed. Fix it, or run undo.' }
        }
        $banned = @(Get-ChangedPaths | Where-Object {
            $file = Join-Path $repo $_
            (Test-Path -LiteralPath $file -PathType Leaf) -and
            ($_ -match '\.(exe|dll|pdb|dat|wdf|dds|c3|rar|7z|zip|pfx|key)$' -or (Get-Item -LiteralPath $file -Force).Length -gt 5MB)
        })
        if ($banned) { $banned; Stop-Work 'Programs, game files and files over 5 MB do not go to GitHub. Move them out of the repo.' }
        Reset-TrackerIndex
        Invoke-Git add --all '--' . ':(exclude)TRACKER.md'
        if (Test-UnitTracker) { $null = & "$PSScriptRoot\TrackerState.ps1" $repo -Stage }
        Save-Commit "$Text`n`nTeam: driver=$Agent write=$Writer review=$Review`n"
        if ($RelayTested) {
            # Publish the exact local commit before releasing the driver or waiting for the backup.
            . (Join-Path $PSScriptRoot 'RelayRelease.ps1')
            . (Join-Path $PSScriptRoot 'RelayReview.ps1')
            $guard = Open-ReleaseLock $repo
            try { Save-TestedUnit $repo (Invoke-Git rev-parse HEAD) $Writer $Review $RelayTested $Repair }
            finally { $guard.Dispose() }
        }
        Remove-Item -LiteralPath $lock
        "SAVED on this PC: $(Invoke-Git log -1 '--format=%h %s')"
        & git.exe -C $repo push --quiet origin main
        if ($LASTEXITCODE -eq 0) { 'UPLOADED to GitHub.' }
        else { 'NOT UPLOADED. The work is safe on this PC. Do not pull, merge or force; the next finish tries again. If it repeats, tell the owner.' }
        if ($Review -eq 'pending') { 'NOT DONE YET: another agent still has to check it.' }
    }
    'resume' {
        $null = Assert-Driver
        if ((Get-Changes) -or $Text -notmatch '^[0-9a-f]{40}$' -or $Text -notin @(Invoke-Git stash list '--format=%H')) {
            Stop-Work 'Resume needs a clean folder and a saved stash.'
        }
        # Keep the stash even after a successful apply. A later unit can overlap the same lines.
        & git.exe -C $repo stash apply $Text
        if ($LASTEXITCODE -ne 0) {
            if (!(Invoke-Git ls-files -u)) { Stop-Work 'Could not restore the saved work.' }
            'CONFLICTS: resolve the overlapping changes before testing.'
        }
        Invoke-Git restore --staged -- .
        # Replay exact state transitions against today's saved layout under the new lock.
        $retryFile = "$state\tracker-$Text.json"
        if (Test-Path -LiteralPath $retryFile) {
            foreach ($edit in ([IO.File]::ReadAllText($retryFile) | ConvertFrom-Json).edits) {
                try {
                    if ([IO.File]::ReadAllLines("$repo\TRACKER.md") -ccontains $edit.after) { continue }
                    & "$PSScriptRoot\TrackerState.ps1" $repo -Expected $edit.before -To $edit.to
                } catch {
                    # A renamed item must not block the saved work. Relay passes this line to the writer.
                    "TRACKER NOT RECORDED: $($edit.after) (was $($edit.before)): $($_.Exception.Message) Record the current line with TrackerState.ps1."
                }
            }
        }
        "RESUMED: $Text"
    }
    'takeout' {
        $driver = Assert-Driver
        if ((Get-Changes) -or $Text -notmatch '^[0-9a-f]{40}( [0-9a-f]{40})*$') { Stop-Work 'Takeout needs a clean folder and saved commits.' }
        $file = "$state\takeout.diff"
        $moves = @()
        foreach ($id in $Text -split ' ') {
            $why = $null
            & git.exe -C $repo merge-base --is-ancestor $id HEAD
            if ($LASTEXITCODE) { $why = "$id is not a saved change of this folder." }
            else {
                # What the change says about itself goes with it, sentence by sentence, because every unit writes into these files.
                # Only the log of attempts stays, and the list of hashes, which the build writes anew.
                $skip = @(':(exclude)TRACKER.md', ':(exclude)docs/ATTEMPTS.md', ':(exclude)docs/inventory/cp03-native-cumulative-source-manifest-*.json')
                $notes = @(Invoke-Git diff --name-only --no-renames --diff-filter=M "$id^" $id '--' docs @skip | Where-Object { $_ -match '\.(md|csv|txt)$' })
                $skip += @($notes | ForEach-Object { ":(exclude,literal)$_" })
                $states = @(Get-TrackerMoves $id)
                Invoke-Git diff --binary --full-index --no-renames "--output=$file" "$id^" $id '--' . @skip
                $size = (Get-Item -LiteralPath $file).Length
                if ($size) {
                    & git.exe -C $repo -c core.safecrlf=false apply --reverse --3way --whitespace=nowarn $file
                    if ($LASTEXITCODE) { $why = "Younger changes touch the same lines as $id." }
                } elseif (!$notes -and !$states) { $why = "$id has nothing that can be taken out." }
                foreach ($name in $notes) {
                    if (!$why -and !(Undo-Notes $name $id)) { $why = "Younger changes touch the same notes as $id in $name." }
                }
                $moves += $states
            }
            if ($why) {
                # The folder was clean, so only the halves of this attempt go. The tracker of the owner stays.
                Invoke-Git restore --source=HEAD --staged --worktree '--' . ':(exclude)TRACKER.md'
                Stop-Work $why
            }
        }
        # Last, because nothing can stop the taking out any more. An item that the owner rewrote is reported, as undo does it.
        $open = @()
        $tracker = "$repo\TRACKER.md"
        foreach ($move in $moves) {
            if (!(Test-Path -LiteralPath $tracker) -or [IO.File]::ReadAllLines($tracker) -ccontains $move.before) { continue }
            try { $null = & "$PSScriptRoot\TrackerState.ps1" $repo -Expected $move.after -To $move.to }
            catch { $open += "$($move.after) (was $($move.before)): $($_.Exception.Message)" }
        }
        $line = "- $((Get-Date).ToString('yyyy-MM-dd HH:mm')) | $Agent | $($driver.unit) | taken out again$(if ($open) { " | UNRESOLVED tracker rewrite: $($open -join '; ')" }) | git show $Text`n"
        [IO.File]::AppendAllText((Join-Path $repo 'docs\ATTEMPTS.md'), $line, $utf8)
        foreach ($item in $open) { "UNRESOLVED: set the state of this tracker item back by hand: $item" }
        "TAKEN OUT: $Text"
    }
    'undo' {
        $driver = Assert-Driver
        $kept = 'no files changed'
        Reset-TrackerIndex
        $edits = @(& "$PSScriptRoot\TrackerState.ps1" $repo -Revert | Where-Object { $_.before })
        foreach ($edit in $edits) {
            if ($edit.unresolved) {
                $Text += " | UNRESOLVED tracker rewrite on undo: $($edit.after) (was $($edit.before))"
            }
        }
        if (Get-Changes -ExcludeTracker) {
            Invoke-Git stash push --quiet --include-untracked --message "failed $Agent - $($driver.unit)" '--' . ':(exclude)TRACKER.md'
            $stashId = Invoke-Git rev-parse 'stash@{0}'
            $kept = "git stash $stashId"
            if ($edits.Count) {
                [IO.File]::WriteAllText("$state\tracker-$stashId.json",(@{ edits=$edits } | ConvertTo-Json -Depth 5),$utf8)
            }
        }
        [IO.File]::Delete("$state\tracker-unit.txt")
        $line = "- $((Get-Date).ToString('yyyy-MM-dd HH:mm')) | $Agent | $($driver.unit) | $Text | $kept`n"
        [IO.File]::AppendAllText((Join-Path $repo 'docs\ATTEMPTS.md'), $line, $utf8)
        Invoke-Git add docs/ATTEMPTS.md
        Save-Commit "Log a failed attempt: $($driver.unit)`n`nTeam: driver=$Agent write=$Agent review=pending`n"
        (Get-Item -LiteralPath $lock).LastWriteTime = Get-Date
        "UNDONE: the last good version is back ($kept). $Agent still holds the work: try another way, or run finish to let go."
        foreach ($edit in $edits) { if ($edit.unresolved) { "UNRESOLVED: a rewrite changed this tracker item, check its state by hand: $($edit.after) (was $($edit.before))" } }
    }
    'tracker' {
        if (-not (Get-TrackerChange)) { 'TRACKER.md has not changed.'; break }
        if ((Invoke-Git branch --show-current) -ne 'main') { Stop-Work 'This folder must be on main.' }
        if (Get-Driver) { Stop-Work 'A unit is in work. TRACKER.md is saved after it.' }
        Lock-Work 'Tracker of the owner'
        try {
            Invoke-Git add '--' TRACKER.md
            # Only this file, whatever else is staged. The writer is "owner", so it does not count as a turn (Quota.ps1).
            $file = Join-Path $state 'commit.txt'
            [IO.File]::WriteAllText($file, "Tracker of the owner`n`nTeam: driver=relay write=owner review=none`n", $utf8)
            Invoke-Git commit --quiet --file $file '--' TRACKER.md
        } finally { Remove-Item -LiteralPath $lock }
        "SAVED on this PC: $(Invoke-Git log -1 '--format=%h %s')"
        & git.exe -C $repo push --quiet origin main
        if ($LASTEXITCODE -eq 0) { 'UPLOADED to GitHub.' } else { 'NOT UPLOADED. The next finish tries again.' }
    }
    'index' {
        & py.exe -3.13 -I (Join-Path $PSScriptRoot 'Index-Sources.py') (Split-Path -Parent $repo) $index
        if ($LASTEXITCODE -ne 0) { Stop-Work 'The index was not built.' }
    }
    'find' {
        if (-not $Text) { Stop-Work 'Say what to find: -Text "...".' }
        if (-not (Test-Path -LiteralPath $index)) { Stop-Work 'No index yet. Run Work.ps1 index (a few seconds).' }
        $hits = @(Select-String -LiteralPath $index -SimpleMatch -Pattern $Text -Encoding UTF8 | ForEach-Object Line)
        $hits | Select-Object -First 60
        "$($hits.Count) found$(if ($hits.Count -gt 60) { ', first 60 shown: use a longer text' }). Paths start at $(Split-Path -Parent $repo)."
    }
}
