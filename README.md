# DesktopPet

DesktopPet is a Windows 11 AI desktop-pet project built with Godot 4.7 .NET and .NET 10. M0 and M1 are complete. M1 implements the Windows transparent desktop-pet shell: a transparent borderless always-on-top window, native dragging, a click-through transparent region, a system-tray menu, safe close behavior, taskbar-aware display bounds, and normalized position persistence.

M1 automated verification and the Windows 11 manual checklist in [docs/windows-11-m1-acceptance.md](docs/windows-11-m1-acceptance.md) passed on 2026-07-17. No AI provider, database, animation, memory system, or M2 product behavior is implemented.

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

The first command prepares the Debug C# assembly and Godot script metadata on a clean checkout. The second command starts the configured main scene and should print `DesktopPet M1 transparent shell loaded.` Headless mode intentionally reports that the native tray is unavailable while still validating scene and script loading.

## Repository layout

| Path | Purpose |
| --- | --- |
| DesktopPet.csproj | Godot C# presentation host |
| scenes/bootstrap/Main.tscn | M1 transparent shell scene and static placeholder |
| src/Domain | Dependency-free domain module |
| src/Application | Application module plus pure window-placement policy |
| src/Infrastructure | Configuration, logging, composition, JSON placement, and isolated Windows visibility adapter |
| src/Presentation | Godot bootstrap and Windows desktop-window shell |
| tests/DesktopPet.Tests | M0 baseline plus M1 placement, configuration, and native-visibility safety tests |
| assets | Reserved resource hierarchy |
| schemas | Reserved JSON Schema hierarchy |
| docs | Architecture and engineering decisions |
| scripts | Environment, restore, build, and test entry points |

## Build outputs

Windows export and Portable ZIP outputs are written beneath artifacts and are intentionally ignored by Git:

    artifacts/export/windows/DesktopPet.exe
    artifacts/DesktopPet-win-x64-portable.zip

The export preset includes only the main scene and its dependencies plus appsettings.json. Test output, bin/obj caches, logs, databases, and Git metadata are excluded. ExportRelease uses isolated lock files under ignored obj directories so Godot publishing cannot rewrite the committed development/CI lock files.

GitHub Actions runs locked restore, Release build, tests, and strict Godot headless loading on Windows. Native transparency, tray, drag, multi-display, taskbar, sleep/resume, and DPI behavior are covered by the Windows 11 manual checklist because a headless runner cannot validate them.

## M1 runtime behavior

The main window is fixed at 320 × 320 pixels and displays the existing static placeholder; animation remains M2 work. Dragging is accepted only inside a placeholder-shaped polygon. Outside that polygon, mouse input passes to the underlying desktop/window on Windows.

The tray menu provides Show DesktopPet, Hide DesktopPet, and Exit DesktopPet. `Alt+F4` hides to the tray when both the native tray menu and Windows main-window handle are available. Godot 4.7 does not allow `Window.Show()` or `Window.Hide()` to change its root window, so a narrow Infrastructure adapter validates and changes the native Windows visibility state. If hiding is unavailable or fails, the application exits safely instead of leaving an unreachable process.

Window placement is stored as non-sensitive JSON at:

    %LOCALAPPDATA%\DesktopPet\config\window-placement.json

The stored coordinates are normalized against the display's usable area. Missing, malformed, disconnected-display, or off-screen placement falls back to the primary display's bottom-right usable area.

## Runtime files

The logging bootstrap writes rolling logs beneath:

    %LOCALAPPDATA%\DesktopPet\logs\

The committed appsettings.json contains non-sensitive defaults only. API keys and other credentials must never be stored there or committed anywhere in the repository.

The authoritative planning document is PROJECT_PLAN.md.
