# D29-DICE after Codex returned 73b4ebac: DiceKing sends a balance only when it is known.
# paid (saved), even (nothing to save) and rejected (nothing saved) send the server balance; unknown (the save may
# have happened, session quarantined) sends nothing and keeps the warning. Every bet and settled seat is logged.
# Test-NativeItems NP2 already covers all 216 rolls. Starts no server, client or database.
# The 5987 click mapping (which button sends side 0) stays [UNVERIFIED]: the log lines answer it from a real round.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-DICE.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType }; throw "no field $name" }
$handler = $game.GetType('Albetros.Game.PacketHandler', $true)
$playerType = $game.GetType('Albetros.Game.Player', $true)
$resultType = $handler.GetMethod('DiceOutcome', $all).GetParameters()[1].ParameterType.GetGenericArguments()[0]
$balance = $handler.GetMethod('DiceBalance', $all); $outcome = $handler.GetMethod('DiceOutcome', $all); $publishes = $handler.GetMethod('DicePublishes', $all)
function Bal([uint32]$m, [uint32]$s, [uint32]$b, [int]$x, [int]$y, [int]$z) { [long]$balance.Invoke($null, [object[]]@($m, $s, $b, $x, $y, $z)) }
function MoveResult([string]$n) { [Enum]::Parse($resultType, $n) }
function Outcome([long]$net, $r) { [string]$outcome.Invoke($null, [object[]]@($net, $r)) }
$m = [uint32]1000000

Check 'D29-DICE sum 8: 210000 on side 1 (Big) loses 210000, the reported loss; on side 0 it wins 210000' (((Bal $m 0 210000 2 3 3) -eq ($m - 210000)) -and ((Bal $m 210000 0 2 3 3) -eq ($m + 210000)))
Check 'D29-DICE equal stakes change nothing, triples lose both sides, gross is never paid' (((Bal $m 50000 50000 2 3 3) -eq $m) -and ((Bal $m 40000 50000 6 6 6) -eq ($m - 90000)) -and ((Bal $m 100 0 1 2 3) -eq ($m + 100)))
Check 'D29-DICE stale balance: less silver than both stakes settles nothing' ((Bal 89999 40000 50000 2 3 3) -eq -1)

# Publication on each outcome.
$paid = Outcome 210000 (MoveResult 'Committed'); $even = Outcome 0 $null; $rejected = Outcome (-210000) (MoveResult 'Rejected'); $absent = Outcome 5 $null; $unknown = Outcome (-210000) (MoveResult 'Indeterminate')
Check "D29-DICE outcomes: committed=$paid, even=$even, rejected=$rejected, not settled=$absent, uncertain commit=$unknown" ($paid -eq 'paid' -and $even -eq 'even' -and $rejected -eq 'rejected' -and $absent -eq 'rejected' -and $unknown -eq 'unknown')
Check 'D29-DICE paid, even and rejected rounds send the balance; an uncertain commit sends nothing' ($publishes.Invoke($null, @('paid')) -and $publishes.Invoke($null, @('even')) -and $publishes.Invoke($null, @('rejected')) -and -not $publishes.Invoke($null, @('unknown')))
$p = New-Raw $playerType
(Find-Field $playerType 'persistenceGate').SetValue($p, (New-Object Object))
(Find-Field $playerType 'itemPositionUncertain').SetValue($p, 1)
$sent = $true; try { $sent = [bool]$playerType.GetMethod('PublishDiceMoney', $all).Invoke($p, @()) } catch { $sent = "threw $($_.Exception.InnerException.Message)" }
Check "D29-DICE a quarantined session gets no balance even when asked directly ($sent)" ($sent -eq $false)

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
$bet = $src.Substring($src.IndexOf('private void BetDice(byte[] frame)')); $bet = $bet.Substring(0, $bet.IndexOf('private static void CloseDiceRound()'))
$close = $src.Substring($src.IndexOf('private static void CloseDiceRound()')); $close = $close.Substring(0, $close.IndexOf('internal static string DiceOutcome('))
Check 'D29-DICE a chip is stored under the side byte frame[12], settled as bets[0]=Small and bets[1]=Big' ($bet.Contains('byte side = frame[12];') -and $bet.Contains('bets[side] += amount;') -and $close.Contains('seat.user.SettleDiceResult(b[0], b[1], first, second, third)'))
Check 'D29-DICE every bet, cancel and refusal is logged with its side, amount and silver' ($bet.Contains('Handler.PlayJournal.Write(user, "dice"') -and $bet.Contains('" side=" + frame[12]') -and $bet.Contains('" refused" : " done"'))
Check 'D29-DICE every settled seat is logged with faces, both stakes, net, outcome and whether the balance was shown' ($close.Contains('"roll=" + first') -and $close.Contains('" small=" + entry.Value[0] + " big=" + entry.Value[1] + " net=" + net') -and $close.Contains('" " + outcome + (shown ? " shown" : " not_shown")'))
Check 'D29-DICE the balance is sent only through DicePublishes, never unconditionally' ($close.Contains('bool shown = staked && DicePublishes(outcome) && seat.user.PublishDiceMoney();') -and ([regex]::Matches($close, 'PublishDiceMoney\(\)')).Count -eq 1)
Check 'D29-DICE an unknown seat gets the warning and no win message' ($close.Contains('if (outcome == "unknown") { seat.DiceNotice("DiceKing could not confirm settlement. Check your balance."); continue; }'))
Check 'D29-DICE totals and triples stay disabled: no payout rate exists in client or reference servers [UNVERIFIED]' (!$src.Contains('DiceTotal') -and !$src.Contains('DiceTriple'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
