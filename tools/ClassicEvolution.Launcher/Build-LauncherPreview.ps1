param(
    [Parameter(Mandatory=$true)][string]$ClientDirectory,
    [Parameter(Mandatory=$true)][string]$RuntimeHost,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{7}$')][string]$Version,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [string]$PreviousClientDirectory,
    [ValidatePattern('^[0-9a-fA-F]{7}$')][string]$PreviousVersion
)
$ErrorActionPreference='Stop'
# Build only from an independently reviewed first-party WindowsLogin package.
# The cache manifest hash is compiled into the launcher; no remote release signing.
$client=(Resolve-Path -LiteralPath $ClientDirectory).Path
$runtime=(Resolve-Path -LiteralPath $RuntimeHost).Path
if((Split-Path $runtime -Leaf) -ne 'dotnet.exe' -or (Get-AuthenticodeSignature -LiteralPath $runtime).Status -ne 'Valid'){throw 'Expected a trusted .NET host'}
if(Test-Path -LiteralPath $OutputDirectory){throw 'Output directory must not exist'}
if([bool]$PreviousClientDirectory -ne [bool]$PreviousVersion){throw 'Supply both previous package and version or neither'}
$files=@('ClassicEvolution.WindowsLogin.deps.json','ClassicEvolution.WindowsLogin.dll','ClassicEvolution.WindowsLogin.exe','ClassicEvolution.WindowsLogin.runtimeconfig.json')
$previous=$client
$installedVersion=$Version
if($PreviousClientDirectory){$previous=(Resolve-Path -LiteralPath $PreviousClientDirectory).Path;$installedVersion=$PreviousVersion}
foreach($dir in @($client,$previous)){foreach($name in $files){if(!(Test-Path -LiteralPath (Join-Path $dir $name) -PathType Leaf)){throw "Missing reviewed client file: $name"}}}
$out=(New-Item -ItemType Directory -Path $OutputDirectory).FullName
$dest=(New-Item -ItemType Directory -Path (Join-Path $out 'WindowsClient')).FullName
$cache=(New-Item -ItemType Directory -Path (Join-Path $out 'PatchCache')).FullName
foreach($name in $files){
    Copy-Item -LiteralPath (Join-Path $client $name) -Destination $cache
    Copy-Item -LiteralPath (Join-Path $previous $name) -Destination $dest
}
function Write-Manifest($dir,$version,$path){
    @("version=$version")+@($files | Sort-Object | ForEach-Object{(Get-FileHash -LiteralPath (Join-Path $dir $_)).Hash+' '+$_}) | Set-Content -LiteralPath $path -Encoding UTF8
}
$targetManifest=Join-Path $cache 'client-manifest.txt'
Write-Manifest $cache $Version $targetManifest
Write-Manifest $dest $installedVersion (Join-Path $out 'client-manifest.txt')
$runtimeHash=(Get-FileHash -LiteralPath $runtime).Hash
$manifestHash=(Get-FileHash -LiteralPath $targetManifest).Hash
@($runtime,$runtimeHash) | Set-Content -LiteralPath (Join-Path $out 'runtime-local.txt') -Encoding UTF8
$pin=Join-Path $out 'ReleasePin.cs'
('internal static class ReleasePin { public const string ManifestHash="'+$manifestHash+'"; public const string RuntimeHash="'+$runtimeHash+'"; }') | Set-Content -LiteralPath $pin -Encoding UTF8
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe=Join-Path $out 'Classic Evolution Launcher.exe'
& $csc /nologo /target:winexe /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$exe" (Join-Path $PSScriptRoot 'Launcher.cs') $pin
if($LASTEXITCODE -ne 0){throw 'Launcher build failed'}
foreach($arg in '--patch','--check'){
    $p=Start-Process -FilePath $exe -ArgumentList $arg -PassThru -Wait
    if($p.ExitCode -ne 0){throw "Launcher $arg failed"}
}
Write-Output $exe
