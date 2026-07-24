[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet(100, 125, 150)]
    [int] $ExpectedScalePercent,

    [ValidateRange(5, 60)]
    [int] $ObservationSeconds = 15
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
        throw "Local Live2D DPI prerequisites are missing. See docs/live2d-local-development.md."
    }
}

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class DesktopPetDpiProbe
{
    public delegate bool MonitorEnumProc(
        IntPtr monitor,
        IntPtr deviceContext,
        IntPtr monitorRect,
        IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public sealed class MonitorDpi
    {
        public long Handle { get; init; }
        public uint DpiX { get; init; }
        public uint DpiY { get; init; }
        public double ScalePercent { get; init; }
    }

    public sealed class WindowMetrics
    {
        public uint Dpi { get; init; }
        public Rect Bounds { get; init; }
    }

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(
        IntPtr deviceContext,
        IntPtr clipRect,
        MonitorEnumProc callback,
        IntPtr data);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(
        IntPtr monitor,
        int dpiType,
        out uint dpiX,
        out uint dpiY);

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(
        IntPtr dpiContext);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr window, out Rect rect);

    public static WindowMetrics ReadWindow(IntPtr window)
    {
        var previousContext = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try
        {
            var dpi = GetDpiForWindow(window);
            if (!GetWindowRect(window, out var bounds))
            {
                throw new InvalidOperationException(
                    "Windows did not return the DesktopPet window rectangle.");
            }

            return new WindowMetrics
            {
                Dpi = dpi,
                Bounds = bounds,
            };
        }
        finally
        {
            if (previousContext != IntPtr.Zero)
            {
                SetThreadDpiAwarenessContext(previousContext);
            }
        }
    }

    public static MonitorDpi[] ReadMonitors()
    {
        var monitors = new List<MonitorDpi>();
        var previousContext = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try
        {
            EnumDisplayMonitors(
                IntPtr.Zero,
                IntPtr.Zero,
                (monitor, _, _, _) =>
                {
                    var result = GetDpiForMonitor(
                        monitor,
                        0,
                        out var dpiX,
                        out var dpiY);
                    if (result == 0)
                    {
                        monitors.Add(
                            new MonitorDpi
                            {
                                Handle = monitor.ToInt64(),
                                DpiX = dpiX,
                                DpiY = dpiY,
                                ScalePercent = dpiX * 100.0 / 96.0,
                            });
                    }

                    return true;
                },
                IntPtr.Zero);
        }
        finally
        {
            if (previousContext != IntPtr.Zero)
            {
                SetThreadDpiAwarenessContext(previousContext);
            }
        }

        return monitors.ToArray();
    }
}
'@

$monitors = @([DesktopPetDpiProbe]::ReadMonitors())
$matchingMonitor = $monitors | Where-Object {
    [Math]::Abs($_.ScalePercent - $ExpectedScalePercent) -lt 0.5d
} | Select-Object -First 1
if ($null -eq $matchingMonitor) {
    $actualScales = (
        $monitors |
            ForEach-Object { "$([Math]::Round($_.ScalePercent, 1))%" }
    ) -join ", "
    throw (
        "No active monitor currently uses the expected $ExpectedScalePercent% " +
        "scale. Active scales: $actualScales."
    )
}

$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m2-dpi"
$outputPath = Join-Path $verificationRoot "scale-$ExpectedScalePercent-output.log"
$errorPath = Join-Path $verificationRoot "scale-$ExpectedScalePercent-error.log"
$reportPath = Join-Path $verificationRoot "scale-$ExpectedScalePercent.json"
New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null

