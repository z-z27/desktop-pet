using System.Text.Json;

namespace DesktopPet.Presentation.Visuals.Live2D;

public enum Live2DModelPackageError
{
    None,
    ModelRootMissing,
    ModelRootMustBeAbsolute,
    ModelRootInsideRepository,
    ModelRootUnavailable,
    ModelFileMissing,
    UnsafeModelPath,
    InvalidModelJson,
    UnsupportedModelVersion,
    MissingFileReferences,
    MissingMoc,
    MissingTexture,
    UnsafeResourceReference,
    MissingResource,
}

public sealed record Live2DModelPackage(
    string Id,
    string RootDirectory,
    string ModelPath,
    int ModelVersion,
    int TextureCount,
    int MotionCount,
    int ExpressionCount,
    IReadOnlyDictionary<string, int> MotionGroups,
    IReadOnlyCollection<string> ExpressionIds,
    IReadOnlyDictionary<string, string> HitAreas);

public sealed record Live2DModelPackageValidationResult(
    Live2DModelPackage? Package,
    Live2DModelPackageError Error)
{
    public bool IsValid => Package is not null && Error == Live2DModelPackageError.None;
}

public static class Live2DModelPackageValidator
{
    private const int MaximumJsonDepth = 64;

    public static Live2DModelPackageValidationResult Validate(
        string? modelRoot,
        string? modelFile,
        string repositoryRoot,
        bool allowModelRootInsideRepository = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);

        if (string.IsNullOrWhiteSpace(modelRoot))
        {
            return Invalid(Live2DModelPackageError.ModelRootMissing);
        }

        if (!Path.IsPathFullyQualified(modelRoot))
        {
            return Invalid(Live2DModelPackageError.ModelRootMustBeAbsolute);
        }

        string resolvedRoot;
        string resolvedRepositoryRoot;
        try
        {
            resolvedRoot = NormalizeDirectory(modelRoot);
            resolvedRepositoryRoot = NormalizeDirectory(repositoryRoot);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Invalid(Live2DModelPackageError.ModelRootUnavailable);
        }

        if (
            !allowModelRootInsideRepository &&
            IsWithin(resolvedRepositoryRoot, resolvedRoot)
        )
        {
            return Invalid(Live2DModelPackageError.ModelRootInsideRepository);
        }

        if (!Directory.Exists(resolvedRoot))
        {
            return Invalid(Live2DModelPackageError.ModelRootUnavailable);
        }

        if (string.IsNullOrWhiteSpace(modelFile))
        {
            return Invalid(Live2DModelPackageError.ModelFileMissing);
        }

        if (!TryResolveReference(
                resolvedRoot,
                modelFile,
                ".model3.json",
                out var modelPath,
                out var modelPathError))
        {
            return Invalid(
                modelPathError == ReferenceError.Missing
                    ? Live2DModelPackageError.ModelFileMissing
                    : Live2DModelPackageError.UnsafeModelPath);
        }

