[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$dotnetPath = $environmentInfo.DotNetPath
$godotPath = $environmentInfo.GodotPath
$projectPath = Join-Path $repositoryRoot "DesktopPet.csproj"
$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m5-provider"
$outputPath = Join-Path $verificationRoot "godot-output.log"

$buildOutput = @(
    & $dotnetPath build $projectPath `
        --configuration Debug `
        --no-restore `
        --disable-build-servers 2>&1
)
if ($LASTEXITCODE -ne 0) {
    $buildOutput | ForEach-Object { Write-Host $_ }
    throw "The M5 provider smoke Debug build failed."
}

New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null
$output = @(
    & $godotPath `
        --headless `
        --path $repositoryRoot `
        --quit-after 600 `
        -- `
        "--m5-provider-smoke" 2>&1
)
$exitCode = $LASTEXITCODE
$output | Set-Content -LiteralPath $outputPath -Encoding utf8
$output | ForEach-Object { Write-Host $_ }
$outputText = $output | Out-String

if ($exitCode -ne 0) {
    throw "The M5 provider smoke exited with code $exitCode."
}

foreach ($requiredMarker in @(
    "DesktopPet M5 provider settings interface loaded.",
    "DesktopPet M5 provider smoke default Mock routing passed.",
    "DesktopPet M5 provider smoke settings interface passed.",
    "DesktopPet M5 provider smoke diagnostics passed."
)) {
    if (-not $outputText.Contains($requiredMarker, [StringComparison]::Ordinal)) {
        throw "The M5 provider smoke output did not contain '$requiredMarker'."
    }
}

foreach ($failurePattern in @(
    "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):",
    "(?i)ObjectDB instances leaked",
    "(?i)RID allocations? (?:were )?unfreed",
    "(?i)leaked instance"
)) {
    if ($outputText -match $failurePattern) {
        throw "The M5 provider smoke reported an error or resource leak."
    }
}

if ($outputText.Contains(
    "M5 offline diagnostic request.",
    [StringComparison]::Ordinal
)) {
    throw "The M5 provider smoke output exposed complete chat content."
}

Write-Host "M5 offline provider smoke completed. Output: $outputPath"
