[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$environmentInfo = & (Join-Path $PSScriptRoot "check-environment.ps1") -PassThru
$dotnetPath = $environmentInfo.DotNetPath
$godotPath = $environmentInfo.GodotPath
$projectPath = Join-Path $repositoryRoot "DesktopPet.csproj"
$verificationRoot = Join-Path $repositoryRoot "artifacts\verification\m4-chat"
$outputPath = Join-Path $verificationRoot "godot-output.log"

$buildOutput = @(
    & $dotnetPath build $projectPath `
        --configuration Debug `
        --no-restore `
        --disable-build-servers 2>&1
)
if ($LASTEXITCODE -ne 0) {
    $buildOutput | ForEach-Object { Write-Host $_ }
    throw "The M4 chat smoke Debug build failed."
}

New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null
$output = @(
    & $godotPath `
        --headless `
        --path $repositoryRoot `
        --quit-after 600 `
        -- `
        "--m4-chat-smoke" 2>&1
)
$exitCode = $LASTEXITCODE
$output | Set-Content -LiteralPath $outputPath -Encoding utf8
$output | ForEach-Object { Write-Host $_ }
$outputText = $output | Out-String

if ($exitCode -ne 0) {
    throw "The M4 chat smoke exited with code $exitCode."
}

foreach ($requiredMarker in @(
    "DesktopPet M4 chat interface loaded. Provider: mock.",
    "DesktopPet M4 chat smoke normal response passed.",
    "DesktopPet M4 chat smoke fallback response passed.",
    "DesktopPet M4 chat smoke dynamic bubble passed.",
    "DesktopPet M4 chat smoke cancellation passed.",
    "DesktopPet M4 chat smoke safe failure passed.",
    "DesktopPet M4 chat smoke diagnostics passed."
)) {
    if (-not $outputText.Contains($requiredMarker, [StringComparison]::Ordinal)) {
        throw "The M4 chat smoke output did not contain '$requiredMarker'."
    }
}

foreach ($failurePattern in @(
    "(?im)(^|\r?\n)\s*(ERROR|SCRIPT ERROR):",
    "(?i)ObjectDB instances leaked",
    "(?i)RID allocations? (?:were )?unfreed",
    "(?i)leaked instance"
)) {
    if ($outputText -match $failurePattern) {
        throw "The M4 chat smoke reported an error or resource leak."
    }
}

foreach ($privateContent in @(
    "你好",
    "测试非法响应",
    "测试长回复",
    "取消测试",
    "测试错误",
    "纯文本降级回复"
)) {
    if ($outputText.Contains($privateContent, [StringComparison]::Ordinal)) {
        throw "The M4 chat smoke output exposed complete chat content."
    }
}

Write-Host "M4 offline chat smoke completed. Output: $outputPath"
