param([Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9]+$')][string]$Slice)
$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$r=Split-Path $w
$stage="$w\Patch\$Slice-check"
$manifest=Get-Content -Raw -LiteralPath "$w\$Slice.json"|ConvertFrom-Json
$utf8=[Text.UTF8Encoding]::new($false)
function SourcePath([string]$p){
 if($p -notmatch '^(Source/src/OpenConquer\.(Client|Networking|Rendering|Platform)/|Server/|Input/|ProbeProject/)[A-Za-z0-9_./-]+\.(cs|csproj|ps1)$' -or $p.Contains('..')){throw "Unexpected path $p"}
 if($p.StartsWith('Source/')){return "$r\$p"}
 return "$w\$p"
}
function PrepareParent([string]$p){ [IO.Directory]::CreateDirectory((Split-Path $p))|Out-Null }
$hashes=@{}
foreach($m in $manifest){
 $live=SourcePath $m.path
 $tmp="$stage\$($m.path)"
 PrepareParent $tmp
 $text=[IO.File]::ReadAllText($live).Replace([string][char]13,'').TrimEnd([char]10)+[char]10
 [IO.File]::WriteAllText($tmp,$text,$utf8)
 $hashes[$live]=(Get-FileHash -LiteralPath $live).Hash
 $actual=(Get-FileHash -LiteralPath $tmp).Hash
 if($actual -ne $m.before){throw "Local source drift $live $actual $($m.before)"}
}
Set-Location $stage
& git.exe -c core.autocrlf=false apply --check --whitespace=nowarn "$w\$Slice.patch"
if($LASTEXITCODE){throw 'Forward source verification failed'}
& git.exe -c core.autocrlf=false apply --whitespace=nowarn "$w\$Slice.patch"
if($LASTEXITCODE){throw 'Patch stage failed'}
& git.exe -c core.autocrlf=false apply --reverse --check --whitespace=nowarn "$w\$Slice.patch"
if($LASTEXITCODE){throw 'Reverse check failed'}
foreach($m in $manifest){
 $live=SourcePath $m.path
 $backup="$w\Before\$Slice\$($m.path)"
 if((Get-FileHash -LiteralPath "$stage\$($m.path)").Hash -ne $m.after){throw "Stage pin mismatch $live"}
 if((Get-FileHash -LiteralPath $live).Hash -ne $hashes[$live]){throw "Concurrent edit $live"}
 PrepareParent $backup
 if(!(Test-Path -LiteralPath $backup)){Copy-Item -LiteralPath $live -Destination $backup}
 if((Get-FileHash -LiteralPath $backup).Hash -ne $hashes[$live]){throw "Backup drift $live"}
}
foreach($m in $manifest){
 $live=SourcePath $m.path
 $original=[IO.File]::ReadAllText($live)
 $next=[IO.File]::ReadAllText("$stage\$($m.path)")
 if($original.Contains(([string][char]13+[char]10))){$next=$next.Replace([string][char]10,([string][char]13+[char]10))}
 if(!$original.EndsWith([string][char]10)){$next=$next.TrimEnd([char]13,[char]10)}
 $bom=([IO.File]::ReadAllBytes($live)[0] -eq 239)
 [IO.File]::WriteAllText($live,$next,[Text.UTF8Encoding]::new($bom))
 "$((Get-FileHash -LiteralPath $live).Hash) $live"
}
"PATCH_FORWARD_REVERSE_BACKUP_PASS $Slice"
