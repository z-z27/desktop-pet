using System.Text.Json;
using DesktopPet.Presentation.Visuals.Live2D;
using Xunit;

namespace DesktopPet.Tests;

public sealed class Live2DModelPackageValidatorTests : IDisposable
{
    private readonly string _temporaryRoot;
    private readonly string _repositoryRoot;
    private readonly string _modelRoot;

    public Live2DModelPackageValidatorTests()
    {
        _temporaryRoot = Path.Combine(
            Path.GetTempPath(),
            "DesktopPet.Tests",
            Guid.NewGuid().ToString("N"));
        _repositoryRoot = Path.Combine(_temporaryRoot, "repository");
        _modelRoot = Path.Combine(_temporaryRoot, "external-model");
        Directory.CreateDirectory(_repositoryRoot);
        Directory.CreateDirectory(_modelRoot);
    }

    [Fact]
    public void ValidExternalPackageReturnsBoundedMetadata()
    {
        WritePackage(_modelRoot);

        var result = Live2DModelPackageValidator.Validate(
            _modelRoot,
            "Test.model3.json",
            _repositoryRoot);

        Assert.True(result.IsValid);
        Assert.Equal(Live2DModelPackageError.None, result.Error);
        Assert.NotNull(result.Package);
        Assert.Equal("Test", result.Package.Id);
        Assert.Equal(3, result.Package.ModelVersion);
        Assert.Equal(1, result.Package.TextureCount);
        Assert.Equal(1, result.Package.MotionCount);
        Assert.Equal(1, result.Package.ExpressionCount);
        Assert.Equal(1, result.Package.MotionGroups["Idle"]);
        Assert.Contains("happy", result.Package.ExpressionIds);
        Assert.Equal("HitAreaBody", result.Package.HitAreas["Body"]);
    }

    [Fact]
    public void ModelRootInsideRepositoryIsRejected()
    {
        var repositoryModelRoot = Path.Combine(_repositoryRoot, "private-model");
        WritePackage(repositoryModelRoot);

        var result = Live2DModelPackageValidator.Validate(
            repositoryModelRoot,
            "Test.model3.json",
            _repositoryRoot);

        Assert.False(result.IsValid);
        Assert.Equal(Live2DModelPackageError.ModelRootInsideRepository, result.Error);
    }

    [Fact]
    public void ExplicitPackagedModelRootIsAcceptedForAnExportedRuntime()
    {
        var packagedModelRoot = Path.Combine(
            _repositoryRoot,
            "private-assets",
            "model");
        WritePackage(packagedModelRoot);

        var result = Live2DModelPackageValidator.Validate(
            packagedModelRoot,
            "Test.model3.json",
            _repositoryRoot,
            allowModelRootInsideRepository: true);

        Assert.True(result.IsValid);
        Assert.Equal(Live2DModelPackageError.None, result.Error);
    }

    [Fact]
    public void TextureTraversalIsRejectedEvenWhenTheTargetExists()
    {
        WritePackage(_modelRoot, textureReference: "../outside.png");
        File.WriteAllBytes(Path.Combine(_temporaryRoot, "outside.png"), [0]);

        var result = Live2DModelPackageValidator.Validate(
            _modelRoot,
            "Test.model3.json",
            _repositoryRoot);

        Assert.False(result.IsValid);
        Assert.Equal(Live2DModelPackageError.UnsafeResourceReference, result.Error);
    }

    [Fact]
    public void MissingMocReturnsAStableErrorCode()
    {
        WritePackage(_modelRoot);
        File.Delete(Path.Combine(_modelRoot, "Test.moc3"));

        var result = Live2DModelPackageValidator.Validate(
            _modelRoot,
            "Test.model3.json",
            _repositoryRoot);

        Assert.False(result.IsValid);
        Assert.Equal(Live2DModelPackageError.MissingMoc, result.Error);
    }

    [Fact]
    public void RootedModelFileIsRejected()
    {
        WritePackage(_modelRoot);

        var result = Live2DModelPackageValidator.Validate(
            _modelRoot,
            Path.Combine(_modelRoot, "Test.model3.json"),
            _repositoryRoot);

        Assert.False(result.IsValid);
        Assert.Equal(Live2DModelPackageError.UnsafeModelPath, result.Error);
    }

    [Fact]
    public void MissingOptionalSoundDoesNotRejectTheVisualModel()
    {
        WritePackage(_modelRoot);
        File.Delete(Path.Combine(_modelRoot, "sounds", "idle.wav"));

        var result = Live2DModelPackageValidator.Validate(
            _modelRoot,
            "Test.model3.json",
            _repositoryRoot);

        Assert.True(result.IsValid);
        Assert.Equal(Live2DModelPackageError.None, result.Error);
    }

    public void Dispose()
    {
        if (Directory.Exists(_temporaryRoot))
        {
            Directory.Delete(_temporaryRoot, recursive: true);
        }
    }

    private static void WritePackage(
        string root,
        string textureReference = "textures/texture_00.png")
    {
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "textures"));
        Directory.CreateDirectory(Path.Combine(root, "expressions"));
        Directory.CreateDirectory(Path.Combine(root, "motions"));
        Directory.CreateDirectory(Path.Combine(root, "sounds"));

        File.WriteAllBytes(Path.Combine(root, "Test.moc3"), [0]);
        File.WriteAllBytes(Path.Combine(root, "textures", "texture_00.png"), [0]);
        File.WriteAllText(Path.Combine(root, "Test.physics3.json"), "{}");
        File.WriteAllText(
            Path.Combine(root, "expressions", "happy.exp3.json"),
            "{}");
        File.WriteAllText(
            Path.Combine(root, "motions", "idle.motion3.json"),
            "{}");
        File.WriteAllBytes(Path.Combine(root, "sounds", "idle.wav"), [0]);

        var manifest = new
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
                Textures = new[] { textureReference },
                Physics = "Test.physics3.json",
                Expressions = new[]
                {
                    new
                    {
                        Name = "happy",
                        File = "expressions/happy.exp3.json",
                    },
                },
                Motions = new Dictionary<string, object[]>
                {
                    ["Idle"] =
                    [
                        new
                        {
                            File = "motions/idle.motion3.json",
                            Sound = "sounds/idle.wav",
                        },
                    ],
                },
            },
        };

        File.WriteAllText(
            Path.Combine(root, "Test.model3.json"),
            JsonSerializer.Serialize(manifest));
    }
}
