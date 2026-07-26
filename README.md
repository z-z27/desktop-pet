# DesktopPet

DesktopPet is a Windows 11 AI desktop-pet project built with Godot 4.7 .NET and .NET 10. M0 through M5 are complete. M5 automated, local Ollama, DeepSeek, Windows UI, export, and Portable acceptance passed on 2026-07-26.

M1 automated verification passed on 2026-07-17. M2 completed local engineering and Windows 11 acceptance on 2026-07-24 with the pinned Live2D runtime, validated manifest, Presentation adapter, Idle/blink/breath/look/mouth channels, precise HitAreas, click feedback, locomotion, fall/land states, fallback handling, lifecycle stress, resource measurements, DPI, sleep/resume, and a private local-use-only Release Portable. M3 adds framework-independent mood, energy and affinity state, behavior priority/interruption rules, and low-frequency local behavior without AI. M4 adds bounded process-local chat, an offline MockProvider, safe response parsing, dynamically sized bounded bubbles and a native Godot chat UI; its automated, export, Portable, and Windows 11 acceptance passed on 2026-07-26. M5 adds explicit Mock/Ollama/OpenAI-compatible routing, local model discovery and chat, cloud consent, safe HTTP error mapping, non-sensitive settings, and Windows Credential Manager integration; both `qwen3.5:9b` through Ollama and DeepSeek were manually accepted. Databases and memory remain unimplemented.

## Frozen toolchain

| Component | Version |
| --- | --- |
| Godot Engine .NET | 4.7-stable x86_64 |
| Godot.NET.Sdk | 4.7.0 |
| .NET SDK | 10.0.301 x64 |
| Target framework | net10.0 |
| C# | 12.0 |

All NuGet versions are centrally pinned in Directory.Packages.props. Package lock files are committed after restore, and normal build/test scripts restore in locked mode.

## Accepted M2 Live2D direction

M2 replaces the original `AnimatedSprite2D` production-character plan with a Live2D runtime boundary. The frozen native baseline is Cubism SDK for Native 5-r.5 plus a project-maintained compatibility patch based on GDCubism v0.9.1 commit `60e9c61ed20d08ec19b2cb80fb492ce6344927c6`.

The SDK, Cubism Core inputs, official sample models, personal character model, textures, PSD, motions, expressions, and model-specific local manifest remain outside the public repository. Normal restore, build, test, smoke, and placeholder export do not require Live2D. Separate native-build and local-smoke commands retain the static placeholder fallback. Public packaging explicitly rejects local Live2D binaries and model files.

Local setup is documented in [docs/live2d-local-development.md](docs/live2d-local-development.md). The optional future self-authored character workflow is documented in [docs/marin-live2d-production-guide.md](docs/marin-live2d-production-guide.md). The planned Windows acceptance gates are in [docs/windows-11-m2-live2d-acceptance.md](docs/windows-11-m2-live2d-acceptance.md).

## Prerequisites

- Windows 11
- Git
- PowerShell 7 or later
- .NET SDK 10.0.301
- Godot 4.7-stable .NET x86_64

Additional prerequisites apply only when M2 native Live2D work begins:

- Visual Studio 2022 C++ workload with the MSVC v143 toolset
- Python and SCons 4.7.0 in a repository-ignored virtual environment
- User-downloaded Cubism SDK for Native 5-r.5 outside the repository
- A user-supplied, licensed Live2D model outside the repository

Ollama is optional and needed only for M5 local-model verification. The first
accepted local target is the already installed `qwen3.5:9b`; ordinary build,
tests, export, and offline smoke do not require Ollama.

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

Local-only M2 Live2D commands:

    pwsh ./scripts/build-live2d-native.ps1
    pwsh ./scripts/stage-live2d-local.ps1
    pwsh ./scripts/live2d-smoke.ps1
    pwsh ./scripts/run-live2d-local.ps1
    pwsh ./scripts/live2d-lifecycle-stress.ps1
    pwsh ./scripts/live2d-performance.ps1
    pwsh ./scripts/live2d-dpi-check.ps1 -ExpectedScalePercent 150
    pwsh ./scripts/live2d-sleep-resume.ps1

M3 behavior verification:

    pwsh ./scripts/m3-behavior-smoke.ps1
    pwsh ./scripts/run-m3-local.ps1

M4 offline chat verification:

    pwsh ./scripts/m4-chat-smoke.ps1
    pwsh ./scripts/run-m4-local.ps1

M5 Provider verification:

    pwsh ./scripts/m5-provider-smoke.ps1
    pwsh ./scripts/m5-ollama-smoke.ps1 -Model qwen3.5:9b
    pwsh ./scripts/run-m5-local.ps1

