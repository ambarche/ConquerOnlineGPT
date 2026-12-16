# CP03: reproduce the cumulative Game/Login build with the previously qualified world fixes.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Session,
      [Parameter(Mandatory=$true)][string]$Runtime,
      [Parameter(Mandatory=$true)][string]$Build,
      [Parameter(Mandatory=$true)][string]$Compiler,
      [Parameter(Mandatory=$true)][string]$Handler)
$ErrorActionPreference='Stop'
$utf=New-Object Text.UTF8Encoding($false)
function HashFile($p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash}
function Pin($p,$hash){if((HashFile $p) -ne $hash){throw 'WORLD_OVERLAY_INPUT_HASH_MISMATCH'}}
function Exact($text,$old,$new){if([regex]::Matches($text,[regex]::Escape($old)).Count -ne 1){throw 'WORLD_OVERLAY_SOURCE_CONTRACT_CHANGED'};$text.Replace($old,$new)}
function BuildChecked($argsList,$code){
    $messages=& $Compiler @argsList 2>&1
    if($LASTEXITCODE -ne 0){$messages|Select-Object -Last 10|Write-Host;throw $code}
}
$overlay=Join-Path $Build 'WorldOverlay'
$null=New-Item -ItemType Directory -Force -Path $overlay
$manifest=Get-Content -LiteralPath (Join-Path $Session 'SessionBuildInputs.json') -Raw|ConvertFrom-Json
foreach($row in $manifest.Rows){if($row.Kind -ne 'GeneratedGameReference'){Pin $row.LocalPath $row.ExpectedSHA256}}
$spell=Join-Path $Session 'SPELLTABLE-01\Source\Database\SpellDatabase.cs'
$attack=Join-Path $Session 'SPELLTABLE-01\Source\Handlers\Attack\Handler.cs'
$monster=Join-Path $Session 'WORLD-INTEGRATION-01\Source\Database\Database.cs'
Pin $spell '3375B91E17A4C2788973DA39885F67741180950E8E6DB5276E7D79682FA0DA6F'
Pin $attack '7A2B63224F7DCDBA373E8B4030A6D7B3DE02851F0AA83793A1CA506DFF2A132E'
Pin $monster '0F59FD57C0211B0C8C6EA3FFC7A14CCF560D43BCA3AD6FFAF5EAD34DCC3D75D8'
$spellBase=@($manifest.Rows|Where-Object {$_.Role -eq 'Game' -and $_.LocalPath -like '*\Database\SpellDatabase.cs'})
$attackBase=@($manifest.Rows|Where-Object {$_.Role -eq 'Game' -and $_.LocalPath -like '*\Handlers\Attack\Handler.cs'})
$dbBase=@($manifest.Rows|Where-Object {$_.Role -eq 'Game' -and $_.LocalPath -like '*\Database\Database.cs'})
$kernelBase=@($manifest.Rows|Where-Object {$_.Role -eq 'Game' -and $_.LocalPath -like '*\Kernel.cs'})
foreach($set in @($spellBase,$attackBase,$dbBase,$kernelBase)){if($set.Count -ne 1){throw 'WORLD_OVERLAY_SOURCE_AMBIGUOUS'}}
if($spellBase[0].ExpectedSHA256 -ne 'CEFC2D575A1F5F2167833CD90A913589E42FF29D746BD29F9E7A06794A304600' -or
   $attackBase[0].ExpectedSHA256 -ne 'F84042C14612BCAFFC8CF04D20258E684D38FD26F4FA9D57DCC38BABD4AE2405'){throw 'SPELL_OVERLAY_BASE_MISMATCH'}
