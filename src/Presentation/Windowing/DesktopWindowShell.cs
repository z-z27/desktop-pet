using DesktopPet.Application.Windowing;
using Godot;

namespace DesktopPet.Presentation.Windowing;

internal sealed class DesktopWindowShell : IDisposable
{
    private const int ShowMenuId = 1;
    private const int HideMenuId = 2;
    private const int ExitMenuId = 3;
    private const int FallbackMargin = 24;
    private const double TopologyPollIntervalSeconds = 1d;

    private readonly Window _window;
    private readonly SceneTree _sceneTree;
    private readonly PopupMenu _trayMenu;
    private readonly StatusIndicator _statusIndicator;
    private readonly IWindowPlacementStore _placementStore;
    private readonly IWindowVisibilityController _windowVisibilityController;
    private readonly Action<string> _logInformation;
    private readonly Action<string> _logWarning;

    private bool _disposed;
    private bool _dragging;
    private bool _manualDrag;
    private bool _initialized;
    private bool _exitRequested;
    private nint _nativeWindowHandle;
    private Vector2I _manualDragOffset;
    private double _topologyPollElapsed;

    public DesktopWindowShell(
        Window window,
        SceneTree sceneTree,
        PopupMenu trayMenu,
        StatusIndicator statusIndicator,
        IWindowPlacementStore placementStore,
        IWindowVisibilityController windowVisibilityController,
        Action<string> logInformation,
        Action<string> logWarning)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _sceneTree = sceneTree ?? throw new ArgumentNullException(nameof(sceneTree));
        _trayMenu = trayMenu ?? throw new ArgumentNullException(nameof(trayMenu));
        _statusIndicator = statusIndicator
            ?? throw new ArgumentNullException(nameof(statusIndicator));
        _placementStore = placementStore
            ?? throw new ArgumentNullException(nameof(placementStore));
        _windowVisibilityController = windowVisibilityController
            ?? throw new ArgumentNullException(nameof(windowVisibilityController));
        _logInformation = logInformation
            ?? throw new ArgumentNullException(nameof(logInformation));
        _logWarning = logWarning ?? throw new ArgumentNullException(nameof(logWarning));
    }

    public bool TrayAvailable { get; private set; }

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_initialized)
        {
            throw new InvalidOperationException("The desktop window shell is already initialized.");
        }

        _initialized = true;
        ConfigureWindow();
        ConfigureTray();

        var screens = ReadScreens();
        if (screens.Count > 0)
        {
            RestorePosition(screens);
            ApplyMousePassthrough();
        }

        _logInformation(
            $"M1 desktop window shell initialized; tray available: {TrayAvailable}.");
    }

    public bool HandleInput(InputEvent inputEvent)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (
            inputEvent is not InputEventMouseButton mouseButton ||
            mouseButton.ButtonIndex != MouseButton.Left ||
            !mouseButton.Pressed ||
            _dragging
        )
        {
            return false;
        }

        _dragging = true;
        if (DisplayServer.HasFeature(DisplayServer.Feature.WindowDrag))
        {
            _window.StartDrag();
        }
        else
        {
            _manualDrag = true;
            _manualDragOffset = DisplayServer.MouseGetPosition() - _window.Position;
        }

        return true;
    }

    public void Process(double delta)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_dragging)
        {
            if (Input.IsMouseButtonPressed(MouseButton.Left))
            {
                if (_manualDrag)
                {
                    _window.Position =
                        DisplayServer.MouseGetPosition() - _manualDragOffset;
                }

                return;
            }

            _dragging = false;
            _manualDrag = false;
            EnsureVisibleAndBounded(saveWhenMoved: false);
            SavePosition();
        }

        _topologyPollElapsed += delta;
        if (
            _topologyPollElapsed < TopologyPollIntervalSeconds ||
            !IsMainWindowVisible()
        )
        {
            return;
        }

        _topologyPollElapsed = 0d;
        EnsureVisibleAndBounded(saveWhenMoved: true);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_initialized)
        {
            if (!_exitRequested)
            {
                SavePosition();
            }

            _window.CloseRequested -= OnCloseRequested;
            _trayMenu.IdPressed -= OnTrayMenuIdPressed;
        }

        _statusIndicator.Visible = false;
    }

    private void ConfigureWindow()
    {
        _window.TransparentBg = true;
        _window.Transparent = true;
        _window.Borderless = true;
        _window.AlwaysOnTop = true;
        _window.Unresizable = true;
        _window.CloseRequested += OnCloseRequested;

        if (OperatingSystem.IsWindows())
        {
            var nativeHandle = DisplayServer.WindowGetNativeHandle(
                DisplayServer.HandleType.WindowHandle,
                checked((int)DisplayServer.MainWindowId));
            _nativeWindowHandle = (nint)nativeHandle;
        }

        if (!DisplayServer.HasFeature(DisplayServer.Feature.WindowTransparency))
        {
            _logWarning(
                "The active display server does not report window transparency support.");
        }
    }

    private void ConfigureTray()
    {
        _trayMenu.Clear();
        _trayMenu.AddItem("Show DesktopPet", ShowMenuId);
        _trayMenu.AddItem("Hide DesktopPet", HideMenuId);
        _trayMenu.AddSeparator();
        _trayMenu.AddItem("Exit DesktopPet", ExitMenuId);
        _trayMenu.IdPressed += OnTrayMenuIdPressed;

        TrayAvailable =
            DisplayServer.HasFeature(DisplayServer.Feature.StatusIndicator) &&
            NativeMenu.HasFeature(NativeMenu.Feature.PopupMenu) &&
            _windowVisibilityController.CanControl(_nativeWindowHandle);

        if (!TrayAvailable)
        {
            _statusIndicator.Visible = false;
            _logWarning(
                "A native tray menu is unavailable; close requests will exit safely.");
            return;
        }

        _statusIndicator.Menu = _statusIndicator.GetPathTo(_trayMenu);
        _statusIndicator.Visible = true;
    }

    private void ApplyMousePassthrough()
    {
        if (!string.Equals(OS.GetName(), "Windows", StringComparison.Ordinal))
        {
            return;
        }

        var width = _window.Size.X;
        var height = _window.Size.Y;
        var interactiveRegion = new[]
        {
            new Vector2(width * 0.30f, height * 0.23f),
            new Vector2(width * 0.38f, height * 0.11f),
            new Vector2(width * 0.47f, height * 0.27f),
            new Vector2(width * 0.53f, height * 0.27f),
            new Vector2(width * 0.62f, height * 0.11f),
            new Vector2(width * 0.70f, height * 0.23f),
            new Vector2(width * 0.79f, height * 0.43f),
            new Vector2(width * 0.78f, height * 0.78f),
            new Vector2(width * 0.66f, height * 0.88f),
            new Vector2(width * 0.34f, height * 0.88f),
            new Vector2(width * 0.22f, height * 0.78f),
            new Vector2(width * 0.21f, height * 0.43f),
        };

        DisplayServer.WindowSetMousePassthrough(interactiveRegion);
    }

    private void OnCloseRequested()
    {
        _logInformation("The main window received a close request.");

        if (TrayAvailable)
        {
            HideWindow();
            return;
        }

        RequestExit();
    }

    private void OnTrayMenuIdPressed(long id)
    {
        switch (id)
        {
            case ShowMenuId:
                ShowWindow();
                break;
            case HideMenuId:
                HideWindow();
                break;
            case ExitMenuId:
                RequestExit();
                break;
        }
    }

    private void ShowWindow()
    {
        EnsureVisibleAndBounded(saveWhenMoved: true);

        if (!_windowVisibilityController.TryShow(_nativeWindowHandle))
        {
            _logWarning("The main window could not be shown from the tray.");
            return;
        }

        _window.GrabFocus();
        _logInformation("The main window was shown from the tray.");
    }

    private void HideWindow()
    {
        SavePosition();

        if (!_windowVisibilityController.TryHide(_nativeWindowHandle))
        {
            _logWarning(
                "The main window could not be hidden; DesktopPet will exit safely.");
            RequestExit();
            return;
        }

        _logInformation("The main window was hidden to the tray.");
    }

    private bool IsMainWindowVisible()
    {
        return _windowVisibilityController.IsVisible(_nativeWindowHandle);
    }

    private void RequestExit()
    {
        if (_exitRequested)
        {
            return;
        }

        _exitRequested = true;
        SavePosition();
        _statusIndicator.Visible = false;
        _logInformation("DesktopPet exit was requested from the window shell.");
        _sceneTree.Quit();
    }

    private void RestorePosition(IReadOnlyList<ScreenDescriptor> screens)
    {
        var windowSize = ToPixelSize(_window.Size);
        WindowPlacementState? state = null;

        try
        {
            state = _placementStore.Load();
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException
        )
        {
            _logWarning("The saved window position could not be read; using a safe fallback.");
        }

        if (WindowPlacementPolicy.IsValid(state))
        {
            var savedScreen = screens.FirstOrDefault(
                candidate => string.Equals(
                    candidate.DisplayId,
                    state!.DisplayId,
                    StringComparison.Ordinal));

            if (savedScreen is not null)
            {
                _window.Position = ToGodotPosition(
                    WindowPlacementPolicy.Restore(
                        state!,
                        windowSize,
                        savedScreen.UsableArea));
                return;
            }
        }

        var primaryScreen = GetPrimaryScreen(screens);
        _window.Position = ToGodotPosition(
            WindowPlacementPolicy.GetBottomRightFallback(
                windowSize,
                primaryScreen.UsableArea,
                FallbackMargin));
    }

    private void SavePosition()
    {
        var screens = ReadScreens();
        var currentScreen = FindScreenContainingWindowCenter(screens);
        if (currentScreen is null)
        {
            return;
        }

        try
        {
            var state = WindowPlacementPolicy.Capture(
                currentScreen.DisplayId,
                currentScreen.Index,
                ToPixelPoint(_window.Position),
                ToPixelSize(_window.Size),
                currentScreen.UsableArea);
            _placementStore.Save(state);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException
        )
        {
            _logWarning("The window position could not be saved.");
        }
    }

    private void EnsureVisibleAndBounded(bool saveWhenMoved)
    {
        var screens = ReadScreens();
        if (screens.Count == 0)
        {
            return;
        }

        var windowSize = ToPixelSize(_window.Size);
        var currentScreen = FindScreenContainingWindowCenter(screens);
        PixelPoint safePosition;

        if (currentScreen is null)
        {
            currentScreen = GetPrimaryScreen(screens);
            safePosition = WindowPlacementPolicy.GetBottomRightFallback(
                windowSize,
                currentScreen.UsableArea,
                FallbackMargin);
        }
        else
        {
            safePosition = WindowPlacementPolicy.Clamp(
                ToPixelPoint(_window.Position),
                windowSize,
                currentScreen.UsableArea);
        }

        var godotPosition = ToGodotPosition(safePosition);
        if (godotPosition == _window.Position)
        {
            return;
        }

        _window.Position = godotPosition;
        if (saveWhenMoved)
        {
            SavePosition();
        }
    }

    private ScreenDescriptor? FindScreenContainingWindowCenter(
        IReadOnlyList<ScreenDescriptor> screens)
    {
        var center = new PixelPoint(
            _window.Position.X + (_window.Size.X / 2),
            _window.Position.Y + (_window.Size.Y / 2));

        return screens.FirstOrDefault(screen => screen.UsableArea.Contains(center));
    }

    private static ScreenDescriptor GetPrimaryScreen(
        IReadOnlyList<ScreenDescriptor> screens)
    {
        var primaryIndex = DisplayServer.GetPrimaryScreen();
        return screens.FirstOrDefault(screen => screen.Index == primaryIndex) ?? screens[0];
    }

    private static IReadOnlyList<ScreenDescriptor> ReadScreens()
    {
        var screens = new List<ScreenDescriptor>();

        for (var index = 0; index < DisplayServer.GetScreenCount(); index++)
        {
            var usableRect = DisplayServer.ScreenGetUsableRect(index);
            var screenPosition = DisplayServer.ScreenGetPosition(index);
            var screenSize = DisplayServer.ScreenGetSize(index);
            var usableArea = new PixelRect(
                usableRect.Position.X,
                usableRect.Position.Y,
                usableRect.Size.X,
                usableRect.Size.Y);

            if (!usableArea.IsPositive || screenSize.X <= 0 || screenSize.Y <= 0)
            {
                continue;
            }

            screens.Add(
                new ScreenDescriptor(
                    index,
                    $"{screenPosition.X},{screenPosition.Y}:{screenSize.X}x{screenSize.Y}",
                    usableArea));
        }

        return screens;
    }

    private static PixelPoint ToPixelPoint(Vector2I value)
    {
        return new PixelPoint(value.X, value.Y);
    }

    private static PixelSize ToPixelSize(Vector2I value)
    {
        return new PixelSize(value.X, value.Y);
    }

    private static Vector2I ToGodotPosition(PixelPoint value)
    {
        return new Vector2I(value.X, value.Y);
    }

    private sealed record ScreenDescriptor(
        int Index,
        string DisplayId,
        PixelRect UsableArea);
}
