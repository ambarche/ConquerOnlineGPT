[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root='D:\CQ GPT'
$stage=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\Combat5517-LevelRule'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$source=Join-Path $stage 'PlayerToMonster.cs'
$game=Join-Path $stage 'Build\Albetros.Game.exe'
$utf=New-Object Text.UTF8Encoding($false)
if(!(Test-Path -LiteralPath $game)){throw 'T03_CUMULATIVE_GAME_BUILD_MISSING'}
$body=[IO.File]::ReadAllText($source)
$pattern='(?ms)^        internal static int Zf5517PhysicalLevelAttack\(int attack, int attackerLevel, int monsterLevel\)\s*\{.*?^        \}'
$found=[regex]::Matches($body,$pattern)
if($found.Count -ne 1){throw 'T03_HELPER_EXTRACTION_FAILED'}
$helper=$found[0].Value
$tests=@'
class Program {
  static int count;
  static void Check(int actual, int expected, string label) {
    if(actual!=expected) throw new Exception(label+": "+actual+" != "+expected);
    count++;
  }
  static int Main() {
    try {
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,102,100),100,"white_delta2");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,103,100),150,"green_delta3");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,105,100),150,"green_delta5");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,106,100),200,"green_delta6");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,110,100),200,"green_delta10");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,111,100),250,"green_delta11");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,120,100),250,"green_delta20");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,121,100),250,"level_cap_120");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,121,99),300,"delta21_cap");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,150,119),100,"level_cap_disables_bonus");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(100,100,105),100,"negative_delta");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(101,103,100),151,"integer_truncation_1point5");
      Check(Albetros.Game.Calculations.Damage.Zf5517PhysicalLevelAttack(101,111,100),252,"integer_truncation_2point5");
      Console.WriteLine("ZF5517_MONSTER_LEVEL_FIXTURE_PASS "+count);
      return 0;
    } catch(Exception ex) {Console.Error.WriteLine(ex.Message);return 1;}
  }
}
'@
$fixtureSrc=Join-Path $stage 'MonsterLevelFixture.cs'
$fixtureExe=Join-Path $stage 'MonsterLevelFixture.exe'
$joined="using System;"+[Environment]::NewLine+"namespace Albetros.Game.Calculations { public partial class Damage {"+[Environment]::NewLine+$helper+[Environment]::NewLine+"} }"+[Environment]::NewLine+$tests
[IO.File]::WriteAllText($fixtureSrc,$joined,$utf)
$messages=@(& $compiler '/noconfig' '/target:exe' '/langversion:7.3' ('/out:'+ $fixtureExe) $fixtureSrc 2>&1)
if($LASTEXITCODE -ne 0){$messages|Select-Object -Last 10;throw 'T03_FIXTURE_COMPILE_FAILED'}
$result=@(& $fixtureExe 2>&1)
if($LASTEXITCODE -ne 0 -or $result -notcontains 'ZF5517_MONSTER_LEVEL_FIXTURE_PASS 13'){$result|Select-Object -Last 10;throw 'T03_FIXTURE_FAILED'}
$receipt=[ordered]@{
  Unit='T03'
  Status='PASS'
  CumulativeGame='BUILD_PASS'
  StagedGameSHA256=(Get-FileHash -LiteralPath $game).Hash
  HelperSHA256=[Convert]::ToBase64String([Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($helper)))
  Fixture='PASS:13'
  NativeClient='UNCHANGED'
  RuntimePromotion='NOT_PERFORMED'
  Scope='physical melee level brackets, not full P5 acceptance'
}
[IO.File]::WriteAllText((Join-Path $stage 'T03-result.json'),($receipt|ConvertTo-Json -Depth 3),$utf)
Write-Output 'T03_BUILD_FIXTURE_PASS_13'
