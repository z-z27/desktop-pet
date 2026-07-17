# DesktopPet roadmap

## M0 — Repository and engineering foundation

Status: complete, locally verified, manually accepted, and confirmed by hosted CI on 2026-07-17.

- [x] Freeze Godot, .NET, C#, and NuGet versions.
- [x] Establish the modular-monolith project layout.
- [x] Add an empty Godot main scene.
- [x] Add configuration and rolling-file logging skeletons.
- [x] Add environment, bootstrap, build, and test scripts.
- [x] Add a baseline automated test project.
- [x] Generate package lock files.
- [x] Pass restore, build, test, and Godot headless verification.
- [x] Initialize a valid local Git repository on main.
- [x] Add GitHub Actions CI with locked-mode restore.
- [x] Add restore, Godot smoke, Windows export, and Portable ZIP scripts.
- [x] Add and validate the Windows x86_64 export preset.
- [x] Add a static default placeholder visual without animation.
- [x] Export, package, audit, and launch the Portable layout.

## M1 — Windows transparent desktop-pet shell

Status: complete; automated verification and Windows 11 manual acceptance passed on 2026-07-17.

- [x] Enable transparent, borderless, fixed-size, always-on-top window mode.
- [x] Add native dragging and placeholder-shaped mouse passthrough.
- [x] Add a Windows tray menu with Show, Hide, and Exit.
- [x] Use a validated Windows visibility adapter because Godot cannot hide its root window.
- [x] Guarantee close-to-tray only when a functional tray exit path exists.
- [x] Persist a display identifier and normalized position as non-sensitive JSON.
- [x] Clamp to the current display's taskbar-aware usable area.
- [x] Recover to the primary display when saved placement is missing or invisible.
- [x] Add unit tests, Godot headless smoke coverage, ADR-005, and an acceptance checklist.
- [x] Complete [Windows 11 manual acceptance](docs/windows-11-m1-acceptance.md).

## M2 and later

Not started. Animation, domain behavior, chat, model providers, SQLite, memory, onboarding, productization, and release-candidate work remain governed by PROJECT_PLAN.md and must be delivered in separate milestones.
