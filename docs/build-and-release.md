# M0/M1 build workflow and accepted M2 Live2D boundary

## Commands

Run from the repository root:

    pwsh ./scripts/check-environment.ps1
    pwsh ./scripts/restore.ps1
    pwsh ./scripts/build.ps1
    pwsh ./scripts/test.ps1
    pwsh ./scripts/godot-smoke.ps1
    pwsh ./scripts/export-windows.ps1
    pwsh ./scripts/package-portable.ps1

bootstrap.ps1 combines locked restore and Godot smoke validation for a clean checkout.

## Dependency locking

Normal development and CI use the committed packages.lock.json files with locked-mode restore.

Godot exports with the ExportDebug or ExportRelease MSBuild configuration and a win-x64 runtime identifier. Those configurations use isolated lock files under each ignored obj directory. This prevents Godot publish from rewriting the committed Debug/development dependency graph while retaining exact centrally managed package versions.

## Windows export

export_presets.cfg defines one Windows Desktop x86_64 Release preset. It exports only the configured main scene and dependencies, plus appsettings.json. Build output, tests, documentation, caches, and repository metadata are not added to the PCK.

The Godot 4.7-stable mono export templates must be installed before local export. Missing templates cause export-windows.ps1 to fail without installing software.

## Portable package

package-portable.ps1 stages the Godot export, README, non-sensitive appsettings.json, and the default placeholder resource before producing:

    artifacts/DesktopPet-win-x64-portable.zip

The package intentionally excludes user data, logs, databases, test output, NuGet caches, and Git metadata. LICENSE and THIRD_PARTY_NOTICES.md are included automatically when those project-level files are added in a later productization task.

M0 proves reproducible packaging and startup. M1 keeps the same packaging boundary while adding the transparent native shell; its Windows 11 behaviors require the separate manual acceptance checklist. Final product licensing, notices, code signing, polished resources, and clean-machine release acceptance remain later productization work.

## Accepted M2 Live2D build boundary

M2-A implements a separate local-only workflow:

    pwsh ./scripts/build-live2d-native.ps1
    pwsh ./scripts/stage-live2d-local.ps1
    pwsh ./scripts/live2d-smoke.ps1
    pwsh ./scripts/export-live2d-local.ps1
    pwsh ./scripts/package-live2d-local.ps1 -LocalUseOnly
    pwsh ./scripts/live2d-portable-smoke.ps1

`build-live2d-native.ps1` verifies GDCubism v0.9.1 commit `60e9c61ed20d08ec19b2cb80fb492ce6344927c6`, Cubism SDK for Native `5-r.5` metadata, SCons 4.7.0, MSVC v143, required Core input, and the repository compatibility patch. It idempotently applies that patch to the user-provided checkout and produces Debug/Release DLLs without downloading software.

`stage-live2d-local.ps1` copies the two DLLs and required shaders to ignored `addons/gd_cubism/`, then refreshes the staged shader timestamps so Godot recompiles them instead of reusing stale local cache entries. `live2d-smoke.ps1` requires ignored local configuration plus an external validated `pet.manifest.json`, performs a headless C# build, verifies the manifest mapping marker, and then keeps the formal main scene in a real render window for roughly three seconds. The visible phase catches native rendering failures that a headless load can miss. Detailed setup is in [live2d-local-development.md](live2d-local-development.md).

The ordinary solution build, tests, clean-checkout smoke, public export, and public Portable package remain independent of Live2D. The export preset excludes the local addon, while `package-portable.ps1` rejects common Cubism model/source formats and local native binaries before creating the archive.

M2 now has an explicit Release-only local package path. It verifies the staged GDExtension hash, rejects Debug/source/authoring inputs, writes an asset hash manifest, copies the required runtime license notices, and smoke-loads a freshly extracted archive. The selected private model has no attached redistribution license, so this output is deliberately marked local-use-only and must not be published or shared. Public export and Portable packaging continue to exclude all Live2D private assets.
