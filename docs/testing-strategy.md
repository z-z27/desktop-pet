# Testing strategy through M2-D and remaining M2 gates

M0 and M1 use one xUnit v3 project for engineering and window-policy tests, a strict Godot headless smoke script, and an exported-executable smoke check.

Automated .NET tests currently verify:

- expected module assembly identities;
- safe, bounded logging defaults;
- Windows LocalApplicationData runtime paths.
- required M0 CI, export, package, and placeholder files;
- the main scene uses the static placeholder and contains no animation nodes.

M1 automated tests additionally verify:

- normalized placement round trips on displays with negative virtual-desktop origins;
- taskbar-aware clamping and primary-screen bottom-right fallback;
- invalid normalized placement rejection;
- atomic JSON placement round trips and malformed JSON recovery;
- transparent, borderless, always-on-top, non-resizable, safe-close project settings;
- tray nodes and Godot-native window APIs delegate root-window visibility to the Application contract;
- the Infrastructure visibility adapter rejects an invalid handle safely and limits Win32 interop to `IsWindow`, `IsWindowVisible`, and `ShowWindow`;
- the M1 ADR and Windows 11 manual checklist exist.

The Godot smoke command verifies:

- project.godot parses;
- the C# assembly builds and loads;
- scenes/bootstrap/Main.tscn is the configured main scene;
- the Bootstrap node reaches its ready callback and prints the M1 shell marker;
- native tray unavailability in headless mode is handled without an error.

On a clean checkout, first run Godot with --build-solutions in headless mode so the Debug C# assembly and script metadata are generated. Then run the configured main scene with --headless and --quit-after.

The M0 closeout also exports Windows x86_64, creates the Portable ZIP, audits archive entries for forbidden development/user data, verifies committed lock-file hashes are unchanged by export, and starts DesktopPet.exe from the packaged layout.

GitHub Actions repeats locked restore, Release build, tests, and Godot scene loading on a Windows runner. Headless CI cannot prove native transparency, click-through, tray UX, drag UX, taskbar placement, display disconnects, sleep/resume, or DPI behavior; those remain mandatory in [windows-11-m1-acceptance.md](windows-11-m1-acceptance.md).

Business-unit, integration, persistence, and richer Godot smoke-test projects are added only with their owning milestones.

## M2 Live2D verification

M2-A adds framework-free package tests, architecture tests, a real pinned native build, and a real-model main-scene headless smoke.

Implemented framework-free tests verify:

- model3 version, relative-path normalization, repository/root-boundary rejection, and required resource existence;
- traversal rejection for model, texture, Motion, Expression, Physics, Pose, DisplayInfo, UserData, and Sound references;
- safe defaults that contain no personal path and keep Live2D disabled;
- ignored local configuration/runtime and public export exclusion;
- Domain/Application independence from Godot, GDCubism, and Live2D;
- the project-owned dynamic Presentation adapter does not compile upstream wrappers.

Implemented local native verification proves:

- pinned Debug and Release compilation against Cubism SDK for Native 5-r.5 with SCons 4.7.0 and MSVC v143;
- Godot 4.7 GDExtension registration and formal DesktopPet adapter startup;
- the user-supplied model loads model3/moc3/textures, 86 meshes, and all 72 parameters;
- all 11 M2 required parameters exist;
- Idle, automatic blink, breath, physics, clean unload, and process exit run without `ERROR`.

M2-B through M2-D automated tests additionally cover:

- strict pet-manifest parsing, safe relative paths, required parameters, model-specific mappings, unknown-action rejection, and non-critical fallback behavior;
- schema/example JSON validity and public/private asset isolation;
- deterministic horizontal walking, taskbar-aware bounds, gravity, landing, dragging, cancellation, and click/stay/Shift-fall release decisions without a Godot dependency;
- the Presentation boundary contains target-point, reusable mouth parameter, Motion, Expression, and exact triangle HitArea calls while Application remains independent of Live2D and Godot.

The local real-model smoke additionally proves the selected manifest resolves 6 Motion mappings, 3 Expression mappings, and all 5 model HitAreas while retaining the complete visible model.

Remaining M2 tests must cover:

- Release Windows export contains the intended Release DLL and starts successfully;
- the complete public/local asset audit.

The local M2 closeout harness now covers:

- ten in-process model unload/reload cycles and ten native hide/show cycles;
- full visual-tree pause/resume and clean process shutdown without ERROR,
  ObjectDB, or RID leak markers;
- a 30-minute visible Idle phase followed by a hidden comparison phase with
  process CPU, GPU engine, working set, private memory, and GPU memory samples;
- native per-monitor window DPI recording at 100%, 125%, and 150%;
- Windows power-resume event detection, post-resume process survival, tray
  hide/show recovery, and clean exit.

The scripts write only local verification output beneath ignored
`artifacts/verification/`. DPI image quality and post-resume visual quality
still require a user to inspect the actual window.

Windows visual acceptance follows [windows-11-m2-live2d-acceptance.md](windows-11-m2-live2d-acceptance.md). Headless success cannot prove alpha-edge quality, layer ordering, deformation quality, physics stability, natural breathing/blinking, DPI appearance, or idle CPU/GPU behavior.

On 2026-07-23, the user manually confirmed cursor gaze, precise mapped click feedback, bounded left/right movement, ordinary drag placement, and explicit Shift-release fall/land behavior on Windows 11.

On 2026-07-24, the local M2 harness completed ten model unload/reload cycles,
ten hide/show cycles, a 30-minute visible resource measurement, a paired hidden
resource comparison, Windows sleep/resume recovery, and per-monitor checks at
100%, 125%, and 150% scaling. The DPI runs recorded a 320×320 physical window
at 96, 120, and 144 DPI, with the rendered model visually confirmed clear and
unclipped.
