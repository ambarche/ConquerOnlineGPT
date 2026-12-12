param([Parameter(Mandatory=$true)][string]$OriginalIni,[Parameter(Mandatory=$true)][string]$PriorMonsterIndex,[Parameter(Mandatory=$true)][string]$Destination)
$ErrorActionPreference='Stop'
if((Get-FileHash -LiteralPath $OriginalIni -Algorithm SHA256).Hash -ne '9951727AA1ED461FDBB083CC49FB35299FBD15A146A2289F842A6C5DF33533F1'){throw 'Original 5517 motion index hash mismatch.'}
$map=[ordered]@{}
foreach($line in Get-Content -LiteralPath $PriorMonsterIndex){
    $k,$v=$line.Split('=',2)
    if($k -notmatch '^\d+$' -or $v -notmatch '^c3/monster/[A-Za-z0-9_/.-]+\.c3$' -or $v.Contains('..')){throw 'Invalid prior monster index'}
    $map[$k]=$v
}
foreach($line in Get-Content -LiteralPath $OriginalIni){
    if($line -match '^(\d+)=(c3/(?:ghost/(?:098|099)/\d+|000[1-4]/000/(?:100|101|110|111|120|121|130|270))\.c3)$'){
        $k=[uint64]$Matches[1];$v=$Matches[2]
        if($v.StartsWith('c3/ghost/') -or $k%1000000 -in @(100,101,102,103,110,111,120,121,130,270)){$map[[string]$k]=$v}
    }
}
[IO.File]::WriteAllLines($Destination,[string[]]@($map.GetEnumerator()|ForEach-Object{"$($_.Key)=$($_.Value)"}),(New-Object Text.UTF8Encoding($false)))
Get-FileHash -LiteralPath $Destination -Algorithm SHA256
