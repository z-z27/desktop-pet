# ADR-002: Modular monolith

- Status: Accepted
- Date: 2026-07-15

## Decision

Ship one Godot application while separating Presentation, Application, Domain, and Infrastructure into explicit source and project boundaries.

Domain has no external-framework dependency. Application depends on Domain. Infrastructure supplies technical composition and may implement contracts from inner modules. Presentation is the runtime composition root.

## Consequences

The design keeps deployment simple while making dependencies visible and testable. New code must follow the dependency direction documented in docs/architecture.md.

