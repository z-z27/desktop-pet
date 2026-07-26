[CmdletBinding()]
param(
    [ValidateNotNullOrEmpty()]
    [string] $Model = "qwen3.5:9b"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$Model = $Model.Trim()
if ($Model -match "[\r\n]") {
    throw "The Ollama model identifier is invalid."
}

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$dotnetPath = $environmentInfo.DotNetPath
$godotPath = $environmentInfo.GodotPath
$projectPath = Join-Path $repositoryRoot "DesktopPet.csproj"
$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m5-ollama"
$outputPath = Join-Path $verificationRoot "godot-output.log"

try {
    $tags = Invoke-RestMethod `
        -Method Get `
        -Uri "http://127.0.0.1:11434/api/tags" `
        -TimeoutSec 10
}
catch {
    throw "Ollama is not reachable at http://127.0.0.1:11434."
}

$availableModels = @($tags.models | ForEach-Object { $_.name })
if ($availableModels -notcontains $Model) {
    throw "Ollama model '$Model' is not installed."
}

$buildOutput = @(
    & $dotnetPath build $projectPath `
        --configuration Debug `
        --no-restore `
        --disable-build-servers 2>&1
)
if ($LASTEXITCODE -ne 0) {
    $buildOutput | ForEach-Object { Write-Host $_ }
    throw "The M5 Ollama smoke Debug build failed."
}

New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null
$output = @(
    & $godotPath `
        --headless `
        --path $repositoryRoot `
        --quit-after 36000 `
        -- `
        "--m5-ollama-smoke" `
        "--m5-ollama-model=$Model" 2>&1
)
$exitCode = $LASTEXITCODE
$output | Set-Content -LiteralPath $outputPath -Encoding utf8
$output | ForEach-Object { Write-Host $_ }
$outputText = $output | Out-String

if ($exitCode -ne 0) {
    throw "The M5 Ollama smoke exited with code $exitCode."
}

foreach ($requiredMarker in @(
    "DesktopPet M5 chat interface loaded. Provider: ollama.",
    "DesktopPet M5 Ollama smoke model discovery passed.",
    "DesktopPet M5 Ollama smoke structured response passed.",
    "DesktopPet M5 Ollama smoke diagnostics passed."
)) {
    if (-not $outputText.Contains($requiredMarker, [StringComparison]::Ordinal)) {
        throw "The M5 Ollama smoke output did not contain '$requiredMarker'."
    }
}

foreach ($failurePattern in @(
    "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):",
    "(?i)ObjectDB instances leaked",
    "(?i)RID allocations? (?:were )?unfreed",
    "(?i)leaked instance"
)) {
    if ($outputText -match $failurePattern) {
        throw "The M5 Ollama smoke reported an error or resource leak."
    }
}

if ($outputText.Contains(
    "请用一句简短中文确认本地模型连接正常。",
    [StringComparison]::Ordinal
)) {
    throw "The M5 Ollama smoke output exposed complete chat content."
}

Write-Host "M5 real Ollama smoke completed. Output: $outputPath"
