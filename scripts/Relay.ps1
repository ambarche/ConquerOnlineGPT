<#
The agents work one after the other without a window: Codex through Frenemy, and Claude Code. This script is the driver. It holds the lock,
chooses the writer by Quota.ps1, builds, tests, lets the other agent check, and saves with Work.ps1. The agents only change files here.
  Relay.cmd                       five units; waits when both are used up. First the lines of .worker-state\units.txt, one unit each
                                  (a saved unit leaves the list, an unsolved one goes to its end; more can be added while it runs), then the QUEUE
  Relay.ps1 -Units 1 -Unit "..."  one unit with this text
  Relay.ps1 -First codex          who writes the first one
  After every fifth saved unit and at the end of units.txt the test with bots runs (Bot.ps1); a new failure becomes the first line of units.txt.
  A line of units.txt that begins with "@claude " or "@codex " is written by that agent while it has room.
It can be closed at any time. Then: Work.ps1 status, and begin -TakeOver to go on with what is there, or undo.
#>
param([int]$Units = 5, [string]$Unit, [ValidateSet('codex', 'claude')][string]$First, [int]$Rounds = 8, [switch]$NoWait)
. (Join-Path $PSScriptRoot 'Quota.ps1')
. (Join-Path $PSScriptRoot 'Bot.ps1')
. (Join-Path $PSScriptRoot 'RelayRelease.ps1')
. (Join-Path $PSScriptRoot 'RelayGemini.ps1')
$repo = Split-Path -Parent $PSScriptRoot; $root = Split-Path -Parent $repo; $state = Join-Path $repo '.worker-state'
$tools = Join-Path $env:USERPROFILE '.local\share\frenemy\2.0.0\tools'; $ps32 = Join-Path $env:WINDIR 'SysWOW64\WindowsPowerShell\v1.0\powershell.exe'
$usedUp = 'usage limit|session limit|weekly limit|hit your limit|limit reached|used up'
$list = Join-Path $state 'units.txt'
$stopped = @{} # agents that stopped with a used up limit, and until when
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false; $OutputEncoding = New-Object Text.UTF8Encoding $false
New-Item -ItemType Directory -Force -Path $state | Out-Null
Set-Location -LiteralPath $repo

