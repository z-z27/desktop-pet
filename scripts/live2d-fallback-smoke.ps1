[CmdletBinding()]
param(
    [string] $PublicArchivePath,

    [string] $LocalArchivePath,

    [ValidateRange(30, 180)]
    [int] $TimeoutSeconds = 90
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $repositoryRoot "artifacts"
$verificationRoot = Join-Path $artifactsRoot "verification\m2-fallback"
if ([string]::IsNullOrWhiteSpace($PublicArchivePath)) {
    $PublicArchivePath = Join-Path $artifactsRoot "DesktopPet-win-x64-portable.zip"
}
if ([string]::IsNullOrWhiteSpace($LocalArchivePath)) {
    $LocalArchivePath = Join-Path $artifactsRoot `
        "DesktopPet-win-x64-live2d-local-only.zip"
}

foreach ($archive in @($PublicArchivePath, $LocalArchivePath)) {
    if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) {
        throw "Both public and local Portable archives are required."
    }
}

if (Test-Path -LiteralPath $verificationRoot) {
    Remove-Item -LiteralPath $verificationRoot -Recurse -Force
}
New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null

function Invoke-HeadlessPortable {
    param(
        [Parameter(Mandatory)]
        [string] $Directory,

        [Parameter(Mandatory)]
        [string] $Name
    )

    $executable = Join-Path $Directory "DesktopPet.exe"
    if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
        throw "The '$Name' case is missing DesktopPet.exe."
    }

    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $executable
    $startInfo.WorkingDirectory = $Directory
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
        throw "The '$Name' fallback case could not start."
    }
    $standardOutputTask = $process.StandardOutput.ReadToEndAsync()
    $standardErrorTask = $process.StandardError.ReadToEndAsync()
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        $process.Kill($true)
        $process.WaitForExit()
        throw "The '$Name' fallback case exceeded the timeout."
    }

    $standardOutput = $standardOutputTask.GetAwaiter().GetResult()
    $standardError = $standardErrorTask.GetAwaiter().GetResult()
    $combined = $standardOutput + [Environment]::NewLine + $standardError
    [IO.File]::WriteAllText(
        (Join-Path $verificationRoot "$Name-stdout.log"),
        $standardOutput)
    [IO.File]::WriteAllText(
        (Join-Path $verificationRoot "$Name-stderr.log"),
        $standardError)

    return [pscustomobject]@{
        ExitCode = $process.ExitCode
        Output = $combined
    }
}

$publicDirectory = Join-Path $verificationRoot "public-placeholder"
Expand-Archive -LiteralPath $PublicArchivePath `
    -DestinationPath $publicDirectory -Force
$publicResult = Invoke-HeadlessPortable `
    -Directory $publicDirectory `
    -Name "public-placeholder"
if (
    $publicResult.ExitCode -ne 0 -or
    -not $publicResult.Output.Contains(
        "DesktopPet M2 visual fallback active: live2d_disabled.",
        [StringComparison]::Ordinal) -or
    -not $publicResult.Output.Contains(
        "Visual mode: Placeholder.",
        [StringComparison]::Ordinal)
) {
    throw "The no-model public fallback did not start and exit cleanly."
}

$missingMocDirectory = Join-Path $verificationRoot "missing-moc"
Expand-Archive -LiteralPath $LocalArchivePath `
    -DestinationPath $missingMocDirectory -Force
$mocFiles = @(
    Get-ChildItem -LiteralPath `
        (Join-Path $missingMocDirectory "private-assets\model") `
        -Recurse -File -Filter "*.moc3"
)
if ($mocFiles.Count -ne 1) {
    throw "The local fallback fixture must contain exactly one moc3 file."
}
Remove-Item -LiteralPath $mocFiles[0].FullName -Force
$missingMocResult = Invoke-HeadlessPortable `
    -Directory $missingMocDirectory `
    -Name "missing-moc"
if (
    $missingMocResult.ExitCode -ne 0 -or
    -not $missingMocResult.Output.Contains(
        "manifest_validation_ModelPackageRejected",
        [StringComparison]::Ordinal) -or
    -not $missingMocResult.Output.Contains(
        "Visual mode: Placeholder.",
        [StringComparison]::Ordinal)
) {
    throw "The missing-moc case did not select the bounded placeholder fallback."
}

$missingRuntimeDirectory = Join-Path $verificationRoot "missing-runtime"
Expand-Archive -LiteralPath $LocalArchivePath `
    -DestinationPath $missingRuntimeDirectory -Force
$releaseDlls = @(
    Get-ChildItem -LiteralPath $missingRuntimeDirectory -Recurse -File `
        -Filter "libgd_cubism.windows.release.x86_64.dll"
)
if ($releaseDlls.Count -ne 1) {
    throw "The missing-runtime fixture must contain one Release DLL."
}
Remove-Item -LiteralPath $releaseDlls[0].FullName -Force
$missingRuntimeResult = Invoke-HeadlessPortable `
    -Directory $missingRuntimeDirectory `
    -Name "missing-runtime"
$runtimeDiagnosticPresent =
    $missingRuntimeResult.Output -match
        "(?i)(dynamic library|GDExtension|runtime_classes_unavailable)"
$networkInstallerMentioned =
    $missingRuntimeResult.Output -match
        "(?i)(winget|choco|scoop|download and install|pip install)"
if (-not $runtimeDiagnosticPresent -or $networkInstallerMentioned) {
    throw "The missing-runtime case did not produce a bounded actionable diagnostic."
}

$report = [ordered]@{
    CompletedAt = [DateTimeOffset]::Now.ToString("O")
    PublicFallbackExitCode = $publicResult.ExitCode
    PublicFallbackMode = "Placeholder"
    MissingMocExitCode = $missingMocResult.ExitCode
    MissingMocMode = "Placeholder"
    MissingRuntimeExitCode = $missingRuntimeResult.ExitCode
    MissingRuntimeDiagnosticPresent = $runtimeDiagnosticPresent
    NetworkInstallerMentioned = $networkInstallerMentioned
    ExternalModelModified = $false
}
$report |
    ConvertTo-Json -Depth 5 |
    Set-Content -LiteralPath (Join-Path $verificationRoot "report.json") `
        -Encoding utf8

Write-Host "M2 no-model, missing-model-resource, and missing-runtime fallback smoke passed."
