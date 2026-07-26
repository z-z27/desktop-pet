# ADR-007: Domain state and low-frequency local behavior

- Status: Accepted
- Date: 2026-07-24

## Context

M2 provides the Windows shell and a Presentation-owned Live2D adapter, but the
pet has no framework-independent state or autonomous behavior. M3 must make the
pet behave naturally without AI while preserving the modular-monolith boundary.
Random decisions must not run every frame, and future AI output must not bypass
the same local priority and interruption rules.

## Decision

1. Domain owns `Mood`, bounded `Energy`, bounded `Affinity`, interaction state,
   AI state, the current high-level behavior, behavior source, priority, and
   interruption policy. Domain remains independent of Godot, Live2D, HTTP,
   databases, logging frameworks, and operating-system APIs.
2. Energy and affinity use the inclusive range 0–100. The initial values are
   70 and 0. Energy at or below 20 selects `Tired`; recovery clears `Tired` at
   40 or above. Click, completed drag, and completed conversation interactions
   have small deterministic and clamped effects.
3. Priority follows PROJECT_PLAN.md from highest to lowest: shutdown, recovery,
   dragging, direct interaction, conversation feedback, AI reaction, proactive
   behavior, and random idle behavior. Dragging may interrupt conversation.
   Ordinary random/proactive behavior cannot interrupt landing, and chatting
   prevents automatic sleep.
4. Application owns `BehaviorService` and `LocalBehaviorScheduler`. The
   scheduler evaluates once per second after a randomized 12–28 second idle
   delay. Random selection is injectable in tests and controls only when a
   bounded `LookAtCursor` observation occurs. It does not choose locomotion or
   an unexplained emotional reaction and never emits `WalkLeft` or `WalkRight`.
   Domain independently rejects those two behaviors when their source is
   `RandomIdle`, so a second caller cannot bypass the rule. Walking is reserved
   for direct interaction or a future contextual high-level intent that passes
   the same policy. The scheduler never references a Godot node, model
   parameter, Motion, Expression, window coordinate, or native object.
5. Default active energy consumption is one point per five visible minutes.
   Sleep recovers two points per 30 visible seconds. Automatic sleep begins at
   energy 20 or lower and wake-up begins at 60 or higher. Hiding the main window
   pauses energy changes and random scheduling.
6. Presentation subscribes to accepted high-level behavior events. It maps
   visual intents through `PetVisualController` and movement intents through
   the existing taskbar-aware `DesktopWindowShell`/`LocomotionController`.
   Model-specific fallback remains governed by ADR-006.
7. Runtime state remains in memory during M3. Persistence is intentionally
   deferred to the M6 SQLite milestone.
8. `--m3-fast-behavior` is a Debug-only acceptance switch that shortens the
   idle delay to 1–2 seconds. Release timing cannot be changed by that switch.

## Consequences

The pet can idle and react without any model provider, while movement remains
available only when it has a non-random source accepted by policy. Domain and
Application behavior can be tested deterministically without Godot. Future
chat and AI integrations must submit the same high-level intents and cannot
gain a higher privilege than the local policy grants.

Mood, energy and affinity reset when the process restarts until M6 adds
repositories. M3 does not add chat UI, providers, credentials, SQLite or
memory. The selected local model may visually fall back to Idle for actions
whose Motion or Expression is absent.
