using DesktopPet.Application.Windowing;
using Godot;

namespace DesktopPet.Presentation.Windowing;

internal sealed class DesktopWindowShell : IDisposable
{
    private const int OpenChatMenuId = 1;
    private const int ProviderSettingsMenuId = 2;
    private const int ShowMenuId = 3;
    private const int HideMenuId = 4;
    private const int ExitMenuId = 5;
    private const int FallbackMargin = 24;
    private const double TopologyPollIntervalSeconds = 1d;

    private readonly Window _window;
    private readonly SceneTree _sceneTree;
    private readonly PopupMenu _trayMenu;
    private readonly StatusIndicator _statusIndicator;
    private readonly IWindowPlacementStore _placementStore;
    private readonly IWindowVisibilityController _windowVisibilityController;
    private readonly Func<Vector2, bool> _isInteractivePoint;
    private readonly Action<Vector2> _onClicked;
    private readonly Action _onOpenChatRequested;
    private readonly Action _onProviderSettingsRequested;
    private readonly Action<DragReleaseAction> _onDragReleased;
    private readonly Action<LocomotionPhase> _onLocomotionPhaseChanged;
    private readonly Action<string> _logInformation;
    private readonly Action<string> _logWarning;

    private LocomotionSettings _locomotionSettings = LocomotionSettings.Default;
    private LocomotionController _locomotionController = new(
        LocomotionSettings.Default);
    private bool _disposed;
    private bool _dragging;
    private bool _manualDrag;
    private bool _initialized;
    private bool _exitRequested;
    private nint _nativeWindowHandle;
    private Vector2 _dragPressPosition;
    private Vector2I _dragStartPointerPosition;
    private Vector2I _dragStartWindowPosition;
    private Vector2I _manualDragOffset;
    private LocomotionPhase _reportedLocomotionPhase = LocomotionPhase.Idle;
    private double _topologyPollElapsed;

    public DesktopWindowShell(
        Window window,
        SceneTree sceneTree,
        PopupMenu trayMenu,
        StatusIndicator statusIndicator,
        IWindowPlacementStore placementStore,
        IWindowVisibilityController windowVisibilityController,
        Func<Vector2, bool> isInteractivePoint,
        Action<Vector2> onClicked,
        Action onOpenChatRequested,
        Action onProviderSettingsRequested,
        Action<DragReleaseAction> onDragReleased,
        Action<LocomotionPhase> onLocomotionPhaseChanged,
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
        _isInteractivePoint = isInteractivePoint
            ?? throw new ArgumentNullException(nameof(isInteractivePoint));
        _onClicked = onClicked ?? throw new ArgumentNullException(nameof(onClicked));
        _onOpenChatRequested = onOpenChatRequested
            ?? throw new ArgumentNullException(nameof(onOpenChatRequested));
        _onProviderSettingsRequested = onProviderSettingsRequested
            ?? throw new ArgumentNullException(
                nameof(onProviderSettingsRequested));
        _onDragReleased = onDragReleased
            ?? throw new ArgumentNullException(nameof(onDragReleased));
        _onLocomotionPhaseChanged = onLocomotionPhaseChanged
            ?? throw new ArgumentNullException(nameof(onLocomotionPhaseChanged));
        _logInformation = logInformation
            ?? throw new ArgumentNullException(nameof(logInformation));
        _logWarning = logWarning ?? throw new ArgumentNullException(nameof(logWarning));
    }

    public bool TrayAvailable { get; private set; }

