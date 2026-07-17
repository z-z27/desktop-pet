# Testing strategy through M1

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
