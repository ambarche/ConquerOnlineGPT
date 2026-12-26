param([Parameter(Mandatory=$true)][string]$Client)
$ErrorActionPreference = 'Stop'

# StatusTips keys identify UI entries. They are not Albetros Effect1 bit positions.
function Read-ArtTable([string]$file, [string]$keys) {
    $table = @{}
    $section = ''
    switch -Regex -File (Join-Path $Client $file) {
        '^\[([^]]+)\]' { $section = $Matches[1]; continue }
        $keys {
            if (!$table.ContainsKey($section)) { $table[$section] = @{} }
            $table[$section][$Matches[1]] = $Matches[2].Trim()
        }
    }
    return $table
}
$tips = Read-ArtTable 'ini\StatusTips.ini' '^(Icon|Effect)=(.+)'
$effects = Read-ArtTable 'ini\effect.ini' '^(AniTitle)=(.+)'
$frames = Read-ArtTable 'ani\effect.ani' '^(FrameAmount|Frame\d+)=(.+)'
$models = Read-ArtTable 'ini\3DEffect.ini' '^(Amount|EffectId\d+|TextureId\d+)=(.+)'
$objects = (Read-ArtTable 'ini\3DEffectObj.ini' '^(\d+)=(.+)')['']
$textures = (Read-ArtTable 'ini\3DTexture.ini' '^(\d+)=(.+)')['']
$fallback = (Get-FileHash -LiteralPath "$Client\data\ItemMinIcon\Default.dds").Hash

foreach ($id in $tips.Keys | Sort-Object { [int]$_ }) {
    $tip = $tips[$id]
    $paths = @(
        if ($tip.Effect) {
            $model = $models[$tip.Effect]
            for ($i = 0; $i -lt [int]$model.Amount; $i++) {
                [string]$objects[$model["EffectId$i"]]
                [string]$textures[$model["TextureId$i"]]
            }
        } else {
            $ani = $frames[$effects[$tip.Icon].AniTitle]
            for ($i = 0; $i -lt [int]$ani.FrameAmount; $i++) {
                [string]$ani["Frame$i"]
            }
        }
    )
    if (!$paths.Count -or $paths -contains '') { throw "Incomplete StatusTips entry [$id]" }
    $noLooseFile = @()
    $defaults = @()
    foreach ($path in $paths) {
        $file = Join-Path $Client $path
        if (![IO.File]::Exists($file)) { $noLooseFile += $path }
        elseif ((Get-FileHash -LiteralPath $file).Hash -eq $fallback) { $defaults += $path }
    }
    [pscustomobject]@{ Id = $id; Art = "$($tip.Effect)$($tip.Icon)"; NoLooseFile = $noLooseFile; PackagesChecked = $false; Defaults = $defaults }
}
