# Offline fixtures. Never run the driver, git, agy or a writer.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\RelayGemini.ps1"
$errors = $null
$tree = [Management.Automation.Language.Parser]::ParseFile("$PSScriptRoot\Relay.ps1",[ref]$null,[ref]$errors)
if ($errors) { throw $errors[0] }
foreach ($node in $tree.EndBlock.Statements) {
    if ($node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -in 'Get-Other','Get-LastLine') {
        . ([scriptblock]::Create($node.Extent.Text))
    }
}
function Say($msg) { $script:log += $msg }
function Save-Diff { "$PSScriptRoot\Test-RelayGemini.ps1" }
function Invoke-GeminiCli($prompt) {
    if (!$prompt) { return $quota }
    $script:reads++
    return $fixture
}
function Ask($agent,$text,[switch]$Write) {
    if (!$Write -or $agent -ne $writer -or $text -notmatch 'Player.cs:17:') { throw 'Wrong repair request' }
    $script:repairs++
    @{Ok=$true; Text="Player.cs:17: repaired`nREST: other work`nDONE: fixed"}
}
$repo = Split-Path -Parent $PSScriptRoot
$root = Split-Path -Parent $repo
foreach ($writer in 'codex','claude') {
    foreach ($fixture in @(@{Text="Player.cs:17: wrong amount`nAPPROVE"},@{Text=''},@{Text='APPROVE'},@{Error='timeout'},@{Error='quota exhausted'},@{Skip=1})) {
        $script:reads = $script:repairs = 0
        $script:log = ''
        $quota = if ($fixture.Skip) { @{Error='quota exhausted'} } else { @{Text='50% remaining'} }
        $result = Invoke-GeminiReview $writer @{Text='DONE: first'} 'task' 'rules' (Get-GeminiRoom)
        $expected = if ($writer -eq 'codex') { 'claude' } else { 'codex' }
        if ($result.Reviewer -ne $expected -or $reads -ne (1 - [int]$fixture.Skip)) { throw 'Wrong reader or reviewer' }
        if ($fixture.Text -match 'Player.cs') {
            if ($repairs -ne 1 -or $result.Notes -notmatch 'wrong amount' -or $result.Notes -notmatch 'repaired' -or
                $result.Notes -match 'APPROVE' -or $result.Answer.Text -notmatch 'REST: other work') { throw 'Missing disposition' }
        } elseif ($repairs -or $result.Notes -or $result.Answer.Text -ne 'DONE: first' -or $log -notmatch 'continuing|skipping') {
            throw "Bad fallback $log"
        }
    }
}
$state = "$repo\.worker-state"
$dir = "$state\gemini-fixture"
$fixture = @{Text="unit-source.txt:1: Daniel`nunit-source.txt:999999: invented`nAPPROVE"}
$script:reads = 0
$task = 'SP1: Sky Pass quest, NPC 30001 to 30055'
if ((Get-GeminiPreparation $task $false $dir) -or $reads) { throw 'Ignored preparation quota' }
$plan = Get-GeminiPreparation $task $true $dir
if ($reads -ne 1 -or $plan -notmatch 'Daniel' -or $plan -match 'invented|APPROVE') { throw "Bad preparation $log" }
$source = [IO.File]::ReadAllText("$dir\unit-source.txt")
if (!$source.StartsWith($task) -or $source -notmatch 'Name=Sky Pass' -or $source -notmatch 'MissionId=6350') {
    throw 'Missing task or client quest'
}
foreach ($id in '400017','400601','3591280') {
    if ([regex]::Matches($source,"cq_task \['$id',").Count -ne 1) { throw "Missing or repeated answer $id" }
}
foreach ($id in '400516','401205','3591280') {
    if ([regex]::Matches($source,"cq_action \['$id',").Count -ne 1) { throw "Missing or repeated action $id" }
}
'RELAY_GEMINI=PASS'
