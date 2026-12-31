# DY1. Read only the staged NewGeneration tables and loose black art.
param([string]$Client='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client')
$ErrorActionPreference='Stop'
$icons=@{}
$models=@{}
$textures=@{}
$key=$null
foreach ($line in [IO.File]::ReadLines("$Client\ani\ItemMinIcon.Ani")) {
    if ($line.StartsWith('[')) {
        $key=$null
        if ($line -match '^\[Item([23]13\d{4})\]') { $key=[int]$Matches[1] }
    } elseif ($key -and $line -match '^Frame0=(.+)') { $icons[$key]=$Matches[1].Trim() }
}
$key=$null
foreach ($line in [IO.File]::ReadLines("$Client\ini\armor.ini")) {
    if ($line.StartsWith('[')) {
        $key=$null
        if ($line -match '^\[(\d+)\]') { $key=[int]$Matches[1] }
    } elseif ($key -and $line -match '^Texture0=(\d+)') { $models[$key]=[int]$Matches[1] }
}
foreach ($line in [IO.File]::ReadLines("$Client\ini\3dtexture.ini")) {
    if ($line -match '^(\d+)=(.+)') { $textures[[int]$Matches[1]]=$Matches[2].Trim() }
}
$seen=@{}
foreach ($id in @($icons.Keys | ForEach-Object { $_ % 1000000 } | Sort-Object -Unique)) {
    $icon=$icons[2000000+$id]
    $missing=foreach ($body in 1..4) {
        $model=$body*1000000+$id-($id%10)
        $red=$models[$model]
        if (!$red -or ($red % 1000) -notin (300..399)) { "model $model"; continue }
        $black=$red-100
        if (!$seen.ContainsKey($black)) {
            $seen[$black]=$textures[$black] -and [IO.File]::Exists("$Client\$($textures[$black])")
        }
        if (!$seen[$black]) { "body $body texture $black" }
    }
    [pscustomobject]@{Id=$id; Icon=[bool]($icon -and [IO.File]::Exists("$Client\$icon")); Missing=($missing -join ', ')}
}
