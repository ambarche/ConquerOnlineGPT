# SK3: Dash (1051) costs 20 stamina and is refused without it. Uses the built game server in build-next (or build); starts no server.
param($Caster)
$ErrorActionPreference = 'Stop'
# Test-NativeItems supplies its connected RS1 player, spell table and loaded maps.
if ($Caster) {
    $process = $attackV1.GetMethod('ProcessDash',$all)
    $packet = [Activator]::CreateInstance($process.GetParameters()[0].ParameterType)
    $id = [uint16]1051
    $row = New-Raw $cross73.GetType()
    $row.ID = $id
    $row.UseStamina = $table73.GetMethod('StaminaOf',$all).Invoke($null,@($id,[byte]0))
    $ranks = [Activator]::CreateInstance($r73[[uint16]11980].GetType())
    [void]$ranks.Add([byte]0,$row)
    if (!$r73.Add($id,$ranks)) { throw 'SK3 needs an unused spell slot' }
    try {
        $Caster.Skills.Add($id,[Activator]::CreateInstance($progress,@($id,[uint16]0,[uint32]0)))
        $Caster.Name = 'DashTest'
        foreach ($field in ($listsEV3 + '_screenMonster')) {
            Set-Field $Caster $field ([Activator]::CreateInstance((Find-Field $playerType $field).FieldType))
        }
        # Reflection emits a null for each void call. Check expects just the final Boolean.
        function Cast-Dash { [void]$process.Invoke($null,[object[]]@($packet.PSObject.BaseObject,$Caster.PSObject.BaseObject)) }
        $Caster.Map = [Activator]::CreateInstance($floorMap,@([uint32]1002,[uint32]1002))
        $Caster.Stamina = 19
        $before = [Albetros.Core.Native]::timeGetTime().AddMilliseconds(-1000)
        $Caster.lastTalk = $before
        $Caster.X = 0; $Caster.Y = 0; $packet.TargetId = 2
        Cast-Dash
        if (!$Caster.lastTalk.Equals($before)) { throw 'SK3 reported stamina at a wall' }
        $Caster.X = 299; $Caster.Y = 278; $packet.TargetId = 6
        Cast-Dash
        if ($Caster.lastTalk.Equals($before) -or $Caster.X -ne 299 -or $Caster.Stamina -ne 19) { throw 'SK3 refusal' }
        $Caster.Stamina = 20
        $Caster.AddFlag1('Ghost')
        Cast-Dash
        if ($Caster.X -ne 299 -or $Caster.Stamina -ne 20) { throw 'SK3 failed step refund' }
        $Caster.RemoveFlag1('Ghost')
        Cast-Dash
        if ($Caster.X -ne 300 -or $Caster.Stamina -ne 0) { throw 'SK3 paid step' }
        $Caster.Map = [Activator]::CreateInstance($floorMap,@([uint32]1039,[uint32]1039))
        $Caster.MapID = 1039
        $walls = $newMaps[1039]
        :tile for ($y=1; $y -lt $walls.Height; $y++) {
            for ($x=2; $x -lt $walls.Width; $x++) {
                if ($walls.Check($x,$y) -and $walls.Check(($x-1),$y)) { break tile }
            }
        }
        if ($y -ge $walls.Height) { throw 'SK3 needs two adjacent training tiles' }
        $Caster.X = $x-1; $Caster.Y = $y
        Cast-Dash
        if ($Caster.X -ne $x -or $Caster.Stamina -ne 0) { throw 'SK3 training step' }
    } finally { [void]$r73.Remove($id) }
    return $true
}
$repo = Split-Path $PSScriptRoot; $out = if (Test-Path "$repo\build-next\ClassicEvolution.Native\Albetros.Game.exe") { 'build-next' } else { 'build' }
$all = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'; $script:passed = 0; $script:total = 0
function Check([string]$name, $good) { $script:total++; if ($good) { $script:passed++ } else { "FAIL $name" } }
$game = [Reflection.Assembly]::LoadFrom("$repo\$out\ClassicEvolution.Native\Albetros.Game.exe")
$cost = $(try { $game.GetTypes() } catch { $_.Exception.GetBaseException().Types }) | Where-Object { $_ } | ForEach-Object { $_.GetMethod('StaminaOf', $all) } | Where-Object { $_ } | Select-Object -First 1
function Cost([int]$skill, [int]$row) { [int]$cost.Invoke($null, [object[]]@([uint16]$skill, [byte]$row)) }
Check 'Dash costs 20, whatever the row says' ((Cost 1051 0) -eq 20 -and (Cost 1051 7) -eq 20)
Check 'Poison Star keeps its 35 and every other skill its row' ((Cost 6002 0) -eq 35 -and (Cost 1045 20) -eq 20 -and (Cost 1046 20) -eq 20 -and (Cost 1000 0) -eq 0 -and (Cost 1050 0) -eq 0 -and (Cost 1052 0) -eq 0)
$movable = $game.GetType('Albetros.Game.AttackProcessor').GetMethod('DashMovable',$all)
$mob = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($game.GetType('Albetros.Game.Monster'))
$normal = $movable.Invoke($null,@($mob))
$mob.Boss = $true
$boss = $movable.Invoke($null,@($mob))
$mob.Boss = $false
$info = $mob.BaseMonster; $info.Mesh = 900; $mob.BaseMonster = $info
Check 'ordinary monsters move but bosses and guards stay' ($normal -and !$boss -and !$movable.Invoke($null,@($mob)))
$code = [IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Handlers\Attack\Handler.cs")
$dash = [regex]::Match($code, '(?s)private static void ProcessDash\(.*?\n        \}').Value
$places = 'if (!DashFree(user.MapID, toX, toY)) return;', 'CanUseSkill(spell, user)', 'RefuseKnife(user, 1051, "You do not have enough stamina.")', 'TryWearLeftHand(3)', 'TakeCost(spell, user)', 'hurt.TryTranslateNative(back)', 'user.TryTranslateNative(new Point(toX, toY))', 'user.Stamina + taken', 'new Packet.InteractPacket' | ForEach-Object {
    $hits = [regex]::Matches($dash,[regex]::Escape($_))
    if ($hits.Count -eq 1) { $hits[0].Index } else { -1 }
}
Check 'each step stands once and in its order' (@($places | Where-Object { $_ -lt 0 }).Count -eq 0 -and ($places -join ',') -eq (($places | Sort-Object) -join ','))
Check 'only the training map is free of stamina' ($dash.Contains('user.Map.ID != 1039 && user.Stamina < spell.UseStamina'))
Check 'only push movable targets to free tiles' ($dash.Contains('DashMovable(target) && DashFree(user.MapID, toX + stepX, toY + stepY)'))
Check 'a completed push stays paid' ($dash.Contains('if (!pushed && taken > 0) user.Stamina ='))
Check 'the row goes through the one number' ([IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Game\Database\SpellDatabase.cs") -match 'spell\.UseStamina = StaminaOf\(spell\.ID, reader\.ReadByte\("use_ep"\)\);')
"SK3=$script:passed/$script:total$(if ($script:passed -eq $script:total) { ' PASS' })"
if ($script:passed -ne $script:total) { exit 1 }
