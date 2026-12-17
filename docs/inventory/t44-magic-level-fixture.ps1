$ErrorActionPreference='Stop'
$zf='D:\CQ GPT\OpenConquerEmulator5517-Evaluation\zfserver v2.5517\MsgServer\Structures\Battle System.cs'
$al='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\Combat5517-MagicPower\PlayerToMonster.cs'
$a=[IO.File]::ReadAllText($zf);$b=[IO.File]::ReadAllText($al)
foreach($needle in @('CalcDamageUser2Monster(nDamage, nDef, pAtker.Level, pTarget.Level)','if (nAtkLev > 120)','nDeltaLev >= 3','nDeltaLev <= 5','nDeltaLev <= 10','nDeltaLev <= 20','nAtk *= 3')){if(-not $a.Contains($needle)){throw "zf mapping changed: $needle"}}
foreach($needle in @('var deltaLevel = attacker.Level - attacked.BaseMonster.Level','if (deltaLevel > 3)','dmg *= 1.5','dmg *= 1 + (.6 * deltaLevel / 5)','else','dmg *= 3')){if(-not $b.Contains($needle)){throw "Albetros mapping changed: $needle"}}
function ZfFactor([int]$atk,[int]$monster){$delta=[Math]::Min($atk,120)-$monster;if($delta -ge 3 -and $delta -le 5){return 1.5};if($delta -gt 5 -and $delta -le 10){return 2.0};if($delta -gt 10 -and $delta -le 20){return 2.5};if($delta -gt 20){return 3.0};return 1.0}
function AlFactor([int]$atk,[int]$monster){$delta=$atk-$monster;if($delta -gt 3){if($delta -ge 3 -and $delta -le 5){return 1.5};return 1+(.6*$delta/5)};return 1.0}
$cases=@(@(102,100,1.0,1.0),@(103,100,1.5,1.0),@(104,100,1.5,1.5),@(105,100,1.5,1.5),@(106,100,2.0,1.72),@(110,100,2.0,2.2),@(111,100,2.5,2.32),@(120,100,2.5,3.4),@(121,100,2.5,3.52),@(130,110,2.0,3.4))
$count=0;foreach($c in $cases){$z=ZfFactor $c[0] $c[1];$a1=AlFactor $c[0] $c[1];if([math]::Abs($z-$c[2]) -gt .000001 -or [math]::Abs($a1-$c[3]) -gt .000001){throw "Mismatch $($c[0]) $($c[1]): $z $a1"};$count++}
"T44_BOUNDARY_PASS=$count; source anchors validated; magic parity unresolved"