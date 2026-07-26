[CmdletBinding()]
param(
    [ValidateRange(5, 30)]
    [int] $DurationSeconds = 10
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$dotnetPath = $environmentInfo.DotNetPath
$godotPath = $environmentInfo.GodotPath
$projectPath = Join-Path $repositoryRoot "DesktopPet.csproj"
$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m3-behavior"
$outputPath = Join-Path $verificationRoot "godot-output.log"
$quitAfterFrames = $DurationSeconds * 60

$buildOutput = @(
    & $dotnetPath build $projectPath `
        --configuration Debug `
        --no-restore `
        --disable-build-servers 2>&1
)
if ($LASTEXITCODE -ne 0) {
    $buildOutput | ForEach-Object { Write-Host $_ }
    throw "The M3 behavior smoke Debug build failed."
}

New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null
$output = @(
    & $godotPath `
        --headless `
        --fixed-fps 60 `
        --path $repositoryRoot `
        --quit-after $quitAfterFrames `
        -- `
        "--m3-fast-behavior" 2>&1
)
$exitCode = $LASTEXITCODE
$output | Set-Content -LiteralPath $outputPath -Encoding utf8
$output | ForEach-Object { Write-Host $_ }
$outputText = $output | Out-String

if ($exitCode -ne 0) {
    throw "The M3 behavior smoke exited with code $exitCode."
}

foreach ($requiredMarker in @(
    "DesktopPet M3 fast behavior diagnostics enabled.",
    "DesktopPet M3 local behavior service loaded.",
    "DesktopPet M3 behavior started.",
    "DesktopPet M3 behavior completed."
)) {
    if (-not $outputText.Contains($requiredMarker, [StringComparison]::Ordinal)) {
        throw "The M3 behavior smoke output did not contain '$requiredMarker'."
    }
}

if (
    $outputText -match
        "Behavior: Walk(?:Left|Right); source: RandomIdle\."
) {
    throw "The M3 behavior smoke observed forbidden RandomIdle locomotion."
}

foreach ($failurePattern in @(
    "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):",
    "(?i)ObjectDB instances leaked",
    "(?i)RID allocations? (?:were )?unfreed",
    "(?i)leaked instance"
)) {
    if ($outputText -match $failurePattern) {
        throw "The M3 behavior smoke reported an error or resource leak."
    }
}

Write-Host (
    "M3 low-frequency behavior smoke completed. " +
    "Output: $outputPath"
)
