# Local Duet checkpoints. Run this script from the primary checkout only.
[CmdletBinding()]
param([Parameter(Position=0)][ValidateSet('status','begin','check','finish','park','retry')][string]$Action='status',
    [string]$Unit,[string]$Files,[ValidatePattern('^[a-f0-9]{12}$')][string]$Id,[string]$Text)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$state="$root\.worker-state"
$dir="$state\direct"
$claim="$dir\active.json"
$utf=New-Object Text.UTF8Encoding $false
. "$root\scripts\RelayDuetWork.ps1"
function RunGit($where,[string[]]$argv) {
    $value=& git.exe -C $where @argv
    if($LASTEXITCODE){throw "Git failed: $($argv[0])"}
    $value
}
function HasUnit($line) {
    if($line -cnotmatch '^@duet \S[^\r\n]*$'){return $false}
    $lines=@(Get-DuetTaskLines $root | Where-Object {$_ -ceq $line})
    return $lines.Count -eq 1
}
function ReadClaim {
    $c=Get-Content -Raw -Encoding UTF8 -LiteralPath $claim | ConvertFrom-Json
    if(!$Id -or $c.Id -cne $Id){throw 'Not your task. Check status.'}
    $c
}
function WriteState($path,$obj) {
    $tmp="$path.$([guid]::NewGuid().ToString('N')).tmp"
    [IO.File]::WriteAllText($tmp,($obj|ConvertTo-Json -Depth 5),$utf)
    try { [IO.File]::Move($tmp,$path) } finally { if([IO.File]::Exists($tmp)){[IO.File]::Delete($tmp)} }
}
function AssertFresh($c) {
    if([DateTime]::UtcNow.Ticks -ge [long]$c.Until -or !(HasUnit $c.Unit)){throw 'Expired or removed. Park and reclaim.'}
    if(Test-Path "$state\duet\config.json"){
        $config=Get-Content "$state\duet\config.json" -Raw -Encoding UTF8 | ConvertFrom-Json
        if($config.Enabled -and $config.Developer){throw 'Do not use two developer routes together.'}
    }
    $diff=@(RunGit $root (@('diff','--name-only',$c.Base,'HEAD','--')+@($c.Files)))
    if($diff){throw "Main changed a claimed file. Park and recheck: $diff"}
}
if(!(Test-Path "$root\.git" -PathType Container) -or (RunGit $root @('branch','--show-current')) -cne 'main'){throw 'Use main to call this helper.'}
if($Action -eq 'status'){
    if(Test-Path $claim){Get-Content -Raw -Encoding UTF8 $claim}
    if(Test-Path $dir){Get-ChildItem $dir -Filter '*.ready.json' | ForEach-Object FullName}
    Get-DuetTaskLines $root
    return
}
[void][IO.Directory]::CreateDirectory($dir)
if($Action -eq 'begin'){
    if(!(HasUnit $Unit) -or !$Files){throw 'Need one exact @duet queue line and its files.'}
    $paths=@($Files.Split(';')|ForEach-Object {$_.Trim()}|Sort-Object -Unique)
    foreach($p in $paths){
        if(!(Test-DuetPath $p) -or $p -match '(^|/)[^/]*[. ](/|$)|^scripts/(DuetLocal|.*Baseline|Gate2-PinAssertions)\.|^docs/DUET_|^docs/inventory/|^\.|[:\\]' -or $p -notmatch '^(src|scripts|docs|tools)/'){throw "Protected path $p"}
    }
    if((Test-Path "$state\driver.json") -or (RunGit $root @('status','--porcelain','--untracked-files=all'))){throw 'Main busy. Leave it alone.'}
    if(Test-Path $claim){
        $old=Get-Content $claim -Raw -Encoding UTF8|ConvertFrom-Json
        if([long]$old.Until -gt [DateTime]::UtcNow.Ticks){throw 'Duet already holds a unit.'}
        [IO.File]::Move($claim,"$dir\$($old.Id).expired.json")
    }
    foreach($f in Get-ChildItem $dir -Filter '*.ready.json'){
        $pending=Get-Content $f.FullName -Raw -Encoding UTF8|ConvertFrom-Json
        if($pending.Unit -ceq $Unit -or @($paths|Where-Object {$pending.Files -contains $_}).Count){throw 'Already awaiting Codex review.'}
    }
    $Id=[guid]::NewGuid().ToString('N').Substring(0,12)
    $base=RunGit $root @('rev-parse','HEAD')
    $c=[pscustomobject]@{Id=$Id;Unit=$Unit;Files=$paths;Base=$base;Until=[DateTime]::UtcNow.AddHours(8).Ticks}
    AssertFresh $c
    WriteState $claim $c
    "Id=$Id"
    try {
        if((Test-Path "$state\driver.json") -or (RunGit $root @('rev-parse','HEAD')) -ne $base){throw 'Main started work first.'}
        RunGit $root @('worktree','add','-q','-b',"duet/$Id","$dir\$Id",$base)
    } catch {[IO.File]::Move($claim,"$dir\$Id.parked.json");throw}
    "Edit only $dir\$Id. Locked: $paths"
    return
}
if(!$Id){throw 'Specify -Id'}
$tree="$dir\$Id"
$branch="duet/$Id"
if($Action -eq 'retry'){
    $r=Get-Content "$dir\$Id.ready.json" -Encoding UTF8 -Raw|ConvertFrom-Json
    if($r.Commit -ne (RunGit $tree @('rev-parse','HEAD'))){throw 'Checkpoint changed'}
    RunGit $tree @('push','origin',"$($r.Commit):refs/heads/$branch")
    return
}
$c=ReadClaim
if($Action -eq 'park'){[IO.File]::Move($claim,"$dir\$Id.parked.json");return}
$shared=@('docs/STATUS.md','docs/INTEGRATION_BACKLOG.md','docs/inventory/COVERAGE.csv','docs/inventory/cp03-native-cumulative-source-manifest-20261222.json')
function AssertTree {
    $null=ReadClaim
    AssertFresh $c
    if((RunGit $tree @('branch','--show-current')) -cne $branch -or (RunGit $tree @('rev-parse','HEAD')) -cne $c.Base){throw 'Unexpected branch or base'}
    $allowed=@($c.Files)+$shared
    $changed=@(RunGit $tree @('-c','core.quotepath=false','status','--porcelain','--no-renames','--untracked-files=all')|ForEach-Object {$_.Substring(3)})
    foreach($p in $changed){
        if($allowed -cnotcontains $p -or $p -match '\.(exe|dll|pdb|dat|wdf|dds|c3|rar|7z|zip|pfx|key)$'){throw "Outside claim $p"}
        if(Test-Path -LiteralPath "$tree\$p"){
            $file=Get-Item -LiteralPath "$tree\$p" -Force
            if($file.Length -gt 5MB -or $file.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Unsafe file $p"}
        }
    }
    if(!@($changed|Where-Object {$c.Files -ccontains $_}).Count){throw 'No claimed changes'}
    foreach($d in $shared[0..2]){if($changed -cnotcontains $d){throw "Update $d"}}
    $changed
}
$paths=@(AssertTree)
if($Action -eq 'check'){ "Claim valid: $paths"; return }
if(!$Text -or $Text -match '[\r\n]|Team:|write=|review='){throw 'Use one plain summary line'}
if(Get-Process -Name 'ClassicEvolution.Bot','ClassicEvolution.BotWindow' -ErrorAction SilentlyContinue){throw 'A bot test is running. Leave it alone.'}
$prev=$env:CE_RELAY_STAGE
Push-Location $tree
try {
    $env:CE_RELAY_STAGE='1'
    $ps32="$env:WINDIR\SysWOW64\WindowsPowerShell\v1.0\powershell.exe"
    foreach($test in 'Build-ClassicEvolutionBaseline','Gate2-PinAssertions','Test-NativeItems','Bot'){
        $exe=if($test -in 'Gate2-PinAssertions','Test-NativeItems'){$ps32}else{'powershell.exe'}
        $params=@('-NoProfile','-ExecutionPolicy','Bypass','-File',"$tree\scripts\$test.ps1")
        if($test -eq 'Bot'){$params+='-SelfTest'}
        $out=& $exe @params | Out-String -Width 400
        $ec=$LASTEXITCODE
        [IO.File]::WriteAllText("$dir\$Id-$test.log",$out,$utf)
        $expect=@{'Build-ClassicEvolutionBaseline'='BUILD_OUTPUT_MATCHES_GENERATED_PINS=PASS';'Gate2-PinAssertions'='PIN_ASSERTIONS=(\d+)/\1 ';'Test-NativeItems'='NATIVE_ITEMS=(\d+)/\1 PASS';'Bot'='BOT_SCRIPT=PASS'}
        if($ec -or $out -notmatch $expect[$test] -or ($test -like 'Build-*' -and $out -notmatch 'BUILD_EXIT=0')){throw "Failed $test. Read $dir\$Id-$test.log"}
        "$test passed"
    }
} finally {Pop-Location;$env:CE_RELAY_STAGE=$prev}
$paths=@(AssertTree)
RunGit $tree (@('add','--')+$paths)
RunGit $tree @('diff','--cached','--check')
$null=AssertTree
RunGit $tree @('commit','-m',$Text,'-m','Team: driver=duet write=duet review=pending')
$sha=RunGit $tree @('rev-parse','HEAD')
$c|Add-Member NoteProperty Commit $sha
WriteState "$dir\$Id.ready.json" $c
[IO.File]::Move($claim,"$dir\$Id.saved.json")
"LOCAL CHECKPOINT $sha. Pending independent Codex review."
RunGit $tree @('push','origin',"$($sha):refs/heads/$branch")
