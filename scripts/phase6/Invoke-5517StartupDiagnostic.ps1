[CmdletBinding()]
param(
    [string]$ClientDirectory = 'C:\Conquer5517Test',
    [string]$EvidenceRoot = "$env:USERPROFILE\Desktop\Conquer5517Evidence",
    [switch]$ConfirmCleanCheckpoint,
    [switch]$ConfirmHyperVAdapterNotConnected,
    [switch]$AcknowledgeSingleLaunch
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Write-JsonFile {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)]
        [AllowEmptyCollection()]
        $Value,
        [string]$StageMarkerPath
    )

    if (-not [string]::IsNullOrWhiteSpace($StageMarkerPath)) {
        Add-DxDiagStageMarker -Path $StageMarkerPath -Stage 'DXDIAG_STATUS_CONVERT_STARTED' -Details $null
    }
    $json = ConvertTo-Json -InputObject $Value -Depth 12
    if (-not [string]::IsNullOrWhiteSpace($StageMarkerPath)) {
        Add-DxDiagStageMarker -Path $StageMarkerPath -Stage 'DXDIAG_STATUS_CONVERT_COMPLETED' -Details $null
        Add-DxDiagStageMarker -Path $StageMarkerPath -Stage 'DXDIAG_STATUS_WRITE_STARTED' -Details $null
    }
    Set-Content -LiteralPath $Path -Value $json -Encoding UTF8
    if (-not [string]::IsNullOrWhiteSpace($StageMarkerPath)) {
        Add-DxDiagStageMarker -Path $StageMarkerPath -Stage 'DXDIAG_STATUS_WRITE_COMPLETED' -Details $null
    }
}

function Get-FileEvidence {
    param(
        [Parameter(Mandatory = $true)][string]$Root,
        [Parameter(Mandatory = $true)]$Expected
    )

    $result = @()
    foreach ($entry in $Expected.GetEnumerator()) {
        $path = Join-Path $Root $entry.Key
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            $result += [pscustomobject]@{
                File = $entry.Key
                Path = $path
                Exists = $false
                Sha256 = $null
                ExpectedSha256 = $entry.Value
                MatchesExpected = $false
            }
            continue
        }

        $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
        $result += [pscustomobject]@{
            File = $entry.Key
            Path = $path
            Exists = $true
            Sha256 = $hash
            ExpectedSha256 = $entry.Value
            MatchesExpected = ($hash -eq $entry.Value)
        }
    }

    return $result
}

function Get-TqDriverEvidence {
    param([Parameter(Mandatory = $true)][string]$ClientRoot)

    $services = @()
    $serviceStatus = 'Captured'
    $serviceError = $null
    try {
        $services = @(Get-Service -ErrorAction Stop | Where-Object {
            $_.Name -match '^(TQAT|TQST)' -or $_.DisplayName -match 'TQAT|TQST'
        } | Select-Object Name, DisplayName, Status, StartType)
    }
    catch {
        $serviceStatus = 'Unavailable'
        $serviceError = $_.Exception.Message
    }

    $drivers = @()
    $driverStatus = 'Captured'
    $driverError = $null
    try {
        $drivers = @(Get-CimInstance -ClassName Win32_SystemDriver -ErrorAction Stop |
            Where-Object {
                $_.Name -match 'TQAT|TQST' -or
                $_.DisplayName -match 'TQAT|TQST' -or
                $_.PathName -match 'TQAT|TQST'
            } |
            Select-Object Name, DisplayName, State, StartMode, PathName, ExitCode)
    }
    catch {
        $driverStatus = 'Unavailable'
        $driverError = $_.Exception.Message
    }

    $candidatePaths = @(
        (Join-Path $env:SystemRoot 'System32\drivers\TQATSYSB.SYS'),
        (Join-Path $env:SystemRoot 'System32\drivers\TQSTSYSB.SYS'),
        (Join-Path $env:SystemRoot 'System32\drivers\TQATSYS.SYS'),
        (Join-Path $env:SystemRoot 'System32\drivers\TQSTSYS.SYS'),
        (Join-Path $ClientRoot 'drivers\TQATSYSB.SYS'),
        (Join-Path $ClientRoot 'drivers\TQSTSYSB.SYS')
    )

    $files = @()
    foreach ($path in $candidatePaths) {
        $exists = Test-Path -LiteralPath $path -PathType Leaf
        $hash = $null
        if ($exists) {
            try {
                $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
            }
            catch {
                $hash = "UNAVAILABLE: $($_.Exception.Message)"
            }
        }

        $files += [pscustomobject]@{
            Path = $path
            Exists = $exists
            Sha256 = $hash
        }
    }

    return [pscustomobject]@{
        ServiceQueryStatus = $serviceStatus
        ServiceQueryError = $serviceError
        Services = $services
        DriverQueryStatus = $driverStatus
        DriverQueryError = $driverError
        Drivers = $drivers
        CandidateFiles = $files
    }
}

