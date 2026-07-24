[CmdletBinding()]
param(
    [switch] $SkipExport
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$artifactsDirectory = Join-Path $repositoryRoot "artifacts"
$exportDirectory = Join-Path $artifactsDirectory "export\windows"
$stagingDirectory = Join-Path $artifactsDirectory "package\DesktopPet"
$archivePath = Join-Path $artifactsDirectory "DesktopPet-win-x64-portable.zip"
$repositoryPrefix = [IO.Path]::GetFullPath($repositoryRoot).TrimEnd("\") + "\"

foreach ($path in @($exportDirectory, $stagingDirectory, $archivePath)) {
    $resolvedPath = [IO.Path]::GetFullPath($path)
    if (
        -not $resolvedPath.StartsWith(
            $repositoryPrefix,
            [StringComparison]::OrdinalIgnoreCase)
    ) {
        throw "Package paths must stay inside the repository: $resolvedPath"
    }
}

if (-not $SkipExport) {
    & (Join-Path $PSScriptRoot "export-windows.ps1") -OutputDirectory $exportDirectory
}

$exportExecutable = Join-Path $exportDirectory "DesktopPet.exe"
if (-not (Test-Path -LiteralPath $exportExecutable -PathType Leaf)) {
    throw "The Windows export is missing. Run export-windows.ps1 first."
}

if (Test-Path -LiteralPath $stagingDirectory) {
    Remove-Item -LiteralPath $stagingDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $stagingDirectory -Force | Out-Null

Copy-Item -Path (Join-Path $exportDirectory "*") -Destination $stagingDirectory -Recurse -Force

foreach ($documentName in @("README.md", "LICENSE", "THIRD_PARTY_NOTICES.md")) {
    $sourceDocument = Join-Path $repositoryRoot $documentName
    if (Test-Path -LiteralPath $sourceDocument -PathType Leaf) {
        Copy-Item -LiteralPath $sourceDocument -Destination $stagingDirectory -Force
    }
}

Copy-Item -LiteralPath (Join-Path $repositoryRoot "appsettings.json") -Destination $stagingDirectory -Force

$petSourceDirectory = Join-Path $repositoryRoot "assets\pets\default"
$petDestinationDirectory = Join-Path $stagingDirectory "assets\pets\default"
New-Item -ItemType Directory -Path $petDestinationDirectory -Force | Out-Null
Copy-Item -Path (Join-Path $petSourceDirectory "*") -Destination $petDestinationDirectory -Recurse -Force

$forbiddenPublicAssetPatterns = @(
    "*.moc3",
    "*.model3.json",
    "*.motion3.json",
    "*.exp3.json",
    "*.physics3.json",
    "*.pose3.json",
    "*.cmo3",
    "*.can3",
    "*.psd",
    "libgd_cubism*.dll",
    "Live2DCubismCore*"
)
$forbiddenPublicAssets = @(
    foreach ($pattern in $forbiddenPublicAssetPatterns) {
        Get-ChildItem -LiteralPath $stagingDirectory -Recurse -File -Filter $pattern
    }
)
if ($forbiddenPublicAssets.Count -gt 0) {
    $relativeAssets = $forbiddenPublicAssets |
        ForEach-Object {
            $_.FullName.Substring($stagingDirectory.Length + 1)
        }
    throw "The public Portable package contains forbidden local Live2D assets: $($relativeAssets -join ', ')"
}

Write-Host "Public Portable Live2D asset audit passed."

if (Test-Path -LiteralPath $archivePath) {
    Remove-Item -LiteralPath $archivePath -Force
}

Compress-Archive -Path (Join-Path $stagingDirectory "*") -DestinationPath $archivePath -CompressionLevel Optimal

if (-not (Test-Path -LiteralPath $archivePath -PathType Leaf)) {
    throw "Portable archive creation failed: $archivePath"
}

Write-Host "Portable package completed: $archivePath"
