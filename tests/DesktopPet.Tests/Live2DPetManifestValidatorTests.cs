using System.Text.Json;
using DesktopPet.Presentation.Visuals.Live2D;
using Xunit;

namespace DesktopPet.Tests;

public sealed class Live2DPetManifestValidatorTests : IDisposable
{
    private readonly string _temporaryRoot;
    private readonly string _repositoryRoot;
    private readonly string _modelRoot;

    public Live2DPetManifestValidatorTests()
    {
        _temporaryRoot = Path.Combine(
            Path.GetTempPath(),
            "DesktopPet.Manifest.Tests",
            Guid.NewGuid().ToString("N"));
        _repositoryRoot = Path.Combine(_temporaryRoot, "repository");
        _modelRoot = Path.Combine(_temporaryRoot, "external-model");
        Directory.CreateDirectory(_repositoryRoot);
        Directory.CreateDirectory(_modelRoot);
    }

    [Fact]
    public void ValidManifestReturnsBoundedMappingsAndLocomotion()
    {
        WriteModelPackage();
        WriteManifest();

        var result = Live2DPetManifestValidator.Validate(
            _modelRoot,
            "pet.manifest.json",
            _repositoryRoot);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Manifest);
        Assert.Equal("test_pet", result.Manifest.Id);
        Assert.Equal(2, result.Manifest.Motions.Count);
        Assert.Single(result.Manifest.Expressions);
        Assert.Single(result.Manifest.HitAreas);
        Assert.Equal(96d, result.Manifest.Locomotion.WalkSpeedPixelsPerSecond);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void ManifestTraversalIsRejectedBeforeReadingAFile()
    {
        WriteModelPackage();
        File.WriteAllText(
            Path.Combine(_temporaryRoot, "outside.manifest.json"),
            "{}");

        var result = Live2DPetManifestValidator.Validate(
            _modelRoot,
            "../outside.manifest.json",
            _repositoryRoot);

        Assert.False(result.IsValid);
        Assert.Equal(Live2DPetManifestError.UnsafeManifestPath, result.Error);
    }

    [Fact]
    public void MissingRequiredParameterMappingRejectsTheManifest()
    {
        WriteModelPackage();
        WriteManifest(includeBreathParameter: false);

        var result = Live2DPetManifestValidator.Validate(
            _modelRoot,
            "pet.manifest.json",
            _repositoryRoot);

        Assert.False(result.IsValid);
        Assert.Equal(Live2DPetManifestError.InvalidParameterMapping, result.Error);
    }

    [Fact]
    public void ExplicitPackagedManifestIsAcceptedInsideAnExportedRuntime()
    {
        var packagedRoot = Path.Combine(
            _repositoryRoot,
            "private-assets",
            "model");
        Directory.CreateDirectory(packagedRoot);
        CopyModelPackageTo(packagedRoot);
        WriteManifest(packagedRoot);

        var result = Live2DPetManifestValidator.Validate(
            packagedRoot,
            "pet.manifest.json",
            _repositoryRoot,
            allowModelRootInsideRepository: true);

        Assert.True(result.IsValid);
        Assert.Equal(Live2DPetManifestError.None, result.Error);
    }

    [Fact]
    public void MissingNonCriticalMotionUsesDocumentedIdleFallback()
    {
        WriteModelPackage();
        WriteManifest(includeUnavailableFallMotion: true);

        var result = Live2DPetManifestValidator.Validate(
            _modelRoot,
            "pet.manifest.json",
            _repositoryRoot);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Manifest);
        Assert.Contains("motion_fall_unavailable", result.Warnings);

        var resolved = Live2DActionMappingResolver.ResolveMotion(
            result.Manifest,
            Live2DVisualAction.Fall,
            out var resolvedAction);

