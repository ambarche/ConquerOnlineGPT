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
    # An open folder window or a program that stands in the folder must not stop an update.
    [IO.File]::WriteAllText("$live\tool.exe",'old program')
    $stands = Start-Process powershell.exe -WindowStyle Hidden -WorkingDirectory $live -ArgumentList '-NoProfile -Command Start-Sleep -Seconds 60' -PassThru
    try { Install-Release $base $copy $busy } finally { $stands.Kill(); $stands.WaitForExit() }
    Expect-Release (!(Test-Path $marker) -and [IO.File]::ReadAllText("$live\sample.txt") -eq 'tested' -and
        [IO.File]::ReadAllText("$live\client-process.txt") -eq 'keep' -and [IO.File]::ReadAllText("$copy\Client\ini\GUI.ini") -eq 'new' -and
        [IO.File]::ReadAllText("$copy\owner-ini\GUI.ini") -eq 'original') 'Promotion failed'
    # An update that was cut off in the middle is taken back before the next one.
    [IO.File]::WriteAllText("$next\$native\sample.txt",'third')
    [IO.File]::WriteAllText("$next\Client\before.json",'{}')
    [IO.File]::WriteAllText("$next\$native\tool.exe",'new'); [IO.File]::WriteAllText("$next\$native\added.exe",'new')
    $null = Copy-TestedRelease $base
    Save-Release $base ('c'*40)
    # A fault after the writing brings back the programs too, and they stay held until then.
    $real = ${function:Assert-Release}
    function Assert-Release($path,$pins,$held) { if ($held) { if (!(@($held.Keys) -like '*\added.exe')) { throw 'a new program is not held' }; throw 'fault after writing' }; & $real $path $pins $held }
    $fault = $false; try { Install-Release $base $copy $busy } catch { $fault = "$_" -like '*fault after writing*' }
    ${function:Assert-Release} = $real
    Expect-Release ($fault -and [IO.File]::ReadAllText("$live\tool.exe") -eq 'old program' -and [IO.File]::ReadAllText("$live\sample.txt") -eq 'tested' -and
        !(Test-Path "$live\added.exe") -and !(Test-Path "$base\.worker-state\installing")) 'A fault after the writing left the new program'
    foreach ($part in 'old','new') { [void][IO.Directory]::CreateDirectory("$base\.worker-state\release-$part\$native") }
    [void][IO.Directory]::CreateDirectory("$base\.worker-state\release-undo")
    [IO.File]::WriteAllText("$base\.worker-state\release-old\$native\sample.txt",'tested')
    [IO.File]::WriteAllText("$base\.worker-state\release-new\$native\sample.txt",'half')
    [IO.File]::WriteAllText("$base\.worker-state\release-new\$native\added.txt",'half')
    [IO.File]::WriteAllText("$live\sample.txt",'half'); [IO.File]::WriteAllText("$live\added.txt",'half')
    [IO.File]::WriteAllText("$base\.worker-state\installing",'c'*40)
    # Changed by the owner after the cut: the old version comes back, his is kept aside.
    [IO.File]::WriteAllText("$base\.worker-state\release-old\$native\own.txt",'before')
    [IO.File]::WriteAllText("$base\.worker-state\release-new\$native\own.txt",'half'); [IO.File]::WriteAllText("$live\own.txt",'mine')
    [IO.File]::WriteAllText("$live\tool.exe",'my program')
    Restore-Release $base $copy
    $kept = @([IO.Directory]::GetFiles("$base\.worker-state\release-kept",'*','AllDirectories'))
    Expect-Release ((($kept | ForEach-Object { [IO.File]::ReadAllText($_) } | Sort-Object) -join ',') -eq 'mine,my program' -and [IO.File]::ReadAllText("$live\tool.exe") -eq 'old program' -and [IO.File]::ReadAllText("$live\own.txt") -eq 'before') 'A changed file was lost'
    Expect-Release ([IO.File]::ReadAllText("$live\sample.txt") -eq 'tested' -and !(Test-Path "$live\added.txt") -and
        [IO.File]::ReadAllText("$live\client-process.txt") -eq 'keep' -and !(Test-Path "$base\.worker-state\installing")) 'Cut off update stayed'
    Install-Release $base $copy $busy
    Expect-Release (!(Test-Path $marker) -and [IO.File]::ReadAllText("$live\sample.txt") -eq 'third' -and [IO.File]::ReadAllText("$live\tool.exe") -eq 'new' -and (Test-Path "$live\added.exe")) 'Update after a cut off one failed'
    # CH1: a younger build was tested before the older release came into the client. Only a change of the owner stops it.
    foreach ($step in 'fourth','fifth','owner') {
        [IO.File]::WriteAllText("$next\Client\before.json",(@{'GUI.ini'='0'*64} | ConvertTo-Json))
        [IO.File]::WriteAllText("$next\Client\ini\GUI.ini",$step)
        if ($step -eq 'owner') { [IO.File]::WriteAllText("$copy\Client\ini\GUI.ini",'mine') }
        $null = Copy-TestedRelease $base
        Save-Release $base ("$([Array]::IndexOf(@('fourth','fifth','owner'),$step))"*40)
        $changed = $false
        try { Install-Release $base $copy $busy } catch { $changed = "$_" -like '*Client changed since checks*' }
        $want = if ($step -eq 'owner') { 'mine' } else { $step }
        Expect-Release ($changed -eq ($step -eq 'owner') -and [IO.File]::ReadAllText("$copy\Client\ini\GUI.ini") -eq $want -and
            [IO.File]::ReadAllText("$copy\owner-ini\GUI.ini") -eq 'original') "Younger build after an older release: $step"
    }
    'RELAY_RELEASE=PASS'
} finally {
    if ($testProcess -and !$testProcess.HasExited) { $testProcess.Kill() }
    if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($base)) -eq (Join-Path (Split-Path -Parent $PSScriptRoot) '.worker-state')) {
        [IO.Directory]::Delete($base,$true)
    }
}
