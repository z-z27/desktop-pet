[CmdletBinding()]
param(
    [string] $ModelRoot,

    [string] $ManifestFile,

    [string] $GDCubismSourceDirectory = $env:GDCUBISM_SOURCE_DIR,

    [string] $SdkDirectory = $env:CUBISM_SDK_NATIVE_DIR,

    [switch] $SkipExport,

    [switch] $LocalUseOnly
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not $LocalUseOnly) {
    throw "Local Live2D packaging requires explicit -LocalUseOnly acknowledgement. This package must not be uploaded, published, or shared."
}

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $repositoryRoot "artifacts"
$exportDirectory = Join-Path $artifactsRoot "export\local-live2d"
$stagingDirectory = Join-Path $artifactsRoot "package\DesktopPet-Live2D-Local"
$archivePath = Join-Path $artifactsRoot "DesktopPet-win-x64-live2d-local-only.zip"
$verificationRoot = Join-Path $artifactsRoot "verification\m2-local-portable"
$localConfigurationPath = Join-Path $repositoryRoot "appsettings.Local.json"
$repositoryPrefix = [IO.Path]::GetFullPath($repositoryRoot).TrimEnd("\") + "\"

foreach ($path in @($exportDirectory, $stagingDirectory, $archivePath)) {
    $resolvedPath = [IO.Path]::GetFullPath($path)
    if (
        -not $resolvedPath.StartsWith(
            $repositoryPrefix,
            [StringComparison]::OrdinalIgnoreCase)
    ) {
        throw "Local package paths must stay inside the ignored artifacts directory."
    }
}

if (-not (Test-Path -LiteralPath $localConfigurationPath -PathType Leaf)) {
    throw "appsettings.Local.json is required to select a user-provided model."
}

$localConfiguration = Get-Content -Raw -LiteralPath $localConfigurationPath |
    ConvertFrom-Json
$configuredLive2D = $localConfiguration.DesktopPet.Live2D
if ([string]::IsNullOrWhiteSpace($ModelRoot)) {
    $ModelRoot = [string]$configuredLive2D.ModelRoot
}
if ([string]::IsNullOrWhiteSpace($ManifestFile)) {
    $ManifestFile = [string]$configuredLive2D.ManifestFile
}

if (
    [string]::IsNullOrWhiteSpace($ModelRoot) -or
    -not [IO.Path]::IsPathFullyQualified($ModelRoot)
) {
    throw "ModelRoot must be an absolute user-provided directory outside the repository."
}
$resolvedModelRoot = [IO.Path]::GetFullPath($ModelRoot).TrimEnd("\")
if (
    $resolvedModelRoot.StartsWith(
        $repositoryPrefix,
        [StringComparison]::OrdinalIgnoreCase)
) {
    throw "The source model root must remain outside the repository."
}
if (-not (Test-Path -LiteralPath $resolvedModelRoot -PathType Container)) {
    throw "The configured model root is unavailable."
}
if (
    [string]::IsNullOrWhiteSpace($ManifestFile) -or
    [IO.Path]::IsPathFullyQualified($ManifestFile) -or
    -not $ManifestFile.EndsWith(".manifest.json", [StringComparison]::OrdinalIgnoreCase)
) {
    throw "ManifestFile must be a safe relative .manifest.json path."
}
$sourceManifest = [IO.Path]::GetFullPath(
    (Join-Path $resolvedModelRoot $ManifestFile))
$modelPrefix = $resolvedModelRoot + "\"
if (
    -not $sourceManifest.StartsWith(
        $modelPrefix,
        [StringComparison]::OrdinalIgnoreCase) -or
    -not (Test-Path -LiteralPath $sourceManifest -PathType Leaf)
) {
    throw "The configured manifest must stay inside the model root."
}

foreach ($requiredDirectory in @(
    @{ Name = "GDCubismSourceDirectory"; Value = $GDCubismSourceDirectory },
    @{ Name = "SdkDirectory"; Value = $SdkDirectory }
)) {
    if (
        [string]::IsNullOrWhiteSpace([string]$requiredDirectory.Value) -or
        -not (Test-Path -LiteralPath ([string]$requiredDirectory.Value) -PathType Container)
    ) {
        throw "$($requiredDirectory.Name) is required for the local license/notices audit."
    }
}
$resolvedSourceDirectory = [IO.Path]::GetFullPath($GDCubismSourceDirectory)
$resolvedSdkDirectory = [IO.Path]::GetFullPath($SdkDirectory)

if (-not $SkipExport) {
    & (Join-Path $PSScriptRoot "export-live2d-local.ps1") `
        -OutputDirectory $exportDirectory
}

$exportExecutable = Join-Path $exportDirectory "DesktopPet.exe"
if (-not (Test-Path -LiteralPath $exportExecutable -PathType Leaf)) {
    throw "The local Release export is missing."
}

if (Test-Path -LiteralPath $stagingDirectory) {
    Remove-Item -LiteralPath $stagingDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $stagingDirectory -Force | Out-Null
Copy-Item -Path (Join-Path $exportDirectory "*") `
    -Destination $stagingDirectory -Recurse -Force
Copy-Item -LiteralPath (Join-Path $repositoryRoot "appsettings.json") `
    -Destination $stagingDirectory -Force

$exportedReleaseDlls = @(
    Get-ChildItem -LiteralPath $stagingDirectory -Recurse -File `
        -Filter "libgd_cubism.windows.release.x86_64.dll"
)
if ($exportedReleaseDlls.Count -ne 1) {
    throw "The local export must provide exactly one GDCubism Release DLL."
}
$declaredReleaseDirectory = Join-Path $stagingDirectory "addons\gd_cubism\bin"
$declaredReleasePath = Join-Path $declaredReleaseDirectory `
    "libgd_cubism.windows.release.x86_64.dll"
if (
    -not [string]::Equals(
        $exportedReleaseDlls[0].FullName,
        $declaredReleasePath,
        [StringComparison]::OrdinalIgnoreCase)
) {
    New-Item -ItemType Directory -Path $declaredReleaseDirectory -Force |
        Out-Null
    Move-Item -LiteralPath $exportedReleaseDlls[0].FullName `
        -Destination $declaredReleasePath -Force
}

$packagedModelRoot = Join-Path $stagingDirectory "private-assets\model"
New-Item -ItemType Directory -Path $packagedModelRoot -Force | Out-Null
Copy-Item -Path (Join-Path $resolvedModelRoot "*") `
    -Destination $packagedModelRoot -Recurse -Force

$displayHeight = 0
$maskViewportSize = 512
if ($null -ne $configuredLive2D.DisplayHeight) {
    $displayHeight = [int]$configuredLive2D.DisplayHeight
}
if ($null -ne $configuredLive2D.MaskViewportSize) {
    $maskViewportSize = [int]$configuredLive2D.MaskViewportSize
}
$packagedConfiguration = [ordered]@{
    DesktopPet = [ordered]@{
        Live2D = [ordered]@{
            Enabled = $true
            AllowPackagedModelRoot = $true
            ModelRoot = "private-assets/model"
            ManifestFile = $ManifestFile.Replace("\", "/")
            DisplayHeight = $displayHeight
            MaskViewportSize = $maskViewportSize
        }
    }
}
$packagedConfiguration |
    ConvertTo-Json -Depth 6 |
    Set-Content -LiteralPath (Join-Path $stagingDirectory "appsettings.Local.json") `
        -Encoding utf8

$licenseRoot = Join-Path $stagingDirectory "licenses"
$licenseMappings = @(
    @{
        Source = Join-Path $resolvedSourceDirectory "LICENSE.en.adoc"
        Destination = Join-Path $licenseRoot "GDCubism\LICENSE.en.adoc"
    },
    @{
        Source = Join-Path $resolvedSdkDirectory "LICENSE.md"
        Destination = Join-Path $licenseRoot "CubismSdk\LICENSE.md"
    },
    @{
        Source = Join-Path $resolvedSdkDirectory "NOTICE.md"
        Destination = Join-Path $licenseRoot "CubismSdk\NOTICE.md"
    },
    @{
        Source = Join-Path $resolvedSdkDirectory "Framework\LICENSE.md"
        Destination = Join-Path $licenseRoot "CubismFramework\LICENSE.md"
    },
    @{
        Source = Join-Path $resolvedSdkDirectory "Core\LICENSE.md"
        Destination = Join-Path $licenseRoot "CubismCore\LICENSE.md"
    },
    @{
        Source = Join-Path $resolvedSdkDirectory "Core\RedistributableFiles.txt"
        Destination = Join-Path $licenseRoot "CubismCore\RedistributableFiles.txt"
    }
)
foreach ($mapping in $licenseMappings) {
    if (-not (Test-Path -LiteralPath $mapping.Source -PathType Leaf)) {
        throw "A required third-party license file is missing: $([IO.Path]::GetFileName($mapping.Source))"
    }
    $destinationDirectory = Split-Path -Parent $mapping.Destination
    New-Item -ItemType Directory -Path $destinationDirectory -Force | Out-Null
    Copy-Item -LiteralPath $mapping.Source -Destination $mapping.Destination -Force
}

$modelLicenseCandidates = @(
    Get-ChildItem -LiteralPath $resolvedModelRoot -Recurse -File |
        Where-Object {
            $_.Name -match '(?i)^(license|licence|copying|notice|readme)(\.|$)'
        }
)
if ($modelLicenseCandidates.Count -gt 0) {
    $modelLicenseRoot = Join-Path $licenseRoot "Model"
    New-Item -ItemType Directory -Path $modelLicenseRoot -Force | Out-Null
    foreach ($candidate in $modelLicenseCandidates) {
        Copy-Item -LiteralPath $candidate.FullName `
            -Destination (Join-Path $modelLicenseRoot $candidate.Name) -Force
    }
}

$localUseNotice = @"
PRIVATE LOCAL-USE-ONLY PACKAGE

This package was generated for the owner's private Windows 11 machine.
Do not upload, publish, redistribute, sell, or share this archive.

The selected character model directory supplied no LICENSE, NOTICE, or README
file. Model and character-art redistribution rights are therefore unverified.
The GDCubism and Live2D/Cubism terms copied under licenses/ still apply.

This package is an engineering acceptance artifact, not a public release.
"@
$localUseNotice |
    Set-Content -LiteralPath (Join-Path $stagingDirectory "LOCAL_USE_ONLY.txt") `
        -Encoding utf8

$releaseDll = @(
    Get-ChildItem -LiteralPath $stagingDirectory -Recurse -File `
        -Filter "libgd_cubism.windows.release.x86_64.dll"
)
$debugDll = @(
    Get-ChildItem -LiteralPath $stagingDirectory -Recurse -File `
        -Filter "libgd_cubism.windows.debug.x86_64.dll"
)
if ($releaseDll.Count -ne 1 -or $debugDll.Count -ne 0) {
    throw "The local package must contain exactly one Release GDExtension and no Debug GDExtension."
}
$releaseHash = (Get-FileHash -LiteralPath $releaseDll[0].FullName -Algorithm SHA256).Hash

$manifestDocument = Get-Content -Raw -LiteralPath `
    (Join-Path $packagedModelRoot $ManifestFile) | ConvertFrom-Json
$modelId = [string]$manifestDocument.id
if ([string]::IsNullOrWhiteSpace($modelId)) {
    throw "The packaged manifest does not contain a model id."
}

$forbiddenPatterns = @(
    "*.psd",
    "*.cmo3",
    "*.can3",
    "*.lib",
    "*.obj",
    "SConstruct",
    "scons.exe",
    "libgd_cubism.windows.debug.x86_64.dll"
)
$forbiddenFiles = @(
    foreach ($pattern in $forbiddenPatterns) {
        Get-ChildItem -LiteralPath $stagingDirectory -Recurse -File -Filter $pattern
    }
)
$forbiddenDirectories = @(
    Get-ChildItem -LiteralPath $stagingDirectory -Recurse -Directory |
        Where-Object {
            $_.Name -in @(".git", ".vs", "obj", "godot-cpp", "Samples")
        }
)
if ($forbiddenFiles.Count -gt 0 -or $forbiddenDirectories.Count -gt 0) {
    throw "The local package contains source, intermediate, Debug, or authoring files."
}

$packagedConfigCheck = Get-Content -Raw -LiteralPath `
    (Join-Path $stagingDirectory "appsettings.Local.json") | ConvertFrom-Json
$packagedRootValue = [string]$packagedConfigCheck.DesktopPet.Live2D.ModelRoot
if (
    [IO.Path]::IsPathFullyQualified($packagedRootValue) -or
    $packagedRootValue -ne "private-assets/model" -or
    $packagedConfigCheck.DesktopPet.Live2D.AllowPackagedModelRoot -ne $true
) {
    throw "The local package configuration must use the explicit relative packaged-model boundary."
}

$notice = @"
# DesktopPet local Live2D third-party notice

This file describes the components intentionally included in this private,
local-use-only engineering package.

- GDCubism v0.9.1 compatibility baseline at commit
  60e9c61ed20d08ec19b2cb80fb492ce6344927c6.
- Cubism SDK for Native 5-r.5 / Cubism Core runtime 6.0.1.
- GDCubism Release DLL SHA256: $releaseHash.
- Local model identifier: $modelId.
- Model license/readme files discovered: $($modelLicenseCandidates.Count).

The applicable upstream license and redistributable-file documents are copied
under licenses/. No license was inferred for the character model. This archive
is not approved for publication or redistribution.
"@
$notice |
    Set-Content -LiteralPath `
        (Join-Path $stagingDirectory "THIRD_PARTY_NOTICES.local.md") `
        -Encoding utf8

$contentManifestPath = Join-Path $stagingDirectory "PACKAGE_SHA256SUMS.txt"
$contentHashes = @(
    Get-ChildItem -LiteralPath $stagingDirectory -Recurse -File |
        Where-Object { $_.FullName -ne $contentManifestPath } |
        Sort-Object FullName |
        ForEach-Object {
            $relativePath = [IO.Path]::GetRelativePath(
                $stagingDirectory,
                $_.FullName).Replace("\", "/")
            $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
            "$hash  $relativePath"
        }
)
$contentHashes |
    Set-Content -LiteralPath $contentManifestPath -Encoding ascii

if (Test-Path -LiteralPath $archivePath) {
    Remove-Item -LiteralPath $archivePath -Force
}
Compress-Archive -Path (Join-Path $stagingDirectory "*") `
    -DestinationPath $archivePath -CompressionLevel Optimal
if (-not (Test-Path -LiteralPath $archivePath -PathType Leaf)) {
    throw "Local Live2D archive creation failed."
}

New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null
$report = [ordered]@{
    CompletedAt = [DateTimeOffset]::Now.ToString("O")
    Classification = "private_local_use_only"
    ModelId = $modelId
    ModelFileCount = @(
        Get-ChildItem -LiteralPath $packagedModelRoot -Recurse -File
    ).Count
    ModelLicenseCandidateCount = $modelLicenseCandidates.Count
    ReleaseDllSha256 = $releaseHash
    DebugDllCount = $debugDll.Count
    ForbiddenFileCount = $forbiddenFiles.Count
    ForbiddenDirectoryCount = $forbiddenDirectories.Count
    Archive = "artifacts/DesktopPet-win-x64-live2d-local-only.zip"
    RedistributionApproved = $false
}
$report |
    ConvertTo-Json -Depth 5 |
    Set-Content -LiteralPath (Join-Path $verificationRoot "package-report.json") `
        -Encoding utf8

Write-Host "Private local Live2D asset audit passed."
Write-Host "Local-use-only Portable package completed: $archivePath"
