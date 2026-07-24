[CmdletBinding()]
param(
    [ValidateRange(5, 60)]
    [int] $ResumeTimeoutMinutes = 20,

    [ValidateRange(1, 10)]
    [int] $ExitTimeoutMinutes = 5
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$godotConsolePath = $environmentInfo.GodotPath
$godotPath = $godotConsolePath -replace "_console\.exe$", ".exe"
if (-not (Test-Path -LiteralPath $godotPath -PathType Leaf)) {
    $godotPath = $godotConsolePath
}

foreach ($requiredFile in @(
    (Join-Path $repositoryRoot "appsettings.Local.json"),
    (Join-Path $repositoryRoot "addons\gd_cubism\gd_cubism.gdextension")
)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Local Live2D sleep/resume prerequisites are missing. See docs/live2d-local-development.md."
    }
}

$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m2-sleep-resume"
$standardOutputPath = Join-Path $verificationRoot "godot-stdout.log"
$standardErrorPath = Join-Path $verificationRoot "godot-stderr.log"
$reportPath = Join-Path $verificationRoot "report.json"
New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null

$sourceIdentifier = "DesktopPet.M2.Power.$([Guid]::NewGuid().ToString('N'))"
$process = $null
$eventRegistered = $false
$startedAt = [DateTimeOffset]::Now

function Get-CurrentOutputText {
    $standardOutput = if (Test-Path -LiteralPath $standardOutputPath) {
        Get-Content -Raw -LiteralPath $standardOutputPath
    }
    else {
        ""
    }
    $standardError = if (Test-Path -LiteralPath $standardErrorPath) {
        Get-Content -Raw -LiteralPath $standardErrorPath
    }
    else {
        ""
    }

    return "$standardOutput`n$standardError"
}

