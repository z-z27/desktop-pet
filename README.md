# DesktopPet

DesktopPet is a Windows 11 AI desktop-pet project built with Godot 4.7 .NET and .NET 10. M0 is complete: the repository has a loadable Godot scene, modular .NET projects, deterministic dependency versions, CI, configuration and logging bootstraps, baseline tests, a static placeholder visual, and reproducible Windows export/package scripts.

No AI provider, database, animation, memory system, transparent window behavior, or real product feature is implemented in M0.

## Frozen toolchain

| Component | Version |
| --- | --- |
| Godot Engine .NET | 4.7-stable x86_64 |
| Godot.NET.Sdk | 4.7.0 |
| .NET SDK | 10.0.301 x64 |
| Target framework | net10.0 |
| C# | 12.0 |

All NuGet versions are centrally pinned in Directory.Packages.props. Package lock files are committed after restore, and normal build/test scripts restore in locked mode.

## Prerequisites

- Windows 11
- Git
- PowerShell 7 or later
- .NET SDK 10.0.301
- Godot 4.7-stable .NET x86_64

Godot does not strictly have to be on PATH. If it is stored elsewhere, set GODOT_BIN to the console executable for the current terminal. Adding the containing directory to the current user PATH is convenient for repeated development.

## Common commands

    pwsh ./scripts/check-environment.ps1
    pwsh ./scripts/restore.ps1
    pwsh ./scripts/bootstrap.ps1
    pwsh ./scripts/build.ps1
    pwsh ./scripts/test.ps1
    pwsh ./scripts/godot-smoke.ps1
    pwsh ./scripts/export-windows.ps1
    pwsh ./scripts/package-portable.ps1

Direct .NET commands:

    dotnet restore DesktopPet.sln
    dotnet build DesktopPet.sln --configuration Release --no-restore
    dotnet test DesktopPet.sln --configuration Release --no-build --no-restore

Godot headless smoke load:

    & $env:GODOT_BIN --headless --path . --build-solutions --quit-after 600
    & $env:GODOT_BIN --headless --path . --quit-after 2

The first command prepares the Debug C# assembly and Godot script metadata on a clean checkout. The second command starts the configured main scene and should print DesktopPet M0 main scene loaded.

## Repository layout

| Path | Purpose |
| --- | --- |
| DesktopPet.csproj | Godot C# presentation host |
| scenes/bootstrap/Main.tscn | Empty M0 main scene |
| src/Domain | Dependency-free domain module |
| src/Application | Application module, dependent on Domain |
| src/Infrastructure | Configuration, logging, and composition skeleton |
| src/Presentation | Godot bootstrap node |
| tests/DesktopPet.Tests | Baseline .NET tests |
| assets | Reserved resource hierarchy |
| schemas | Reserved JSON Schema hierarchy |
| docs | Architecture and engineering decisions |
| scripts | Environment, restore, build, and test entry points |

## M0 build outputs

Windows export and Portable ZIP outputs are written beneath artifacts and are intentionally ignored by Git:

    artifacts/export/windows/DesktopPet.exe
    artifacts/DesktopPet-win-x64-portable.zip

The export preset includes only the main scene and its dependencies plus appsettings.json. Test output, bin/obj caches, logs, databases, and Git metadata are excluded. ExportRelease uses isolated lock files under ignored obj directories so Godot publishing cannot rewrite the committed development/CI lock files.

GitHub Actions runs locked restore, Release build, tests, and strict Godot headless loading on Windows. The workflow pins official actions to immutable commits and downloads the exact Godot 4.7-stable mono editor.

## Runtime files

The M0 logging bootstrap writes rolling logs beneath:

    %LOCALAPPDATA%\DesktopPet\logs\

The committed appsettings.json contains non-sensitive defaults only. API keys and other credentials must never be stored there or committed anywhere in the repository.

The authoritative planning document is PROJECT_PLAN.md.
