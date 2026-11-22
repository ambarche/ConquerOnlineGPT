[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$DisplayEvidencePath,
    [string]$OutputRoot = "$env:USERPROFILE\Desktop\Conquer5517DxDiagStatusJsonProbe",
    [ValidateRange(1, 30)][int]$TimeoutSeconds = 5
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Add-JsonProbeMarker {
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

function Invoke-DxDiagStatusJsonProbe {
    param(
        [Parameter(Mandatory = $true)][string]$InputPath,
        [Parameter(Mandatory = $true)][string]$DestinationRoot,
        [Parameter(Mandatory = $true)][int]$OperationTimeoutSeconds
    )

    $runId = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')
    $outputDirectory = Join-Path $DestinationRoot $runId
    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    $markerPath = Join-Path $outputDirectory 'json-stage-markers.jsonl'
    $jsonPath = Join-Path $outputDirectory 'dxdiag-status-probe.json'
    $summaryPath = Join-Path $outputDirectory 'probe-summary.json'
    $errorPath = Join-Path $outputDirectory 'probe-error.txt'
    $startUtc = [DateTime]::UtcNow
    $activeBefore = @()
    $activeAfter = @()
    $displayHash = $null
    $displayLineCount = $null
    $job = $null
    $jobResult = $null
    $probeError = $null
    $result = 'Failed'

    Add-JsonProbeMarker -Path $markerPath -Stage 'JSON_PROBE_STARTED' -Details ([ordered]@{
        RunId = $runId
        TimeoutSeconds = $OperationTimeoutSeconds
    })

    try {
        $activeBefore = @(Get-TrackedClientProcesses)
        if ($activeBefore.Count -ne 0) {
            throw 'A tracked client process is active. The JSON-only probe will not run.'
        }
        if (-not (Test-Path -LiteralPath $InputPath -PathType Leaf)) {
            throw "Display evidence file was not found: $InputPath"
        }

        $displayHash = (Get-FileHash -LiteralPath $InputPath -Algorithm SHA256).Hash.ToLowerInvariant()
        $displayLineCount = @(Get-Content -LiteralPath $InputPath).Count

        $job = Start-Job -ScriptBlock {
            param(
                [string]$ChildInputPath,
                [string]$ChildJsonPath,
                [string]$ChildMarkerPath
            )

            Set-StrictMode -Version Latest
            $ErrorActionPreference = 'Stop'

            function Add-ChildMarker {
                param(
                    [string]$Path,
                    [string]$Stage,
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

            try {
                $displayLines = @(Get-Content -LiteralPath $ChildInputPath)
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

                Add-ChildMarker -Path $ChildMarkerPath -Stage 'CONVERT_TO_JSON_STARTED' -Details $null
                $json = ConvertTo-Json -InputObject $statusObject -Depth 12
                Add-ChildMarker -Path $ChildMarkerPath -Stage 'CONVERT_TO_JSON_COMPLETED' -Details ([ordered]@{
                    CharacterCount = $json.Length
                })

                Add-ChildMarker -Path $ChildMarkerPath -Stage 'SET_CONTENT_STARTED' -Details $null
                Set-Content -LiteralPath $ChildJsonPath -Value $json -Encoding UTF8
                Add-ChildMarker -Path $ChildMarkerPath -Stage 'SET_CONTENT_COMPLETED' -Details $null

                Add-ChildMarker -Path $ChildMarkerPath -Stage 'READ_BACK_STARTED' -Details $null
                $readBack = ConvertFrom-Json -InputObject (Get-Content -LiteralPath $ChildJsonPath -Raw)
                if ($readBack.Status -ne 'Captured' -or
                    [int]$readBack.ExitCode -ne 0 -or
                    @($readBack.DisplayLines).Count -ne $displayLines.Count -or
                    $readBack.Cleanup.Status -ne 'Completed' -or
                    [int]$readBack.Cleanup.ExitCode -ne 0 -or
                    [bool]$readBack.Cleanup.FileRemains) {
                    throw 'DxDiag status JSON read-back validation failed.'
                }
                Add-ChildMarker -Path $ChildMarkerPath -Stage 'READ_BACK_COMPLETED' -Details ([ordered]@{
                    DisplayLineCount = @($readBack.DisplayLines).Count
                    CleanupStatus = $readBack.Cleanup.Status
                })
                Add-ChildMarker -Path $ChildMarkerPath -Stage 'JSON_PROBE_COMPLETED' -Details $null

                return [pscustomobject]@{
                    Result = 'Completed'
                    Error = $null
                    DisplayLineCount = $displayLines.Count
                    JsonCharacterCount = $json.Length
                }
            }
            catch {
                Add-ChildMarker -Path $ChildMarkerPath -Stage 'JSON_PROBE_ERROR' -Details ([ordered]@{
                    Error = $_.Exception.Message
                })
                return [pscustomobject]@{
                    Result = 'Failed'
                    Error = $_.Exception.Message
                    DisplayLineCount = $null
                    JsonCharacterCount = $null
                }
            }
        } -ArgumentList $InputPath, $jsonPath, $markerPath

        $completedJob = Wait-Job -Job $job -Timeout $OperationTimeoutSeconds
        if ($null -eq $completedJob) {
            Stop-Job -Job $job -ErrorAction SilentlyContinue
            Add-JsonProbeMarker -Path $markerPath -Stage 'JSON_PROBE_TIMEOUT' -Details ([ordered]@{
                TimeoutSeconds = $OperationTimeoutSeconds
            })
            throw 'JSON conversion/write/read-back exceeded its bounded timeout.'
        }

        $jobResult = Receive-Job -Job $job -ErrorAction Stop
        if ($jobResult.Result -ne 'Completed') {
            throw "JSON child operation failed: $($jobResult.Error)"
        }
        $result = 'Completed'
    }
    catch {
        $probeError = $_.Exception.Message
        $probeError | Set-Content -LiteralPath $errorPath -Encoding UTF8
        Add-JsonProbeMarker -Path $markerPath -Stage 'JSON_PROBE_CONTROLLER_ERROR' -Details ([ordered]@{
            Error = $probeError
        })
    }
    finally {
        if ($null -ne $job) {
            Remove-Job -Job $job -Force -ErrorAction SilentlyContinue
        }
        $activeAfter = @(Get-TrackedClientProcesses)
        if ($activeAfter.Count -ne 0 -and $null -eq $probeError) {
            $probeError = 'A tracked client process appeared during the JSON-only probe.'
            $probeError | Set-Content -LiteralPath $errorPath -Encoding UTF8
            $result = 'Failed'
        }
    }

    $summary = [ordered]@{
        ProbeVersion = 1
        RunId = $runId
        StartUtc = $startUtc.ToString('o')
        EndUtc = [DateTime]::UtcNow.ToString('o')
        TimeoutSeconds = $OperationTimeoutSeconds
        InputPath = $InputPath
        InputSha256 = $displayHash
        InputLineCount = $displayLineCount
        OutputJsonPath = $jsonPath
        ActiveClientProcessesBefore = $activeBefore
        ActiveClientProcessesAfter = $activeAfter
        ClientExecutableStarted = $false
        ChildResult = $jobResult
        ProbeError = $probeError
        Result = $result
    }
    $summary | ConvertTo-Json -Depth 12 |
        Set-Content -LiteralPath $summaryPath -Encoding UTF8

    Write-Host "DxDiag status JSON evidence saved to: $outputDirectory"
    return [pscustomobject]$summary
}

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'This DxDiag status JSON probe is Windows-only.'
}

$probeResult = Invoke-DxDiagStatusJsonProbe -InputPath $DisplayEvidencePath `
    -DestinationRoot $OutputRoot -OperationTimeoutSeconds $TimeoutSeconds
$probeResult | ConvertTo-Json -Depth 12
if ($probeResult.Result -ne 'Completed') {
    throw "DxDiag status JSON probe failed after saving evidence: $($probeResult.ProbeError)"
}
