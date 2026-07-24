using DesktopPet.Infrastructure.Configuration;
using Godot;

namespace DesktopPet.Presentation.Visuals.Live2D;

internal sealed record GodotLive2DLoadResult(
    bool Loaded,
    string StatusCode,
    int MeshCount = 0,
    int ParameterCount = 0,
    int MotionGroupCount = 0,
    int ExpressionCount = 0,
    int HitAreaCount = 0,
    Rect2? DisplayBounds = null);

internal sealed class GodotLive2DVisualAdapter : IDisposable
{
    private const string UserModelClass = "GDCubismUserModel";
    private const string EyeBlinkClass = "GDCubismEffectEyeBlink";
    private const string BreathClass = "GDCubismEffectBreath";
    private const string TargetPointClass = "GDCubismEffectTargetPoint";
    private const string HitAreaClass = "GDCubismEffectHitArea";
    private const int IdleProcessMode = 1;
    private const int IdlePriority = 1;
    private const int ForcePriority = 3;
    private const double ClickFeedbackCooldownSeconds = 0.28d;
    private const double ParameterFeedbackDurationSeconds = 0.36d;

    private readonly Node _parent;
    private readonly Dictionary<string, GodotObject> _parametersBySemantic =
        new(StringComparer.Ordinal);

    private Node2D? _visualRoot;
    private Node2D? _modelNode;
    private Node? _targetPointNode;
    private Node? _hitAreaNode;
    private Callable? _motionFinishedCallback;
    private Live2DPetManifest? _manifest;
    private Rect2? _displayBounds;
    private bool _facingLeft;
    private double _clickFeedbackCooldown;
    private double _parameterFeedbackRemaining;
    private double _parameterFeedbackElapsed;
    private bool _paused;
    private bool _disposed;

    public GodotLive2DVisualAdapter(Node parent)
    {
        _parent = parent ?? throw new ArgumentNullException(nameof(parent));
    }

    public GodotLive2DLoadResult TryLoad(
        Live2DPetManifest manifest,
        Live2DOptions options)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(options);

        if (
            !ClassDB.ClassExists(UserModelClass) ||
            !ClassDB.ClassExists(EyeBlinkClass) ||
            !ClassDB.ClassExists(BreathClass) ||
            !ClassDB.ClassExists(TargetPointClass) ||
            !ClassDB.ClassExists(HitAreaClass)
        )
        {
            return new GodotLive2DLoadResult(false, "native_runtime_unavailable");
        }

        Node2D? visualRootCandidate = null;
        Node2D? modelCandidate = null;
        var retainedParameters = new Dictionary<string, GodotObject>(StringComparer.Ordinal);

