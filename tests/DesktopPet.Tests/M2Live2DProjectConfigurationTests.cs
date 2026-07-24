using System.Text.Json;
using DesktopPet.Infrastructure.Configuration;
using Xunit;

namespace DesktopPet.Tests;

public sealed class M2Live2DProjectConfigurationTests
{
    [Fact]
    public void PublicConfigurationKeepsLive2DDisabledAndPathFree()
    {
        var options = new DesktopPetOptions();
        var configuration = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "appsettings.json"));

        Assert.False(options.Live2D.Enabled);
        Assert.False(options.Live2D.AllowPackagedModelRoot);
        Assert.Equal(string.Empty, options.Live2D.ModelRoot);
        Assert.Equal(string.Empty, options.Live2D.ManifestFile);
        Assert.Contains("\"Enabled\": false", configuration);
        Assert.Contains("\"AllowPackagedModelRoot\": false", configuration);
        Assert.Contains("\"ModelRoot\": \"\"", configuration);
        Assert.Contains("\"ManifestFile\": \"\"", configuration);
        Assert.DoesNotContain("F:\\PersonalAssets", configuration);
    }

    [Fact]
    public void LocalRuntimeAndConfigurationAreIgnoredAndExcludedFromExport()
    {
        var repositoryRoot = FindRepositoryRoot();
        var gitIgnore = File.ReadAllText(Path.Combine(repositoryRoot, ".gitignore"));
        var exportPreset = File.ReadAllText(
            Path.Combine(repositoryRoot, "export_presets.cfg"));

        Assert.Contains("appsettings.Local.json", gitIgnore);
        Assert.Contains("/addons/gd_cubism/", gitIgnore);
        Assert.Contains("addons/gd_cubism/**", exportPreset);
    }

    [Fact]
    public void FrozenNativeBuildAndLocalSmokeEntryPointsExist()
    {
        var repositoryRoot = FindRepositoryRoot();
        foreach (var relativePath in new[]
                 {
                     "patches/gdcubism-v0.9.1-cubism-native-5-r5.patch",
                     "scripts/build-live2d-native.ps1",
                     "scripts/stage-live2d-local.ps1",
                     "scripts/live2d-smoke.ps1",
                     "scripts/run-live2d-local.ps1",
                     "scripts/live2d-lifecycle-stress.ps1",
                     "scripts/live2d-performance.ps1",
                     "scripts/live2d-dpi-check.ps1",
                     "scripts/live2d-sleep-resume.ps1",
                     "scripts/export-live2d-local.ps1",
                     "scripts/package-live2d-local.ps1",
                     "scripts/live2d-portable-smoke.ps1",
                     "scripts/live2d-fallback-smoke.ps1",
                     "scripts/live2d-mouth-smoke.ps1",
                     "scripts/templates/gd_cubism.local.template",
                 })
        {
            Assert.True(
                File.Exists(
                    Path.Combine(
                        repositoryRoot,
                        relativePath.Replace('/', Path.DirectorySeparatorChar))),
                $"Required M2-A file is missing: {relativePath}");
        }
    }

    [Fact]
    public void DomainAndApplicationRemainIndependentOfLive2DAndGodot()
    {
        var repositoryRoot = FindRepositoryRoot();
        foreach (var projectPath in new[]
                 {
                     Path.Combine(
                         repositoryRoot,
                         "src",
                         "Domain",
                         "DesktopPet.Domain.csproj"),
                     Path.Combine(
                         repositoryRoot,
                         "src",
                         "Application",
                         "DesktopPet.Application.csproj"),
                 })
        {
            var project = File.ReadAllText(projectPath);
            Assert.DoesNotContain("Godot", project, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("GDCubism", project, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Live2D", project, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void PresentationUsesDynamicNativeBoundaryWithoutUpstreamWrappers()
    {
        var repositoryRoot = FindRepositoryRoot();
        var adapter = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Visuals",
                "Live2D",
                "GodotLive2DVisualAdapter.cs"));
        var project = File.ReadAllText(
            Path.Combine(repositoryRoot, "DesktopPet.csproj"));

        Assert.Contains("ClassDB.ClassExists", adapter);
        Assert.Contains("ClassDB.Instantiate", adapter);
        Assert.Contains("parameter.Dispose()", adapter);
        Assert.DoesNotContain("GDCubismUserModelCS", adapter);
        Assert.DoesNotContain("gd_cubism", project, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PresentationDoesNotClearNativeOwnedLive2DContainers()
    {
        var adapter = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "src",
                "Presentation",
                "Visuals",
                "Live2D",
                "GodotLive2DVisualAdapter.cs"));

        Assert.Contains("meshes.Dispose()", adapter);
        Assert.Contains("motions.Dispose()", adapter);
        Assert.DoesNotContain("parameters.Clear()", adapter);
        Assert.DoesNotContain("meshes.Clear()", adapter);
        Assert.DoesNotContain("motions.Clear()", adapter);
    }

    [Fact]
    public void LocalLive2DSmokeIncludesAVisibleRenderWindow()
    {
        var smokeScript = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "scripts", "live2d-smoke.ps1"));

        Assert.Contains("\"--quit-after\",\n    \"180\"", smokeScript);
        Assert.Contains("--disable-build-servers", smokeScript);
        Assert.DoesNotContain("\"--build-solutions\"", smokeScript);
        Assert.Contains("DesktopPet M2 manifest mappings active.", smokeScript);
        Assert.Contains("DesktopPet M2 Windows visual region updated.", smokeScript);
        Assert.Contains(
            "Local Live2D headless build and visible render smoke completed.",
            smokeScript);
    }

    [Fact]
    public void LocalLive2DStagingInvalidatesStaleShaderCache()
    {
        var stagingScript = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "scripts", "stage-live2d-local.ps1"));

        Assert.Contains("*.gdshader", stagingScript);
        Assert.Contains("LastWriteTimeUtc", stagingScript);
        Assert.Contains("Godot recompiles local resources", stagingScript);
    }

    [Fact]
    public void LocalPortableIsExplicitReleaseOnlyAndCannotBecomeAPublicPackage()
    {
        var repositoryRoot = FindRepositoryRoot();
        var exportPreset = File.ReadAllText(
            Path.Combine(repositoryRoot, "export_presets.cfg"));
        var localExport = File.ReadAllText(
            Path.Combine(repositoryRoot, "scripts", "export-live2d-local.ps1"));
        var localPackage = File.ReadAllText(
            Path.Combine(repositoryRoot, "scripts", "package-live2d-local.ps1"));
        var portableSmoke = File.ReadAllText(
            Path.Combine(repositoryRoot, "scripts", "live2d-portable-smoke.ps1"));
        var publicPackage = File.ReadAllText(
            Path.Combine(repositoryRoot, "scripts", "package-portable.ps1"));

        Assert.Contains("Windows Desktop Local Live2D", exportPreset);
        Assert.Contains(
            "addons/gd_cubism/bin/libgd_cubism.windows.release.x86_64.dll",
            exportPreset);
        Assert.Contains("addons/gd_cubism/bin/*debug*.dll", exportPreset);
        Assert.Contains("--export-release", localExport);
        Assert.Contains("WaitForExit($TimeoutSeconds * 1000)", localExport);
        Assert.Contains("libgd_cubism.windows.release.x86_64.dll", localExport);
        Assert.Contains("libgd_cubism.windows.debug.x86_64.dll", localExport);
        Assert.Contains("[switch] $LocalUseOnly", localPackage);
        Assert.Contains("PRIVATE LOCAL-USE-ONLY PACKAGE", localPackage);
        Assert.Contains("AllowPackagedModelRoot = $true", localPackage);
        Assert.Contains("RedistributionApproved = $false", localPackage);
        Assert.Contains("PACKAGE_SHA256SUMS.txt", portableSmoke);
        Assert.Contains("Visual mode: Live2D.", portableSmoke);
        Assert.Contains("forbidden local Live2D assets", publicPackage);
    }

    [Fact]
    public void PackagedModelRootRequiresBothExplicitConfigurationAndExportTemplate()
    {
        var repositoryRoot = FindRepositoryRoot();
        var runtimeBootstrap = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Infrastructure",
                "Runtime",
                "RuntimeBootstrap.cs"));
        var controller = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Visuals",
                "PetVisualController.cs"));

        Assert.Contains("ResolvePackagedModelRoot", runtimeBootstrap);
        Assert.Contains("options.AllowPackagedModelRoot", runtimeBootstrap);
        Assert.Contains("OS.HasFeature(\"template\")", controller);
        Assert.Contains("allowModelRootInsideRepository:", controller);
    }

    [Fact]
    public void Live2DCanvasBoundsReplaceThePlaceholderPassthroughRegion()
    {
        var repositoryRoot = FindRepositoryRoot();
        var adapter = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Visuals",
                "Live2D",
                "GodotLive2DVisualAdapter.cs"));
        var controller = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Visuals",
                "PetVisualController.cs"));
        var bootstrap = File.ReadAllText(
            Path.Combine(repositoryRoot, "src", "Presentation", "Bootstrap.cs"));
        var shell = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Windowing",
                "DesktopWindowShell.cs"));

        Assert.Contains("origin_in_pixels", adapter);
        Assert.Contains("DisplayBounds", controller);
        Assert.Contains("ApplyLive2DMousePassthrough", bootstrap);
        Assert.Contains("ApplyLive2DMousePassthrough(Rect2 displayBounds)", shell);
        Assert.Contains("Godot also clips rendering outside this polygon", shell);
    }

    [Fact]
    public void M2ManifestSchemaAndSafeExampleExist()
    {
        var repositoryRoot = FindRepositoryRoot();
        var schemaPath = Path.Combine(
            repositoryRoot,
            "schemas",
            "pet-manifest.schema.json");
        var examplePath = Path.Combine(
            repositoryRoot,
            "scripts",
            "templates",
            "pet.manifest.local.example.json");

        Assert.True(File.Exists(schemaPath));
        Assert.True(File.Exists(examplePath));
        var schema = File.ReadAllText(schemaPath);
        var example = File.ReadAllText(examplePath);
        using var schemaDocument = JsonDocument.Parse(schema);
        using var exampleDocument = JsonDocument.Parse(example);
        Assert.Contains("\"schema_version\"", schema);
        Assert.Contains("\"hit_areas\"", schema);
        Assert.Contains("\"click_movement_threshold\"", schema);
        Assert.DoesNotContain(":\\", example);
        Assert.DoesNotContain("F:\\", example);
    }

    [Fact]
    public void Live2DAdapterOwnsLookMouthMotionExpressionAndPreciseHitMapping()
    {
        var adapter = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "src",
                "Presentation",
                "Visuals",
                "Live2D",
                "GodotLive2DVisualAdapter.cs"));

        Assert.Contains("GDCubismEffectTargetPoint", adapter);
        Assert.Contains("GDCubismEffectHitArea", adapter);
        Assert.Contains("start_motion", adapter);
        Assert.Contains("start_expression", adapter);
        Assert.Contains("set_hold", adapter);
        Assert.Contains("get_detail", adapter);
        Assert.Contains("vertices.Count == 3", adapter);
    }

    [Fact]
    public void WindowShellDelegatesOnlyHighLevelLocomotionToTheVisualBoundary()
    {
        var repositoryRoot = FindRepositoryRoot();
        var shell = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Windowing",
                "DesktopWindowShell.cs"));
        var locomotion = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Application",
                "Windowing",
                "LocomotionController.cs"));

        Assert.Contains("LocomotionController", shell);
        Assert.Contains("StartFall", shell);
        Assert.Contains("DoubleClick", shell);
        Assert.Contains("WindowPlacementPolicy.Clamp", locomotion);
        Assert.DoesNotContain("Godot", locomotion);
        Assert.DoesNotContain("Live2D", locomotion);
    }

    [Fact]
    public void HiddenWindowPausesTheCompleteLive2DVisualTree()
    {
        var repositoryRoot = FindRepositoryRoot();
        var adapter = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Visuals",
                "Live2D",
                "GodotLive2DVisualAdapter.cs"));
        var controller = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Visuals",
                "PetVisualController.cs"));
        var bootstrap = File.ReadAllText(
            Path.Combine(repositoryRoot, "src", "Presentation", "Bootstrap.cs"));
        var shell = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Windowing",
                "DesktopWindowShell.cs"));

        Assert.Contains("ProcessModeEnum.Disabled", adapter);
        Assert.Contains("ProcessModeEnum.Inherit", adapter);
        Assert.Contains("RenderingServer.RenderLoopEnabled", controller);
        Assert.Contains("OS.LowProcessorUsageMode", controller);
        Assert.Contains("SetPaused(!visible)", bootstrap);
        Assert.Contains("if (visible)", bootstrap);
        Assert.Contains("MainWindowVisible", shell);
    }

    [Fact]
    public void M2StabilityScriptsRequireRealAcceptanceDurationsAndLeakChecks()
    {
        var repositoryRoot = FindRepositoryRoot();
        var lifecycle = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "scripts",
                "live2d-lifecycle-stress.ps1"));
        var performance = File.ReadAllText(
            Path.Combine(repositoryRoot, "scripts", "live2d-performance.ps1"));
        var dpi = File.ReadAllText(
            Path.Combine(repositoryRoot, "scripts", "live2d-dpi-check.ps1"));
        var sleepResume = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "scripts",
                "live2d-sleep-resume.ps1"));
        var diagnosticController = File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Diagnostics",
                "M2RuntimeDiagnosticController.cs"));

        Assert.Contains("[int] $Cycles = 10", lifecycle);
        Assert.Contains("ObjectDB instances leaked", lifecycle);
        Assert.Contains("RID allocations?", lifecycle);
        Assert.Contains("[int] $VisibleDurationSeconds = 1800", performance);
        Assert.Contains("[int] $HiddenDurationSeconds = 120", performance);
        Assert.Contains("Win32_PerfFormattedData_GPUPerformanceCounters", performance);
        Assert.Contains("VisiblePrivateMemoryGrowthMb", performance);
        Assert.Contains("[ValidateSet(100, 125, 150)]", dpi);
        Assert.Contains("GetDpiForWindow", dpi);
        Assert.Contains("Win32_PowerManagementEvent", sleepResume);
        Assert.Contains("Power-Troubleshooter", sleepResume);
        Assert.Contains("CubismFramework::Dispose() is complete.", sleepResume);
        Assert.Contains("--m2-lifecycle-cycles=", diagnosticController);
        Assert.Contains("--m2-performance-visible-seconds=", diagnosticController);
        Assert.Contains("--m2-mouth-cycles=", diagnosticController);
        Assert.Contains("SetDiagnosticMouthOpen", File.ReadAllText(
            Path.Combine(
                repositoryRoot,
                "src",
                "Presentation",
                "Visuals",
                "PetVisualController.cs")));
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
