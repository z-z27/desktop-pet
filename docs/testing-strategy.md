# Testing strategy

M0 uses one xUnit v3 project for engineering-baseline tests, a strict Godot headless smoke script, and an exported-executable smoke check.

Automated .NET tests currently verify:

- expected module assembly identities;
- safe, bounded logging defaults;
- Windows LocalApplicationData runtime paths.
- required M0 CI, export, package, and placeholder files;
- the main scene uses the static placeholder and contains no animation nodes.

The Godot smoke command verifies:

- project.godot parses;
- the C# assembly builds and loads;
- scenes/bootstrap/Main.tscn is the configured main scene;
- the Bootstrap node reaches its ready callback.

On a clean checkout, first run Godot with --build-solutions in headless mode so the Debug C# assembly and script metadata are generated. Then run the configured main scene with --headless and --quit-after.

The M0 closeout also exports Windows x86_64, creates the Portable ZIP, audits archive entries for forbidden development/user data, verifies committed lock-file hashes are unchanged by export, and starts DesktopPet.exe from the packaged layout.

GitHub Actions repeats locked restore, Release build, tests, and Godot scene loading on a Windows runner.

Business-unit, integration, persistence, and richer Godot smoke-test projects are added only with their owning milestones.
