# DesktopPet roadmap

## M0 — Repository and engineering foundation

Status: complete and locally verified on 2026-07-17.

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

The first hosted CI run remains an external verification step after the repository is pushed to GitHub. The same workflow commands pass locally.

## M1 — Windows transparent desktop-pet shell

Not started. This milestone is intentionally outside the current task.

## M2 and later

Not started. Animation, domain behavior, chat, model providers, SQLite, memory, onboarding, product packaging, and release work remain governed by PROJECT_PLAN.md and must be delivered in separate milestones.
