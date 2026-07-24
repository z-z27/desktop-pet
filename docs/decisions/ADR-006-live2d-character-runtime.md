# ADR-006: Adopt Live2D as the character runtime

- Status: Accepted
- Date: 2026-07-18

## Context

The original MVP baseline selected transparent PNG frame animation through `AnimatedSprite2D` and explicitly deferred Live2D. Art experiments showed that independently generated frames could not preserve the character's face, proportions, outlines, alpha edges, and secondary motion with sufficient consistency. A static full-body illustration is still useful as a modeling reference, but it is not a reliable animation source.

The desired product appearance was then validated with an isolated Windows 11 spike using an official Live2D sample model. The user confirmed that the resulting full-body model, idle motion, breathing, and blinking match the intended visual direction.

The spike used this exact, stable combination:

- Godot Engine .NET `4.7-stable x86_64`;
- Godot.NET.Sdk `4.7.0`, .NET SDK `10.0.301`, `net10.0`, and C# `12.0`;
- Cubism SDK for Native `5-r.5` (`cubism-info.yml` id `12`);
- Cubism Core reporting runtime version `6.0.1` from that SDK package;
- unofficial GDCubism tag `v0.9.1`, commit `60e9c61ed20d08ec19b2cb80fb492ce6344927c6`;
- GDCubism's pinned godot-cpp commit `fbbf9ec4efd8f1055d00edb8d926eef8ba4c2cce`;
- MSVC v143 and SCons `4.7.0` in a repository-ignored virtual environment.

GDCubism v0.9.1 did not compile against Cubism Native 5-r.5 without source changes. The isolated spike applied a small compatibility delta for renderer construction, render-target lifecycle hooks, blend-mode access, render-order access, expression startup, and loop setters. Both Debug and Release native DLLs then built successfully.

Godot 4.7 loaded the extension, the C# project built on `net10.0`, and the official Mao moc3 model loaded with 262 meshes, 132 parameters, two motion groups, and eight expressions. C# parameter read/write, idle motion, breathing, blinking, clean shutdown, Windows export, and exported executable startup all passed. The upstream C# wrapper objects had to be released with Godot `Free()`; `Dispose()` alone left ObjectDB instances at shutdown.

## Decision

Live2D becomes the primary character rendering and animation runtime beginning with M2. This supersedes the earlier planning statements that made Live2D an MVP non-goal or required `AnimatedSprite2D` for the production character. The M1 static SVG remains the repository-safe fallback and M2 has not started merely because this ADR is accepted.

The following boundaries are mandatory:

1. **Freeze the validated versions.** M2 uses Cubism SDK for Native `5-r.5` and a project-maintained compatibility fork/patch based on GDCubism `v0.9.1` at the commit above. Upgrading Godot, Cubism, GDCubism, godot-cpp, SCons, or the compiler toolset requires a separate decision and full native/runtime/export verification.
2. **Keep proprietary dependencies external.** The Cubism SDK, Cubism Core, official sample models, personal character art, PSD files, moc3 files, textures, motions, and expressions must not be committed to the public repository. A future M2 build script must resolve the SDK through an explicit user-level environment variable such as `CUBISM_SDK_NATIVE_DIR`, validate the expected version, and stop with an actionable error when it is absent. It must not install or download system software.
3. **Keep the public baseline buildable.** Normal restore, build, test, and M1 smoke commands must continue to work without the proprietary SDK or personal model. Native Live2D compilation and licensed packaging use separate, explicit commands. When the runtime or model is unavailable, the application shows the static placeholder and a bounded diagnostic instead of crashing.
4. **Isolate Live2D in Presentation.** Godot nodes, GDExtension calls, Cubism parameter IDs, motion groups, expression IDs, hit areas, and native object lifetimes belong to a Presentation-side visual adapter. Application and Domain continue to use high-level behavior and emotion concepts and must not reference Live2D, GDCubism, moc3 files, or Godot.
5. **Map intent locally.** AI and Domain output may request high-level states such as idle, talk, happy, sad, sleep, or look. A local, validated mapping translates those states into motions, expressions, and bounded parameter changes. AI output never names or writes Cubism parameters directly and never controls native objects.
6. **Use a project-owned C# adapter.** Do not copy the upstream C# wrappers unchanged into production. The adapter should be ordinary C# composition around actual Godot objects, have explicit ownership rules, validate every dynamic call, and free Godot wrapper objects deterministically. Nullable and warning policies remain enabled for project code.
7. **Treat advanced blend modes as unsupported until tested.** The validated compatibility patch maps the traditional Normal, Add-compatible, and Multiply-compatible modes. Cubism 5.3 advanced blend modes require renderer work and dedicated visual tests before they may be accepted.
8. **Make licensing a release gate.** GDCubism's public source is MIT-licensed, Cubism Framework/Components use the Live2D Open Software License, Cubism Core uses the Live2D Proprietary Software License, and sample models have their own terms. Before any public or third-party distribution, review the applicable current agreements, permitted redistributable files, notices, model/art rights, and any release-license requirement. This ADR records an engineering boundary, not a legal conclusion.
9. **Keep personal character assets private.** The personal 喜多川海梦 model stays outside Git and is selected through local configuration. Public CI and public release artifacts must not depend on or contain it. Repository tests use fakes and structural validation; licensed local acceptance uses a user-supplied model.
10. **Require M2-specific verification.** M2 is not complete until native Debug/Release builds, Godot headless loading, model loading, parameter control, idle/blink/breath behavior, clean shutdown, Windows export, exported-executable startup, model fallback, asset audit, and Windows 11 visual acceptance all pass.

