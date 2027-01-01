# DY1. Read only the staged NewGeneration tables and loose black art.
param([string]$Client='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client',
    [ValidateSet('Armor','Helmet','Shield')][string[]]$Slot=@('Armor'),
    [ValidateRange(2,9)][int[]]$Color=@(2))
$ErrorActionPreference='Stop'
$icons=@{}
$models=@{}
$textures=@{}
$key=$null
foreach ($line in [IO.File]::ReadLines("$Client\ani\ItemMinIcon.Ani")) {
    if ($line.StartsWith('[')) {
        $key=$null
        if ($line -match '^\[Item([2-9](?:(?:11|13|14)\d{4}|900\d{3}))\]') { $key=[int]$Matches[1] }
    } elseif ($key -and $line -match '^Frame0=(.+)') { $icons[$key]=$Matches[1].Trim() }
}
foreach ($table in 'armor','armet','weapon') {
    $key=$null
    foreach ($line in [IO.File]::ReadLines("$Client\ini\$table.ini")) {
        if ($line.StartsWith('[')) {
            $key=$null
            if ($line -match '^\[(\d+)\]') { $key=[long]$Matches[1] }
        } elseif ($key -and $line -match '^Texture0=(\d+)') { $models["$table/$key"]=[int]$Matches[1] }
    }
}
foreach ($line in [IO.File]::ReadLines("$Client\ini\3dtexture.ini")) {
    if ($line -match '^(\d+)=(.+)') { $textures[[int]$Matches[1]]=$Matches[2].Trim() }
}
# Room art is packed. Only the mapping can be checked there.
$seen=@{}
foreach ($id in @($icons.Keys | ForEach-Object { $_ % 1000000 } | Sort-Object -Unique)) {
    if ($id -ge 900000) { $kind='Shield'; $table='weapon'; $bodies=@(0) }
    elseif ($id -ge 130000 -and $id -lt 140000) { $kind='Armor'; $table='armor'; $bodies=1..4 }
    else { $kind='Helmet'; $table='armet'; $bodies=1..4 }
    if ($kind -notin $Slot) { continue }
    foreach ($shade in $Color) {
        $icon=$icons[$shade*1000000+$id]
        $missing=foreach ($body in $bodies) {
            $model=if ($body) { $body*1000000+$id-($id%10) } else { $id }
            $red=$models["$table/$model"]
            if ($kind -eq 'Shield' -and $red -in 3900100,3900110) {
                # weapon.ini and 3dtexture.ini use 3900100..9900100 and 3900110..9900110.
                $texture=$red+($shade-3)*1000000
            } elseif ($red -and ($red % 1000) -in (300..399)) {
                $texture=$red+($shade-3)*100
            } else { "model $model"; continue }
            if (!$seen.ContainsKey($texture)) {
                $seen[$texture]=$textures[$texture] -and ($shade -ne 2 -or [IO.File]::Exists("$Client\$($textures[$texture])"))
            }
            if (!$seen[$texture]) { "$table $model texture $texture" }
        }
        [pscustomobject]@{Id=$id; Slot=$kind; Color=$shade; Icon=[bool]($icon -and ($shade -ne 2 -or [IO.File]::Exists("$Client\$icon"))); Missing=($missing -join ', ')}
    }
}