        try
        {
            using var stream = new FileStream(
                modelPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
            using var document = JsonDocument.Parse(
                stream,
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                    MaxDepth = MaximumJsonDepth,
                });

            var root = document.RootElement;
            if (
                !root.TryGetProperty("Version", out var versionElement) ||
                !versionElement.TryGetInt32(out var version) ||
                version != 3
            )
            {
                return Invalid(Live2DModelPackageError.UnsupportedModelVersion);
            }

            if (
                !root.TryGetProperty("FileReferences", out var references) ||
                references.ValueKind != JsonValueKind.Object
            )
            {
                return Invalid(Live2DModelPackageError.MissingFileReferences);
            }

            var requiredMoc = ValidateStringReference(
                resolvedRoot,
                references,
                "Moc",
                ".moc3",
                required: true);
            if (requiredMoc != Live2DModelPackageError.None)
            {
                return Invalid(
                    requiredMoc == Live2DModelPackageError.MissingResource
                        ? Live2DModelPackageError.MissingMoc
                        : requiredMoc);
            }

            if (
                !references.TryGetProperty("Textures", out var textures) ||
                textures.ValueKind != JsonValueKind.Array ||
                textures.GetArrayLength() == 0
            )
            {
                return Invalid(Live2DModelPackageError.MissingTexture);
            }

            foreach (var texture in textures.EnumerateArray())
            {
                var error = ValidateReferenceValue(
                    resolvedRoot,
                    texture,
                    ".png");
                if (error != Live2DModelPackageError.None)
                {
                    return Invalid(
                        error == Live2DModelPackageError.MissingResource
                            ? Live2DModelPackageError.MissingTexture
                            : error);
                }
            }

            foreach (var optionalReference in new[]
                     {
                         (Name: "Physics", Suffix: ".physics3.json"),
                         (Name: "Pose", Suffix: ".pose3.json"),
                         (Name: "DisplayInfo", Suffix: ".cdi3.json"),
                         (Name: "UserData", Suffix: ".userdata3.json"),
                     })
            {
                var error = ValidateStringReference(
                    resolvedRoot,
                    references,
                    optionalReference.Name,
                    optionalReference.Suffix,
                    required: false);
                if (error != Live2DModelPackageError.None)
                {
                    return Invalid(error);
                }
            }

            var expressionCount = ValidateExpressions(
                resolvedRoot,
                references,
                out var expressionIds,
                out var expressionError);
            if (expressionError != Live2DModelPackageError.None)
            {
                return Invalid(expressionError);
            }

            var motionCount = ValidateMotions(
                resolvedRoot,
                references,
                out var motionGroups,
                out var motionError);
            if (motionError != Live2DModelPackageError.None)
            {
                return Invalid(motionError);
            }

            var hitAreas = ValidateHitAreas(root, out var hitAreaError);
            if (hitAreaError != Live2DModelPackageError.None)
            {
                return Invalid(hitAreaError);
            }

            var fileName = Path.GetFileName(modelPath);
            var id = fileName.EndsWith(
                ".model3.json",
                StringComparison.OrdinalIgnoreCase)
                ? fileName[..^".model3.json".Length]
                : "local-model";

            return new Live2DModelPackageValidationResult(
                new Live2DModelPackage(
                    id,
                    resolvedRoot,
                    modelPath,
                    version,
                    textures.GetArrayLength(),
                    motionCount,
                    expressionCount,
                    motionGroups,
                    expressionIds,
                    hitAreas),
                Live2DModelPackageError.None);
        }
        catch (Exception exception) when (
            exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return Invalid(Live2DModelPackageError.InvalidModelJson);
        }
    }

    private static int ValidateExpressions(
        string root,
        JsonElement references,
        out IReadOnlyCollection<string> expressionIds,
        out Live2DModelPackageError error)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        expressionIds = ids;
        error = Live2DModelPackageError.None;
        if (!references.TryGetProperty("Expressions", out var expressions))
        {
            return 0;
        }

        if (expressions.ValueKind != JsonValueKind.Array)
        {
            error = Live2DModelPackageError.UnsafeResourceReference;
            return 0;
        }

        var count = 0;
        foreach (var expression in expressions.EnumerateArray())
        {
            if (
                expression.ValueKind != JsonValueKind.Object ||
                !expression.TryGetProperty("Name", out var name) ||
                name.ValueKind != JsonValueKind.String ||
                !expression.TryGetProperty("File", out var file)
            )
            {
                error = Live2DModelPackageError.UnsafeResourceReference;
                return 0;
            }

            error = ValidateReferenceValue(root, file, ".exp3.json");
            if (error != Live2DModelPackageError.None)
            {
                return 0;
            }

            var id = name.GetString();
            if (string.IsNullOrWhiteSpace(id) || !ids.Add(id))
            {
                error = Live2DModelPackageError.UnsafeResourceReference;
                return 0;
            }

            count++;
        }

        return count;
    }

    private static int ValidateMotions(
        string root,
        JsonElement references,
        out IReadOnlyDictionary<string, int> motionGroups,
        out Live2DModelPackageError error)
    {
        var groups = new Dictionary<string, int>(StringComparer.Ordinal);
        motionGroups = groups;
        error = Live2DModelPackageError.None;
        if (!references.TryGetProperty("Motions", out var motions))
        {
            return 0;
        }

        if (motions.ValueKind != JsonValueKind.Object)
        {
            error = Live2DModelPackageError.UnsafeResourceReference;
            return 0;
        }

        var count = 0;
        foreach (var group in motions.EnumerateObject())
        {
            if (
                string.IsNullOrWhiteSpace(group.Name) ||
                group.Value.ValueKind != JsonValueKind.Array
            )
            {
                error = Live2DModelPackageError.UnsafeResourceReference;
                return 0;
            }

            foreach (var motion in group.Value.EnumerateArray())
            {
                if (
                    motion.ValueKind != JsonValueKind.Object ||
                    !motion.TryGetProperty("File", out var file)
                )
                {
                    error = Live2DModelPackageError.UnsafeResourceReference;
                    return 0;
                }

                error = ValidateReferenceValue(root, file, ".motion3.json");
                if (error != Live2DModelPackageError.None)
                {
                    return 0;
                }

                if (motion.TryGetProperty("Sound", out var sound))
                {
                    error = ValidateAudioReference(root, sound);
                    if (error != Live2DModelPackageError.None)
                    {
                        return 0;
                    }
                }

                count++;
            }

            groups.Add(group.Name, group.Value.GetArrayLength());
        }

        return count;
    }

    private static IReadOnlyDictionary<string, string> ValidateHitAreas(
        JsonElement root,
        out Live2DModelPackageError error)
    {
        var hitAreas = new Dictionary<string, string>(StringComparer.Ordinal);
        error = Live2DModelPackageError.None;
        if (!root.TryGetProperty("HitAreas", out var value))
        {
            return hitAreas;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            error = Live2DModelPackageError.UnsafeResourceReference;
            return hitAreas;
        }

        foreach (var hitArea in value.EnumerateArray())
        {
            if (
                hitArea.ValueKind != JsonValueKind.Object ||
                !hitArea.TryGetProperty("Name", out var nameElement) ||
                nameElement.ValueKind != JsonValueKind.String ||
                !hitArea.TryGetProperty("Id", out var idElement) ||
                idElement.ValueKind != JsonValueKind.String
            )
            {
                error = Live2DModelPackageError.UnsafeResourceReference;
                return hitAreas;
            }

            var name = nameElement.GetString();
            var id = idElement.GetString();
            if (
                string.IsNullOrWhiteSpace(name) ||
                string.IsNullOrWhiteSpace(id) ||
                !hitAreas.TryAdd(name, id)
            )
            {
                error = Live2DModelPackageError.UnsafeResourceReference;
                return hitAreas;
            }
        }

        return hitAreas;
    }

    private static Live2DModelPackageError ValidateStringReference(
        string root,
        JsonElement parent,
        string propertyName,
        string suffix,
        bool required)
    {
        if (!parent.TryGetProperty(propertyName, out var value))
        {
            return required
                ? Live2DModelPackageError.MissingResource
                : Live2DModelPackageError.None;
        }

        return ValidateReferenceValue(root, value, suffix);
    }

    private static Live2DModelPackageError ValidateReferenceValue(
        string root,
        JsonElement value,
        string suffix)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return Live2DModelPackageError.UnsafeResourceReference;
        }

        return TryResolveReference(
            root,
            value.GetString() ?? string.Empty,
            suffix,
            out _,
            out var referenceError)
            ? Live2DModelPackageError.None
            : referenceError == ReferenceError.Missing
                ? Live2DModelPackageError.MissingResource
                : Live2DModelPackageError.UnsafeResourceReference;
    }

    private static Live2DModelPackageError ValidateAudioReference(
        string root,
        JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return Live2DModelPackageError.UnsafeResourceReference;
        }

        var reference = value.GetString() ?? string.Empty;
        var suffixes = new[] { ".wav", ".ogg", ".mp3" };
        foreach (var suffix in suffixes)
        {
            if (!reference.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (
                TryResolveReference(
                    root,
                    reference,
                    suffix,
                    out _,
                    out var referenceError)
            )
            {
                return Live2DModelPackageError.None;
            }

            // Audio is intentionally not used in M2-A. A missing optional sound
            // must not invalidate an otherwise usable visual model, but an
            // absolute or escaping sound reference is still rejected.
            return referenceError == ReferenceError.Missing
                ? Live2DModelPackageError.None
                : Live2DModelPackageError.UnsafeResourceReference;
        }

        return Live2DModelPackageError.UnsafeResourceReference;
    }

    private static bool TryResolveReference(
        string root,
        string relativePath,
        string requiredSuffix,
        out string fullPath,
        out ReferenceError error)
    {
        fullPath = string.Empty;
        error = ReferenceError.Unsafe;

        if (
            string.IsNullOrWhiteSpace(relativePath) ||
            Path.IsPathFullyQualified(relativePath) ||
            !relativePath.EndsWith(requiredSuffix, StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        try
        {
            var platformPath = relativePath.Replace(
                '/',
                Path.DirectorySeparatorChar);
            fullPath = Path.GetFullPath(Path.Combine(root, platformPath));
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (!IsWithin(root, fullPath))
        {
            return false;
        }

        if (!File.Exists(fullPath))
        {
            error = ReferenceError.Missing;
            return false;
        }

        error = ReferenceError.None;
        return true;
    }

    private static string NormalizeDirectory(string path)
    {
        return Path.GetFullPath(path).TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);
    }

    private static bool IsWithin(string root, string candidate)
    {
        if (string.Equals(root, candidate, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var prefix = root + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static Live2DModelPackageValidationResult Invalid(
        Live2DModelPackageError error)
    {
        return new Live2DModelPackageValidationResult(null, error);
    }

    private enum ReferenceError
    {
        None,
        Unsafe,
        Missing,
    }
}
