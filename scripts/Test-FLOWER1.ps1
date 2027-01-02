# FLOWER1: the sign of a flower rank before and after a command. Runs PacketHandler.StripFlowerSign of the built game
# server (build-next, or build) on lines as the 5987 client sends them, and checks that case 1004 calls it before its
# checks. Starts no server. Run with 32-bit PowerShell (SysWOW64).
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot; $out = if (Test-Path "$repo\build-next\ClassicEvolution.Native\Albetros.Game.exe") { 'build-next' } else { 'build' }
$all = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'; $script:passed = 0; $script:total = 0
function Check([string]$name, $good) { $script:total++; if ($good) { $script:passed++; "PASS FLOWER1 $name" } else { "FAIL FLOWER1 $name" } }
$game = [Reflection.Assembly]::LoadFrom("$repo\$out\ClassicEvolution.Native\Albetros.Game.exe")
$strip = $game.GetType('Albetros.Game.PacketHandler', $true).GetMethod('StripFlowerSign', $all)
Check 'PacketHandler.StripFlowerSign is there' ($null -ne $strip)
function S([string]$w) { [string]$strip.Invoke($null, [object[]]@($w)) }
foreach ($n in 64..67) { Check "a command in the sign #$n comes out plain" ((S "#$n/map 527 328 1762#$n") -eq '/map 527 328 1762') }
Check 'a command with only the first sign comes out plain' ((S '#67/heal') -eq '/heal')
Check 'a space before the closing sign goes too' ((S '#65/level 140 #65') -eq '/level 140')
Check 'only one sign comes off at each end' ((S '#67/say #67#67') -eq '/say #67')
Check 'talk with flowers keeps them' ((S '#67hello#67') -eq '#67hello#67' -and (S '#67 /map#67') -eq '#67 /map#67')
Check 'other signs are not touched' ((S '#63/map 1 1 1002#63') -eq '#63/map 1 1 1002#63' -and (S '#68/map#68') -eq '#68/map#68' -and (S '#7/map') -eq '#7/map')
Check 'a plain command and empty words stay as they are' ((S '/map 300 278 1002') -eq '/map 300 278 1002' -and (S '') -eq '' -and $null -eq $strip.Invoke($null, [object[]]::new(1)) -and (S '#67/') -eq '/')
$code = [IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Packet\PacketHandler.cs")
Check 'case 1004 takes the sign off before its checks' ($code -match '(?s)if \(String\.IsNullOrEmpty\(received\.Words\)\) return;\s*received\.Words = StripFlowerSign\(received\.Words\); // FLOWER1\s*if \(System\.Threading\.Interlocked\.Increment\(ref nativeChatTraceCount\) <= 32\)')
"FLOWER1=$script:passed/$script:total" + $(if ($script:passed -eq $script:total) { ' PASS' } else { ' FAIL' })
if ($script:passed -ne $script:total) { exit 1 }
