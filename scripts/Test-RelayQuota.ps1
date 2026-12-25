# Only synthetic usage and release receipts. No agents, builds or live release paths.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Quota.ps1"
. "$PSScriptRoot\RelayRelease.ps1"
. "$PSScriptRoot\Bot.ps1"
# Load only the batch functions, without starting the driver or its watcher.
$tree = [Management.Automation.Language.Parser]::ParseFile("$PSScriptRoot\Relay.ps1",[ref]$null,[ref]$null)
foreach ($node in $tree.EndBlock.Statements) {
    if ($node -is [Management.Automation.Language.FunctionDefinitionAst] -and
        $node.Name -in 'Get-Other','Get-LastLine','Add-ReviewRepair','Invoke-PendingReviews') {
        . ([scriptblock]::Create($node.Extent.Text))
    }
}
function Say {}
function Get-GeminiRoom { $true }
function Get-GeminiFindings($file) {
    if ([IO.File]::ReadAllText($file) -notmatch ('b'*40)) { throw 'Missing batch input' }
    'Player.cs:12: batch note'
}
function Get-Room { New-Usage claude 74 $null 20 $null '' }
function git.exe { $script:LASTEXITCODE = 0; $args -join ' ' }
function Ask($agent,$prompt) {
    if ($agent -ne 'claude' -or $prompt -notmatch 'Player.cs:12: batch note') { throw 'Missing advisory batch review' }
    $script:calls++
    [pscustomobject]@{ Ok=($reply -ne 'error'); Text=$reply }
}
$fixture = Join-Path (Split-Path -Parent $PSScriptRoot) ('.worker-state\quota-' + [guid]::NewGuid().ToString('N'))
$dir = "$fixture\.worker-state"
[void][IO.Directory]::CreateDirectory($dir)
$file = "$dir\reserve.txt"
$script:unitWish = 'claude'
function Assert-Choice($five,$week,$cf,$cw,$expected,$review) {
    $usage = @((New-Usage codex $five $null $week $null ''),(New-Usage claude $cf $null $cw $null ''))
    $policy = Get-Reserve $file
    $actual = Select-Writer $usage 'claude' $policy
    if ("$actual" -ne $expected -or (Test-ReviewRoom $usage[1] $policy) -ne $review) {
        throw "Quota $five/$week $cf/$cw selected '$actual', expected '$expected' and review=$review"
    }
}
try {
    Assert-Choice 20 20 74 20 claude $true
    [IO.File]::WriteAllText($file,'claude 85 85')
    Assert-Choice 99 99 74 20 codex $true
    Assert-Choice 100 20 74 20 claude $true
    $reset = New-Usage codex 100 (Get-Date).AddSeconds(-1) 20 $null ''
    if ((Select-Writer @($reset,(New-Usage claude 74 $null 20 $null '')) claude (Get-Reserve $file)) -ne 'codex') { throw 'Missed Codex reset' }
    Assert-Choice 10 100 75 84 claude $true
    Assert-Choice 100 20 76 20 '' $true
    Assert-Choice 100 20 84 20 '' $true
    Assert-Choice 100 20 85 20 '' $false
    Assert-Choice 100 20 10 85 '' $false
    Assert-Choice 0 20 10 85 codex $false
    [IO.File]::WriteAllText($file,'claude 90 80')
    Assert-Choice 100 20 80 79 claude $true
    Assert-Choice 100 20 80 80 '' $false
    foreach ($letter in 'a','b','c') {
        $id = $letter * 40
        [void][IO.Directory]::CreateDirectory("$dir\release-tested")
        [IO.File]::WriteAllText("$dir\release-tested\pins.json",$letter)
        $pins = Get-ReleaseHash "$dir\release-tested\pins.json"
        $review = if ($letter -eq 'c') { 'claude' } else { 'pending' }
        Save-TestedUnit $fixture $id codex $review $pins
        if (Test-Path "$dir\release.txt") { throw 'Released before batch approval' }
    }
    $batch = Get-PendingRelease $fixture
    if ($batch.Items.Count -ne 2) { throw 'Lost pending changes' }
    $repo = $fixture; $state = $dir; $list = "$dir\units.txt"
    [IO.File]::WriteAllText($list,'later')
    $reviewAttempts = @{}; $calls = 0; $reply = 'error'
    Invoke-PendingReviews
    Invoke-PendingReviews
    if ($calls -ne 1 -or !(Get-PendingRelease $fixture) -or [IO.File]::ReadAllText($list) -ne 'later') { throw 'Failed answer mishandled' }
    $reviewAttempts = @{} # restart
    $reply = "Fix the counter`nREJECT"
    Invoke-PendingReviews
    $reviewAttempts = @{}
    Invoke-PendingReviews
    if ($calls -ne 2 -or (Get-PendingRelease $fixture).Items[0].Refusal -ne $reply -or
        ([IO.File]::ReadAllLines($list) -join '|') -ne 'Repair pending codex batch|later') { throw 'Lost or repeated refusal' }
    $id = 'd' * 40
    [void][IO.Directory]::CreateDirectory("$dir\release-tested")
    [IO.File]::WriteAllText("$dir\release-tested\pins.json",'repair')
    Save-TestedUnit $fixture $id codex claude (Get-ReleaseHash "$dir\release-tested\pins.json") codex
    $reply = 'APPROVE'
    Invoke-PendingReviews
    $diff = [IO.File]::ReadAllText("$dir\pending-claude.diff")
    if ($calls -ne 3 -or $diff -notmatch $id -or $diff -notmatch ('a'*40) -or $diff -notmatch ('b'*40)) { throw 'Incomplete repair review' }
    if ((Get-PendingRelease $fixture) -or [IO.File]::ReadAllText("$dir\release.txt") -ne $id) { throw 'Wrong approved release' }
    'RELAY_QUOTA=PASS'
} finally {
    if ((Split-Path $fixture -Leaf) -match '^quota-[a-f0-9]{32}$' -and (Split-Path $fixture -Parent) -eq (Join-Path (Split-Path $PSScriptRoot -Parent) '.worker-state')) {
        Remove-Item -LiteralPath $fixture -Recurse -Force
    }
}
