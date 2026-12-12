$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$repo = Split-Path -Parent $base
$workspace = Join-Path $base 'NpcHudFullCorrection-20261212'
$inputRoot = Join-Path $workspace 'Input'
$clientPins = [ordered]@{
    'OpenConquer.Client.dll'='F9746291AE94AC08D186C7EC29D201D9FC131D5E4ECE5C40954BFA48B231AB64'
    'OpenConquer.Rendering.dll'='D0889F4D69E55E8803BCE4204DECDFC8ED384A29C77362D650A760FCBC90A7F5'
    'OpenConquer.Networking.dll'='5C8A83CDA57AE9F6F02B5F4C761F3A03537EA01E3FAE73B1F990B5058923C398'
    'OpenConquer.Client.Tests.dll'='686D063437AD1E190E5934CF2C0B921F75E3602CE0A408774DA3EED17077A23D'
}
foreach($pin in $clientPins.GetEnumerator()){
    if((Get-FileHash -LiteralPath (Join-Path $inputRoot "GraphicalRuntime\$($pin.Key)")).Hash -ne $pin.Value){throw "Visual candidate pin mismatch: $($pin.Key)"}
}
$seedRoot = Join-Path $base 'NpcHudCorrection-20261212\Seed'
$catalogRoot = Join-Path $workspace 'Catalog'
$snapshot = 'D:\CQ GPT\Albetros-Validation\Task02-DatabaseRecovery-20261129\RecoverySnapshot-20261203-160739.sql'
$snapshotHash = '784B9B9FA986195AC8F71446FECCD8B7C5114A30F9B06E356870FAD56E477B5D'
$receipt = Get-Content -Raw -LiteralPath "$base\JumpAuthority-20261211\CandidateReceipt.json" | ConvertFrom-Json
$runtime = $receipt.Runtime
if ($receipt.LiveActivated -or
    (Get-FileHash -LiteralPath "$runtime\StartAlbetros.Loopback5517.exe").Hash -ne $receipt.LauncherSHA256 -or
    (Get-FileHash -LiteralPath "$runtime\Albetros.Game\bin\Debug\Albetros.Game.exe").Hash -ne $receipt.GameSHA256) {
    throw 'Isolated runtime pin verification failed.'
}
if ((Get-FileHash -LiteralPath $snapshot).Hash -ne $snapshotHash) { throw 'Offline snapshot hash mismatch.' }
New-Item -ItemType Directory -Path $seedRoot -Force | Out-Null
$seed = Join-Path $seedRoot 'RecoverySnapshot.sql'
if (!(Test-Path -LiteralPath $seed)) { Copy-Item -LiteralPath $snapshot -Destination $seed }
if ((Get-FileHash -LiteralPath $seed).Hash -ne $snapshotHash) { throw 'Sandbox seed snapshot hash mismatch.' }
Copy-Item -LiteralPath "$base\ChatControlsResumeServer\ClanMembership.review.sql","$base\ChatControlsResumeServer\Assert-ChatFamilySchema.ps1" -Destination $inputRoot -Force
Copy-Item -LiteralPath "$base\ChatControlsResumeServer\Adopt-ChatFamilySchema.Shared.ps1" -Destination (Join-Path $inputRoot 'Adopt-ChatFamilySchema.ps1') -Force

$vc = Join-Path $inputRoot 'VcRuntime'
New-Item -ItemType Directory -Path $vc -Force | Out-Null
foreach ($name in @('vcruntime140.dll', 'vcruntime140_1.dll', 'msvcp140.dll')) {
    $src = Join-Path "$env:windir\System32" $name
    $signature = Get-AuthenticodeSignature -LiteralPath $src
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
        throw "Microsoft runtime signature check failed: $name."
    }
    Copy-Item -LiteralPath $src -Destination (Join-Path $vc $name) -Force
    "SANDBOX_VC_SHA256 $((Get-FileHash -LiteralPath $src).Hash) $name"
}

