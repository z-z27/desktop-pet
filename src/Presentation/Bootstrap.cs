using DesktopPet.Application.Windowing;
using DesktopPet.Infrastructure.Runtime;
using DesktopPet.Presentation.Diagnostics;
using DesktopPet.Presentation.Visuals;
using DesktopPet.Presentation.Windowing;
using Godot;

namespace DesktopPet.Presentation;

public partial class Bootstrap : Node
{
    private RuntimeHost? _runtimeHost;
    private DesktopWindowShell? _desktopWindowShell;
    private PetVisualController? _petVisualController;
    private M2RuntimeDiagnosticController? _m2RuntimeDiagnosticController;

    public override void _Ready()
    {
        var projectDirectory = ResolveConfigurationDirectory();
        _runtimeHost = RuntimeBootstrap.Create(projectDirectory);
        var placementStore = _runtimeHost.Services.GetService(
                typeof(IWindowPlacementStore)) as IWindowPlacementStore
            ?? throw new InvalidOperationException(
                "The window placement store is not registered.");
        var windowVisibilityController = _runtimeHost.Services.GetService(
                typeof(IWindowVisibilityController)) as IWindowVisibilityController
            ?? throw new InvalidOperationException(
                "The window visibility controller is not registered.");

        _desktopWindowShell = new DesktopWindowShell(
            GetWindow(),
            GetTree(),
            GetNode<PopupMenu>("TrayMenu"),
            GetNode<StatusIndicator>("TrayIndicator"),
            placementStore,
            windowVisibilityController,
            position =>
                _petVisualController?.IsInteractivePoint(position) ?? true,
            position =>
            {
                _petVisualController?.HandleClick(position);
            },
            phase => _petVisualController?.ApplyLocomotionPhase(phase),
            message => _runtimeHost.Logger.Information("{Message}", message),
            message => _runtimeHost.Logger.Warning("{Message}", message));
        _desktopWindowShell.Initialize();

        _petVisualController = new PetVisualController(
            this,
            GetNode<Sprite2D>("PlaceholderPet"),
            _runtimeHost.Settings.Live2D,
            projectDirectory,
            message => _runtimeHost.Logger.Information("{Message}", message),
            message => _runtimeHost.Logger.Warning("{Message}", message));
        _petVisualController.Initialize();
        ConfigureVisualForWindowShell();

        if (OS.IsDebugBuild())
        {
            _m2RuntimeDiagnosticController =
                M2RuntimeDiagnosticController.TryCreate(
                    OS.GetCmdlineUserArgs(),
                    () => _petVisualController?.Unload(),
                    ReloadVisualForDiagnostics,
                    () => _desktopWindowShell?.TryHideMainWindow() == true,
                    () => _desktopWindowShell?.TryShowMainWindow() == true,
                    () => _desktopWindowShell?.MainWindowVisible == true,
                    () => _petVisualController?.Mode == PetVisualMode.Live2D,
                    value => _petVisualController?.SetDiagnosticMouthOpen(value),
                    () => _petVisualController?.ReleaseDiagnosticMouth(),
                    message => GD.Print(message),
                    message => GD.PrintErr(message),
                    exitCode => GetTree().Quit(exitCode));
        }

        GD.Print(
            $"DesktopPet M1 transparent shell loaded. " +
            $"Tray available: {_desktopWindowShell.TrayAvailable}. " +
            $"Visual mode: {_petVisualController.Mode}.");
    }

    public override void _Process(double delta)
    {
        _desktopWindowShell?.Process(delta);
        var visible = _desktopWindowShell?.MainWindowVisible ?? true;
        _petVisualController?.SetPaused(!visible);
        if (visible)
        {
            var pointer = DisplayServer.MouseGetPosition() - GetWindow().Position;
            _petVisualController?.Process(
                delta,
                new Vector2(pointer.X, pointer.Y));
        }

        _m2RuntimeDiagnosticController?.Process(delta);
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (_desktopWindowShell?.HandleInput(inputEvent) == true)
        {
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _ExitTree()
    {
        _m2RuntimeDiagnosticController = null;
        _petVisualController?.Dispose();
        _petVisualController = null;
        _desktopWindowShell?.Dispose();
        _desktopWindowShell = null;
        _runtimeHost?.Dispose();
        _runtimeHost = null;
    }

    private bool ReloadVisualForDiagnostics()
    {
        if (_petVisualController?.Reload() != true)
        {
            return false;
        }

        ConfigureVisualForWindowShell();
        return true;
    }

    private void ConfigureVisualForWindowShell()
    {
        if (_desktopWindowShell is null || _petVisualController is null)
        {
            return;
        }

        _desktopWindowShell.ConfigureLocomotion(
            _petVisualController.LocomotionSettings);
        if (
            _petVisualController.Mode == PetVisualMode.Live2D &&
            _petVisualController.DisplayBounds is { } live2DDisplayBounds
        )
        {
            _desktopWindowShell.ApplyLive2DMousePassthrough(live2DDisplayBounds);
        }
    }

    private static string ResolveConfigurationDirectory()
    {
        var projectDirectory = ProjectSettings.GlobalizePath("res://");
        if (
            !string.IsNullOrWhiteSpace(projectDirectory) &&
            Directory.Exists(projectDirectory)
        )
        {
            return projectDirectory;
        }

        var executableDirectory = Path.GetDirectoryName(OS.GetExecutablePath());
        if (
            !string.IsNullOrWhiteSpace(executableDirectory) &&
            Directory.Exists(executableDirectory)
        )
        {
            return executableDirectory;
        }

        throw new DirectoryNotFoundException(
            "DesktopPet could not resolve a configuration base directory.");
    }
}
