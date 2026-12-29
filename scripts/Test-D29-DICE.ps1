# D29-DICE: DiceKing settlement as the built Game server does it. Starts no server, client or database.
# Test-NativeItems NP2 already covers all 216 rolls; this adds the owner report (Small, sum 8, -210k),
# the side byte that each stake settles as, the balance sent after every round and the dice log.
# The 5987 click mapping (which button sends side 0) stays [UNVERIFIED]: the new log lines answer it from a real round.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-DICE.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$handler = $game.GetType('Albetros.Game.PacketHandler', $true)
$balance = $handler.GetMethod('DiceBalance', $all)
function Bal([uint32]$m, [uint32]$s, [uint32]$b, [int]$x, [int]$y, [int]$z) { [long]$balance.Invoke($null, [object[]]@($m, $s, $b, $x, $y, $z)) }
$m = [uint32]1000000

# Owner report: sum 8 (2-3-3) is Small. Only stakes on side 1 lose there.
Check 'D29-DICE sum 8: 210000 on side 0 (Small) wins 210000' ((Bal $m 210000 0 2 3 3) -eq ($m + 210000))
Check 'D29-DICE sum 8: 210000 on side 1 (Big) loses 210000, the reported loss' ((Bal $m 0 210000 2 3 3) -eq ($m - 210000))
Check 'D29-DICE sum 8: 40000 Small and 250000 Big nets -210000' ((Bal $m 40000 250000 2 3 3) -eq ($m - 210000))
Check 'D29-DICE sum 8: equal stakes change nothing' ((Bal $m 50000 50000 2 3 3) -eq $m)
Check 'D29-DICE gross is never paid: a Small win adds the stake once, not stake plus return' ((Bal $m 100 0 1 2 3) -eq ($m + 100))
Check 'D29-DICE triple 1-1-1 and 6-6-6 lose both sides, even inside Small and Big' (((Bal $m 40000 50000 1 1 1) -eq ($m - 90000)) -and ((Bal $m 40000 50000 6 6 6) -eq ($m - 90000)))
Check 'D29-DICE stale balance: less silver than both stakes settles nothing' ((Bal 89999 40000 50000 2 3 3) -eq -1)

# Every stake goes to bets[side] and settles as bets[0]=Small, bets[1]=Big.
$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
$bet = $src.Substring($src.IndexOf('private void BetDice(byte[] frame)')); $bet = $bet.Substring(0, $bet.IndexOf('private static void CloseDiceRound()'))
$close = $src.Substring($src.IndexOf('private static void CloseDiceRound()')); $close = $close.Substring(0, $close.IndexOf('private void DiceRequest(bool join)'))
Check 'D29-DICE a chip is stored under the side byte frame[12] and only 0 or 1 is accepted' ($bet.Contains('byte side = frame[12];') -and $bet.Contains('bets[side] += amount;') -and $src.Contains('frame[5] != 1 || frame[12] > 1) return false;'))
Check 'D29-DICE settlement passes bets[0] as Small and bets[1] as Big' ($close.Contains('seat.user.SettleDice(b[0], b[1], first, second, third)') -and $src.Contains('private static long DiceNet(uint small, uint big, int first, int second, int third)'))
Check 'D29-DICE every bet, cancel and refusal is logged with its side, amount and silver' ($bet.Contains('Handler.PlayJournal.Write(user, "dice"') -and $bet.Contains('" side=" + frame[12]') -and $bet.Contains('" refused" : " done"'))
Check 'D29-DICE every settled seat is logged with faces, both stakes, net and paid, even or unconfirmed' ($close.Contains('"roll=" + first') -and $close.Contains('" small=" + entry.Value[0] + " big=" + entry.Value[1] + " net=" + net') -and $close.Contains('" unconfirmed"'))
$publish = $close.IndexOf('if (entry.Value[0] + entry.Value[1] != 0) seat.user.PublishDiceMoney();'); $refuse = $close.IndexOf('could not confirm settlement')
Check 'D29-DICE the server balance goes to every seat with stakes, before the even or refused case returns' ($publish -gt 0 -and $publish -lt $refuse -and !$close.Contains('if (paid.Contains(seat)) seat.user.PublishDiceMoney();'))
Check 'D29-DICE an unconfirmed seat still gets the warning and no win message' ($close.Contains('if (!paid.Contains(seat) && net != 0) { seat.DiceNotice("DiceKing could not confirm settlement. Check your balance."); continue; }'))
Check 'D29-DICE totals and triples stay disabled: no payout rate exists in client or reference servers [UNVERIFIED]' (!$src.Contains('DiceTotal') -and !$src.Contains('DiceTriple'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
