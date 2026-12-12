param([Parameter(Mandatory=$true)][string]$OriginalIni,[Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference='Stop'
$expected='9951727AA1ED461FDBB083CC49FB35299FBD15A146A2289F842A6C5DF33533F1'
if((Get-FileHash -LiteralPath $OriginalIni).Hash -ne $expected){throw 'Original 5517 motion index hash mismatch'}
$entries=[ordered]@{}
foreach($line in Get-Content -LiteralPath $OriginalIni){
    if($line -match '^(\d{1,10})=(c3/monster/[A-Za-z0-9_/-]+\.c3)\s*$'){
        $key=[uint64]$Matches[1]
        $path=$Matches[2]
        if($key%1000000 -in @(100,101,102,103,110,111,120,121,130,190,250)){
            $entries[[string]$key]=$path
        }
    }
}
if($entries.Count -ne 2240){throw 'Unexpected original motion index count'}
[IO.File]::WriteAllLines($Output,[string[]]@($entries.Keys|ForEach-Object{"$_=$($entries[$_])"}),[Text.UTF8Encoding]::new($false))
if((Get-FileHash -LiteralPath $Output).Hash -ne '85289BE48916B68995C9A85EE39E36CB0CECC702394A0BD9E91D7C2FF1A5E1D0'){throw 'Extracted motion index hash mismatch'}
