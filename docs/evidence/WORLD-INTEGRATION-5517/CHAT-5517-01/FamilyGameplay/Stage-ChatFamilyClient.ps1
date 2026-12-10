$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$previous = Join-Path $base 'Candidate-ChatEmotionHud'
$candidate = Join-Path $base 'Candidate-ChatFamily'
$source = Join-Path $base 'Source\src'
$evidence = Join-Path $base 'ChatFamilyClientEvidence'
$dotnet = Join-Path (Split-Path -Parent $base) 'dotnet\dotnet.exe'
if (Test-Path -LiteralPath $candidate) { throw 'Family Client candidate already staged.' }
$prior = Get-Content -Raw -LiteralPath "$base\ChatEmotionHudEvidence\CandidateReceipt.json" | ConvertFrom-Json
foreach ($entry in $prior.ClientPins.PSObject.Properties) {
    $installed = Get-FileHash -LiteralPath (Join-Path $previous $entry.Name)
    if ($installed.Hash -ne $entry.Value) { throw "Previously verified pin changed: $($entry.Name)." }
}
Copy-Item -LiteralPath $previous -Destination $candidate -Recurse
$updated = @('OpenConquer.Client', 'OpenConquer.Networking')
foreach ($module in $updated) {
    Copy-Item -LiteralPath "$source\$module\bin\Release\net10.0\$module.dll" -Destination "$candidate\$module.dll" -Force
}

$pins = [ordered]@{}
foreach ($entry in $prior.ClientPins.PSObject.Properties) {
    $pins[$entry.Name] = (Get-FileHash -LiteralPath (Join-Path $candidate $entry.Name)).Hash
    $module = [IO.Path]::GetFileNameWithoutExtension($entry.Name)
    if ($entry.Name.EndsWith('.dll') -and $module -in $updated) {
        $expected = (Get-FileHash -LiteralPath "$source\$module\bin\Release\net10.0\$module.dll").Hash
    } else {
        $expected = $entry.Value
    }
    if ($pins[$entry.Name] -ne $expected) { throw "Family candidate pin mismatch: $($entry.Name)." }
}

$ErrorActionPreference = 'Continue'
& $dotnet run --project "$base\ChatFamilyClientProbe\ChatFamilyClientProbe.csproj" -c Release *> "$evidence\ClientProbe.log"
$probe = $LASTEXITCODE
Get-Content -LiteralPath "$evidence\ClientProbe.log"
if ($probe -ne 0) { throw "Clan Officer client codec probe exited $probe." }
& $dotnet exec --runtimeconfig "$candidate\OpenConquer.Client.runtimeconfig.json" --depsfile "$candidate\OpenConquer.Client.deps.json" "$candidate\OpenConquer.Client.Tests.dll" *> "$evidence\Catalog.log"
$catalog = $LASTEXITCODE
Get-Content -LiteralPath "$evidence\Catalog.log"
if ($catalog -ne 0) { throw "Signed catalog preflight exited $catalog." }

[ordered]@{ ClientPins = $pins; ClientProbeExitCode = $probe; SignedCatalogExitCode = $catalog; LiveActivated = $false } |
    ConvertTo-Json -Depth 3 | Tee-Object -FilePath "$evidence\CandidateReceipt.json"
