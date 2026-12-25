<#
The test with bots, started by itself (BOT7). Relay.ps1 loads this file and calls Invoke-BotTurn after every saved unit.
  Bot.ps1             one test now, with the programs of the last build; new failures go to the top of .worker-state\units.txt
  Bot.ps1 -SelfTest   checks this file with made-up results in a folder of its own; starts no server
Files in .worker-state: bot-turn.txt (units saved since the last test), bot-known.txt (steps that failed and did not pass since),
bot-result.txt (written by the server program), bot-fail-<time>.txt (a copy of a result with new failures).
#>
param([switch]$SelfTest)
$botEvery = 5         # saved units between two tests
$botMinutes = 30      # the test ends itself after 20 minutes and then locks its accounts
$botUtf8 = New-Object Text.UTF8Encoding $false

# Programs that the owner may have open. The test is never started beside them.
function Get-BotBusy {
    @(Get-Process | Where-Object { $_.ProcessName -match '^(Conquer|ClassicEvolution\..+|Albetros\.(Game|Login))$' } | ForEach-Object ProcessName | Sort-Object -Unique)
}
function Get-BotLines([string]$path) { if (Test-Path -LiteralPath $path) { [IO.File]::ReadAllLines($path) | Where-Object { $_.Trim() } } }

# Reads the lines, lets $change make new ones of them and writes them, while nobody else can write the file.
function Edit-BotLines([string]$path, [scriptblock]$change) {
    $file = $null
    for ($try = 1; -not $file; $try++) { try { $file = [IO.File]::Open($path, 'OpenOrCreate', 'ReadWrite', 'None') } catch { if ($try -ge 50) { throw }; Start-Sleep -Milliseconds 100 } }
    try {
        $reader = New-Object IO.StreamReader($file, $botUtf8, $true)
        $old = @($reader.ReadToEnd() -split "`r?`n" | Where-Object { $_.Trim() })
        $new = @(& $change $old)
        $bytes = $botUtf8.GetBytes((@($new | ForEach-Object { $_ + "`r`n" }) -join ''))
        $file.SetLength(0); $file.Write($bytes, 0, $bytes.Length)
    } finally { $file.Dispose() }
}

