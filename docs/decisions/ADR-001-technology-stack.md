# ADR-001: Frozen technology stack

- Status: Accepted
- Date: 2026-07-15

## Decision

Use Godot 4.7-stable .NET x86_64 with Godot.NET.Sdk 4.7.0, .NET SDK 10.0.301, net10.0, and C# 12 on Windows 11.

NuGet versions are centrally pinned and restored with package lock files. Preview releases are prohibited.

## Consequences

Toolchain or core-package upgrades require a separate decision and full verification. Feature work must not opportunistically change frozen versions.

