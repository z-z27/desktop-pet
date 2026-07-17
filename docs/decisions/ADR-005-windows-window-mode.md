# ADR-005: Windows desktop-pet window mode

- Status: Accepted (amended after Windows 11 manual verification)
- Date: 2026-07-17

## Context

M1 requires a small transparent, borderless, always-on-top Windows 11 window that remains draggable, offers a safe tray exit path, restores its position, and stays inside the current display's usable work area.

The shell must remain inside Presentation and Infrastructure boundaries. Domain must not depend on Godot or Windows APIs, and M1 must not introduce animation, AI, SQLite, or memory behavior.

Windows 11 manual verification found that `Window.Hide()` and `Window.Show()` do not change the main Godot window. Godot 4.7 intentionally rejects visibility changes for the root `Window` with `Can't change visibility of main window.` The calls are valid for child windows, but are not a usable tray implementation for the engine-created main window.

## Decision

Use Godot 4.7's native `Window`, `DisplayServer`, `PopupMenu`, and `StatusIndicator` APIs for the shell. Use one narrow Infrastructure adapter for the unsupported main-window visibility operation; do not add a third-party tray/window dependency.

- Project settings enable per-pixel transparency, a transparent viewport, borderless mode, a fixed non-resizable window, and always-on-top mode.
- Presentation applies the same flags at runtime and uses `Window.StartDrag()` for native dragging.
- `DisplayServer.WindowSetMousePassthrough()` limits the M1 clickable area to the static placeholder silhouette so the surrounding transparent region passes clicks through.
- A `StatusIndicator` links to a native `PopupMenu` with Show, Hide, and Exit commands.
- Presentation obtains the main Windows `HWND` through `DisplayServer.WindowGetNativeHandle()`. Infrastructure owns the Windows interop adapter and restricts it to `IsWindow`, `IsWindowVisible`, and `ShowWindow` from `user32.dll`.
- Show and Hide verify the native visibility result. If the native window cannot be controlled or a hide request fails, close-to-tray is disabled or the application exits safely rather than leaving an unreachable process.
- Automatic quit acceptance is disabled. A close request hides only when a functional tray menu is available; otherwise it exits immediately.
- Presentation reads display geometry through `DisplayServer`. Pure normalization, clamping, and fallback rules live in Application and have no Godot dependency.
- Infrastructure stores only versioned display geometry identity and normalized coordinates in `%LOCALAPPDATA%\DesktopPet\config\window-placement.json`.

Godot does not expose a stable Windows monitor hardware identifier through these APIs. M1 therefore derives a display identifier from the display's virtual-desktop origin and full pixel dimensions. If it no longer matches, the window returns to the primary display's bottom-right usable area.

## Consequences

The implementation stays within the frozen stack, respects taskbar work areas, handles negative virtual-desktop coordinates, and has a deterministic safe-exit path. The Windows-specific interop surface is isolated in Infrastructure; Application and Domain remain independent of Godot and operating-system calls.

The static click polygon is specific to the M1 placeholder. M2 may replace it with resource-defined interaction geometry when the pet manifest is introduced. Windows 11 DPI, taskbar placement, tray behavior, and monitor-disconnect behavior still require the manual acceptance checklist.

## References

- [Godot 4.7 DisplayServer](https://docs.godotengine.org/en/stable/classes/class_displayserver.html)
- [Godot 4.7 Window](https://docs.godotengine.org/en/stable/classes/class_window.html)
- [Godot 4.7 StatusIndicator](https://docs.godotengine.org/en/stable/classes/class_statusindicator.html)
- [Godot 4.7 ProjectSettings](https://docs.godotengine.org/en/stable/classes/class_projectsettings.html)
- [Godot 4.7 `Window::set_visible` implementation](https://github.com/godotengine/godot/blob/4.7-stable/scene/main/window.cpp)
