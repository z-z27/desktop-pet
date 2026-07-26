using DesktopPet.Infrastructure.Configuration;
using DesktopPet.Application.Windowing;
using DesktopPet.Domain.Behaviors;
using DesktopPet.Presentation.Visuals.Live2D;
using Godot;

namespace DesktopPet.Presentation.Visuals;

internal enum PetVisualMode
{
    Placeholder,
    Live2D,
}

internal sealed class PetVisualController : IDisposable
{
    private readonly Node _parent;
    private readonly Sprite2D _placeholder;
    private readonly Live2DOptions _options;
    private readonly string _repositoryRoot;
    private readonly Action<string> _logInformation;
    private readonly Action<string> _logWarning;

    private GodotLive2DVisualAdapter? _live2DAdapter;
    private bool _initialized;
    private bool _paused;
    private bool _renderLoopWasEnabled = true;
    private bool _lowProcessorUsageWasEnabled;
    private bool _disposed;

    public PetVisualController(
        Node parent,
        Sprite2D placeholder,
        Live2DOptions options,
        string repositoryRoot,
        Action<string> logInformation,
        Action<string> logWarning)
    {
        _parent = parent ?? throw new ArgumentNullException(nameof(parent));
        _placeholder = placeholder ?? throw new ArgumentNullException(nameof(placeholder));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _repositoryRoot = repositoryRoot
            ?? throw new ArgumentNullException(nameof(repositoryRoot));
        _logInformation = logInformation
            ?? throw new ArgumentNullException(nameof(logInformation));
        _logWarning = logWarning ?? throw new ArgumentNullException(nameof(logWarning));
    }

    public PetVisualMode Mode { get; private set; } = PetVisualMode.Placeholder;

    public Rect2? DisplayBounds { get; private set; }

