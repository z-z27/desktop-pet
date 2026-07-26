[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$dotnetPath = $environmentInfo.DotNetPath
$godotPath = $environmentInfo.GodotPath
$projectPath = Join-Path $repositoryRoot "DesktopPet.csproj"
$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m5-manual"
$standardOutputPath = Join-Path $verificationRoot "godot-output.log"
$standardErrorPath = Join-Path $verificationRoot "godot-error.log"

& $dotnetPath build $projectPath `
    --configuration Debug `
    --no-restore `
    --disable-build-servers
if ($LASTEXITCODE -ne 0) {
    throw "The M5 local Debug build failed."
}

Write-Host "DesktopPet M5 local acceptance is starting."
Write-Host "Use tray > Model Settings or chat > 模型设置."
Write-Host "Never pass an API Key on the command line."
New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null
$guiGodotPath = $godotPath -replace "_console(?=\.exe$)", ""
if (-not (Test-Path -LiteralPath $guiGodotPath -PathType Leaf)) {
    $guiGodotPath = $godotPath
}

Write-Host "Godot output is redirected to: $standardOutputPath"
$process = Start-Process `
    -FilePath $guiGodotPath `
    -ArgumentList @("--path", $repositoryRoot) `
    -RedirectStandardOutput $standardOutputPath `
    -RedirectStandardError $standardErrorPath `
    -Wait `
    -PassThru
if ($process.ExitCode -ne 0) {
    throw "The M5 local run exited with code $($process.ExitCode). See $standardErrorPath."
}