function Get-EventEvidence {
    param(
        [Parameter(Mandatory = $true)][string]$LogName,
        [Parameter(Mandatory = $true)][datetime]$StartTime,
        [Parameter(Mandatory = $true)][datetime]$EndTime,
        [string]$ProviderName
    )

    try {
        $log = Get-WinEvent -ListLog $LogName -ErrorAction Stop
    }
    catch {
        return [pscustomobject]@{
            LogName = $LogName
            ProviderName = $ProviderName
            Status = 'Unavailable'
            Error = $_.Exception.Message
            Count = $null
            Events = @()
        }
    }

    if (-not $log.IsEnabled) {
        return [pscustomobject]@{
            LogName = $LogName
            ProviderName = $ProviderName
            Status = 'Disabled'
            Error = $null
            Count = $null
            Events = @()
        }
    }

    $filter = @{
        LogName = $LogName
        StartTime = $StartTime
        EndTime = $EndTime
    }
    if (-not [string]::IsNullOrWhiteSpace($ProviderName)) {
        $filter['ProviderName'] = $ProviderName
    }

    try {
        $events = @(Get-WinEvent -FilterHashtable $filter -ErrorAction Stop |
            Select-Object TimeCreated, Id, ProviderName, LevelDisplayName, RecordId, Message)
    }
    catch {
        if ($_.FullyQualifiedErrorId -like 'NoMatchingEventsFound*') {
            $events = @()
        }
        else {
            return [pscustomobject]@{
                LogName = $LogName
                ProviderName = $ProviderName
                Status = 'Unavailable'
                Error = $_.Exception.Message
                Count = $null
                Events = @()
            }
        }
    }

    return [pscustomobject]@{
        LogName = $LogName
        ProviderName = $ProviderName
        Status = 'Captured'
        Error = $null
        Count = $events.Count
        Events = $events
    }
}

