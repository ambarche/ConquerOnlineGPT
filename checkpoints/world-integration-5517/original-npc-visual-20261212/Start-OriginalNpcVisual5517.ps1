[CmdletBinding()]
param([switch]$RequireServerReady)
$ErrorActionPreference = 'Stop'
$b = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$c = Join-Path $b 'WORLD-INTEGRATION-5517\Candidate-OriginalNpcVisual5517'
$dest = Join-Path $b 'WORLD-INTEGRATION-03-AvailableMaps'
$expected = '9BCDBC52BC6BB984CA6C01E78043501DCE7110770A6323F63948805BA2717A94'
$expectedClient = '6528F27141C35C582376F09D9E1AA303CD3F90A3511B3D4EE4CCD96C947F52B3'
if ((Get-FileHash -LiteralPath "$dest\manifest.json" -Algorithm SHA256).Hash -ne $expected) { throw 'Manifest changed; verify content again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Client.dll" -Algorithm SHA256).Hash -ne $expectedClient) { throw 'Client DLL changed; review candidate again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Client.exe" -Algorithm SHA256).Hash -ne '827541675DEDBEA37A7BBF8203349913F3DEE50F1C5154210E5CC4E6CE8A2859') { throw 'Client executable changed; review candidate again' }
$expectedRenderer = 'D0889F4D69E55E8803BCE4204DECDFC8ED384A29C77362D650A760FCBC90A7F5'
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Rendering.dll" -Algorithm SHA256).Hash -ne $expectedRenderer) { throw 'Renderer DLL changed; review candidate again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Networking.dll" -Algorithm SHA256).Hash -ne '9D16C5C13934E26AA4BC134D76586A94B77012CA3F8B80909057C50FFDF6F580') { throw 'Networking DLL changed; review candidate again' }
$receipt = Join-Path $PSScriptRoot 'OriginalNpcVisual-20261212\Qualification.json'
if (!(Test-Path -LiteralPath $receipt)) { throw 'Original NPC visual candidate not qualified; keep previous launcher.' }
$q = Get-Content -Raw -LiteralPath $receipt | ConvertFrom-Json
if ($q.RenderingSha256 -ne $expectedRenderer -or $q.GameSha256 -ne (Get-FileHash (Join-Path $PSScriptRoot 'JumpAuthority-20261211\Runtime\Albetros.Game\bin\Debug\Albetros.Game.exe')).Hash -or $q.LoginSha256 -ne (Get-FileHash (Join-Path $PSScriptRoot 'JumpAuthority-20261211\Runtime\Albetros.Login\bin\Debug\Albetros.Login.exe')).Hash -or $q.SandboxExit -ne 0 -or $q.ClientSha256 -ne (Get-FileHash -LiteralPath "$c\OpenConquer.Client.dll").Hash -or $q.NetworkingSha256 -ne (Get-FileHash -LiteralPath "$c\OpenConquer.Networking.dll").Hash) { throw 'Sandbox qualification receipt does not match candidate.' }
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
& (Join-Path $PSScriptRoot 'Start-JumpAuthorityServer.ps1') -RequireReady:$RequireServerReady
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
