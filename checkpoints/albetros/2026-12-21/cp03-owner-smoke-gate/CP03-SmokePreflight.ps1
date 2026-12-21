[CmdletBinding()]
param([string]$ReceiptPath = '',
    [ValidateSet('All','Server')]
    [string]$Scope = 'All')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Read-only qualification only: no clients, game server, login server, SQL, or firewall actions.
$root = 'D:\CQ GPT\Albetros1.1 source'
$cp = 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$client = 'D:\CQ GPT\conqer clients\-NewGeneration-\Conquer.exe'
$v10 = Join-Path $cp 'Build-v10-BatchVerify-20261218\ClassicEvolution.IntegratedLauncher.exe'
$failuresFile = 'D:\CQ GPT\ConquerOnlineGPT-CP03\checkpoints\albetros\2026-12-18\v10-owner-pins-t60\verify-all-failures.txt'
$game = Join-Path $root 'Albetros.Game\bin\Debug\Albetros.Game.exe'
$login = Join-Path $root 'Albetros.Login\bin\Debug\Albetros.Login.exe'
$core = Join-Path $root 'Albetros.Game\bin\Debug\Albetros.Core.dll'
$gameConfig = Join-Path $root ("Albetros.Game\bin\Debug\config_{0}.cfg" -f $env:COMPUTERNAME)
$t68 = Join-Path $cp 'T68-GuildAttr-20261221\Build\Albetros.Game.exe'
$t68Receipt = Join-Path $cp 'T68-GuildAttr-20261221\T68.Result.json'
$starter = Join-Path $root 'LocalStartup\StartAlbetros.Native5987.LocalStop.exe'
$adapterIp = '169.254.68.168'
$expectedStarterGame = '6510F9CF4A73A64B85A505B60210EC8B600B6E360D92740080EF6025993FF9DA'
$expectedStarterLogin = '3C1AB5D6192FC49971BBB206D68A32CCB528C18EC1D6D5A13751870BE9293DA2'
$expectedStarterCore = 'F3E0F75A7BAD40DBB935D43A46EF7BDE55872AFBAFEA15249B7631441B485D37'
$expectedV10 = 'AA7E2606CAA2EFE8C1CAB3C02AF74BBF956CE83802C1AB754420B31D79C2B591'

function Sha([string]$p) {
    if (-not [IO.File]::Exists($p)) { return 'MISSING' }
    return (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash
}
$ip = @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object {
    $_.IPAddress -eq $adapterIp -and $_.InterfaceAlias -like 'vEthernet*'
})
$ports = @(Get-NetTCPConnection -State Listen -LocalPort 5816,9959,9960 -ErrorAction SilentlyContinue)
$runtimeProcesses = @(Get-CimInstance Win32_Process | Where-Object {
    $_.Name -in @('Albetros.Game.exe','Albetros.Login.exe','Conquer.exe')
})
$cfgReady = $false
if (Test-Path -LiteralPath $gameConfig) {
    $entries = @(Get-Content -LiteralPath $gameConfig)
    $cfgReady = @($entries | Where-Object { $_.Trim() -eq ("String:Game.IP = "+$adapterIp) }).Count -eq 1
}
$stageSha = Sha $t68
$stageReceiptSha = 'MISSING'
$stageBuildPass = $false
if (Test-Path -LiteralPath $t68Receipt) {
    $r = Get-Content -LiteralPath $t68Receipt -Raw | ConvertFrom-Json
    $stageReceiptSha = [string]$r.GameSHA256
    $stageBuildPass = $r.GameBuild -eq 'PASS' -and $r.FixtureAssertions -eq '10/10'
}
$gameSha = Sha $game
$loginSha = Sha $login
$coreSha = Sha $core
$launcherSha = Sha $v10
$clientSignature = 'MISSING'
if (Test-Path -LiteralPath $client) {
    $clientSignature = [string](Get-AuthenticodeSignature -LiteralPath $client).Status
}
$historicV10Failures = @()
if (Test-Path -LiteralPath $failuresFile) {
    $historicV10Failures = @(Get-Content -LiteralPath $failuresFile | Where-Object { $_ -match 'trust check failed' })
}
$verifiers = @(Get-CimInstance Win32_Process -Filter "Name='ClassicEvolution.IntegratedLauncher.exe'" |
    Where-Object { $_.CommandLine -like '*--check*' })

