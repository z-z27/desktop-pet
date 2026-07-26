# Configuration, placement, and logging

## Configuration

appsettings.json contains repository-safe defaults under the DesktopPet section. It must never contain API keys, tokens, passwords, Authorization headers, or other credentials.

M5 supports cloud credentials only through Windows Credential Manager. Ordinary
configuration keeps a fixed credential reference and never stores, reads back,
or logs the secret value.

For editor runs, configuration is loaded from the project directory. For exported Portable builds, the executable directory is used as the physical configuration base. The package script copies the same non-sensitive appsettings.json beside DesktopPet.exe.

## Window placement

M1 stores non-sensitive window placement at:

    %LOCALAPPDATA%\DesktopPet\config\window-placement.json

The file contains only a schema version, geometry-derived display identifier/index, and normalized X/Y coordinates. It contains no API key, credential, chat content, database, or absolute user document path. Writes use a same-directory temporary file followed by replacement; malformed JSON is ignored and causes a safe primary-display fallback.

## M5 Provider settings and credentials

M5 stores non-sensitive Provider settings at:

    %LOCALAPPDATA%\DesktopPet\config\provider-settings.json

The versioned file contains the active Provider ID, Base URLs, selected model
IDs, request timeout, explicit cloud-data consent, and a fixed credential
reference. Writes use a same-directory temporary file followed by replacement.
Malformed or unsafe settings select offline defaults. The corresponding schema
is `schemas/provider-settings.schema.json`.

OpenAI-compatible secrets are Generic Credentials under the current Windows
user. The settings UI can save a replacement or delete the credential but
cannot read it back for display. Saving a key does not choose a cloud Provider
or grant cloud-data consent.

Ollama is restricted to loopback addresses in M5. OpenAI-compatible HTTP is
allowed only on loopback; every non-loopback endpoint requires HTTPS. Provider
selection never falls back automatically.

## Logging

Serilog writes daily rolling files below:

    %LOCALAPPDATA%\DesktopPet\logs\

The defaults retain seven files and roll at 10 MiB. Values are bounded by the bootstrap before use.

Logging must not include credentials, Authorization values, Provider response
bodies, reasoning traces, complete chat bodies, or sensitive user data.
Provider logs contain only IDs, safe status codes, booleans, and bounded
behavior metadata. Window messages record only fixed capability/state text and
never serialize placement or Provider settings documents into logs.
