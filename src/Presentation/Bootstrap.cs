using DesktopPet.Infrastructure.Runtime;
using Godot;

namespace DesktopPet.Presentation;

public partial class Bootstrap : Node
{
    private RuntimeHost? _runtimeHost;

    public override void _Ready()
    {
        var projectDirectory = ResolveConfigurationDirectory();
        _runtimeHost = RuntimeBootstrap.Create(projectDirectory);

        GD.Print("DesktopPet M0 main scene loaded.");
    }

    public override void _ExitTree()
    {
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