$checks = @(
    [pscustomobject]@{Id=1;Name='IsolatedVirtualAdapter'; Pass=($ip.Count -eq 1)}
    [pscustomobject]@{Id=2;Name='ServerPrivateIPConfig';Pass=$cfgReady}
    [pscustomobject]@{Id=3;Name='ThreePortsUnoccupied';Pass=($ports.Count -eq 0)}
    [pscustomobject]@{Id=4;Name='NoActiveGameLoginClient';Pass=($runtimeProcesses.Count -eq 0)}
    [pscustomobject]@{Id=5;Name='T68BuildDigestVerified';Pass=($stageBuildPass -and $stageSha -ne 'MISSING' -and $stageSha -eq $stageReceiptSha)}
    [pscustomobject]@{Id=6;Name='InstalledGameEqualsT68';Pass=($gameSha -ne 'MISSING' -and $gameSha -eq $stageSha)}
    [pscustomobject]@{Id=7;Name='InstalledGameMatchesReviewedSourcePin';Pass=($gameSha -eq $expectedStarterGame)}
    [pscustomobject]@{Id=8;Name='LoginAndCoreMatchReviewedSourcePins';Pass=($loginSha -eq $expectedStarterLogin -and $coreSha -eq $expectedStarterCore -and (Test-Path -LiteralPath $starter))}
    [pscustomobject]@{Id=9;Name='OriginalNativeClientSignatureValid';Pass=($clientSignature -eq 'Valid')}
    [pscustomobject]@{Id=10;Name='V10LauncherTrustEvidenceClear';Pass=($launcherSha -eq $expectedV10 -and (Test-Path -LiteralPath $failuresFile) -and $historicV10Failures.Count -eq 0 -and $verifiers.Count -eq 0)}
)
if ($Scope -eq 'Server') {
    # Server readiness is independent of native client Authenticode / V10 trust.
    $checks = @($checks | Where-Object { $_.Id -le 8 })
}
$total = $checks.Count
$passed = @($checks | Where-Object Pass).Count
$blockers = @($checks | Where-Object { -not $_.Pass } | ForEach-Object Name)
$result = [pscustomobject][ordered]@{
    SnapshotUTC = [DateTime]::UtcNow.ToString('o')
    Mode = 'READ_ONLY_PREP_ONLY'
    Scope = $Scope
    ReadyForOwnerStart = ($passed -eq $total)
    ChecksPassed = $passed
    ChecksTotal = $total
    Checks = $checks
    Runtime = [pscustomobject]@{
        PrivateIp=$adapterIp
        GameSHA256=$gameSha
        LoginSHA256=$loginSha
        CoreSHA256=$coreSha
        T68StagedGameSHA256=$stageSha
        V10LauncherSHA256=$launcherSha
        ClientSHA256=(Sha $client)
        ClientSignature=$clientSignature
        PreviousV10FailuresCount=$historicV10Failures.Count
        V10ReportDate='2026-12-18'
        ActiveV10VerifyProcesses=@($verifiers | ForEach-Object ProcessId)
        ActiveGameLoginClientProcesses=@($runtimeProcesses | ForEach-Object ProcessId)
    }
    Blockers = $blockers
    Notes = @(
       'The V10 failure list is an earlier actual check, not a fresh check; never infer new PASS from it.',
       'T68 staged Game.exe has not been promoted and is not the currently installed runtime Game.exe.',
       'Reviewed source pins are diagnostic only: the compiled starter --private-check is authoritative. No MySQL, server/client, adapter, or trust changes.'
    )
}
if ($ReceiptPath) {
    $parent = Split-Path -Parent $ReceiptPath
    if (-not (Test-Path -LiteralPath $parent -PathType Container)) { throw 'Receipt directory must already exist' }
    $result | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath $ReceiptPath -Encoding UTF8
}
foreach ($c in $checks) {
    $status = if ($c.Pass) { 'PASS' } else { 'FAIL' }
    Write-Output ("{0}: {1} {2}" -f $c.Id,$status,$c.Name)
}
Write-Output ("SMOKE_READY={0}; PASS={1}/{4}; CLIENT_SIGNATURE={2}; HISTORIC_V10_FAILURES={3}" -f $result.ReadyForOwnerStart,$passed,$clientSignature,$historicV10Failures.Count,$total)
if ($passed -ne $total) { exit 2 }
exit 0
