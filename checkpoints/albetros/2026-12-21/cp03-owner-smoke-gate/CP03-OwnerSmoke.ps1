[CmdletBinding()]
param(
    [ValidateSet('Check','Server','Client','Stop')]
    [string]$Mode = 'Check'
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ip = '169.254.68.168'
$preflight = Join-Path $PSScriptRoot 'CP03-SmokePreflight.ps1'
$server = 'D:\CQ GPT\Albetros1.1 source\LocalStartup\StartAlbetros.Native5987.LocalStop.exe'
$client = 'D:\CQ GPT\conqer clients\-NewGeneration-\Conquer.exe'
$launcher = 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\Build-v10-BatchVerify-20261218\ClassicEvolution.IntegratedLauncher.exe'
$launcherSha = 'AA7E2606CAA2EFE8C1CAB3C02AF74BBF956CE83802C1AB754420B31D79C2B591'

if ($Mode -eq 'Check' -or $Mode -eq 'Server') {
    $scope = if ($Mode -eq 'Server') { 'Server' } else { 'All' }
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $preflight -Scope $scope
    $checkCode = $LASTEXITCODE
    if ($Mode -eq 'Check') { exit $checkCode }
    if ($checkCode -ne 0) {
        Write-Output 'NO-GO: server runtime readiness failed (checks 1-8). Server was NOT started.'
        exit 2
    }
    & $server --private-check $ip
    if ($LASTEXITCODE -ne 0) {
        Write-Output 'NO-GO: compiled starter --private-check failed. Server was NOT started.'
        exit 2
    }
    Write-Output 'OWNER_ACTION: Type EXISTING and the isolated runtime MySQL password locally. Do not select ROTATE.'
    & $server --private $ip
    exit $LASTEXITCODE
}
if ($Mode -eq 'Client') {
    if ((Get-AuthenticodeSignature -LiteralPath $client).Status -ne 'Valid') {
        Write-Output 'NO-GO: client signature not Valid. Client was NOT started.'
        exit 2
    }
    $pendingCheck = @(Get-CimInstance Win32_Process -Filter "Name='ClassicEvolution.IntegratedLauncher.exe'" |
        Where-Object { $_.CommandLine -like '*--check*' })
    if ($pendingCheck.Count -gt 0) {
        Write-Output 'NO-GO: V10 --check is already running. Wait for its result; do NOT start a second verifier.'
        exit 2
    }
    $busy = @(Get-NetTCPConnection -State Listen -LocalPort 5816,9959,9960 -ErrorAction SilentlyContinue)
    if (@($busy | Select-Object -ExpandProperty LocalPort -Unique).Count -ne 3) {
        Write-Output 'NO-GO: all three expected Game/Login ports are not listening.'
        exit 2
    }
    if ((Get-FileHash -LiteralPath $launcher -Algorithm SHA256).Hash -ne $launcherSha) {
        Write-Output 'NO-GO: V10 launcher SHA256 mismatch.'
        exit 2
    }
    & $launcher --check
    if ($LASTEXITCODE -ne 0) {
        Write-Output 'NO-GO: fresh V10 Verify files did not PASS. Client was NOT started.'
        exit 2
    }
    Start-Process -FilePath $launcher -WorkingDirectory (Split-Path -Parent $launcher)
    Write-Output 'OWNER_LAUNCHER_STARTED_AFTER_VALID_SIGNATURE_AND_FRESH_VERIFY'
    exit 0
}
if ($Mode -eq 'Stop') {
    & $server --stop-local
    exit $LASTEXITCODE
}
