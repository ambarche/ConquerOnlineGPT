param(
    [Parameter(Mandatory=$true)][string]$ClientDirectory,
    [Parameter(Mandatory=$true)][string]$RuntimeHost,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{7}$')][string]$Version,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [string]$PreviousClientDirectory,
    [ValidatePattern('^[0-9a-fA-F]{7}$')][string]$PreviousVersion,
    [switch]$BundleRuntime,
    [switch]$RunStartupTest
)
$ErrorActionPreference='Stop'
# Build from a previously reviewed first-party WindowsLogin package only.
# Fixed private loopback channel; compiled manifest/runtime host pins.
$client=(Resolve-Path -LiteralPath $ClientDirectory).Path
$runtime=(Resolve-Path -LiteralPath $RuntimeHost).Path
if((Split-Path $runtime -Leaf) -ne 'dotnet.exe' -or (Get-AuthenticodeSignature -LiteralPath $runtime).Status -ne 'Valid'){throw 'Expected a trusted .NET host'}
if(Test-Path -LiteralPath $OutputDirectory){throw 'Output directory must not exist'}
if([bool]$PreviousClientDirectory -ne [bool]$PreviousVersion){throw 'Supply both previous package and version or neither'}
$files=@('ClassicEvolution.WindowsLogin.deps.json','ClassicEvolution.WindowsLogin.dll','ClassicEvolution.WindowsLogin.exe','ClassicEvolution.WindowsLogin.runtimeconfig.json')
foreach($name in $files){if(!(Test-Path -LiteralPath (Join-Path $client $name) -PathType Leaf)){throw "Missing reviewed client file: $name"}}
$out=(New-Item -ItemType Directory -Path $OutputDirectory).FullName
$release=(New-Item -ItemType Directory -Path (Join-Path $out 'Release')).FullName
$cache=(New-Item -ItemType Directory -Path (Join-Path $out 'PatchCache')).FullName
foreach($name in $files){Copy-Item -LiteralPath (Join-Path $client $name) -Destination $release}
function Write-Manifest($dir,$version,$path){
    @("version=$version")+@($files | Sort-Object | ForEach-Object{(Get-FileHash -LiteralPath (Join-Path $dir $_)).Hash+' '+$_}) | Set-Content -LiteralPath $path -Encoding UTF8
}
$targetManifest=Join-Path $release 'client-manifest.txt'
Write-Manifest $release $Version $targetManifest
foreach($name in $files+@('client-manifest.txt')){Copy-Item -LiteralPath (Join-Path $release $name) -Destination $cache}
if($PreviousClientDirectory){
    $previous=(Resolve-Path -LiteralPath $PreviousClientDirectory).Path
    $dest=(New-Item -ItemType Directory -Path (Join-Path $out 'WindowsClient')).FullName
    foreach($name in $files){Copy-Item -LiteralPath (Join-Path $previous $name) -Destination $dest}
    Write-Manifest $dest $PreviousVersion (Join-Path $out 'client-manifest.txt')
}
$runtimeHash=(Get-FileHash -LiteralPath $runtime).Hash
$manifestHash=(Get-FileHash -LiteralPath $targetManifest).Hash
$runtimeSetting=$runtime
if($BundleRuntime){
    $runtimeSource=Split-Path $runtime -Parent
    $bundle=(New-Item -ItemType Directory -Path (Join-Path $out 'Runtime')).FullName
    foreach($name in 'dotnet.exe','LICENSE.txt','ThirdPartyNotices.txt'){Copy-Item -LiteralPath (Join-Path $runtimeSource $name) -Destination $bundle}
    $hostDir=(New-Item -ItemType Directory -Path (Join-Path $bundle 'host')).FullName
    $shared=(New-Item -ItemType Directory -Path (Join-Path $bundle 'shared')).FullName
    Copy-Item -LiteralPath (Join-Path $runtimeSource 'host\fxr') -Destination $hostDir -Recurse
    foreach($name in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App'){Copy-Item -LiteralPath (Join-Path $runtimeSource ('shared\'+$name)) -Destination $shared -Recurse}
    $runtimeSetting='Runtime\dotnet.exe'
}
@($runtimeSetting,$runtimeHash) | Set-Content -LiteralPath (Join-Path $out 'runtime-local.txt') -Encoding UTF8
$pin=Join-Path $out 'ReleasePin.cs'
('internal static class ReleasePin { public const string ManifestHash="'+$manifestHash+'"; public const string RuntimeHash="'+$runtimeHash+'"; public const string PatchOrigin="http://127.0.0.1:18765/"; }') | Set-Content -LiteralPath $pin -Encoding UTF8
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe=Join-Path $out 'Classic Evolution Launcher.exe'
& $csc /nologo /target:winexe /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$exe" (Join-Path $PSScriptRoot 'Launcher.cs') $pin
if($LASTEXITCODE -ne 0){throw 'Launcher build failed'}
$patchHost=Join-Path $out 'PatchHost.exe'
& $csc /nologo /target:exe /optimize+ "/out:$patchHost" (Join-Path $PSScriptRoot 'PatchHost.cs')
if($LASTEXITCODE -ne 0){throw 'Patch host build failed'}
$checks=@('--patch','--check')
if($RunStartupTest){$checks+=@('--startup-test')}
foreach($arg in $checks){
    $p=Start-Process -FilePath $exe -ArgumentList $arg -PassThru -Wait
    if($p.ExitCode -ne 0){throw "Launcher $arg failed"}
}
Write-Output $exe
