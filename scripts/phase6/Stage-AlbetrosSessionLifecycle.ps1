param([Parameter(Mandatory=$true)][string]$ValidationRoot)
$ErrorActionPreference='Stop'
$r=(Resolve-Path -LiteralPath $ValidationRoot).Path
$base=Join-Path $r 'CharacterCreation-Stage'
$g=Join-Path $r 'Runtime-Local\Albetros.Game'
$s=Join-Path $r 'SessionLifecycle-Stage'
if(Test-Path -LiteralPath $s){throw 'Stage already exists; no overwrite'}
$expected=@{
 "$base\PacketHandler.cs"='29442889B10AF6D2E22C65B3673DC90CB5B0581200508B90C76611577E9BF091'
 "$base\Database.cs"='D5C25BDDA788AD87B1FDE2D1514322CA565AE42E8B979DBF91DB2A5B9AAE15D0'
 "$g\Managers\UserManager.cs"='381C18E16DF50DEF50B08E69B25AC876DE260967B38A32AE31E0D865A107205D'
 "$g\Objects\Player.cs"='CEA096DAA59EC4438BC6336B01ECA979F09700EDDEB01F4B9DF5EA8A443D367E'
 "$g\Objects\Entity.cs"='21F780ACD9F381CFDB4A6D5DD431E1CBB17C98E2F3B939986ACD3F0AAFCEDA48'
}
foreach($p in $expected.Keys){if((Get-FileHash -LiteralPath $p).Hash -ne $expected[$p]){throw "Baseline source mismatch: $p"}}
$edits=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SessionLifecycleEdits.json') -Raw | ConvertFrom-Json
$allowed=@('UserManager.cs','Player.cs','Entity.cs','PacketHandler.cs')
$source=@{'UserManager.cs'="$g\Managers\UserManager.cs";'Player.cs'="$g\Objects\Player.cs";'Entity.cs'="$g\Objects\Entity.cs";'PacketHandler.cs'="$base\PacketHandler.cs"}
$files=@{}
foreach($e in $edits){
 if($e.file -notin $allowed){throw 'Unexpected edit target'}
 if(!$files.ContainsKey($e.file)){ $files[$e.file]=[IO.File]::ReadAllText($source[$e.file]).Replace([string][char]13,'') }
 $t=$files[$e.file]
 $indent=[regex]::Match($e.old,'^[ \t]*').Value
 $parts=[regex]::Split($e.old.Trim(),'\s+') | ForEach-Object {[regex]::Escape($_)}
 $pattern='(?m)^'+[regex]::Escape($indent)+'(?=\S)'+($parts -join '\s+')
 $rx=[regex]::new($pattern)
 if($rx.Matches($t).Count -ne $e.count){throw "Unexpected edit match count for $($e.file)"}
 $replacement=$e.replacement
 $files[$e.file]=$rx.Replace($t,[System.Text.RegularExpressions.MatchEvaluator]{param($m) $replacement})
}
New-Item -ItemType Directory -Path $s | Out-Null
Copy-Item -LiteralPath "$base\Database.cs" -Destination $s
foreach($k in $files.Keys){[IO.File]::WriteAllText((Join-Path $s $k),$files[$k])}
$lines=Get-Content -LiteralPath "$base\compile.rsp"
$lines=$lines.Replace("$base\","$s\").Replace("$g\Managers\UserManager.cs","$s\UserManager.cs").Replace("$g\Objects\Player.cs","$s\Player.cs").Replace("$g\Objects\Entity.cs","$s\Entity.cs")
[IO.File]::WriteAllLines("$s\compile.rsp",[string[]]$lines)
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $csc "@$s\compile.rsp" 2>&1 | Out-File "$s\build.log"
$code=$LASTEXITCODE
"GAME_BUILD_EXIT=$code"
if($code -ne 0){Get-Content -LiteralPath "$s\build.log" -Tail 15;exit $code}
& $csc /nologo /target:exe "/out:$s\SessionOwnershipProbe.exe" "$s\UserManager.cs" (Join-Path $PSScriptRoot 'SessionOwnershipProbe.cs')
if($LASTEXITCODE -ne 0){throw 'Mock build failed'}
& "$s\SessionOwnershipProbe.exe"
if($LASTEXITCODE -ne 0){throw 'Ownership mock failed'}
Get-FileHash -LiteralPath "$s\Albetros.Game.exe" | Format-List Hash,Path
