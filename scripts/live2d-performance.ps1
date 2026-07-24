[CmdletBinding()]
param(
    [ValidateRange(10, 7200)]
    [int] $VisibleDurationSeconds = 1800,

    [ValidateRange(5, 1800)]
    [int] $HiddenDurationSeconds = 120,

    [ValidateRange(2, 60)]
    [int] $SampleIntervalSeconds = 10,

    [switch] $AllowShortRun,

    [switch] $RequireResourceReduction
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

if (
    -not $AllowShortRun -and
    ($VisibleDurationSeconds -lt 1800 -or $HiddenDurationSeconds -lt 60)
) {
    throw (
        "M2 acceptance requires at least 1800 visible seconds and 60 hidden seconds. " +
        "Use -AllowShortRun only for script development."
    )
}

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
        throw "Local Live2D performance prerequisites are missing. See docs/live2d-local-development.md."
    }
}

$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m2-performance"
$standardOutputPath = Join-Path $verificationRoot "godot-stdout.log"
$standardErrorPath = Join-Path $verificationRoot "godot-stderr.log"
$metricsPath = Join-Path $verificationRoot "metrics.csv"
$summaryPath = Join-Path $verificationRoot "summary.json"
$reportPath = Join-Path $verificationRoot "report.md"
New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null

foreach ($outputFile in @(
    $standardOutputPath,
    $standardErrorPath,
    $metricsPath,
    $summaryPath,
    $reportPath
)) {
    if (Test-Path -LiteralPath $outputFile -PathType Leaf) {
        Remove-Item -LiteralPath $outputFile -Force
    }
}

function Get-GpuProcessMetrics {
    param(
        [Parameter(Mandatory)]
        [int] $ProcessId
    )

    $nameFragment = "pid_${ProcessId}_"
    try {
        $engines = @(
            Get-CimInstance `
                -ClassName Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine `
                -ErrorAction Stop |
                Where-Object { $_.Name -like "*$nameFragment*" }
        )
        $engineValues = @(
            $engines |
                ForEach-Object { [double] $_.UtilizationPercentage }
        )
        $gpuMaximum = if ($engineValues.Count -gt 0) {
            [double] ($engineValues | Measure-Object -Maximum).Maximum
        }
        else {
            0d
        }
        $gpuSum = if ($engineValues.Count -gt 0) {
            [double] ($engineValues | Measure-Object -Sum).Sum
        }
        else {
            0d
        }

        $memoryRows = @(
            Get-CimInstance `
                -ClassName Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory `
                -ErrorAction Stop |
                Where-Object { $_.Name -like "*$nameFragment*" }
        )
        $dedicatedBytes = if ($memoryRows.Count -gt 0) {
            [double] (
                $memoryRows |
                    Measure-Object -Property DedicatedUsage -Sum
            ).Sum
        }
        else {
            0d
        }
        $sharedBytes = if ($memoryRows.Count -gt 0) {
            [double] (
                $memoryRows |
                    Measure-Object -Property SharedUsage -Sum
            ).Sum
        }
        else {
            0d
        }

        return [pscustomobject]@{
            MaximumEnginePercent = $gpuMaximum
            SumEnginePercent = $gpuSum
            DedicatedMemoryMb = [Math]::Round($dedicatedBytes / 1MB, 3)
            SharedMemoryMb = [Math]::Round($sharedBytes / 1MB, 3)
            Available = $true
        }
    }
    catch {
        return [pscustomobject]@{
            MaximumEnginePercent = $null
            SumEnginePercent = $null
            DedicatedMemoryMb = $null
            SharedMemoryMb = $null
            Available = $false
        }
    }
}

function Get-PropertyStatistics {
    param(
        [Parameter(Mandatory)]
        [object[]] $InputSamples,

        [Parameter(Mandatory)]
        [string] $PropertyName
    )

    $values = @(
        $InputSamples |
            ForEach-Object { $_.$PropertyName } |
            Where-Object { $null -ne $_ } |
            ForEach-Object { [double] $_ } |
            Where-Object { [double]::IsFinite($_) }
    )
    if ($values.Count -eq 0) {
        return $null
    }

    $sorted = @($values | Sort-Object)
    $percentileIndex = [Math]::Min(
        $sorted.Count - 1,
        [Math]::Max(0, [Math]::Ceiling($sorted.Count * 0.95) - 1))
    $measurement = $values | Measure-Object -Average -Minimum -Maximum
    return [pscustomobject]@{
        Count = $values.Count
        Average = [Math]::Round([double] $measurement.Average, 4)
        Minimum = [Math]::Round([double] $measurement.Minimum, 4)
        Maximum = [Math]::Round([double] $measurement.Maximum, 4)
        P95 = [Math]::Round([double] $sorted[$percentileIndex], 4)
    }
}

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

