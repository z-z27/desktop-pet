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

M1 window orchestration remains in Presentation and uses Godot's native `Window`, `DisplayServer`, `PopupMenu`, and `StatusIndicator` APIs. Because Godot 4.7 refuses visibility changes for its root window, Presentation passes the Godot-provided main `HWND` to a narrow Infrastructure adapter that uses only `IsWindow`, `IsWindowVisible`, and `ShowWindow`. Application owns the adapter contract, Domain remains operating-system independent, and the accepted M2 Live2D runtime, AI, SQLite, and memory are not implemented in the M1 code.

## M2 visual boundary

[ADR-006](decisions/ADR-006-live2d-character-runtime.md) replaces the original production `AnimatedSprite2D` direction with Live2D beginning in M2. The dependency boundary will be:

```text
Domain/Application high-level behavior
                ↓
Presentation PetVisualController
                ↓
Presentation Live2D adapter
                ↓
Godot GDExtension / GDCubism / Cubism runtime
```

The Live2D adapter owns model loading, safe relative-path resolution inside a selected model root, parameter IDs, Motion groups, Expression IDs, physics/pose nodes, hit areas, rendering resources, and native object lifetimes. It converts only locally validated high-level states into bounded visual operations. Domain and Application must not reference Godot, GDCubism, Cubism, model3/moc3 files, parameter IDs, Motion names, or native handles.

AI output remains untrusted and cannot call the adapter directly. A behavior such as `talk`, `happy`, or `look_at_cursor` is first validated as a high-level local intent; Presentation then applies the model-specific mapping. A model manifest contains resource and visual mappings only, never AI prompts, business rules, credentials, or executable behavior.

The public repository retains the M1 static SVG as the no-SDK/no-model fallback. Cubism SDK inputs and private character assets remain external. Infrastructure may resolve non-sensitive local path references and build/runtime configuration, but it does not own visual behavior. Normal public CI remains independent of the proprietary SDK; separate local native and licensed-package verification covers the Live2D path.

M2-A through M2-D implement this boundary with a project-owned, nullable-safe C# adapter and no compile-time GDCubism wrapper dependency. It checks native classes through `ClassDB`, validates the external pet manifest and model3 package before native loading, owns the model `Node2D`, retains only mapped RefCounted parameter handles, releases them deterministically, and restores the repository placeholder on every bounded failure path.

The ignored `appsettings.Local.json` selects an absolute model root outside the repository and a relative model3 file. The ignored `addons/gd_cubism/` contains local DLLs and shaders. Public configuration disables Live2D, the export preset excludes the local addon, and Portable packaging rejects common Live2D binaries and model/source formats.

The manifest maps bounded high-level visual actions to model-specific Motion, Expression, parameter, and HitArea IDs. The adapter starts Idle, eye blink, breath, physics, cursor target-point tracking, reusable mouth control, exact current-mesh HitArea testing, and click feedback. Application owns a Godot-free `LocomotionController`; the Windows shell applies its horizontal, fall, and landing positions inside the active display's taskbar-aware work area, while Presentation maps only the resulting high-level locomotion phase to the visual adapter. Models without walk/fall/land Motions retain window movement and fall back to dragged or neutral Idle.

Random behavior scheduling remains M3 work. M2 includes a debug-only, explicitly requested diagnostic controller for bounded model reload, native window visibility, mouth-parameter, and performance phases. Normal runs do not activate it, and `OS.IsDebugBuild()` prevents the diagnostic command-line switches from affecting Release exports. Lifecycle, performance, local Release packaging, fallback, DPI, sleep/resume, and Windows-assisted acceptance have passed.

When the native main window becomes hidden, Bootstrap stops Presentation parameter updates, the Live2D visual root enters disabled process mode, `RenderingServer.RenderLoopEnabled` is disabled, and Godot low-processor mode is enabled. Showing the window restores the previous global rendering/processor settings and restarts neutral Idle. This is Presentation-owned runtime state; Application and Domain remain unaware of Godot visibility and rendering APIs.

## Runtime startup

scenes/bootstrap/Main.tscn instantiates the Bootstrap C# node. The node creates a RuntimeHost, loads non-sensitive settings from appsettings.json, initializes a bounded rolling-file logger, resolves the placement store, and starts the desktop window shell. Exiting the scene saves a valid position when possible and disposes the shell, host, and logger.

In editor runs, configuration resolves from res://. In exported builds where res:// cannot be mapped to a physical directory, the bootstrap uses the executable directory, where the Portable package places appsettings.json.

## M3 domain behavior boundary

[ADR-007](decisions/ADR-007-domain-state-and-local-behavior.md) introduces a
dependency-free `PetRuntimeState` and `ActionPolicy` in Domain. Application owns
the low-frequency `LocalBehaviorScheduler` and `BehaviorService`; all random
selection is injectable and emits only a high-level `BehaviorIntent`.