# Start only the existing reviewed loopback publisher if it is absent.
# Never replace another listener, rotate keys or bypass TLS/signature checks.
$realm = Join-Path $repo 'REUSE-MOVEMENT-09\StableRealm'
$dotnet = Join-Path $repo 'dotnet\dotnet.exe'
$hostDll = Join-Path $realm 'Host\bin\Release\net10.0\PrivateRealmHost.dll'
$public = Join-Path $realm 'Public'
$probe = Join-Path $inputRoot 'Probe\OpenConquer.Client.Tests.dll'
function Assert-CatalogHash([string]$Path, [string]$Expected) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Expected) {
        throw "Catalog component integrity check failed: $Path"
    }
}
Assert-CatalogHash $dotnet '1E881EC1786C31BA712D052258B4AD4202AC155DF5965794030037878ABB822F'
Assert-CatalogHash $hostDll 'CAB08F9DFC71B752744F9A658A421EDB7D39398E4B53621783082141D9164FE6'
Assert-CatalogHash (Join-Path $public 'authority.json') 'C3F52B86FB4047F7A3F461FFE4F7BB992F73CA6D07EC86D593AF32D23B0FE986'
Assert-CatalogHash (Join-Path $realm 'RealmTlsPublic\local-root.cer') 'DDD405ED4FBE869515B8272C7542920F0D897B8A31670EEAF54D8AAEA14CA834'
Assert-CatalogHash $probe 'AB5A810BBF7F168F892DA0D10187E885C1018BA8E2EA23084127D1FC78F45968'
$publisher = $null
try {
    $listeners = @(Get-NetTCPConnection -State Listen -LocalPort 443 -ErrorAction SilentlyContinue)
    if ($listeners.Count -eq 0) {
        if (![System.Security.Cryptography.CngKey]::Exists('CCE.LocalRealm.Recovery.20261128')) {
            throw 'Existing realm signing key unavailable; do not rotate automatically.'
        }
        $stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
        $publisher = Start-Process -FilePath $dotnet -ArgumentList ('"' + $hostDll + '" "' + $public + '"') -WorkingDirectory (Split-Path $hostDll) -RedirectStandardOutput (Join-Path $realm "Host-$stamp.log") -RedirectStandardError (Join-Path $realm "Host-$stamp.err.log") -PassThru
        $ready = $false
        for ($i = 0; $i -lt 40; $i++) {
            if ($publisher.HasExited) { throw "Realm publisher startup failed; see StableRealm/Host-$stamp.err.log" }
            if (Get-NetTCPConnection -State Listen -LocalAddress 127.0.0.1 -LocalPort 443 -ErrorAction SilentlyContinue | Where-Object OwningProcess -eq $publisher.Id) {
                $ready = $true
                break
            }
            Start-Sleep -Milliseconds 250
        }
        if (!$ready) { throw 'Realm publisher did not become ready.' }
        "CATALOG_PUBLISHER_STARTED PID=$($publisher.Id)"
    }
    elseif (!($listeners | Where-Object LocalAddress -eq '127.0.0.1')) {
        throw 'Port 443 is occupied without the expected loopback listener; no takeover attempted.'
    }
    New-Item -ItemType Directory -Path $catalogRoot -Force | Out-Null
    & $dotnet $probe --capture $catalogRoot
    if ($LASTEXITCODE -ne 0) { throw 'Production-policy signed catalog capture failed.' }
    "CATALOG_CAPTURE_PASS"
}
finally {
    # Only stop the process created by this invocation. The offline guest
    # uses the freshly verified signed files, not the host listener.
    if ($null -ne $publisher -and !$publisher.HasExited) {
        Stop-Process -InputObject $publisher
        $publisher.WaitForExit()
        "CATALOG_PUBLISHER_TEMPORARY_STOPPED PID=$($publisher.Id)"
    }
}

$run = Join-Path $workspace ('Run-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $run | Out-Null
function Map-Folder([string]$HostPath, [string]$GuestPath, [bool]$ReadOnly) {
    $hostXml = [Security.SecurityElement]::Escape((Get-Item -LiteralPath $HostPath).FullName)
    $guestXml = [Security.SecurityElement]::Escape($GuestPath)
    '<MappedFolder><HostFolder>' + $hostXml + '</HostFolder><SandboxFolder>' + $guestXml +
        '</SandboxFolder><ReadOnly>' + $ReadOnly.ToString().ToLowerInvariant() + '</ReadOnly></MappedFolder>'
}
$folders = @(
    (Map-Folder $inputRoot 'C:\ChatInput' $true),
    (Map-Folder $run 'C:\ChatEvidence' $false),
    (Map-Folder $seedRoot 'C:\ChatSeed' $true),
    (Map-Folder $runtime 'C:\ChatRuntimeTemplate' $true),
    (Map-Folder 'C:\Program Files\MySQL\MySQL Server 8.4' 'C:\Program Files\MySQL\MySQL Server 8.4' $true),
    (Map-Folder "$repo\dotnet" 'C:\ChatDotnet' $true),
    (Map-Folder $catalogRoot 'C:\ChatCatalog' $true),
    (Map-Folder "$repo\WORLD-INTEGRATION-03-AvailableMaps\payload" 'C:\ChatContent' $true)
) -join [Environment]::NewLine
$config = @"
<Configuration>
  <vGPU>Enable</vGPU>
  <Networking>Disable</Networking>
  <ClipboardRedirection>Disable</ClipboardRedirection>
  <MappedFolders>
$folders
  </MappedFolders>
  <LogonCommand>
    <Command>powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File C:\ChatInput\ChatSandboxGuest.ps1</Command>
  </LogonCommand>
</Configuration>
"@
$path = Join-Path $run 'ChatIsolatedRegression.wsb'
[IO.File]::WriteAllText($path, $config, [Text.UTF8Encoding]::new($false))
$app = Join-Path $env:windir 'System32\WindowsSandbox.exe'
$process = Start-Process $app -ArgumentList ('"' + $path + '"') -PassThru
"SANDBOX_PID=$($process.Id)"
"SANDBOX_OUTPUT=$run"
