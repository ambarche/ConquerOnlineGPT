$ErrorActionPreference = 'Stop'
$b = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$c = Join-Path $b 'WORLD-INTEGRATION-5517\Candidate-ChatFocus'
$dest = Join-Path $b 'WORLD-INTEGRATION-03-AvailableMaps'
$expected = '9BCDBC52BC6BB984CA6C01E78043501DCE7110770A6323F63948805BA2717A94'
$expectedClient = '389B78DEF39259A91A66971035C3213D32CA4F583649A9B894D2012081AC75F3'
if ((Get-FileHash -LiteralPath "$dest\manifest.json" -Algorithm SHA256).Hash -ne $expected) { throw 'Manifest changed; verify content again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Client.dll" -Algorithm SHA256).Hash -ne $expectedClient) { throw 'Client DLL changed; review candidate again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Client.exe" -Algorithm SHA256).Hash -ne '827541675DEDBEA37A7BBF8203349913F3DEE50F1C5154210E5CC4E6CE8A2859') { throw 'Client executable changed; review candidate again' }
$expectedRenderer = '193BF3393FFE0612E898CF183EDF6A7E209B6C19FE3974BB384727179ED2735F'
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Rendering.dll" -Algorithm SHA256).Hash -ne $expectedRenderer) { throw 'Renderer DLL changed; review candidate again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Networking.dll" -Algorithm SHA256).Hash -ne '20B7EB23372A6FCFBDAA494DB35D3F361627AD246D1E86BB12CF44CBA3CF6D7A') { throw 'Networking DLL changed; review candidate again' }
$expectedGame = '109FC8CCC919B1071714FEF005BB1051D0D243BF01B05982A46AB15DCC8622A7'
$game = @(Get-Process -Name 'Albetros.Game' -ErrorAction SilentlyContinue)
if ($game.Count -ne 1 -or !$game[0].Path -or (Get-FileHash -LiteralPath $game[0].Path -Algorithm SHA256).Hash -ne $expectedGame) {
    throw 'Movement client requires the reviewed REUSE-MOVEMENT-03 Game candidate running. No server changes made.'
}
if (Get-Process -Name 'OpenConquer.Client' -ErrorAction SilentlyContinue) { throw 'Close the existing OpenConquer client normally first.' }
# Use the existing non-exportable signing key and renewed certificate.
$realm = Join-Path $b 'REUSE-MOVEMENT-09\StableRealm'
$dotnet = Join-Path $b 'dotnet\dotnet.exe'
$hostDll = Join-Path $realm 'Host\bin\Release\net10.0\PrivateRealmHost.dll'
$authority = Join-Path $realm 'Public\authority.json'
$probe = Join-Path $c 'OpenConquer.Client.Tests.dll'
function Assert-Hash([string]$Path, [string]$ExpectedHash) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $ExpectedHash) { throw "Integrity check failed: $Path" }
}
Assert-Hash $dotnet '1E881EC1786C31BA712D052258B4AD4202AC155DF5965794030037878ABB822F'
Assert-Hash $hostDll 'CAB08F9DFC71B752744F9A658A421EDB7D39398E4B53621783082141D9164FE6'
Assert-Hash $authority 'C3F52B86FB4047F7A3F461FFE4F7BB992F73CA6D07EC86D593AF32D23B0FE986'
Assert-Hash (Join-Path $realm 'RealmTlsPublic\local-root.cer') 'DDD405ED4FBE869515B8272C7542920F0D897B8A31670EEAF54D8AAEA14CA834'
Assert-Hash $probe '458CBE407B8113F8995CE664D89593DE2B1B4FE037085A646A343A2AD137597F'
Assert-Hash (Join-Path $c 'OpenConquer.Content.dll') '27CB3157935EDA54712FCC653B895BCB98B632F2533C32A345554670080A19E5'
Assert-Hash (Join-Path $c 'OpenConquer.Platform.dll') '91F6D3FF5E305EFFFA7FACA0B2967CECECCB479D5E0DB8D2B0CDC0E9016DE6FC'
$login = @(Get-Process -Name 'Albetros.Login' -ErrorAction SilentlyContinue)
if ($login.Count -ne 1) { throw 'Albetros.Login must be running.' }
foreach ($item in @(@{Port=9959;Id=$login[0].Id},@{Port=5816;Id=$game[0].Id})) {
    if (!(Get-NetTCPConnection -State Listen -LocalAddress 127.0.0.1 -LocalPort $item.Port -ErrorAction SilentlyContinue | Where-Object OwningProcess -eq $item.Id)) { throw "Required server listener unavailable: $($item.Port)" }
}
$listeners = @(Get-NetTCPConnection -State Listen -LocalPort 443 -ErrorAction SilentlyContinue)
if ($listeners.Count -eq 0) {
    if (![System.Security.Cryptography.CngKey]::Exists('CCE.LocalRealm.Recovery.20261128')) { throw 'Existing realm signing key unavailable; do not rotate automatically.' }
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
    $hostProcess = Start-Process -FilePath $dotnet -ArgumentList ('"' + $hostDll + '" "' + (Join-Path $realm 'Public') + '"') -WorkingDirectory (Split-Path $hostDll) -RedirectStandardOutput (Join-Path $realm "Host-$stamp.log") -RedirectStandardError (Join-Path $realm "Host-$stamp.err.log") -PassThru
    for ($i=0; $i -lt 40; $i++) {
        if ($hostProcess.HasExited) { throw "Realm host failed to start. See StableRealm/Host-$stamp.err.log" }
        if (Get-NetTCPConnection -State Listen -LocalAddress 127.0.0.1 -LocalPort 443 -ErrorAction SilentlyContinue | Where-Object OwningProcess -eq $hostProcess.Id) { break }
        Start-Sleep -Milliseconds 250
    }
}
# Verify via the actual candidate's TLS/signature/freshness implementation.
# Do not kill another process occupying 443 or bypass validation.
& $dotnet exec --runtimeconfig (Join-Path $c 'OpenConquer.Client.runtimeconfig.json') --depsfile (Join-Path $c 'OpenConquer.Client.deps.json') $probe
if ($LASTEXITCODE -ne 0) { throw 'Signed realm preflight failed; client not launched.' }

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