```text
Domain PetRuntimeState + ActionPolicy
                    ↑
Application BehaviorService + scheduler
                    ↓
Presentation Bootstrap
          ↙                         ↘
DesktopWindowShell             PetVisualController
```

Presentation reports user drag, click, locomotion, and visibility transitions
to the service. Accepted visual behavior is mapped locally to the M2 adapter,
while accepted walking continues through the taskbar-aware locomotion
controller. The scheduler never selects window locomotion for `RandomIdle`, and
Domain rejects such an intent even if another caller constructs it. Walking is
therefore reserved for direct interaction or a future contextual high-level
intent that has passed `ActionPolicy`; no layer receives arbitrary AI-provided
coordinates. Hiding the main window pauses both the M2 visual tree and the M3
ordinary behavior clock. The Debug-only fast-behavior switch exists solely for
bounded smoke and manual acceptance; Release uses the normal low-frequency
timing.

M3 state is intentionally process-local. The M3 boundary itself introduces no
Provider, network request, credential, database, memory record, or chat UI.

## M4 chat and offline Provider boundary

[ADR-008](decisions/ADR-008-m4-chat-and-mock-provider.md) adds an offline,
bounded chat loop without changing the M2 visual ownership or allowing
Provider output to bypass M3 policy.

```text
Presentation ChatInterfaceController
                 ↓
Application ChatService → PetResponseParser
                 ↓               ↓
      Application IModelProvider  validated PetResponse
                 ↑               ↓
Infrastructure MockProvider   BehaviorService → ActionPolicy
```

Application owns the Provider contract, a single-in-flight `ChatService`, and
the response parser. Input is limited to 2,000 UTF-16 characters; the in-memory
transcript is limited to 40 messages; no more than 20 earlier messages are
passed to a Provider; raw output is limited to 16,384 characters; and displayed
replies are limited to 2,000 characters. Cancellation crosses the complete
call chain and never creates a partial assistant message.

Infrastructure implements only the deterministic, offline `MockProvider`.
There is no M4 HTTP client, credential source, cloud fallback, database, or
chat persistence. Presentation creates the native Godot bubble and chat window,
renders plain text with BBCode disabled, and logs only bounded metadata such as
Provider ID, fallback state, behavior name, and sanitized error type.

`actions`, `memory_candidates`, and `animation_hint` are intentionally ignored.
Only validated `Mood` and a small high-level `PetBehavior` allowlist enter
`BehaviorService`; `ActionPolicy` remains authoritative. A response cannot
provide coordinates, Live2D parameter IDs, Motion/Expression names, file
operations, storage operations, or system capabilities.

## M5 real Provider and credential boundary

[ADR-009](decisions/ADR-009-m5-provider-routing-and-credentials.md) retains the
M4 chat/parser boundary and replaces the fixed Provider registration with an
Application-owned router:

```text
Presentation settings/chat
        ↓
Application ProviderSettingsService → ModelRouter
        ↓ explicit selection only
Infrastructure Mock | Ollama | OpenAI-compatible
        ↓ untrusted text
M4 PetResponseParser → M3 BehaviorService → ActionPolicy
```

Application owns immutable settings, endpoint validation, credential/settings
contracts, safe failure categories, timeout policy, and the no-fallback router.
It contains no Godot, HTTP, Windows API, Serilog, database, or Live2D
dependency.

Infrastructure atomically stores only non-sensitive JSON, uses Windows Generic
Credentials for the API key, and contains the bounded non-streaming HTTP
implementations. Ollama is loopback-only. A non-loopback OpenAI-compatible
endpoint requires HTTPS, and the router blocks it without explicit persisted
cloud-data consent. Generation is not retried and local failure cannot select
Mock or cloud implicitly.

The system instruction asks for the M4 `pet-response` 1.0 JSON contract and
same-language concise text. Ollama thinking is disabled; reasoning traces are
not accepted as reply content. Provider response bodies, credentials, and
complete prompts are never logged. The settings UI disables changes while a
generation is active.

Provider settings persist independently from chat. The transcript remains
bounded and process-local; SQLite, persisted messages, and long-term memory
remain M6/M7 work.

## M1 window boundary

`DesktopWindowShell` translates Godot display/window values into Application pixel geometry. Application computes normalized state and safe positions without referencing Godot and owns the window-visibility contract. Infrastructure supplies `JsonWindowPlacementStore` and the Windows main-window visibility adapter. Domain remains unaware of windows, files, displays, Godot, and Windows APIs.

The display key is derived from virtual-desktop origin and full pixel dimensions because the frozen Godot API does not expose a stable monitor hardware identifier. A missing key triggers a primary-screen fallback rather than trusting stale coordinates.

When Live2D is active, Windows still requires a canvas-sized OS passthrough polygon because Godot clips rendering outside that same polygon. Inside it, Presentation asks the Live2D adapter for an exact current-triangle HitArea result before accepting click or drag input. The Windows shell continues to own window dragging, locomotion coordinates, tray behavior, visibility, placement, and safe exit; the Live2D adapter does not take over those responsibilities.
