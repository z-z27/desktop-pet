[CmdletBinding()]
param(
    [string] $OutputDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $repositoryRoot "artifacts\export\windows"
}

$repositoryPrefix = [IO.Path]::GetFullPath($repositoryRoot).TrimEnd("\") + "\"
$resolvedOutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if (
    -not $resolvedOutputDirectory.StartsWith(
        $repositoryPrefix,
        [StringComparison]::OrdinalIgnoreCase)
) {
    throw "The export directory must stay inside the repository: $resolvedOutputDirectory"
}

$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$godotPath = $environmentInfo.GodotPath

& (Join-Path $PSScriptRoot "restore.ps1")

if (Test-Path -LiteralPath $resolvedOutputDirectory) {
    Remove-Item -LiteralPath $resolvedOutputDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $resolvedOutputDirectory -Force | Out-Null

$outputExecutable = Join-Path $resolvedOutputDirectory "DesktopPet.exe"
$exportArguments = @(
    "--headless",
    "--path",
    $repositoryRoot,
    "--export-release",
    "Windows Desktop",
    $outputExecutable
)
$output = @(& $godotPath @exportArguments 2>&1)
$exitCode = $LASTEXITCODE
$output | ForEach-Object { Write-Host $_ }
$outputText = ($output | Out-String)

if ($exitCode -ne 0) {
    throw "Godot Windows export failed with exit code $exitCode."
}

if ($outputText -match "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):") {
    throw "Godot reported an error during Windows export."
}

if (-not (Test-Path -LiteralPath $outputExecutable -PathType Leaf)) {
    throw "Godot did not create the expected executable: $outputExecutable"
}

Write-Host "Windows export completed: $outputExecutable"

