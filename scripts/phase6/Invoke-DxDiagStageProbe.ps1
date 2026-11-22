[CmdletBinding()]
param(
    [string]$OutputRoot = "$env:USERPROFILE\Desktop\Conquer5517DxDiagProbe",
    [ValidateRange(5, 120)][int]$DxDiagTimeoutSeconds = 30,
    [ValidateRange(1, 30)][int]$CleanupTimeoutSeconds = 5
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Write-JsonFile {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)]
        [AllowEmptyCollection()]
        $Value
    )

    $json = ConvertTo-Json -InputObject $Value -Depth 12
    Set-Content -LiteralPath $Path -Value $json -Encoding UTF8
}

function Add-StageMarker {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Stage,
        $Details
    )

    $entry = [ordered]@{
        TimestampUtc = [DateTime]::UtcNow.ToString('o')
        Stage = $Stage
    }
    if ($null -ne $Details) {
        $entry.Details = $Details
    }

    $entry | ConvertTo-Json -Depth 8 -Compress |
        Add-Content -LiteralPath $Path -Encoding UTF8
}

function Get-TrackedClientProcesses {
    return @(Get-Process -Name play, AutoPatch, Conquer -ErrorAction SilentlyContinue |
        Select-Object ProcessName, Id, StartTime)
}

function Invoke-BoundedCleanup {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][int]$TimeoutSeconds,
        [Parameter(Mandatory = $true)][string]$MarkerPath
    )

    Add-StageMarker -Path $MarkerPath -Stage 'CLEANUP_STARTED' -Details ([ordered]@{
        Path = $Path
        TimeoutSeconds = $TimeoutSeconds
    })

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        Add-StageMarker -Path $MarkerPath -Stage 'CLEANUP_COMPLETED' -Details ([ordered]@{
            Result = 'NotNeeded'
        })
        return [pscustomobject]@{
            Status = 'NotNeeded'
            ExitCode = $null
            FileRemains = $false
            Error = $null
        }
    }

    $cleanupProcess = $null
    try {
        $powerShellPath = (Get-Process -Id $PID -ErrorAction Stop).Path
        $escapedPath = $Path.Replace("'", "''")
        $cleanupCommand = "Remove-Item -LiteralPath '$escapedPath' -Force -ErrorAction Stop"
        $encodedCommand = [Convert]::ToBase64String(
            [Text.Encoding]::Unicode.GetBytes($cleanupCommand)
        )
        $cleanupProcess = Start-Process -FilePath $powerShellPath -ArgumentList @(
            '-NoLogo',
            '-NoProfile',
            '-NonInteractive',
            '-EncodedCommand',
            $encodedCommand
        ) -PassThru

        if (-not $cleanupProcess.WaitForExit($TimeoutSeconds * 1000)) {
            try {
                $cleanupProcess.Kill()
                $cleanupProcess.WaitForExit()
            }
            catch {
                # The timeout result remains authoritative even if termination reporting fails.
            }

            $remainsAfterTimeout = Test-Path -LiteralPath $Path -PathType Leaf
            Add-StageMarker -Path $MarkerPath -Stage 'CLEANUP_TIMEOUT' -Details ([ordered]@{
                FileRemains = $remainsAfterTimeout
            })
            return [pscustomobject]@{
                Status = 'TimedOut'
                ExitCode = $null
                FileRemains = $remainsAfterTimeout
                Error = 'Cleanup exceeded its bounded timeout.'
            }
        }

        $cleanupProcess.Refresh()
        $exitCode = $cleanupProcess.ExitCode
        $fileRemains = Test-Path -LiteralPath $Path -PathType Leaf
        if ($exitCode -eq 0 -and -not $fileRemains) {
            Add-StageMarker -Path $MarkerPath -Stage 'CLEANUP_COMPLETED' -Details ([ordered]@{
                ExitCode = $exitCode
                FileRemains = $false
            })
            return [pscustomobject]@{
                Status = 'Completed'
                ExitCode = $exitCode
                FileRemains = $false
                Error = $null
            }
        }

        Add-StageMarker -Path $MarkerPath -Stage 'CLEANUP_FAILED' -Details ([ordered]@{
            ExitCode = $exitCode
            FileRemains = $fileRemains
        })
        return [pscustomobject]@{
            Status = 'Failed'
            ExitCode = $exitCode
            FileRemains = $fileRemains
            Error = 'Cleanup process did not remove the temporary file.'
        }
    }
    catch {
        $fileRemains = Test-Path -LiteralPath $Path -PathType Leaf
        Add-StageMarker -Path $MarkerPath -Stage 'CLEANUP_FAILED' -Details ([ordered]@{
            FileRemains = $fileRemains
            Error = $_.Exception.Message
        })
        return [pscustomobject]@{
            Status = 'Failed'
            ExitCode = $null
            FileRemains = $fileRemains
            Error = $_.Exception.Message
        }
    }
}

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'This DxDiag stage probe is Windows-only.'
}

