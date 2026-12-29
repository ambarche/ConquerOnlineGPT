# D29-WAVE: AS2 BlisteringWave failed when the 11650 hit came about 192 ms after the bot read its answer (QA-20261229).
# Codex returned 5a656bec: BotPlayer.Do takes a new hit cursor for every command, so a hit between a reply and the next wait was lost.
# The new bot command "skillwait" casts once and waits on the cursor taken before the cast, up to a bounded deadline.
# Calls the real BotPlayer.SkillLanded and BotWorld.Wait of the built bot. Starts no bot, server, client or database.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-WAVE.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$bot = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\ClassicEvolution.Bot.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$hitType = $bot.GetType('BotHit', $true); $worldType = $bot.GetType('BotWorld', $true); $playerType = $bot.GetType('BotPlayer', $true)
$landed = $playerType.GetMethod('SkillLanded', $all)
$listType = [Collections.Generic.List`1].MakeGenericType($hitType)
function Hit([uint32]$from, [uint32]$to, [int]$skill, [uint32]$damage, [int]$action = 24) {
    $h = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($hitType)
    foreach ($v in @('From', $from), @('To', $to), @('Skill', $skill), @('Damage', $damage), @('Action', $action)) { $hitType.GetField($v[0], $all).SetValue($h, $v[1]) }
    $h
}
$own = [uint32]10000045; $stake = [uint32]100011
function Landed($list, [int]$cursor, [int]$skill = 11650, [uint32]$target = $stake) { [bool]$landed.Invoke($null, [object[]]@($list, $cursor, $own, $skill, $target)) }

$hits = [Activator]::CreateInstance($listType)
$hits.Add((Hit $own $stake 11650 453)); $cursor = $hits.Count
Check 'D29-WAVE a stale 11650 hit from before the cast does not count' (!(Landed $hits $cursor))
$hits.Add((Hit $own $stake 11660 1736))
Check 'D29-WAVE the MortalWound hit of the step before (11660) is not the wave' (!(Landed $hits $cursor))
$hits.Add((Hit $own 100012 11650 300)); $hits.Add((Hit 10000046 $stake 11650 300)); $hits.Add((Hit $own $stake 11650 0))
Check 'D29-WAVE a wave on another target, from another caster, or with no damage does not count' (!(Landed $hits $cursor))
$hits.Add((Hit $own $stake 11650 453))
Check 'D29-WAVE the fresh wave of this caster on the stake with damage counts' (Landed $hits $cursor)

# The gap: the hit arrives 192 ms after the cast, while the bot already waits on the same cursor.
$world = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($worldType)
$sync = New-Object object; $worldType.GetField('Sync', $all).SetValue($world, $sync)
$late = [Activator]::CreateInstance($listType); $worldType.GetField('Hits', $all).SetValue($world, $late)
$wait = $worldType.GetMethod('Wait', $all)
$code = @'
using System; using System.Threading; using System.Collections;
public static class D29WaveLate {
    public static Thread After(object sync, IList list, object hit, int ms) {
        var t = new Thread(() => { Thread.Sleep(ms); lock (sync) { list.Add(hit); Monitor.PulseAll(sync); } });
        t.IsBackground = true; t.Start(); return t;
    }
    public static Func<bool> Until(Func<IList, bool> test, IList list) { return () => test(list); }
}
'@
Add-Type -TypeDefinition $code
$test = [Func[Collections.IList, bool]] { param($l) [bool]$landed.Invoke($null, [object[]]@($l, 0, $own, 11650, $stake)) }
$clock = [Diagnostics.Stopwatch]::StartNew()
$t = [D29WaveLate]::After($sync, $late, (Hit $own $stake 11650 453), 192)
$got = [bool]$wait.Invoke($world, [object[]]@([D29WaveLate]::Until($test, $late), 2000)); $ms = $clock.ElapsedMilliseconds; $t.Join()
Check "D29-WAVE a hit 192 ms late is caught on the same cursor ($ms ms)" ($got -and $ms -ge 150 -and $ms -lt 1500)
$empty = [Activator]::CreateInstance($listType); $worldType.GetField('Hits', $all).SetValue($world, $empty)
$clock.Restart(); $none = [bool]$wait.Invoke($world, [object[]]@([D29WaveLate]::Until($test, $empty), 400)); $ms2 = $clock.ElapsedMilliseconds
Check "D29-WAVE an absent hit ends at the bounded deadline, no pass ($ms2 ms)" (!$none -and $ms2 -ge 350 -and $ms2 -lt 1500)

$p = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Bot\BotPlayer.cs'))
Check 'D29-WAVE skillwait casts once and waits at most 5 s on the cursor taken before the cast' ($p -match '(?s)case "skillwait":.{0,260}Math\.Min\(Number\(words, 3, 2000\), 5000u\);\s*Skill\(skill, target\);\s*World\.Wait\(\(\) => SkillLanded\(World\.Hits, hits, World\.Uid, skill, target\), limit\);')
$s = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Bot\BotStart.cs'))
Check 'D29-WAVE AS2 keeps its strict assertion: own hit on the stake, action 24, skill 11650, damage above 0' ($s.Contains('act(0,"AS2 BlisteringWave","^hit "+own+" to "+stake+" action=24 skill=11650 damage=[1-9]",cast("skillwait 11650 "+stake+" 2000"));'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
