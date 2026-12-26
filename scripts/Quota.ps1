<#
How much of its 5 hours and of its week each agent has used, and who writes the next unit. Costs nothing: Claude Code answers /usage
itself, Codex writes the numbers into its own session files. dot-source it for the functions, or run it to see the table.
The owner's rule of 2026-12-23: one agent works until its 5 hours are nearly used, then the other one; when that one is nearly used too,
the first uses up what is left, then the other.
#>
$near = 85; $empty = 100 # percent

function New-Usage([string]$agent, $five, $fiveReset, $week, $weekReset, [string]$note) {
    $now = Get-Date
    if ($fiveReset -and $fiveReset -le $now) { $five = 0; $fiveReset = $null } # the window is over, a new one has not begun
    if ($weekReset -and $weekReset -le $now) { $week = 0; $weekReset = $null }
    [pscustomobject]@{ Agent = $agent; Known = $null -ne $week; Five = [double]$five; FiveReset = $fiveReset; Week = [double]$week; WeekReset = $weekReset; Note = $note }
}
function ConvertFrom-ClaudeUsage([string]$text) {
    $read = { param($pattern)
        $m = [regex]::Match($text, $pattern + '[^\r\n]*?(\d+)% used(?:[^\r\n]*?resets ([A-Z][a-z]{2} \d+, \d+(?::\d+)?[ap]m))?'); if (-not $m.Success) { return @($null, $null) }
        $at = $null
        if ($m.Groups[2].Success) {
            $at = [DateTime]::ParseExact($m.Groups[2].Value, [string[]]('MMM d, h:mmtt', 'MMM d, htt'), [Globalization.CultureInfo]::InvariantCulture, 'None')
            if ($at -lt (Get-Date).AddMonths(-6)) { $at = $at.AddYears(1) }
        }
        @([double]$m.Groups[1].Value, $at) }
    $five = & $read 'Current session:'; $week = & $read 'Current week \(all models\):'
    New-Usage 'claude' $five[0] $five[1] $week[0] $week[1] $(if ($null -eq $week[0]) { 'Claude Code did not say how much is used.' })
}
function Get-ClaudeExe {
    $exe = Join-Path $env:USERPROFILE '.local\bin\claude.exe'
    if (Test-Path -LiteralPath $exe) { $exe } else { (Get-Command claude.exe -ErrorAction SilentlyContinue).Source }
}
function Get-ClaudeUsage {
    $exe = Get-ClaudeExe; if (-not $exe) { return New-Usage 'claude' $null $null $null $null 'Claude Code is not on this PC.' }
    $job = Start-Job -ArgumentList $exe, $env:TEMP { param($exe, $folder) Set-Location -LiteralPath $folder; '' | & $exe -p '/usage' 2>&1 | Out-String }
    $null = Wait-Job $job -Timeout 60; $text = Receive-Job $job | Out-String; Remove-Job $job -Force
    ConvertFrom-ClaudeUsage $text
}
function ConvertFrom-CodexUsage([string]$line) {
    $part = { param($name) $m = [regex]::Match($line, '"' + $name + '":\{"used_percent":([\d.]+),"window_minutes":\d+,"resets_at":(\d+)')
        if ($m.Success) { @([double]::Parse($m.Groups[1].Value, [Globalization.CultureInfo]::InvariantCulture), [DateTimeOffset]::FromUnixTimeSeconds([long]$m.Groups[2].Value).LocalDateTime) } else { @($null, $null) } }
    $five = & $part 'primary'; $week = & $part 'secondary'
    New-Usage 'codex' $five[0] $five[1] $week[0] $week[1] $(if ($null -eq $week[0]) { 'Codex has not written its usage yet.' })
}
function Get-CodexUsage {
    $files = Get-ChildItem -LiteralPath (Join-Path $env:USERPROFILE '.codex\sessions') -Recurse -Filter 'rollout-*.jsonl' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 8
    foreach ($file in $files) {
        $hit = Select-String -LiteralPath $file.FullName -Pattern '"rate_limits":\{"limit_id":"codex".*' | Select-Object -Last 1
        if ($hit) { return ConvertFrom-CodexUsage $hit.Line.Substring($hit.Line.LastIndexOf('"rate_limits"')) }
    }
    ConvertFrom-CodexUsage ''
}
function Get-Usage { @((Get-ClaudeUsage), (Get-CodexUsage)) }

