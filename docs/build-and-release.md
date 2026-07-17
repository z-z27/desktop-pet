# M0/M1 build and release workflow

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