# Retain all other cumulative Database.cs implementations; transplant only the reviewed monster loader.
$pattern='(?ms)^        public static bool LoadMonstertype\(\).*?(?=^        public static void SetAllOffline\(\))'
$oldDb=[IO.File]::ReadAllText($dbBase[0].LocalPath)
$newDb=[IO.File]::ReadAllText($monster)
$oldMethod=[regex]::Matches($oldDb,$pattern);$newMethod=[regex]::Matches($newDb,$pattern)
if($oldMethod.Count -ne 1 -or $newMethod.Count -ne 1 -or !$newMethod[0].Value.Contains('BornAction = reader.ReadUInt32("action")')){throw 'MONSTER_OVERLAY_CONTRACT_CHANGED'}
$db=Join-Path $overlay 'Database.cs'
[IO.File]::WriteAllText($db,(Exact $oldDb $oldMethod[0].Value $newMethod[0].Value),$utf)
# Emit only fixed startup stages and type names from the actual Game startup path.
$k=[IO.File]::ReadAllText($kernelBase[0].LocalPath)
$k=Exact $k 'static void Main(string[] args)' 'static string Cp03StartupStage = "INIT"; static void Cp03Stage(string stage) { Cp03StartupStage=stage; Console.WriteLine("CP03_GAME_STAGE "+stage); } static void Main(string[] args)'
foreach($pair in @(
    @('ServerDatabase.ConnectToSql();','Cp03Stage("ORM_CONNECT"); ServerDatabase.ConnectToSql();'),
    @('MySqlHandler.Connections.Open(sqlSystem);','Cp03Stage("DB_CONNECTOR"); MySqlHandler.Connections.Open(sqlSystem);'),
    @('GuildManager.Initialize();','Cp03Stage("GUILD_LOAD"); GuildManager.Initialize();'),
    @('MessageOfTheDay = ServerDatabase.Context.Messages.GetMessageSet(SystemMsgType.Login);','Cp03Stage("MESSAGES"); MessageOfTheDay = ServerDatabase.Context.Messages.GetMessageSet(SystemMsgType.Login);'),
    @('LoadDatabase();','Cp03Stage("WORLD_DB_LOAD"); LoadDatabase();'),
    @('Database.SetAllOffline();','Cp03Stage("OFFLINE_RESET"); Database.SetAllOffline();'),
    @('Calculations.Experience.ReadStats();','Cp03Stage("STATS_LOAD"); Calculations.Experience.ReadStats();'),
    @('SpellTable.Load();','Cp03Stage("SPELL_LOAD"); SpellTable.Load();'),
    @('ShopFile.Load();','Cp03Stage("SHOP_LOAD"); ShopFile.Load();'),
    @('Database.PullNpcs();','Cp03Stage("NPC_LOAD"); Database.PullNpcs();'),
    @('Database.PullSobs();','Cp03Stage("SOB_LOAD"); Database.PullSobs();'),
    @('Database.PullMapTypes();','Cp03Stage("MAP_TYPES"); Database.PullMapTypes();'),
    @('Database.RecoverGroundEscrow();','{ Cp03Stage("GROUND_RECOVERY"); Database.RecoverGroundEscrow(); }'),
    @('gameServer.Start();','Cp03Stage("BIND_GAME"); gameServer.Start();'),
    @('Database.LoadDropRules();','Cp03Stage("DROP_LOAD"); Database.LoadDropRules();'),
    @('Database.LoadSpawns();','Cp03Stage("SPAWN_LOAD"); Database.LoadSpawns();'),
    @('WriteLine("Loaded {0:n0} BaseMonsters", BaseMonsters.Count);','WriteLine("Loaded {0:n0} BaseMonsters", BaseMonsters.Count); else throw new InvalidOperationException("MONSTER_LOAD_FAILED");'),
    @('if (Database.LoadMonstertype())','Cp03Stage("MONSTER_LOAD"); if (Database.LoadMonstertype())'),
    @('MonsterThreadingNew.StartMonsterThread();','MonsterThreadingNew.StartMonsterThread(); Cp03Stage("WORLD_READY");')
)){ $k=Exact $k $pair[0] $pair[1] }
$catch='catch (Exception P) { Console.WriteLine(P); }'
$idx=$k.IndexOf($catch,[StringComparison]::Ordinal)
if($idx -lt $k.IndexOf('static void Main(string[] args)') -or $idx -gt $k.IndexOf('public static void ThreadCheck()')){throw 'GAME_START_CATCH_CONTRACT_CHANGED'}
$replacement='catch (Exception P) { Console.WriteLine("CP03_GAME_EXCEPTION_"+Cp03StartupStage+"_"+P.GetType().Name.ToUpperInvariant()); Console.WriteLine(P); }'
$k=$k.Substring(0,$idx)+$replacement+$k.Substring($idx+$catch.Length)
$kernel=Join-Path $overlay 'Kernel.cs';[IO.File]::WriteAllText($kernel,$k,$utf)
$replacements=@{}
$replacements[$spellBase[0].LocalPath]=$spell
$replacements[$attackBase[0].LocalPath]=$attack
$replacements[$dbBase[0].LocalPath]=$db
$replacements[$kernelBase[0].LocalPath]=$kernel
$game=Join-Path $overlay 'Albetros.Game.exe';$login=Join-Path $overlay 'Albetros.Login.exe'
foreach($role in 'Game','Login'){
    $out=if($role -eq 'Game'){$game}else{$login}
    $lines=Get-Content -LiteralPath (Join-Path $Session "$role.rsp") -TotalCount 300
    $seen=@{}
    $rsp=@(foreach($line in $lines){
        if($line.StartsWith('/out:')){'/out:"'+$out+'"'}
        elseif($line -match '^/reference:"(.+\\MySqlHandler\.dll)"$'){'/reference:"'+$Handler+'"'}
        elseif($line -match '^/reference:"(.+\\Build\\Albetros\.Game\.exe)"$'){'/reference:"'+$game+'"'}
        elseif($line -match '^"(.+)"$' -and $replacements.ContainsKey($Matches[1])){
            $key=$Matches[1];$seen[$key]=$true;'"'+$replacements[$key]+'"'
        }else{$line}
    })
    if($role -eq 'Game' -and $seen.Count -ne 4){throw 'WORLD_OVERLAY_RESPONSE_MISMATCH'}
    $rp=Join-Path $overlay "$role.rsp";[IO.File]::WriteAllLines($rp,[string[]]$rsp,$utf)
    BuildChecked @('/noconfig',("@"+$rp)) ($role.ToUpperInvariant()+'_BUILD_FAILED')
}
$gameHash=HashFile $game;$loginHash=HashFile $login
foreach($role in 'Game','Login'){
    $target=Join-Path $Runtime $role
    Copy-Item -LiteralPath $game -Destination (Join-Path $target 'Albetros.Game.exe') -Force
    Pin (Join-Path $target 'Albetros.Game.exe') $gameHash
}
Copy-Item -LiteralPath $login -Destination (Join-Path $Runtime 'Login\Albetros.Login.exe') -Force
Pin (Join-Path $Runtime 'Login\Albetros.Login.exe') $loginHash
# Compile existing offline spell fixture from retained source; verify all 18 assertions.
$tests=Join-Path $Session 'SPELLTABLE-01\Tests'
$fixture=Join-Path $overlay 'SpellPowerFixture.exe'
Pin (Join-Path $tests 'SpellPowerFixture.cs') '5DCDF6D442363DF0D05B66FCC77A8D96B0030937495BCE98532619705A76CC84'
# Extract the exact production class region (without database-dependent SpellTable).
$spellText=[IO.File]::ReadAllText($spell)
$begin=$spellText.IndexOf('    public class SpellSort')
$end=$spellText.IndexOf('    /// <summary>',$begin)
if($begin -lt 0 -or $end -le $begin){throw 'SPELL_FIXTURE_EXTRACTION_FAILED'}
$extract=Join-Path $overlay 'SpellPower.Extracted.cs'
[IO.File]::WriteAllText($extract,("namespace Albetros.Game {"+[Environment]::NewLine+$spellText.Substring($begin,$end-$begin)+"}"),$utf)
$framework=Join-Path (Split-Path -Parent $Session) 'ManagedLegacyIntegration-Checkpoint01-20261206\Refs'
BuildChecked @('/noconfig','/nostdlib+','/target:exe',('/reference:'+(Join-Path $framework 'mscorlib.dll')),('/reference:'+(Join-Path $framework 'System.dll')),('/out:'+$fixture),$extract,(Join-Path $tests 'SpellPowerFixture.cs')) 'SPELL_FIXTURE_BUILD_FAILED'
$checks=& $fixture 2>&1
if($LASTEXITCODE -ne 0 -or ($checks -join ' ') -notmatch 'SPELL_POWER_FIXTURE_PASS 18'){throw 'SPELL_FIXTURE_FAILED'}
[pscustomobject]@{GameSHA256=$gameHash;LoginSHA256=$loginHash;SpellFixture='PASS:18';InputPins=195;MonsterLoader='REUSED_VERIFIED_SOURCE'}