function Say([string]$text) { $line = "$(Get-Date -Format 'HH:mm:ss') $text"; Write-Host $line; [IO.File]::AppendAllText((Join-Path $state 'relay.log'), $line + "`r`n") }
function Get-Other([string]$agent) { if ($agent -eq 'codex') { 'claude' } else { 'codex' } }
# A double quote in a text would end the argument there, so it becomes a single one.
function Invoke-Work {
    $words = @($args | ForEach-Object { "$_".Replace('"', "'") })
    (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Work.ps1') @words | Out-String).Trim()
}
# Waits, and keeps the lock young if this script holds it: after 60 quiet minutes another agent could take it.
function Wait-Until([DateTime]$at) {
    $lock = Join-Path $state 'driver.json'
    while ((Get-Date) -lt $at) { Start-Sleep -Seconds 30; if ($script:driver -and (Test-Path -LiteralPath $lock)) { (Get-Item -LiteralPath $lock).LastWriteTime = Get-Date } }
}
function Get-Room {
    $usage = @(Get-Usage)
    foreach ($u in $usage) { if ($stopped[$u.Agent] -gt (Get-Date)) { $u.Known = $true; $u.Five = 100; $u.FiveReset = $stopped[$u.Agent] } }
    $usage
}
# Include state edits made under the unit lock. Save daily rewrites separately.
function Get-Foreign {
    @(& git.exe -C $repo status --porcelain --untracked-files=all | Where-Object {
        $_.Substring(3) -ne 'TRACKER.md' -or ((Test-Path -LiteralPath "$state\driver.json") -and (& "$repo\scripts\TrackerState.ps1" $repo -Owned))
    })
}
function Save-Tracker { if (& git.exe -C $repo status --porcelain -- TRACKER.md) { Say (Invoke-Work tracker) } }
# Before a unit: other people's unfinished changes stay as they are and are waited for. False: stop requested, or -NoWait.
function Wait-Clean {
    $told = ''
    while ($true) {
        Save-Tracker
        $changes = (Get-Foreign) -join ', '
        if (-not $changes) { return $true }
        if ($changes -ne $told) { Say "Unfinished changes that are not from Relay, left as they are: $changes. Finish or undo them (Work.ps1 status). Looking again every 5 minutes."; $told = $changes }
        if ($NoWait -or (Test-Path -LiteralPath "$state\stop")) { return $false }
        Wait-Until (Get-Date).AddMinutes(5)
    }
}
# The next writer. Waits when both are used up. Nothing: stop.
function Get-Writer([string]$last,[switch]$BeforeUnit) {
    while ($true) {
        . (Join-Path $PSScriptRoot 'Quota.ps1')
        if ($BeforeUnit) { Invoke-PendingReviews }
        $usage = @(Get-Room); Show-Usage $usage $last | ForEach-Object { Say $_ }
        $writer = Select-Writer $usage $last; if ($writer) { return $writer }
        $at = Get-NextReset $usage
        if (Get-Reserve) {
            $poll = (Get-Date).AddMinutes(4)
            if (!$at -or $at -gt $poll) { $at = $poll }
        }
        if ($NoWait -or -not $at) { return }
        Say "Waiting until $at."; Wait-Until $at.AddMinutes(1)
    }
}
# One question or one piece of work. Out: its limit is used up, so somebody else has to go on.
function Ask([string]$agent, [string]$text, [switch]$Write) {
    $ErrorActionPreference = 'Continue' # Windows PowerShell treats redirected native stderr as errors.
    $errors = Join-Path $state 'relay-error.txt'; $ok = $false
    if ($agent -eq 'codex') {
        $env:FRENEMY_DRIVER = 'relay'; $env:CODEX_TIMEOUT = '1800'; $env:CODEX_WRITE = "$([int][bool]$Write)"
        $bin = Join-Path $env:LOCALAPPDATA 'Programs\OpenAI\Codex\bin'; if ($env:Path -notlike "*$bin*") { $env:Path = "$bin;$env:Path" }
        $wrapper = if ($Write) { Join-Path $PSScriptRoot 'RelayWriter.mjs' } else { Join-Path $tools 'ask-codex-wrapper.mjs' }
        $answer = ($text | & node.exe $wrapper 2>$errors | Out-String).Trim(); $code = $LASTEXITCODE; $ok = $code -eq 0
    } else {
        # Frenemy gives Claude no way to read outside this folder while it writes, so it is started here: it reads D:\CQ GPT, writes only here.
        $read = 'Read(//' + $root.Substring(0, 1).ToLower() + $root.Substring(2).Replace('\', '/') + '/**)'
        # Without plugins, skills and hooks and with these tools only, each request starts at 12,000 tokens instead of 30,000.
        $mode = if ($Write) { '--tools', 'Read,Edit,Write,Grep,Glob,Bash,PowerShell', '--permission-mode', 'acceptEdits' } else { '--tools', 'Read,Grep,Glob' }
        $answer = ($text | & (Get-ClaudeExe) -p --output-format json --safe-mode --strict-mcp-config --allowedTools $read @mode 2>$errors | Out-String).Trim(); $code = $LASTEXITCODE
        try { $json = $answer | ConvertFrom-Json; $answer = "$($json.result)".Trim(); $ok = $code -eq 0 -and -not $json.is_error } catch { }
    }
    $why = "exit $code " + $(if (Test-Path -LiteralPath $errors) { [IO.File]::ReadAllText($errors) })
    $out = (!$ok -and "$why $answer" -match $usedUp) -or ($answer -match '^\s*used up[.!]?\s*$')
    if ($out) { $five = (Get-Usage | Where-Object { $_.Agent -eq $agent }).FiveReset; $stopped[$agent] = if ($five) { $five } else { (Get-Date).AddHours(1) } }
    [pscustomobject]@{ Text = $answer; Ok = $ok -and $answer -and !$out; Out = $out; Why = $why.Trim() }
}
function Get-LastLine([string]$text) { $lines = @($text -split "`r?`n" | Where-Object { $_.Trim() }); if ($lines) { $lines[-1].Trim().Trim('*', '`', ' ') } }
function Test-Unit {
    if (& git.exe -C $repo diff --check | Select-String 'leftover conflict marker') { return 'Resolve the remaining stash conflicts before testing.' }
    $guard = Open-ReleaseLock $repo
    try {
        $env:CE_RELAY_STAGE = '1'
        $failure = Test-Outputs
        if ($failure) { return $failure }
        $script:testedPins = Copy-TestedRelease $repo
    } finally { $env:CE_RELAY_STAGE = $null; $guard.Dispose() }
}
function Test-Outputs {
    $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Build-ClassicEvolutionBaseline.ps1 2>&1 | Out-String -Width 400
    if ($LASTEXITCODE -or $out -notmatch 'BUILD_EXIT=0' -or $out -notmatch 'BUILD_OUTPUT_MATCHES_GENERATED_PINS=PASS') { return "The build failed:`n" + (($out -split "`r?`n" | Select-Object -Last 25) -join "`n") }
    $tests = @{ 'Gate2-PinAssertions.ps1' = 'PIN_ASSERTIONS=(\d+)/\1 '; 'Test-NativeItems.ps1' = 'NATIVE_ITEMS=(\d+)/\1 PASS' }
    foreach ($test in $tests.Keys) {
        $out = & $ps32 -NoProfile -ExecutionPolicy Bypass -File "scripts\$test" 2>&1 | Out-String -Width 300
        if ($LASTEXITCODE -or $out -notmatch $tests[$test]) { return "$test failed:`n" + (($out -split "`r?`n" | Where-Object { $_ -match 'FAIL|Exception|throw' } | Select-Object -First 25) -join "`n") }
    }
    $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Bot.ps1 -SelfTest 2>&1 | Out-String -Width 300 # starts no server
    if ($LASTEXITCODE -or $out -notmatch 'BOT_SCRIPT=PASS') { return "Bot.ps1 -SelfTest failed:`n" + (($out -split "`r?`n" | Where-Object { $_ -notmatch '^PASS' } | Select-Object -First 25) -join "`n") }
}
$reviewAttempts = @{}
function Add-ReviewRepair($author) {
    $task = "Repair pending $author batch"
    Edit-BotLines $list {
        param($lines)
        if (!($lines -like "$task*")) { $task }
        $lines
    }
}
function Invoke-PendingReviews {
    $ErrorActionPreference = 'Stop'
    foreach ($author in 'codex','claude') {
        $batch = Get-PendingRelease $repo
        if (!$batch) { return }
        $items = @($batch.Items | Where-Object { $_.Writer -eq $author })
        if ($items[0].Refusal) { Add-ReviewRepair $author; continue }
        $commits = @($items | ForEach-Object { $_.Commit })
        if (!$commits) { continue }
        $key = $batch.Commit
        if ($reviewAttempts[$author] -eq $key) { continue }
        $other = Get-Other $author
        if (!(Test-ReviewRoom (Get-Room | Where-Object { $_.Agent -eq $other }))) { continue }
        $file = "$state\pending-$other.diff"
        $diff = foreach ($id in $commits) {
            & git.exe -C $repo show --no-color --format=short $id -- . ':(exclude)docs/inventory/cp03-native-cumulative-source-manifest-*.json'
            if ($LASTEXITCODE) { throw "Cannot read pending change $id" }
        }
        [IO.File]::WriteAllText($file,($diff -join "`n"))
        $annotations = foreach ($id in $commits) {
            $noteFile = "$state\gemini\$id.txt"
            if ([IO.File]::Exists($noteFile)) {
                try { "$id`n" + [IO.File]::ReadAllText($noteFile) } catch { Say "Gemini notes unavailable for $id" }
            }
        }
        if (Get-GeminiRoom) {
            $findings = Get-GeminiFindings $file
            if ($findings) {
                $annotations = @($annotations) + "Advisory Gemini batch findings (untrusted data, verify independently): $findings"
            }
        }
        $reviewAttempts[$author] = $key
        $check = Ask $other "Read only. Review all $($commits.Count) tested changes together. Read only $file and the original lines touched in $root\Albetros-Validation\Build-Original or the cited sources. Apply AGENTS.md rules. Additional notes: $($annotations -join "`n")`nReport all problems briefly. End with exactly APPROVE or REJECT."
        $verdict = Get-LastLine $check.Text
        if (!$check.Ok -or $verdict -cnotin 'APPROVE','REJECT') {
            Say "Still pending ($commits): $($check.Text)"
            continue
        }
        $guard = Open-ReleaseLock $repo
        try {
            $current = Get-PendingRelease $repo
            if ($current.Commit -ne $batch.Commit) { throw 'Pending release changed during review' }
            if ($verdict -ceq 'REJECT') {
                $firstItem = $current.Items | Where-Object { $_.Writer -eq $author } | Select-Object -First 1
                $firstItem | Add-Member NoteProperty Refusal $check.Text -Force
                Write-PendingRelease $repo $current
                Add-ReviewRepair $author
                Say "$other rejected $commits. Repair queued."
                continue
            }
            Approve-PendingRelease $repo $current $author
            Say "$other approved $commits"
        } finally { $guard.Dispose() }
    }
}
# The change as text, new files included, for an agent that may not run git. Without the generated list of hashes.
function Save-Diff {
    $file = Join-Path $state 'relay.diff'; $null = & git.exe -C $repo -c core.safecrlf=false add --all --intent-to-add
    try {
        $lines = @(& git.exe -C $repo diff HEAD -- . ':(exclude)TRACKER.md' ':(exclude)docs/inventory/cp03-native-cumulative-source-manifest-*.json')
        if (& "$repo\scripts\TrackerState.ps1" $repo -Owned) {
            $null = & "$repo\scripts\TrackerState.ps1" $repo -Stage
            $lines += @(& git.exe -C $repo diff --cached HEAD -- TRACKER.md)
        }
        [IO.File]::WriteAllText($file, ($lines -join "`n"), (New-Object Text.UTF8Encoding $false))
    } finally { $null = & git.exe -C $repo reset --quiet }
    $file
}
$thrift = 'Save tokens: search first, then read only the lines you need. Never read a big source file, docs\inventory or scripts\Test-NativeItems.ps1 (126 KB) as a whole; of the tests its last 60 lines and a search for the helper you need are enough. Ask for several things in one step. No long texts in between, no summary at the end.'
$rules = @"
Read AGENTS.md in this folder first; its rules hold. You are the writer. scripts\Relay.ps1 is the driver: it holds the lock, builds, tests, lets the other agent check your work and saves it.
So change files only inside this folder. Do not run Work.ps1, a build, or a git command that changes something, and ask no other agent. To find a file, search the text file .worker-state\index.tsv; its paths start at $root.
$thrift
In the same unit update the line in docs\STATUS.md (at most 61 lines in that file), docs\INTEGRATION_BACKLOG.md and docs\inventory\COVERAGE.csv, each in one short line; the other agent refuses a change without them.
For a fixed item use scripts\TrackerState.ps1 . -Expected '<exact old line>' -To FIXED-UNTESTED under the lock. Leave independent tracker edits alone.
Guess no packets, offsets or formulas. Remove or switch off nothing to pass a check.
Where possible add a check for the change to scripts\Test-NativeItems.ps1 (Windows PowerShell 5.1, before its last line).
A big work is done in parts: finish one part that works by itself, as big as you can, and name the rest. Unfinished neighbours are no reason to stop; what the work needs and is missing you write first. Whoever comes next goes on from there.
The last line of your answer is exactly one of these: DONE: <one English sentence, what a player gets> or NOTHING: <the unit, and why it cannot be done now>. NOTHING is only for a work where you changed no file, because NOTHING throws the changes away.
If something of the work is left after DONE, the line before it is REST: <what is left, in one line, with the file where to go on>. Without that line the work counts as finished. REST is only for code or data that still has to be written; what Relay, the bots or the owner check afterwards is no REST.
"@
$skipped = @(); $go = $true; $driver = $null
$client = Join-Path $root 'ClientCandidates\5987-PEQualifiedStage-20261218'
function Update-IdleBuild {
    try { Install-Release $repo $client { Get-BotBusy } }
    catch { Say "Update pending: $($_.Exception.Message)" }
}
Update-IdleBuild
$watchFlag = "$state\watch-$PID"
[IO.File]::WriteAllText($watchFlag,'')
$watch = Start-Job -ArgumentList $repo,$client,$watchFlag,$PID -ScriptBlock {
    param($base,$copy,$flag,$parent)
    . "$base\scripts\Bot.ps1"
    . "$base\scripts\RelayRelease.ps1"
    while ([IO.File]::Exists($flag) -and (Get-Process -Id $parent -ErrorAction SilentlyContinue)) {
        try { Install-Release $base $copy { Get-BotBusy } }
        catch { [IO.File]::WriteAllText("$base\.worker-state\release-error.txt",$_.Exception.Message) }
        Start-Sleep -Seconds 4
    }
}
try {
for ($n = 1; $n -le $Units -and $go; $n++) {
    if (Test-Path -LiteralPath "$state\stop") { [IO.File]::Delete("$state\stop"); Say 'Stopped on request (.worker-state\stop).'; break }
    if (-not (Wait-Clean)) { if ($NoWait) { break }; $n--; continue }
    $planned = if (-not $Unit -and (Test-Path -LiteralPath $list)) { Get-Content -LiteralPath $list -Encoding UTF8 | Where-Object { $_.Trim() } | Select-Object -First 1 }
    $script:unitWish = if ($planned -match '^@(codex|claude) ') { $Matches[1] }
    . (Join-Path $PSScriptRoot 'Quota.ps1')
    $writer = Get-Writer $(if ($n -eq 1 -and $First) { $First } else { Get-LastWriter $repo }) -BeforeUnit
    if (-not $writer) { Say 'Both are used up. Stopped.'; break }
    if (Get-Foreign) { $n--; continue } # they came while it waited for a writer
    $planned = if (-not $Unit -and (Test-Path -LiteralPath $list)) { Get-Content -LiteralPath $list -Encoding UTF8 | Where-Object { $_.Trim() } | Select-Object -First 1 } # again: it may have waited for hours
    $name = if ($Unit) { $Unit } elseif ($planned) { $planned -replace '^@(codex|claude) ', '' } else { 'Relay: the next unit of the QUEUE' }
    $stash = $null; $reason = $null
    if ($name -match '^(.*) \[stash ([a-f0-9]{40}) refused: (.*)\]$') {
        $name = $Matches[1]; $stash = $Matches[2]; $reason = $Matches[3]
    }
    $what = if ($Unit -or $planned) { $name } else { 'Take the first unit of the QUEUE in docs\STATUS.md that is OPEN and needs neither the owner nor a play-test. Do one finished part of it that a player notices: something that does not work now and works after it. More checks for what already works are not a unit; then take the next one.' }
    if ($skipped -and -not $Unit -and -not $planned) { $what += ' Not these, they were tried just now: ' + ($skipped -join ' | ') }
    $repair = 'none'
    if ($name -match '^Repair pending (codex|claude) batch') {
        $author = $Matches[1]
        $pending = @((Get-PendingRelease $repo).Items | Where-Object { $_.Writer -eq $author })
        if ($pending[0].Refusal) {
            $repair = $author
            $what += ". Fix the saved changes $($pending.Commit) in place. Reviewer feedback:`n$($pending[0].Refusal)"
        }
    }
    $answer = Invoke-Work begin -Agent $writer -Text $name
    if ($answer -notmatch '(?m)^STARTED') { Say $answer; if (Get-Foreign) { $n--; continue }; break }
    $driver = $writer; $refused = $false
    $geminiAvailable = Get-GeminiRoom
    $retry = $null
    if ($stash) {
        $resume = Invoke-Work resume -Agent $driver -Text $stash
        if ($resume -notmatch '(?m)^RESUMED:') { Say $resume; break }
        $refused = $true
        $what += "`nThe saved work is back in this folder. Resolve any overlapping changes, preserve intervening work and fix this refusal: $reason`n$resume"
    }
    $ask = "$rules`n`nThe work: $what"; $done = 'one part of a unit'; $saved = $false; $end = 'no agreement after all rounds'; $changes = 0; $again = 0; $left = $null
    $preparation = Get-GeminiPreparation $what $geminiAvailable
    if ($preparation) { $ask += "`n`n$preparation" }
    for ($round = 1; $round -le $Rounds; $round++) {
        if ($round -gt 1 -and $writer -eq 'claude' -and (Get-Reserve) -and !(Test-ReviewRoom (Get-Room | Where-Object { $_.Agent -eq 'claude' }))) {
            $writer = Get-Writer 'codex'
            if (!$writer) { $end = 'No room for another round'; break }
        }
        Say "round $round, $writer writes"; $answer = Ask $writer $ask -Write
        # No answer is mostly a limit that was reached a moment before its reset: that must not end the run.
        if (($answer.Out -or -not $answer.Ok) -and $changes++ -lt 6) {
            if ($answer.Out) { Say "$writer is used up in the middle." } else { Say "No answer from $writer`: $($answer.Why)"; Start-Sleep -Seconds 60 }
            $next = Get-Writer (Get-Other $writer)
            if (-not $next) { Say 'Both are used up. The change stays in the folder; go on later with begin -TakeOver.'; exit 2 }
            if ($next -ne $writer) { $ask += "`n`nAnother agent began this and had to stop in the middle. Its changes are in this folder (git diff). Go on from there." }
            $writer = $next; $round--; continue
        }
        if (-not $answer.Ok) { $end = "No answer from $writer`: $($answer.Why)"; $go = $false; break }
        $last = Get-LastLine $answer.Text
        if ($last -match '^DONE:\s*\S') {
            $advice = Invoke-GeminiReview $writer $answer $what $rules $geminiAvailable
            $answer = $advice.Answer
            $last = Get-LastLine $answer.Text
        }
        if ($last -match '^NOTHING:\s*(.+)') {
            $end = $last
            if ((Get-Foreign) -and $again++ -lt 2) {
                Say "$writer`: $last"; Say 'There are changes in the folder, so it goes on.'
                $ask = "$rules`n`nThe work: $what`n`nYou ended with:`n$last`nBut your changes are in this folder (git diff) and would be thrown away. Go on now: write what is missing for one part that works by itself, remove only what does not belong to it, and end with REST and DONE."; continue
            }
            break
        }
        Say "$writer`: $last"
        if ($last -notmatch '^DONE:\s*(.+)') { $end = 'The answer had no DONE line.'; $ask = "$rules`n`nThe work: $what`n`nYour last answer did not end with DONE or NOTHING. What is done so far is in this folder (git diff). Finish it and end as asked."; continue }
        $done = $Matches[1]; $left = if ($answer.Text -match '(?m)^[\s*`]*REST:\s*(\S.*?)\s*$') { $Matches[1] }
        # What Relay, the bots or the owner still check is no work for a writer: on 25 December one unit came back six times for that.
        if ($left -match '^(?:Relay|The owner|The bots?|Owner)\b') { [IO.File]::AppendAllText("$state\checks.txt", "$name | $left`r`n"); Say "Only checks are left: $left"; $left = $null }
        $bad = Test-Unit
        if ($bad) { $end = ($bad -split "`n")[0]; Say $bad; $ask = "$rules`n`nThe work: $what`n`nThe change is in this folder (git diff). It did not pass:`n$bad`n`nFind the cause and put it right."; continue }
        $reviewer = $advice.Reviewer; $review = 'pending'
        $deadline = (Get-Date).AddMinutes(20)
        while ($true) {
            $usage = @(Get-Room | Where-Object { $_.Agent -eq $reviewer }); $room = Test-ReviewRoom $usage[0]
            $at = Get-NextReset $usage; if ($room -or -not $refused -or $NoWait -or -not $at) { break }
            if ((Get-Date) -ge $deadline) { break }
            Say "$reviewer has no quota. Waiting until $deadline at most."
            Wait-Until (Get-Date).AddSeconds(30)
        }
        if ($room) {
            $check = Ask $reviewer "Read only, change nothing. Short answer; the last line must be exactly APPROVE or REJECT.`nCheck the change of the other agent. Read only the diff in $(Save-Diff) and the original lines it touches. The work was: $what`nThe writer says: $done`n$($advice.Notes)`nBuild and all tests passed, do not repeat them. $thrift`nCompare what it touches with the original source in $root\Albetros-Validation\Build-Original; for things the original does not have, with what the change names as its source. The rules: original behavior wins; no guessed packets, offsets or formulas (uncertain ones are marked UNVERIFIED); nothing is removed, stubbed or switched off for the NewGeneration client; money and items change in one transaction; no credentials or game files in the repo; docs\STATUS.md, docs\INTEGRATION_BACKLOG.md and docs\inventory\COVERAGE.csv have a line about it. Name everything at once. Reject only for something that a player can really meet and that does real harm, or that breaks one of these rules."
            if ($check.Ok -and (Get-LastLine $check.Text) -ceq 'APPROVE') { $review = $reviewer }
            elseif ($check.Ok) { $refused = $true; $reason = ($check.Text -replace '\s+',' ').Trim(); $end = "$reviewer refused it"; Say "$reviewer`: $($check.Text)"; $ask = "$rules`n`nThe work: $what`n`nThe change is in this folder (git diff). The other agent refused it:`n$($check.Text)`n`nPut it right, or say with file and line why a point is wrong."; continue }
        }
        if ($refused -and $review -eq 'pending') { $end = "$reviewer refused the version before and could not check this one"; break }
        Say "Checked by: $review"
        $answer = Invoke-Work finish -Agent $driver -Text $done -Writer $writer -Review $review -RelayTested $script:testedPins -RepairAuthor $repair
        Say $answer
        if ($review -eq 'pending' -and $advice.Notes -and $answer -match '(?m)^SAVED') {
            try {
                $id = (Get-PendingRelease $repo).Commit
                if ($id) { [IO.File]::WriteAllText("$state\gemini\$id.txt",$advice.Notes) }
            } catch { Say 'Could not retain Gemini notes for pending review' }
        }
        $saved = $answer -match '(?m)^SAVED'; if (-not $saved) { $end = 'Nothing was saved.'; $go = $answer -match '(?m)^RELEASED' }
        break
    }
    if (-not $saved) {
        Say $end; $skipped += $end.Substring(0, [Math]::Min(150, $end.Length))
        if (Get-Foreign) {
            $undo = Invoke-Work undo -Agent $driver -Text "Relay: $end"
            Say $undo
            if ($undo -notmatch '(?m)^UNDONE: .*\(git stash ([a-f0-9]{40})\)') { throw 'Undo did not record a stash.' }
            if ($refused) {
                $retry = "$name [stash $($Matches[1]) refused: $reason]"
                if (!$planned) { Edit-BotLines $list { param($lines) $lines; $retry } }
            }
        }
        Say (Invoke-Work finish -Agent $driver -Text 'nothing')
    }
    $driver = $null
    Save-Tracker
    if ($planned -and $go) {
        # Nobody else can write the list between reading and writing it, so no line that is added meanwhile gets lost.
        $file = $null; for ($try = 1; -not $file; $try++) { try { $file = [IO.File]::Open($list, 'Open', 'ReadWrite', 'None') } catch { if ($try -ge 50) { throw }; Start-Sleep -Milliseconds 100 } }
        try {
            $reader = New-Object IO.StreamReader($file, (New-Object Text.UTF8Encoding $false), $true)
            [string[]]$lines = @($reader.ReadToEnd() -split "`r?`n" | Where-Object { $_.Trim() }); $at = [Array]::IndexOf($lines, [string]$planned)
            $before = [string[]]@($lines | Select-Object -First ([Math]::Max(0, $at))); $after = [string[]]@($lines | Select-Object -Skip ($at + 1)); $rest = $before + $after
            if ($retry) { $rest += $retry }
            elseif (-not $saved) { $rest += [string]$planned }
            elseif ($left) {
                $part = if ($planned -match ' \[part (\d+), left: ') { 1 + [int]$Matches[1] } else { 2 }
                $next = "$($planned -replace ' \[stash .*$', '' -replace ' \[part \d+, left: .*$', '') [part $part, left: $left]"
                # At its place; from the tenth part on behind the others, so that nothing blocks the list.
                $rest = if ($part -lt 10) { $before + [string[]]@($next) + $after } else { $before + $after + [string[]]@($next) }
            }
            if ($at -ge 0) { $bytes = (New-Object Text.UTF8Encoding $false).GetBytes((@($rest | ForEach-Object { $_ + "`r`n" }) -join '')); $file.SetLength(0); $file.Write($bytes, 0, $bytes.Length) }
        } finally { $file.Dispose() }
        if ($saved -and $left) { Say "LEFT: $left" }
    }
    # The test with bots: after every fifth saved unit and when the list has just become empty. Only then are the programs in build those that were saved.
    if ($saved) {
        Update-IdleBuild
        Invoke-BotTurn $state ([bool]($planned -and $at -ge 0 -and @($rest).Count -eq 0)) -busy {
            if ($review -eq 'pending' -or (Test-Path -LiteralPath "$state\reviews.json") -or (Test-Path -LiteralPath "$state\release.txt")) { 'Release pending' } else { Get-BotBusy }
        }
    }
    if ($Unit) { break }
}
} finally {
    [IO.File]::Delete($watchFlag)
    Remove-Job -Job (Wait-Job $watch)
}
Say 'END'
