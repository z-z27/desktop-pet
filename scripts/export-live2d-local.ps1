[CmdletBinding()]
param(
    [string] $OutputDirectory,

    [ValidateRange(60, 900)]
    [int] $TimeoutSeconds = 300
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $repositoryRoot "artifacts"
$verificationRoot = Join-Path $artifactsRoot "verification\m2-local-portable"
$stagedAddonRoot = Join-Path $repositoryRoot "addons\gd_cubism"
$stagedExtension = Join-Path $stagedAddonRoot "gd_cubism.gdextension"
$stagedReleaseDll = Join-Path $stagedAddonRoot "bin\libgd_cubism.windows.release.x86_64.dll"

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $artifactsRoot "export\local-live2d"
}

$repositoryPrefix = [IO.Path]::GetFullPath($repositoryRoot).TrimEnd("\") + "\"
$resolvedOutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if (
    -not $resolvedOutputDirectory.StartsWith(
        $repositoryPrefix,
        [StringComparison]::OrdinalIgnoreCase)
) {
    throw "The local export directory must stay inside the repository artifacts directory."
}

foreach ($requiredFile in @($stagedExtension, $stagedReleaseDll)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "The staged local Release GDExtension is incomplete. Run stage-live2d-local.ps1 first."
    }
}

$extensionText = Get-Content -Raw -LiteralPath $stagedExtension
if (
    $extensionText -notmatch
        'windows\.release\.x86_64\s*=\s*"res://addons/gd_cubism/bin/libgd_cubism\.windows\.release\.x86_64\.dll"'
) {
    throw "The staged GDExtension does not declare the frozen Windows Release DLL."
}

$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$godotPath = $environmentInfo.GodotPath
& (Join-Path $PSScriptRoot "restore.ps1")

if (Test-Path -LiteralPath $resolvedOutputDirectory) {
    Remove-Item -LiteralPath $resolvedOutputDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $resolvedOutputDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null

$standardOutputPath = Join-Path $verificationRoot "export-stdout.log"
$standardErrorPath = Join-Path $verificationRoot "export-stderr.log"
$outputExecutable = Join-Path $resolvedOutputDirectory "DesktopPet.exe"
$arguments = @(
    "--headless",
    "--path",
    $repositoryRoot,
    "--export-release",
    "Windows Desktop Local Live2D",
    $outputExecutable
)

$startInfo = [Diagnostics.ProcessStartInfo]::new()
$startInfo.FileName = $godotPath
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
$startInfo.RedirectStandardOutput = $true
$startInfo.RedirectStandardError = $true
foreach ($argument in $arguments) {
    [void]$startInfo.ArgumentList.Add($argument)
}

$process = [Diagnostics.Process]::new()
$process.StartInfo = $startInfo
if (-not $process.Start()) {
    throw "Godot local Live2D export process could not be started."
}

$standardOutputTask = $process.StandardOutput.ReadToEndAsync()
$standardErrorTask = $process.StandardError.ReadToEndAsync()
if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
    $process.Kill($true)
    $process.WaitForExit()
    throw "Godot local Live2D export exceeded the $TimeoutSeconds second timeout."
}

$standardOutput = $standardOutputTask.GetAwaiter().GetResult()
$standardError = $standardErrorTask.GetAwaiter().GetResult()
[IO.File]::WriteAllText($standardOutputPath, $standardOutput)
[IO.File]::WriteAllText($standardErrorPath, $standardError)
if (-not [string]::IsNullOrWhiteSpace($standardOutput)) {
    Write-Host $standardOutput
}
if (-not [string]::IsNullOrWhiteSpace($standardError)) {
    Write-Host $standardError
}

$combinedOutput = $standardOutput + [Environment]::NewLine + $standardError
if ($process.ExitCode -ne 0) {
    throw "Godot local Live2D export failed with exit code $($process.ExitCode)."
}
if ($combinedOutput -match "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):") {
    throw "Godot reported an error during the local Live2D Release export."
}
if (
    $combinedOutput.Contains(
        "libgd_cubism.windows.debug.x86_64.dll",
        [StringComparison]::OrdinalIgnoreCase)
) {
    throw "Godot attempted to place the Debug GDExtension in the Release PCK."
}
if (-not (Test-Path -LiteralPath $outputExecutable -PathType Leaf)) {
    throw "Godot did not create the expected local executable."
}

$releaseDlls = @(
    Get-ChildItem -LiteralPath $resolvedOutputDirectory -Recurse -File `
        -Filter "libgd_cubism.windows.release.x86_64.dll"
)
$debugDlls = @(
    Get-ChildItem -LiteralPath $resolvedOutputDirectory -Recurse -File `
        -Filter "libgd_cubism.windows.debug.x86_64.dll"
)
if ($releaseDlls.Count -ne 1) {
    throw "The local Release export must contain exactly one GDCubism Release DLL."
}
if ($debugDlls.Count -ne 0) {
    throw "The local Release export must not contain the GDCubism Debug DLL."
}

$expectedHash = (Get-FileHash -LiteralPath $stagedReleaseDll -Algorithm SHA256).Hash
$exportedHash = (Get-FileHash -LiteralPath $releaseDlls[0].FullName -Algorithm SHA256).Hash
if (-not [string]::Equals($expectedHash, $exportedHash, [StringComparison]::Ordinal)) {
    throw "The exported GDCubism Release DLL does not match the staged frozen binary."
}

$report = [ordered]@{
    CompletedAt = [DateTimeOffset]::Now.ToString("O")
    Preset = "Windows Desktop Local Live2D"
    ExitCode = $process.ExitCode
    ReleaseDllSha256 = $exportedHash
    DebugDllCount = $debugDlls.Count
    ExportExecutable = "artifacts/export/local-live2d/DesktopPet.exe"
}
$report |
    ConvertTo-Json -Depth 5 |
    Set-Content -LiteralPath (Join-Path $verificationRoot "export-report.json") -Encoding utf8

Write-Host "Local Live2D Release export completed: $outputExecutable"
Write-Host "Release GDExtension SHA256=$exportedHash"
