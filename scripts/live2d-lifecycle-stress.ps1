[CmdletBinding()]
param(
    [ValidateRange(1, 20)]
    [int] $Cycles = 10
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$dotnetPath = $environmentInfo.DotNetPath
$godotPath = $environmentInfo.GodotPath
$projectPath = Join-Path $repositoryRoot "DesktopPet.csproj"
$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m2-lifecycle"
$outputPath = Join-Path $verificationRoot "godot-output.log"

foreach ($requiredFile in @(
    (Join-Path $repositoryRoot "appsettings.Local.json"),
    (Join-Path $repositoryRoot "addons\gd_cubism\gd_cubism.gdextension")
)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Local Live2D lifecycle prerequisites are missing. See docs/live2d-local-development.md."
    }
}

New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null

$buildOutput = @(
    & $dotnetPath build $projectPath `
        --configuration Debug `
        --no-restore `
        --disable-build-servers 2>&1
)
$buildExitCode = $LASTEXITCODE
$buildOutput | ForEach-Object { Write-Host $_ }
if ($buildExitCode -ne 0) {
    throw "Local Live2D diagnostic build failed with exit code $buildExitCode."
}

$output = @(
    & $godotPath `
        --path $repositoryRoot `
        -- `
        "--m2-lifecycle-cycles=$Cycles" 2>&1
)
$exitCode = $LASTEXITCODE
$output | Set-Content -LiteralPath $outputPath -Encoding utf8
$output | ForEach-Object { Write-Host $_ }
$outputText = $output | Out-String

if ($exitCode -ne 0) {
    throw "Godot lifecycle stress exited with code $exitCode."
}

foreach ($failurePattern in @(
    "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):",
    "(?i)ObjectDB instances leaked",
    "(?i)RID allocations? (?:were )?unfreed",
    "(?i)leaked instance",
    "(?i)diagnostic failed"
)) {
    if ($outputText -match $failurePattern) {
        throw "Godot lifecycle stress reported an error or resource leak."
    }
}

$reloadCount = [regex]::Matches(
    $outputText,
    "DesktopPet M2 lifecycle reload completed\. Cycle:").Count
$visibilityCount = [regex]::Matches(
    $outputText,
    "DesktopPet M2 visibility cycle completed\. Cycle:").Count
$pauseCount = [regex]::Matches(
    $outputText,
    "DesktopPet M2 Live2D processing paused\.").Count
$resumeCount = [regex]::Matches(
    $outputText,
    "DesktopPet M2 Live2D processing resumed\.").Count

if (
    $reloadCount -ne $Cycles -or
    $visibilityCount -ne $Cycles -or
    $pauseCount -ne $Cycles -or
    $resumeCount -ne $Cycles
) {
    throw (
        "Lifecycle marker count mismatch. " +
        "reload=$reloadCount, visibility=$visibilityCount, " +
        "pause=$pauseCount, resume=$resumeCount, expected=$Cycles."
    )
}

$requiredCompletion = (
    "DesktopPet M2 lifecycle probe completed. " +
    "Reload cycles: $Cycles; visibility cycles: $Cycles."
)
if (-not $outputText.Contains($requiredCompletion, [StringComparison]::Ordinal)) {
    throw "Godot lifecycle stress did not print the completion marker."
}

Write-Host (
    (
        "Local Live2D lifecycle stress passed: {0} reload/unload cycles and " +
        "{0} hide/show cycles; no ERROR, ObjectDB, or RID leak marker."
    ) -f $Cycles
)
Write-Host "Diagnostic output: $outputPath"