        Assert.NotNull(resolved);
        Assert.Equal(Live2DVisualAction.Idle, resolvedAction);
        Assert.Equal("Idle", resolved.Group);
    }

    [Fact]
    public void UnknownActionNameIsRejectedRatherThanBecomingExecutableBehavior()
    {
        WriteModelPackage();
        WriteManifest(addUnknownAction: true);

        var result = Live2DPetManifestValidator.Validate(
            _modelRoot,
            "pet.manifest.json",
            _repositoryRoot);

        Assert.False(result.IsValid);
        Assert.Equal(Live2DPetManifestError.InvalidActionMapping, result.Error);
    }

    public void Dispose()
    {
        if (Directory.Exists(_temporaryRoot))
        {
            Directory.Delete(_temporaryRoot, recursive: true);
        }
    }

    private void WriteModelPackage()
    {
        WriteModelPackage(_modelRoot);
    }

    private static void WriteModelPackage(string modelRoot)
    {
        Directory.CreateDirectory(Path.Combine(modelRoot, "textures"));
        Directory.CreateDirectory(Path.Combine(modelRoot, "motions"));
        Directory.CreateDirectory(Path.Combine(modelRoot, "expressions"));
        File.WriteAllBytes(Path.Combine(modelRoot, "Test.moc3"), [0]);
        File.WriteAllBytes(
            Path.Combine(modelRoot, "textures", "texture.png"),
            [0]);
        File.WriteAllText(
            Path.Combine(modelRoot, "motions", "idle.motion3.json"),
            "{}");
        File.WriteAllText(
            Path.Combine(modelRoot, "motions", "tap.motion3.json"),
            "{}");
        File.WriteAllText(
            Path.Combine(modelRoot, "expressions", "happy.exp3.json"),
            "{}");

        var model = new
        {
            Version = 3,
            HitAreas = new[]
            {
                new
                {
                    Name = "Body",
                    Id = "HitAreaBody",
                },
            },
            FileReferences = new
            {
                Moc = "Test.moc3",
                Textures = new[] { "textures/texture.png" },
                Motions = new Dictionary<string, object[]>
                {
                    ["Idle"] =
                    [
                        new { File = "motions/idle.motion3.json" },
                    ],
                    ["TapBody"] =
                    [
                        new { File = "motions/tap.motion3.json" },
                    ],
                },
                Expressions = new[]
                {
                    new
                    {
                        Name = "happy",
                        File = "expressions/happy.exp3.json",
                    },
                },
            },
        };
        File.WriteAllText(
            Path.Combine(modelRoot, "Test.model3.json"),
            JsonSerializer.Serialize(model));
    }

    private void WriteManifest(
        bool includeBreathParameter = true,
        bool includeUnavailableFallMotion = false,
        bool addUnknownAction = false)
    {
        WriteManifest(
            _modelRoot,
            includeBreathParameter,
            includeUnavailableFallMotion,
            addUnknownAction);
    }

    private static void WriteManifest(
        string modelRoot,
        bool includeBreathParameter = true,
        bool includeUnavailableFallMotion = false,
        bool addUnknownAction = false)
    {
        var parameters = new Dictionary<string, string>
        {
            ["angle_x"] = "ParamAngleX",
            ["angle_y"] = "ParamAngleY",
            ["angle_z"] = "ParamAngleZ",
            ["body_angle_x"] = "ParamBodyAngleX",
            ["eye_l_open"] = "ParamEyeLOpen",
            ["eye_r_open"] = "ParamEyeROpen",
            ["eye_ball_x"] = "ParamEyeBallX",
            ["eye_ball_y"] = "ParamEyeBallY",
            ["mouth_open"] = "ParamMouthOpenY",
            ["mouth_form"] = "ParamMouthForm",
        };
        if (includeBreathParameter)
        {
            parameters["breath"] = "ParamBreath";
        }

        var motions = new Dictionary<string, object>
        {
            ["idle"] = new { group = "Idle", index = 0, loop = true },
            ["tap_body"] = new { group = "TapBody", index = 0, loop = false },
        };
        if (includeUnavailableFallMotion)
        {
            motions["fall"] = new { group = "Fall", index = 0, loop = false };
        }

        if (addUnknownAction)
        {
            motions["execute_command"] =
                new { group = "TapBody", index = 0, loop = false };
        }

        var manifest = new
        {
            schema_version = 1,
            id = "test_pet",
            display_name = "Test Pet",
            version = "1.0.0",
            runtime = new
            {
                kind = "live2d_cubism",
                model_file = "Test.model3.json",
            },
            visual = new
            {
                default_height = 300,
                facing_direction = "front",
                pivot = "feet_center",
                bubble_anchor = new { x = 0d, y = -0.9d },
            },
            parameters,
            motions,
            expressions = new Dictionary<string, string>
            {
                ["happy"] = "happy",
            },
            hit_areas = new[]
            {
                new
                {
                    name = "Body",
                    drawable_id = "HitAreaBody",
                    action = "tap_body",
                },
            },
            behavior = new
            {
                walk_speed = 96d,
                walk_distance = 160,
                gravity = 1800d,
                maximum_fall_speed = 900d,
                landing_duration = 0.25d,
                click_movement_threshold = 6d,
            },
        };

        File.WriteAllText(
            Path.Combine(modelRoot, "pet.manifest.json"),
            JsonSerializer.Serialize(manifest));
    }

    private void CopyModelPackageTo(string destination)
    {
        WriteModelPackage(destination);
    }
}
