# Read-only build input inspection. Does not compile, load assemblies or launch binaries.
# This is deliberately not an executable build recipe.
[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$owner = 'D:\CQ GPT\Albetros-Validation\FinalLauncherIntegrationQualification-20261206\Source'
$references = 'D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\References\Game'
$sourceNames = @('Launcher.cs','IntegratedAlbetrosLifecycle.cs','OriginalBaseline.cs','NewGenerationProfile.cs','NewGenerationInstallation.cs','OriginalRepair.cs')
$ownerNames = @('Program.Native5987.cs','PrivateEndpoint.cs','BoundPort.cs')
$refNames = @('mscorlib.dll','System.dll','System.Core.dll','System.Data.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Xml.dll','MySql.Data.dll')
$inputs = @(
    foreach ($name in $sourceNames) { Join-Path $PSScriptRoot $name }
    foreach ($name in $ownerNames) { Join-Path $owner $name }
    foreach ($name in $refNames) { Join-Path $references $name }
)
foreach ($path in $inputs) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing input: $path" }
    $item = Get-Item -LiteralPath $path
    if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Unexpected link: $path" }
}
$pin = Join-Path (Split-Path -Parent $PSScriptRoot) 'Build\BlockedInstallationPins.cs'
if (-not (Test-Path -LiteralPath $pin -PathType Leaf)) { throw 'Historical pin file missing.' }
$text = Get-Content -LiteralPath $pin -Raw
if ($text -match 'EndpointConfiguration\s*=\s*""') {
    Write-Output 'CLIENT_ENDPOINT_CONFIGURATION_MISSING'
}
Write-Output 'INPUT_FILES_PRESENT (presence only; not full build qualification)'
Write-Output 'BUILD_NOT_RUN: production client pin and approved build scope are required.'
