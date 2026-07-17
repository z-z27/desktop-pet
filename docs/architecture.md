# Architecture

DesktopPet is a modular monolith. It is deployed as one Godot application while preserving compile-time module boundaries.

Dependency direction:

    Presentation  ->  Application  ->  Domain
           \              ^
            \             |
             -> Infrastructure

The presentation host is the composition root and may reference Infrastructure to assemble runtime services. Infrastructure may reference contracts from Application and Domain. Domain remains independent of Godot, storage, networking, logging frameworks, and Windows APIs.

## Modules through M1

- DesktopPet.csproj is the Godot presentation host and compiles only src/Presentation.
- DesktopPet.Domain is a dependency-free class library.
- DesktopPet.Application references DesktopPet.Domain and owns framework-free window placement geometry, normalization, clamping, and the placement-store contract.
- DesktopPet.Infrastructure references Application and Domain and contains configuration, path, logging, composition, and the JSON placement-store implementation.
- DesktopPet.Tests verifies baseline modules plus M1 placement policy, malformed-state recovery, and required Godot shell configuration.
- Godot itself verifies that the presentation assembly and main scene load.
- The main scene displays one static SVG placeholder to verify resource import and export; it contains no animation or behavior.

M1 window orchestration remains in Presentation and uses Godot's native `Window`, `DisplayServer`, `PopupMenu`, and `StatusIndicator` APIs. Because Godot 4.7 refuses visibility changes for its root window, Presentation passes the Godot-provided main `HWND` to a narrow Infrastructure adapter that uses only `IsWindow`, `IsWindowVisible`, and `ShowWindow`. Application owns the adapter contract, Domain remains operating-system independent, and animation, AI, SQLite, and memory remain later milestones.

## Runtime startup

scenes/bootstrap/Main.tscn instantiates the Bootstrap C# node. The node creates a RuntimeHost, loads non-sensitive settings from appsettings.json, initializes a bounded rolling-file logger, resolves the placement store, and starts the desktop window shell. Exiting the scene saves a valid position when possible and disposes the shell, host, and logger.

In editor runs, configuration resolves from res://. In exported builds where res:// cannot be mapped to a physical directory, the bootstrap uses the executable directory, where the Portable package places appsettings.json.

## M1 window boundary

`DesktopWindowShell` translates Godot display/window values into Application pixel geometry. Application computes normalized state and safe positions without referencing Godot and owns the window-visibility contract. Infrastructure supplies `JsonWindowPlacementStore` and the Windows main-window visibility adapter. Domain remains unaware of windows, files, displays, Godot, and Windows APIs.

The display key is derived from virtual-desktop origin and full pixel dimensions because the frozen Godot API does not expose a stable monitor hardware identifier. A missing key triggers a primary-screen fallback rather than trusting stale coordinates.
