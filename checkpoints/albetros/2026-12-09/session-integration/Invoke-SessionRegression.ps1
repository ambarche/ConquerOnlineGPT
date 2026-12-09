# Runs only the existing synthetic fixtures, never server entry points.
# Execute in a locally authorized test environment using normal PowerShell policy.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($root)) { throw 'Run this saved script as a file.' }
$mPath = Join-Path $root 'SessionBuildInputs.json'
function Assert-Pin([string]$Path,[string]$Hash) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing: $Path" }
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Hash) {
        throw "SHA256 mismatch: $Path"
    }
}
Assert-Pin $mPath '96FF7D857EC20CFDA2BF597AC6FDFD6ED1C087FECB9870095434C5363C3DD097'
$m = Get-Content -LiteralPath $mPath -Raw | ConvertFrom-Json
$csc = $m.CompilerPath
Assert-Pin $csc $m.CompilerSHA256
$game = Join-Path $root 'Build\Albetros.Game.exe'
$login = Join-Path $root 'Build\Albetros.Login.exe'
Assert-Pin $game '6510F9CF4A73A64B85A505B60210EC8B600B6E360D92740080EF6025993FF9DA'
Assert-Pin $login '3C1AB5D6192FC49971BBB206D68A32CCB528C18EC1D6D5A13751870BE9293DA2'
$gameFixture = Join-Path $root 'SessionLifecycleFenceFixture.runner.cs'
$adapter = Join-Path $root 'SessionLifecycleFence.BinaryAdapter.cs'
$loginFixture = Join-Path $root 'LoginStreamTests.extended.cs'
$handoffFixture = Join-Path (Split-Path $root -Parent) 'P0-AuthenticatedHandoff-20261129\HandoffPolicyFixture.cs'
Assert-Pin $gameFixture 'F355298C93640670332E8A651BF6C7BA5350E02CCC0ADD8045C78BD5A3F81DA9'
Assert-Pin $loginFixture 'D13E5AEAFE5956F5A06E1D855193518C539FA81946D1EE27ABE8A975E4B62326'
Assert-Pin $handoffFixture '52D3B3C034F3BAAF509ED6484C1A36BD1955B0F5A5229D1EB190E3658FB4E01C'
Assert-Pin $adapter '8D0BEC6ED69C04DFA611D0BADD4FCFB86BE02D19EA58776619BE7757FE918B6C'

$refs = @($m.Rows | Where-Object Kind -eq 'Reference')
foreach ($r in $refs) { Assert-Pin $r.LocalPath $r.ExpectedSHA256 }

