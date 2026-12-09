$ErrorActionPreference = 'Stop'
$b = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$c = Join-Path $b 'REUSE-MOVEMENT-05\Candidate'
$dest = Join-Path $b 'WORLD-INTEGRATION-03-AvailableMaps'
$expected = '9BCDBC52BC6BB984CA6C01E78043501DCE7110770A6323F63948805BA2717A94'
$expectedClient = 'A101B603636B1741D310EB21D58203885CDE04835880DC19B3707884B199F043'
if ((Get-FileHash -LiteralPath "$dest\manifest.json" -Algorithm SHA256).Hash -ne $expected) { throw 'Manifest changed; verify content again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Client.dll" -Algorithm SHA256).Hash -ne $expectedClient) { throw 'Client DLL changed; review candidate again' }
$expectedRenderer = 'D33D147352988DFCF597DB8A010CCCF874E9FBE3888FD14269D1A78B7396CE6B'
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Rendering.dll" -Algorithm SHA256).Hash -ne $expectedRenderer) { throw 'Renderer DLL changed; review candidate again' }
$expectedGame = '109FC8CCC919B1071714FEF005BB1051D0D243BF01B05982A46AB15DCC8622A7'
$game = @(Get-Process -Name 'Albetros.Game' -ErrorAction SilentlyContinue)
if ($game.Count -ne 1 -or !$game[0].Path -or (Get-FileHash -LiteralPath $game[0].Path -Algorithm SHA256).Hash -ne $expectedGame) {
    throw 'Movement client requires the reviewed REUSE-MOVEMENT-03 Game candidate running. No server changes made.'
}
if (Get-Process -Name 'OpenConquer.Client' -ErrorAction SilentlyContinue) { throw 'Close the existing OpenConquer client normally first.' }
$run = Join-Path $PSScriptRoot ('WorldEntryRuns\' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $run -ErrorAction Stop | Out-Null
$stdout = Join-Path $run 'Client-WorldEntry.stdout.log'
$stderr = Join-Path $run 'Client-WorldEntry.log'
$payload = Join-Path $dest 'payload'
$arguments = '--content-root "' + $payload + '"'
Write-Host "Client stdout: $stdout"
Write-Host "Client stderr: $stderr"
# Native stderr is diagnostic data, not a PowerShell error stream.
$process = Start-Process -FilePath "$c\OpenConquer.Client.exe" -WorkingDirectory $c -ArgumentList $arguments -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
Write-Host "Client PID: $($process.Id)"
$null = $process.Handle
$process.WaitForExit()
$code = $process.ExitCode
[ordered]@{ PID = $process.Id; ExitCode = $code; CompletedUtc = [DateTime]::UtcNow.ToString('o') } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'Exit.json') -Encoding UTF8
Write-Host "Client exit code: $code"
exit $code