        try
        {
            visualRootCandidate = new Node2D
            {
                Name = "Live2DVisualRoot",
            };
            modelCandidate = (Node2D)ClassDB.Instantiate(UserModelClass);
            if (modelCandidate is null)
            {
                return new GodotLive2DLoadResult(false, "native_model_creation_failed");
            }

            modelCandidate.Name = "Live2DModel";
            modelCandidate.Call("set_load_expressions", true);
            modelCandidate.Call("set_load_motions", true);
            modelCandidate.Call("set_process_callback", IdleProcessMode);
            modelCandidate.Call("set_physics_evaluate", true);
            modelCandidate.Call(
                "set_mask_viewport_size",
                Math.Clamp(options.MaskViewportSize, 64, 1024));

            var eyeBlink = CreateNativeNode(EyeBlinkClass, "AutomaticEyeBlink");
            var breath = CreateNativeNode(BreathClass, "AutomaticBreath");
            var targetPoint = CreateNativeNode(TargetPointClass, "CursorTargetPoint");
            ConfigureTargetPoint(targetPoint, manifest.Parameters);
            var hitArea = CreateNativeNode(HitAreaClass, "PreciseHitArea");
            hitArea.Call("set_monitoring", false);

            modelCandidate.AddChild(eyeBlink);
            modelCandidate.AddChild(breath);
            modelCandidate.AddChild(targetPoint);
            modelCandidate.AddChild(hitArea);
            visualRootCandidate.AddChild(modelCandidate);
            _parent.AddChild(visualRootCandidate);

            modelCandidate.Call(
                "set_assets",
                manifest.ModelPackage.ModelPath.Replace('\\', '/'));

            var canvas = (Godot.Collections.Dictionary)modelCandidate.Call(
                "get_canvas_info");
            var meshes = (Godot.Collections.Dictionary)modelCandidate.Call("get_meshes");
            var motions = (Godot.Collections.Dictionary)modelCandidate.Call("get_motions");
            var expressions = (Godot.Collections.Array)modelCandidate.Call(
                "get_expressions");
            var parameters =
                (Godot.Collections.Array<GodotObject>)modelCandidate.Call(
                    "get_parameters");

            try
            {
                if (
                    !canvas.ContainsKey("size_in_pixels") ||
                    !canvas.ContainsKey("origin_in_pixels")
                )
                {
                    return new GodotLive2DLoadResult(false, "invalid_canvas_metadata");
                }

                var canvasSize = (Vector2)canvas["size_in_pixels"];
                var canvasOrigin = (Vector2)canvas["origin_in_pixels"];
                if (
                    !IsFinitePositive(canvasSize) ||
                    !IsFinite(canvasOrigin) ||
                    meshes.Count == 0 ||
                    parameters.Count == 0
                )
                {
                    return new GodotLive2DLoadResult(false, "incomplete_native_model");
                }

                var requiredParameterIds = manifest.Parameters.Values.ToHashSet(
                    StringComparer.Ordinal);
                var foundParameterIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var parameter in parameters)
                {
                    var parameterId = (string)parameter.Call("get_id");
                    foundParameterIds.Add(parameterId);
                    if (requiredParameterIds.Contains(parameterId))
                    {
                        retainedParameters.Add(parameterId, parameter);
                    }
                    else if (GodotObject.IsInstanceValid(parameter))
                    {
                        parameter.Dispose();
                    }
                }

                if (!requiredParameterIds.IsSubsetOf(foundParameterIds))
                {
                    return new GodotLive2DLoadResult(false, "required_parameters_missing");
                }

                if (
                    !manifest.Motions.TryGetValue(
                        Live2DVisualAction.Idle,
                        out var idleMotion) ||
                    !motions.ContainsKey(idleMotion.Group) ||
                    (int)motions[idleMotion.Group] <= idleMotion.Index
                )
                {
                    return new GodotLive2DLoadResult(false, "idle_motion_missing");
                }

                var viewportSize = _parent.GetViewport().GetVisibleRect().Size;
                var configuredHeight = options.DisplayHeight > 0
                    ? options.DisplayHeight
                    : manifest.Visual.DefaultHeight;
                var displayHeight = Math.Clamp(
                    configuredHeight,
                    96,
                    Math.Max(96, (int)viewportSize.Y));
                var modelScale = displayHeight / canvasSize.Y;
                var localCanvasBounds = new Rect2(
                    canvasOrigin - canvasSize,
                    canvasSize);

                visualRootCandidate.Position = viewportSize * 0.5f;
                modelCandidate.Scale = new Vector2(modelScale, modelScale);
                modelCandidate.Position = -localCanvasBounds.GetCenter() * modelScale;
                var displayBounds = new Rect2(
                    visualRootCandidate.Position - ((canvasSize * modelScale) * 0.5f),
                    canvasSize * modelScale);

                foreach (var mapping in manifest.Parameters)
                {
                    _parametersBySemantic.Add(
                        mapping.Key,
                        retainedParameters[mapping.Value]);
                }

                _manifest = manifest;
                _displayBounds = displayBounds;
                _visualRoot = visualRootCandidate;
                _modelNode = modelCandidate;
                _targetPointNode = targetPoint;
                _hitAreaNode = hitArea;
                _motionFinishedCallback = Callable.From(OnMotionFinished);
                modelCandidate.Connect(
                    "motion_finished",
                    _motionFinishedCallback.Value);
                SetFacing(
                    string.Equals(
                        manifest.Visual.FacingDirection,
                        "left",
                        StringComparison.Ordinal));
                StartIdle();

                visualRootCandidate = null;
                modelCandidate = null;
                retainedParameters.Clear();

                return new GodotLive2DLoadResult(
                    true,
                    "loaded",
                    meshes.Count,
                    parameters.Count,
                    motions.Count,
                    expressions.Count,
                    manifest.HitAreas.Count,
                    displayBounds);
            }
            finally
            {
                foreach (var parameter in retainedParameters.Values)
                {
                    if (GodotObject.IsInstanceValid(parameter))
                    {
                        parameter.Dispose();
                    }
                }

                // GDCubism returns reference-counted views over containers that it
                // continues to own. Clearing any of them mutates the native model
                // and leaves the renderer with no meshes on its next visible frame.
                // Dispose only the managed views and retained parameter handles.
                canvas.Dispose();
                meshes.Dispose();
                motions.Dispose();
                expressions.Dispose();
            }
        }
        catch (Exception)
        {
            return new GodotLive2DLoadResult(false, "native_model_load_failed");
        }
        finally
        {
            if (
                visualRootCandidate is not null &&
                GodotObject.IsInstanceValid(visualRootCandidate)
            )
            {
                visualRootCandidate.GetParent()?.RemoveChild(visualRootCandidate);
                visualRootCandidate.Free();
            }
            else if (
                modelCandidate is not null &&
                GodotObject.IsInstanceValid(modelCandidate)
            )
            {
                modelCandidate.GetParent()?.RemoveChild(modelCandidate);
                modelCandidate.Free();
            }
        }
    }

    public void Process(double delta, Vector2 pointerPosition)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (
            _paused ||
            _modelNode is null ||
            !GodotObject.IsInstanceValid(_modelNode)
        )
        {
            return;
        }

        _clickFeedbackCooldown = Math.Max(0d, _clickFeedbackCooldown - delta);
        UpdateLookTarget(pointerPosition);
        UpdateParameterFeedback(delta);
    }

    public void SetPaused(bool paused)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_paused == paused)
        {
            return;
        }

        _paused = paused;
        if (_visualRoot is null || !GodotObject.IsInstanceValid(_visualRoot))
        {
            return;
        }

        if (paused)
        {
            ReleaseMouth();
            _visualRoot.ProcessMode = Node.ProcessModeEnum.Disabled;
            return;
        }

        _visualRoot.ProcessMode = Node.ProcessModeEnum.Inherit;
        StartIdle();
    }

    public bool TryGetHitAction(
        Vector2 viewportPosition,
        out Live2DVisualAction action)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        action = default;
        if (
            _manifest is null ||
            _modelNode is null ||
            _hitAreaNode is null ||
            !GodotObject.IsInstanceValid(_modelNode) ||
            !GodotObject.IsInstanceValid(_hitAreaNode)
        )
        {
            return false;
        }

        var localPosition = _modelNode.ToLocal(viewportPosition);
        _hitAreaNode.Call("set_target", localPosition);

        foreach (var hitArea in _manifest.HitAreas)
        {
            var detail = (Godot.Collections.Dictionary)_hitAreaNode.Call(
                "get_detail",
                _modelNode,
                hitArea.DrawableId);
            try
            {
                if (!detail.ContainsKey("vertices"))
                {
                    continue;
                }

                var vertices = (Godot.Collections.Array)detail["vertices"];
                try
                {
                    if (vertices.Count == 3)
                    {
                        action = hitArea.Action;
                        return true;
                    }
                }
                finally
                {
                    vertices.Dispose();
                }
            }
            finally
            {
                detail.Dispose();
            }
        }

        return false;
    }

    public bool PlayAction(Live2DVisualAction requestedAction)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (
            _manifest is null ||
            _modelNode is null ||
            !GodotObject.IsInstanceValid(_modelNode)
        )
        {
            return false;
        }

        if (IsTapAction(requestedAction) && _clickFeedbackCooldown > 0d)
        {
            return false;
        }

        if (IsTapAction(requestedAction))
        {
            _clickFeedbackCooldown = ClickFeedbackCooldownSeconds;
        }

        var expression = Live2DActionMappingResolver.ResolveExpression(
            _manifest,
            requestedAction,
            out var expressionAction);
        if (expression is not null)
        {
            _modelNode.Call("start_expression", expression);
        }

        var motion = Live2DActionMappingResolver.ResolveMotion(
            _manifest,
            requestedAction,
            out var motionAction);
        if (motion is not null)
        {
            if (motion.Loop)
            {
                _modelNode.Call(
                    "start_motion_loop",
                    motion.Group,
                    motion.Index,
                    requestedAction == Live2DVisualAction.Idle
                        ? IdlePriority
                        : ForcePriority,
                    true,
                    true);
            }
            else
            {
                _modelNode.Call(
                    "start_motion",
                    motion.Group,
                    motion.Index,
                    ForcePriority);
            }
        }

        var onlyIdleFallback =
            requestedAction != Live2DVisualAction.Idle &&
            motionAction == Live2DVisualAction.Idle &&
            (expression is null || expressionAction == Live2DVisualAction.Idle);
        if (
            onlyIdleFallback &&
            (IsTapAction(requestedAction) || requestedAction == Live2DVisualAction.Talk)
        )
        {
            StartParameterFeedback();
        }

        return motion is not null || expression is not null || !onlyIdleFallback;
    }

    public void SetFacing(bool faceLeft)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _facingLeft = faceLeft;
        if (_visualRoot is null || !GodotObject.IsInstanceValid(_visualRoot))
        {
            return;
        }

        var baseFacesLeft = string.Equals(
            _manifest?.Visual.FacingDirection,
            "left",
            StringComparison.Ordinal);
        var mirror = baseFacesLeft != faceLeft;
        _visualRoot.Scale = new Vector2(mirror ? -1f : 1f, 1f);
    }

    public void SetMouthOpen(float normalizedValue)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (
            !_parametersBySemantic.TryGetValue(
                Live2DParameterSemantic.MouthOpen,
                out var mouthParameter) ||
            !GodotObject.IsInstanceValid(mouthParameter)
        )
        {
            return;
        }

        var minimum = (float)mouthParameter.Call("get_minimum_value");
        var maximum = (float)mouthParameter.Call("get_maximum_value");
        var value = Mathf.Lerp(minimum, maximum, Mathf.Clamp(normalizedValue, 0f, 1f));
        mouthParameter.Call("set_hold", true);
        mouthParameter.Call("set_value", value);
    }

    public void ReleaseMouth()
    {
        if (
            !_parametersBySemantic.TryGetValue(
                Live2DParameterSemantic.MouthOpen,
                out var mouthParameter) ||
            !GodotObject.IsInstanceValid(mouthParameter)
        )
        {
            return;
        }

        mouthParameter.Call("reset");
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ReleaseMouth();

        foreach (var parameter in _parametersBySemantic.Values.Distinct())
        {
            if (GodotObject.IsInstanceValid(parameter))
            {
                parameter.Dispose();
            }
        }

        _parametersBySemantic.Clear();
        if (_modelNode is not null && GodotObject.IsInstanceValid(_modelNode))
        {
            if (
                _motionFinishedCallback is { } callback &&
                _modelNode.IsConnected("motion_finished", callback)
            )
            {
                _modelNode.Disconnect("motion_finished", callback);
            }

            _modelNode.Call("stop_motion");
            _modelNode.Call("stop_expression");
        }

        if (_visualRoot is not null && GodotObject.IsInstanceValid(_visualRoot))
        {
            _visualRoot.GetParent()?.RemoveChild(_visualRoot);
            _visualRoot.Free();
        }
        else if (_modelNode is not null && GodotObject.IsInstanceValid(_modelNode))
        {
            _modelNode.GetParent()?.RemoveChild(_modelNode);
            _modelNode.Free();
        }

        _visualRoot = null;
        _modelNode = null;
        _targetPointNode = null;
        _hitAreaNode = null;
        _motionFinishedCallback = null;
        _manifest = null;
        _displayBounds = null;
    }

    private void StartIdle()
    {
        if (
            _manifest is null ||
            _modelNode is null ||
            !_manifest.Motions.TryGetValue(
                Live2DVisualAction.Idle,
                out var idleMotion)
        )
        {
            return;
        }

        _modelNode.Call("stop_expression");
        _modelNode.Call(
            "start_motion_loop",
            idleMotion.Group,
            idleMotion.Index,
            IdlePriority,
            true,
            true);
    }

    private void OnMotionFinished()
    {
        if (!_disposed)
        {
            StartIdle();
        }
    }

    private void UpdateLookTarget(Vector2 pointerPosition)
    {
        if (
            _targetPointNode is null ||
            _displayBounds is not { } bounds ||
            !GodotObject.IsInstanceValid(_targetPointNode) ||
            bounds.Size.X <= 0f ||
            bounds.Size.Y <= 0f
        )
        {
            return;
        }

        var center = bounds.GetCenter();
        var normalized = new Vector2(
            Mathf.Clamp((pointerPosition.X - center.X) / (bounds.Size.X * 0.5f), -1f, 1f),
            Mathf.Clamp((center.Y - pointerPosition.Y) / (bounds.Size.Y * 0.5f), -1f, 1f));
        if (_facingLeft)
        {
            normalized.X *= -1f;
        }

        _targetPointNode.Call("set_target", normalized);
    }

    private void StartParameterFeedback()
    {
        _parameterFeedbackRemaining = ParameterFeedbackDurationSeconds;
        _parameterFeedbackElapsed = 0d;
    }

    private void UpdateParameterFeedback(double delta)
    {
        if (_parameterFeedbackRemaining <= 0d)
        {
            return;
        }

        _parameterFeedbackRemaining = Math.Max(
            0d,
            _parameterFeedbackRemaining - delta);
        _parameterFeedbackElapsed += delta;
        var progress =
            _parameterFeedbackElapsed / ParameterFeedbackDurationSeconds;
        SetMouthOpen((float)Math.Sin(Math.Clamp(progress, 0d, 1d) * Math.PI));

        if (_parameterFeedbackRemaining <= 0d)
        {
            ReleaseMouth();
        }
    }

    private static void ConfigureTargetPoint(
        Node targetPoint,
        IReadOnlyDictionary<string, string> parameters)
    {
        targetPoint.Call("set_head_angle_x", parameters[Live2DParameterSemantic.AngleX]);
        targetPoint.Call("set_head_angle_y", parameters[Live2DParameterSemantic.AngleY]);
        targetPoint.Call("set_head_angle_z", parameters[Live2DParameterSemantic.AngleZ]);
        targetPoint.Call(
            "set_body_angle_x",
            parameters[Live2DParameterSemantic.BodyAngleX]);
        targetPoint.Call("set_eyes_ball_x", parameters[Live2DParameterSemantic.EyeBallX]);
        targetPoint.Call("set_eyes_ball_y", parameters[Live2DParameterSemantic.EyeBallY]);
        targetPoint.Call("set_head_range", 24f);
        targetPoint.Call("set_body_range", 8f);
        targetPoint.Call("set_eyes_range", 1f);
    }

    private static Node CreateNativeNode(string className, string nodeName)
    {
        var node = (Node)ClassDB.Instantiate(className);
        node.Name = nodeName;
        return node;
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

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }

    private static bool IsFinitePositive(Vector2 value)
    {
        return IsFinite(value) && value.X > 0f && value.Y > 0f;
    }
}
