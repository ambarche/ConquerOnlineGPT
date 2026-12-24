# Run in a child scope. Nothing in the fixture points at the owner's installation.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\RelayRelease.ps1"
$base = Join-Path (Split-Path -Parent $PSScriptRoot) ('.worker-state\run2-' + [guid]::NewGuid())
$copy = "$base\fixture"
$marker = "$base\.worker-state\release.txt"
$native = 'ClassicEvolution.Native'
$next = "$base\build-next"
$testProcess = $null
function Expect-Release($condition,$message) { if (!$condition) { throw $message } }
try {
    foreach ($path in "$base\.worker-state","$base\build\$native","$next\$native","$next\ClassicEvolution.Launcher",
        "$next\ClassicEvolution.BotWindow","$next\Client\ini","$copy\Client\ini") {
        [void][IO.Directory]::CreateDirectory($path)
    }
    $live = "$base\build\$native"
    [IO.File]::WriteAllText("$live\sample.txt",'old')
    [IO.File]::WriteAllText("$live\client-process.txt",'keep')
    [IO.File]::WriteAllText("$live\update-key.txt",'local')
    [IO.File]::WriteAllText("$next\$native\sample.txt",'tested')
    [IO.File]::WriteAllText("$next\$native\update-key.txt",'tested key')
    [IO.File]::WriteAllText("$copy\Client\ini\GUI.ini",'original')
    [IO.File]::WriteAllText("$next\Client\ini\GUI.ini",'new')
    [IO.File]::WriteAllText("$next\Client\before.json",(@{'GUI.ini'=Get-ReleaseHash "$copy\Client\ini\GUI.ini"} | ConvertTo-Json))
    $testProcess = Start-Process powershell.exe -WindowStyle Hidden -ArgumentList '-NoProfile -Command Start-Sleep -Seconds 30' -PassThru
    $busy = { !$testProcess.HasExited }
    $null = Copy-TestedRelease $base
    Save-Release $base ('a'*40)
    Install-Release $base $copy $busy
    Expect-Release ([IO.File]::ReadAllText("$live\sample.txt") -eq 'old' -and !(Test-Path "$copy\owner-ini")) 'Updated during play'
    $testProcess.Kill()
    $testProcess.WaitForExit()
    $guard = Open-ReleaseLock $base
    try { Install-Release $base $copy $busy } finally { $guard.Dispose() }
    Expect-Release ([IO.File]::ReadAllText($marker) -eq ('a'*40)) 'Promoted during build'
    $failedPin = $false
    try { Install-Release $base $copy $busy } catch {
        if ($_.Exception.Message -notlike '*pin mismatch*update-key*') { throw }
        $failedPin = $true
    }
    Expect-Release ($failedPin -and [IO.File]::ReadAllText("$live\sample.txt") -eq 'old' -and
        [IO.File]::ReadAllText("$copy\Client\ini\GUI.ini") -eq 'original' -and !(Test-Path "$copy\owner-ini\GUI.ini")) 'Pin rollback failed'
    [IO.File]::WriteAllText("$next\$native\update-key.txt",'local')
    $null = Copy-TestedRelease $base
    [IO.File]::WriteAllText("$next\$native\sample.txt",'untested')
    Save-Release $base ('b'*40)
    $locked = [IO.File]::Open("$live\client-process.txt",'Open','ReadWrite','None')
    try { Install-Release $base $copy $busy } catch [IO.IOException] {} finally { $locked.Dispose() }
    Expect-Release ([IO.File]::ReadAllText("$live\sample.txt") -eq 'old' -and [IO.File]::ReadAllText($marker) -eq ('b'*40)) 'Locked file rollback failed'
    Install-Release $base $copy $busy
    Expect-Release (!(Test-Path $marker) -and [IO.File]::ReadAllText("$live\sample.txt") -eq 'tested' -and
        [IO.File]::ReadAllText("$live\client-process.txt") -eq 'keep' -and [IO.File]::ReadAllText("$copy\Client\ini\GUI.ini") -eq 'new' -and
        [IO.File]::ReadAllText("$copy\owner-ini\GUI.ini") -eq 'original') 'Promotion failed'
    'RELAY_RELEASE=PASS'
} finally {
    if ($testProcess -and !$testProcess.HasExited) { $testProcess.Kill() }
    if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($base)) -eq (Join-Path (Split-Path -Parent $PSScriptRoot) '.worker-state')) {
        [IO.Directory]::Delete($base,$true)
    }
}
