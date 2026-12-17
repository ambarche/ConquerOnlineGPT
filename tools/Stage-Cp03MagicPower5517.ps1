[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root='D:\CQ GPT'
$cp=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$previous=Join-Path $cp 'Combat5517-Respawn5517'
$physical=Join-Path $cp 'Combat5517-LevelRule'
$stage=Join-Path $cp 'Combat5517-MagicPower'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object Text.UTF8Encoding($false)
$source=Join-Path $physical 'PlayerToMonster.cs'
$physicalReceipt=Get-Content -LiteralPath (Join-Path $physical 'T02-result.json') -Raw|ConvertFrom-Json
if((Get-FileHash -LiteralPath $source).Hash -ne $physicalReceipt.PatchedSHA256){throw 'T18_PHYSICAL_SOURCE_PIN_CHANGED'}
$text=[IO.File]::ReadAllText($source)
$from=$text.IndexOf('        public static int MagicDamage(SpellInformation spell, Player attacker, Monster attacked)')
$until=$text.IndexOf('        public static int ArcherDamage(', $from)
if($from -lt 0 -or $until -lt $from){throw 'T18_MAGIC_SCOPE_NOT_FOUND'}
$method=$text.Substring($from,$until-$from)
$pattern='double dmg = attacker\.MagicAttack;\s*dmg \+= spell\.Power;'
if([regex]::Matches($method,$pattern).Count -ne 1){throw 'T18_MAGIC_EXPRESSION_CHANGED'}
$method=[regex]::Replace($method,$pattern,'double dmg = Zf5517SpellMagicAttack(attacker.MagicAttack, spell.Power);')
$helper=@'
        // zf5517 CalcMagicPower: QueryPower >30000 is encoded %; else flat bonus.
        // MagicDefense/reduction are deliberately NOT faked by this partial overlay.
        internal static int Zf5517SpellMagicAttack(int attack, int power)
        {
            if (power < 0 || power > ushort.MaxValue)
                throw new ArgumentOutOfRangeException("power");
            if (power > 30000)
                return (int)(attack * ((power - 30000) / 100f));
            return attack + (short)power;
        }
'@
$text=$text.Substring(0,$from)+$helper+[Environment]::NewLine+$method+$text.Substring($until)
$null=New-Item -Path (Join-Path $stage 'Build') -ItemType Directory -Force
$staged=Join-Path $stage 'PlayerToMonster.cs'
[IO.File]::WriteAllText($staged,$text,$utf)
$rsp=[IO.File]::ReadAllText((Join-Path $previous 'Game.rsp'))
$originalToken='"'+$source+'"'
$oldOutput='/out:"'+(Join-Path $previous 'Build\Albetros.Game.exe')+'"'
if([regex]::Matches($rsp,[regex]::Escape($originalToken)).Count -ne 1 -or
   [regex]::Matches($rsp,[regex]::Escape($oldOutput)).Count -ne 1){throw 'T18_RSP_CONTRACT_CHANGED'}
$rsp=$rsp.Replace($originalToken,'"'+$staged+'"').Replace($oldOutput,'/out:"'+(Join-Path $stage 'Build\Albetros.Game.exe')+'"')
$rspPath=Join-Path $stage 'Game.rsp'
[IO.File]::WriteAllText($rspPath,$rsp,$utf)
$buildLines=@(& $compiler '/noconfig' ('@'+$rspPath) 2>&1)
if($LASTEXITCODE -ne 0){$buildLines|Select-Object -Last 14;throw 'T18_GAME_COMPILE_FAILED'}
$game=Join-Path $stage 'Build\Albetros.Game.exe'
if(!(Test-Path -LiteralPath $game)){throw 'T18_GAME_MISSING'}
$hPattern='(?ms)^        internal static int Zf5517SpellMagicAttack\(int attack, int power\)\s*\{.*?^        \}'
$extracted=[regex]::Matches($text,$hPattern)
if($extracted.Count -ne 1){throw 'T18_HELPER_EXTRACT_FAILED'}
$tests=@'
class Fixture {
 static int count;
 static void Check(int actual,int expected,string name) {
  if(actual!=expected)throw new Exception(name+" "+actual+" != "+expected);count++;
 }
 static int Main() {
  try {
   Check(Albetros.Game.Calculations.Damage.Zf5517SpellMagicAttack(100,0),100,"flat_zero");
   Check(Albetros.Game.Calculations.Damage.Zf5517SpellMagicAttack(100,1500),1600,"flat_1500");
   Check(Albetros.Game.Calculations.Damage.Zf5517SpellMagicAttack(100,30000),30100,"flat_boundary");
   Check(Albetros.Game.Calculations.Damage.Zf5517SpellMagicAttack(100,30001),1,"encoded_001");
   Check(Albetros.Game.Calculations.Damage.Zf5517SpellMagicAttack(100,30050),50,"encoded_half");
   Check(Albetros.Game.Calculations.Damage.Zf5517SpellMagicAttack(101,30050),50,"truncate");
   Check(Albetros.Game.Calculations.Damage.Zf5517SpellMagicAttack(100,30100),100,"encoded_one");
   Check(Albetros.Game.Calculations.Damage.Zf5517SpellMagicAttack(100,35000),5000,"encoded_fifty");
   Console.WriteLine("T18_ZF5517_MAGIC_POWER_PASS "+count);return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
 }
}
'@
$fixtureSource=Join-Path $stage 'MagicPowerFixture.cs'
$fixtureExe=Join-Path $stage 'MagicPowerFixture.exe'
[IO.File]::WriteAllText($fixtureSource,("using System;"+[Environment]::NewLine+
    "namespace Albetros.Game.Calculations { public partial class Damage {"+
    [Environment]::NewLine+$extracted[0].Value+[Environment]::NewLine+"} }"+
    [Environment]::NewLine+$tests),$utf)
$fixtureBuild=@(& $compiler '/noconfig' '/target:exe' ('/out:'+$fixtureExe) $fixtureSource 2>&1)
if($LASTEXITCODE -ne 0){$fixtureBuild|Select-Object -Last 12;throw 'T18_FIXTURE_COMPILE_FAILED'}
$result=@(& $fixtureExe 2>&1)
if($LASTEXITCODE -ne 0 -or $result -notcontains 'T18_ZF5517_MAGIC_POWER_PASS 8'){$result|Select-Object -Last 12;throw 'T18_FIXTURE_FAILED'}
$receipt=[ordered]@{Unit='T18';Status='PASS';Scope='zf5517 conditional magic spell QueryPower only';CumulativeGameBuild='PASS';Warnings=@($buildLines|Where-Object {$_ -match ': warning CS\d+'}).Count;Fixture='PASS:8';GameSHA256=(Get-FileHash -LiteralPath $game).Hash;StagedSourceSHA256=(Get-FileHash -LiteralPath $staged).Hash;MagicDefense='UNVERIFIED';RuntimePromotion='NOT_PERFORMED';NativeClient='UNCHANGED'}
[IO.File]::WriteAllText((Join-Path $stage 'T18-result.json'),($receipt|ConvertTo-Json -Depth 3),$utf)
Write-Output "T18_ZF5517_MAGIC_BUILD_AND_FIXTURE_PASS_8"
