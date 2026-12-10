$ErrorActionPreference = 'Stop'
$b = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$c = Join-Path $b 'WORLD-MOVEMENT-FOUNDATION-5517\Candidate'
$dest = Join-Path $b 'WORLD-INTEGRATION-03-AvailableMaps'
$expected = '9BCDBC52BC6BB984CA6C01E78043501DCE7110770A6323F63948805BA2717A94'
$expectedClient = '1B1A3D729F62F43B8359E5E10E904BBF4DA3976C5C5C4741F71157EE80F66DE7'
if ((Get-FileHash -LiteralPath "$dest\manifest.json" -Algorithm SHA256).Hash -ne $expected) { throw 'Manifest changed; verify content again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Client.dll" -Algorithm SHA256).Hash -ne $expectedClient) { throw 'Client DLL changed; review candidate again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Client.exe" -Algorithm SHA256).Hash -ne '827541675DEDBEA37A7BBF8203349913F3DEE50F1C5154210E5CC4E6CE8A2859') { throw 'Client executable changed; review candidate again' }
$expectedRenderer = '09326A6F3AA835F32D1F93F89923372B649CE40767A9B6D8B165D20EED141723'
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Rendering.dll" -Algorithm SHA256).Hash -ne $expectedRenderer) { throw 'Renderer DLL changed; review candidate again' }
if ((Get-FileHash -LiteralPath "$c\OpenConquer.Networking.dll" -Algorithm SHA256).Hash -ne 'EAD4C41F68FC9D7E8A535E914E454BF06A83A306E87BCB608C3D66104B4F843A') { throw 'Networking DLL changed; review candidate again' }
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
Assert-Hash $probe 'AA2941ECCE1C8B37AD082F000AB466F63BEEF5B8A087197404041261E82233AC'
Assert-Hash (Join-Path $c 'OpenConquer.Content.dll') '7170D5837C948A4A0CF12B4D9CAB2EF52F08B5B2894E724A74A8AEBDAAC562DC'
Assert-Hash (Join-Path $c 'OpenConquer.Platform.dll') 'CB7A009C6EF170D580802148CA6991BC22167DBC5E72DAA07E5C2514A3FFE4E6'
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
