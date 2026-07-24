[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$dotnetPath = $environmentInfo.DotNetPath
$godotPath = $environmentInfo.GodotPath
$projectPath = Join-Path $repositoryRoot "DesktopPet.csproj"
$localConfiguration = Join-Path $repositoryRoot "appsettings.Local.json"
$localExtension = Join-Path $repositoryRoot "addons\gd_cubism\gd_cubism.gdextension"

foreach ($requiredFile in @($localConfiguration, $localExtension)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Local Live2D smoke prerequisites are missing. See README.md for setup."
    }
}

function Invoke-GodotChecked {
    param(
        [Parameter(Mandatory)]
        [string[]] $Arguments,

        [string] $RequiredText
    )

    $output = @(& $godotPath @Arguments 2>&1)
    $exitCode = $LASTEXITCODE
    $output | ForEach-Object { Write-Host $_ }
    $outputText = $output | Out-String

    if ($exitCode -ne 0) {
        throw "Godot failed with exit code $exitCode."
    }

    if ($outputText -match "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):") {
        throw "Godot reported an error during local Live2D smoke."
    }

    if (-not $outputText.Contains($RequiredText, [StringComparison]::Ordinal)) {
        throw "Godot output did not contain the required marker '$RequiredText'."
    }
}

$buildOutput = @(
    & $dotnetPath build $projectPath `
        --configuration Debug `
        --no-restore `
        --disable-build-servers 2>&1
)
$buildExitCode = $LASTEXITCODE
$buildOutput | ForEach-Object { Write-Host $_ }
if ($buildExitCode -ne 0) {
    throw "Local Live2D C# build failed with exit code $buildExitCode."
}

Invoke-GodotChecked -Arguments @(
    "--headless",
    "--path",
    $repositoryRoot,
    "--quit-after",
    "2"
) -RequiredText "DesktopPet M2 manifest mappings active."

Invoke-GodotChecked -Arguments @(
    "--path",
    $repositoryRoot,
    "--quit-after",
    "180"
) -RequiredText "DesktopPet M2 Windows visual region updated."

Write-Host "Local Live2D headless build and visible render smoke completed."
