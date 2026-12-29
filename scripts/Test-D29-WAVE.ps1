# D29-WAVE (QA-20261229): AS2 BlisteringWave waits for a late hit after one cast. Starts no server, client, bot or database.
# Drives the real Program.BotAwait and BotGood of the built server program with recorded bot answers.
# Run: powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-WAVE.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$server = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\ClassicEvolution.Server.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$program = $server.GetTypes() | Where-Object { $_.GetMethod('BotAwait', $all) } | Select-Object -First 1
$await = $program.GetMethod('BotAwait', $all); $good = $program.GetMethod('BotGood', $all)
$state = 'state TestBot1 map=1039 x=473 y=522 class=45 level=17 life=51/918 mana=0 stamina=66 money=5000 cp=0 bag=1 worn=2 skills=13 screen=9 ground=0 corrections=0'
$own = '10000045'; $stake = '100011'
$pattern = "^hit $own to $stake action=24 skill=11650 damage=[1-9]\d*\r?$"
# Answers in order: the first is the answer to the cast, the rest to each wait. Anything else asked is recorded.
function Run([string[]]$answers) {
    $script:asked = New-Object Collections.Generic.List[string]; $script:queue = [Collections.Generic.Queue[string]]$answers
    $ask = [Func[string,string]] { param($line) $script:asked.Add($line); if ($script:queue.Count) { $script:queue.Dequeue() } else { $state } }
    $t = [string]$await.Invoke($null, [object[]]@($ask, "skill 11650 $stake", $pattern, 10, 200))
    [pscustomobject]@{ Hit = ([bool]$good.Invoke($null, [object[]]@($t)) -and $t -match "(?m)$pattern"); Asked = @($script:asked); Text = $t }
}
function Casts($r) { @($r.Asked | Where-Object { $_ -like 'skill *' }).Count }
function Waits($r) { @($r.Asked | Where-Object { $_ -ceq 'wait 200' }).Count }
$waveHit = "hit $own to $stake action=24 skill=11650 damage=1436"

$r = Run @("$waveHit`n$state")
Check 'D29-WAVE hit in the answer to the cast: pass, one cast, no wait' ($r.Hit -and (Casts $r) -eq 1 -and (Waits $r) -eq 0)
$r = Run @($state, $state, "$waveHit`n$state")
Check 'D29-WAVE late hit after the second wait (the run 2 case): pass, one cast, two waits' ($r.Hit -and (Casts $r) -eq 1 -and (Waits $r) -eq 2)
$r = Run @($state)
Check 'D29-WAVE no hit at all: fail after 10 waits (2 s), cast still once' (!$r.Hit -and (Casts $r) -eq 1 -and (Waits $r) -eq 10)
$r = Run @($state, "hit $own to 100012 action=24 skill=11650 damage=900`n$state")
Check 'D29-WAVE hit on another target only: fail' (!$r.Hit -and (Casts $r) -eq 1 -and (Waits $r) -eq 10)
$r = Run @("hit $own to $stake action=24 skill=11660 damage=1768 activation=0`n$state")
Check 'D29-WAVE MortalWound hit only: fail' (!$r.Hit -and (Waits $r) -eq 10)
$r = Run @("hit 10000046 to $stake action=24 skill=11650 damage=900`n$state")
Check 'D29-WAVE the other player hits the stake: fail' (!$r.Hit)
$r = Run @("hit $own to $stake action=24 skill=11650 damage=0`n$state")
Check 'D29-WAVE a hit of 0 damage: fail' (!$r.Hit)
$r = Run @("REFUSED skill 11650 $stake`n$state")
Check 'D29-WAVE a refused cast stops at once and fails' (!$r.Hit -and (Waits $r) -eq 0 -and (Casts $r) -eq 1)
$r = Run @($state, "disconnected")
Check 'D29-WAVE a disconnect during the wait stops the waiting and fails' (!$r.Hit -and (Waits $r) -eq 1)

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Bot\BotStart.cs'))
Check 'D29-WAVE AS2 uses one cast with a bounded 10 x 200 ms wait and the strict pattern' ($src.Contains('BotAwait(line=>players[0].Ask(line,clock,stop),cast("skill 11650 "+stake)[0],waveHit,10,200)') -and
    $src.Contains('"AS2 BlisteringWave",wave);') -and !$src.Contains('act(0,"AS2 BlisteringWave"'))
"D29_WAVE " + $(if ($failed -eq 0) { "PASS $count/$count" } else { "FAIL $($count - $failed)/$count" })
if ($failed -ne 0) { exit 1 }
