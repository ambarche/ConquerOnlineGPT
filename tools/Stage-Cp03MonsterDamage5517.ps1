[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root='D:\CQ GPT'
$repo=Join-Path $root 'GIT-ConquerOnlineGPT\ConquerOnlineGPT'
$cp=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$original=Join-Path $root 'Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Calculations\Attack\PlayerToMonster.cs'
$inputRsp=Join-Path $cp 'Build-v3\WorldOverlay\Game.rsp'
$stage=Join-Path $cp 'Combat5517-LevelRule'
$utf=New-Object Text.UTF8Encoding($false)
if(!(Test-Path -LiteralPath $inputRsp)){throw 'WORLD_OVERLAY_RSP_MISSING'}
if((Get-FileHash -LiteralPath $original).Hash -ne '97327FD668289E48E957A953BA6A7A85E10EC1BB0F95AD2C0F07AF4AF4ADE9C2'){throw 'T02_ORIGINAL_SOURCE_CHANGED'}
$source=[IO.File]::ReadAllText($original)
$pattern='(?s)                var deltaLevel = attacker\.Level - attacked\.BaseMonster\.Level;\s*if \(deltaLevel > 3\)\s*\{\s*if \(deltaLevel >= 3 && deltaLevel <= 5\)\s*dmg \*= 1\.5;\s*else\s*\{\s*dmg \*= 1 \+ \(\.7 \* deltaLevel / 5\);\s*\}\s*\}'
$matches=[regex]::Matches($source,$pattern)
if($matches.Count -ne 2){throw "T02_LEVEL_BRANCH_COUNT_$($matches.Count)"}
# Two original same-form branches: MeleeDamage and ArcherDamage. Change only the first.
$replacement='                dmg = Zf5517PhysicalLevelAttack((int)dmg, attacker.Level, attacked.BaseMonster.Level);'
$source=$source.Substring(0,$matches[0].Index)+$replacement+$source.Substring($matches[0].Index+$matches[0].Length)
$anchor='        public static int MeleeDamage(Player attacker, Monster attacked, SpellInformation spell = null)'
if([regex]::Matches($source,[regex]::Escape($anchor)).Count -ne 1){throw 'T02_MELEE_ANCHOR_CHANGED'}
$helper=@'
        // zf5517 Battle System.cs CalcDamageUser2Monster/GetNameType:
        // attack-level cap 120; green-name threshold >=3; brackets 3-5,6-10,11-20,21+.
        internal static int Zf5517PhysicalLevelAttack(int attack, int attackerLevel, int monsterLevel)
        {
            int delta = Math.Min(attackerLevel, 120) - monsterLevel;
            if (delta >= 3 && delta <= 5) return (int)(attack * 1.5);
            if (delta > 5 && delta <= 10) return attack * 2;
            if (delta > 10 && delta <= 20) return (int)(attack * 2.5);
            if (delta > 20) return attack * 3;
            return attack;
        }
'@
$source=$source.Replace($anchor,($helper+[Environment]::NewLine+$anchor))
$null=New-Item -ItemType Directory -Path $stage -Force
$stagedFile=Join-Path $stage 'PlayerToMonster.cs'
[IO.File]::WriteAllText($stagedFile,$source,$utf)
$originalToken='"'+$original+'"'
$baseRsp=[IO.File]::ReadAllText($inputRsp)
if([regex]::Matches($baseRsp,[regex]::Escape($originalToken)).Count -ne 1){throw 'T02_RSP_ORIGINAL_SOURCE_NOT_FOUND'}
$build=Join-Path $stage 'Build'
$null=New-Item -ItemType Directory -Path $build -Force
$oldOut='/out:"'+(Join-Path $cp 'Build-v3\WorldOverlay\Albetros.Game.exe')+'"'
if([regex]::Matches($baseRsp,[regex]::Escape($oldOut)).Count -ne 1){throw 'T02_RSP_OUT_CHANGED'}
$baseRsp=$baseRsp.Replace($originalToken,'"'+$stagedFile+'"').Replace($oldOut,'/out:"'+(Join-Path $build 'Albetros.Game.exe')+'"')
$rsp=Join-Path $stage 'Game.rsp'
[IO.File]::WriteAllText($rsp,$baseRsp,$utf)
$receipt=[ordered]@{
 Unit='T02'
 Status='STAGED'
 OriginalSHA256=(Get-FileHash -LiteralPath $original).Hash
 PatchedSHA256=(Get-FileHash -LiteralPath $stagedFile).Hash
 Source='zfserver v2.5517/MsgServer/Structures/Battle System.cs lines 926-963'
 Rule='Physical melee level bracket only, original handler/wire unchanged; not promoted'
 Stage=$stage
}
$receipt|ConvertTo-Json -Depth 4|Set-Content -LiteralPath (Join-Path $stage 'T02-result.json') -Encoding UTF8
Write-Output "T02_STAGE_PASS $($receipt.PatchedSHA256)"
