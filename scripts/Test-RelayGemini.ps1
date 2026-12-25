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
'RELAY_GEMINI=PASS'
