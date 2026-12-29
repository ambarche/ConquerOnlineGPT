# D29-TIME: the 25-minute limit of the bot test and the last AS3 answer, replayed with a fake clock.
# Runs the real BotTalk.Answer of the built server program on a raw BotTalk with queued lines. Starts no bot, server, client or database.
# Evidence: bot-fail-20261229-010046.txt, last PASS 01:00:05.214, FAIL no answer in time 01:00:13.466, start 00:35:13: the whole-test limit, not one answer.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-TIME.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$server = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\ClassicEvolution.Server.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$program = $server.GetType('Program', $true)
$talkType = $program.GetNestedType('BotTalk', $all)
$answer = $talkType.GetMethod('Answer', $all)
$limitMs = [int]$program.GetField('BotLimit', $all).GetValue($null)
# A running stopwatch that already shows $ms: the fake start of the test, real time from now on.
function Clock([long]$ms) {
    $w = [Diagnostics.Stopwatch]::StartNew()
    [Diagnostics.Stopwatch].GetField('elapsed', $all).SetValue($w, [long]($ms * [Diagnostics.Stopwatch]::Frequency / 1000))
    $w
}
function Talk([int]$limit, [string[]]$queued) {
    $t = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($talkType)
    $q = New-Object 'System.Collections.Concurrent.BlockingCollection[string]'
    foreach ($l in $queued) { $q.Add($l) }
    $talkType.GetField('lines', $all).SetValue($t, $q)
    $talkType.GetField('errors', $all).SetValue($t, (New-Object 'System.Collections.Concurrent.ConcurrentQueue[string]'))
    $talkType.GetField('limit', $all).SetValue($t, $limit)
    $t
}
# Returns the answer text, or 'TIMEOUT: <message>' with the time it took.
function Ask($talk, $clock) {
    $s = [Diagnostics.Stopwatch]::StartNew()
    try { $r = [string]$answer.Invoke($talk.PSObject.BaseObject, [object[]]@($clock.PSObject.BaseObject, [Threading.CancellationToken]::None)) }
    catch { $e = $_.Exception.InnerException; if ($e -is [TimeoutException]) { $r = 'TIMEOUT: ' + $e.Message } else { throw } }
    [pscustomobject]@{ Text = $r; Ms = $s.ElapsedMilliseconds }
}
$hit = 'hit 10000045 to 10000046 action=24 skill=11650 damage=453'

Check 'D29-TIME limits are unchanged: 25 minutes for the test' ($limitMs -eq 25 * 60 * 1000)
$slow = Ask (Talk 120000 @($hit, '.')) (Clock ($limitMs - 60000))
Check 'D29-TIME a late but complete answer one minute before the end still counts' ($slow.Text -eq $hit)
$edge = Ask (Talk 120000 @($hit, '.')) (Clock $limitMs)
Check "D29-TIME at exactly 25:00 the test ends, naming the whole-test limit ($($edge.Text))" ($edge.Text -eq 'TIMEOUT: the 25-minute limit of the whole test ran out')
$end = Ask (Talk 120000 @()) (Clock ($limitMs - 800))
Check "D29-TIME no answer 0.8 s before the end: the whole-test limit, after about 0.8 s ($($end.Ms) ms)" ($end.Text -eq 'TIMEOUT: the 25-minute limit of the whole test ran out' -and $end.Ms -ge 600 -and $end.Ms -lt 5000)
$mute = Ask (Talk 2000 @()) (Clock 0)
Check "D29-TIME a missing answer early in the test names the answer limit ($($mute.Text), $($mute.Ms) ms)" ($mute.Text -eq 'TIMEOUT: the bot gave no answer within 2 s' -and $mute.Ms -ge 1800 -and $mute.Ms -lt 6000)
$half = Ask (Talk 2000 @('partial')) (Clock 0)
Check 'D29-TIME a half answer without its closing point is still no answer' ($half.Text -eq 'TIMEOUT: the bot gave no answer within 2 s')

$detail = $program.GetMethod('BotTimeoutDetail', $all)
$d1 = [string]$detail.Invoke($null, [object[]]@([TimeoutException]::new('the 25-minute limit of the whole test ran out'), 'AS3 reborn Archer: BlisteringWave on a player'))
Check 'D29-TIME the result names the limit and the last step that had a result' ($d1 -match '^the 25-minute limit of the whole test ran out\nlast step with a result: AS3 reborn Archer: BlisteringWave on a player\n')
$d2 = [string]$detail.Invoke($null, [object[]]@([TimeoutException]::new(), $null))
Check 'D29-TIME another wait that runs out is not passed off as a known limit' ($d2 -match '^a wait ran out\nlast step with a result: none')

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Bot\BotStart.cs'))
Check 'D29-TIME the step keeps its name for Bot.ps1, now with the reason' ($src.Contains('catch(TimeoutException error) { note(false,"no answer in time",BotTimeoutDetail(error,lastStep)); }'))
$catchAt = $src.IndexOf('catch(TimeoutException error)'); $cleanAt = $src.IndexOf('if(BotGame!=null) // the game first, so that its player is saved')
Check 'D29-TIME one answer keeps 120 s, cleanup still follows in finally' (($src -match '\),120000\)') -and $catchAt -gt 0 -and $catchAt -lt $cleanAt)

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