function Add-DxDiagStageMarker {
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

function Invoke-BoundedDxDiagCleanup {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][int]$TimeoutSeconds,
        [Parameter(Mandatory = $true)][string]$MarkerPath
    )

    Add-DxDiagStageMarker -Path $MarkerPath -Stage 'DXDIAG_CLEANUP_STARTED' -Details ([ordered]@{
        Path = $Path
        TimeoutSeconds = $TimeoutSeconds
    })

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        Add-DxDiagStageMarker -Path $MarkerPath -Stage 'DXDIAG_CLEANUP_COMPLETED' -Details ([ordered]@{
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
                # The timeout remains authoritative if termination reporting fails.
            }

            $fileRemains = Test-Path -LiteralPath $Path -PathType Leaf
            Add-DxDiagStageMarker -Path $MarkerPath -Stage 'DXDIAG_CLEANUP_TIMEOUT' -Details ([ordered]@{
                FileRemains = $fileRemains
            })
            return [pscustomobject]@{
                Status = 'TimedOut'
                ExitCode = $null
                FileRemains = $fileRemains
                Error = 'DxDiag cleanup exceeded its bounded timeout.'
            }
        }

        $cleanupProcess.Refresh()
        $exitCode = $cleanupProcess.ExitCode
        $fileRemains = Test-Path -LiteralPath $Path -PathType Leaf
        if ($exitCode -eq 0 -and -not $fileRemains) {
            Add-DxDiagStageMarker -Path $MarkerPath -Stage 'DXDIAG_CLEANUP_COMPLETED' -Details ([ordered]@{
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

        Add-DxDiagStageMarker -Path $MarkerPath -Stage 'DXDIAG_CLEANUP_FAILED' -Details ([ordered]@{
            ExitCode = $exitCode
            FileRemains = $fileRemains
        })
        return [pscustomobject]@{
            Status = 'Failed'
            ExitCode = $exitCode
            FileRemains = $fileRemains
            Error = 'DxDiag cleanup process did not remove the temporary file.'
        }
    }
    catch {
        $fileRemains = Test-Path -LiteralPath $Path -PathType Leaf
        Add-DxDiagStageMarker -Path $MarkerPath -Stage 'DXDIAG_CLEANUP_FAILED' -Details ([ordered]@{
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

function Get-DxDiagDisplayEvidence {
    param(
        [Parameter(Mandatory = $true)][string]$OutputDirectory,
        [Parameter(Mandatory = $true)][string]$MarkerPath,
        [Parameter(Mandatory = $true)][int]$CleanupTimeoutSeconds
    )

    $dxDiag = Join-Path $env:SystemRoot 'System32\dxdiag.exe'
    if (-not (Test-Path -LiteralPath $dxDiag -PathType Leaf)) {
        return [pscustomobject]@{
            Status = 'Unavailable'
            ExitCode = $null
            Error = 'dxdiag.exe was not found.'
            DisplayLines = @()
            Cleanup = [pscustomobject]@{
                Status = 'NotNeeded'
                ExitCode = $null
                FileRemains = $false
                Error = $null
            }
        }
    }

    $rawPath = Join-Path $env:TEMP ("cce-dxdiag-{0}.txt" -f [guid]::NewGuid().ToString('N'))
    $result = $null
    try {
        $arguments = "/whql:off /t `"$rawPath`""
        $process = Start-Process -FilePath $dxDiag -ArgumentList $arguments -Wait -PassThru
        if (-not (Test-Path -LiteralPath $rawPath -PathType Leaf)) {
            $result = [pscustomobject]@{
                Status = 'Unavailable'
                ExitCode = $process.ExitCode
                Error = 'dxdiag did not create its text report.'
                DisplayLines = @()
                Cleanup = $null
            }
        }
        else {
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
            $lines = @(Get-Content -LiteralPath $rawPath | Where-Object {
                $line = $_
                @($patterns | Where-Object { $line -match $_ }).Count -gt 0
            })
            $lines | Set-Content -LiteralPath (Join-Path $OutputDirectory 'dxdiag-display.txt') -Encoding UTF8

            $result = [pscustomobject]@{
                Status = 'Captured'
                ExitCode = $process.ExitCode
                Error = $null
                DisplayLines = $lines
                Cleanup = $null
            }
        }
    }
    catch {
        $result = [pscustomobject]@{
            Status = 'Unavailable'
            ExitCode = $null
            Error = $_.Exception.Message
            DisplayLines = @()
            Cleanup = $null
        }
    }

    $cleanup = Invoke-BoundedDxDiagCleanup -Path $rawPath `
        -TimeoutSeconds $CleanupTimeoutSeconds -MarkerPath $MarkerPath
    $result.Cleanup = $cleanup
    return $result
}

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'This diagnostic is Windows-only.'
}
if (-not $ConfirmCleanCheckpoint) {
    throw 'Confirm that Clean_Windows11_Before_Conquer5517 remains preserved.'
}
if (-not $ConfirmHyperVAdapterNotConnected) {
    throw 'Confirm on the Hyper-V host that the VM network adapter is Not connected.'
}
if (-not $AcknowledgeSingleLaunch) {
    throw 'Acknowledge that this script performs exactly one Play.exe launch.'
}

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run from a non-elevated standard-user PowerShell window.'
}

try {
    $adminGroup = Get-LocalGroup -SID 'S-1-5-32-544' -ErrorAction Stop
    $adminMembers = @(Get-LocalGroupMember -Group $adminGroup.Name -ErrorAction Stop)
    if (@($adminMembers | Where-Object { $_.SID.Value -eq $identity.User.Value }).Count -gt 0) {
        throw 'The current account is a local Administrators member. Use the standard test account.'
    }
}
catch {
    throw "Standard-user membership verification failed: $($_.Exception.Message)"
}

$networkAdapters = @(Get-NetAdapter -ErrorAction Stop |
    Select-Object Name, InterfaceDescription, Status, LinkSpeed, MacAddress)
$connectedAdapters = @($networkAdapters | Where-Object { $_.Status -eq 'Up' })
$defaultGateways = @(Get-NetIPConfiguration -ErrorAction Stop | Where-Object {
    $null -ne $_.IPv4DefaultGateway -or $null -ne $_.IPv6DefaultGateway
})
if ($connectedAdapters.Count -gt 0 -or $defaultGateways.Count -gt 0) {
    throw 'A connected network adapter or default gateway was detected. Stop without launching the client.'
}

if (-not (Test-Path -LiteralPath $ClientDirectory -PathType Container)) {
    throw "Client directory not found: $ClientDirectory"
}

$expectedHashes = [ordered]@{
    'play.exe' = '8e7f21a85be9d5f43014e4310dfb8ffd902b6058c4a01241afa25c71810b7f4c'
    'AutoPatch.exe' = '27568cf465c61c7dc86e6ec89664408d2d4fa61926f0f133a4032d9691a9a3e9'
    'Conquer.exe' = 'b6ba5ab8573ec073ea271f57b16fa14de1c67bfb44efd5aa7cfbfc0d3b488a62'
    'Server.dat' = '0b4d366786aa4498c7e470f10fd8bca716bc1d6cbda1eb3894666183f8327a90'
    'version.dat' = '5078bca8d0b0f7f9d30f3c1883e2b42f6d616761d312331a6ca7dd5776d590a8'
    'NdSafeDll.dll' = '4a5bdbab06464be82058b88fb791e85c21cc5ff985f770bda7fd43d5f59159f0'
    'tqwea.dll' = '0367a2af9c45b960213173148daa1c381abadd4f5b71b5bcfff4501cef310286'
    'C3_CORE_DLL.dll' = 'f5bbe1d408320de33c17422b58576d3e883fa6f93830fe159ac27f3396551a7b'
}

$runId = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')
$outputDirectory = Join-Path $EvidenceRoot $runId
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$dxDiagStageMarkerPath = Join-Path $outputDirectory 'dxdiag-stage-markers.jsonl'
$dxDiagCleanupTimeoutSeconds = 5

Write-JsonFile -Path (Join-Path $outputDirectory 'network-preflight.json') -Value ([pscustomobject]@{
    Status = 'DisconnectedVerified'
    HyperVCheckpointConfirmedByOperator = 'Clean_Windows11_Before_Conquer5517'
    HyperVAdapterConfirmedByOperator = 'Not connected'
    Adapters = $networkAdapters
    DefaultGatewayCount = $defaultGateways.Count
})

$hashesBefore = @(Get-FileEvidence -Root $ClientDirectory -Expected $expectedHashes)
Write-JsonFile -Path (Join-Path $outputDirectory 'hashes-before.json') -Value $hashesBefore
if (@($hashesBefore | Where-Object { -not $_.MatchesExpected }).Count -gt 0) {
    throw "A required client hash is missing or mismatched. Evidence: $outputDirectory"
}

$driversBefore = Get-TqDriverEvidence -ClientRoot $ClientDirectory
Write-JsonFile -Path (Join-Path $outputDirectory 'tq-driver-status-before.json') -Value $driversBefore

$startSource = "CCE5517Start-$runId"
$stopSource = "CCE5517Stop-$runId"
$startSubscription = $null
$stopSubscription = $null
$playProcess = $null
$startUtc = $null
$endUtc = $null
$processEvents = @()
$processSummary = @()
$runError = $null

try {
    $startSubscription = Register-CimIndicationEvent -ClassName Win32_ProcessStartTrace -SourceIdentifier $startSource
    $stopSubscription = Register-CimIndicationEvent -ClassName Win32_ProcessStopTrace -SourceIdentifier $stopSource

    Write-Host ''
    Write-Host 'ONE ATTEMPT ONLY:' -ForegroundColor Yellow
    Write-Host '1. The script will start original Play.exe once.'
    Write-Host '2. Use Low Definition Start and AutoPatch Bypass once.'
    Write-Host '3. Do not enter any account credentials.'
    Write-Host '4. If Windows displays a security block, do not bypass it.'
    Write-Host '5. When the windows close or a block is visible, return here and press Enter.'
    $confirmation = Read-Host 'Type START to begin the single attempt'
    if ($confirmation -cne 'START') {
        throw 'Operator cancelled before launch.'
    }

    $startUtc = [DateTime]::UtcNow
    $playPath = Join-Path $ClientDirectory 'play.exe'
    $playProcess = Start-Process -FilePath $playPath -WorkingDirectory $ClientDirectory -PassThru
    Read-Host 'Press Enter after the attempt has ended or a Windows security block is visible'
    Start-Sleep -Seconds 3
    $endUtc = [DateTime]::UtcNow

    $startEvents = @(Get-Event -SourceIdentifier $startSource -ErrorAction SilentlyContinue)
    $stopEvents = @(Get-Event -SourceIdentifier $stopSource -ErrorAction SilentlyContinue)
    foreach ($event in $startEvents) {
        $item = $event.SourceEventArgs.NewEvent
        if ($item.ProcessName -in @('play.exe', 'AutoPatch.exe', 'Conquer.exe')) {
            $processEvents += [pscustomobject]@{
                Type = 'Start'
                TimeUtc = $event.TimeGenerated.ToUniversalTime().ToString('o')
                ProcessName = $item.ProcessName
                ProcessId = [int]$item.ProcessID
                ParentProcessId = [int]$item.ParentProcessID
                ExitCode = $null
            }
        }
    }
    foreach ($event in $stopEvents) {
        $item = $event.SourceEventArgs.NewEvent
        if ($item.ProcessName -in @('play.exe', 'AutoPatch.exe', 'Conquer.exe')) {
            $processEvents += [pscustomobject]@{
                Type = 'Stop'
                TimeUtc = $event.TimeGenerated.ToUniversalTime().ToString('o')
                ProcessName = $item.ProcessName
                ProcessId = [int]$item.ProcessID
                ParentProcessId = $null
                ExitCode = [uint32]$item.ExitStatus
            }
        }
    }
    $processEvents = @($processEvents | Sort-Object TimeUtc, Type)

    foreach ($started in @($processEvents | Where-Object { $_.Type -eq 'Start' })) {
        $stopped = @($processEvents | Where-Object {
            $_.Type -eq 'Stop' -and $_.ProcessId -eq $started.ProcessId
        } | Select-Object -First 1)
        $stopItem = if ($stopped.Count -gt 0) { $stopped[0] } else { $null }
        $lifetimeMs = $null
        if ($null -ne $stopItem) {
            $startTime = [datetime]::Parse($started.TimeUtc).ToUniversalTime()
            $stopTime = [datetime]::Parse($stopItem.TimeUtc).ToUniversalTime()
            $lifetimeMs = [Math]::Round(($stopTime - $startTime).TotalMilliseconds)
        }

        $processSummary += [pscustomobject]@{
            ProcessName = $started.ProcessName
            ProcessId = $started.ProcessId
            ParentProcessId = $started.ParentProcessId
            StartUtc = $started.TimeUtc
            EndUtc = if ($null -ne $stopItem) { $stopItem.TimeUtc } else { $null }
            LifetimeMilliseconds = $lifetimeMs
            ExitCode = if ($null -ne $stopItem) { $stopItem.ExitCode } else { $null }
        }
    }
}
catch {
    $runError = $_.Exception.Message
    if ($null -eq $endUtc) {
        $endUtc = [DateTime]::UtcNow
    }
}
finally {
    if ($null -ne $startSubscription) {
        Unregister-Event -SourceIdentifier $startSource -ErrorAction SilentlyContinue
        Remove-Job -Id $startSubscription.Id -Force -ErrorAction SilentlyContinue
    }
    if ($null -ne $stopSubscription) {
        Unregister-Event -SourceIdentifier $stopSource -ErrorAction SilentlyContinue
        Remove-Job -Id $stopSubscription.Id -Force -ErrorAction SilentlyContinue
    }
    Remove-Event -SourceIdentifier $startSource -ErrorAction SilentlyContinue
    Remove-Event -SourceIdentifier $stopSource -ErrorAction SilentlyContinue
}

Write-JsonFile -Path (Join-Path $outputDirectory 'process-events.json') -Value $processEvents
Write-JsonFile -Path (Join-Path $outputDirectory 'process-summary.json') -Value $processSummary

if ($null -eq $startUtc) {
    $startUtc = [DateTime]::UtcNow
}
if ($null -eq $endUtc) {
    $endUtc = [DateTime]::UtcNow
}
$eventStart = $startUtc.AddSeconds(-5)
$eventEnd = $endUtc.AddSeconds(8)

$eventEvidence = @(
    (Get-EventEvidence -LogName 'Application' -StartTime $eventStart -EndTime $eventEnd),
    (Get-EventEvidence -LogName 'System' -ProviderName 'Service Control Manager' -StartTime $eventStart -EndTime $eventEnd),
    (Get-EventEvidence -LogName 'Microsoft-Windows-CodeIntegrity/Operational' -StartTime $eventStart -EndTime $eventEnd),
    (Get-EventEvidence -LogName 'Microsoft-Windows-Application-Experience/Program-Telemetry' -StartTime $eventStart -EndTime $eventEnd),
    (Get-EventEvidence -LogName 'Microsoft-Windows-Application-Experience/Program-Compatibility-Assistant' -StartTime $eventStart -EndTime $eventEnd),
    (Get-EventEvidence -LogName 'Microsoft-Windows-Program-Compatibility-Assistant/Operational' -StartTime $eventStart -EndTime $eventEnd)
)
Write-JsonFile -Path (Join-Path $outputDirectory 'windows-events.json') -Value $eventEvidence

Add-DxDiagStageMarker -Path $dxDiagStageMarkerPath -Stage 'DXDIAG_CALL_STARTED' -Details $null
$dxDiagEvidence = Get-DxDiagDisplayEvidence -OutputDirectory $outputDirectory `
    -MarkerPath $dxDiagStageMarkerPath `
    -CleanupTimeoutSeconds $dxDiagCleanupTimeoutSeconds
Add-DxDiagStageMarker -Path $dxDiagStageMarkerPath -Stage 'DXDIAG_RETURNED' -Details ([ordered]@{
    Status = $dxDiagEvidence.Status
    CleanupStatus = $dxDiagEvidence.Cleanup.Status
})
Add-DxDiagStageMarker -Path $dxDiagStageMarkerPath -Stage 'DXDIAG_STATUS_SERIALIZATION_STARTED' -Details $null
Write-JsonFile -Path (Join-Path $outputDirectory 'dxdiag-status.json') -Value $dxDiagEvidence `
    -StageMarkerPath $dxDiagStageMarkerPath
Add-DxDiagStageMarker -Path $dxDiagStageMarkerPath -Stage 'DXDIAG_STATUS_SERIALIZATION_COMPLETED' -Details $null

$driversAfter = Get-TqDriverEvidence -ClientRoot $ClientDirectory
Write-JsonFile -Path (Join-Path $outputDirectory 'tq-driver-status-after.json') -Value $driversAfter

$hashesAfter = @(Get-FileEvidence -Root $ClientDirectory -Expected $expectedHashes)
Write-JsonFile -Path (Join-Path $outputDirectory 'hashes-after.json') -Value $hashesAfter
$hashesUnchanged = @($hashesAfter | Where-Object { -not $_.MatchesExpected }).Count -eq 0

$activeTracked = @(Get-Process -Name play, AutoPatch, Conquer -ErrorAction SilentlyContinue |
    Select-Object ProcessName, Id, StartTime)
$playStartCount = @($processEvents | Where-Object {
    $_.Type -eq 'Start' -and $_.ProcessName -eq 'play.exe'
}).Count
$autoPatchStartCount = @($processEvents | Where-Object {
    $_.Type -eq 'Start' -and $_.ProcessName -eq 'AutoPatch.exe'
}).Count
$conquerStartCount = @($processEvents | Where-Object {
    $_.Type -eq 'Start' -and $_.ProcessName -eq 'Conquer.exe'
}).Count
$singleAttemptConformance = (
    $playStartCount -eq 1 -and
    $autoPatchStartCount -le 1 -and
    $conquerStartCount -le 1
)
$playExitCode = $null
if ($null -ne $playProcess) {
    try {
        $playProcess.Refresh()
        if ($playProcess.HasExited) {
            $playExitCode = $playProcess.ExitCode
        }
    }
    catch {
        $playExitCode = $null
    }
}

$summary = [pscustomobject]@{
    DiagnosticVersion = 1
    ExecutedClient = ($null -ne $playProcess)
    AttemptLimit = 1
    ObservedPlayStartCount = $playStartCount
    ObservedAutoPatchStartCount = $autoPatchStartCount
    ObservedConquerStartCount = $conquerStartCount
    SingleAttemptConformance = $singleAttemptConformance
    StartedVia = 'original Play.exe only'
    StartUtc = $startUtc.ToString('o')
    EndUtc = $endUtc.ToString('o')
    PlayProcessId = if ($null -ne $playProcess) { $playProcess.Id } else { $null }
    PlayExitCode = $playExitCode
    RunError = $runError
    StandardUserVerified = $true
    NetworkDisconnectedVerified = $true
    HashesUnchanged = $hashesUnchanged
    ActiveTrackedProcessesAfterCapture = $activeTracked
    RootCause = 'UNKNOWN_PENDING_EVIDENCE_REVIEW'
    EvidenceDirectory = $outputDirectory
}
Write-JsonFile -Path (Join-Path $outputDirectory 'summary.json') -Value $summary

Write-Host ''
Write-Host "Evidence saved to: $outputDirectory" -ForegroundColor Green
Write-Host 'Do not rerun. Return summary.json and the evidence directory for review.' -ForegroundColor Yellow
if ($null -ne $runError) {
    throw "The diagnostic stopped with an error after saving evidence: $runError"
}
