using System.Text.Json;
using System.Text.Json.Serialization;
using DesktopPet.Application.Windowing;

namespace DesktopPet.Presentation.Visuals.Live2D;

public enum Live2DVisualAction
{
    Idle,
    LookAtCursor,
    Talk,
    Happy,
    Sad,
    Sleep,
    Dragged,
    WalkLeft,
    WalkRight,
    Fall,
    Land,
    TapFace,
    TapHair,
    TapBody,
    TapSkirt,
    TapLeg,
}

public sealed record Live2DMotionMapping(
    string Group,
    int Index,
    bool Loop);

public sealed record Live2DHitAreaMapping(
    string Name,
    string DrawableId,
    Live2DVisualAction Action);

public sealed record Live2DVisualSettings(
    int DefaultHeight,
    string FacingDirection,
    string Pivot,
    double BubbleAnchorX,
    double BubbleAnchorY);

public sealed record Live2DPetManifest(
    int SchemaVersion,
    string Id,
    string DisplayName,
    string Version,
    Live2DModelPackage ModelPackage,
    Live2DVisualSettings Visual,
    IReadOnlyDictionary<string, string> Parameters,
    IReadOnlyDictionary<Live2DVisualAction, Live2DMotionMapping> Motions,
    IReadOnlyDictionary<Live2DVisualAction, string> Expressions,
    IReadOnlyList<Live2DHitAreaMapping> HitAreas,
    LocomotionSettings Locomotion);

public enum Live2DPetManifestError
{
    None,
    ModelRootMissing,
    ModelRootMustBeAbsolute,
    ModelRootInsideRepository,
    ModelRootUnavailable,
    ManifestFileMissing,
    UnsafeManifestPath,
    InvalidManifestJson,
    UnsupportedSchemaVersion,
    InvalidIdentity,
    UnsupportedRuntime,
    InvalidVisualSettings,
    InvalidParameterMapping,
    InvalidActionMapping,
    IdleMotionMissing,
    NoValidHitAreas,
    InvalidBehaviorSettings,
    ModelPackageRejected,
}

public sealed record Live2DPetManifestValidationResult(
    Live2DPetManifest? Manifest,
    Live2DPetManifestError Error,
    Live2DModelPackageError ModelPackageError,
    IReadOnlyList<string> Warnings)
{
    public bool IsValid =>
        Manifest is not null &&
        Error == Live2DPetManifestError.None &&
        ModelPackageError == Live2DModelPackageError.None;
}

public static class Live2DParameterSemantic
{
    public const string AngleX = "angle_x";
    public const string AngleY = "angle_y";
    public const string AngleZ = "angle_z";
    public const string BodyAngleX = "body_angle_x";
    public const string EyeLeftOpen = "eye_l_open";
    public const string EyeRightOpen = "eye_r_open";
    public const string EyeBallX = "eye_ball_x";
    public const string EyeBallY = "eye_ball_y";
    public const string MouthOpen = "mouth_open";
    public const string MouthForm = "mouth_form";
    public const string Breath = "breath";

    public static IReadOnlyList<string> Required { get; } =
    [
        AngleX,
        AngleY,
        AngleZ,
        BodyAngleX,
        EyeLeftOpen,
        EyeRightOpen,
        EyeBallX,
        EyeBallY,
        MouthOpen,
        MouthForm,
        Breath,
    ];
}

