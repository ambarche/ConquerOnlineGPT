param([switch]$ResumeStagedCandidate)
$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$previous = Join-Path $base 'Candidate-ChatControlsResume'
$candidate = Join-Path $base 'Candidate-ChatEmotionHud'
$built = Join-Path $base 'Source\src\OpenConquer.Client\bin\Release\net10.0\OpenConquer.Client.dll'
$evidence = Join-Path $base 'ChatEmotionHudEvidence'
$dotnet = Join-Path (Split-Path -Parent $base) 'dotnet\dotnet.exe'

$staged = Test-Path -LiteralPath $candidate
if ($staged -and !$ResumeStagedCandidate) { throw 'Candidate already exists. Inspect the staging receipt before retrying.' }
$prior = Get-Content -Raw -LiteralPath "$base\ChatControlsResumeServer\CandidateReceipt.json" | ConvertFrom-Json
if ((Get-FileHash -LiteralPath "$previous\OpenConquer.Client.dll").Hash -ne $prior.ClientSHA256) {
    throw 'Previously reviewed Client hash does not match its receipt.'
}

if (!$staged) {
    Copy-Item -LiteralPath $previous -Destination $candidate -Recurse
    Copy-Item -LiteralPath $built -Destination "$candidate\OpenConquer.Client.dll" -Force
}
$files = @('OpenConquer.Client.exe', 'OpenConquer.Client.dll', 'OpenConquer.Client.Tests.dll',
    'OpenConquer.Client.runtimeconfig.json', 'OpenConquer.Client.deps.json',
    'OpenConquer.Content.dll', 'OpenConquer.Platform.dll', 'OpenConquer.Networking.dll', 'OpenConquer.Rendering.dll')
$pins = [ordered]@{}
foreach ($name in $files) {
    $pins[$name] = (Get-FileHash -LiteralPath "$candidate\$name").Hash
    if ($name -ne 'OpenConquer.Client.dll' -and $pins[$name] -ne (Get-FileHash -LiteralPath "$previous\$name").Hash) {
        throw "Candidate dependency changed: $name"
    }
}
if ($pins['OpenConquer.Client.dll'] -ne (Get-FileHash -LiteralPath $built).Hash) {
    throw 'Staged Client does not match the build.'
}

$ErrorActionPreference = 'Continue'
& $dotnet run --project "$base\ChatEmotionProbe\ChatEmotionProbe.csproj" -c Release *> "$evidence\ClientProbe.log"
$probeExit = $LASTEXITCODE
Get-Content -LiteralPath "$evidence\ClientProbe.log"
if ($probeExit -ne 0) { throw "Emotion probe exited $probeExit." }

& $dotnet exec --runtimeconfig "$candidate\OpenConquer.Client.runtimeconfig.json" --depsfile "$candidate\OpenConquer.Client.deps.json" "$candidate\OpenConquer.Client.Tests.dll" *> "$evidence\Catalog.log"
$catalogExit = $LASTEXITCODE
Get-Content -LiteralPath "$evidence\Catalog.log"
if ($catalogExit -ne 0) { throw "Signed catalog preflight exited $catalogExit." }

[ordered]@{
    PreviousClientSHA256 = $prior.ClientSHA256
    StagedClientSHA256 = $pins['OpenConquer.Client.dll']
    ClientPins = $pins
    ClientProbeExitCode = $probeExit
    SignedCatalogExitCode = $catalogExit
    LiveActivated = $false
} | ConvertTo-Json -Depth 3 | Tee-Object -FilePath "$evidence\CandidateReceipt.json"
