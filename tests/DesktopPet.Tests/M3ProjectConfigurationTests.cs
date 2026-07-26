using System.Text;
using DesktopPet.Application.Behaviors;
using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;
using Xunit;

namespace DesktopPet.Tests;

public sealed class M3ProjectConfigurationTests
{
    [Fact]
    public void DomainProjectRemainsDependencyFree()
    {
        var project = ReadRepositoryFile(
            "src",
            "Domain",
            "DesktopPet.Domain.csproj");

        Assert.DoesNotContain("ProjectReference", project);
        Assert.DoesNotContain("PackageReference", project);
        Assert.DoesNotContain("Godot", project);
        Assert.DoesNotContain("Serilog", project);
        Assert.DoesNotContain("Sqlite", project);
    }

    [Fact]
    public void ApplicationSchedulerUsesBoundedLowFrequencyDefaults()
    {
        var settings = LocalBehaviorSchedulerSettings.Default;

        settings.Validate();
        Assert.True(
            settings.EvaluationInterval >= TimeSpan.FromMilliseconds(250));
        Assert.True(settings.MinimumIdleDelay >= TimeSpan.FromSeconds(1));
        Assert.True(settings.MaximumIdleDelay >= settings.MinimumIdleDelay);
    }

    [Fact]
    public void PresentationMapsHighLevelBehaviorWithoutLeakingLive2DToDomain()
    {
        var bootstrap = ReadRepositoryFile(
            "src",
            "Presentation",
            "Bootstrap.cs");
        var visualController = ReadRepositoryFile(
            "src",
            "Presentation",
            "Visuals",
            "PetVisualController.cs");
        var domainSources = string.Join(
            Environment.NewLine,
            Directory.GetFiles(
                    Path.Combine(RepositoryRoot, "src", "Domain"),
                    "*.cs",
                    SearchOption.AllDirectories)
                .Select(File.ReadAllText));

        Assert.Contains("BehaviorService", bootstrap);
        Assert.Contains("ApplyBehavior(PetBehavior behavior)", visualController);
        Assert.DoesNotContain("Godot", domainSources);
        Assert.DoesNotContain("Live2D", domainSources);
        Assert.DoesNotContain("GDCubism", domainSources);
    }

    [Fact]
    public void FastBehaviorSwitchIsDebugOnlyAndHasASmokeScript()
    {
        var bootstrap = ReadRepositoryFile(
            "src",
            "Presentation",
            "Bootstrap.cs");
        var script = ReadRepositoryFile(
            "scripts",
            "m3-behavior-smoke.ps1");

        Assert.Contains("OS.IsDebugBuild()", bootstrap);
        Assert.Contains("--m3-fast-behavior", bootstrap);
        Assert.Contains("--m3-fast-behavior", script);
        Assert.Contains("DesktopPet M3 behavior completed.", script);
    }

    [Fact]
    public void M3DecisionAndManualAcceptanceChecklistExist()
    {
        Assert.True(
            File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "docs",
                    "decisions",
                    "ADR-007-domain-state-and-local-behavior.md")));
        Assert.True(
            File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "docs",
                    "windows-11-m3-behavior-acceptance.md")));
    }

    [Fact]
    public void M3TypesRemainHighLevelAndFrameworkIndependent()
    {
        Assert.Equal(
            BehaviorPriority.Dragging,
            ActionPolicy.GetPriority(BehaviorSource.Dragging));
        Assert.Equal(PetBehavior.Idle, new PetRuntimeState(DateTimeOffset.UtcNow)
            .CurrentBehavior);
    }

    private static string ReadRepositoryFile(params string[] pathParts)
    {
        var path = Path.Combine([RepositoryRoot, .. pathParts]);
        return File.ReadAllText(path, Encoding.UTF8);
    }

    private static string RepositoryRoot => FindRepositoryRoot();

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
            "Could not locate the DesktopPet repository root.");
    }
}
