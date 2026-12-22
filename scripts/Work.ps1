<#
The one way to change this project. Codex, Claude and Gemini all use it, in this folder, on the owner's PC.

  Work.ps1 status
  Work.ps1 begin  -Agent codex -Text "what will change"
  Work.ps1 finish -Agent codex -Text "what changed" -Review claude [-Writer gemini]
  Work.ps1 undo   -Agent codex -Text "why it failed"
  Work.ps1 find   -Text "part of a file name or path"
  Work.ps1 index

begin   takes the lock, so only one agent changes files at a time.
finish  builds, commits and uploads. A failed build commits nothing.
undo    puts the last good version back; the failed change is kept in git stash.
#>
param(
    [Parameter(Position = 0)][ValidateSet('status', 'begin', 'finish', 'undo', 'find', 'index')][string]$Action = 'status',
    [ValidateSet('codex', 'claude', 'gemini')][string]$Agent,
    [string]$Text,
    [ValidateSet('codex', 'claude', 'gemini', 'pending')][string]$Review,
    [ValidateSet('codex', 'claude', 'gemini')][string]$Writer,
    [switch]$TakeOver
)
$repo = Split-Path -Parent $PSScriptRoot
$state = Join-Path $repo '.worker-state'
$lock = Join-Path $state 'driver.json'
$index = Join-Path $state 'index.tsv'
$staleMinutes = 30
$utf8 = New-Object Text.UTF8Encoding $false

function Stop-Work([string]$message) { [Console]::Out.WriteLine("STOP: $message"); exit 1 }
function Invoke-Git {
    $output = & git.exe -C $repo -c core.quotepath=false @args
    if ($LASTEXITCODE -ne 0) { Stop-Work "git $($args -join ' ') failed." }
    $output
}
function Get-Changes { @(Invoke-Git status --porcelain --untracked-files=all) }
function Get-Driver { if (Test-Path -LiteralPath $lock) { [IO.File]::ReadAllText($lock) | ConvertFrom-Json } }
function Save-Driver([string]$unit) {
    $data = @{ agent = $Agent; unit = $unit; since = (Get-Date).ToString('yyyy-MM-dd HH:mm') } | ConvertTo-Json
    [IO.File]::WriteAllText($lock, $data, $utf8)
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

if ($Action -in 'begin', 'finish', 'undo') {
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
        "Not uploaded yet: $(Invoke-Git rev-list --count origin/main..HEAD) commits"
        'Last finished work:'
        Invoke-Git log -3 '--format=  %h %ad %s' '--date=format:%m-%d %H:%M'
    }
    'begin' {
        if ((Invoke-Git branch --show-current) -ne 'main') { Stop-Work 'This folder must be on main.' }
        $driver = Get-Driver
        $changes = Get-Changes
        if ($driver -and $driver.agent -ne $Agent) {
            $minutes = [int]((Get-Date) - (Get-Item -LiteralPath $lock).LastWriteTime).TotalMinutes
            if ($minutes -lt $staleMinutes -and -not $TakeOver) {
                Stop-Work "$($driver.agent) started $minutes minutes ago on: $($driver.unit). Ask the owner whether it has stopped. If yes, repeat with -TakeOver."
            }
        } elseif (-not $driver -and $changes -and -not $TakeOver) {
            $changes
            Stop-Work 'These changes belong to nobody. Ask the owner. To adopt them, repeat with -TakeOver.'
        }
        & git.exe -C $repo fetch --quiet origin +refs/heads/main:refs/remotes/origin/main
        if ($LASTEXITCODE -ne 0) { 'NOTE: GitHub is not reachable. Work continues here.' }
        $behind = [int](Invoke-Git rev-list --count HEAD..origin/main)
        if ($behind) { Stop-Work "GitHub has $behind commits that are not on this PC, so somebody changed it there. Ask the owner before you touch anything." }
        Save-Driver $Text
        "STARTED: $Agent on: $Text"
        if ($changes) { "These changes were already here$(if ($driver) { " from $($driver.agent), unit: $($driver.unit)" }). Finish them or undo them first:"; $changes }
    }
    'finish' {
        $null = Assert-Driver
        if (-not $Writer) { $Writer = $Agent }
        $changes = Get-Changes
        if (-not $changes) { Remove-Item -LiteralPath $lock; 'RELEASED: there was nothing to save.'; break }
        if (-not $Review) { Stop-Work 'Say who checked it: -Review codex, claude, gemini or pending.' }
        if ($Review -eq $Writer) { Stop-Work "$Writer wrote it, so another agent has to check it." }
        $paths = @($changes | ForEach-Object { ($_.Substring(3) -split ' -> ')[-1].Trim('"') })
        $banned = @($paths | Where-Object {
            $file = Join-Path $repo $_
            (Test-Path -LiteralPath $file -PathType Leaf) -and
            ($_ -match '\.(exe|dll|pdb|dat|wdf|dds|c3|rar|7z|zip|pfx|key)$' -or (Get-Item -LiteralPath $file -Force).Length -gt 5MB)
        })
        if ($banned) { $banned; Stop-Work 'Programs, game files and files over 5 MB do not go to GitHub. Move them out of the repo.' }
        if ($paths -match '^src/ClassicEvolution\.NativeBaseline/|^scripts/.*Baseline') {
            & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Build-ClassicEvolutionBaseline.ps1')
            if ($LASTEXITCODE -ne 0) { Stop-Work 'The build failed. Nothing was committed. Fix it, or run undo.' }
        }
        Invoke-Git add --all
        Save-Commit "$Text`n`nTeam: driver=$Agent write=$Writer review=$Review`n"
        Remove-Item -LiteralPath $lock
        "SAVED on this PC: $(Invoke-Git log -1 '--format=%h %s')"
        & git.exe -C $repo push --quiet origin main
        if ($LASTEXITCODE -eq 0) { 'UPLOADED to GitHub.' }
        else { 'NOT UPLOADED. The work is safe on this PC. Do not pull, merge or force; the next finish tries again. If it repeats, tell the owner.' }
        if ($Review -eq 'pending') { 'NOT DONE YET: another agent still has to check it.' }
    }
    'undo' {
        $driver = Assert-Driver
        $kept = 'no files changed'
        if (Get-Changes) {
            Invoke-Git stash push --quiet --include-untracked --message "failed $Agent - $($driver.unit)"
            $kept = "git stash $(Invoke-Git rev-parse --short 'stash@{0}')"
        }
        $line = "- $((Get-Date).ToString('yyyy-MM-dd HH:mm')) | $Agent | $($driver.unit) | $Text | $kept`n"
        [IO.File]::AppendAllText((Join-Path $repo 'docs\ATTEMPTS.md'), $line, $utf8)
        Invoke-Git add docs/ATTEMPTS.md
        Save-Commit "Log a failed attempt: $($driver.unit)`n`nTeam: driver=$Agent write=$Agent review=pending`n"
        Save-Driver $driver.unit
        "UNDONE: the last good version is back ($kept). $Agent still holds the work: try another way, or run finish to let go."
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
