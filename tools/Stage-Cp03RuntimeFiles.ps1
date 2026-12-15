# CP03 local runtime staging. Does not start a process, connect to SQL, or modify originals.
[CmdletBinding()]
param([string]$Root='D:\CQ GPT')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$stage=Join-Path $Root 'Albetros-Validation\SessionIntegration-20261209\PairStaging-20261209\Candidate'
$source=Join-Path $Root 'Albetros1.1 source'
$schema='ce_cp03_native5987_test'
$user='ce_cp03_local'
$utf=New-Object System.Text.UTF8Encoding($false)
function Write-Exact([string]$Path,[string]$Text) {
    if(Test-Path -LiteralPath $Path) {
        if([IO.File]::ReadAllText($Path) -cne $Text){throw "Existing staged config differs: $Path"}
    } else { [IO.File]::WriteAllText($Path,$Text,$utf) }
}
function Copy-Exact([string]$From,[string]$To) {
    $item=Get-Item -LiteralPath $From
    if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Reparse point rejected: $From"}
    $hash=(Get-FileHash -LiteralPath $From).Hash
    if(!(Test-Path -LiteralPath $To)){
        $null=New-Item -ItemType Directory -Force -Path (Split-Path -Parent $To)
        Copy-Item -LiteralPath $From -Destination $To
    }
    if((Get-FileHash -LiteralPath $To).Hash -ne $hash){throw "Stage mismatch: $To"}
}
$cfg=(@(
    'String:Database.Host = 127.0.0.1'
    "String:Database.User = $user"
    'String:Database.Pass = NOT_CONFIGURED'
    "String:Database.Name = $schema"
    'String:Game.IP = 169.254.68.168'
) -join [Environment]::NewLine)+[Environment]::NewLine
foreach($role in @('Game','Login')){
    $src=Join-Path $source "Albetros.$role\bin\Debug"
    $dst=Join-Path $stage $role
    if(!(Test-Path -LiteralPath (Join-Path $dst "Albetros.$role.exe"))){throw "Missing candidate $role"}
    $exeConfig="Albetros.$role.exe.config"
    if((Get-FileHash -LiteralPath (Join-Path $src $exeConfig)).Hash -ne '4CF8ADD051822226E6750F3630BBAA48403530E97F6D79728CA47DEB0B2F2B2C'){throw "Unexpected CLR config $role"}
    Copy-Exact (Join-Path $src $exeConfig) (Join-Path $dst $exeConfig)
    Write-Exact (Join-Path $dst "config_$($env:COMPUTERNAME).cfg") $cfg
    Write-Exact (Join-Path $dst 'config_default.cfg') $cfg
    $xml=New-Object System.Xml.XmlDocument
    $xml.Load((Join-Path $src "$($env:COMPUTERNAME).cfg.xml"))
    $nodes=@($xml.SelectNodes('//*[local-name()="property" and @name="connection.connection_string"]'))
    if($nodes.Count -ne 1){throw "Unexpected NHibernate configuration $role"}
    $nodes[0].InnerText="Server=127.0.0.1;Database=$schema;User ID=$user;SslMode=Required;Pooling=false"
    $elements=@($xml.SelectNodes('//*[not(*)]'))
    foreach($element in $elements){
        if($element.LocalName -ne 'property' -or $element.GetAttribute('name') -notin @('connection.connection_string','connection.driver_class','dialect','proxyfactory.factory_class')){throw "Unexpected XML setting $role"}
    }
    Write-Exact (Join-Path $dst "$($env:COMPUTERNAME).cfg.xml") $xml.OuterXml
}
$src=Join-Path $source 'Albetros.Game\bin\Debug'
$dst=Join-Path $stage 'Game'
$spec=@(
    @{Dir='Map\ini';Extensions=@('.dat')},
    @{Dir='Map\Map';Extensions=@('.dmap','.pul','.scene','.part','.smap')},
    @{Dir='Native5987Maps\ini';Extensions=@('.dat')},
    @{Dir='Native5987Maps\map';Extensions=@('.smap')},
    @{Dir='Misc';Extensions=@('.ini','.txt','.dat')},
    @{Dir='NPCs';Extensions=@('.npc')}
)
$count=0
foreach($entry in $spec){
    $path=Join-Path $src $entry.Dir
    $files=if($entry.Dir -eq 'NPCs'){Get-ChildItem -LiteralPath $path -File}else{Get-ChildItem -LiteralPath $path -Recurse -File}
    foreach($f in $files){
        if($f.Extension.ToLowerInvariant() -notin $entry.Extensions -or $f.FullName -match '\\\.svn\\'){continue}
        $relative=$f.FullName.Substring($src.Length+1)
        Copy-Exact $f.FullName (Join-Path $dst $relative)
        $count++
    }
}
$pins=@{
    'Native5987Maps\ini\GameMap.dat'='D41B4C335F184C219F8F86A2D7E22903F1F7DD99008FEFED94A0DAFF1586201F'
    'Native5987Maps\map\smap\1002.smap'='C454D719FFBAE85C8B974BE8C7CF10762EE1072F60592B3E4ECCF14E79B9E5BA'
}
foreach($key in $pins.Keys){if((Get-FileHash -LiteralPath (Join-Path $dst $key)).Hash -ne $pins[$key]){throw "Native map pin mismatch: $key"}}
[pscustomobject]@{Result='RUNTIME_FILES_STAGE_PASS';DataFiles=$count;Configs=8;NativeMapPins=2;Schema=$schema;DatabaseCreated=$false;RuntimeStarted=$false}|ConvertTo-Json -Compress
