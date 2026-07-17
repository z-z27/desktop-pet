using Xunit;

namespace DesktopPet.Tests;

public sealed class M1ProjectConfigurationTests
{
    [Fact]
    public void GodotProjectEnablesTheTransparentSafeCloseWindowShell()
    {
        var projectSettings = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "project.godot"));

        Assert.Contains("config/auto_accept_quit=false", projectSettings);
        Assert.Contains("window/per_pixel_transparency/allowed=true", projectSettings);
        Assert.Contains("window/size/always_on_top=true", projectSettings);
        Assert.Contains("window/size/borderless=true", projectSettings);
        Assert.Contains("window/size/resizable=false", projectSettings);
        Assert.Contains("window/size/transparent=true", projectSettings);
        Assert.Contains("viewport/transparent_background=true", projectSettings);
    }

    [Fact]
    public void MainSceneContainsTrayNodesWithoutAddingAnimation()
    {
        var mainScene = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "scenes",
                "bootstrap",
                "Main.tscn"));

        Assert.Contains("type=\"PopupMenu\"", mainScene);
        Assert.Contains("type=\"StatusIndicator\"", mainScene);
        Assert.DoesNotContain("AnimatedSprite2D", mainScene);
        Assert.DoesNotContain("AnimationPlayer", mainScene);
    }

    [Fact]
    public void WindowShellUsesGodotApisAndDelegatesRootWindowVisibility()
    {
        var shellSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "src",
                "Presentation",
                "Windowing",
                "DesktopWindowShell.cs"));

        Assert.Contains("WindowSetMousePassthrough", shellSource);
        Assert.Contains("StartDrag", shellSource);
        Assert.Contains("ScreenGetUsableRect", shellSource);
        Assert.Contains("StatusIndicator", shellSource);
        Assert.Contains("WindowGetNativeHandle", shellSource);
        Assert.Contains("TryShow", shellSource);
        Assert.Contains("TryHide", shellSource);
        Assert.DoesNotContain("_window.Show()", shellSource);
        Assert.DoesNotContain("_window.Hide()", shellSource);
        Assert.DoesNotContain("DllImport", shellSource);
    }

    [Fact]
    public void WindowsVisibilityAdapterUsesOnlyTheNarrowUser32Surface()
    {
        var adapterSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "src",
                "Infrastructure",
                "Windowing",
                "WindowsWindowVisibilityController.cs"));

        Assert.Contains("user32.dll", adapterSource);
        Assert.Contains("IsWindow", adapterSource);
        Assert.Contains("IsWindowVisible", adapterSource);
        Assert.Contains("ShowWindow", adapterSource);
        Assert.DoesNotContain("SetWindowLong", adapterSource);
        Assert.DoesNotContain("SendMessage", adapterSource);
    }

    [Fact]
    public void M1DecisionAndManualAcceptanceChecklistExist()
    {
        var repositoryRoot = FindRepositoryRoot();

        Assert.True(
            File.Exists(
                Path.Combine(
                    repositoryRoot,
                    "docs",
                    "decisions",
                    "ADR-005-windows-window-mode.md")));
        Assert.True(
            File.Exists(
                Path.Combine(
                    repositoryRoot,
                    "docs",
                    "windows-11-m1-acceptance.md")));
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
