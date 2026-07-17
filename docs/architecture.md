# Architecture

DesktopPet is a modular monolith. It is deployed as one Godot application while preserving compile-time module boundaries.

Dependency direction:

    Presentation  ->  Application  ->  Domain
           \              ^
            \             |
             -> Infrastructure

The presentation host is the composition root and may reference Infrastructure to assemble runtime services. Infrastructure may reference contracts from Application and Domain. Domain remains independent of Godot, storage, networking, logging frameworks, and Windows APIs.

## M0 modules

- DesktopPet.csproj is the Godot presentation host and compiles only src/Presentation.
- DesktopPet.Domain is a dependency-free class library.
- DesktopPet.Application references DesktopPet.Domain.
- DesktopPet.Infrastructure references Application and Domain and contains only configuration, path, logging, and composition skeletons.
- DesktopPet.Tests verifies the baseline class-library modules.
- Godot itself verifies that the presentation assembly and main scene load.
- The main scene displays one static SVG placeholder to verify resource import and export; it contains no animation or behavior.

M0 deliberately contains no product behavior. Transparent-window behavior begins in M1; animation, AI, SQLite, and memory remain later milestones.

## Runtime startup

scenes/bootstrap/Main.tscn instantiates the Bootstrap C# node. The node creates a RuntimeHost, loads non-sensitive settings from appsettings.json, and initializes a bounded rolling-file logger. Exiting the scene disposes the host and logger.

In editor runs, configuration resolves from res://. In exported builds where res:// cannot be mapped to a physical directory, the bootstrap uses the executable directory, where the Portable package places appsettings.json.
