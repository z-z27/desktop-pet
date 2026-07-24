namespace DesktopPet.Application.Windowing;

public enum HorizontalDirection
{
    Left = -1,
    Right = 1,
}

public enum LocomotionPhase
{
    Idle,
    Dragging,
    WalkingLeft,
    WalkingRight,
    Falling,
    Landing,
}

public enum DragReleaseAction
{
    Click,
    Stay,
    Fall,
}

public static class LocomotionInputPolicy
{
    public static DragReleaseAction DecideDragRelease(
        double movementPixels,
        double clickMovementThresholdPixels,
        bool fallModifierPressed)
    {
        if (!double.IsFinite(movementPixels) || movementPixels < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(movementPixels));
        }

        if (
            !double.IsFinite(clickMovementThresholdPixels) ||
            clickMovementThresholdPixels is < 0d or > 20d
        )
        {
            throw new ArgumentOutOfRangeException(
                nameof(clickMovementThresholdPixels));
        }

        if (movementPixels <= clickMovementThresholdPixels)
        {
            return DragReleaseAction.Click;
        }

        return fallModifierPressed
            ? DragReleaseAction.Fall
            : DragReleaseAction.Stay;
    }
}

public sealed record LocomotionSettings(
    double WalkSpeedPixelsPerSecond,
    int WalkDistancePixels,
    double GravityPixelsPerSecondSquared,
    double MaximumFallSpeedPixelsPerSecond,
    double LandingDurationSeconds,
    double ClickMovementThresholdPixels)
{
    public static LocomotionSettings Default { get; } = new(
        96d,
        160,
        1800d,
        900d,
        0.25d,
        6d);

    public void Validate()
    {
        ValidateRange(WalkSpeedPixelsPerSecond, 20d, 300d, nameof(WalkSpeedPixelsPerSecond));
        if (WalkDistancePixels is < 32 or > 640)
        {
            throw new ArgumentOutOfRangeException(
                nameof(WalkDistancePixels),
                "Walk distance must be between 32 and 640 pixels.");
        }

        ValidateRange(
            GravityPixelsPerSecondSquared,
            100d,
            4000d,
            nameof(GravityPixelsPerSecondSquared));
        ValidateRange(
            MaximumFallSpeedPixelsPerSecond,
            100d,
            2000d,
            nameof(MaximumFallSpeedPixelsPerSecond));
        ValidateRange(LandingDurationSeconds, 0.05d, 2d, nameof(LandingDurationSeconds));
        ValidateRange(
            ClickMovementThresholdPixels,
            0d,
            20d,
            nameof(ClickMovementThresholdPixels));
    }

    private static void ValidateRange(
        double value,
        double minimum,
        double maximum,
        string parameterName)
    {
        if (!double.IsFinite(value) || value < minimum || value > maximum)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}

public readonly record struct LocomotionUpdate(
    PixelPoint Position,
    LocomotionPhase Phase,
    bool PositionChanged,
    bool PhaseChanged);

public sealed class LocomotionController
{
    private const double MaximumFrameDeltaSeconds = 0.1d;

    private readonly LocomotionSettings _settings;

    private double _x;
    private double _y;
    private double _targetX;
    private double _floorY;
    private double _verticalVelocity;
    private double _landingRemaining;

    public LocomotionController(LocomotionSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settings.Validate();
    }

    public LocomotionPhase Phase { get; private set; } = LocomotionPhase.Idle;

    public bool IsActive => Phase is not LocomotionPhase.Idle;

    public bool StartWalk(
        HorizontalDirection direction,
        PixelPoint currentPosition,
        PixelSize windowSize,
        PixelRect usableArea)
    {
        ValidateDirection(direction);
        Synchronize(currentPosition, windowSize, usableArea);

        var minimumX = usableArea.X;
        var maximumX = Math.Max(
            usableArea.X,
            usableArea.X + usableArea.Width - windowSize.Width);
        var requestedTarget =
            _x + ((int)direction * _settings.WalkDistancePixels);
        _targetX = Math.Clamp(requestedTarget, minimumX, maximumX);

        if (Math.Abs(_targetX - _x) < 0.5d)
        {
            Phase = LocomotionPhase.Idle;
            return false;
        }

        _verticalVelocity = 0d;
        _landingRemaining = 0d;
        Phase = direction == HorizontalDirection.Left
            ? LocomotionPhase.WalkingLeft
            : LocomotionPhase.WalkingRight;
        return true;
    }

    public void StartFall(
        PixelPoint currentPosition,
        PixelSize windowSize,
        PixelRect usableArea)
    {
        Synchronize(currentPosition, windowSize, usableArea);
        _verticalVelocity = 0d;
        _landingRemaining = 0d;
        Phase = LocomotionPhase.Falling;
    }

    public void StartDragging()
    {
        _verticalVelocity = 0d;
        _landingRemaining = 0d;
        Phase = LocomotionPhase.Dragging;
    }

    public void Cancel()
    {
        _verticalVelocity = 0d;
        _landingRemaining = 0d;
        Phase = LocomotionPhase.Idle;
    }

    public LocomotionUpdate Advance(double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
        }

        var previousPosition = ToPixelPoint(_x, _y);
        var previousPhase = Phase;
        var delta = Math.Min(deltaSeconds, MaximumFrameDeltaSeconds);

        switch (Phase)
        {
            case LocomotionPhase.WalkingLeft:
            case LocomotionPhase.WalkingRight:
                AdvanceWalking(delta);
                break;
            case LocomotionPhase.Falling:
                AdvanceFalling(delta);
                break;
            case LocomotionPhase.Landing:
                AdvanceLanding(delta);
                break;
            case LocomotionPhase.Idle:
            case LocomotionPhase.Dragging:
                break;
            default:
                throw new InvalidOperationException("Unknown locomotion phase.");
        }

        var currentPosition = ToPixelPoint(_x, _y);
        return new LocomotionUpdate(
            currentPosition,
            Phase,
            currentPosition != previousPosition,
            Phase != previousPhase);
    }

    private void Synchronize(
        PixelPoint currentPosition,
        PixelSize windowSize,
        PixelRect usableArea)
    {
        var clamped = WindowPlacementPolicy.Clamp(
            currentPosition,
            windowSize,
            usableArea);
        _x = clamped.X;
        _y = clamped.Y;
        _floorY = Math.Max(
            usableArea.Y,
            usableArea.Y + usableArea.Height - windowSize.Height);
    }

    private void AdvanceWalking(double delta)
    {
        var maximumStep = _settings.WalkSpeedPixelsPerSecond * delta;
        var distance = _targetX - _x;
        if (Math.Abs(distance) <= maximumStep)
        {
            _x = _targetX;
            Phase = LocomotionPhase.Idle;
            return;
        }

        _x += Math.Sign(distance) * maximumStep;
    }

    private void AdvanceFalling(double delta)
    {
        _verticalVelocity = Math.Min(
            _settings.MaximumFallSpeedPixelsPerSecond,
            _verticalVelocity + (_settings.GravityPixelsPerSecondSquared * delta));
        _y = Math.Min(_floorY, _y + (_verticalVelocity * delta));

        if (_y < _floorY)
        {
            return;
        }

        _y = _floorY;
        _verticalVelocity = 0d;
        _landingRemaining = _settings.LandingDurationSeconds;
        Phase = LocomotionPhase.Landing;
    }

    private void AdvanceLanding(double delta)
    {
        _landingRemaining -= delta;
        if (_landingRemaining <= 0d)
        {
            _landingRemaining = 0d;
            Phase = LocomotionPhase.Idle;
        }
    }

    private static PixelPoint ToPixelPoint(double x, double y)
    {
        return new PixelPoint(
            checked((int)Math.Round(x, MidpointRounding.AwayFromZero)),
            checked((int)Math.Round(y, MidpointRounding.AwayFromZero)));
    }

    private static void ValidateDirection(HorizontalDirection direction)
    {
        if (direction is not HorizontalDirection.Left and not HorizontalDirection.Right)
        {
            throw new ArgumentOutOfRangeException(nameof(direction));
        }
    }
}
