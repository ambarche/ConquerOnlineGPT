# D29-EVENTS (X29-07 and X29-02): Flame Stones are silent while FlameLit is closed; a stale Freeze War answer enrolls nobody.
# Calls the real NpcServices and Handler methods of the built Game server. Starts no server, client or database.
# Closing the client's Yes/No box itself has no known 5987 server message: [UNVERIFIED]. The server already forgets the question.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-EVENTS.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$services = $game.GetType('Albetros.Game.NpcServices', $true)
$silent = $services.GetMethod('FlameStoneSilent', $all); $change = $services.GetMethod('ChangeFlame', $all); $talk = $services.GetMethod('TalkFlameLit', $all)
$now = [datetime]::Now
function Quiet([uint32]$npc) { [bool]$silent.Invoke($null, [object[]]@($npc, $now)) }
# A null player proves the early return: anything past it reads the player.
function Talks([uint32]$npc, [uint32]$option) { try { [void]$talk.Invoke($null, [object[]]@($null, $npc, $option)); 'silent' } catch { 'talks' } }

[void]$change.Invoke($null, [object[]]@($false, $now))
$closed = @(4453..4462 | Where-Object { !(Quiet $_) })
Check "D29-EVENTS all ten Flame Stones are silent while FlameLit is closed ($closed)" ($closed.Count -eq 0)
Check 'D29-EVENTS a closed stone opens no page and moves no rune, on any option' ((Talks 4456 0) -eq 'silent' -and (Talks 4456 1) -eq 'silent' -and (Talks 4462 0) -eq 'silent')
Check 'D29-EVENTS FlameTaoist still explains the event while it is closed' (!(Quiet 4452) -and (Talks 4452 0) -eq 'talks')
Check 'D29-EVENTS other NPCs are not touched' (!(Quiet 4451) -and !(Quiet 4463))
[void]$change.Invoke($null, [object[]]@($true, $now))
$open = @(4453..4462 | Where-Object { Quiet $_ })
Check "D29-EVENTS while FlameLit is open every stone answers again ($open)" ($open.Count -eq 0 -and (Talks 4456 0) -eq 'talks')
[void]$change.Invoke($null, [object[]]@($false, $now.AddSeconds(1)))
Check 'D29-EVENTS closing the event again makes the stones silent again' (Quiet 4453)

# X29-02: an answer to a cleared invitation enrolls nobody, also when the next signup is open.
$handler = $game.GetType('Albetros.Game.Handler', $true); $kernel = $game.GetType('Albetros.Game.Kernel', $true)
$answer = $handler.GetMethod('AnswerMatchInvitation', $all); $clear = $handler.GetMethod('ClearMatchInvitations', $all)
$invite = [uint32]$handler.GetField('EventInvitation', $all).GetValue($null)
$playerType = $game.GetType('Albetros.Game.Player', $true)
$p = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($playerType); $p.UID = [uint32]10000950
[void]$kernel.GetField('Clients', $all).GetValue($null).TryAdd($p.UID, $p)
$progress = $kernel.GetField('EventInProgress', $all); $was = $progress.GetValue($null); $progress.SetValue($null, $true)
try {
    $p.LastNPC = $invite
    [void]$clear.Invoke($null, @())
    $stale = [bool]$answer.Invoke($null, [object[]]@($p, [byte]1))
    Check 'D29-EVENTS a Yes to a cleared invitation enrolls nobody' (!$stale -and $p.LastNPC -eq 0)
    $p.LastNPC = $invite
    $fresh = [bool]$answer.Invoke($null, [object[]]@($p, [byte]1)); $p.LastNPC = $invite
    $twice = [bool]$answer.Invoke($null, [object[]]@($p, [byte]1))
    Check 'D29-EVENTS a fresh Yes enrolls once, a second Yes of the same player does not' ($fresh -and !$twice)
} finally { $progress.SetValue($null, $was); [void]$clear.Invoke($null, @()) }
$c = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Commands.cs'))
Check 'D29-EVENTS start, cancel and too-few-players paths all clear the invitations' (([regex]::Matches($c, 'ClearMatchInvitations\(\);')).Count -ge 2 -and $c -match '(?s)private static void StartSignupMatch.{0,200}ClearMatchInvitations\(\);\s*OpenMatch\(start\);')

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
