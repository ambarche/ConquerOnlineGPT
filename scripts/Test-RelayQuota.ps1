# Only synthetic usage and release receipts. No agents, builds or live release paths.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Quota.ps1"
. "$PSScriptRoot\RelayRelease.ps1"
. "$PSScriptRoot\RelayReview.ps1"
. "$PSScriptRoot\RelayDuet.ps1"
. "$PSScriptRoot\Bot.ps1"
# Load only the review functions, without starting the driver or its watcher.
$tree = [Management.Automation.Language.Parser]::ParseFile("$PSScriptRoot\Relay.ps1",[ref]$null,[ref]$null)
foreach ($node in $tree.EndBlock.Statements) {
    if ($node -is [Management.Automation.Language.FunctionDefinitionAst] -and
        $node.Name -in 'Get-Other','Get-LastLine','Invoke-Locked','Sync-ReviewRepairs','Invoke-TakeOut','Invoke-PendingReviews') {
        . ([scriptblock]::Create($node.Extent.Text))
    }
}
$log = @(); $asked = @(); $answers = @{}; $claudeFive = 74; $codexFive = 100
function Say($text) { $script:log += "$text" }
function Get-GeminiRoom { $true }
function Get-GeminiFindings($file) { 'Player.cs:12: advisory note' }
function Get-Room { New-Usage claude $claudeFive $null 20 $null ''; New-Usage codex $codexFive $null 20 $null '' }
function Get-Foreign { }
function Test-Unit {
    if ($script:testFault) { return $script:testFault }
    $script:testedPins = New-Stage takeout
}
function Save-Tracker { }
$teams = @{} # what the commits say about their writer and their check, by first letter
function git.exe {
    $script:LASTEXITCODE = 0
    if ($args -contains '--format=%B') { return $teams["$("$($args[-1])"[0])"] }
    $args -join ' '
}
# The false Work.ps1: its finish does what the real one does with the receipts.
function Invoke-Work([string]$action,$Agent,$Text,$Writer,$Review,$RelayTested,$Repair) {
    $script:works += "$action $Text"
    if ($action -eq 'begin') { 'STARTED' }
    elseif ($action -eq 'takeout') { "TAKEN OUT: $Text" }
    elseif ($Repair) { Save-TestedUnit $fixture ('9'*40) $Writer $Review $RelayTested $Repair; 'SAVED' }
}
# Answers by the first letter of the commit. Each check sees only its own diff.
function Ask($agent,$prompt) {
    $text = [IO.File]::ReadAllText("$dir\pending-$agent.diff")
    $id = [regex]::Match($text,'\b([0-9a-f])\1{39}\b').Value
    if ([regex]::Matches($text,'\b([0-9a-f])\1{39}\b').Count -ne 1 -or $prompt -notmatch $id) { throw 'A check has to be about one change' }
    if ($prompt -notmatch 'Player.cs:12: advisory note') { throw 'Missing advisory notes' }
    $item = (Get-PendingRelease $fixture).Items | Where-Object { $_.Commit -eq $id }
    if ($item.Writer -eq $agent) { throw 'A writer checks its own change' }
    $script:asked += "$agent $($id[0])"; $script:lastPrompt = $prompt
    $reply = $answers["$($id[0])"]
    if (!$reply) { $reply = 'error' }
    [pscustomobject]@{ Ok=($reply -ne 'error'); Text=$reply; Why='' }
}
function New-Stage($text) {
    [void][IO.Directory]::CreateDirectory("$dir\release-tested")
    [IO.File]::WriteAllText("$dir\release-tested\pins.json",$text)
    Get-ReleaseHash "$dir\release-tested\pins.json"
}
function Save-Fixture($letter,$writer,$review,$repair='none') { Save-TestedUnit $fixture ("$letter"*40) $writer $review (New-Stage $letter) $repair }
function Reset-Fixture {
    foreach ($path in [IO.Directory]::GetDirectories($dir,'release-*')) { [IO.Directory]::Delete($path,$true) }
    foreach ($name in 'reviews.json','release.txt') { [IO.File]::Delete("$dir\$name") }
    [IO.File]::WriteAllText("$dir\units.txt","later`r`n")
    $script:asked = @(); $script:log = @(); $script:works = @(); $script:answers = @{}; $script:teams = @{}; $script:reviewAttempts = @{}; $script:waitingTold = $null; $script:testFault = $null
}
function Get-Released { if ([IO.File]::Exists("$dir\release.txt")) { [IO.File]::ReadAllText("$dir\release.txt")[0] } }
function Get-Waiting { (@((Get-PendingRelease $fixture).Items | Where-Object { $_ } | ForEach-Object { $_.Commit[0] }) -join '') }
function Get-Lines { [IO.File]::ReadAllLines("$dir\units.txt") -join '|' }
function Expect($ok,$what) { if (!$ok) { throw "CH1 $what. Asked: $($asked -join ', '). Waiting: $(Get-Waiting). Released: $(Get-Released). $($log -join ' / ')" } }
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
    $soon = (Get-Date).AddHours(1); $later = $soon.AddHours(2)
    $pair = @((New-Usage codex 100 $later 20 $null ''),(New-Usage claude 40 $soon 20 $null ''))
    if (!(Test-ClaudeRound $pair[1] (Get-Reserve $file))) { throw 'Legacy round refused' }
    [IO.File]::WriteAllText($file,'claude 85 85 40')
    Assert-Choice 100 20 39 20 claude $true
    Assert-Choice 100 20 40 20 '' $true
    Assert-Choice 100 20 39 85 '' $false
    $policy = Get-Reserve $file
    if ((Test-ClaudeRound $pair[1] $policy) -or (Get-NextReset $pair $policy) -ne $soon) { throw 'Write boundary or reset' }
    [IO.File]::WriteAllText($file,'claude 85 85 0')
    Assert-Choice 100 20 0 20 '' $true
    Assert-Choice 99 20 0 20 codex $true
    Assert-Choice 100 20 85 20 '' $false
    $policy = Get-Reserve $file
    $pair[1].Five = 85
    if ((Get-NextReset $pair $policy -ForReview) -ne $soon) { throw 'Lost reviewer reset' }
    if ((Show-Usage $pair claude $policy | Select-Object -Last 1) -ne "NOBODY has room now. The next one opens at $later.") { throw 'Expected Codex reset' }
    [IO.File]::WriteAllText($file,'claude 85 85 broken')
    try { Get-Reserve $file; throw 'Accepted broken reserve' } catch { if ($_.Exception.Message -notlike 'Expected claude *') { throw } }
    [IO.File]::WriteAllText($file,'claude 90 80')
    $repo = $fixture; $state = $dir; $list = "$dir\units.txt"
    # Three changes while Codex has no quota, then the middle one is refused, repaired without quota, and the repair approved.
    Reset-Fixture
    foreach ($letter in 'a','b','c') { Save-Fixture $letter claude pending }
    Invoke-PendingReviews
    Expect (!$asked.Count -and !(Get-Released) -and (Get-Waiting) -eq 'abc' -and ($log -join '|') -match 'WAITING: 3 for the check of codex') 'asked or released without quota'
    $codexFive = 10
    $answers = @{ a='APPROVE'; b="Fix the counter`nREJECT"; c='APPROVE' }
    Invoke-PendingReviews
    Invoke-PendingReviews
    Expect (($asked -join ',') -eq 'codex a,codex b,codex c' -and (Get-Released) -eq 'a' -and (Get-Waiting) -eq 'bc') 'a refusal has to hold back only what is younger'
    Expect ((Get-Lines) -eq "Repair change $('b'*40)|later" -and ($log -join '|') -match '1 for a repair \(bbbbbbbb\)') 'lost or repeated the refusal'
    Expect (!(Test-Path "$dir\release-$('b'*40)")) 'keeps a build that can never be released'
    $codexFive = 100
    Save-Fixture d claude pending ('b'*40)
    Invoke-PendingReviews
    Expect ($asked.Count -eq 3 -and (Get-Released) -eq 'a' -and (Get-Waiting) -eq 'bcd' -and (Get-Lines) -eq 'later') 'released an unchecked repair'
    $codexFive = 10; $answers.d = 'APPROVE'
    Invoke-PendingReviews
    Expect ($asked.Count -eq 4 -and $lastPrompt -match 'Fix the counter' -and (Get-Released) -eq 'd' -and !(Get-Waiting)) 'did not release after the repair'

    # A checked change on top of an unchecked one waits for it, and nobody approves his own.
    Reset-Fixture
    Save-Fixture a claude pending
    Save-Fixture b codex claude
    Expect (!(Get-Released) -and (Get-Waiting) -eq 'ab') 'released over an unchecked change'
    foreach ($try in { Save-Fixture c codex codex }, { Set-ReviewResult $fixture ('a'*40) claude APPROVE '' ('b'*40) }) {
        $stopped = $false; try { & $try } catch { $stopped = "$_" -match 'own change' }
        Expect $stopped 'a writer approved its own change'
    }
    $answers.a = 'APPROVE'
    Invoke-PendingReviews
    Expect (($asked -join ',') -eq 'codex a' -and (Get-Released) -eq 'b' -and !(Get-Waiting)) 'the checked change did not follow'

    # Two failed repairs: it is taken out, that is checked too, and it comes back as a unit.
    Reset-Fixture
    $answers = @{ a="Loses money`nREJECT"; b='APPROVE'; c="Still loses`nREJECT" }
    Save-Fixture a claude pending
    Save-Fixture b claude pending
    Invoke-PendingReviews
    Save-Fixture c claude pending ('a'*40)
    Invoke-PendingReviews
    Expect ((Get-Lines) -eq "Repair change $('c'*40)|later" -and !$works.Count) 'took out after one repair'
    Add-RepairTry $fixture ('c'*40) $null
    Invoke-PendingReviews
    Expect ($works -contains "takeout $('c'*40) $('a'*40)" -and (Get-Waiting) -eq 'abc9' -and !(Get-Released)) 'released an unchecked taking out'
    Expect ((Get-Lines) -like "Change $('a'*40) was taken out:*Still loses*|later") 'the change taken out is no unit'
    $count = $asked.Count
    Invoke-PendingReviews
    Expect ($asked.Count -eq $count) 'asks again at once after no answer'
    $reviewAttempts = @{}; $answers.'9' = 'APPROVE'
    Invoke-PendingReviews
    Expect ((Get-Released) -eq '9' -and !(Get-Waiting)) 'the others still wait'
    # It cannot be taken out: nothing is released and the writers go on.
    Reset-Fixture
    $answers = @{ a="Loses money`nREJECT"; b='APPROVE' }; $testFault = 'The build broke'
    Save-Fixture a claude pending
    Save-Fixture b claude pending
    Invoke-PendingReviews
    foreach ($try in 1,2) { Add-RepairTry $fixture ('a'*40) $null }
    Invoke-PendingReviews
    $first = (Get-PendingRelease $fixture).Items[0]
    Expect (!(Get-Released) -and $first.Tries -eq 0 -and $first.Fault -match 'The build broke' -and (Get-Lines) -eq "Repair change $('a'*40)|later") 'a failed taking out'

    # The fault is gone in a younger change: both go out together. The newest change has none after it.
    Reset-Fixture
    $answers = @{ a="x.cs:3 mends it`nFIXED"; b="x`nFIXED" }
    Save-Fixture a claude pending
    Save-Fixture b claude pending
    Invoke-PendingReviews
    Expect (!(Get-Released) -and (Get-Waiting) -eq 'ab') 'FIXED released an unchecked change'
    $reviewAttempts = @{}; $answers.b = 'APPROVE'
    Invoke-PendingReviews
    Expect ((Get-Released) -eq 'b' -and !(Get-Waiting)) 'a mended change stays behind'

    # The writer proves the refusal wrong: the other agent looks once more.
    Reset-Fixture
    $answers = @{ a="Wrong map`nREJECT" }
    Save-Fixture a codex pending
    Invoke-PendingReviews
    Add-RepairTry $fixture ('a'*40) 'NOTHING: y.cs:1 is right'
    $answers.a = 'APPROVE'
    Invoke-PendingReviews
    Expect (($asked -join ',') -eq 'claude a,claude a' -and $lastPrompt -match 'Wrong map' -and $lastPrompt -match 'y\.cs:1' -and (Get-Released) -eq 'a') 'the answer of the writer got lost'

    # The pile of 25 December: its refusal is a note for each check, its only build goes out when all are checked.
    Reset-Fixture
    $pins = New-Stage pile
    [IO.Directory]::Move("$dir\release-tested","$dir\release-$('c'*40)")
    [IO.File]::WriteAllText($list,"Repair pending claude batch`r`nlater`r`n")
    $pile = @{ Commit='c'*40; Pins=$pins; Items=@(@{ Commit='a'*40; Writer='claude'; Refusal='Pile fault' },@{ Commit='b'*40; Writer='claude' }) }
    [IO.File]::WriteAllText("$dir\reviews.json",($pile | ConvertTo-Json -Depth 4))
    $unknown = $false; try { $null = Get-PendingRelease $fixture } catch { $unknown = "$_" -match 'Nobody recorded who wrote c{40}' }
    Expect $unknown 'invented a writer and a check for the old pile'
    $teams = @{ c="Third`n`nTeam: driver=codex write=claude review=codex`n" }
    $top = (Get-PendingRelease $fixture).Items[-1]
    Expect ($top.Commit -eq 'c'*40 -and $top.Writer -eq 'claude' -and $top.Approved -eq 'codex') 'the old pile has another writer or check than its commit'
    $answers = @{ a='APPROVE' }
    Invoke-PendingReviews
    Expect ($lastPrompt -match 'Pile fault' -and !(Get-Released) -and (Get-Waiting) -eq 'abc' -and (Get-Lines) -eq 'later') 'the old pile'
    $reviewAttempts = @{}; $answers.b = 'APPROVE'
    Invoke-PendingReviews
    Expect (($asked -join ',') -eq 'codex a,codex b,codex b' -and (Get-Released) -eq 'c' -and !(Get-Waiting)) 'the old pile stays'

    # An old repair stood twice, under the author of the refused change and under its writer. It gets one check, not by its writer.
    foreach ($team in "Repair`n`nTeam: driver=codex write=codex review=pending", $null) {
        Reset-Fixture
        $pins = New-Stage twice
        [IO.Directory]::Move("$dir\release-tested","$dir\release-$('b'*40)")
        $pile = @{ Commit='b'*40; Pins=$pins; Items=@(@{ Commit='a'*40; Writer='claude' },@{ Commit='b'*40; Writer='claude' },@{ Commit='b'*40; Writer='codex' }) }
        [IO.File]::WriteAllText("$dir\reviews.json",($pile | ConvertTo-Json -Depth 4))
        $teams = @{ b=$team }
        Expect ((Get-Waiting) -eq 'ab') 'an old repair stands twice'
        $answers = @{ a='APPROVE'; b='APPROVE' }
        Invoke-PendingReviews
        Expect (($asked -join ',') -eq 'codex a,claude b' -and (Get-Released) -eq 'b' -and !(Get-Waiting)) 'an old repair blocks the release'
    }
    'RELAY_QUOTA=PASS'
} finally {
    if ((Split-Path $fixture -Leaf) -match '^quota-[a-f0-9]{32}$' -and (Split-Path $fixture -Parent) -eq (Join-Path (Split-Path $PSScriptRoot -Parent) '.worker-state')) {
        Remove-Item -LiteralPath $fixture -Recurse -Force
    }
}
