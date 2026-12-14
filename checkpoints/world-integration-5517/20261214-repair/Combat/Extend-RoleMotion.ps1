param([Parameter(Mandatory)][string]$BaseIndex)
$ErrorActionPreference='Stop'
$file='D:\CQ GPT\5517 client\ini\3dmotion.ini'
if((Get-FileHash -LiteralPath $file).Hash -ne '9951727AA1ED461FDBB083CC49FB35299FBD15A146A2289F842A6C5DF33533F1'){throw 'Original motion reference drift'}
if((Get-FileHash -LiteralPath $BaseIndex).Hash -ne '700AB85DC863B1C179D19731EEDFD201D0A30F9466EE9B7E8A654547AF6FBA3A'){throw 'Baseline motion drift'}
$source=Get-Content -LiteralPath $BaseIndex
$families=@{}
$existing=@{}
foreach($row in $source) {
 if($row -match '^(\d+)000100='){$families[[int]$Matches[1]]=$true}
 $existing[[long]($row.Split('=')[0])]=$true
}
$tracks=@{}
$ambiguous=@{}
foreach($line in [IO.File]::ReadLines($file)) {
 if($line -notmatch '^0*(\d+)000(320|401)=(c3/(monster/.*|000[1-4]/000/.*)\.c3)$'){continue}
 $model=[int]$Matches[1];$action=[int]$Matches[2];$path=$Matches[3]
 if(!$families.ContainsKey($model)){continue}
 if($model -le 4 -and $path -cne ('c3/{0:0000}/000/{1}.c3' -f $model,$action)){continue}
 $id=[long]$model*1000000+$action
 if($existing.ContainsKey($id)){continue}
 if($tracks.ContainsKey($id) -and $tracks[$id] -cne $path){$ambiguous[$id]=$true}
 $tracks[$id]=$path
}
foreach($id in $ambiguous.Keys){$tracks.Remove($id)}
foreach($id in 2000320,2000401,103000320,103000401){if(!$tracks.ContainsKey([long]$id)){throw "Unqualified target action $id"}}
$extra=@($tracks.Keys | Sort-Object | ForEach-Object {"$_=$($tracks[$_])"})
$target="$PSScriptRoot\LocalArt\RoleMotionCombat.txt"
[IO.File]::WriteAllLines($target,[string[]]($source+$extra),[Text.UTF8Encoding]::new($false))
"QUALIFIED_ACTION_KEYS=$($tracks.Count)"
"UNVERIFIED_CONFLICTS=$(($ambiguous.Keys|Sort-Object) -join ',')"
"ROLE_MOTION_SHA256=$((Get-FileHash $target).Hash)"
