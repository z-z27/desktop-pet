# ADR-009: M5 provider routing, network, and credential boundary

- Status: Accepted
- Date: 2026-07-26

## Context

M4 proves the complete chat loop with a deterministic offline provider. M5
must add a local Ollama provider and a generic OpenAI-compatible cloud provider
without placing credentials in ordinary configuration, allowing network
failures to crash the desktop pet, or silently moving local conversations to a
cloud service.

Provider selection changes at runtime, while `ChatService`, the M4 response
parser, M3 `ActionPolicy`, and the M2 Live2D boundary must remain authoritative.
M5 must not introduce SQLite, persisted messages, long-term memory, streaming,
tool execution, or character-specific private prompts.

## Decision

1. Application owns immutable Provider settings, validation, the settings-store
   and credential-store contracts, safe Provider failure categories, and
   `ModelRouter`.
2. The supported Provider IDs are `mock`, `openai-compatible`, and `ollama`.
   Mock remains the default and is always available offline.
3. Non-sensitive settings are stored atomically at
   `%LOCALAPPDATA%\DesktopPet\config\provider-settings.json`. The document may
   contain Provider ID, endpoint, selected model, timeout, cloud-consent state,
   and a credential reference; it never contains a secret.
4. OpenAI-compatible API keys are stored as Generic Credentials in Windows
   Credential Manager. Secrets exist as managed strings only for the bounded
   UI-save and HTTP-request lifetime and are never logged, displayed again, or
   copied to exception messages.
5. Non-loopback OpenAI-compatible endpoints require HTTPS. HTTP is accepted
   only for loopback development endpoints. M5 Ollama endpoints are restricted
   to loopback addresses.
6. `ModelRouter` resolves only the explicitly selected Provider and applies one
   bounded timeout. It never retries generation and never falls back to another
   Provider. Health/model-list retries, if introduced later, must remain
   bounded and idempotent.
7. Cloud generation requires an explicit persisted cloud-data consent. Saving
   a key or testing a model-list endpoint does not itself enable cloud chat.
8. Provider HTTP calls are asynchronous, non-streaming, cancellation-aware,
   and response-size bounded. Infrastructure maps HTTP and protocol failures to
   safe Application error categories without logging bodies or Authorization
   headers.
9. The generic system instruction requests the M4 `pet-response` 1.0 protocol.
   Provider output remains untrusted and continues through the M4 parser and M3
   behavior policy. Neither Provider can directly name or drive Live2D
   resources, window coordinates, storage, or system capabilities.
10. Debug smoke overrides are in-memory and never overwrite user Provider
    settings or credentials. Public CI and ordinary smoke tests require no
    network, Ollama installation, or API key.

## Consequences

Users can explicitly switch between deterministic offline chat, local Ollama,
and a configured OpenAI-compatible service. Local failure cannot leak a
conversation to the cloud. API keys remain tied to the current Windows user
rather than to a Portable ZIP.

Provider settings and the last M4 transcript remain separate: settings survive
restart, but messages do not. SQLite message persistence is M6 work, and memory
extraction/retrieval is M7 work.
