# Isolated Git fixture. The only push target is a disposable local bare repository.
$ErrorActionPreference='Stop'
$dir=Join-Path $env:TEMP ('ce-du-'+[guid]::NewGuid().ToString('N').Substring(0,8))
$repo="$dir\r";$state="$repo\.worker-state";$queue="$state\units.txt"
$unit='@duet work on a'
$utf=New-Object Text.UTF8Encoding $false
function Put($file,$text){[IO.File]::WriteAllText($file,$text,$utf)}
function FixtureGit([string[]]$argv){& git.exe -C $repo @argv; if($LASTEXITCODE){throw "Git fixture failed $argv"}}
function Test-Direct($name,$ok,[string[]]$argv){
    $ErrorActionPreference="Continue"
    $out=& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$repo\scripts\DuetLocal.ps1" @argv 2>&1
    $ErrorActionPreference="Stop"
    if(($LASTEXITCODE -eq 0) -ne $ok){throw "$name $out"}
    "PASS $name"
}
[void][IO.Directory]::CreateDirectory($dir)
try {
    foreach($d in $state,"$repo\scripts","$repo\src","$repo\docs\inventory"){[void][IO.Directory]::CreateDirectory($d)}
    foreach($f in 'DuetLocal.ps1','RelayDuetWork.ps1'){[IO.File]::Copy("$PSScriptRoot\$f","$repo\scripts\$f")}
    Put "$repo\.gitignore" '.worker-state/'
    Put "$repo\src\a.cs" 'base'
    Put "$repo\src\b.cs" 'base'
    Put "$repo\docs\inventory\COVERAGE.csv" 'base'
    Put $queue $unit
    $checks=@{'Build-ClassicEvolutionBaseline'="BUILD_EXIT=0 BUILD_OUTPUT_MATCHES_GENERATED_PINS=PASS";'Gate2-PinAssertions'='PIN_ASSERTIONS=1/1 OK';'Test-NativeItems'='NATIVE_ITEMS=1/1 PASS';'Bot'='BOT_SCRIPT=PASS'}
    foreach($k in $checks.Keys){Put "$repo\scripts\$k.ps1" ('if($env:CE_RELAY_STAGE -ne "1" -or !(Test-Path "$PSScriptRoot\..\.git" -PathType Leaf)){exit 5};"'+$checks[$k]+'"')}
    FixtureGit @('init','-q','-b','main')
    FixtureGit @('config','user.name','Fixture')
    FixtureGit @('config','user.email','fixture@example.invalid')
    FixtureGit @('init','-q','--bare',"$dir\remote")
    FixtureGit @('remote','add','origin',"$dir\remote")
    FixtureGit @('add','.')
    FixtureGit @('commit','-qm','base')
    $base=FixtureGit @('rev-parse','HEAD')
    $start=@('begin','-Unit',$unit,'-Files','src/a.cs')
    Test-Direct 'wrong unit' $false @('begin','-Unit','@codex other','-Files','src/a.cs')
    Test-Direct 'protected file' $false @('begin','-Unit',$unit,'-Files','scripts/Work.ps1')
    Test-Direct 'claim before edit' $true $start
    $id=(Get-Content "$state\direct\active.json" -Raw|ConvertFrom-Json).Id
    . "$repo\scripts\RelayDuetWork.ps1"
    if((Get-DirectDuetFiles $repo) -ne 'src/a.cs'){throw 'Wrong lock'}
    Test-Direct 'duplicate claim' $false $start
    $tree="$state\direct\$id"
    Put "$tree\src\a.cs" 'new'
    foreach($doc in 'STATUS.md','INTEGRATION_BACKLOG.md','inventory\COVERAGE.csv'){Put "$tree\docs\$doc" 'pending'}
    $valid=@('check','-Id',$id)
    Test-Direct 'authorized edit' $true $valid
    Put "$tree\src\b.cs" 'wrong'
    Test-Direct 'outside claim' $false $valid
    Put "$tree\src\b.cs" 'base'
    Put $queue ''
    Test-Direct 'task removed' $false $valid
    Put $queue $unit
    Test-Direct 'pending branch checkpoint' $true @('finish','-Id',$id,'-Text','fixture')
    if((FixtureGit @('rev-parse','HEAD')) -ne $base -or (FixtureGit @('status','--porcelain')) -or
       !(Test-Path "$state\direct\$id.ready.json") -or (Test-Path "$state\direct\active.json") -or (Test-Path "$state\release.lock") -or
       (FixtureGit @('log','-1','--format=%b',"origin/duet/$id")) -notmatch 'write=duet review=pending'){throw 'checkpoint isolation'}
    Test-Direct 'already pending' $false $start
    'DIRECT_DUET=PASS'
} finally {if(Test-Path $dir){Remove-Item $dir -Recurse -Force}}