The first command is completely offline and forces an in-memory Mock setting.
The second talks only to `http://127.0.0.1:11434` and never changes the user's
saved Provider settings. DeepSeek is verified manually through the in-app
settings window; never pass an API key on the command line or place one in this
repository. See
[docs/windows-11-m5-ai-provider-acceptance.md](docs/windows-11-m5-ai-provider-acceptance.md).

`live2d-smoke.ps1` first performs a headless C# build, then opens a real render
window for roughly three seconds and closes it automatically. This visible phase
is required because native mesh/rendering lifetime failures are not reliably
covered by a headless scene load.
`stage-live2d-local.ps1` also refreshes staged shader timestamps so Godot cannot
reuse stale local GDCubism shader cache entries after restaging.

The first two commands require `GDCUBISM_SOURCE_DIR`, `CUBISM_SDK_NATIVE_DIR`, and `SCONS_BIN`, or equivalent explicit parameters. Copy `appsettings.Local.example.json` to the ignored `appsettings.Local.json`, copy `scripts/templates/pet.manifest.local.example.json` into the external model root as `pet.manifest.json`, and adapt its relative resource mappings. No command downloads or installs the SDK or system software.

The lifecycle stress command performs ten in-process model unload/reload cycles
and ten native window hide/show cycles. The performance command records
process-level CPU, GPU-engine, working-set, private-memory, and GPU-memory data
for 30 visible minutes followed by a hidden comparison phase. Its reports remain
under the ignored `artifacts/verification/` directory. DPI and sleep/resume
remain Windows-assisted checks: the scripts verify native state and clean
runtime recovery, while a user confirms the rendered model visually.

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
| src/Domain | Dependency-free pet state, behavior rules, and policy module |
| src/Application | Local behavior orchestration, scheduler, and pure window policy |
| src/Infrastructure | Configuration, logging, composition, JSON placement, and isolated Windows visibility adapter |
| src/Presentation | Godot bootstrap, Windows desktop-window shell, and Presentation-owned Live2D visual boundary |
| tests/DesktopPet.Tests | M0–M5 state, policy, chat, routing, HTTP, credential, window, Live2D-boundary, packaging, and architecture tests |
| assets | Reserved resource hierarchy |
| schemas | Reserved JSON Schema hierarchy |
| docs | Architecture and engineering decisions |
| scripts | Environment, restore, build, and test entry points |
| patches | Auditable compatibility deltas for pinned external source checkouts |

## Build outputs

Windows export and Portable ZIP outputs are written beneath artifacts and are intentionally ignored by Git:

    artifacts/export/windows/DesktopPet.exe
    artifacts/DesktopPet-win-x64-portable.zip

The export preset includes only the main scene and its dependencies plus appsettings.json. Test output, bin/obj caches, logs, databases, and Git metadata are excluded. ExportRelease uses isolated lock files under ignored obj directories so Godot publishing cannot rewrite the committed development/CI lock files.

GitHub Actions runs locked restore, Release build, tests, and strict Godot headless loading on Windows. Native transparency, tray, drag, multi-display, taskbar, sleep/resume, and DPI behavior are covered by the Windows 11 manual checklist because a headless runner cannot validate them.

The public export contains the static M1 placeholder. It does not contain GDCubism, Cubism Core, official sample models, personal character assets, or the local model manifest. A Git-ignored local development run may show a user-supplied model, but the normal export preset and Portable audit exclude that local addon and its model.

## Runtime behavior through M4

The main window is fixed at 320 × 320 pixels. It displays the static placeholder by default and replaces it with a validated local Live2D model only when the ignored local configuration, external `pet.manifest.json`, and native addon are available. Live2D interaction uses the model's current HitArea mesh triangles: a short single click plays the mapped Motion/Expression, a double-click on the left or right half starts a bounded horizontal walk, and ordinary drag-release keeps the chosen position. Hold `Shift` while releasing a real drag to start the taskbar-aware fall/land sequence. Cursor position drives the mapped head and eye parameters. Models without walk/fall/land Motions keep moving the window and explicitly fall back to neutral Idle.

On Windows, Godot uses the same mouse-passthrough polygon as a rendering clip. The Live2D canvas rectangle therefore remains the OS-level region so animated parts are not cut off; precise current-mesh HitArea checks happen inside the application. Transparent gaps inside that small rectangle cannot be forwarded to the underlying application without also risking model clipping.

The tray menu provides Show DesktopPet, Hide DesktopPet, and Exit DesktopPet. DesktopPet does not register or intercept global `Alt+F4`; that shortcut continues to operate on whichever application is active. If the pet receives a native close request, it may hide safely when the tray exit path is available. Godot 4.7 does not allow `Window.Show()` or `Window.Hide()` to change its root window, so a narrow Infrastructure adapter validates and changes the native Windows visibility state.