    public LocomotionSettings LocomotionSettings { get; private set; } =
        LocomotionSettings.Default;

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_initialized)
        {
            throw new InvalidOperationException("The pet visual is already initialized.");
        }

        _initialized = true;
        LoadConfiguredVisual();
    }

    public void Unload()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The pet visual is not initialized.");
        }

        UnloadVisual();
    }

    public bool Reload()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The pet visual is not initialized.");
        }

        UnloadVisual();
        LoadConfiguredVisual();
        return Mode == PetVisualMode.Live2D;
    }

    public void SetPaused(bool paused)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_paused == paused)
        {
            return;
        }

        _paused = paused;
        if (paused)
        {
            _renderLoopWasEnabled = RenderingServer.RenderLoopEnabled;
            _lowProcessorUsageWasEnabled = OS.LowProcessorUsageMode;
            RenderingServer.RenderLoopEnabled = false;
            OS.LowProcessorUsageMode = true;
        }
        else
        {
            RenderingServer.RenderLoopEnabled = _renderLoopWasEnabled;
            OS.LowProcessorUsageMode = _lowProcessorUsageWasEnabled;
        }

        _live2DAdapter?.SetPaused(paused);
        _logInformation(
            paused
                ? "The local Live2D visual was paused while the main window is hidden."
                : "The local Live2D visual resumed after the main window was shown.");
        GD.Print(
            paused
                ? "DesktopPet M2 Live2D processing paused."
                : "DesktopPet M2 Live2D processing resumed.");
    }

    private void LoadConfiguredVisual()
    {
        _placeholder.Visible = true;

        if (!_options.Enabled)
        {
            _logInformation("The repository-safe placeholder visual is active.");
            GD.Print("DesktopPet M2 visual fallback active: live2d_disabled.");
            return;
        }

        var validation = Live2DPetManifestValidator.Validate(
            _options.ModelRoot,
            _options.ManifestFile,
            _repositoryRoot,
            allowModelRootInsideRepository:
                _options.AllowPackagedModelRoot &&
                OS.HasFeature("template"));
        if (!validation.IsValid || validation.Manifest is null)
        {
            _logWarning(
                $"The local Live2D manifest was rejected; " +
                $"code={validation.Error}; modelCode={validation.ModelPackageError}.");
            GD.Print(
                $"DesktopPet M2 visual fallback active: " +
                $"manifest_validation_{validation.Error}.");
            return;
        }

        foreach (var warning in validation.Warnings)
        {
            _logWarning($"The local Live2D manifest used a safe fallback; code={warning}.");
        }

        _live2DAdapter = new GodotLive2DVisualAdapter(_parent);
        var result = _live2DAdapter.TryLoad(validation.Manifest, _options);
        if (!result.Loaded)
        {
            _live2DAdapter.Dispose();
            _live2DAdapter = null;
            _logWarning(
                $"The local Live2D runtime fell back safely; code={result.StatusCode}.");
            GD.Print(
                $"DesktopPet M2 visual fallback active: {result.StatusCode}.");
            return;
        }

        _placeholder.Visible = false;
        Mode = PetVisualMode.Live2D;
        DisplayBounds = result.DisplayBounds;
        LocomotionSettings = validation.Manifest.Locomotion;
        _live2DAdapter.SetPaused(_paused);
        _logInformation(
            $"The local Live2D visual loaded; model={validation.Manifest.Id}, " +
            $"meshes={result.MeshCount}, parameters={result.ParameterCount}, " +
            $"motionGroups={result.MotionGroupCount}, " +
            $"expressions={result.ExpressionCount}, hitAreas={result.HitAreaCount}, " +
            $"manifestWarnings={validation.Warnings.Count}.");
        GD.Print(
            $"DesktopPet M2 Live2D visual loaded. " +
            $"Model: {validation.Manifest.Id}; meshes: {result.MeshCount}; " +
            $"parameters: {result.ParameterCount}; hitAreas: {result.HitAreaCount}.");
        GD.Print(
            $"DesktopPet M2 manifest mappings active. " +
            $"Motions: {validation.Manifest.Motions.Count}; " +
            $"expressions: {validation.Manifest.Expressions.Count}; " +
            $"hitAreas: {validation.Manifest.HitAreas.Count}.");
    }

    private void UnloadVisual()
    {
        _live2DAdapter?.Dispose();
        _live2DAdapter = null;
        _placeholder.Visible = true;
        Mode = PetVisualMode.Placeholder;
        DisplayBounds = null;
        LocomotionSettings = LocomotionSettings.Default;
    }

    public void Process(double delta, Vector2 pointerPosition)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _live2DAdapter?.Process(delta, pointerPosition);
    }

    public bool IsInteractivePoint(Vector2 viewportPosition)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return
            Mode == PetVisualMode.Placeholder ||
            _live2DAdapter?.TryGetHitAction(viewportPosition, out _) == true;
    }

    public bool HandleClick(Vector2 viewportPosition)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return
            _live2DAdapter?.TryGetHitAction(viewportPosition, out var action) == true &&
            _live2DAdapter.PlayAction(action);
    }

    public void SetDiagnosticMouthOpen(float normalizedValue)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _live2DAdapter?.SetMouthOpen(normalizedValue);
    }

    public void ReleaseDiagnosticMouth()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _live2DAdapter?.ReleaseMouth();
    }

    public void ApplyLocomotionPhase(LocomotionPhase phase)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ApplyBehavior(
            phase switch
            {
                LocomotionPhase.Idle => PetBehavior.Idle,
                LocomotionPhase.Dragging => PetBehavior.Dragged,
                LocomotionPhase.WalkingLeft => PetBehavior.WalkLeft,
                LocomotionPhase.WalkingRight => PetBehavior.WalkRight,
                LocomotionPhase.Falling => PetBehavior.Fall,
                LocomotionPhase.Landing => PetBehavior.Land,
                _ => throw new ArgumentOutOfRangeException(nameof(phase)),
            });
    }

    public void ApplyBehavior(PetBehavior behavior)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_live2DAdapter is null)
        {
            return;
        }

        switch (behavior)
        {
            case PetBehavior.Idle:
            case PetBehavior.WakeUp:
            case PetBehavior.ErrorRecovery:
            case PetBehavior.Shutdown:
                _live2DAdapter.PlayAction(Live2DVisualAction.Idle);
                break;
            case PetBehavior.Blink:
                // Eye blink already runs as a bounded Live2D auto effect.
                break;
            case PetBehavior.LookAtCursor:
            case PetBehavior.Thinking:
                _live2DAdapter.PlayAction(Live2DVisualAction.LookAtCursor);
                break;
            case PetBehavior.Talk:
            case PetBehavior.Comfort:
                _live2DAdapter.PlayAction(Live2DVisualAction.Talk);
                break;
            case PetBehavior.Happy:
            case PetBehavior.Celebrate:
                _live2DAdapter.PlayAction(Live2DVisualAction.Happy);
                break;
            case PetBehavior.Sad:
                _live2DAdapter.PlayAction(Live2DVisualAction.Sad);
                break;
            case PetBehavior.Sleep:
                _live2DAdapter.PlayAction(Live2DVisualAction.Sleep);
                break;
            case PetBehavior.Dragged:
                _live2DAdapter.PlayAction(Live2DVisualAction.Dragged);
                break;
            case PetBehavior.WalkLeft:
                _live2DAdapter.SetFacing(faceLeft: true);
                _live2DAdapter.PlayAction(Live2DVisualAction.WalkLeft);
                break;
            case PetBehavior.WalkRight:
                _live2DAdapter.SetFacing(faceLeft: false);
                _live2DAdapter.PlayAction(Live2DVisualAction.WalkRight);
                break;
            case PetBehavior.Fall:
                _live2DAdapter.PlayAction(Live2DVisualAction.Fall);
                break;
            case PetBehavior.Land:
                _live2DAdapter.PlayAction(Live2DVisualAction.Land);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(behavior));
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_paused)
        {
            RenderingServer.RenderLoopEnabled = _renderLoopWasEnabled;
            OS.LowProcessorUsageMode = _lowProcessorUsageWasEnabled;
            _paused = false;
        }

        _disposed = true;
        UnloadVisual();
    }
}
