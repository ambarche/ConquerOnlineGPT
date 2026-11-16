[CmdletBinding()]
param(
    [ValidateRange(1024, 65535)]
    [int]$LoginPort = 9958
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$artifactDirectory = Join-Path $repoRoot 'artifacts\gmtest\phase6'
[IO.Directory]::CreateDirectory($artifactDirectory) | Out-Null
$timestamp = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ')
$logPath = Join-Path $artifactDirectory "login-observation-$timestamp.jsonl"

Write-Host 'Starting the sanitized 5517 observation probe on loopback only.'
Write-Host "Endpoint: 127.0.0.1:$LoginPort"
Write-Host "Sanitized log: $logPath"
Write-Host 'This does not authenticate a client. Press Ctrl+C to stop it.'
Write-Host 'The script does not edit Server.dat and does not start Conquer.exe.'

Push-Location $repoRoot
try {
    & dotnet run --project src/ClassicEvolution.GMTest/ClassicEvolution.GMTest.csproj `
        --configuration Release --no-build -- `
        --realm-config config/realms/gmtest.json --login-port $LoginPort 2>&1 |
        Tee-Object -FilePath $logPath
    if ($LASTEXITCODE -ne 0) { throw 'The GMTest observation probe failed.' }
} finally {
    Pop-Location
}
