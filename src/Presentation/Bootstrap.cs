using DesktopPet.Application.Windowing;
using DesktopPet.Infrastructure.Runtime;
using DesktopPet.Presentation.Windowing;
using Godot;

namespace DesktopPet.Presentation;

public partial class Bootstrap : Node
{
    private RuntimeHost? _runtimeHost;
    private DesktopWindowShell? _desktopWindowShell;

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
            message => _runtimeHost.Logger.Information("{Message}", message),
            message => _runtimeHost.Logger.Warning("{Message}", message));
        _desktopWindowShell.Initialize();

        GD.Print(
            $"DesktopPet M1 transparent shell loaded. " +
            $"Tray available: {_desktopWindowShell.TrayAvailable}.");
    }

    public override void _Process(double delta)
    {
        _desktopWindowShell?.Process(delta);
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
        _desktopWindowShell?.Dispose();
        _desktopWindowShell = null;
        _runtimeHost?.Dispose();
        _runtimeHost = null;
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
