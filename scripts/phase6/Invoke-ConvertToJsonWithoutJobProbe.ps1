[CmdletBinding()]
param(
    [string]$DisplayEvidencePath,
    [string]$OutputRoot = "$env:USERPROFILE\Desktop\Conquer5517ConvertToJsonWithoutJobProbe",
    [ValidateRange(1, 30)][int]$TimeoutSeconds = 5,
    [switch]$ChildMode,
    [string]$ChildInputPath,
    [string]$ChildMarkerPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$expectedDisplaySha256 = 'd0d4912352ab8e8ab87750a61c65319216de99656af1d12df023be55beb3daaa'
$expectedDisplayLineCount = 14
$terminationWaitMilliseconds = 2000
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

function Write-Utf8Text {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [AllowEmptyString()][string]$Value
    )

    [System.IO.File]::WriteAllText($Path, $Value, $utf8NoBom)
}

function Add-ConversionMarker {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Stage,
        [string]$Details = ''
    )

    $line = "{0}`t{1}`t{2}{3}" -f [DateTime]::UtcNow.ToString('o'), $Stage, $Details,
        [Environment]::NewLine
    [System.IO.File]::AppendAllText($Path, $line, $utf8NoBom)
}

function Get-TrackedClientProcesses {
    return @(Get-Process -Name play, AutoPatch, Conquer -ErrorAction SilentlyContinue |
        Select-Object ProcessName, Id)
}

function ConvertTo-SingleQuotedLiteral {
    param([Parameter(Mandatory = $true)][string]$Value)

    return "'{0}'" -f $Value.Replace("'", "''")
}

function ConvertTo-SummaryValue {
    param($Value)

    if ($null -eq $Value) {
        return ''
    }
    return ([string]$Value).Replace("`r", '\r').Replace("`n", '\n')
}

function Write-ProbeSummary {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][System.Collections.Specialized.OrderedDictionary]$Values
    )

    $lines = foreach ($entry in $Values.GetEnumerator()) {
        '{0}={1}' -f $entry.Key, (ConvertTo-SummaryValue -Value $entry.Value)
    }
    [System.IO.File]::WriteAllLines($Path, [string[]]$lines, $utf8NoBom)
}

