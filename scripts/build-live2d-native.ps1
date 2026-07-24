[CmdletBinding()]
param(
    [string] $SourceDirectory = $env:GDCUBISM_SOURCE_DIR,

    [string] $SdkDirectory = $env:CUBISM_SDK_NATIVE_DIR,

    [string] $SConsPath = $env:SCONS_BIN,

    [ValidateSet("Debug", "Release", "All")]
    [string] $Configuration = "All"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$expectedCommit = "60e9c61ed20d08ec19b2cb80fb492ce6344927c6"
$expectedSdkVersion = "5-r.5"
$expectedSdkId = "12"
$compatibilityPatch = Join-Path $repositoryRoot "patches\gdcubism-v0.9.1-cubism-native-5-r5.patch"

function Resolve-RequiredDirectory {
    param(
        [Parameter(Mandatory)]
        [string] $Value,

        [Parameter(Mandatory)]
        [string] $SettingName
    )

    if ([string]::IsNullOrWhiteSpace($Value)) {
        throw "$SettingName is required and must point to a user-provided external directory."
    }

    $resolved = [IO.Path]::GetFullPath($Value)
    if (-not (Test-Path -LiteralPath $resolved -PathType Container)) {
        throw "$SettingName does not point to an existing directory."
    }

    return $resolved
}

$sourceRoot = Resolve-RequiredDirectory -Value $SourceDirectory -SettingName "GDCUBISM_SOURCE_DIR"
$sdkRoot = Resolve-RequiredDirectory -Value $SdkDirectory -SettingName "CUBISM_SDK_NATIVE_DIR"

if ([string]::IsNullOrWhiteSpace($SConsPath)) {
    throw "SCONS_BIN is required and must point to SCons 4.7.0 in a user-managed virtual environment."
}

$resolvedSConsPath = [IO.Path]::GetFullPath($SConsPath)
if (-not (Test-Path -LiteralPath $resolvedSConsPath -PathType Leaf)) {
    throw "SCONS_BIN does not point to an existing executable."
}

foreach ($requiredSourceFile in @("SConstruct", ".git")) {
    if (-not (Test-Path -LiteralPath (Join-Path $sourceRoot $requiredSourceFile))) {
        throw "GDCUBISM_SOURCE_DIR is not a complete GDCubism Git checkout."
    }
}

foreach ($requiredSdkPath in @(
    "cubism-info.yml",
    "Core\include",
    "Core\lib\windows\x86_64\143\Live2DCubismCore_MT.lib",
    "Framework\src"
)) {
    if (-not (Test-Path -LiteralPath (Join-Path $sdkRoot $requiredSdkPath))) {
        throw "Cubism SDK for Native is incomplete for the frozen Windows x86_64 MSVC v143 baseline."
    }
}

$sdkMetadata = Get-Content -Raw -LiteralPath (Join-Path $sdkRoot "cubism-info.yml")
if (
    $sdkMetadata -notmatch "(?m)^version:\s*5-r\.5\s*$" -or
    $sdkMetadata -notmatch "(?m)^id:\s*12\s*$"
) {
    throw "Cubism SDK metadata does not match version $expectedSdkVersion id $expectedSdkId."
}

$sconsVersion = @(& $resolvedSConsPath --version 2>&1) | Out-String
if ($LASTEXITCODE -ne 0 -or $sconsVersion -notmatch "SCons:\s+v4\.7\.0\.") {
    throw "SCONS_BIN must be the frozen stable SCons 4.7.0 release."
}

$head = (& git -C $sourceRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $head -ne $expectedCommit) {
    throw "GDCubism must be checked out at frozen commit $expectedCommit."
}

if (-not (Test-Path -LiteralPath $compatibilityPatch -PathType Leaf)) {
    throw "The repository compatibility patch is missing."
}

$patchCheck = @(& git -C $sourceRoot apply --check $compatibilityPatch 2>&1)
$patchCheckExitCode = $LASTEXITCODE
if ($patchCheckExitCode -eq 0) {
    & git -C $sourceRoot apply $compatibilityPatch
    if ($LASTEXITCODE -ne 0) {
        throw "The Cubism Native 5-r.5 compatibility patch could not be applied."
    }

    Write-Host "Applied the pinned GDCubism compatibility patch."
}
else {
    $reverseCheck = @(& git -C $sourceRoot apply --reverse --check $compatibilityPatch 2>&1)
    if ($LASTEXITCODE -ne 0) {
        $patchCheck | ForEach-Object { Write-Host $_ }
        $reverseCheck | ForEach-Object { Write-Host $_ }
        throw "The GDCubism source is neither pristine nor exactly compatible with the pinned patch."
    }

    Write-Host "The pinned GDCubism compatibility patch is already applied."
}

$allowedModifiedFiles = @(
    "src/private/internal_cubism_renderer.cpp",
    "src/private/internal_cubism_renderer_2d.cpp",
    "src/private/internal_cubism_renderer_2d.hpp",
    "src/private/internal_cubism_renderer_resource.cpp",
    "src/private/internal_cubism_user_model.cpp"
)
$modifiedFiles = @(& git -C $sourceRoot diff --name-only)
$unexpectedModifiedFiles = @(
    $modifiedFiles |
        Where-Object { $_ -notin $allowedModifiedFiles }
)
if ($unexpectedModifiedFiles.Count -gt 0) {
    throw "The GDCubism checkout contains unexpected tracked changes: $($unexpectedModifiedFiles -join ', ')"
}

$sdkLink = Join-Path $sourceRoot "thirdparty\CubismSdkForNative-$expectedSdkVersion"
if (Test-Path -LiteralPath $sdkLink) {
    $linkItem = Get-Item -LiteralPath $sdkLink -Force
    if ($linkItem.LinkType -eq "Junction") {
        $linkTarget = [IO.Path]::GetFullPath([string]$linkItem.Target)
        if (-not [string]::Equals(
            $linkTarget.TrimEnd("\"),
            $sdkRoot.TrimEnd("\"),
            [StringComparison]::OrdinalIgnoreCase
        )) {
            throw "The existing Cubism SDK junction points to a different directory."
        }
    }
    elseif (-not (Test-Path -LiteralPath (Join-Path $sdkLink "cubism-info.yml"))) {
        throw "The expected Cubism SDK thirdparty entry is neither a valid junction nor an SDK directory."
    }
}
else {
    New-Item -ItemType Junction -Path $sdkLink -Target $sdkRoot | Out-Null
    Write-Host "Created a local SDK junction inside the external GDCubism checkout."
}

$targets = switch ($Configuration) {
    "Debug" { @("template_debug") }
    "Release" { @("template_release") }
    default { @("template_debug", "template_release") }
}

Push-Location $sourceRoot
try {
    foreach ($target in $targets) {
        Write-Host "Building GDCubism target '$target'..."
        $buildOutput = @(
            & $resolvedSConsPath "platform=windows" "target=$target" "arch=x86_64" 2>&1
        )
        $buildExitCode = $LASTEXITCODE
        $buildOutput | ForEach-Object { Write-Host $_ }
        $buildText = $buildOutput | Out-String

        if ($buildExitCode -ne 0) {
            throw "GDCubism build failed for target '$target' with exit code $buildExitCode."
        }

        if ($buildText -notmatch "MSVC_VERSION\s*=\s*14\.3") {
            throw "GDCubism did not report the frozen MSVC v143 toolset."
        }
    }
}
finally {
    Pop-Location
}

$binDirectory = Join-Path $sourceRoot "demo\addons\gd_cubism\bin"
foreach ($target in $targets) {
    $kind = if ($target -eq "template_debug") { "debug" } else { "release" }
    $output = Join-Path $binDirectory "libgd_cubism.windows.$kind.x86_64.dll"
    if (-not (Test-Path -LiteralPath $output -PathType Leaf)) {
        throw "The expected GDCubism $kind DLL was not produced."
    }

    $hash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash
    Write-Host "GDCubism $kind DLL ready; SHA256=$hash"
}

Write-Host "Frozen Live2D native build completed."