$runId = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')
$outputDirectory = Join-Path $OutputRoot $runId
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$markerPath = Join-Path $outputDirectory 'stage-markers.jsonl'
$summaryPath = Join-Path $outputDirectory 'probe-summary.json'
$displayPath = Join-Path $outputDirectory 'dxdiag-display.txt'
$rawPath = Join-Path $env:TEMP ("cce-dxdiag-probe-{0}.txt" -f [guid]::NewGuid().ToString('N'))

$startUtc = [DateTime]::UtcNow
$dxDiagProcess = $null
$dxDiagExitCode = $null
$displayLines = @()
$cleanupResult = $null
$probeError = $null
$activeBefore = @()
$activeAfter = @()

Add-StageMarker -Path $markerPath -Stage 'PROBE_STARTED' -Details ([ordered]@{
    RunId = $runId
    DxDiagTimeoutSeconds = $DxDiagTimeoutSeconds
    CleanupTimeoutSeconds = $CleanupTimeoutSeconds
})

try {
    Add-StageMarker -Path $markerPath -Stage 'CLIENT_PROCESS_CHECK_BEFORE_STARTED' -Details $null
    $activeBefore = @(Get-TrackedClientProcesses)
    Add-StageMarker -Path $markerPath -Stage 'CLIENT_PROCESS_CHECK_BEFORE_COMPLETED' -Details ([ordered]@{
        Count = $activeBefore.Count
        Processes = $activeBefore
    })
    if ($activeBefore.Count -ne 0) {
        throw 'A tracked client process is already active. The probe will not run.'
    }

    $dxDiagPath = Join-Path $env:SystemRoot 'System32\dxdiag.exe'
    if (-not (Test-Path -LiteralPath $dxDiagPath -PathType Leaf)) {
        throw 'dxdiag.exe was not found.'
    }

    Add-StageMarker -Path $markerPath -Stage 'DXDIAG_START' -Details ([ordered]@{
        Path = $dxDiagPath
        RawReportPath = $rawPath
    })
    $arguments = "/whql:off /t `"$rawPath`""
    $dxDiagProcess = Start-Process -FilePath $dxDiagPath -ArgumentList $arguments -PassThru
    Add-StageMarker -Path $markerPath -Stage 'DXDIAG_WAIT_STARTED' -Details ([ordered]@{
        ProcessId = $dxDiagProcess.Id
        TimeoutSeconds = $DxDiagTimeoutSeconds
    })

    if (-not $dxDiagProcess.WaitForExit($DxDiagTimeoutSeconds * 1000)) {
        Add-StageMarker -Path $markerPath -Stage 'DXDIAG_TIMEOUT' -Details ([ordered]@{
            ProcessId = $dxDiagProcess.Id
        })
        try {
            $dxDiagProcess.Kill()
            $dxDiagProcess.WaitForExit()
        }
        catch {
            # The timeout remains the result even if termination reporting fails.
        }
        throw 'dxdiag exceeded its bounded timeout.'
    }
    Add-StageMarker -Path $markerPath -Stage 'DXDIAG_EXITED' -Details ([ordered]@{
        ProcessId = $dxDiagProcess.Id
    })

    $reportDeadline = [DateTime]::UtcNow.AddSeconds($DxDiagTimeoutSeconds)
    Add-StageMarker -Path $markerPath -Stage 'RAW_REPORT_WAIT_STARTED' -Details ([ordered]@{
        TimeoutSeconds = $DxDiagTimeoutSeconds
    })
    while (-not (Test-Path -LiteralPath $rawPath -PathType Leaf)) {
        if ([DateTime]::UtcNow -ge $reportDeadline) {
            Add-StageMarker -Path $markerPath -Stage 'RAW_REPORT_TIMEOUT' -Details $null
            throw 'dxdiag exited but its raw report did not appear before the timeout.'
        }
        Start-Sleep -Milliseconds 200
    }
    Add-StageMarker -Path $markerPath -Stage 'RAW_REPORT_AVAILABLE' -Details $null

    Add-StageMarker -Path $markerPath -Stage 'RAW_REPORT_READ_STARTED' -Details $null
    $rawLines = @(Get-Content -LiteralPath $rawPath)
    Add-StageMarker -Path $markerPath -Stage 'RAW_REPORT_READ_COMPLETED' -Details ([ordered]@{
        LineCount = $rawLines.Count
    })

    Add-StageMarker -Path $markerPath -Stage 'EXIT_CODE_READ_STARTED' -Details $null
    $dxDiagProcess.Refresh()
    $dxDiagExitCode = $dxDiagProcess.ExitCode
    Add-StageMarker -Path $markerPath -Stage 'EXIT_CODE_READ_COMPLETED' -Details ([ordered]@{
        ExitCode = $dxDiagExitCode
    })

    $patterns = @(
        '^\s*Card name:',
        '^\s*Manufacturer:',
        '^\s*Chip type:',
        '^\s*Display Memory:',
        '^\s*Current Mode:',
        '^\s*Driver Name:',
        '^\s*Driver Version:',
        '^\s*Driver Model:',
        '^\s*Feature Levels:',
        '^\s*DDI Version:',
        '^\s*DirectDraw Acceleration:',
        '^\s*Direct3D Acceleration:',
        '^\s*AGP Texture Acceleration:',
        '^\s*Miracast:',
        '^\s*Hybrid Graphics:'
    )
    $displayLines = @($rawLines | Where-Object {
        $line = $_
        @($patterns | Where-Object { $line -match $_ }).Count -gt 0
    })

    Add-StageMarker -Path $markerPath -Stage 'DISPLAY_WRITE_STARTED' -Details $null
    $displayLines | Set-Content -LiteralPath $displayPath -Encoding UTF8
    Add-StageMarker -Path $markerPath -Stage 'DISPLAY_WRITE_COMPLETED' -Details ([ordered]@{
        LineCount = $displayLines.Count
    })

    $cleanupResult = Invoke-BoundedCleanup -Path $rawPath `
        -TimeoutSeconds $CleanupTimeoutSeconds -MarkerPath $markerPath

    Add-StageMarker -Path $markerPath -Stage 'CLIENT_PROCESS_CHECK_AFTER_STARTED' -Details $null
    $activeAfter = @(Get-TrackedClientProcesses)
    Add-StageMarker -Path $markerPath -Stage 'CLIENT_PROCESS_CHECK_AFTER_COMPLETED' -Details ([ordered]@{
        Count = $activeAfter.Count
        Processes = $activeAfter
    })
    if ($activeAfter.Count -ne 0) {
        throw 'A tracked client process appeared during the DxDiag-only probe.'
    }
}
catch {
    $probeError = $_.Exception.Message
    Add-StageMarker -Path $markerPath -Stage 'PROBE_ERROR' -Details ([ordered]@{
        Error = $probeError
    })
}

