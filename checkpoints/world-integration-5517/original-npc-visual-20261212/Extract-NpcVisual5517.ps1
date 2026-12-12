[CmdletBinding()]
param(
    [string]$RetailIni = 'D:\CQ GPT\5517 client\ini',
    [string]$OutputPath = (Join-Path $PSScriptRoot 'NpcVisual5517.tsv')
)
$ErrorActionPreference = 'Stop'
$pins = [ordered]@{
    'npc.ini'='0813A51F0929DCACA7FDB9376AC54CDEA862790FF8471CA3AEED304161E8D318'
    '3DSimpleObj.ini'='F34F56332383809968074CEDA1130507011583D0FA79610110DCF66BCF3D7EFC'
    '3dobj.ini'='9202DE93AA033D9A32BAB73E72A1FE7BEE659EE36AC7CE87C9C92CF3EA49E822'
    '3dtexture.ini'='6BE2FECE83FD052BD211712D9A705191197F5510E0DF8208F4E253DAB155BE92'
}
foreach($pin in $pins.GetEnumerator()){
    if((Get-FileHash -LiteralPath (Join-Path $RetailIni $pin.Key)).Hash -ne $pin.Value){throw "Source INI changed: $($pin.Key)"}
}
function Read-Ini($file){
    $map=@{};$section=$null
    foreach($line in [IO.File]::ReadAllLines($file,[Text.Encoding]::GetEncoding(936))){
        if($line -match '^\[([^\]]+)\]'){
            $section=$matches[1];if(!$map.ContainsKey($section)){$map[$section]=@{}}
        }elseif($section -and $line -match '^([^=]+)=(.*)$'){
            $map[$section][$matches[1].Trim()]=$matches[2].Trim()
        }
    }
    return $map
}
function Read-Paths($file){
    $map=@{}
    foreach($line in [IO.File]::ReadAllLines($file,[Text.Encoding]::GetEncoding(936))){
        if($line -match '^(\d+)=(c3/.+)$'){$map[[uint64]$matches[1]]=$matches[2]}
    }
    return $map
}
$n=Read-Ini "$RetailIni\npc.ini"
$simple=Read-Ini "$RetailIni\3DSimpleObj.ini"
$obj=Read-Paths "$RetailIni\3dobj.ini"
$tex=Read-Paths "$RetailIni\3dtexture.ini"
$rows=New-Object 'System.Collections.Generic.List[string]'
foreach($section in ($n.Keys|Sort-Object)){
    if($section -notmatch '^NpcType(\d+)$'){continue}
    $type=[uint32]$matches[1];$entry=$n[$section];$id=0
    if(![uint32]::TryParse($entry.SimpleObjID,[ref]$id)){continue}
    $part=$simple["ObjIDType$id"]
    if(!$part -or $part.PartAmount -ne '1' -or !$part.Part0 -or !$part.Texture0){continue}
    $mesh=$obj[[uint64]$part.Part0];$texture=$tex[[uint64]$part.Texture0]
    if(!$mesh -or !$texture -or $mesh -notmatch '\.c3$' -or $texture -notmatch '\.dds$'){continue}
    $name=$entry.Name
    if(!$name -or $name -match '[^\x20-\x7E]|\?'){$name=''}
    $rows.Add(("$type"+[char]9+$name+[char]9+$mesh+[char]9+$texture))
}
[IO.File]::WriteAllLines($OutputPath,$rows,[Text.UTF8Encoding]::new($false))
$hash=(Get-FileHash -LiteralPath $OutputPath).Hash
if($rows.Count -ne 1051 -or $hash -ne 'B027FF9FCCB52F5D6575DB1BC0DFCEBCBF2ECB989DBE7FA1B413C6D55A9828BA'){throw 'Extracted original NPC index does not match reviewed receipt'}
"NPC_MAPPING_ROWS=$($rows.Count) SHA256=$hash"
