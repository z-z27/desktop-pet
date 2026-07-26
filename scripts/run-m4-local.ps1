[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$dotnetPath = $environmentInfo.DotNetPath
$godotPath = $environmentInfo.GodotPath
$projectPath = Join-Path $repositoryRoot "DesktopPet.csproj"

& $dotnetPath build $projectPath `
    --configuration Debug `
    --no-restore `
    --disable-build-servers
if ($LASTEXITCODE -ne 0) {
    throw "The M4 local Debug build failed."
}

Write-Host "DesktopPet M4 local acceptance is starting."
Write-Host "Right-click the pet or use tray > Open Chat."
& $godotPath --path $repositoryRoot
if ($LASTEXITCODE -ne 0) {
    throw "The M4 local run exited with code $LASTEXITCODE."
}