# The result file of the server program: "PASS step" or "FAIL step", what came in lines with four spaces, "BOT_TEST ..." at the end.
# The text after FAIL is the step; a list with round and number (BOT3) has them in it.
function Read-BotResult([string]$path) {
    $steps = @(); $step = $null; $end = $null
    foreach ($line in [IO.File]::ReadAllLines($path)) {
        if ($line -cmatch '^(PASS|FAIL) (.+)$') { $step = [pscustomobject]@{ Good = $Matches[1] -ceq 'PASS'; Name = $Matches[2].Trim(); Came = @() }; $steps += $step }
        elseif ($line -cmatch '^BOT_TEST (PASS|FAIL) \d+/\d+') { $end = $line; $step = $null }
        elseif ($step -and $line -match '^    (.*\S)') { $step.Came += $Matches[1] }
        else { $step = $null }
    }
    if (-not $end) { $steps += [pscustomobject]@{ Good = $false; Name = 'the test did not end'; Came = @('no line BOT_TEST at the end of the result') } }
    # Not a failure of the game: something was open, the database could not be reached, or the owner stopped it.
    $not = $steps | Where-Object { -not $_.Good -and ($_.Name -ceq 'stopped by the owner' -or ($_.Name -ceq 'the test broke off' -and
        "$($_.Came)" -match 'then start the test again|^Target ports busy|^MySQL refused the password|^MySQL error 1042$')) } | Select-Object -First 1
    [pscustomobject]@{ End = $end; Steps = $steps; NotRun = if ($not) { "$($not.Name) $($not.Came)".Trim() } }
}
# The bot itself is wrong: it did not know or could not do its own line, or found nothing to do.
function Test-BotMistake($step) {
    $step.Name -cin 'the test broke off', 'no answer in time', 'the test did not end' -or @($step.Came | Where-Object { $_ -cmatch '^(FAILED|UNKNOWN) |^nothing to try$' }).Count -gt 0
}
# New failures go to the top of units.txt, the mistakes of the bot first. A known one is not written again until its step has passed.
function Save-BotFailures([string]$folder, $result) {
    $failed = @($result.Steps | Where-Object { -not $_.Good } | Group-Object Name -CaseSensitive | ForEach-Object { $_.Group[0] })
    $bad = @($failed | ForEach-Object Name)
    $passed = @($result.Steps | Where-Object { $_.Good -and $bad -cnotcontains $_.Name } | ForEach-Object Name)
    $knownFile = Join-Path $folder 'bot-known.txt'; $known = @(Get-BotLines $knownFile)
    $new = @($failed | Where-Object { $known -cnotcontains $_.Name })
    $copy = "bot-fail-$(Get-Date -Format 'yyyyMMdd-HHmmss').txt"
    if ($new) { Copy-Item -LiteralPath (Join-Path $folder 'bot-result.txt') -Destination (Join-Path $folder $copy) }
    $lines = @(@($new | Where-Object { Test-BotMistake $_ }) + @($new | Where-Object { -not (Test-BotMistake $_) }) | ForEach-Object {
        # Relay gives a meaning to "[part 2, left: ...", so no square brackets from the game.
        $came = (@($_.Came) -join ' / ') -replace '[\x00-\x1f]', ' ' -replace '\[', '(' -replace '\]', ')'
        if ($came.Length -gt 200) { $came = '...' + $came.Substring($came.Length - 200) }
        if (-not $came) { $came = 'no more was said' }
        "BOT FAIL $($_.Name): $came. The whole test is in .worker-state\$copy. Find out first whether the bot or the server is wrong; a mistake of the bot is put right first, and never by expecting less. Rules in the first lines of .worker-state\bot-task.txt"
    })
    # A line whose step passes now has nothing left to do; one that an agent began (with "[part") stays.
    Edit-BotLines (Join-Path $folder 'units.txt') { param($old)
        $lines
        foreach ($line in $old) {
            $over = $line -notmatch ' \[part \d+, left: ' -and @($passed | Where-Object { $line.StartsWith("BOT FAIL ${_}: ", 'Ordinal') }).Count -gt 0
            if (-not $over) { $line }
        }
    }
    # After the list: if that fails, the failures are still new the next time.
    Edit-BotLines $knownFile { param($old) @($old | Where-Object { $passed -cnotcontains $_ }) + @($new | ForEach-Object Name) }
    [pscustomobject]@{ New = $new.Count; Known = $failed.Count - $new.Count }
}
# Starts the server program without a window. Out: 'ended' or 'running' (it is not killed: it still has to lock its accounts).
function Start-BotTest([string]$folder) {
    $native = Join-Path (Split-Path -Parent $folder) 'build\ClassicEvolution.Native'
    $process = Start-Process -FilePath (Join-Path $native 'ClassicEvolution.Server.exe') -ArgumentList '--bot-test' -WorkingDirectory $native -WindowStyle Hidden -PassThru -ErrorAction Stop
    if ($process.WaitForExit($botMinutes * 60000)) { 'ended' } else { 'running' }
}
function Get-P1Steps {
    'P1 both living bots saved at 1616'
    'P1 every saved place resolves'
    'P1 saved place of 12345'
    foreach ($bot in 'testbot1','testbot2') {
        foreach ($label in 'waiting room login','one correct notice','save recovery','reconnect','saved landing','no repeated notice') {
            "P1 $label $bot"
        }
    }
    'P1 waiting room from Phoenix Castle'
    'P1 waiting room portal to Phoenix Castle'
    'P1 waiting room without event origin'
    'P1 waiting room portal to Twin City'
    279..281 | ForEach-Object { "P1 approach $_" }
    'P1 unlisted portal retraces three steps'
    'P1 unlisted portal location'
    'P1 event origin in Phoenix Castle'
    'P1 snapshot before invitation'
    'P1 enter via event NPC 8589'
    'P1 portal to exact event origin'
    'P1 return after event check'
}

function Get-P1Report($result) {
    $required = @(Get-P1Steps)
    $names = @($result.Steps | ForEach-Object { $_.Name })
    $missing = @($required | Where-Object { $_ -cnotin $names })
    $failed = @($result.Steps | Where-Object { !$_.Good -and $_.Name -clike 'P1 *' } | ForEach-Object { $_.Name })
    if ($failed) { return "P1 FAIL ($($failed -join ', ')), missing $($missing.Count)" }
    if (!$result.End -or $missing) { return "P1 INCOMPLETE missing $($missing.Count) ($($missing -join ', '))" }
    "P1 PASS $($required.Count)/$($required.Count)"
}

