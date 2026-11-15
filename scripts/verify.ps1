$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    dotnet restore ClassicEvolution.sln --locked-mode
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
    dotnet build ClassicEvolution.sln --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    dotnet test ClassicEvolution.sln --configuration Release --no-build --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    dotnet run --project src/ClassicEvolution.Server --configuration Release --no-build -- --check-config config/server.json
    if ($LASTEXITCODE -ne 0) { throw 'Configuration check failed.' }
    dotnet run --project src/ClassicEvolution.Server --configuration Release --no-build -- --show-rules
    if ($LASTEXITCODE -ne 0) { throw 'Gameplay rule inspection failed.' }
    dotnet run --project src/ClassicEvolution.Server --configuration Release --no-build -- --inspect-frame 08003412AABBCCDD5451536572766572
    if ($LASTEXITCODE -ne 0) { throw 'Synthetic frame check failed.' }
} finally {
    Pop-Location
}
