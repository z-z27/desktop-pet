[CmdletBinding()]
param(
    [switch] $SkipBuildSolutions
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$godotPath = $environmentInfo.GodotPath

function Invoke-GodotChecked {
    param(
        [Parameter(Mandatory)]
        [string[]] $Arguments,

        [string] $RequiredText
    )

    $output = @(& $godotPath @Arguments 2>&1)
    $exitCode = $LASTEXITCODE
    $output | ForEach-Object { Write-Host $_ }
    $outputText = ($output | Out-String)

    if ($exitCode -ne 0) {
        throw "Godot failed with exit code $exitCode."
    }

    if ($outputText -match "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):") {
        throw "Godot reported an error even though its process exit code was zero."
    }

    if (
        -not [string]::IsNullOrWhiteSpace($RequiredText) -and
        -not $outputText.Contains($RequiredText, [StringComparison]::Ordinal)
    ) {
        throw "Godot output did not contain the required marker '$RequiredText'."
    }
}

if (-not $SkipBuildSolutions) {
    Invoke-GodotChecked -Arguments @(
        "--headless",
        "--path",
        $repositoryRoot,
        "--build-solutions",
        "--quit-after",
        "600"
    )
}

Invoke-GodotChecked -Arguments @(
    "--headless",
    "--path",
    $repositoryRoot,
    "--quit-after",
    "2"
) -RequiredText "DesktopPet M1 transparent shell loaded."

Write-Host "Godot smoke validation completed."
