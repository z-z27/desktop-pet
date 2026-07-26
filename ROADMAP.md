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

## M2 — Live2D character runtime, resource mapping, and movement

Status: complete for private local use. Automated, native, packaging, fallback, performance, DPI, sleep/resume, and Windows 11 manual acceptance passed on 2026-07-24. The selected model has no attached distribution license, so its local package is explicitly not a public release.

- [x] Validate Godot 4.7 .NET, net10.0, Cubism Native 5-r.5, and GDCubism v0.9.1 in an isolated Windows spike.
- [x] Confirm the full-body Live2D appearance, Idle, breathing, and blinking as the target visual direction.
- [x] Record the version, licensing, repository, architecture, fallback, and acceptance boundaries in ADR-006.
- [x] Add a reproducible, explicit native Debug/Release build path without changing the normal public build.
- [x] Add a Presentation-owned Live2D adapter with deterministic Godot/RefCounted lifetime.
- [x] Define and validate a Live2D pet manifest and safe local model path.
- [x] Validate a safe external model3 path and all referenced moc3/textures/resources.
- [x] Load model3/moc3/textures with a static-placeholder fallback.
- [x] Start Idle, automatic blink, breath, and physics for the selected local model.
- [x] Implement look, mouth, click, general Motion, and Expression mappings.
- [x] Add locomotion, fall/land mapping, and resource-defined interaction geometry.
- [x] Add package-path, structural, native-build, and local headless smoke tests.
- [x] Add exported-executable and full asset-audit tests.
- [x] Add repeated-load/unload, hide/show, leak-marker, and clean-shutdown stress tests.
- [x] Measure visible and hidden CPU/GPU/memory behavior.
- [x] Complete [M2 Windows 11 Live2D acceptance](docs/windows-11-m2-live2d-acceptance.md).

## M3 — Domain state and local behavior

Status: complete; implementation, automated verification, Godot behavior smoke, and Windows 11 manual acceptance passed on 2026-07-24, including the focused re-acceptance after removing no-reason random locomotion.

- [x] Add dependency-free Mood, Energy, Affinity and runtime interaction state.
- [x] Add the frozen behavior priority and interruption policy.
- [x] Make dragging interrupt conversation and protect landing from random behavior.
- [x] Add a bounded, low-frequency and deterministic-testable non-locomotion idle scheduler.
- [x] Reject RandomIdle walking at the Domain policy boundary while preserving direct-interaction movement.
- [x] Add active energy use, sleeping recovery, automatic sleep and wake rules.
- [x] Connect accepted high-level behavior to the existing Presentation boundary.
- [x] Pause ordinary behavior while hidden and prevent stale movement completion.
- [x] Add unit, architecture and Godot behavior-smoke coverage.
- [x] Complete [M3 Windows 11 manual acceptance](docs/windows-11-m3-behavior-acceptance.md), including the focused no-random-locomotion re-check.

## M4 — Chat UI and MockProvider

Status: complete. Implementation, automated verification, Windows export,
Portable audit, and Windows 11 manual acceptance passed on 2026-07-26. The
executable plan and boundary are frozen in
[docs/m4-implementation-plan.md](docs/m4-implementation-plan.md) and ADR-008.

- [x] Add the provider contract, bounded response parser and ChatService.
- [x] Add an offline MockProvider with deterministic normal, fallback and cancellation paths.
- [x] Add the pet bubble and complete process-local chat window.
- [x] Connect validated emotion and high-level behavior through M3 policy.
- [x] Add automated and Godot smoke verification.
- [x] Complete [M4 Windows 11 manual acceptance](docs/windows-11-m4-chat-acceptance.md).

## M5 — Real providers, settings, and credentials

Status: complete. Implementation, 162 automated tests, offline Godot smoke,
real `qwen3.5:9b` Ollama smoke, Windows UI, DeepSeek, export, Portable audit,
and final bubble-window re-acceptance passed on 2026-07-26. Scope and security
boundaries are frozen in
[docs/m5-implementation-plan.md](docs/m5-implementation-plan.md) and ADR-009.

- [x] Add versioned non-sensitive Provider settings and `ModelRouter`.
- [x] Add Windows Credential Manager storage without secret logging.
- [x] Add a loopback-only Ollama provider.
- [x] Add a generic HTTPS OpenAI-compatible provider.
- [x] Add Provider settings, model refresh, health, and credential UI.
- [x] Add deterministic HTTP, credential, router, and architecture tests.
- [x] Add offline Godot and explicit local Ollama smoke verification.
- [x] Complete Windows 11 DeepSeek and Ollama manual acceptance.

## M6 and later

Not started. SQLite, memory, onboarding, productization, and release-candidate
work remain governed by PROJECT_PLAN.md and must be delivered separately.