# One test. Out: whether it ran.
function Invoke-BotTest([string]$folder, [scriptblock]$start = { param($at) Start-BotTest $at }, [scriptblock]$busy = { Get-BotBusy }) {
    $open = @(& $busy)
    if ($open) { Say "The test with bots waits for the next saved unit: $($open -join ', ') is open."; return $false }
    $file = Join-Path $folder 'bot-result.txt'
    $before = if (Test-Path -LiteralPath $file) { (Get-Item -LiteralPath $file).LastWriteTimeUtc } else { [DateTime]::MinValue }
    Say 'The test with bots runs.'
    if ((& $start $folder) -ceq 'running') { Say "The test with bots did not end in $botMinutes minutes and still runs. Close ClassicEvolution.Server by hand; the next build waits for it."; return $false }
    if (-not (Test-Path -LiteralPath $file) -or (Get-Item -LiteralPath $file).LastWriteTimeUtc -le $before) { Say 'The test with bots did not start: no new bot-result.txt. The log of the server program says why.'; return $false }
    $result = Read-BotResult $file
    if ($result.NotRun) { Say "The test with bots could not run: $($result.NotRun)"; return $false }
    Say (Get-P1Report $result)
    $count = Save-BotFailures $folder $result
    Say "$(if ($result.End) { $result.End } else { 'BOT_TEST broke off' }), new failures: $($count.New), known ones: $($count.Known)"
    $true
}
# After a saved unit, when the programs in build are those of that unit. A test that could not run is tried again after the next one.
function Invoke-BotTurn([string]$folder, [bool]$listEnd, [scriptblock]$start = { param($at) Start-BotTest $at }, [scriptblock]$busy = { Get-BotBusy }) {
    try {
        $file = Join-Path $folder 'bot-turn.txt'; $turn = 0
        $null = [int]::TryParse("$(Get-BotLines $file | Select-Object -First 1)", [ref]$turn); $turn++
        if ($listEnd -and $turn -lt $botEvery) { $turn = $botEvery }
        [IO.File]::WriteAllText($file, "$turn")
        if ($turn -ge $botEvery -and (Invoke-BotTest $folder $start $busy)) { [IO.File]::WriteAllText($file, '0') }
    } catch { Say "The test with bots: $($_.Exception.Message)" } # it never stops the work of the agents
}