$run = Join-Path (Join-Path $root 'RegressionRuns') ((Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $run -Force | Out-Null
$utf = New-Object System.Text.UTF8Encoding($false)
$results = New-Object 'System.Collections.Generic.List[object]'
$state = 'FAILED_OR_INCOMPLETE'
$failure = $null
try {
    foreach ($binary in @($game,$login)) {
        $target = Join-Path $run (Split-Path $binary -Leaf)
        Copy-Item -LiteralPath $binary -Destination $target
        Assert-Pin $target (Get-FileHash -LiteralPath $binary).Hash
    }
    # Use only the manifest-pinned non-framework assembly set. Framework
    # reference assemblies are metadata only and must never be copied for execution.
    $runtime = @($refs | Where-Object {
        (Split-Path $_.LocalPath -Leaf) -notmatch '^(mscorlib|System(\..*)?|Microsoft.CSharp)\.dll$'
    } | Group-Object { Split-Path $_.LocalPath -Leaf })
    foreach ($g in $runtime) {
        $hashes = @($g.Group.ExpectedSHA256 | Sort-Object -Unique)
        if ($hashes.Count -ne 1) { throw "Conflicting reference: $($g.Name)" }
        $target = Join-Path $run $g.Name
        Copy-Item -LiteralPath $g.Group[0].LocalPath -Destination $target
        Assert-Pin $target $hashes[0]
    }

    function Run-Process([string]$File,[string[]]$Arguments,[string]$Label) {
        $stdout = Join-Path $run ($Label+'.stdout.log')
        $stderr = Join-Path $run ($Label+'.stderr.log')
        $info = New-Object System.Diagnostics.ProcessStartInfo
        $info.FileName = $File
        $info.Arguments = $Arguments -join ' '
        $info.WorkingDirectory = $run
        $info.UseShellExecute = $false
        $info.RedirectStandardOutput = $true
        $info.RedirectStandardError = $true
        $proc = New-Object System.Diagnostics.Process
        $proc.StartInfo = $info
        $stage = [ordered]@{Stage=$Label; ExitCode=$null; Status='START_FAILED'; Stdout=$stdout; Stderr=$stderr; Error=$null}
        $outText = ''; $errText = ''
        try {
            if (!$proc.Start()) { throw "$Label failed to start" }
            # Retain the original process handle; never infer success from output.
            $handle = $proc.Handle
            $stage.Status = 'RUNNING'
            $outTask = $proc.StandardOutput.ReadToEndAsync()
            $errTask = $proc.StandardError.ReadToEndAsync()
            if (!$proc.WaitForExit(120000)) {
                $stage.Status = 'TIMEOUT'
                throw "$Label exceeded 120 seconds (PID $($proc.Id)); no further tests started."
            }
            $stage.ExitCode = [int]$proc.ExitCode
            if ($stage.ExitCode -eq 0) { $stage.Status = 'EXITED_OK' }
            else { $stage.Status = 'EXITED_ERROR' }
            if (!$outTask.Wait(5000) -or !$errTask.Wait(5000)) {
                $stage.Status = 'OUTPUT_INCOMPLETE'
                throw "$Label exited but output streams did not close."
            }
            $outText = $outTask.GetAwaiter().GetResult()
            $errText = $errTask.GetAwaiter().GetResult()
            if ($stage.ExitCode -ne 0) { throw "$Label failed with exit code $($stage.ExitCode)" }
            return $outText
        } catch {
            $stage.Error = $_.Exception.Message
            throw
        } finally {
            [IO.File]::WriteAllText($stdout,$outText,$utf)
            [IO.File]::WriteAllText($stderr,$errText,$utf)
            $results.Add([pscustomobject]$stage)
            if ($outText) { Write-Host $outText }
            if ($errText) { Write-Host $errText }
            Write-Host "$Label status=$($stage.Status) exit=$($stage.ExitCode)"
            $proc.Dispose()
        }
    }

    function Compile-Fixture([string]$Name,[string]$Role,[string[]]$Sources,[string[]]$AdditionalReferences) {
        $exe = Join-Path $run ($Name+'.exe')
        $rsp = Join-Path $run ($Name+'.rsp')
        $lines = @('/nostdlib+','/langversion:7.3','/platform:x86','/target:exe',('/out:"'+$exe+'"'))
        foreach ($ref in ($refs | Where-Object Role -eq $Role)) {
            $lines += '/reference:"'+$ref.LocalPath+'"'
        }
        foreach ($ref in $AdditionalReferences) {
            if (!(Test-Path -LiteralPath $ref -PathType Leaf)) { throw "Missing candidate reference: $ref" }
            $lines += '/reference:"'+$ref+'"'
        }
        foreach ($source in $Sources) { $lines += '"'+$source+'"' }
        [IO.File]::WriteAllLines($rsp,[string[]]$lines,$utf)
        [void](Run-Process $csc @('/noconfig',('"@'+$rsp+'"')) ($Name+'.compile'))
        if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing fixture output: $exe" }
        return $exe
    }

    $gameTest = Compile-Fixture 'SessionOwnershipRegression' 'Game' @($gameFixture,$adapter) @((Join-Path $run 'Albetros.Game.exe'))
    $loginTest = Compile-Fixture 'LoginStreamRegression' 'Login' @($loginFixture) @((Join-Path $run 'Albetros.Login.exe'),(Join-Path $run 'Albetros.Game.exe'))
    $handoffTest = Compile-Fixture 'HandoffPolicyRegression' 'Login' @($handoffFixture) @()
    $gameLog = Run-Process $gameTest @() 'SessionOwnershipRegression.run'
    if ($gameLog -notmatch 'SESSION_LIFECYCLE_FENCE_FIXTURE_PASS \d+') { throw 'Ownership success marker missing' }
    $loginLog = Run-Process $loginTest @() 'LoginStreamRegression.run'
    if ($loginLog -notmatch 'TERMINAL_RECEIVE_REGRESSIONS PASS' -or $loginLog -notmatch 'LOGIN_STREAM_TESTS PASS') { throw 'Login success marker missing' }
    $handoffLog = Run-Process $handoffTest @() 'HandoffPolicyRegression.run'
    if ($handoffLog -notmatch 'HANDOFF_POLICY_PASS 15\b') { throw 'Handoff success marker missing' }
    $state = 'SYNTHETIC_REGRESSIONS_PASS'
    Write-Host $state -ForegroundColor Green
} catch {
    $failure = $_.Exception.Message
    throw
} finally {
    $receipt = [ordered]@{
        State=$state; GameSHA256=(Get-FileHash -LiteralPath $game).Hash
        LoginSHA256=(Get-FileHash -LiteralPath $login).Hash
        Results=$results.ToArray()
        Failure=$failure
        Scope='Fence, unconnected login sockets, and handoff policy only; no server startup, DB transaction, endpoint or real client tests.'
    }
    [IO.File]::WriteAllText((Join-Path $run 'RegressionReceipt.json'),($receipt|ConvertTo-Json -Depth 5),$utf)
    Write-Host "Regression logs: $run"
}