    public bool MainWindowVisible
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return
                !TrayAvailable ||
                _windowVisibilityController.IsVisible(_nativeWindowHandle);
        }
    }

    public void ConfigureLocomotion(LocomotionSettings settings)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();

        _locomotionController.Cancel();
        _locomotionSettings = settings;
        _locomotionController = new LocomotionController(settings);
        ReportLocomotionPhase(LocomotionPhase.Idle);
    }

    public void ApplyLive2DMousePassthrough(Rect2 displayBounds)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_initialized)
        {
            throw new InvalidOperationException(
                "The desktop window shell must be initialized first.");
        }

        if (!string.Equals(OS.GetName(), "Windows", StringComparison.Ordinal))
        {
            return;
        }

        const float padding = 2f;
        var width = (float)_window.Size.X;
        var height = (float)_window.Size.Y;
        var left = Math.Clamp(displayBounds.Position.X - padding, 0f, width);
        var top = Math.Clamp(displayBounds.Position.Y - padding, 0f, height);
        var right = Math.Clamp(displayBounds.End.X + padding, 0f, width);
        var bottom = Math.Clamp(displayBounds.End.Y + padding, 0f, height);

        if (right <= left || bottom <= top)
        {
            _logWarning(
                "The Live2D display bounds were invalid; the placeholder input region remains active.");
            return;
        }

        // On Windows, Godot also clips rendering outside this polygon. The M1
        // placeholder silhouette must therefore be replaced when Live2D is active.
        DisplayServer.WindowSetMousePassthrough(
            new[]
            {
                new Vector2(left, top),
                new Vector2(right, top),
                new Vector2(right, bottom),
                new Vector2(left, bottom),
            });
        _logInformation(
            "The Windows mouse-passthrough region now covers the Live2D canvas bounds.");
        GD.Print(
            $"DesktopPet M2 Windows visual region updated. " +
            $"Bounds: {left:0.##},{top:0.##} to {right:0.##},{bottom:0.##}.");
    }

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
            !mouseButton.Pressed ||
            _dragging
        )
        {
            return false;
        }

        if (mouseButton.ButtonIndex == MouseButton.Right)
        {
            if (!_isInteractivePoint(mouseButton.Position))
            {
                return false;
            }

            _onOpenChatRequested();
            return true;
        }

        if (mouseButton.ButtonIndex != MouseButton.Left)
        {
            return false;
        }

        if (!_isInteractivePoint(mouseButton.Position))
        {
            return false;
        }

        if (mouseButton.DoubleClick)
        {
            var direction = mouseButton.Position.X < (_window.Size.X * 0.5f)
                ? HorizontalDirection.Left
                : HorizontalDirection.Right;
            return TryStartWalk(direction);
        }

        _dragging = true;
        _dragPressPosition = mouseButton.Position;
        _dragStartPointerPosition = DisplayServer.MouseGetPosition();
        _dragStartWindowPosition = _window.Position;
        _locomotionController.StartDragging();
        ReportLocomotionPhase(LocomotionPhase.Dragging);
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
            var pointerMovement = (
                DisplayServer.MouseGetPosition() - _dragStartPointerPosition
            ).Length();
            var windowMovement = (
                _window.Position - _dragStartWindowPosition
            ).Length();
            var movement = Math.Max(pointerMovement, windowMovement);

            var releaseAction = LocomotionInputPolicy.DecideDragRelease(
                movement,
                _locomotionSettings.ClickMovementThresholdPixels,
                Input.IsKeyPressed(Key.Shift));
            _onDragReleased(releaseAction);
            switch (releaseAction)
            {
                case DragReleaseAction.Click:
                    _locomotionController.Cancel();
                    ReportLocomotionPhase(LocomotionPhase.Idle);
                    _onClicked(_dragPressPosition);
                    SavePosition();
                    break;
                case DragReleaseAction.Stay:
                    _locomotionController.Cancel();
                    ReportLocomotionPhase(LocomotionPhase.Idle);
                    SavePosition();
                    break;
                case DragReleaseAction.Fall:
                    StartFallFromCurrentPosition();
                    break;
                default:
                    throw new InvalidOperationException(
                        "Unknown drag-release action.");
            }
        }

        if (
            _locomotionController.IsActive &&
            _locomotionController.Phase != LocomotionPhase.Dragging &&
            MainWindowVisible
        )
        {
            var update = _locomotionController.Advance(delta);
            if (update.PositionChanged)
            {
                _window.Position = ToGodotPosition(update.Position);
            }

            if (update.PhaseChanged)
            {
                ReportLocomotionPhase(update.Phase);
                if (update.Phase == LocomotionPhase.Idle)
                {
                    SavePosition();
                }
            }
        }

        _topologyPollElapsed += delta;
        if (
            _topologyPollElapsed < TopologyPollIntervalSeconds ||
            !MainWindowVisible
        )
        {
            return;
        }

        _topologyPollElapsed = 0d;
        EnsureVisibleAndBounded(saveWhenMoved: true);
    }

    public bool TryStartWalk(HorizontalDirection direction)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var screens = ReadScreens();
        var currentScreen = FindScreenContainingWindowCenter(screens);
        if (currentScreen is null)
        {
            return false;
        }

        var started = _locomotionController.StartWalk(
            direction,
            ToPixelPoint(_window.Position),
            ToPixelSize(_window.Size),
            currentScreen.UsableArea);
        if (started)
        {
            ReportLocomotionPhase(_locomotionController.Phase);
        }

        return started;
    }

    public void CancelLocomotion()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _locomotionController.Cancel();
        ReportLocomotionPhase(LocomotionPhase.Idle);
    }

    private void StartFallFromCurrentPosition()
    {
        var screens = ReadScreens();
        var currentScreen = FindScreenContainingWindowCenter(screens);
        if (currentScreen is null)
        {
            _locomotionController.Cancel();
            ReportLocomotionPhase(LocomotionPhase.Idle);
            SavePosition();
            return;
        }

        _locomotionController.StartFall(
            ToPixelPoint(_window.Position),
            ToPixelSize(_window.Size),
            currentScreen.UsableArea);
        ReportLocomotionPhase(LocomotionPhase.Falling);
    }

    private void ReportLocomotionPhase(LocomotionPhase phase)
    {
        if (_reportedLocomotionPhase == phase)
        {
            return;
        }

        _reportedLocomotionPhase = phase;
        _onLocomotionPhaseChanged(phase);
        _logInformation($"The local locomotion phase changed to {phase}.");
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

    public bool TryShowMainWindow()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return TrayAvailable && ShowWindow();
    }

    public bool TryHideMainWindow()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return TrayAvailable && HideWindow();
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
        _trayMenu.AddItem("Open Chat", OpenChatMenuId);
        _trayMenu.AddItem("Model Settings", ProviderSettingsMenuId);
        _trayMenu.AddSeparator();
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
            _ = HideWindow();
            return;
        }

        RequestExit();
    }

    private void OnTrayMenuIdPressed(long id)
    {
        switch (id)
        {
            case OpenChatMenuId:
                _onOpenChatRequested();
                break;
            case ProviderSettingsMenuId:
                _onProviderSettingsRequested();
                break;
            case ShowMenuId:
                _ = ShowWindow();
                break;
            case HideMenuId:
                _ = HideWindow();
                break;
            case ExitMenuId:
                RequestExit();
                break;
        }
    }

    private bool ShowWindow()
    {
        EnsureVisibleAndBounded(saveWhenMoved: true);

        if (!_windowVisibilityController.TryShow(_nativeWindowHandle))
        {
            _logWarning("The main window could not be shown from the tray.");
            return false;
        }

        _window.GrabFocus();
        _logInformation("The main window was shown from the tray.");
        return true;
    }

    private bool HideWindow()
    {
        SavePosition();

        if (!_windowVisibilityController.TryHide(_nativeWindowHandle))
        {
            _logWarning(
                "The main window could not be hidden; DesktopPet will exit safely.");
            RequestExit();
            return false;
        }

        _logInformation("The main window was hidden to the tray.");
        return true;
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