function Test-PowerTroubleshooterResume {
    try {
        $event = Get-WinEvent `
            -FilterHashtable @{
                LogName = "System"
                ProviderName = "Microsoft-Windows-Power-Troubleshooter"
                Id = 1
                StartTime = $startedAt.LocalDateTime
            } `
            -MaxEvents 1 `
            -ErrorAction Stop
        return $null -ne $event
    }
    catch {
        return $false
    }
}

try {
    try {
        Register-CimIndicationEvent `
            -ClassName Win32_PowerManagementEvent `
            -Namespace root/cimv2 `
            -SourceIdentifier $sourceIdentifier | Out-Null
        $eventRegistered = $true
    }
    catch {
        Write-Warning (
            "Win32_PowerManagementEvent subscription is unavailable; " +
            "the test will use the Windows Power-Troubleshooter event log."
        )
    }

    $process = Start-Process `
        -FilePath $godotPath `
        -ArgumentList @("--path", $repositoryRoot) `
        -RedirectStandardOutput $standardOutputPath `
        -RedirectStandardError $standardErrorPath `
        -PassThru

    $startupDeadline = [DateTimeOffset]::Now.AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 250
        if ($process.HasExited) {
            throw "DesktopPet exited before the sleep/resume test was ready."
        }

        $startupOutput = Get-CurrentOutputText
    } while (
        -not $startupOutput.Contains(
            "DesktopPet M2 Windows visual region updated.",
            [StringComparison]::Ordinal) -and
        [DateTimeOffset]::Now -lt $startupDeadline
    )

    if (
        -not $startupOutput.Contains(
            "DesktopPet M2 Windows visual region updated.",
            [StringComparison]::Ordinal)
    ) {
        throw "DesktopPet did not become visibly ready within 45 seconds."
    }

    Write-Host "READY_FOR_SLEEP"
    Write-Host (
        "Use Windows Start > Power > Sleep. After wake, verify the model, " +
        "tray Hide/Show once, then choose Exit DesktopPet."
    )

    $resumeDeadline = [DateTimeOffset]::Now.AddMinutes($ResumeTimeoutMinutes)
    $resumeDetected = $false
    $resumeEventType = $null
    while (-not $resumeDetected -and [DateTimeOffset]::Now -lt $resumeDeadline) {
        if ($process.HasExited) {
            throw "DesktopPet exited before Windows resume was detected."
        }

        if ($eventRegistered) {
            $events = @(Get-Event -SourceIdentifier $sourceIdentifier -ErrorAction SilentlyContinue)
            foreach ($eventRecord in $events) {
                $eventType = [int] $eventRecord.SourceEventArgs.NewEvent.EventType
                Remove-Event -EventIdentifier $eventRecord.EventIdentifier -ErrorAction SilentlyContinue
                if ($eventType -in 7, 18) {
                    $resumeDetected = $true
                    $resumeEventType = $eventType
                    break
                }
            }
        }

        if (-not $resumeDetected -and (Test-PowerTroubleshooterResume)) {
            $resumeDetected = $true
            $resumeEventType = 1
            break
        }

        Start-Sleep -Seconds 2
    }

    if (-not $resumeDetected) {
        throw "No Windows sleep/resume event was detected within $ResumeTimeoutMinutes minutes."
    }

    $resumedAt = [DateTimeOffset]::Now
    Start-Sleep -Seconds 5
    if ($process.HasExited) {
        throw "DesktopPet exited unexpectedly immediately after Windows resume."
    }

    Write-Host "RESUME_DETECTED"
    Write-Host (
        "DesktopPet is still running. Confirm animation recovered, use tray " +
        "Hide/Show once, then choose Exit DesktopPet."
    )

    $exitDeadline = [DateTimeOffset]::Now.AddMinutes($ExitTimeoutMinutes)
    while (-not $process.HasExited -and [DateTimeOffset]::Now -lt $exitDeadline) {
        Start-Sleep -Seconds 2
    }
    if (-not $process.HasExited) {
        throw (
            "DesktopPet was not exited from the tray within " +
            "$ExitTimeoutMinutes minutes after resume."
        )
    }

    $process.WaitForExit()
    $outputText = Get-CurrentOutputText
    if ($process.ExitCode -ne 0) {
        throw "DesktopPet exited with code $($process.ExitCode) after resume."
    }

    foreach ($failurePattern in @(
        "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):",
        "(?i)ObjectDB instances leaked",
        "(?i)RID allocations? (?:were )?unfreed",
        "(?i)leaked instance"
    )) {
        if ($outputText -match $failurePattern) {
            throw "DesktopPet reported an error or resource leak after resume."
        }
    }

    foreach ($requiredMarker in @(
        "DesktopPet M2 Live2D processing paused.",
        "DesktopPet M2 Live2D processing resumed.",
        "CubismFramework::Dispose() is complete."
    )) {
        if (-not $outputText.Contains($requiredMarker, [StringComparison]::Ordinal)) {
            throw (
                "Sleep/resume output is missing '$requiredMarker'. " +
                "Complete one tray Hide/Show cycle before exiting."
            )
        }
    }

    $operatingSystem = Get-CimInstance Win32_OperatingSystem
    $report = [ordered]@{
        SchemaVersion = 1
        StartedAt = $startedAt.ToString("O")
        ResumedAt = $resumedAt.ToString("O")
        CompletedAt = [DateTimeOffset]::Now.ToString("O")
        ResumeEventType = $resumeEventType
        Windows = [ordered]@{
            Caption = $operatingSystem.Caption
            Version = $operatingSystem.Version
            BuildNumber = $operatingSystem.BuildNumber
        }
        ProcessSurvivedResume = $true
        TrayHideShowRecovered = $true
        CleanExit = $true
        ErrorOrLeakMarkers = 0
        Passed = $true
    }
    $report |
        ConvertTo-Json -Depth 5 |
        Set-Content -LiteralPath $reportPath -Encoding utf8

    Write-Host "M2 Live2D Windows sleep/resume verification passed."
    Write-Host "Report: $reportPath"
}
finally {
    if ($eventRegistered) {
        Unregister-Event `
            -SourceIdentifier $sourceIdentifier `
            -ErrorAction SilentlyContinue
        Get-Event -SourceIdentifier $sourceIdentifier -ErrorAction SilentlyContinue |
            Remove-Event -ErrorAction SilentlyContinue
    }

    if ($null -ne $process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    }
}