$process = $null
try {
    $process = Start-Process `
        -FilePath $godotPath `
        -ArgumentList @(
            "--path",
            $repositoryRoot,
            "--quit-after",
            ($ObservationSeconds * 60)
        ) `
        -RedirectStandardOutput $outputPath `
        -RedirectStandardError $errorPath `
        -PassThru

    $windowDeadline = [DateTimeOffset]::Now.AddSeconds(20)
    $windowHandle = [IntPtr]::Zero
    do {
        Start-Sleep -Milliseconds 250
        if ($process.HasExited) {
            throw "Godot exited before its DPI-aware window could be inspected."
        }

        $process.Refresh()
        $windowHandle = [IntPtr] $process.MainWindowHandle
    } while (
        $windowHandle -eq [IntPtr]::Zero -and
        [DateTimeOffset]::Now -lt $windowDeadline
    )

    if ($windowHandle -eq [IntPtr]::Zero) {
        throw "DesktopPet did not expose a main window handle within 20 seconds."
    }

    $windowMetrics = [DesktopPetDpiProbe]::ReadWindow($windowHandle)
    $windowDpi = $windowMetrics.Dpi
    $windowScalePercent = $windowDpi * 100d / 96d
    $windowRect = $windowMetrics.Bounds

    $windowWidth = $windowRect.Right - $windowRect.Left
    $windowHeight = $windowRect.Bottom - $windowRect.Top
    if ([Math]::Abs($windowScalePercent - $ExpectedScalePercent) -ge 0.5d) {
        throw (
            "DesktopPet window DPI is $([Math]::Round($windowScalePercent, 1))%, " +
            "not the expected $ExpectedScalePercent%."
        )
    }

    $null = $process.WaitForExit(($ObservationSeconds + 20) * 1000)
    if (-not $process.HasExited) {
        throw "DesktopPet did not exit after the bounded DPI observation."
    }

    $process.WaitForExit()
    $outputText = (
        (Get-Content -Raw -LiteralPath $outputPath) +
        "`n" +
        (Get-Content -Raw -LiteralPath $errorPath)
    )
    if ($process.ExitCode -ne 0) {
        throw "DesktopPet DPI observation exited with code $($process.ExitCode)."
    }

    foreach ($failurePattern in @(
        "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):",
        "(?i)ObjectDB instances leaked",
        "(?i)RID allocations? (?:were )?unfreed",
        "(?i)leaked instance"
    )) {
        if ($outputText -match $failurePattern) {
            throw "DesktopPet DPI observation reported an error or resource leak."
        }
    }

    foreach ($requiredMarker in @(
        "DesktopPet M2 Live2D visual loaded.",
        "DesktopPet M2 Windows visual region updated.",
        "CubismFramework::Dispose() is complete."
    )) {
        if (-not $outputText.Contains($requiredMarker, [StringComparison]::Ordinal)) {
            throw "DesktopPet DPI observation is missing marker '$requiredMarker'."
        }
    }

    $operatingSystem = Get-CimInstance Win32_OperatingSystem
    $report = [ordered]@{
        SchemaVersion = 1
        RecordedAt = [DateTimeOffset]::Now.ToString("O")
        ExpectedScalePercent = $ExpectedScalePercent
        WindowDpi = $windowDpi
        WindowScalePercent = [Math]::Round($windowScalePercent, 1)
        WindowRect = [ordered]@{
            X = $windowRect.Left
            Y = $windowRect.Top
            Width = $windowWidth
            Height = $windowHeight
        }
        ActiveMonitors = @(
            $monitors |
                ForEach-Object {
                    [ordered]@{
                        DpiX = $_.DpiX
                        DpiY = $_.DpiY
                        ScalePercent = [Math]::Round($_.ScalePercent, 1)
                    }
                }
        )
        Windows = [ordered]@{
            Caption = $operatingSystem.Caption
            Version = $operatingSystem.Version
            BuildNumber = $operatingSystem.BuildNumber
        }
        AutomatedChecksPassed = $true
        VisualConfirmationRequired = $true
    }
    $report |
        ConvertTo-Json -Depth 6 |
        Set-Content -LiteralPath $reportPath -Encoding utf8

    Write-Host (
        "DPI automated check passed at {0}%: window DPI={1}, size={2}x{3}px." -f
        $ExpectedScalePercent,
        $windowDpi,
        $windowWidth,
        $windowHeight
    )
    Write-Host "Confirm visually that the full model remained clear and unclipped."
    Write-Host "Report: $reportPath"
}
finally {
    if ($null -ne $process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    }
}