# The owner's wish: the first line of .worker-state\prefer.txt, codex or claude. No file: no wish.
# A line of units.txt may name its writer (Relay sets $unitWish).
function Get-Wish { if ($script:unitWish) { return $script:unitWish }; $file = Join-Path (Split-Path -Parent $PSScriptRoot) '.worker-state\prefer.txt'; if (Test-Path -LiteralPath $file) { "$(Get-Content -LiteralPath $file | Select-Object -First 1)".Trim() } }
# The writer of the next unit, or nothing when both are used up. $last wrote the last one.
function Get-Reserve($file = (Join-Path (Split-Path -Parent $PSScriptRoot) '.worker-state\reserve.txt')) {
    if (!(Test-Path -LiteralPath $file)) { return }
    if ((Get-Content -LiteralPath $file -TotalCount 1 -ErrorAction Stop) -match '^\s*claude\s+(\d{1,3})\s+(\d{1,3})(?:\s+(\d{1,3}))?\s*$') {
        $write = if ($Matches.ContainsKey(3)) { [Math]::Min(100,[int]$Matches[3]) } else { 100 }
        return @{ Five = [Math]::Min(100,[int]$Matches[1]); Week = [Math]::Min(100,[int]$Matches[2]); Write = $write }
    }
    throw 'Expected claude <session percent> <week percent> [<write percent>] in reserve.txt'
}
function Test-ReviewRoom($u, $reserve = (Get-Reserve)) {
    if (!$u.Known) { return $false }
    if ($reserve -and $u.Agent -eq 'claude') { return ($u.Five -lt $reserve.Five -and $u.Week -lt $reserve.Week) }
    return ($u.Five -lt $empty -and $u.Week -lt $empty)
}
function Test-ClaudeRound($u, $reserve) {
    return ((Test-ReviewRoom $u $reserve) -and $u.Five -lt $reserve.Write)
}
function Select-Writer($usage, [string]$last, $reserve = (Get-Reserve)) {
    if ($reserve) {
        foreach ($u in $usage) { if ($u.Agent -eq 'codex' -and (Test-ReviewRoom $u $reserve)) { return 'codex' } }
        foreach ($u in $usage) {
            if ($u.Agent -eq 'claude' -and (Test-ClaudeRound $u $reserve) -and $u.Five + 10 -le $reserve.Five) { return 'claude' }
        }
        return
    }
    $can = @($usage | Where-Object { $_.Known -and $_.Week -lt $empty })
    $fresh = @($can | Where-Object { $_.Five -lt $near })
    $wish = Get-Wish; if ($wish -and $fresh.Agent -contains $wish) { return $wish }
    # A week that ends within a day with something left goes first: what is left then is lost.
    $ending = @($fresh | Where-Object { $_.WeekReset -and $_.WeekReset -lt (Get-Date).AddDays(1) -and $_.Week -lt 95 } | Sort-Object WeekReset)
    if ($ending) { return $ending[0].Agent }
    if ($fresh) { if ($fresh.Agent -contains $last) { return $last }; return ($fresh | Sort-Object Five | Select-Object -First 1).Agent }
    # Both are nearly used: first the one that opened its 5 hours first, because its rest is lost first.
    ($can | Where-Object { $_.Five -lt $empty } | Sort-Object FiveReset | Select-Object -First 1).Agent
}
function Get-NextReset($usage, $reserve = (Get-Reserve), [switch]$ForReview) {
    if ($reserve) {
        $times = foreach ($u in $usage) {
            $week = $empty; $five = $empty
            if ($u.Agent -eq 'claude') {
                $week = $reserve.Week; $five = $reserve.Five
                if (!$ForReview) {
                    if (!$reserve.Write -or $five -lt 10 -or !$week) { continue }
                    if ($u.Five + 10 -gt $five -or $u.Five -ge $reserve.Write) { $five = 0 }
                }
            }
            # Both windows must have room before this agent can start.
            $at = $null
            if ($u.Week -ge $week) { $at = $u.WeekReset }
            if ($u.Five -ge $five -and $u.FiveReset -gt $at) { $at = $u.FiveReset }
            $at
        }
        return ($times | Where-Object { $_ } | Sort-Object | Select-Object -First 1)
    }
    $usage | ForEach-Object { if ($_.Week -ge $empty) { $_.WeekReset } elseif ($_.Five -ge $empty) { $_.FiveReset } } | Where-Object { $_ } | Sort-Object | Select-Object -First 1
}
function Get-LastWriter([string]$repo) {
    $text = (& git.exe -C $repo log -12 --format=%B) -join "`n"; $m = [regex]::Match($text, 'write=(codex|claude)'); if ($m.Success) { $m.Groups[1].Value }
}
function Show-Usage($usage, [string]$last, $reserve = (Get-Reserve)) {
    foreach ($u in $usage) {
        if ($u.Known) { '{0,-7} 5 hours {1,3:0}%{2,-14}  week {3,3:0}%{4}' -f $u.Agent, $u.Five, $(if ($u.FiveReset) { ' until ' + $u.FiveReset.ToString('HH:mm') }), $u.Week, $(if ($u.WeekReset) { ' until ' + $u.WeekReset.ToString('dd.MM HH:mm') }) }
        else { '{0,-7} {1}' -f $u.Agent, $u.Note }
    }
    $next = Select-Writer $usage $last $reserve
    if ($next) { "NEXT WRITER: $next$(if ($last) { " (the last unit was written by $last)" })" } else { "NOBODY has room now. The next one opens at $(Get-NextReset $usage $reserve)." }
}
if ($MyInvocation.InvocationName -ne '.') { Show-Usage (Get-Usage) (Get-LastWriter (Split-Path -Parent $PSScriptRoot)) }
