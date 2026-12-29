# D29-PURE diagnostics only: Spear 560439 with Shield 900309 needs skill 10311 (Perseverance) on the server.
# The hand rules do not change. A HANDS_TRACE line now names skill 10311, class and reborn whenever a left-hand item is
# refused, taken off for a new right-hand weapon, or separated at login or when 10311 is lost.
# Calls the real HandsFit and HandsTraceLine of the built Game server. Starts no server, client or database.
# Why the owner's character had no 10311 at 01:26 stays [UNVERIFIED]: it needs the live database, which is not read here.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-D29-PURE.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
$eq = $game.GetTypes() | ? { $_.GetMethod('HandsTraceLine', $all) } | Select -First 1
$fit = $eq.GetMethod('HandsFit', $all); $line = $eq.GetMethod('HandsTraceLine', $all)
function Fit([uint32]$r, [uint32]$l, [bool]$p) { [bool]$fit.Invoke($null, [object[]]@($r, $l, $p)) }
function Trace([string]$why, [uint32]$r, [uint32]$l, [bool]$p) { [string]$line.Invoke($null, [object[]]@($why, $r, $l, $p, 2, 1, 0)) }

Check 'D29-PURE Spear 560439 with Shield 900309 fits only with skill 10311' ((Fit 560439 900309 $true) -and -not (Fit 560439 900309 $false))
Check 'D29-PURE a bow never takes a shield, even with 10311' (-not (Fit 500003 900309 $true))
Check 'D29-PURE a one-hander takes the shield without 10311, as before' (Fit 410339 900309 $false)
$no = Trace 'refused_left' 560439 900309 $false; $yes = Trace 'refused_left' 560439 900309 $true
Check "D29-PURE the trace shows the two-hander, the shield, 10311 missing and no fit ($no)" ($no -eq 'HANDS_TRACE refused_left right=560439 left=900309 two_hand=1 shield=1 skill_10311=0 class=2/1 reborn=0 fit=0')
Check "D29-PURE with 10311 the trace shows a fit ($yes)" ($yes.EndsWith(' skill_10311=1 class=2/1 reborn=0 fit=1'))

$src = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Structures\Equipment.cs'))
Check 'D29-PURE a refused left hand is traced before its refusal is set' ($src.Contains("TraceHands(`"refused_left`", right == null ? 0 : right.StaticID, item.StaticID);`r`n                                    MoveRefusal = HandsRefusal(") -or $src.Contains("TraceHands(`"refused_left`", right == null ? 0 : right.StaticID, item.StaticID);`n                                    MoveRefusal = HandsRefusal("))
Check 'D29-PURE a shield taken off for a new two-hander is traced' ($src.Contains('TraceHands("left_off_for_right", item.StaticID, other.StaticID);'))
Check 'D29-PURE login separation and losing 10311 are traced' ($src.Contains('TraceHands(losingPerseverance ? "separate_losing_10311" : "separate"'))
Check 'D29-PURE the hand rule is unchanged: a two-hander takes a shield only with 10311 and never beside a bow' ($src.Contains('return !bow && perseverance && Calculations.Items.IsShield(left);'))
Check 'D29-PURE the trace can never change an outcome' ($src.Contains('catch { } // Telemetry must never change an equipment outcome.'))

"$($count - $failed)/$count PASS"
if ($failed) { exit 1 }
