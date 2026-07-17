[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

& (Join-Path $PSScriptRoot "restore.ps1")
& (Join-Path $PSScriptRoot "godot-smoke.ps1")

Write-Host "Bootstrap completed with locked restore and Godot smoke validation."

