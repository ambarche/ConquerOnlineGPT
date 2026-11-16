[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ClientDirectory,
    [switch]$SkipFreshCodeValidation
)

$ErrorActionPreference = 'Stop'
$expectedHashes = @{
    'Conquer.exe' = 'B6BA5AB8573EC073EA271F57B16FA14DE1C67BFB44EFD5AA7CFBFC0D3B488A62'
    'Server.dat'  = '0B4D366786AA4498C7E470F10FD8BCA716BC1D6CBDA1EB3894666183F8327A90'
    'version.dat' = '5078BCA8D0B0F7F9D30F3C1883E2B42F6D616761D312331A6CA7DD5776D590A8'
}

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT -or
    [Environment]::OSVersion.Version.Build -lt 22000) {
    throw 'This procedure requires Windows 11 (build 22000 or later).'
}

$clientPath = (Resolve-Path -LiteralPath $ClientDirectory).Path
foreach ($entry in $expectedHashes.GetEnumerator()) {
    $path = Join-Path $clientPath $entry.Key
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required 5517 file is missing: $($entry.Key)"
    }
    $actual = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    if ($actual -ne $entry.Value) {
        throw "Hash mismatch for $($entry.Key). Stop; this is not the audited 5517 artifact."
    }
}

$versionText = [IO.File]::ReadAllText((Join-Path $clientPath 'version.dat')).Trim([char]0).Trim()
if ($versionText -ne '5517') {
    throw "version.dat contains '$versionText', expected 5517."
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
Push-Location $repoRoot
try {
    $sdkVersion = (& dotnet --version).Trim()
    if ($LASTEXITCODE -ne 0 -or $sdkVersion -ne '10.0.404') {
        throw "Install .NET SDK 10.0.404. Detected: '$sdkVersion'."
    }

    if (-not $SkipFreshCodeValidation) {
        & dotnet restore ClassicEvolution.sln --locked-mode
        if ($LASTEXITCODE -ne 0) { throw 'Locked restore failed.' }
        & dotnet build ClassicEvolution.sln --configuration Release --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Release build failed.' }
        & dotnet test tests/ClassicEvolution.Protocol5517.Tests/ClassicEvolution.Protocol5517.Tests.csproj --configuration Release --no-build --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Phase 6 targeted tests failed.' }
    }
} finally {
    Pop-Location
}

[pscustomobject]@{
    Ready = $true
    WindowsBuild = [Environment]::OSVersion.Version.Build
    DotNetSdk = $sdkVersion
    ClientVersion = 5517
    ClientDirectory = $clientPath
    ExecutedClient = $false
    PublicListenerCreated = $false
    Compatibility = 'UNVERIFIED'
} | ConvertTo-Json