public static class Live2DVisualActionNames
{
    public static bool TryParse(string value, out Live2DVisualAction action)
    {
        action = value switch
        {
            "idle" => Live2DVisualAction.Idle,
            "look_at_cursor" => Live2DVisualAction.LookAtCursor,
            "talk" => Live2DVisualAction.Talk,
            "happy" => Live2DVisualAction.Happy,
            "sad" => Live2DVisualAction.Sad,
            "sleep" => Live2DVisualAction.Sleep,
            "dragged" => Live2DVisualAction.Dragged,
            "walk_left" => Live2DVisualAction.WalkLeft,
            "walk_right" => Live2DVisualAction.WalkRight,
            "fall" => Live2DVisualAction.Fall,
            "land" => Live2DVisualAction.Land,
            "tap_face" => Live2DVisualAction.TapFace,
            "tap_hair" => Live2DVisualAction.TapHair,
            "tap_body" => Live2DVisualAction.TapBody,
            "tap_skirt" => Live2DVisualAction.TapSkirt,
            "tap_leg" => Live2DVisualAction.TapLeg,
            _ => default,
        };

        return value is
            "idle" or
            "look_at_cursor" or
            "talk" or
            "happy" or
            "sad" or
            "sleep" or
            "dragged" or
            "walk_left" or
            "walk_right" or
            "fall" or
            "land" or
            "tap_face" or
            "tap_hair" or
            "tap_body" or
            "tap_skirt" or
            "tap_leg";
    }

    public static string ToManifestName(Live2DVisualAction action)
    {
        return action switch
        {
            Live2DVisualAction.Idle => "idle",
            Live2DVisualAction.LookAtCursor => "look_at_cursor",
            Live2DVisualAction.Talk => "talk",
            Live2DVisualAction.Happy => "happy",
            Live2DVisualAction.Sad => "sad",
            Live2DVisualAction.Sleep => "sleep",
            Live2DVisualAction.Dragged => "dragged",
            Live2DVisualAction.WalkLeft => "walk_left",
            Live2DVisualAction.WalkRight => "walk_right",
            Live2DVisualAction.Fall => "fall",
            Live2DVisualAction.Land => "land",
            Live2DVisualAction.TapFace => "tap_face",
            Live2DVisualAction.TapHair => "tap_hair",
            Live2DVisualAction.TapBody => "tap_body",
            Live2DVisualAction.TapSkirt => "tap_skirt",
            Live2DVisualAction.TapLeg => "tap_leg",
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }
}

public static class Live2DActionMappingResolver
{
    public static Live2DMotionMapping? ResolveMotion(
        Live2DPetManifest manifest,
        Live2DVisualAction requestedAction,
        out Live2DVisualAction resolvedAction)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        foreach (var candidate in GetFallbackChain(requestedAction))
        {
            if (manifest.Motions.TryGetValue(candidate, out var mapping))
            {
                resolvedAction = candidate;
                return mapping;
            }
        }

        resolvedAction = Live2DVisualAction.Idle;
        return null;
    }

    public static string? ResolveExpression(
        Live2DPetManifest manifest,
        Live2DVisualAction requestedAction,
        out Live2DVisualAction resolvedAction)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        foreach (var candidate in GetFallbackChain(requestedAction))
        {
            if (manifest.Expressions.TryGetValue(candidate, out var expression))
            {
                resolvedAction = candidate;
                return expression;
            }
        }

        resolvedAction = Live2DVisualAction.Idle;
        return null;
    }

    private static IEnumerable<Live2DVisualAction> GetFallbackChain(
        Live2DVisualAction requestedAction)
    {
        yield return requestedAction;

        switch (requestedAction)
        {
            case Live2DVisualAction.TapFace:
            case Live2DVisualAction.TapHair:
            case Live2DVisualAction.TapSkirt:
            case Live2DVisualAction.TapLeg:
                yield return Live2DVisualAction.TapBody;
                yield return Live2DVisualAction.Happy;
                break;
            case Live2DVisualAction.Fall:
            case Live2DVisualAction.Land:
                yield return Live2DVisualAction.Dragged;
                break;
        }

        if (requestedAction != Live2DVisualAction.Idle)
        {
            yield return Live2DVisualAction.Idle;
        }
    }
}

