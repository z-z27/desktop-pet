[CmdletBinding()]
param(
    [string] $SourceDirectory = $env:GDCUBISM_SOURCE_DIR
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($SourceDirectory)) {
    throw "GDCUBISM_SOURCE_DIR is required and must point to the external pinned checkout."
}

$sourceRoot = [IO.Path]::GetFullPath($SourceDirectory)
if (-not (Test-Path -LiteralPath $sourceRoot -PathType Container)) {
    throw "GDCUBISM_SOURCE_DIR does not point to an existing directory."
}

$sourceBinDirectory = Join-Path $sourceRoot "demo\addons\gd_cubism\bin"
$sourceResourceDirectory = Join-Path $sourceRoot "demo\addons\gd_cubism\res"
$debugDll = Join-Path $sourceBinDirectory "libgd_cubism.windows.debug.x86_64.dll"
$releaseDll = Join-Path $sourceBinDirectory "libgd_cubism.windows.release.x86_64.dll"
$template = Join-Path $PSScriptRoot "templates\gd_cubism.local.template"

foreach ($requiredFile in @($debugDll, $releaseDll, $template)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "A required local Live2D staging input is missing: $(Split-Path -Leaf $requiredFile)"
    }
}
if (-not (Test-Path -LiteralPath $sourceResourceDirectory -PathType Container)) {
    throw "The GDCubism shader resource directory is missing."
}

$destinationRoot = Join-Path $repositoryRoot "addons\gd_cubism"
$repositoryPrefix = [IO.Path]::GetFullPath($repositoryRoot).TrimEnd("\") + "\"
$resolvedDestinationRoot = [IO.Path]::GetFullPath($destinationRoot)
if (-not $resolvedDestinationRoot.StartsWith(
    $repositoryPrefix,
    [StringComparison]::OrdinalIgnoreCase
)) {
    throw "The local GDExtension staging directory must remain inside the repository."
}

if (Test-Path -LiteralPath $resolvedDestinationRoot) {
    Remove-Item -LiteralPath $resolvedDestinationRoot -Recurse -Force
}

$legacyDestinationRoot = [IO.Path]::GetFullPath(
    (Join-Path $repositoryRoot "addons\local_gd_cubism")
)
if (
    $legacyDestinationRoot.StartsWith(
        $repositoryPrefix,
        [StringComparison]::OrdinalIgnoreCase
    ) -and
    (Test-Path -LiteralPath $legacyDestinationRoot)
) {
    Remove-Item -LiteralPath $legacyDestinationRoot -Recurse -Force
}

$destinationBinDirectory = Join-Path $resolvedDestinationRoot "bin"
New-Item -ItemType Directory -Path $destinationBinDirectory -Force | Out-Null
Copy-Item -LiteralPath $template -Destination (
    Join-Path $resolvedDestinationRoot "gd_cubism.gdextension"
)
Copy-Item -LiteralPath $debugDll -Destination $destinationBinDirectory
Copy-Item -LiteralPath $releaseDll -Destination $destinationBinDirectory
Copy-Item -LiteralPath $sourceResourceDirectory -Destination $resolvedDestinationRoot -Recurse

$stagedShaderDirectory = Join-Path $resolvedDestinationRoot "res\shader"
$stagedShaders = @(
    Get-ChildItem -LiteralPath $stagedShaderDirectory -File -Filter "*.gdshader"
)
if ($stagedShaders.Count -eq 0) {
    throw "No staged GDCubism shaders were found."
}

$shaderRefreshTime = [DateTime]::UtcNow
foreach ($shader in $stagedShaders) {
    $shader.LastWriteTimeUtc = $shaderRefreshTime
}
Write-Host (
    "Refreshed {0} staged shader timestamps so Godot recompiles local resources." -f
    $stagedShaders.Count
)

foreach ($dll in Get-ChildItem -LiteralPath $destinationBinDirectory -File -Filter "*.dll") {
    $hash = (Get-FileHash -LiteralPath $dll.FullName -Algorithm SHA256).Hash
    Write-Host "Staged $($dll.Name); SHA256=$hash"
}

Write-Host "Local Live2D GDExtension staging completed in a Git-ignored directory."
