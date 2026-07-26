# DesktopPet agent guide

## Required reading

Before changing the repository:

1. Read PROJECT_PLAN.md, which is the repository planning baseline.
2. Read README.md and ROADMAP.md.
3. Read docs/architecture.md and any applicable ADR.
4. Inspect the existing implementation and tests before creating new modules.

## Frozen baseline

- Platform: Windows 11
- Godot: 4.7-stable .NET x86_64
- Godot C# SDK: Godot.NET.Sdk 4.7.0
- .NET SDK: 10.0.301 x64
- Target framework: net10.0
- C# language version: 12.0
- Architecture: modular monolith
- Dependencies must be stable releases at the versions in Directory.Packages.props.
- M2 character runtime: Cubism SDK for Native 5-r.5 with the ADR-006 pinned GDCubism v0.9.1 compatibility baseline.

Do not upgrade a frozen version or add a preview dependency as part of another task.
Native Live2D dependency rules, external paths, licensing gates, and fallback requirements are frozen by docs/decisions/ADR-006-live2d-character-runtime.md. Do not commit the Cubism SDK, Core inputs, official sample models, or personal character assets.

## Architecture boundaries

- Presentation may depend on Application and the Infrastructure composition root.
- Application may depend on Domain.
- Infrastructure may implement contracts owned by Application or Domain.
- Domain must not depend on Godot, HTTP, databases, Serilog, or operating-system APIs.
- Live2D, GDCubism, parameter IDs, Motion/Expression names, model files, and native object lifetimes remain inside the Presentation visual boundary.
- AI output must never directly operate the window, animation frames, Live2D parameters/Motions/Expressions, storage, or system capabilities.

## Security and scope

- Never commit API keys, tokens, passwords, Authorization headers, or user credentials.
- Ordinary configuration must contain only non-sensitive defaults and credential references.
- Logs must not contain credentials or complete chat content by default.
- Do not implement AI, SQLite, animation, memory, or product behavior unless the active milestone explicitly requests it.
- Do not delete or skip a failing test to make a build pass.
- Do not silently widen a milestone.

## Verification commands

Run these from the repository root:

    pwsh ./scripts/check-environment.ps1
    pwsh ./scripts/restore.ps1
    pwsh ./scripts/bootstrap.ps1
    pwsh ./scripts/build.ps1
    pwsh ./scripts/test.ps1
    pwsh ./scripts/godot-smoke.ps1
    pwsh ./scripts/export-windows.ps1
    pwsh ./scripts/package-portable.ps1
    pwsh ./scripts/m3-behavior-smoke.ps1
    pwsh ./scripts/m4-chat-smoke.ps1
    pwsh ./scripts/m5-provider-smoke.ps1

For a Godot smoke load on a clean checkout, use GODOT_BIN when the executable does not have the short name godot:

    & $env:GODOT_BIN --headless --path . --build-solutions --quit-after 600
    & $env:GODOT_BIN --headless --path . --quit-after 2

Every completed task must report changed files, command results, known limitations, and manual verification steps.

M2 local Live2D verification is optional on machines without the external SDK,
source checkout, or licensed model. When those inputs are explicitly available,
run:

    pwsh ./scripts/build-live2d-native.ps1
    pwsh ./scripts/stage-live2d-local.ps1
    pwsh ./scripts/live2d-smoke.ps1
    pwsh ./scripts/live2d-lifecycle-stress.ps1
    pwsh ./scripts/live2d-performance.ps1

Windows-assisted M2 acceptance additionally uses:

    pwsh ./scripts/live2d-dpi-check.ps1 -ExpectedScalePercent 100
    pwsh ./scripts/live2d-dpi-check.ps1 -ExpectedScalePercent 125
    pwsh ./scripts/live2d-dpi-check.ps1 -ExpectedScalePercent 150
    pwsh ./scripts/live2d-sleep-resume.ps1

The local runtime addon and appsettings.Local.json must remain ignored. Ordinary
public build, smoke, export, and packaging must still pass without them.

M3 Windows-assisted acceptance uses:

    pwsh ./scripts/run-m3-local.ps1

M4 Windows-assisted acceptance uses:

    pwsh ./scripts/run-m4-local.ps1

M5 local-provider verification and Windows-assisted acceptance use:

    pwsh ./scripts/m5-ollama-smoke.ps1 -Model qwen3.5:9b
    pwsh ./scripts/run-m5-local.ps1

The Ollama smoke is explicitly local and optional on machines without Ollama.
DeepSeek/OpenAI-compatible acceptance must obtain its key only through the
in-app Windows Credential Manager UI. Never pass a key through chat, a script
argument, ordinary configuration, or an environment example.
