# D29-TRADE (X29-10) diagnostics only. The window closing on an offer is the guard of Player.NativeTradeWindow: every
# action other than a request closes both windows and, unless it is a close, says "Trade offers are temporarily unavailable."
# Offers stay disabled: which 1056 actions and which 1008 kind the server must send so the partner sees an item, silver,
# CPs or the accept is not proven for 5987 [UNVERIFIED]. Each offer is now written to the play journal before the guard.
# Calls the real TradeOfferLine of the built Game server and reads the source. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-TRADE.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$playerType = $game.GetType('Albetros.Game.Player', $true)
$offer = $playerType.GetMethod('TradeOfferLine', $all)
function Line([int]$a, [uint32]$v, [bool]$open) { [string]$offer.Invoke($null, [object[]]@($a, $v, $open)) }

Check 'D29-TRADE an item offer is named with its uid and the open window' ((Line 6 4711 $true) -eq 'offer action=6 add_item value=4711 window=open guard=closed_window')
Check 'D29-TRADE silver, accept and CP offers carry their amount' ((Line 7 250000 $true).Contains(' silver value=250000 ') -and (Line 10 0 $true).Contains(' accept ') -and (Line 13 77 $true).Contains(' cp value=77 '))
Check 'D29-TRADE close and the unproven 16, 17, 18 are told apart' ((Line 2 0 $true).Contains(' close ') -and (Line 16 1 $true).Contains(' unknown ') -and (Line 18 1 $false).Contains('window=none guard=no_window'))

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs'))
$win = $src.Substring($src.IndexOf('internal void NativeTradeWindow(uint uid, int action)')); $win = $win.Substring(0, $win.IndexOf('public TeamClass Team'))
$log = $win.IndexOf('TradeOfferLine(action, uid'); $guard = $win.IndexOf('lock (persistenceGate)')
Check 'D29-TRADE every offer is journaled before the guard runs, and the journal can never stop the guard' ($log -gt 0 -and $log -lt $guard -and $win.Contains('catch { }'))
Check 'D29-TRADE the guard stays: both windows hide and offers are reported unavailable' ($win.Contains('other.Send(new TradePacket { Subtype = TradeType.HideTable, Target = UID });') -and $win.Contains('SendSystemMsg("Trade offers are temporarily unavailable.");'))
Check 'D29-TRADE no offer reaches the legacy asynchronous transfer' (-not $win.Contains('ProcessTradePacket') -and -not $win.Contains('CommitNativeTrade('))
$ph = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
$case = $ph.Substring($ph.IndexOf('#region 1056: Trade request')); $case = $case.Substring(0, $case.IndexOf('TradePacket receive = ptr;'))
Check 'D29-TRADE a 5987 session always stops at NativeTradeWindow before the legacy path' ($case.Contains('user.NativeTradeWindow(BitConverter.ToUInt32(packet, 4), action);') -and $case.Contains('break;'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
