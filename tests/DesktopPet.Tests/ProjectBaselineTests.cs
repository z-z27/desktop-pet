using DesktopPet.Application;
using DesktopPet.Domain;
using DesktopPet.Infrastructure;
using DesktopPet.Infrastructure.Configuration;
using DesktopPet.Infrastructure.Runtime;
using Xunit;

namespace DesktopPet.Tests;

public sealed class ProjectBaselineTests
{
    [Fact]
    public void ModularAssembliesUseTheExpectedNames()
    {
        Assert.Equal("DesktopPet.Domain", typeof(DomainModule).Assembly.GetName().Name);
        Assert.Equal(
            "DesktopPet.Application",
            typeof(ApplicationModule).Assembly.GetName().Name);
        Assert.Equal(
            "DesktopPet.Infrastructure",
            typeof(InfrastructureModule).Assembly.GetName().Name);
    }

    [Fact]
    public void LoggingDefaultsAreBoundedAndNonSecret()
    {
        var options = new DesktopPetOptions();

        Assert.Equal("Information", options.Logging.MinimumLevel);
        Assert.InRange(options.Logging.RetainedFileCountLimit, 1, 31);
        Assert.InRange(
            options.Logging.FileSizeLimitBytes,
            1024 * 1024,
            100 * 1024 * 1024);
    }

    [Fact]
    public void RuntimePathsUseTheWindowsLocalApplicationDataRoot()
    {
        var expectedRoot =
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        Assert.StartsWith(expectedRoot, RuntimePaths.GetApplicationDataDirectory());
        Assert.EndsWith(
            Path.Combine("DesktopPet", "logs"),
            RuntimePaths.GetLogDirectory());
        Assert.EndsWith(
            Path.Combine("DesktopPet", "config"),
            RuntimePaths.GetConfigurationDirectory());
        Assert.EndsWith(
            Path.Combine("DesktopPet", "config", "window-placement.json"),
            RuntimePaths.GetWindowPlacementFilePath());
    }

    [Fact]
    public void M0ControlAndReleaseFilesExist()
    {
        var repositoryRoot = FindRepositoryRoot();
        var requiredFiles = new[]
        {
            "PROJECT_PLAN.md",
            ".github/workflows/ci.yml",
            "export_presets.cfg",
            "scripts/restore.ps1",
            "scripts/godot-smoke.ps1",
            "scripts/export-windows.ps1",
            "scripts/package-portable.ps1",
            "assets/pets/default/placeholder.svg",
        };

        foreach (var relativePath in requiredFiles)
        {
            var fullPath = Path.Combine(
                repositoryRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar));

            Assert.True(File.Exists(fullPath), $"Required M0 file is missing: {relativePath}");
        }
    }

    [Fact]
    public void MainSceneUsesOnlyTheStaticPlaceholderVisual()
    {
        var repositoryRoot = FindRepositoryRoot();
        var mainScene = File.ReadAllText(
            Path.Combine(repositoryRoot, "scenes", "bootstrap", "Main.tscn"));

        Assert.Contains("assets/pets/default/placeholder.svg", mainScene);
        Assert.Contains("PlaceholderPet", mainScene);
        Assert.DoesNotContain("AnimatedSprite2D", mainScene);
        Assert.DoesNotContain("AnimationPlayer", mainScene);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "project.godot")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate the DesktopPet repository root from the test output directory.");
    }
}