public static class Live2DPetManifestValidator
{
    private const int CurrentSchemaVersion = 1;
    private const int MaximumJsonDepth = 64;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        AllowTrailingCommas = false,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = MaximumJsonDepth,
    };

    public static Live2DPetManifestValidationResult Validate(
        string? modelRoot,
        string? manifestFile,
        string repositoryRoot,
        bool allowModelRootInsideRepository = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);

        var rootValidation = ValidateRoot(
            modelRoot,
            repositoryRoot,
            allowModelRootInsideRepository);
        if (rootValidation.Error != Live2DPetManifestError.None)
        {
            return Invalid(rootValidation.Error);
        }

        var resolvedRoot = rootValidation.Root!;
        if (string.IsNullOrWhiteSpace(manifestFile))
        {
            return Invalid(Live2DPetManifestError.ManifestFileMissing);
        }

        if (
            !TryResolveManifest(
                resolvedRoot,
                manifestFile,
                out var manifestPath,
                out var unsafePath)
        )
        {
            return Invalid(
                unsafePath
                    ? Live2DPetManifestError.UnsafeManifestPath
                    : Live2DPetManifestError.ManifestFileMissing);
        }

        ManifestDocument? document;
        try
        {
            using var stream = new FileStream(
                manifestPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
            document = JsonSerializer.Deserialize<ManifestDocument>(
                stream,
                SerializerOptions);
        }
        catch (Exception exception) when (
            exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return Invalid(Live2DPetManifestError.InvalidManifestJson);
        }

        if (document is null)
        {
            return Invalid(Live2DPetManifestError.InvalidManifestJson);
        }

        if (document.SchemaVersion != CurrentSchemaVersion)
        {
            return Invalid(Live2DPetManifestError.UnsupportedSchemaVersion);
        }

        if (
            !IsSafeIdentifier(document.Id, 64) ||
            string.IsNullOrWhiteSpace(document.DisplayName) ||
            document.DisplayName.Length > 100 ||
            !Version.TryParse(document.Version, out _)
        )
        {
            return Invalid(Live2DPetManifestError.InvalidIdentity);
        }

        if (
            document.Runtime is null ||
            !string.Equals(
                document.Runtime.Kind,
                "live2d_cubism",
                StringComparison.Ordinal)
        )
        {
            return Invalid(Live2DPetManifestError.UnsupportedRuntime);
        }

        var packageResult = Live2DModelPackageValidator.Validate(
            resolvedRoot,
            document.Runtime.ModelFile,
            repositoryRoot,
            allowModelRootInsideRepository);
        if (!packageResult.IsValid || packageResult.Package is null)
        {
            return Invalid(
                Live2DPetManifestError.ModelPackageRejected,
                packageResult.Error);
        }

        if (!TryCreateVisualSettings(document.Visual, out var visual))
        {
            return Invalid(Live2DPetManifestError.InvalidVisualSettings);
        }

        if (!TryValidateParameters(document.Parameters, out var parameters))
        {
            return Invalid(Live2DPetManifestError.InvalidParameterMapping);
        }

        var warnings = new List<string>();
        if (
            !TryValidateMotions(
                document.Motions,
                packageResult.Package,
                warnings,
                out var motions)
        )
        {
            return Invalid(Live2DPetManifestError.InvalidActionMapping);
        }

        if (
            !motions.TryGetValue(Live2DVisualAction.Idle, out var idleMotion) ||
            !idleMotion.Loop
        )
        {
            return Invalid(Live2DPetManifestError.IdleMotionMissing);
        }

        if (
            !TryValidateExpressions(
                document.Expressions,
                packageResult.Package,
                warnings,
                out var expressions)
        )
        {
            return Invalid(Live2DPetManifestError.InvalidActionMapping);
        }

        if (
            !TryValidateHitAreas(
                document.HitAreas,
                packageResult.Package,
                warnings,
                out var hitAreas)
        )
        {
            return Invalid(Live2DPetManifestError.InvalidActionMapping);
        }

        if (hitAreas.Count == 0)
        {
            return Invalid(Live2DPetManifestError.NoValidHitAreas);
        }

        if (!TryCreateLocomotionSettings(document.Behavior, out var locomotion))
        {
            return Invalid(Live2DPetManifestError.InvalidBehaviorSettings);
        }

        return new Live2DPetManifestValidationResult(
            new Live2DPetManifest(
                document.SchemaVersion,
                document.Id,
                document.DisplayName,
                document.Version,
                packageResult.Package,
                visual!,
                parameters,
                motions,
                expressions,
                hitAreas,
                locomotion!),
            Live2DPetManifestError.None,
            Live2DModelPackageError.None,
            warnings);
    }

    private static (string? Root, Live2DPetManifestError Error) ValidateRoot(
        string? modelRoot,
        string repositoryRoot,
        bool allowModelRootInsideRepository)
    {
        if (string.IsNullOrWhiteSpace(modelRoot))
        {
            return (null, Live2DPetManifestError.ModelRootMissing);
        }

        if (!Path.IsPathFullyQualified(modelRoot))
        {
            return (null, Live2DPetManifestError.ModelRootMustBeAbsolute);
        }

        try
        {
            var root = NormalizeDirectory(modelRoot);
            var repository = NormalizeDirectory(repositoryRoot);
            if (
                !allowModelRootInsideRepository &&
                IsWithin(repository, root)
            )
            {
                return (null, Live2DPetManifestError.ModelRootInsideRepository);
            }

            return Directory.Exists(root)
                ? (root, Live2DPetManifestError.None)
                : (null, Live2DPetManifestError.ModelRootUnavailable);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return (null, Live2DPetManifestError.ModelRootUnavailable);
        }
    }

    private static bool TryResolveManifest(
        string root,
        string relativePath,
        out string fullPath,
        out bool unsafePath)
    {
        fullPath = string.Empty;
        unsafePath = true;
        if (
            string.IsNullOrWhiteSpace(relativePath) ||
            Path.IsPathFullyQualified(relativePath) ||
            !relativePath.EndsWith(
                ".manifest.json",
                StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        try
        {
            fullPath = Path.GetFullPath(
                Path.Combine(
                    root,
                    relativePath.Replace('/', Path.DirectorySeparatorChar)));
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

        unsafePath = false;
        return File.Exists(fullPath);
    }

    private static bool TryCreateVisualSettings(
        VisualDocument? document,
        out Live2DVisualSettings? settings)
    {
        settings = null;
        if (
            document is null ||
            document.DefaultHeight is < 96 or > 480 ||
            document.FacingDirection is not ("front" or "left" or "right") ||
            !string.Equals(document.Pivot, "feet_center", StringComparison.Ordinal) ||
            document.BubbleAnchor is null ||
            !IsFiniteRange(document.BubbleAnchor.X, -2d, 2d) ||
            !IsFiniteRange(document.BubbleAnchor.Y, -2d, 2d)
        )
        {
            return false;
        }

        settings = new Live2DVisualSettings(
            document.DefaultHeight,
            document.FacingDirection,
            document.Pivot,
            document.BubbleAnchor.X,
            document.BubbleAnchor.Y);
        return true;
    }

    private static bool TryValidateParameters(
        Dictionary<string, string>? configured,
        out IReadOnlyDictionary<string, string> parameters)
    {
        var validated = new Dictionary<string, string>(StringComparer.Ordinal);
        parameters = validated;
        if (configured is null || configured.Count != Live2DParameterSemantic.Required.Count)
        {
            return false;
        }

        foreach (var semantic in Live2DParameterSemantic.Required)
        {
            if (
                !configured.TryGetValue(semantic, out var parameterId) ||
                !IsSafeIdentifier(parameterId, 128)
            )
            {
                return false;
            }

            validated.Add(semantic, parameterId);
        }

        return true;
    }

    private static bool TryValidateMotions(
        Dictionary<string, MotionDocument>? configured,
        Live2DModelPackage package,
        ICollection<string> warnings,
        out IReadOnlyDictionary<Live2DVisualAction, Live2DMotionMapping> motions)
    {
        var validated = new Dictionary<Live2DVisualAction, Live2DMotionMapping>();
        motions = validated;
        if (configured is null)
        {
            return false;
        }

        foreach (var pair in configured)
        {
            if (
                !Live2DVisualActionNames.TryParse(pair.Key, out var action) ||
                !IsSafeIdentifier(pair.Value.Group, 128) ||
                pair.Value.Index is < 0 or > 1024 ||
                !validated.TryAdd(
                    action,
                    new Live2DMotionMapping(
                        pair.Value.Group,
                        pair.Value.Index,
                        pair.Value.Loop))
            )
            {
                return false;
            }

            if (
                !package.MotionGroups.TryGetValue(pair.Value.Group, out var count) ||
                pair.Value.Index >= count
            )
            {
                validated.Remove(action);
                warnings.Add($"motion_{pair.Key}_unavailable");
            }
        }

        return true;
    }

    private static bool TryValidateExpressions(
        Dictionary<string, string>? configured,
        Live2DModelPackage package,
        ICollection<string> warnings,
        out IReadOnlyDictionary<Live2DVisualAction, string> expressions)
    {
        var validated = new Dictionary<Live2DVisualAction, string>();
        expressions = validated;
        if (configured is null)
        {
            return false;
        }

        foreach (var pair in configured)
        {
            if (
                !Live2DVisualActionNames.TryParse(pair.Key, out var action) ||
                !IsSafeIdentifier(pair.Value, 128) ||
                !validated.TryAdd(action, pair.Value)
            )
            {
                return false;
            }

            if (!package.ExpressionIds.Contains(pair.Value, StringComparer.Ordinal))
            {
                validated.Remove(action);
                warnings.Add($"expression_{pair.Key}_unavailable");
            }
        }

        return true;
    }

    private static bool TryValidateHitAreas(
        List<HitAreaDocument>? configured,
        Live2DModelPackage package,
        ICollection<string> warnings,
        out IReadOnlyList<Live2DHitAreaMapping> hitAreas)
    {
        var validated = new List<Live2DHitAreaMapping>();
        hitAreas = validated;
        if (configured is null || configured.Count > 32)
        {
            return false;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var configuredHitArea in configured)
        {
            if (
                !IsSafeIdentifier(configuredHitArea.Name, 128) ||
                !IsSafeIdentifier(configuredHitArea.DrawableId, 128) ||
                !Live2DVisualActionNames.TryParse(
                    configuredHitArea.Action,
                    out var action) ||
                !IsTapAction(action) ||
                !names.Add(configuredHitArea.Name)
            )
            {
                return false;
            }

            if (
                !package.HitAreas.TryGetValue(
                    configuredHitArea.Name,
                    out var drawableId) ||
                !string.Equals(
                    drawableId,
                    configuredHitArea.DrawableId,
                    StringComparison.Ordinal)
            )
            {
                warnings.Add($"hit_area_{configuredHitArea.Name}_unavailable");
                continue;
            }

            validated.Add(
                new Live2DHitAreaMapping(
                    configuredHitArea.Name,
                    configuredHitArea.DrawableId,
                    action));
        }

        return true;
    }

    private static bool TryCreateLocomotionSettings(
        BehaviorDocument? document,
        out LocomotionSettings? settings)
    {
        settings = null;
        if (document is null)
        {
            return false;
        }

        try
        {
            settings = new LocomotionSettings(
                document.WalkSpeed,
                document.WalkDistance,
                document.Gravity,
                document.MaximumFallSpeed,
                document.LandingDuration,
                document.ClickMovementThreshold);
            settings.Validate();
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static bool IsTapAction(Live2DVisualAction action)
    {
        return action is
            Live2DVisualAction.TapFace or
            Live2DVisualAction.TapHair or
            Live2DVisualAction.TapBody or
            Live2DVisualAction.TapSkirt or
            Live2DVisualAction.TapLeg;
    }

    private static bool IsSafeIdentifier(string? value, int maximumLength)
    {
        return
            !string.IsNullOrWhiteSpace(value) &&
            value.Length <= maximumLength &&
            value.All(
                character =>
                    char.IsLetterOrDigit(character) ||
                    character is '_' or '-' or '.');
    }

    private static bool IsFiniteRange(double value, double minimum, double maximum)
    {
        return double.IsFinite(value) && value >= minimum && value <= maximum;
    }

    private static string NormalizeDirectory(string path)
    {
        return Path.GetFullPath(path).TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);
    }

    private static bool IsWithin(string root, string candidate)
    {
        return
            string.Equals(root, candidate, StringComparison.OrdinalIgnoreCase) ||
            candidate.StartsWith(
                root + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
    }

    private static Live2DPetManifestValidationResult Invalid(
        Live2DPetManifestError error,
        Live2DModelPackageError modelError = Live2DModelPackageError.None)
    {
        return new Live2DPetManifestValidationResult(
            null,
            error,
            modelError,
            Array.Empty<string>());
    }

    private sealed class ManifestDocument
    {
        [JsonPropertyName("schema_version")]
        public int SchemaVersion { get; set; }

        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("display_name")]
        public string DisplayName { get; set; } = string.Empty;

        [JsonPropertyName("version")]
        public string Version { get; set; } = string.Empty;

        [JsonPropertyName("runtime")]
        public RuntimeDocument? Runtime { get; set; }

        [JsonPropertyName("visual")]
        public VisualDocument? Visual { get; set; }

        [JsonPropertyName("parameters")]
        public Dictionary<string, string>? Parameters { get; set; }

        [JsonPropertyName("motions")]
        public Dictionary<string, MotionDocument>? Motions { get; set; }

        [JsonPropertyName("expressions")]
        public Dictionary<string, string>? Expressions { get; set; }

        [JsonPropertyName("hit_areas")]
        public List<HitAreaDocument>? HitAreas { get; set; }

        [JsonPropertyName("behavior")]
        public BehaviorDocument? Behavior { get; set; }
    }

    private sealed class RuntimeDocument
    {
        [JsonPropertyName("kind")]
        public string Kind { get; set; } = string.Empty;

        [JsonPropertyName("model_file")]
        public string ModelFile { get; set; } = string.Empty;
    }

    private sealed class VisualDocument
    {
        [JsonPropertyName("default_height")]
        public int DefaultHeight { get; set; }

        [JsonPropertyName("facing_direction")]
        public string FacingDirection { get; set; } = string.Empty;

        [JsonPropertyName("pivot")]
        public string Pivot { get; set; } = string.Empty;

        [JsonPropertyName("bubble_anchor")]
        public PointDocument? BubbleAnchor { get; set; }
    }

    private sealed class PointDocument
    {
        [JsonPropertyName("x")]
        public double X { get; set; }

        [JsonPropertyName("y")]
        public double Y { get; set; }
    }

    private sealed class MotionDocument
    {
        [JsonPropertyName("group")]
        public string Group { get; set; } = string.Empty;

        [JsonPropertyName("index")]
        public int Index { get; set; }

        [JsonPropertyName("loop")]
        public bool Loop { get; set; }
    }

    private sealed class HitAreaDocument
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("drawable_id")]
        public string DrawableId { get; set; } = string.Empty;

        [JsonPropertyName("action")]
        public string Action { get; set; } = string.Empty;
    }

    private sealed class BehaviorDocument
    {
        [JsonPropertyName("walk_speed")]
        public double WalkSpeed { get; set; }

        [JsonPropertyName("walk_distance")]
        public int WalkDistance { get; set; }

        [JsonPropertyName("gravity")]
        public double Gravity { get; set; }

        [JsonPropertyName("maximum_fall_speed")]
        public double MaximumFallSpeed { get; set; }

        [JsonPropertyName("landing_duration")]
        public double LandingDuration { get; set; }

        [JsonPropertyName("click_movement_threshold")]
        public double ClickMovementThreshold { get; set; }
    }
}
