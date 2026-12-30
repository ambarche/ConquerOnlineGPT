# D29-CONF (CF2 part 2) regression: the Confiscator lists of the 5987 client. The client appends every message 1034,
# also for an id it already shows (owner log 27 Dec 02:49-02:55 UTC), so the server sends each detention at most once
# per login and also remembers closed ids. Bag action 1009/34 is Canyon's DetainRewardClose, which Canyon answers with
# nothing (MsgItem.cs 1000); the server does the same. Calls the real Confiscator Session of the built Game server and
# reads the source. Not covered: one debit and one reward against a database, full bag, the seven-day boundary in a
# real round and whether the 5987 preview stays closed when the list is empty [UNVERIFIED]. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-CONF.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$session = $game.GetTypes() | ? { $_.Name -eq 'Session' -and $_.GetMethod('SendOnce', $all) } | Select -First 1
$send = $session.GetMethod('SendOnce', $all); $close = $session.GetMethod('Close', $all)
$script:sent = 0
$action = [Action]{ $script:sent++ }
$s = [Activator]::CreateInstance($session, $true)
$a = [bool]$send.Invoke($s, @([uint32]5, $action)); $b = [bool]$send.Invoke($s, @([uint32]5, $action)); $c = [bool]$send.Invoke($s, @([uint32]5, $action))
Check "D29-CONF one entry is sent once, however often the window is opened ($a $b $c, sent $($script:sent))" ($a -and -not $b -and -not $c -and $script:sent -eq 1)
$d = [bool]$send.Invoke($s, @([uint32]6, $action))
Check "D29-CONF another entry is still sent ($d, sent $($script:sent))" ($d -and $script:sent -eq 2)
[void]$close.Invoke($s, @([uint32]7)); $e = [bool]$send.Invoke($s, @([uint32]7, $action))
Check "D29-CONF a closed id (redeemed or claimed) is never sent again in that login ($e, sent $($script:sent))" (-not $e -and $script:sent -eq 2)
$fresh = [Activator]::CreateInstance($session, $true); $f = [bool]$send.Invoke($fresh, @([uint32]5, $action))
Check "D29-CONF a new login starts a new list ($f)" ($f -and $script:sent -eq 3)
$boom = [Action]{ throw 'send failed' }; $g = $null; try { $g = $send.Invoke($s, @([uint32]8, $boom)) } catch { }
$h = [bool]$send.Invoke($s, @([uint32]8, $action))
Check "D29-CONF a send that fails is not marked as shown, so it can be sent again ($h)" ($h)

$npc = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Npc.cs'))
Check 'D29-CONF every list line goes through SendOnce' ($npc.Contains('if (!to.DetainedList.SendOnce(kept.Id, () => to.Send(Frame(kept, item, hunter, Database.UnixNow())))) return false;'))
$ph = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs'))
$run = $ph.Substring($ph.IndexOf('private void RunNativeItem(ItemPacket request, byte[] frame)')); $run = $run.Substring(0, $run.IndexOf('user.TraceHandshake("native_item_unsupported"'))
Check 'D29-CONF bag action 34 (DetainRewardClose) gets no answer from the server, as in Canyon' (-not $run.Contains('case (ItemAction)34') -and -not $run.Contains('DetainRewardClose'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
