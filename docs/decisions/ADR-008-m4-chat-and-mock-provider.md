# ADR-008: M4 chat and MockProvider boundary

- Status: Accepted
- Date: 2026-07-24

## Context

M3 supplies local state and policy-checked high-level behavior, but the project
has no chat contract, response validation, provider implementation, or chat UI.
M4 must prove the full interaction loop without networking, credentials,
persistence, or a way for untrusted model output to bypass local policy.

## Decision

1. Application owns `IModelProvider`, request/response contracts,
   `PetResponseParser`, and `ChatService`. These types do not reference Godot,
   HTTP implementations, databases, Serilog, Live2D, or operating-system APIs.
2. Infrastructure implements one offline `MockProvider`. M4 registers no real
   provider, creates no HTTP client, reads no credential, and performs no
   cloud fallback.
3. Provider output is untrusted text. Application first attempts a complete
   JSON object, then a bounded first-object extraction, and finally a bounded
   plain-text reply. Invalid emotion and behavior fields fall back to safe
   values. `actions`, `memory_candidates`, and `animation_hint` are not
   executed.
4. Presentation owns the Godot bubble and chat window. It receives validated
   application results and never parses provider JSON.
5. Generation begins with the M3 `Thinking` behavior. Completion or
   cancellation releases the chatting interaction state. Only validated mood
   and high-level behavior are submitted back through `BehaviorService` and
   `ActionPolicy`; no response supplies coordinates or model-specific names.
6. Chat history is bounded and process-local in M4. Persistence remains M6
   work, and memory extraction remains M7 work.
7. A single in-flight request is allowed. Cancellation is propagated through
   the complete Application-to-Provider call chain and never creates a partial
   assistant message.

## Consequences

M4 can be tested fully offline and can exercise valid JSON, malformed output,
errors, and cancellation deterministically. M5 can add real provider
implementations behind the same contract without moving provider logic into
Presentation. Restarting the application clears M4 chat history by design.
