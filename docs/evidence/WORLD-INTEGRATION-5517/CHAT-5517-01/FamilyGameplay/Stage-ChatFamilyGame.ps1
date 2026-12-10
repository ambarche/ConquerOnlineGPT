$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$overlay = Join-Path $base 'ChatControlsResumeServer'
$build = Join-Path $overlay 'Build-Family'
$runtimeRoot = 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517'
$previous = Join-Path $runtimeRoot 'IsolatedRuntime-CHAT-CONTROLS-RESUME'
$candidate = Join-Path $runtimeRoot 'IsolatedRuntime-CHAT-FAMILY'
$game = Join-Path $build 'Albetros.Game.exe'
$owner = Join-Path $build 'StartAlbetros.Loopback5517.exe'
$dotnet = Join-Path (Split-Path -Parent $base) 'dotnet\dotnet.exe'
$csc = Join-Path (Split-Path -Parent $base) 'dotnet\sdk\10.0.403\Roslyn\bincore\csc.dll'
$encoding = [Text.UTF8Encoding]::new($false)

if (Test-Path -LiteralPath $candidate) { throw 'Family candidate already staged.' }
$prior = Get-Content -Raw -LiteralPath "$overlay\CandidateReceipt.json" | ConvertFrom-Json
$hash = (Get-FileHash -LiteralPath $game).Hash
$ownerText = [IO.File]::ReadAllText("$overlay\Program.IsolatedLoopback5517.cs")
if (([regex]::Matches($ownerText, $prior.GameSHA256)).Count -ne 2) { throw 'Unexpected Game pin count in the existing launcher source.' }
$ownerPath = Join-Path $build 'Program.IsolatedLoopback5517.cs'
[IO.File]::WriteAllText($ownerPath, $ownerText.Replace($prior.GameSHA256, $hash), $encoding)
$plan = [IO.File]::ReadAllText("$overlay\Launcher.rsp")
$plan = $plan.Replace("$overlay\Build\StartAlbetros.Loopback5517.exe", $owner).Replace("$overlay\Program.IsolatedLoopback5517.cs", $ownerPath)
[IO.File]::WriteAllText("$build\Launcher.rsp", $plan, $encoding)
& $dotnet $csc "@$build\Launcher.rsp" | Tee-Object -FilePath "$build\LauncherBuild.log"
if ($LASTEXITCODE) { throw 'Family launcher compiler failed.' }

& robocopy.exe $previous $candidate /E /COPY:DAT /R:1 /W:1 /XF launch-loopback5517.log /NFL /NDL /NJS /NP
if ($LASTEXITCODE -ge 8) { throw 'Family candidate staging copy failed.' }
foreach ($role in @('Game', 'Login')) {
    $dst = Join-Path $candidate "Albetros.$role\bin\Debug\Albetros.Game.exe"
    if ((Get-FileHash -LiteralPath $dst).Hash -ne $prior.GameSHA256) { throw "Base Game pin mismatch under $role." }
    Copy-Item -LiteralPath $game -Destination $dst -Force
}
Copy-Item -LiteralPath $owner -Destination "$candidate\StartAlbetros.Loopback5517.exe" -Force
Push-Location $candidate
try {
    & "$candidate\StartAlbetros.Loopback5517.exe" --loopback-check | Tee-Object -FilePath "$build\LauncherCheck.log"
    if ($LASTEXITCODE) { throw 'Family candidate launcher integrity check failed.' }
} finally {
    Pop-Location
}
[ordered]@{
    GameSHA256 = $hash
    LauncherSHA256 = (Get-FileHash -LiteralPath "$candidate\StartAlbetros.Loopback5517.exe").Hash
    PreviousGameSHA256 = $prior.GameSHA256
    Runtime = $candidate
    LiveActivated = $false
} | ConvertTo-Json | Tee-Object -FilePath "$build\CandidateReceipt.json"