Add-StageMarker -Path $markerPath -Stage 'STATUS_SERIALIZATION_STARTED' -Details $null
$summary = [ordered]@{
    ProbeVersion = 1
    RunId = $runId
    StartUtc = $startUtc.ToString('o')
    EndUtc = [DateTime]::UtcNow.ToString('o')
    DxDiagTimeoutSeconds = $DxDiagTimeoutSeconds
    CleanupTimeoutSeconds = $CleanupTimeoutSeconds
    DxDiagProcessId = if ($null -ne $dxDiagProcess) { $dxDiagProcess.Id } else { $null }
    DxDiagExitCode = $dxDiagExitCode
    DisplayLineCount = $displayLines.Count
    Cleanup = $cleanupResult
    ActiveClientProcessesBefore = $activeBefore
    ActiveClientProcessesAfter = $activeAfter
    ClientExecutableStarted = $false
    ProbeError = $probeError
    Result = if ($null -ne $probeError) {
        'Failed'
    }
    elseif ($null -ne $cleanupResult -and $cleanupResult.Status -ne 'Completed' -and
        $cleanupResult.Status -ne 'NotNeeded') {
        'CompletedWithCleanupIssue'
    }
    else {
        'Completed'
    }
}
Write-JsonFile -Path $summaryPath -Value $summary
Add-StageMarker -Path $markerPath -Stage 'STATUS_SERIALIZATION_COMPLETED' -Details ([ordered]@{
    SummaryPath = $summaryPath
})
Add-StageMarker -Path $markerPath -Stage 'PROBE_COMPLETED' -Details ([ordered]@{
    Result = $summary.Result
})

Write-Host "DxDiag-only evidence saved to: $outputDirectory"
if ($null -ne $probeError) {
    throw "DxDiag-only probe failed after saving evidence: $probeError"
}
