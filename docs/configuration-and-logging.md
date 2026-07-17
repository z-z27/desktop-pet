# Configuration and logging baseline

## Configuration

appsettings.json contains repository-safe defaults under the DesktopPet section. It must never contain API keys, tokens, passwords, Authorization headers, or other credentials.

Local secrets are intentionally unsupported in M0. A later credential implementation must use Windows credential storage and keep only a credential reference in ordinary configuration.

For editor runs, configuration is loaded from the project directory. For exported Portable builds, the executable directory is used as the physical configuration base. The package script copies the same non-sensitive appsettings.json beside DesktopPet.exe.

## Logging

Serilog writes daily rolling files below:

    %LOCALAPPDATA%\DesktopPet\logs\

The M0 defaults retain seven files and roll at 10 MiB. Values are bounded by the bootstrap before use.

Logging must not include credentials, complete chat bodies, or sensitive user data. The startup log contains only a fixed engineering-state message.
