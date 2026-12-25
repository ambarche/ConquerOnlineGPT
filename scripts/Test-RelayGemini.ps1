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
function Invoke-GeminiCli($prompt,$dir) {
    if (!$prompt) { return $quota }
    if (!$dir -or $visited[$dir] -or $prompt -match '[\\/]|\.\.' -or
        $prompt -notmatch 'Use only read_file, no shell command, no subagent' -or
        $prompt -notmatch 'rules.md' -or ![IO.File]::Exists("$dir\rules.md")) { throw 'Unsafe reading' }
    $visited[$dir] = $true
    $script:lastDir = $dir
    $inputName = if ($prompt -match 'change.diff') { 'change.diff' } else { 'unit-source.txt' }
    if (!$prompt.Contains($inputName) -or ![IO.File]::Exists("$dir\$inputName")) { throw 'Missing input' }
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
$state = "$repo\.worker-state\gemini-fixture"
$visited = @{}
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
$root = $state
$original = "$root\Albetros-Validation\Build-Original\Albetros.Game"
[void][IO.Directory]::CreateDirectory($original)
[IO.File]::WriteAllText("$original\Player.cs",'reference')
$header = '+++ b/src/ClassicEvolution.NativeBaseline/Game/Player.cs'
[IO.File]::WriteAllLines("$state\sample.diff",[string[]]@($header,$header))
$fixture = @{Text='Player.cs:17: wrong amount'}
if (!(Get-GeminiFindings "$state\sample.diff") -or
    [IO.File]::ReadAllText("$lastDir\original-1-Player.cs") -ne 'reference' -or
    [IO.Directory]::GetFiles($lastDir).Count -ne 3) { throw 'Original copy failed' }
$started = [DateTime]::UtcNow
[IO.File]::WriteAllText("$lastDir\cli-test.log",'Print mode: soft-denying tool confirmation')
if (!(Test-GeminiDenial $lastDir $started) -or (Test-GeminiDenial $lastDir $started.AddMinutes(1))) { throw 'Wrong denial log' }
$state = "$repo\.worker-state"
$dir = "$state\gemini-fixture"
$fixture = @{Text="unit-source.txt:1: Daniel`nunit-source.txt:999999: invented`nAPPROVE"}
$script:reads = 0
$task = 'SP1: Sky Pass quest, NPC 30001 to 30055'
if ((Get-GeminiPreparation $task $false $dir) -or $reads) { throw 'Ignored preparation quota' }
$plan = Get-GeminiPreparation $task $true $dir
if ($reads -ne 1 -or $plan -notmatch 'Daniel' -or $plan -match 'invented|APPROVE') { throw "Bad preparation $log" }
$source = [IO.File]::ReadAllText("$lastDir\unit-source.txt")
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
