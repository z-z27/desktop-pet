# Configuration, placement, and logging

## Configuration

appsettings.json contains repository-safe defaults under the DesktopPet section. It must never contain API keys, tokens, passwords, Authorization headers, or other credentials.

Local secrets remain intentionally unsupported through M1. A later credential implementation must use Windows credential storage and keep only a credential reference in ordinary configuration.

For editor runs, configuration is loaded from the project directory. For exported Portable builds, the executable directory is used as the physical configuration base. The package script copies the same non-sensitive appsettings.json beside DesktopPet.exe.

## Window placement

M1 stores non-sensitive window placement at:

    %LOCALAPPDATA%\DesktopPet\config\window-placement.json

The file contains only a schema version, geometry-derived display identifier/index, and normalized X/Y coordinates. It contains no API key, credential, chat content, database, or absolute user document path. Writes use a same-directory temporary file followed by replacement; malformed JSON is ignored and causes a safe primary-display fallback.

## Logging

Serilog writes daily rolling files below:

    %LOCALAPPDATA%\DesktopPet\logs\

The defaults retain seven files and roll at 10 MiB. Values are bounded by the bootstrap before use.

Logging must not include credentials, complete chat bodies, or sensitive user data. Window messages record only fixed capability/state text and never serialize the placement document into logs.
