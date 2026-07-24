[CmdletBinding()]
param(
    [string] $ArchivePath,

    [ValidateRange(30, 180)]
    [int] $TimeoutSeconds = 90
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $repositoryRoot "artifacts"
$verificationRoot = Join-Path $artifactsRoot "verification\m2-local-portable"
$freshDirectory = Join-Path $verificationRoot "fresh-extract"
if ([string]::IsNullOrWhiteSpace($ArchivePath)) {
    $ArchivePath = Join-Path $artifactsRoot `
        "DesktopPet-win-x64-live2d-local-only.zip"
}

$resolvedArchive = [IO.Path]::GetFullPath($ArchivePath)
$repositoryPrefix = [IO.Path]::GetFullPath($repositoryRoot).TrimEnd("\") + "\"
if (
    -not $resolvedArchive.StartsWith(
        $repositoryPrefix,
        [StringComparison]::OrdinalIgnoreCase) -or
    -not (Test-Path -LiteralPath $resolvedArchive -PathType Leaf)
) {
    throw "The local Portable archive must exist inside repository artifacts."
}

if (Test-Path -LiteralPath $freshDirectory) {
    Remove-Item -LiteralPath $freshDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $freshDirectory -Force | Out-Null
Expand-Archive -LiteralPath $resolvedArchive -DestinationPath $freshDirectory -Force

$executable = Join-Path $freshDirectory "DesktopPet.exe"
$localConfiguration = Join-Path $freshDirectory "appsettings.Local.json"
$contentManifest = Join-Path $freshDirectory "PACKAGE_SHA256SUMS.txt"
foreach ($requiredFile in @($executable, $localConfiguration, $contentManifest)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "The fresh local Portable extraction is missing a required file."
    }
}

$configuration = Get-Content -Raw -LiteralPath $localConfiguration |
    ConvertFrom-Json
$modelRoot = [string]$configuration.DesktopPet.Live2D.ModelRoot
if (
    $configuration.DesktopPet.Live2D.AllowPackagedModelRoot -ne $true -or
    [IO.Path]::IsPathFullyQualified($modelRoot) -or
    $modelRoot -ne "private-assets/model"
) {
    throw "The extracted package does not use the explicit relative model boundary."
}

$freshPrefix = [IO.Path]::GetFullPath($freshDirectory).TrimEnd("\") + "\"
$hashLines = @(Get-Content -LiteralPath $contentManifest)
$verifiedContentCount = 0
foreach ($line in $hashLines) {
    if ($line -notmatch '^([A-Fa-f0-9]{64})  (.+)$') {
        throw "PACKAGE_SHA256SUMS.txt contains an invalid record."
    }

    $expectedHash = $Matches[1].ToUpperInvariant()
    $relativePath = $Matches[2].Replace("/", "\")
    $candidate = [IO.Path]::GetFullPath(
        (Join-Path $freshDirectory $relativePath))
    if (
        -not $candidate.StartsWith(
            $freshPrefix,
            [StringComparison]::OrdinalIgnoreCase) -or
        -not (Test-Path -LiteralPath $candidate -PathType Leaf)
    ) {
        throw "The content hash manifest contains an unsafe or missing path."
    }

    $actualHash = (Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash
    if (-not [string]::Equals(
            $expectedHash,
            $actualHash,
            [StringComparison]::Ordinal)) {
        throw "The extracted Portable content hash does not match: $relativePath"
    }
    $verifiedContentCount++
}

$releaseDlls = @(
    Get-ChildItem -LiteralPath $freshDirectory -Recurse -File `
        -Filter "libgd_cubism.windows.release.x86_64.dll"
)
$debugDlls = @(
    Get-ChildItem -LiteralPath $freshDirectory -Recurse -File `
        -Filter "libgd_cubism.windows.debug.x86_64.dll"
)
if ($releaseDlls.Count -ne 1 -or $debugDlls.Count -ne 0) {
    throw "The fresh Portable extraction has an invalid GDExtension configuration."
}

$standardOutputPath = Join-Path $verificationRoot "portable-stdout.log"
$standardErrorPath = Join-Path $verificationRoot "portable-stderr.log"
$startInfo = [Diagnostics.ProcessStartInfo]::new()
$startInfo.FileName = $executable
$startInfo.WorkingDirectory = $freshDirectory
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
$startInfo.RedirectStandardOutput = $true
$startInfo.RedirectStandardError = $true
[void]$startInfo.ArgumentList.Add("--headless")
[void]$startInfo.ArgumentList.Add("--quit-after")
[void]$startInfo.ArgumentList.Add("180")

$process = [Diagnostics.Process]::new()
$process.StartInfo = $startInfo
if (-not $process.Start()) {
    throw "The extracted DesktopPet.exe could not be started."
}
$standardOutputTask = $process.StandardOutput.ReadToEndAsync()
$standardErrorTask = $process.StandardError.ReadToEndAsync()
if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
    $process.Kill($true)
    $process.WaitForExit()
    throw "The extracted DesktopPet.exe exceeded the smoke timeout."
}

$standardOutput = $standardOutputTask.GetAwaiter().GetResult()
$standardError = $standardErrorTask.GetAwaiter().GetResult()
[IO.File]::WriteAllText($standardOutputPath, $standardOutput)
[IO.File]::WriteAllText($standardErrorPath, $standardError)
$combinedOutput = $standardOutput + [Environment]::NewLine + $standardError
if (-not [string]::IsNullOrWhiteSpace($standardOutput)) {
    Write-Host $standardOutput
}
if (-not [string]::IsNullOrWhiteSpace($standardError)) {
    Write-Host $standardError
}

if ($process.ExitCode -ne 0) {
    throw "The extracted DesktopPet.exe failed with exit code $($process.ExitCode)."
}
foreach ($requiredMarker in @(
    "DesktopPet M2 Live2D visual loaded.",
    "Visual mode: Live2D."
)) {
    if (-not $combinedOutput.Contains($requiredMarker, [StringComparison]::Ordinal)) {
        throw "The extracted Portable output did not contain '$requiredMarker'."
    }
}
if (
    $combinedOutput -match "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):" -or
    $combinedOutput -match
        "(?i)(ObjectDB instances leaked|RID allocations?|leaked instance)"
) {
    throw "The extracted Portable reported an error or native leak marker."
}

$report = [ordered]@{
    CompletedAt = [DateTimeOffset]::Now.ToString("O")
    ExitCode = $process.ExitCode
    CleanProcessExit = $process.HasExited
    VisualMode = "Live2D"
    ContentHashesVerified = $verifiedContentCount
    ReleaseDllSha256 = (
        Get-FileHash -LiteralPath $releaseDlls[0].FullName -Algorithm SHA256
    ).Hash
    DebugDllCount = $debugDlls.Count
    FreshExtraction = "artifacts/verification/m2-local-portable/fresh-extract"
}
$report |
    ConvertTo-Json -Depth 5 |
    Set-Content -LiteralPath (Join-Path $verificationRoot "portable-smoke-report.json") `
        -Encoding utf8

Write-Host "Fresh-extraction local Live2D Portable smoke passed."
Write-Host "Visible acceptance executable: $executable"
