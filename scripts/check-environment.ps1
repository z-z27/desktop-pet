[CmdletBinding()]
param(
    [switch] $PassThru
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot

function Get-PathEntries {
    $pathValues = [System.Collections.Generic.List[string]]::new()
    $pathValues.Add($env:Path)

    if ([OperatingSystem]::IsWindows()) {
        $pathValues.Add([Environment]::GetEnvironmentVariable("Path", "Machine"))
        $pathValues.Add([Environment]::GetEnvironmentVariable("Path", "User"))
    }

    return $pathValues |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
        ForEach-Object { $_ -split ";" } |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
        ForEach-Object { [Environment]::ExpandEnvironmentVariables($_.Trim()) } |
        Sort-Object -Unique
}

function Find-Executable {
    param(
        [Parameter(Mandatory)]
        [string[]] $Names
    )

    foreach ($name in $Names) {
        $command = Get-Command -Name $name -CommandType Application -ErrorAction SilentlyContinue |
            Select-Object -First 1

        if ($null -ne $command) {
            return $command.Source
        }
    }

    $pathEntries = Get-PathEntries
    foreach ($directory in $pathEntries) {
        foreach ($name in $Names) {
            $fileNames = if ([IO.Path]::HasExtension($name)) {
                @($name)
            }
            else {
                @("$name.exe", "$name.cmd", "$name.bat")
            }

            foreach ($fileName in $fileNames) {
                $candidate = Join-Path $directory $fileName
                if (Test-Path -LiteralPath $candidate -PathType Leaf) {
                    return (Resolve-Path -LiteralPath $candidate).Path
                }
            }
        }
    }

    return $null
}

function Invoke-VersionCommand {
    param(
        [Parameter(Mandatory)]
        [string] $Executable,

        [Parameter(Mandatory)]
        [string[]] $Arguments
    )

    $output = & $Executable @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Version check failed for '$Executable' with exit code $LASTEXITCODE."
    }

    return ($output | Out-String).Trim()
}

if ($PSVersionTable.PSVersion -lt [version]"7.0") {
    throw "PowerShell 7 or later is required. Found $($PSVersionTable.PSVersion)."
}

$gitPath = Find-Executable -Names @("git", "git.exe")
if ([string]::IsNullOrWhiteSpace($gitPath)) {
    throw "Git was not found. Install Git or add it to PATH before continuing."
}

$dotnetPath = Find-Executable -Names @("dotnet", "dotnet.exe")
if ([string]::IsNullOrWhiteSpace($dotnetPath)) {
    throw ".NET SDK was not found. Install .NET SDK 10.0.301 before continuing."
}

$godotPath = $null
if (-not [string]::IsNullOrWhiteSpace($env:GODOT_BIN)) {
    if (-not (Test-Path -LiteralPath $env:GODOT_BIN -PathType Leaf)) {
        throw "GODOT_BIN points to a missing file: $env:GODOT_BIN"
    }

    $godotPath = (Resolve-Path -LiteralPath $env:GODOT_BIN).Path
}
else {
    $godotPath = Find-Executable -Names @(
        "godot",
        "godot.exe",
        "godot4",
        "godot4.exe",
        "godot-mono",
        "godot-mono.exe",
        "Godot_v4.7-stable_mono_win64_console",
        "Godot_v4.7-stable_mono_win64_console.exe",
        "Godot_v4.7-stable_mono_win64",
        "Godot_v4.7-stable_mono_win64.exe"
    )
}

if ([string]::IsNullOrWhiteSpace($godotPath)) {
    throw "Godot 4.7-stable .NET was not found. Set GODOT_BIN or add its directory to PATH."
}

Push-Location $repositoryRoot
try {
    $gitVersion = Invoke-VersionCommand -Executable $gitPath -Arguments @("--version")
    $dotnetVersion = Invoke-VersionCommand -Executable $dotnetPath -Arguments @("--version")
    $godotVersion = Invoke-VersionCommand -Executable $godotPath -Arguments @("--version")
}
finally {
    Pop-Location
}

if ($dotnetVersion -ne "10.0.301") {
    throw ".NET SDK 10.0.301 is required. Found '$dotnetVersion'."
}

if ($godotVersion -notmatch "^4\.7\.stable\.mono\.official\.") {
    throw "Godot 4.7-stable .NET is required. Found '$godotVersion'."
}

@(
    [pscustomobject]@{
        Tool = "Git"
        Version = $gitVersion
        Path = $gitPath
    }
    [pscustomobject]@{
        Tool = ".NET SDK"
        Version = $dotnetVersion
        Path = $dotnetPath
    }
    [pscustomobject]@{
        Tool = "Godot .NET"
        Version = $godotVersion
        Path = $godotPath
    }
    [pscustomobject]@{
        Tool = "PowerShell"
        Version = $PSVersionTable.PSVersion.ToString()
        Path = (Get-Process -Id $PID).Path
    }
) | Format-Table -AutoSize | Out-Host

Write-Host "Environment check passed."

if ($PassThru) {
    [pscustomobject]@{
        GitPath = $gitPath
        GitVersion = $gitVersion
        DotNetPath = $dotnetPath
        DotNetVersion = $dotnetVersion
        GodotPath = $godotPath
        GodotVersion = $godotVersion
        PowerShellVersion = $PSVersionTable.PSVersion.ToString()
    }
}
