[CmdletBinding()]
param(
    [ValidateRange(1, 20)]
    [int] $Cycles = 4
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$dotnetPath = $environmentInfo.DotNetPath
$godotPath = $environmentInfo.GodotPath
$projectPath = Join-Path $repositoryRoot "DesktopPet.csproj"
$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m2-mouth"
$outputPath = Join-Path $verificationRoot "godot-output.log"

foreach ($requiredFile in @(
    (Join-Path $repositoryRoot "appsettings.Local.json"),
    (Join-Path $repositoryRoot "addons\gd_cubism\gd_cubism.gdextension")
)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Local Live2D mouth-smoke prerequisites are missing."
    }
}

$buildOutput = @(
    & $dotnetPath build $projectPath `
        --configuration Debug `
        --no-restore `
        --disable-build-servers 2>&1
)
if ($LASTEXITCODE -ne 0) {
    $buildOutput | ForEach-Object { Write-Host $_ }
    throw "The Debug build failed before the mouth probe."
}

New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null
$output = @(
    & $godotPath `
        --path $repositoryRoot `
        -- `
        "--m2-mouth-cycles=$Cycles" 2>&1
)
$exitCode = $LASTEXITCODE
$output | Set-Content -LiteralPath $outputPath -Encoding utf8
$output | ForEach-Object { Write-Host $_ }
$outputText = $output | Out-String

if ($exitCode -ne 0) {
    throw "The Live2D mouth probe failed with exit code $exitCode."
}
foreach ($requiredMarker in @(
    "DesktopPet M2 mouth probe started. Cycles: $Cycles.",
    "DesktopPet M2 mouth probe released the mouth parameter.",
    "DesktopPet M2 mouth probe completed. Cycles: $Cycles.",
    "CubismFramework::Dispose() is complete."
)) {
    if (-not $outputText.Contains($requiredMarker, [StringComparison]::Ordinal)) {
        throw "The mouth probe output did not contain '$requiredMarker'."
    }
}
if (
    $outputText -match "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):" -or
    $outputText -match "(?i)(ObjectDB instances leaked|RID allocations?|leaked instance)"
) {
    throw "The mouth probe reported an error or leak marker."
}

Write-Host "Visible Live2D mouth parameter smoke completed."
