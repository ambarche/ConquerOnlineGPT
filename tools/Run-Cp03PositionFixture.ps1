[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root='D:\CQ GPT'
$repo=Join-Path $root 'GIT-ConquerOnlineGPT\ConquerOnlineGPT'
$cp=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$fixture=Join-Path $repo 'checkpoints\albetros\2026-12-03\NativePositionFixture.cs'
$source=Join-Path $cp 'Build-v3\WorldOverlay\Database.cs'
$accepted=Join-Path $cp 'Runtime-v3\Game'
$cumulative=Join-Path $cp 'Combat5517-Respawn5517\Build\Albetros.Game.exe'
$stage=Join-Path $cp 'Position5517-Fixture'
$utf=New-Object Text.UTF8Encoding($false)
if(!(Test-Path -LiteralPath $cumulative)){throw 'T10_CUMULATIVE_GAME_MISSING'}
if((Get-FileHash -LiteralPath (Join-Path $accepted 'Albetros.Game.exe')).Hash -ne '0E1A9BEA1321B45A6834CC9B74E576EB7215E3CA6D56BEFF98D70F45A09BEC10'){throw 'T10_ACCEPTED_GAME_CHANGED'}
$body=[IO.File]::ReadAllText($source)
$matches=[regex]::Matches($body,'(?ms)^        internal static bool PositionMatches\(uint map, ushort x, ushort y, uint savedMap, ushort savedX, ushort savedY\)\s*\{\s*return map == savedMap && x == savedX && y == savedY;\s*\}')
if($matches.Count -ne 1){throw 'T10_POSITION_CONTRACT_CHANGED'}
$null=New-Item -ItemType Directory -Path $stage -Force
# Work only on a disposable offline copy of the accepted assembly dependencies.
Get-ChildItem -LiteralPath $accepted -File -Filter '*.dll'|ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $stage -Force}
Copy-Item -LiteralPath $cumulative -Destination (Join-Path $stage 'Albetros.Game.exe') -Force
$exe=Join-Path $stage 'NativePositionFixture.exe'
$refs=@('Albetros.Game.exe','MySqlHandler.dll','MySql.Data.dll')|ForEach-Object {'/reference:"'+(Join-Path $stage $_)+'"'}
$fixtureText=[IO.File]::ReadAllText($fixture)
$oldContract='var cs=new MySqlConnectionStringBuilder((string)a);'
$newContract='var cs=new MySqlConnectionStringBuilder();cs.Server=a.Host;cs.Database=a.Database;cs.UserID=a.User;cs.Password=a.Password;'
if(!$fixtureText.Contains($oldContract)){throw 'T10_FIXTURE_CONTRACT_CHANGED'}
$fixtureLocal=Join-Path $stage 'NativePositionFixture.Adapted.cs'
[IO.File]::WriteAllText($fixtureLocal,$fixtureText.Replace($oldContract,$newContract),$utf)
$out=@(& $compiler '/noconfig' '/platform:x86' '/target:exe' ('/out:'+$exe) @refs $fixtureLocal 2>&1)
if($LASTEXITCODE -ne 0){$out|Select-Object -Last 15;throw 'T10_FIXTURE_COMPILE_FAILED'}
$tested=@(& $exe 2>&1)
if($LASTEXITCODE -ne 0 -or $tested -notcontains 'POSITION_FIXTURE_PASS 5'){$tested|Select-Object -Last 15;throw 'T10_FIXTURE_FAILED'}
$receipt=[ordered]@{Unit='T10';Status='PASS';Fixture='PASS:5';CumulativeGameSHA256=(Get-FileHash -LiteralPath $cumulative).Hash;Source='Build-v3/WorldOverlay/Database.cs PositionMatches';Scope='Offline snapshot/map-position matching and connection string builder; no SQL read/write';DbPersistence='UNVERIFIED';NetworkContact=$false;Client='UNCHANGED'}
[IO.File]::WriteAllText((Join-Path $stage 'T10-result.json'),($receipt|ConvertTo-Json -Depth 4),$utf)
Write-Output 'T10_POSITION_FIXTURE_PASS_5'
