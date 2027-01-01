# SK3: Dash (1051) costs 20 stamina and is refused without it. Uses the built game server in build-next (or build); starts no server.
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot; $out = if (Test-Path "$repo\build-next\ClassicEvolution.Native\Albetros.Game.exe") { 'build-next' } else { 'build' }
$all = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'; $script:passed = 0; $script:total = 0
function Check([string]$name, $good) { $script:total++; if ($good) { $script:passed++ } else { "FAIL $name" } }
$game = [Reflection.Assembly]::LoadFrom("$repo\$out\ClassicEvolution.Native\Albetros.Game.exe")
$cost = $(try { $game.GetTypes() } catch { $_.Exception.GetBaseException().Types }) | Where-Object { $_ } | ForEach-Object { $_.GetMethod('StaminaOf', $all) } | Where-Object { $_ } | Select-Object -First 1
function Cost([int]$skill, [int]$row) { [int]$cost.Invoke($null, [object[]]@([uint16]$skill, [byte]$row)) }
Check 'Dash costs 20, whatever the row says' ((Cost 1051 0) -eq 20 -and (Cost 1051 7) -eq 20)
Check 'Poison Star keeps its 35 and every other skill its row' ((Cost 6002 0) -eq 35 -and (Cost 1045 20) -eq 20 -and (Cost 1046 20) -eq 20 -and (Cost 1000 0) -eq 0 -and (Cost 1050 0) -eq 0 -and (Cost 1052 0) -eq 0)
# The order inside ProcessDash: what refuses comes before the cost, the cost before the push and the step, and a step that fails gives it back.
$code = [IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Handlers\Attack\Handler.cs")
$dash = [regex]::Match($code, '(?s)private static void ProcessDash\(.*?\n        \}').Value
$places = 'RefuseKnife(user, 1051, "You do not have enough stamina.")', 'CanUseSkill(spell, user)', 'if (!DashFree(user.MapID, toX, toY)) return;', 'TryWearLeftHand(3)', 'TakeCost(spell, user)', 'hurt.TryTranslateNative(back)', 'user.TryTranslateNative(new Point(toX, toY))', 'user.Stamina + taken', 'new Packet.InteractPacket' | ForEach-Object { $dash.IndexOf($_, [StringComparison]::Ordinal) }
Check 'each step stands once and in its order' (@($places | Where-Object { $_ -lt 0 }).Count -eq 0 -and ($places -join ',') -eq (($places | Sort-Object) -join ','))
Check 'only the training map is free of stamina' ($dash -match 'user\.MapID != 1039 && user\.Stamina < spell\.UseStamina')
Check 'never a boss or a guard is pushed, and only to a free place' ($dash -match '!beast\.Boss && !IsGuard\(beast\)\) && DashFree\(user\.MapID, toX \+ stepX, toY \+ stepY\)')
Check 'the row goes through the one number' ([IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Database\SpellDatabase.cs") -match 'spell\.UseStamina = StaminaOf\(spell\.ID, reader\.ReadByte\("use_ep"\)\);')
"SK3=$script:passed/$script:total$(if ($script:passed -eq $script:total) { ' PASS' })"
if ($script:passed -ne $script:total) { exit 1 }
