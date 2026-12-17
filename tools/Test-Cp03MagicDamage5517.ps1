[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$src=Join-Path $cp 'Combat5517-MagicPower\PlayerToMonster.cs'
$rsp=Join-Path $cp 'Combat5517-Portal5517\Game.rsp'
$stage=Join-Path $cp 'Combat5517-MagicDamageFixture'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object Text.UTF8Encoding($false)
if((Get-FileHash -LiteralPath $src).Hash -ne '38AE3227D0DD065AD9A674818C5BA87A08EF2C54D0CCFD9B3CB8350030F74C1A'){throw 'T30_MAGIC_SOURCE_CHANGED'}
if(!([IO.File]::ReadAllText($rsp)).Contains('"'+$src+'"')){throw 'T30_NOT_CUMULATIVE_SOURCE'}
$body=[IO.File]::ReadAllText($src)
$h=[regex]::Matches($body,'(?ms)^        internal static int Zf5517SpellMagicAttack\(int attack, int power\)\s*\{.*?^        \}')
$m=[regex]::Matches($body,'(?ms)^        public static int MagicDamage\(SpellInformation spell, Player attacker, Monster attacked\)\s*\{.*?^        \}')
if($h.Count -ne 1 -or $m.Count -ne 1){throw 'T30_EXTRACT_FAILED'}
$tests=@'
public class Player { public int MagicAttack, Level;public double PhoenixPercentage; }
public class MonsterBase { public int Level; }
public class Monster { public bool Boss;public MonsterBase BaseMonster=new MonsterBase(); }
public class SpellInformation { public int Power, Percent; }
class Fixture {
 static int count;
 static void Check(int got,int expected,string label) {
  if(got!=expected)throw new Exception(label+": "+got+" != "+expected);count++;
 }
 static int Main(){
  try {
   var a=new Player{MagicAttack=100,Level=10};
   var m=new Monster{BaseMonster=new MonsterBase{Level=10}};
   Check(Albetros.Game.Calculations.Damage.MagicDamage(new SpellInformation{Power=20,Percent=100},a,m),120,"flat_add");
   Check(Albetros.Game.Calculations.Damage.MagicDamage(new SpellInformation{Power=30050,Percent=100},a,m),50,"encoded_half");
   Check(Albetros.Game.Calculations.Damage.MagicDamage(new SpellInformation{Power=30100,Percent=100},a,m),100,"encoded_full");
   m.Boss=true;Check(Albetros.Game.Calculations.Damage.MagicDamage(new SpellInformation{Power=0,Percent=100},a,m),300,"boss_multiplier");
   m.Boss=false;a.Level=14;Check(Albetros.Game.Calculations.Damage.MagicDamage(new SpellInformation{Power=0,Percent=100},a,m),150,"level_delta4");
   a.Level=16;Check(Albetros.Game.Calculations.Damage.MagicDamage(new SpellInformation{Power=0,Percent=100},a,m),172,"level_delta6");
   a.Level=10;Check(Albetros.Game.Calculations.Damage.MagicDamage(new SpellInformation{Power=0,Percent=0},a,m),0,"miss");
   a.PhoenixPercentage=0.1;Check(Albetros.Game.Calculations.Damage.MagicDamage(new SpellInformation{Power=0,Percent=100},a,m),110,"phoenix_percent");
   a.MagicAttack=0;a.PhoenixPercentage=0;Check(Albetros.Game.Calculations.Damage.MagicDamage(new SpellInformation{Power=0,Percent=100},a,m),1,"min_damage");
   Console.WriteLine("T30_SOURCE_MAGIC_DAMAGE_PASS "+count);return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
 }
}
'@
$null=New-Item -ItemType Directory -Path $stage -Force
$fixtureSource=Join-Path $stage 'MagicDamageExtractedFixture.cs'
$fixtureExe=Join-Path $stage 'MagicDamageExtractedFixture.exe'
$all='using System;'+[Environment]::NewLine+
    'namespace Albetros.Game.Calculations { public partial class Damage {'+[Environment]::NewLine+
    $h[0].Value+[Environment]::NewLine+$m[0].Value+[Environment]::NewLine+
    'private static bool PercentSuccess(int percent){return percent>0;}' +[Environment]::NewLine+'} }'+[Environment]::NewLine+$tests
[IO.File]::WriteAllText($fixtureSource,$all,$utf)
$build=@(& $compiler '/noconfig' '/target:exe' ('/out:'+$fixtureExe) $fixtureSource 2>&1)
if($LASTEXITCODE -ne 0){$build|Select-Object -Last 15;throw 'T30_FIXTURE_BUILD_FAILED'}
$tested=@(& $fixtureExe 2>&1)
if($LASTEXITCODE -ne 0 -or $tested -notcontains 'T30_SOURCE_MAGIC_DAMAGE_PASS 9'){$tested|Select-Object -Last 12;throw 'T30_FIXTURE_FAILED'}
$receipt=[ordered]@{Unit='T30';Status='PASS';Fixture='PASS:9';ExtractedMethods=@('Zf5517SpellMagicAttack','MagicDamage');StagedSourceSHA256=(Get-FileHash -LiteralPath $src).Hash;PercentSuccessStub='percent>0 (deterministic hit/miss)';Covered='encoded/flat/boss/level/phoenix/miss/minimum';MagicDefense='UNVERIFIED';NativeClient='UNCHANGED';SqlTouched=$false}
[IO.File]::WriteAllText((Join-Path $stage 'T30-result.json'),($receipt|ConvertTo-Json -Depth 3),$utf)
'T30_SOURCE_MAGIC_DAMAGE_PASS_9'