function Test-BotScript {
    $script:said = @(); $script:bad = 0; $script:runs = 0
    function Say([string]$text) { $script:said += $text }
    function Check([string]$what, [bool]$good) { if (-not $good) { $script:bad++ }; Write-Host "$(if ($good) { 'PASS' } else { 'FAIL' }) $what" }
    $at = Join-Path ([IO.Path]::GetTempPath()) ('bot-' + [Guid]::NewGuid().ToString('N')); $null = New-Item -ItemType Directory -Path $at
    try {
        $sample = Join-Path $at 'p1.txt'
        $rows = @(Get-P1Steps | ForEach-Object { "PASS $_" })
        [IO.File]::WriteAllLines($sample, [string[]]($rows + 'BOT_TEST PASS 29/29'))
        Check 'P1 complete' ((Get-P1Report (Read-BotResult $sample)) -ceq 'P1 PASS 29/29')
        [IO.File]::WriteAllLines($sample, [string[]](($rows -cne 'PASS P1 reconnect testbot2') + 'BOT_TEST PASS 28/28'))
        Check 'P1 needs both reconnects even on a green run' ((Get-P1Report (Read-BotResult $sample)) -clike 'P1 INCOMPLETE*reconnect testbot2*')
        [IO.File]::WriteAllLines($sample, [string[]]($rows + 'FAIL P1 portal to exact event origin' + 'BOT_TEST FAIL 29/30'))
        Check 'P1 cannot hide a failed portal behind a pass' ((Get-P1Report (Read-BotResult $sample)) -clike 'P1 FAIL*portal*')
        $units = Join-Path $at 'units.txt'; $script:text = ''
        $free = { }; $run = { param($folder) $script:runs++; Start-Sleep -Milliseconds 30; [IO.File]::WriteAllText((Join-Path $folder 'bot-result.txt'), $script:text); 'ended' }
        [IO.File]::WriteAllText($units, "A1: first`r`n@codex A2: second`r`n")
        $script:text = "Test with bots, now`r`nPASS login`r`n    state x`r`nBOT_TEST PASS 1/1`r`n"
        1..4 | ForEach-Object { Invoke-BotTurn $at $false $run $free }
        Check 'four saved units start nothing' ($script:runs -eq 0)
        Invoke-BotTurn $at $false $run { 'Conquer' }
        Check 'an open game: the fifth waits and says so' ($script:runs -eq 0 -and $script:said[-1] -match 'Conquer is open')
        Invoke-BotTurn $at $false $run $free
        Check 'it is made up for after the next unit' ($script:runs -eq 1 -and [IO.File]::ReadAllText((Join-Path $at 'bot-turn.txt')) -eq '0')
        Check 'without a failure the list stays' ((Get-BotLines $units) -join '|' -ceq 'A1: first|@codex A2: second')
        $script:text = "Test with bots, now`r`nPASS login`r`nFAIL 3.2 jump`r`n    > jump 1 2`r`n    state [part 2, left: x]`r`nFAIL 3.1 use`r`n    UNKNOWN use`r`nBOT_TEST FAIL 1/3`r`n"
        Invoke-BotTurn $at $true $run $free; $lines = @(Get-BotLines $units)
        Check 'the end of the list starts it' ($script:runs -eq 2)
        Check 'the mistake of the bot is first, then the server, then the old lines' ($lines.Count -eq 4 -and $lines[0].StartsWith('BOT FAIL 3.1 use: UNKNOWN use. ') -and $lines[1].StartsWith('BOT FAIL 3.2 jump: > jump 1 2 / state (part 2, left: x). ') -and $lines[2] -ceq 'A1: first')
        Check 'the result is kept' (@(Get-ChildItem -LiteralPath $at -Filter 'bot-fail-*.txt').Count -eq 1)
        [IO.File]::WriteAllText($units, "$($lines[1])`r`n") # the other one was worked on and left the list
        Invoke-BotTurn $at $true $run $free
        Check 'the same failures are not written twice' (@(Get-BotLines $units).Count -eq 1 -and $script:said[-1] -match 'new failures: 0, known ones: 2')
        $script:text = "PASS 3.2 jump`r`nFAIL the test broke off`r`n    Conquer is open. Close it, then start the test again.`r`nBOT_TEST FAIL 1/2`r`n"
        Invoke-BotTurn $at $true $run $free
        Check 'a test that could not run changes nothing' (@(Get-BotLines $units).Count -eq 1 -and [IO.File]::ReadAllText((Join-Path $at 'bot-turn.txt')) -eq '5')
        $script:text = "PASS 3.2 jump`r`nFAIL 3.1 use`r`n    UNKNOWN use`r`nBOT_TEST FAIL 1/2`r`n"
        Invoke-BotTurn $at $false $run $free
        Check 'a step that passes leaves the list and is forgotten' (@(Get-BotLines $units).Count -eq 0 -and (Get-BotLines (Join-Path $at 'bot-known.txt')) -ceq '3.1 use')
        $script:text = "PASS 3.1 use`r`nFAIL 3.2 jump`r`n"
        Invoke-BotTurn $at $true $run $free; $lines = @(Get-BotLines $units)
        Check 'a step that fails again is new, and so is a result without an end' ($lines.Count -eq 2 -and $lines[0].StartsWith('BOT FAIL the test did not end: ') -and $lines[1].StartsWith('BOT FAIL 3.2 jump: no more was said. '))
        Invoke-BotTurn $at $true { 'ended' } $free
        Check 'an old result is not read again' ($script:said[-1] -match 'did not start')
        Invoke-BotTurn $at $true { 'running' } $free
        Check 'a test that hangs is reported' ($script:said[-1] -match 'still runs')
        Invoke-BotTurn $at $true { throw 'no such file' } $free
        Check 'an error does not stop Relay' ($script:said[-1] -match 'no such file')
    } finally { Remove-Item -LiteralPath $at -Recurse -Force }
    Write-Host "BOT_SCRIPT=$(if ($script:bad) { "FAIL $script:bad" } else { 'PASS' })"
    $script:bad
}

if ($MyInvocation.InvocationName -ne '.') {
    if ($SelfTest) { exit [int]((Test-BotScript) -ne 0) }
    function Say([string]$text) { Write-Host "$(Get-Date -Format 'HH:mm:ss') $text" }
    $here = Join-Path (Split-Path -Parent $PSScriptRoot) '.worker-state'; $null = New-Item -ItemType Directory -Force -Path $here
    if (Invoke-BotTest $here) { [IO.File]::WriteAllText((Join-Path $here 'bot-turn.txt'), '0') } else { exit 1 }
}