## Consequences

The project gains consistent facial features, smooth parameter-driven motion, physics, expressions, and a visual result aligned with the user's target. Replacing a character model remains a Presentation/resource concern rather than a business-code change.

The build is more complex and includes C++, an unofficial GDExtension, proprietary SDK inputs, license obligations, and native lifecycle risks. The character also requires a properly layered PSD and Cubism Editor rig; Codex or the runtime SDK cannot turn a flat 512×512 image directly into a production model.

M2 must establish the reproducible native build boundary, local model descriptor, fallback behavior, adapter tests, performance measurements, and license/asset audit before adding broader pet behavior. The one observed successful-export CLI process that failed to exit promptly must also be investigated and bounded by the future build script, even though its generated Release application ran successfully.

## Implementation note — 2026-07-19

M2-A implements the pinned Debug/Release native build, ignored local addon staging, optional local configuration, external model3/reference validation, Presentation-owned dynamic adapter, Idle/eye-blink/breath/physics startup, and repository placeholder fallback. The formal DesktopPet main scene loaded the selected local model with 86 meshes and 72 parameters and exited cleanly in headless smoke.

The selected model remains local-only and its directory contains no license or README. It is therefore excluded from Git, CI, public export, Portable packaging, and project-controlled audio playback. This does not change the release-license gate in this ADR.

## Implementation note — 2026-07-23

M2-B through M2-D add the strict application-side `pet.manifest.json` schema and loader, model-specific parameter/Motion/Expression/HitArea mappings, cursor target-point tracking, reusable held mouth control, exact current-mesh triangle hit testing, click feedback cooldown, and a Godot-free Application locomotion controller. The Windows shell applies bounded horizontal walking, ordinary drag placement, and explicit Shift-release fall/land coordinates; Presentation maps only the high-level phase to the Live2D adapter. Random behavior scheduling remains outside M2.

The selected local model exposes five click Motion groups and five HitAreas but no dedicated walk, fall, or land Motion. Its ignored local manifest therefore uses real click mappings and the documented neutral-Idle visual fallback while window locomotion remains functional. The model-specific manifest remains outside Git alongside the private model. Public builds continue to use the static placeholder.

## Implementation note — 2026-07-24

M2 stability diagnostics now perform ten in-process model unload/reload cycles and ten native hide/show cycles. All cycles completed with deterministic shutdown and no `ERROR`, ObjectDB, RID, or leaked-instance marker. The test hooks are bounded, debug-only Presentation diagnostics activated only by explicit command-line flags; normal and Release behavior is unchanged.

The first 30-minute visible Idle measurement passed process, memory, and leak gates, but correctly failed the hidden GPU gate because disabling the Live2D nodes alone did not stop Godot's render loop. The final implementation pauses the complete visual tree, disables `RenderingServer.RenderLoopEnabled`, and enables Godot low-processor mode while the native main window is hidden, then restores the prior settings on show or dispose. The post-fix paired comparison reduced average CPU by 94.87% and GPU engine utilization by 80.56%, restored the model, and exited cleanly.

## References

- Local SDK metadata: `$env:CUBISM_SDK_NATIVE_DIR\cubism-info.yml`
- Local SDK licenses: `$env:CUBISM_SDK_NATIVE_DIR\LICENSE.md`
- Local redistributable list: `$env:CUBISM_SDK_NATIVE_DIR\Core\RedistributableFiles.txt`
- [GDCubism](https://github.com/MizunagiKB/gd_cubism)
- [Live2D Cubism Native Framework](https://github.com/Live2D/CubismNativeFramework)
- [M2 Windows 11 Live2D acceptance checklist](../windows-11-m2-live2d-acceptance.md)
- [喜多川海梦 Live2D production guide](../marin-live2d-production-guide.md)