When the native main window is hidden, the complete Live2D visual tree is put
into Godot's disabled process mode and Presentation stops cursor/parameter
updates. Showing the window restores processing and restarts neutral Idle. This
keeps hidden Motion, Physics, blink, breath, and look work from continuing in
the background.

M3 adds a framework-independent runtime state and a low-frequency local
scheduler. While visible and free, it evaluates once per second after a random
12–28 second idle delay and may briefly observe the cursor without AI. The
random value controls only when that observation occurs; it does not select
locomotion or an unexplained emotional reaction. `RandomIdle` is forbidden from
starting `WalkLeft` or `WalkRight` both at selection time and at the Domain
policy boundary. Horizontal movement remains available for direct interaction,
such as double-clicking a side of the pet, and for future contextual high-level
intents that pass the same policy.
Dragging has higher priority than ordinary or conversation behavior; landing
is protected from random interruption. Hidden time does not consume/recover
energy or advance ordinary behavior. Mood, energy and affinity are
process-local until the M6 persistence milestone.

M4 adds a separate native chat window opened by right-clicking a valid pet
HitArea or selecting `Open Chat` from the tray. The fixed offline
`MockProvider` supports normal, fallback, cancellation, and safe-error paths
without network access or credentials. One generation may run at a time;
input, Provider history, raw responses, replies, and process-local message
history are bounded. Provider output is parsed as untrusted data and can submit
only validated mood and high-level behavior through the M3 policy. It cannot
name Live2D Motions, move the window, execute actions, access the system, or
write memory. Chat content is neither persisted nor logged by default and is
cleared when the process exits.

M5 replaces the fixed composition-time Provider with an Application-owned
`ModelRouter`. Mock remains the default. Users can explicitly choose a
loopback-only Ollama service or an OpenAI-compatible endpoint; local failure
never triggers a cloud request or another Provider. Generation is
non-streaming, cancellation-aware, response-size bounded, and protected by a
5–300 second Router timeout. Thinking-capable Ollama models are requested with
thinking disabled so reasoning traces are neither shown nor logged.

Provider settings are available from the tray (`Model Settings`) and the chat
window. A non-loopback OpenAI-compatible endpoint must use HTTPS, and cloud
chat is blocked until the user explicitly accepts that the current input and
up to 20 recent process-local messages will be sent to the selected service.
API keys are saved as Windows Generic Credentials, never read back into the
UI, and never placed in JSON, logs, command arguments, exports, or Portable
packages. Provider output remains untrusted and still passes through the M4
parser and M3 policy.

Window placement is stored as non-sensitive JSON at:

    %LOCALAPPDATA%\DesktopPet\config\window-placement.json

The stored coordinates are normalized against the display's usable area. Missing, malformed, disconnected-display, or off-screen placement falls back to the primary display's bottom-right usable area.

M5 non-sensitive Provider settings are stored separately at:

    %LOCALAPPDATA%\DesktopPet\config\provider-settings.json

This file contains only settings and a fixed credential reference. The secret
itself remains in Windows Credential Manager.

## M2 stability measurements

The 2026-07-24 local Windows 11 measurement used the external
`local_murasame` model and the frozen Live2D runtime. A 30-minute visible Idle
run completed with no crash, `ERROR`, ObjectDB leak, or RID leak marker:

| Metric | Visible 30-minute result |
| --- | ---: |
| CPU average | 0.3254% |
| GPU maximum-engine average | 3.0173% |
| Working-set average | 105.0773 MB |
| Private-memory average | 283.363 MB |
| Private-memory growth | 46.183 MB |
| Dedicated GPU-memory average | 49.1733 MB |

After disabling both the complete Live2D visual tree and Godot render loop
while hidden, a two-minute comparison measured 0.0157% CPU and 0.5833% GPU on
average—reductions of 94.87% and 80.56% against its paired visible baseline.
The window then restored the model and the process exited cleanly. Raw local
CSV/JSON/log outputs remain ignored beneath
`artifacts/verification/m2-performance/`.

Ten in-process unload/reload cycles and ten native hide/show cycles completed
without error, ObjectDB, RID, or leak markers. Per-monitor DPI checks recorded
96, 120, and 144 DPI at Windows scaling values of 100%, 125%, and 150%;
the physical window remained 320×320 at every scale and the model remained
clear and unclipped. A Windows sleep/resume run also preserved the process,
Live2D animation, tray Hide/Show path, and clean shutdown.

## Runtime files

The logging bootstrap writes rolling logs beneath:

    %LOCALAPPDATA%\DesktopPet\logs\

The committed appsettings.json contains non-sensitive defaults only. API keys and other credentials must never be stored there or committed anywhere in the repository.

The authoritative planning document is PROJECT_PLAN.md. ADR-006 governs the accepted Live2D change where older planning text or historical art notes conflict with it.