function Invoke-ConversionChild {
    param(
        [Parameter(Mandatory = $true)][string]$InputPath,
        [Parameter(Mandatory = $true)][string]$MarkerPath
    )

    try {
        if (-not [System.IO.File]::Exists($InputPath)) {
            throw "Display evidence file was not found: $InputPath"
        }

        $displayLines = @([System.IO.File]::ReadAllLines($InputPath))
        if ($displayLines.Count -ne $expectedDisplayLineCount) {
            throw "Expected $expectedDisplayLineCount display lines, found $($displayLines.Count)."
        }

        $statusObject = [pscustomobject]@{
            Status = 'Captured'
            ExitCode = 0
            Error = $null
            DisplayLines = $displayLines
            Cleanup = [pscustomobject]@{
                Status = 'Completed'
                ExitCode = 0
                FileRemains = $false
                Error = $null
            }
        }

        Add-ConversionMarker -Path $MarkerPath -Stage 'CONVERT_TO_JSON_STARTED'
        $conversionWatch = [System.Diagnostics.Stopwatch]::StartNew()
        $json = ConvertTo-Json -InputObject $statusObject -Depth 12
        $conversionWatch.Stop()
        Add-ConversionMarker -Path $MarkerPath -Stage 'CONVERT_TO_JSON_COMPLETED' `
            -Details ("ElapsedMilliseconds={0};CharacterCount={1}" -f `
                $conversionWatch.ElapsedMilliseconds, $json.Length)

        [Console]::Out.Write($json)
        return 0
    }
    catch {
        try {
            Add-ConversionMarker -Path $MarkerPath -Stage 'CONVERT_TO_JSON_FAILED' `
                -Details (ConvertTo-SummaryValue -Value $_.Exception.Message)
        }
        catch {
            # Standard error remains the fallback when marker persistence fails.
        }
        [Console]::Error.WriteLine($_.Exception.ToString())
        return 1
    }
}

if ($ChildMode) {
    if ([string]::IsNullOrWhiteSpace($ChildInputPath) -or
        [string]::IsNullOrWhiteSpace($ChildMarkerPath)) {
        [Console]::Error.WriteLine('ChildInputPath and ChildMarkerPath are required in child mode.')
        exit 2
    }
    exit (Invoke-ConversionChild -InputPath $ChildInputPath -MarkerPath $ChildMarkerPath)
}

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'This ConvertToJsonWithoutJob probe controller is Windows-only.'
}
if ([string]::IsNullOrWhiteSpace($DisplayEvidencePath)) {
    throw 'DisplayEvidencePath is required.'
}

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this probe as a standard, non-elevated Windows user.'
}

$activeBefore = @(Get-TrackedClientProcesses)
if ($activeBefore.Count -ne 0) {
    throw 'A tracked client process is active. The conversion-only probe will not run.'
}
if (-not [System.IO.File]::Exists($DisplayEvidencePath)) {
    throw "Display evidence file was not found: $DisplayEvidencePath"
}

$inputHash = (Get-FileHash -LiteralPath $DisplayEvidencePath -Algorithm SHA256).Hash.ToLowerInvariant()
$inputLineCount = @([System.IO.File]::ReadAllLines($DisplayEvidencePath)).Count
if ($inputHash -ne $expectedDisplaySha256) {
    throw "Display evidence SHA256 mismatch. Expected $expectedDisplaySha256, found $inputHash."
}
if ($inputLineCount -ne $expectedDisplayLineCount) {
    throw "Expected $expectedDisplayLineCount display lines, found $inputLineCount."
}

$runId = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')
$outputDirectory = Join-Path $OutputRoot $runId
[System.IO.Directory]::CreateDirectory($outputDirectory) | Out-Null
$markerPath = Join-Path $outputDirectory 'convert-stage-markers.txt'
$summaryPath = Join-Path $outputDirectory 'probe-summary.txt'
$stdoutPath = Join-Path $outputDirectory 'child-stdout.json'
$stderrPath = Join-Path $outputDirectory 'child-stderr.txt'

$controllerStartUtc = [DateTime]::UtcNow
$childStartRequestUtc = $null
$childStartedUtc = $null
$childExitObservedUtc = $null
$timeoutObservedUtc = $null
$killRequestedUtc = $null
$killWaitCompletedUtc = $null
$childPid = $null
$exitCode = $null
$waitElapsedMilliseconds = $null
$totalElapsedMilliseconds = $null
$terminationAttempted = $false
$terminationConfirmed = $false
$controllerError = $null
$standardOutput = ''
$standardError = ''
$result = 'Failed'
$process = $null

try {
    $currentProcess = [System.Diagnostics.Process]::GetCurrentProcess()
    $powerShellPath = $currentProcess.MainModule.FileName
    $engineName = [System.IO.Path]::GetFileName($powerShellPath)
    if ($engineName -notin @('powershell.exe', 'pwsh.exe')) {
        throw "Unsupported PowerShell host executable: $powerShellPath"
    }

    $scriptLiteral = ConvertTo-SingleQuotedLiteral -Value $PSCommandPath
    $inputLiteral = ConvertTo-SingleQuotedLiteral -Value $DisplayEvidencePath
    $markerLiteral = ConvertTo-SingleQuotedLiteral -Value $markerPath
    $childCommand = "& $scriptLiteral -ChildMode -ChildInputPath $inputLiteral -ChildMarkerPath $markerLiteral"
    $encodedCommand = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($childCommand))

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $powerShellPath
    $startInfo.Arguments = "-NoLogo -NoProfile -NonInteractive -EncodedCommand $encodedCommand"
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true

    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    $executionWatch = [System.Diagnostics.Stopwatch]::StartNew()
    $childStartRequestUtc = [DateTime]::UtcNow
    if (-not $process.Start()) {
        throw 'The child PowerShell process did not start.'
    }
    $childStartedUtc = [DateTime]::UtcNow
    $childPid = $process.Id

    $exitedWithinTimeout = $process.WaitForExit($TimeoutSeconds * 1000)
    $waitElapsedMilliseconds = $executionWatch.ElapsedMilliseconds
    if (-not $exitedWithinTimeout) {
        $timeoutObservedUtc = [DateTime]::UtcNow
        $terminationAttempted = $true
        $killRequestedUtc = [DateTime]::UtcNow
        try {
            $process.Kill()
        }
        catch {
            $controllerError = "Child termination request failed: $($_.Exception.Message)"
        }
        $terminationConfirmed = $process.WaitForExit($terminationWaitMilliseconds)
        $killWaitCompletedUtc = [DateTime]::UtcNow
        $result = 'TimedOut'
    }
    else {
        $terminationConfirmed = $true
    }

    if ($process.HasExited) {
        $childExitObservedUtc = [DateTime]::UtcNow
        $exitCode = $process.ExitCode
        $standardOutput = $process.StandardOutput.ReadToEnd()
        $standardError = $process.StandardError.ReadToEnd()
    }
    $executionWatch.Stop()
    $totalElapsedMilliseconds = $executionWatch.ElapsedMilliseconds

    if ($exitedWithinTimeout -and $exitCode -eq 0) {
        $markers = @([System.IO.File]::ReadAllLines($markerPath))
        $hasStarted = @($markers | Where-Object { $_ -match "`tCONVERT_TO_JSON_STARTED`t" }).Count -eq 1
        $hasCompleted = @($markers | Where-Object { $_ -match "`tCONVERT_TO_JSON_COMPLETED`t" }).Count -eq 1
        if (-not $hasStarted -or -not $hasCompleted) {
            throw 'The child exited successfully without both required conversion markers.'
        }
        $result = 'Completed'
    }
    elseif ($exitedWithinTimeout -and $null -eq $controllerError) {
        $controllerError = "Child PowerShell exited with code $exitCode."
    }
}
catch {
    $controllerError = $_.Exception.Message
    $result = 'Failed'
}
finally {
    if ($null -ne $process) {
        $process.Dispose()
    }
}

$activeAfter = @(Get-TrackedClientProcesses)
if ($activeAfter.Count -ne 0) {
    $controllerError = 'A tracked client process appeared during the conversion-only probe.'
    $result = 'Failed'
}

Write-Utf8Text -Path $stdoutPath -Value $standardOutput
Write-Utf8Text -Path $stderrPath -Value $standardError
$summary = [ordered]@{
    ProbeVersion = 1
    RunId = $runId
    ControllerStartUtc = $controllerStartUtc.ToString('o')
    ChildStartRequestUtc = if ($null -eq $childStartRequestUtc) { '' } else { $childStartRequestUtc.ToString('o') }
    ChildStartedUtc = if ($null -eq $childStartedUtc) { '' } else { $childStartedUtc.ToString('o') }
    ChildExitObservedUtc = if ($null -eq $childExitObservedUtc) { '' } else { $childExitObservedUtc.ToString('o') }
    TimeoutObservedUtc = if ($null -eq $timeoutObservedUtc) { '' } else { $timeoutObservedUtc.ToString('o') }
    KillRequestedUtc = if ($null -eq $killRequestedUtc) { '' } else { $killRequestedUtc.ToString('o') }
    KillWaitCompletedUtc = if ($null -eq $killWaitCompletedUtc) { '' } else { $killWaitCompletedUtc.ToString('o') }
    EndUtc = [DateTime]::UtcNow.ToString('o')
    TimeoutSeconds = $TimeoutSeconds
    TerminationWaitMilliseconds = $terminationWaitMilliseconds
    WaitElapsedMilliseconds = $waitElapsedMilliseconds
    TotalElapsedMilliseconds = $totalElapsedMilliseconds
    ChildPid = $childPid
    ChildExitCode = $exitCode
    TerminationAttempted = $terminationAttempted
    TerminationConfirmed = $terminationConfirmed
    InputPath = $DisplayEvidencePath
    InputSha256 = $inputHash
    InputLineCount = $inputLineCount
    ScriptSha256 = (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant()
    PowerShellExecutable = $powerShellPath
    ActiveClientProcessesBefore = ($activeBefore | ForEach-Object { "$($_.ProcessName):$($_.Id)" }) -join ','
    ActiveClientProcessesAfter = ($activeAfter | ForEach-Object { "$($_.ProcessName):$($_.Id)" }) -join ','
    DxDiagStarted = $false
    ClientExecutableStarted = $false
    ControllerError = $controllerError
    Result = $result
}
Write-ProbeSummary -Path $summaryPath -Values $summary

Write-Host "ConvertToJsonWithoutJob evidence saved to: $outputDirectory"
if ($result -ne 'Completed') {
    throw "ConvertToJsonWithoutJob probe finished with result $result. Evidence was preserved."
}
