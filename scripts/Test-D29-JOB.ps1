# D29-JOB (RM1 and ST0). RM1: the Monk teacher HeadAbbot 8314 is neither shown nor answers, for anybody, GM included;
# a GM keeps /job. ST0: the 24 city statues (kind 26, client furniture) say nothing and run no script when clicked.
# Not done here: the banners of the three closed classes are part of client map 1004 and need a staged client copy
# through the update folder [UNVERIFIED which tile is which]. Calls the real Npc.DecorationStatue and
# ClosedClasses.Teacher of the built Game server and reads the source. Starts no server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-JOB.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$npc = $game.GetTypes() | ? { $_.GetMethod('DecorationStatue', $all) } | Select -First 1
$closed = $game.GetTypes() | ? { $_.Name -eq 'ClosedClasses' } | Select -First 1
function Statue([uint32]$id) { [bool]$npc.GetMethod('DecorationStatue', $all).Invoke($null, @($id)) }

$statues = @(5336..5341) + @(5344..5349) + @(5352..5357) + @(5360..5365)
$yes = @($statues | ? { Statue $_ }).Count
Check "D29-JOB all 24 city statues are decoration ($yes of 24)" ($yes -eq 24)
$near = @(5335, 5342, 5343, 5350, 5351, 5358, 5359, 5366, 4450, 8314) | ? { Statue $_ }
Check "D29-JOB neighbours and real NPCs are not statues ($($near -join ','))" ($near.Count -eq 0)
Check 'D29-JOB HeadAbbot 8314 is the closed teacher' ([bool]$closed.GetMethod('Teacher', $all).Invoke($null, @([uint32]8314)) -and -not [bool]$closed.GetMethod('Teacher', $all).Invoke($null, @([uint32]10022)))

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Npc.cs'))
$talk = $src.Substring($src.IndexOf('public static void Npc(Player user, uint npcID, uint linkBack)')); $talk = $talk.Substring(0, $talk.IndexOf('RUNSCRIPT:'))
$first = $talk.IndexOf('if (DecorationStatue(npcID)) return;'); $any = $talk.IndexOf('user.Send(')
Check 'D29-JOB a statue returns before any page, send or script' ($first -gt 0 -and ($any -lt 0 -or $first -lt $any))
$playerType = $game.GetType('Albetros.Game.Player', $true); $handler = $game.GetType('Albetros.Game.Handler', $true)
$talkNpc = $handler.GetMethod('Npc', $all, $null, [Type[]]@($playerType, [uint32], [uint32]), $null)
$permType = $playerType.GetField('Permission', $all).FieldType
function Click([uint32]$id, [string]$perm) { $p = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($playerType); $playerType.GetField('Permission', $all).SetValue($p, [Enum]::Parse($permType, $perm)); $playerType.GetField('LastNPC', $all).SetValue($p, [uint32]77); try { [void]$talkNpc.Invoke($null, [object[]]@($p, $id, [uint32]0)) } catch { }; [uint32]$playerType.GetField('LastNPC', $all).GetValue($p) }
$plain = Click 8314 'Player'; $gm = Click 8314 'GM'; $open = Click 10022 'Player'; $openGm = Click 10022 'GM'
Check "D29-JOB HeadAbbot 8314 returns before anything, for a player and a GM: no page and no trace ($plain, $gm stay 77)" ($plain -eq 77 -and $gm -eq 77)
Check "D29-JOB an enabled teacher (TrojanStar 10022) is still entered, for a player and a GM ($open, $openGm)" ($open -eq 10022 -and $openGm -eq 10022)
Check 'D29-JOB the teacher is no longer part of the generic unavailable page' ($talk.IndexOf('if (Structures.ClosedClasses.Teacher(npcID)) return;') -ge 0 -and $talk.IndexOf('if (Structures.ClosedClasses.Teacher(npcID)) return;') -lt $talk.IndexOf('user.LastNPC = npcID;') -and -not $talk.Contains('Structures.ClosedClasses.Teacher(npcID) ||'))
$player = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Objects\Player.cs'))
Check 'D29-JOB the teacher is shown to nobody: no GM exception in the screen' ($player.Contains('if (rolenpc.UID != UID && !Structures.ClosedClasses.Teacher(rolenpc.UID))') -and -not $player.Contains('Teacher(rolenpc.UID) || Structures.ClosedClasses.Open(this)'))
Check 'D29-JOB a GM still has /job: ClosedClasses.Open keeps the GM' ($src.Length -gt 0 -and [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Structures\Itemtype.cs')).Contains('internal static bool Open(Player user) { return !Closed || user.Permission == Albetros.Core.Enum.PlayerPermission.GM; }'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
