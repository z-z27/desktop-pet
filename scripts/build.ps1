[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string] $Configuration = "Release"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

$repositoryRoot = Split-Path -Parent $PSScriptRoot

& (Join-Path $PSScriptRoot "check-environment.ps1")

Push-Location $repositoryRoot
try {
    & dotnet restore "DesktopPet.sln" --locked-mode
    if ($LASTEXITCODE -ne 0) {
        throw "Locked-mode restore failed with exit code $LASTEXITCODE."
    }

    & dotnet build "DesktopPet.sln" --configuration $Configuration --no-restore --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}

Write-Host "Build completed for configuration '$Configuration'."

