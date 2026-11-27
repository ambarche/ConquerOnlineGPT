param(
    [Parameter(Mandatory=$true)][string]$ClientDirectory,
    [Parameter(Mandatory=$true)][string]$RuntimeHost,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{7}$')][string]$Version,
    [Parameter(Mandatory=$true)][string]$OutputDirectory
)
$ErrorActionPreference='Stop'
# Use only a previously reviewed and built ClassicEvolution.WindowsLogin package.
# This generates a local integrity baseline, NOT a signed distribution manifest.
$client=(Resolve-Path -LiteralPath $ClientDirectory).Path
$runtime=(Resolve-Path -LiteralPath $RuntimeHost).Path
if((Split-Path $runtime -Leaf) -ne 'dotnet.exe' -or (Get-AuthenticodeSignature -LiteralPath $runtime).Status -ne 'Valid'){throw 'Expected a trusted .NET host'}
if(Test-Path -LiteralPath $OutputDirectory){throw 'Output directory must not exist'}
$files=@('ClassicEvolution.WindowsLogin.deps.json','ClassicEvolution.WindowsLogin.dll','ClassicEvolution.WindowsLogin.exe','ClassicEvolution.WindowsLogin.runtimeconfig.json')
foreach($name in $files){if(!(Test-Path -LiteralPath (Join-Path $client $name) -PathType Leaf)){throw "Missing reviewed client file: $name"}}
$out=(New-Item -ItemType Directory -Path $OutputDirectory).FullName
$dest=(New-Item -ItemType Directory -Path (Join-Path $out 'WindowsClient')).FullName
foreach($name in $files){Copy-Item -LiteralPath (Join-Path $client $name) -Destination $dest}
@("version=$Version")+@($files | Sort-Object | ForEach-Object{(Get-FileHash -LiteralPath (Join-Path $dest $_)).Hash+' '+$_}) | Set-Content -LiteralPath (Join-Path $out 'client-manifest.txt') -Encoding UTF8
@($runtime,(Get-FileHash -LiteralPath $runtime).Hash) | Set-Content -LiteralPath (Join-Path $out 'runtime-local.txt') -Encoding UTF8
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe=Join-Path $out 'Classic Evolution Launcher.exe'
& $csc /nologo /target:winexe /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$exe" (Join-Path $PSScriptRoot 'Launcher.cs')
if($LASTEXITCODE -ne 0){throw 'Launcher build failed'}
$p=Start-Process -FilePath $exe -ArgumentList '--check' -PassThru -Wait
if($p.ExitCode -ne 0){throw 'Launcher integrity check failed'}
Write-Output $exe
