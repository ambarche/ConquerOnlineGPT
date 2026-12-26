# TR1: a throwaway repository with its own origin and its own copy of Work.ps1. Never the project's git, lock or agents.
$ErrorActionPreference = 'Stop'
$tree = [Management.Automation.Language.Parser]::ParseFile("$PSScriptRoot\Relay.ps1",[ref]$null,[ref]$null)
foreach ($node in $tree.EndBlock.Statements) {
    if ($node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -in 'Get-Foreign','Save-Tracker','Wait-Clean','Save-Diff') {
        . ([scriptblock]::Create($node.Extent.Text))
    }
}
$parent = Join-Path (Split-Path -Parent $PSScriptRoot) '.worker-state'
$repo = Join-Path $parent ('tracker-' + [guid]::NewGuid().ToString('N'))
$state = "$repo\.worker-state"
$NoWait = $false
$script:log = @(); $script:waits = 0
function Say($text) { $script:log += "$text" }
function Invoke-Work {
    (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$repo\scripts\Work.ps1" @args | Out-String).Trim()
}
function Invoke-FixtureGit {
    $out = & git.exe -C $repo -c core.safecrlf=false @args
    if ($LASTEXITCODE) { throw "Fixture git $args failed" }
    if ($out) { $out }
}
function Expect($ok,$what) { if (!$ok) { throw "TR1 $what`n$($script:log -join "`n")" } }
function Write-Fixture($name,$text) { [IO.File]::WriteAllText("$repo\$name","$text`r`n") }
function Read-Fixture($name) { [IO.File]::ReadAllText("$repo\$name").Trim() }
function Get-Subject { "$(Invoke-FixtureGit log -1 '--format=%s')" }
function Get-Saved { (Invoke-FixtureGit show '--format=' --name-only HEAD) -join '|' }
# The owner finishes at the second look. Until then the change has to be there untouched.
function Wait-Until([DateTime]$at) {
    $script:waits++
    $minutes = ($at - (Get-Date)).TotalMinutes
    Expect ($minutes -gt 4 -and $minutes -le 5) 'does not look again after 5 minutes'
    Expect ((Read-Fixture 'AGENTS.md') -eq 'foreign') 'touched a foreign change'
    if ($script:waits -eq 2) { Write-Fixture 'AGENTS.md' 'rules' }
}
$ceiling = $env:GIT_CEILING_DIRECTORIES
try {
    # Without its own .git nothing here may find the project's repository above it.
    $env:GIT_CEILING_DIRECTORIES = $parent.Replace('\','/')
    foreach ($folder in 'scripts','docs','.worker-state') { [void][IO.Directory]::CreateDirectory("$repo\$folder") }
    Invoke-FixtureGit init --quiet
    Expect (Test-Path -LiteralPath "$repo\.git\HEAD") 'has no repository of its own'
    Invoke-FixtureGit symbolic-ref HEAD refs/heads/main
    Invoke-FixtureGit init --quiet --bare .worker-state/origin.git
    Invoke-FixtureGit remote add origin "$state\origin.git"
    Invoke-FixtureGit config user.name fixture
    Invoke-FixtureGit config user.email fixture@localhost
    Invoke-FixtureGit config commit.gpgsign false
    [IO.File]::Copy("$PSScriptRoot\Work.ps1","$repo\scripts\Work.ps1")
    [IO.File]::Copy("$PSScriptRoot\TrackerState.ps1","$repo\scripts\TrackerState.ps1")
    Write-Fixture '.gitignore' '.worker-state/'
    Write-Fixture 'AGENTS.md' 'rules'
    Write-Fixture 'code.txt' 'old'
    Write-Fixture 'docs\ATTEMPTS.md' 'log'
    Invoke-FixtureGit add --all
    Invoke-FixtureGit commit --quiet --message start
    Invoke-FixtureGit push --quiet origin main

    # 2, refused: the tracker appears (first turn) or changes (second turn) during a unit that is undone and taken up again.
    foreach ($turn in 1,2) {
        $answer = Invoke-Work begin -Agent codex -Text "unit $turn"
        Expect ($answer -match '(?m)^STARTED') "begin: $answer"
        Write-Fixture 'code.txt' "new $turn"
        Write-Fixture "extra$turn.txt" 'extra'
        Write-Fixture 'TRACKER.md' "refused $turn"
        if ($turn -eq 2) { Invoke-FixtureGit add TRACKER.md }
        $diff = [IO.File]::ReadAllText((Save-Diff))
        Expect ($diff -match "new $turn" -and $diff -match "extra$turn" -and $diff -notmatch 'TRACKER|refused') 'shows the reviewer the tracker'
        if ($turn -eq 2) { Invoke-FixtureGit add TRACKER.md }
        $answer = Invoke-Work undo -Agent codex -Text refused
        Expect ($answer -match '(?m)^UNDONE: .*\(git stash ([a-f0-9]{40})\)') "undo: $answer"
        $stash = $Matches[1]
        Expect ((Read-Fixture 'TRACKER.md') -eq "refused $turn") 'undid the tracker'
        Expect ((Read-Fixture 'code.txt') -ne "new $turn" -and !(Test-Path -LiteralPath "$repo\extra$turn.txt")) 'left the refused unit in the folder'
        $names = @(Invoke-FixtureGit diff --name-only "$stash^1" $stash) + @(Invoke-FixtureGit ls-tree -r --name-only "$stash^3")
        Expect (($names -join '|') -eq "code.txt|extra$turn.txt") "has a wrong stash: $names"
        Expect (!(Get-Foreign)) 'counts the tracker as a change of the unit'
        $answer = Invoke-Work finish -Agent codex -Text nothing
        Expect ($answer -match '^RELEASED') "release: $answer"
        Save-Tracker
        Expect ((Get-Subject) -eq 'Tracker of the owner' -and (Get-Saved) -eq 'TRACKER.md') 'did not save the tracker after a refused unit'
        $answer = Invoke-Work begin -Agent codex -Text "unit $turn"
        Write-Fixture 'TRACKER.md' "saved $turn"
        $answer = Invoke-Work resume -Agent codex -Text $stash
        Expect ($answer -match '(?m)^RESUMED:' -and (Read-Fixture 'code.txt') -eq "new $turn") "resume: $answer"
        # 2, saved: the commit of the unit has only the unit.
        $answer = Invoke-Work tracker
        Expect ($answer -match '^STOP: A unit is in work') "tracker during a unit: $answer"
        $answer = Invoke-Work finish -Agent codex -Text "done $turn" -Writer codex -Review claude
        Expect ($answer -match '(?m)^SAVED' -and (Get-Subject) -eq "done $turn" -and (Get-Saved) -eq "code.txt|extra$turn.txt") "finish: $answer"
        Expect ((Read-Fixture 'TRACKER.md') -eq "saved $turn") 'lost the tracker'
        # 1: the tracker alone is saved and Relay goes on at once.
        Expect ((Wait-Clean) -eq $true -and !$script:waits) 'waited for the tracker'
        Expect ((Get-Subject) -eq 'Tracker of the owner' -and (Get-Saved) -eq 'TRACKER.md') 'did not save the tracker alone'
        Expect ((Invoke-FixtureGit log -1 '--format=%B') -join "`n" -notmatch 'write=(codex|claude)') 'counts the tracker as a turn of a writer'
        Expect (!(Invoke-FixtureGit status --porcelain) -and !(Test-Path -LiteralPath "$state\driver.json")) 'left a change or the lock'
        Expect ((Invoke-FixtureGit rev-parse HEAD) -eq (Invoke-FixtureGit rev-parse origin/main)) 'did not upload the tracker'
    }

    Write-Fixture 'TRACKER.md' "Portal PLANNED`r`nGate PLANNED`r`nMap PLANNED"
    Save-Tracker
    Write-Fixture 'TRACKER.md' "Gate PLANNED`r`nMap PLANNED`r`nPortal IN WORK"
    Expect (-not (& "$repo\scripts\TrackerState.ps1" $repo)) 'relocated entry counted as state'
    Write-Fixture 'TRACKER.md' "Portal IN WORK`r`nGate PLANNED`r`nMap TESTED OK"
    Expect (& "$repo\scripts\TrackerState.ps1" $repo) 'separate state edits rejected'
    Write-Fixture 'TRACKER.md' 'Portal PLANNED label PLANNED'
    Save-Tracker
    Write-Fixture 'TRACKER.md' 'Portal TESTED OK label PLANNED'
    Expect (-not (& "$repo\scripts\TrackerState.ps1" $repo)) 'description change counted as state'
    Write-Fixture 'TRACKER.md' 'Portal TESTED OK label IN WORK'
    Expect (-not (& "$repo\scripts\TrackerState.ps1" $repo)) 'mixed description and state edit counted as state'
    Write-Fixture 'TRACKER.md' 'Portal PLANNED label IN WORK'
    Expect (& "$repo\scripts\TrackerState.ps1" $repo) 'state word in unchanged description prevented a state edit'
    Write-Fixture 'TRACKER.md' 'Portal PLANNED'
    Save-Tracker
    $answer = Invoke-Work begin -Agent codex -Text portal
    & "$repo\scripts\TrackerState.ps1" $repo -Expected 'Portal PLANNED' -To FIXED-UNTESTED
    Write-Fixture 'code.txt' 'portal'
    foreach ($rewrite in 'Renamed portal FIXED-UNTESTED','Portal PLANNED') {
        Write-Fixture 'TRACKER.md' $rewrite
        foreach ($mode in 'Owned','Stage') {
            $options = @{ $mode = $true }
            $conflict = $false
            try { $null = & "$repo\scripts\TrackerState.ps1" $repo @options }
            catch { if ($_.Exception.Message -notlike 'Tracker rewrite conflict*') { throw }; $conflict = $true }
            Expect ($conflict -and (Read-Fixture 'TRACKER.md') -ceq $rewrite) "lost transition during $mode"
        }
    }
    Write-Fixture 'TRACKER.md' 'Portal FIXED-UNTESTED'
    Expect ((Get-Foreign) -match 'TRACKER.md') 'state edit absent from unit'
    Expect ([IO.File]::ReadAllText((Save-Diff)) -match 'Portal FIXED-UNTESTED') 'state edit absent from review'
    $answer = Invoke-Work undo -Agent codex -Text portal
    Expect ((Read-Fixture 'TRACKER.md') -eq 'Portal PLANNED') 'undo left a false fix'
    Expect ($answer -match 'git stash ([a-f0-9]{40})') "missing portal stash: $answer"
    $portalStash = $Matches[1]
    $answer = Invoke-Work finish -Agent codex -Text nothing
    $answer = Invoke-Work begin -Agent codex -Text retry
    $answer = Invoke-Work resume -Agent codex -Text $portalStash
    Expect ((Read-Fixture 'TRACKER.md') -eq 'Portal FIXED-UNTESTED' -and (Read-Fixture 'code.txt') -eq 'portal') "retry: $answer"
    $answer = Invoke-Work finish -Agent codex -Text portal -Writer codex -Review claude
    Expect ((Get-Saved) -eq 'TRACKER.md|code.txt') "state edit saved separately: $answer"

    $answer = Invoke-Work begin -Agent codex -Text mixed
    foreach ($action in 'undo','finish') {
        & "$repo\scripts\TrackerState.ps1" $repo -Expected 'Portal FIXED-UNTESTED' -To 'TESTED OK'
        Write-Fixture 'TRACKER.md' "Daily PLANNED`r`nPortal TESTED OK"
        Write-Fixture 'code.txt' 'mixed'
        $review = [IO.File]::ReadAllText((Save-Diff))
        Expect ($review -match 'Portal TESTED OK' -and $review -notmatch 'Daily') 'mixed review'
        if ($action -eq 'undo') {
            $answer = Invoke-Work undo -Agent codex -Text mixed
            Expect ((Read-Fixture 'TRACKER.md') -eq "Daily PLANNED`r`nPortal FIXED-UNTESTED") "mixed undo: $answer"
            Write-Fixture 'TRACKER.md' 'Portal FIXED-UNTESTED'
        } else {
            $answer = Invoke-Work finish -Agent codex -Text mixed -Writer codex -Review claude
            Expect ((Invoke-FixtureGit show HEAD:TRACKER.md) -join '|' -eq 'Portal TESTED OK') "mixed finish: $answer"
            Expect ((Read-Fixture 'TRACKER.md') -eq "Daily PLANNED`r`nPortal TESTED OK") 'lost daily rewrite'
        }
    }
    Write-Fixture 'TRACKER.md' 'Portal FIXED-UNTESTED'
    Save-Tracker

    $answer = Invoke-Work begin -Agent codex -Text independent
    & "$repo\scripts\TrackerState.ps1" $repo -Expected 'Portal FIXED-UNTESTED' -To 'TESTED OK'
    Write-Fixture 'TRACKER.md' 'Renamed portal TESTED OK'
    Write-Fixture 'code.txt' 'rename'
    $answer = Invoke-Work undo -Agent codex -Text renamed
    Expect ((Read-Fixture 'TRACKER.md') -ceq 'Renamed portal TESTED OK' -and (Read-Fixture 'docs\ATTEMPTS.md') -match 'UNRESOLVED tracker rewrite on undo: Portal TESTED OK') "silent rewrite: $answer"
    Expect ($answer -match '(?m)^UNRESOLVED: .*Portal TESTED OK' -and $answer -match 'git stash ([a-f0-9]{40})') "unreported rewrite: $answer"
    $answer = Invoke-Work resume -Agent codex -Text $Matches[1]
    Expect ($answer -match '(?m)^TRACKER NOT RECORDED: Portal TESTED OK' -and $answer -match '(?m)^RESUMED:' -and (Read-Fixture 'code.txt') -eq 'rename' -and (Read-Fixture 'TRACKER.md') -ceq 'Renamed portal TESTED OK') "renamed item blocked retry: $answer"
    Write-Fixture 'TRACKER.md' 'Portal TESTED OK'
    Write-Fixture 'code.txt' 'retry'
    Expect ([IO.File]::ReadAllText((Save-Diff)) -notmatch 'Portal TESTED OK') 'review claimed an independent state edit'
    $answer = Invoke-Work undo -Agent codex -Text independent
    Expect ($answer -match '^UNDONE' -and (Read-Fixture 'TRACKER.md') -eq 'Portal TESTED OK') "undo lost independent state: $answer"
    Write-Fixture 'code.txt' 'independent'
    $answer = Invoke-Work finish -Agent codex -Text independent -Writer codex -Review claude
    Expect ((Get-Saved) -eq 'code.txt' -and (Read-Fixture 'TRACKER.md') -eq 'Portal TESTED OK') "finish claimed independent state: $answer"
    Save-Tracker

    # CH1: a saved change and its repair are taken out of the folder again, with their notes and tracker state. What is younger stays.
    $ids = @()
    $notes = @{ ground='- Base. Old state.'; change='- Base. Fixed state.'; younger='- Base. Fixed state. Younger note.'; repair='- Base. Repaired state. Younger note.' }
    $rows = @{ ground='a,OPEN'; change="a,OPEN`r`nb,UNVERIFIED"; younger="a,OPEN`r`nb,UNVERIFIED`r`nc,UNVERIFIED"; repair="a,OPEN`r`nb,UNVERIFIED`r`nc,UNVERIFIED" }
    foreach ($step in 'ground','change','younger','repair') {
        $null = Invoke-Work begin -Agent claude -Text $step
        if ($step -eq 'ground') { Write-Fixture 'code.txt' ((1..20) -join "`r`n") }
        if ($step -eq 'change') { Write-Fixture 'code.txt' ((1..20 -replace '^2$','bad') -join "`r`n"); Write-Fixture 'bad.txt' 'bad' }
        if ($step -eq 'younger') { Write-Fixture 'code.txt' ((1..20 -replace '^2$','bad' -replace '^18$','good') -join "`r`n") }
        if ($step -eq 'repair') { Write-Fixture 'bad.txt' 'worse' }
        if ($step -eq 'change') { & "$repo\scripts\TrackerState.ps1" $repo -Expected 'Portal TESTED OK' -To 'FIXED-UNTESTED' }
        Write-Fixture 'docs\STATUS.md' $notes[$step]
        Write-Fixture 'docs\COVERAGE.csv' $rows[$step]
        $answer = Invoke-Work finish -Agent claude -Text $step -Writer claude -Review pending
        Expect ($answer -match '(?m)^SAVED') "$step`: $answer"
        $ids += Invoke-FixtureGit rev-parse HEAD
    }
    $null = Invoke-Work begin -Agent claude -Text takeout
    $answer = Invoke-Work takeout -Agent claude -Text "$($ids[3]) $($ids[1])"
    Expect ($answer -match '(?m)^TAKEN OUT' -and !(Test-Path -LiteralPath "$repo\bad.txt")) "takeout: $answer"
    Expect ((Read-Fixture 'code.txt') -eq ((1..20 -replace '^18$','good') -join "`r`n")) 'took out something else'
    Expect ((Read-Fixture 'docs\STATUS.md') -ceq '- Base. Old state. Younger note.' -and (Read-Fixture 'docs\COVERAGE.csv') -ceq "a,OPEN`r`nc,UNVERIFIED") "left the notes of a change that is out: $(Read-Fixture 'docs\STATUS.md') $(Read-Fixture 'docs\COVERAGE.csv')"
    Expect ((Read-Fixture 'TRACKER.md') -ceq 'Portal TESTED OK') 'left the tracker state of a change that is out'
    $answer = Invoke-Work finish -Agent claude -Text takeout -Writer claude -Review pending
    Expect ((Get-Saved) -eq 'TRACKER.md|bad.txt|code.txt|docs/ATTEMPTS.md|docs/COVERAGE.csv|docs/STATUS.md') "takeout saved: $answer"
    # The same lines were changed again: nothing is left half done.
    $null = Invoke-Work begin -Agent claude -Text better
    Write-Fixture 'code.txt' ((1..20 -replace '^18$','better') -join "`r`n")
    $null = Invoke-Work finish -Agent claude -Text better -Writer claude -Review pending
    Write-Fixture 'TRACKER.md' 'noon'
    $null = Invoke-Work begin -Agent claude -Text overlap
    $answer = Invoke-Work takeout -Agent claude -Text $ids[2]
    Expect ($answer -match '(?m)^STOP: Younger changes touch' -and !(Get-Foreign) -and (Read-Fixture 'code.txt') -match 'better' -and (Read-Fixture 'TRACKER.md') -eq 'noon') "overlap: $answer"
    $answer = Invoke-Work finish -Agent claude -Text nothing
    Expect ($answer -match '^RELEASED') "overlap release: $answer"
    Save-Tracker
    # A change of notes alone goes out too. When a younger one wrote over its sentence, it is not called taken out.
    foreach ($turn in 'free','overwritten','duplicate') {
        $before = Read-Fixture 'docs\STATUS.md'
        $null = Invoke-Work begin -Agent claude -Text notes
        Write-Fixture 'docs\STATUS.md' "$before Only notes."
        $null = Invoke-Work finish -Agent claude -Text notes -Writer claude -Review pending
        $id = Invoke-FixtureGit rev-parse HEAD
        if ($turn -ne 'free') {
            $null = Invoke-Work begin -Agent claude -Text again
            $later = "$before Other notes."
            if ($turn -eq 'duplicate') { $later += "`r`n- Unrelated. Only notes." }
            Write-Fixture 'docs\STATUS.md' $later
            $null = Invoke-Work finish -Agent claude -Text again -Writer claude -Review pending
        }
        $null = Invoke-Work begin -Agent claude -Text notes
        $answer = Invoke-Work takeout -Agent claude -Text $id
        if ($turn -eq 'free') { Expect ($answer -match '(?m)^TAKEN OUT' -and (Read-Fixture 'docs\STATUS.md') -ceq $before) "notes alone: $answer" }
        else { Expect ($answer -match '(?m)^STOP: Younger changes touch the same notes' -and !(Get-Foreign) -and (Read-Fixture 'docs\STATUS.md') -ceq $later) "notes $turn wrong: $answer" }
        $null = Invoke-Work finish -Agent claude -Text 'notes out' -Writer claude -Review pending
    }

    # 3: a foreign change stays as it is; the tracker beside it is saved all the same.
    Write-Fixture 'AGENTS.md' 'foreign'
    Write-Fixture 'TRACKER.md' 'evening'
    $script:log = @()
    Expect ((Wait-Clean) -eq $true -and $script:waits -eq 2) 'did not wait for the foreign change'
    Expect (@($script:log -match 'AGENTS\.md').Count -eq 1) 'does not name the foreign change once'
    Expect ((Get-Saved) -eq 'TRACKER.md') 'saved a foreign change'
    Write-Fixture 'AGENTS.md' 'foreign'
    $head = Invoke-FixtureGit rev-parse HEAD
    Write-Fixture '.worker-state\stop' ''
    Expect ((Wait-Clean) -eq $false) 'does not stop on request while it waits'
    [IO.File]::Delete("$state\stop")
    $NoWait = $true
    Expect ((Wait-Clean) -eq $false -and $script:waits -eq 2) 'waits in spite of -NoWait'
    Expect ((Read-Fixture 'AGENTS.md') -eq 'foreign' -and (Invoke-FixtureGit rev-parse HEAD) -eq $head) 'took over a foreign change'
    'RELAY_TRACKER=PASS'
} finally {
    $env:GIT_CEILING_DIRECTORIES = $ceiling
    if ((Split-Path $repo -Leaf) -match '^tracker-[a-f0-9]{32}$' -and (Split-Path $repo -Parent) -eq $parent -and (Test-Path -LiteralPath $repo)) {
        Remove-Item -LiteralPath $repo -Recurse -Force
    }
}
