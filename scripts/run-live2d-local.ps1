[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$godotPath = $environmentInfo.GodotPath

foreach ($requiredFile in @(
    (Join-Path $repositoryRoot "appsettings.Local.json"),
    (Join-Path $repositoryRoot "addons\gd_cubism\gd_cubism.gdextension")
)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Local Live2D runtime prerequisites are missing. See README.md for setup."
    }
}

& $godotPath --path $repositoryRoot
if ($LASTEXITCODE -ne 0) {
    throw "Godot exited with code $LASTEXITCODE."
}