$visibleMarker = "DesktopPet M2 performance visible phase started."
$hiddenMarker = "DesktopPet M2 performance hidden phase started."
$restoredMarker = "DesktopPet M2 performance window restored."
$completionMarker = "DesktopPet M2 performance probe completed."
$process = $null
$samples = [Collections.Generic.List[object]]::new()
$testStartedAt = [DateTimeOffset]::Now

try {
    $process = Start-Process `
        -FilePath $godotPath `
        -ArgumentList @(
            "--path",
            $repositoryRoot,
            "--",
            "--m2-performance-visible-seconds=$VisibleDurationSeconds",
            "--m2-performance-hidden-seconds=$HiddenDurationSeconds"
        ) `
        -RedirectStandardOutput $standardOutputPath `
        -RedirectStandardError $standardErrorPath `
        -PassThru

    $startupDeadline = [DateTimeOffset]::Now.AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 250
        if ($process.HasExited) {
            throw "Godot exited before the performance probe started."
        }

        $startupOutput = Get-CurrentOutputText
    } while (
        -not $startupOutput.Contains($visibleMarker, [StringComparison]::Ordinal) -and
        [DateTimeOffset]::Now -lt $startupDeadline
    )

    if (-not $startupOutput.Contains($visibleMarker, [StringComparison]::Ordinal)) {
        throw "Godot did not print the visible performance marker within 45 seconds."
    }

    $samplingStartedAt = [DateTimeOffset]::Now
    $logicalProcessorCount = [Environment]::ProcessorCount
    $previousCpuSeconds = $process.TotalProcessorTime.TotalSeconds
    $previousSampleAt = $samplingStartedAt
    $sampleNumber = 0

    while (-not $process.HasExited) {
        Start-Sleep -Seconds $SampleIntervalSeconds
        if ($process.HasExited) {
            break
        }

        $process.Refresh()
        $sampledAt = [DateTimeOffset]::Now
        $elapsedSeconds = ($sampledAt - $samplingStartedAt).TotalSeconds
        $cpuSeconds = $process.TotalProcessorTime.TotalSeconds
        $wallSeconds = ($sampledAt - $previousSampleAt).TotalSeconds
        $cpuPercent = if ($wallSeconds -gt 0d) {
            (($cpuSeconds - $previousCpuSeconds) / $wallSeconds) *
                100d / $logicalProcessorCount
        }
        else {
            $null
        }

        $outputText = Get-CurrentOutputText
        $phase = if (
            $outputText.Contains($restoredMarker, [StringComparison]::Ordinal)
        ) {
            "Restored"
        }
        elseif (
            $outputText.Contains($hiddenMarker, [StringComparison]::Ordinal)
        ) {
            "Hidden"
        }
        else {
            "Visible"
        }

        $gpu = Get-GpuProcessMetrics -ProcessId $process.Id
        $sampleNumber++
        $sample = [pscustomobject]@{
            Sample = $sampleNumber
            Timestamp = $sampledAt.ToString("O")
            ElapsedSeconds = [Math]::Round($elapsedSeconds, 3)
            Phase = $phase
            CpuPercent = if ($null -eq $cpuPercent) {
                $null
            }
            else {
                [Math]::Round($cpuPercent, 4)
            }
            WorkingSetMb = [Math]::Round($process.WorkingSet64 / 1MB, 3)
            PrivateMemoryMb = [Math]::Round($process.PrivateMemorySize64 / 1MB, 3)
            GpuMaximumEnginePercent = $gpu.MaximumEnginePercent
            GpuSumEnginePercent = $gpu.SumEnginePercent
            GpuDedicatedMemoryMb = $gpu.DedicatedMemoryMb
            GpuSharedMemoryMb = $gpu.SharedMemoryMb
            GpuCountersAvailable = $gpu.Available
        }
        $samples.Add($sample)
        $sample |
            Export-Csv `
                -LiteralPath $metricsPath `
                -NoTypeInformation `
                -Append `
                -Encoding utf8

        Write-Host (
            (
                "M2 sample {0}: phase={1}, elapsed={2:0}s, CPU={3:0.####}%, " +
                "GPU={4:0.####}%, private={5:0.###} MB"
            ) -f
                $sampleNumber,
                $phase,
                $elapsedSeconds,
                $sample.CpuPercent,
                $sample.GpuMaximumEnginePercent,
                $sample.PrivateMemoryMb
        )

        $previousCpuSeconds = $cpuSeconds
        $previousSampleAt = $sampledAt
    }

    $process.WaitForExit()
    $exitCode = $process.ExitCode
    $testEndedAt = [DateTimeOffset]::Now
    $outputText = Get-CurrentOutputText
    if ($exitCode -ne 0) {
        throw "Godot performance probe exited with code $exitCode."
    }

    foreach ($failurePattern in @(
        "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):",
        "(?i)ObjectDB instances leaked",
        "(?i)RID allocations? (?:were )?unfreed",
        "(?i)leaked instance",
        "(?i)diagnostic failed"
    )) {
        if ($outputText -match $failurePattern) {
            throw "Godot performance probe reported an error or resource leak."
        }
    }

    foreach ($requiredMarker in @(
        $visibleMarker,
        $hiddenMarker,
        $restoredMarker,
        $completionMarker,
        "DesktopPet M2 Live2D processing paused.",
        "DesktopPet M2 Live2D processing resumed."
    )) {
        if (-not $outputText.Contains($requiredMarker, [StringComparison]::Ordinal)) {
            throw "Godot performance output is missing marker '$requiredMarker'."
        }
    }

    $visibleSamples = @($samples | Where-Object Phase -eq "Visible")
    $hiddenSamples = @($samples | Where-Object Phase -eq "Hidden")
    $minimumVisibleSamples = [Math]::Max(
        2,
        [Math]::Floor(
            ($VisibleDurationSeconds / $SampleIntervalSeconds) * 0.5))
    $minimumHiddenSamples = [Math]::Max(
        1,
        [Math]::Floor(
            ($HiddenDurationSeconds / $SampleIntervalSeconds) * 0.5))
    if (
        $visibleSamples.Count -lt $minimumVisibleSamples -or
        $hiddenSamples.Count -lt $minimumHiddenSamples
    ) {
        throw (
            "Insufficient performance samples. visible=$($visibleSamples.Count), " +
            "hidden=$($hiddenSamples.Count)."
        )
    }

    $visibleCpu = Get-PropertyStatistics $visibleSamples "CpuPercent"
    $hiddenCpu = Get-PropertyStatistics $hiddenSamples "CpuPercent"
    $visibleGpu = Get-PropertyStatistics `
        $visibleSamples `
        "GpuMaximumEnginePercent"
    $hiddenGpu = Get-PropertyStatistics `
        $hiddenSamples `
        "GpuMaximumEnginePercent"
    $visibleWorkingSet = Get-PropertyStatistics $visibleSamples "WorkingSetMb"
    $hiddenWorkingSet = Get-PropertyStatistics $hiddenSamples "WorkingSetMb"
    $visiblePrivate = Get-PropertyStatistics $visibleSamples "PrivateMemoryMb"
    $hiddenPrivate = Get-PropertyStatistics $hiddenSamples "PrivateMemoryMb"
    $visibleDedicatedGpu = Get-PropertyStatistics `
        $visibleSamples `
        "GpuDedicatedMemoryMb"
    $hiddenDedicatedGpu = Get-PropertyStatistics `
        $hiddenSamples `
        "GpuDedicatedMemoryMb"

    $firstVisiblePrivateMb = [double] $visibleSamples[0].PrivateMemoryMb
    $lastVisiblePrivateMb =
        [double] $visibleSamples[$visibleSamples.Count - 1].PrivateMemoryMb
    $privateGrowthMb = [Math]::Round(
        $lastVisiblePrivateMb - $firstVisiblePrivateMb,
        3)
    $memoryStable = $privateGrowthMb -le 64d

    $cpuReductionPercent = if ($visibleCpu.Average -gt 0d) {
        [Math]::Round(
            (($visibleCpu.Average - $hiddenCpu.Average) /
                $visibleCpu.Average) * 100d,
            2)
    }
    else {
        0d
    }
    $gpuReductionPercent = if ($visibleGpu.Average -gt 0d) {
        [Math]::Round(
            (($visibleGpu.Average - $hiddenGpu.Average) /
                $visibleGpu.Average) * 100d,
            2)
    }
    else {
        0d
    }
    $hiddenCpuReduced =
        $hiddenCpu.Average -le ($visibleCpu.Average * 0.8d) -or
        ($visibleCpu.Average - $hiddenCpu.Average) -ge 0.1d
    $hiddenGpuReduced =
        $hiddenGpu.Average -le ($visibleGpu.Average * 0.8d) -or
        ($visibleGpu.Average - $hiddenGpu.Average) -ge 0.2d
    $acceptancePassed = if ($AllowShortRun -and -not $RequireResourceReduction) {
        $memoryStable
    }
    else {
        $memoryStable -and $hiddenCpuReduced -and $hiddenGpuReduced
    }

    $operatingSystem = Get-CimInstance Win32_OperatingSystem
    $videoControllers = @(
        Get-CimInstance Win32_VideoController |
            Select-Object Name, DriverVersion
    )
    $summary = [ordered]@{
        SchemaVersion = 1
        StartedAt = $testStartedAt.ToString("O")
        EndedAt = $testEndedAt.ToString("O")
        VisibleDurationSeconds = $VisibleDurationSeconds
        HiddenDurationSeconds = $HiddenDurationSeconds
        SampleIntervalSeconds = $SampleIntervalSeconds
        TotalSamples = $samples.Count
        VisibleSamples = $visibleSamples.Count
        HiddenSamples = $hiddenSamples.Count
        Windows = [ordered]@{
            Caption = $operatingSystem.Caption
            Version = $operatingSystem.Version
            BuildNumber = $operatingSystem.BuildNumber
        }
        Gpu = $videoControllers
        Visible = [ordered]@{
            CpuPercent = $visibleCpu
            GpuMaximumEnginePercent = $visibleGpu
            WorkingSetMb = $visibleWorkingSet
            PrivateMemoryMb = $visiblePrivate
            GpuDedicatedMemoryMb = $visibleDedicatedGpu
        }
        Hidden = [ordered]@{
            CpuPercent = $hiddenCpu
            GpuMaximumEnginePercent = $hiddenGpu
            WorkingSetMb = $hiddenWorkingSet
            PrivateMemoryMb = $hiddenPrivate
            GpuDedicatedMemoryMb = $hiddenDedicatedGpu
        }
        Comparison = [ordered]@{
            CpuReductionPercent = $cpuReductionPercent
            GpuReductionPercent = $gpuReductionPercent
            VisiblePrivateMemoryGrowthMb = $privateGrowthMb
            HiddenCpuReduced = $hiddenCpuReduced
            HiddenGpuReduced = $hiddenGpuReduced
            MemoryStable = $memoryStable
        }
        Result = [ordered]@{
            AcceptanceDuration = -not $AllowShortRun
            ResourceReductionRequired = (
                -not $AllowShortRun -or $RequireResourceReduction
            )
            ProcessExitedCleanly = $true
            ErrorOrLeakMarkers = 0
            Passed = $acceptancePassed
        }
    }
    $summary |
        ConvertTo-Json -Depth 8 |
        Set-Content -LiteralPath $summaryPath -Encoding utf8

    @(
        "# M2 Live2D stability and performance report"
        ""
        "- Visible duration: $VisibleDurationSeconds seconds"
        "- Hidden duration: $HiddenDurationSeconds seconds"
        "- Samples: $($samples.Count) ($($visibleSamples.Count) visible, $($hiddenSamples.Count) hidden)"
        "- Visible CPU average: $($visibleCpu.Average)%"
        "- Hidden CPU average: $($hiddenCpu.Average)%"
        "- CPU reduction: $cpuReductionPercent%"
        "- Visible GPU maximum-engine average: $($visibleGpu.Average)%"
        "- Hidden GPU maximum-engine average: $($hiddenGpu.Average)%"
        "- GPU reduction: $gpuReductionPercent%"
        "- Visible working set average: $($visibleWorkingSet.Average) MB"
        "- Visible private memory average: $($visiblePrivate.Average) MB"
        "- Visible private memory growth: $privateGrowthMb MB"
        "- Clean process exit: yes"
        "- ERROR/ObjectDB/RID leak markers: 0"
        "- Automated result: $($summary.Result.Passed)"
    ) | Set-Content -LiteralPath $reportPath -Encoding utf8

    if (-not $acceptancePassed) {
        throw (
            "Performance acceptance failed. " +
            "memoryStable=$memoryStable, hiddenCpuReduced=$hiddenCpuReduced, " +
            "hiddenGpuReduced=$hiddenGpuReduced. See $summaryPath."
        )
    }

    Write-Host "M2 Live2D stability and performance verification passed."
    Write-Host "Metrics: $metricsPath"
    Write-Host "Summary: $summaryPath"
    Write-Host "Report: $reportPath"
}
finally {
    if ($null -ne $process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    }
}
