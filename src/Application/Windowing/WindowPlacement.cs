namespace DesktopPet.Application.Windowing;

public readonly record struct PixelPoint(int X, int Y);

public readonly record struct PixelSize(int Width, int Height)
{
    public bool IsPositive => Width > 0 && Height > 0;
}

public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public bool IsPositive => Width > 0 && Height > 0;

    public bool Contains(PixelPoint point)
    {
        return
            point.X >= X &&
            point.Y >= Y &&
            point.X < X + Width &&
            point.Y < Y + Height;
    }
}

public sealed record WindowPlacementState(
    int Version,
    string DisplayId,
    int DisplayIndex,
    double NormalizedX,
    double NormalizedY)
{
    public const int CurrentVersion = 1;
}

public interface IWindowPlacementStore
{
    WindowPlacementState? Load();

    void Save(WindowPlacementState state);
}

public static class WindowPlacementPolicy
{
    public static PixelPoint Clamp(
        PixelPoint position,
        PixelSize windowSize,
        PixelRect usableArea)
    {
        ValidateGeometry(windowSize, usableArea);

        var maximumX = Math.Max(usableArea.X, usableArea.X + usableArea.Width - windowSize.Width);
        var maximumY = Math.Max(usableArea.Y, usableArea.Y + usableArea.Height - windowSize.Height);

        return new PixelPoint(
            Math.Clamp(position.X, usableArea.X, maximumX),
            Math.Clamp(position.Y, usableArea.Y, maximumY));
    }

    public static WindowPlacementState Capture(
        string displayId,
        int displayIndex,
        PixelPoint position,
        PixelSize windowSize,
        PixelRect usableArea)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayId);
        ArgumentOutOfRangeException.ThrowIfNegative(displayIndex);
        ValidateGeometry(windowSize, usableArea);

        var clampedPosition = Clamp(position, windowSize, usableArea);
        var horizontalTravel = Math.Max(0, usableArea.Width - windowSize.Width);
        var verticalTravel = Math.Max(0, usableArea.Height - windowSize.Height);

        return new WindowPlacementState(
            WindowPlacementState.CurrentVersion,
            displayId,
            displayIndex,
            horizontalTravel == 0
                ? 0d
                : (clampedPosition.X - usableArea.X) / (double)horizontalTravel,
            verticalTravel == 0
                ? 0d
                : (clampedPosition.Y - usableArea.Y) / (double)verticalTravel);
    }

    public static PixelPoint Restore(
        WindowPlacementState state,
        PixelSize windowSize,
        PixelRect usableArea)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!IsValid(state))
        {
            throw new ArgumentException("Window placement state is invalid.", nameof(state));
        }

        ValidateGeometry(windowSize, usableArea);

        var horizontalTravel = Math.Max(0, usableArea.Width - windowSize.Width);
        var verticalTravel = Math.Max(0, usableArea.Height - windowSize.Height);
        var restoredPosition = new PixelPoint(
            usableArea.X + (int)Math.Round(
                state.NormalizedX * horizontalTravel,
                MidpointRounding.AwayFromZero),
            usableArea.Y + (int)Math.Round(
                state.NormalizedY * verticalTravel,
                MidpointRounding.AwayFromZero));

        return Clamp(restoredPosition, windowSize, usableArea);
    }

    public static PixelPoint GetBottomRightFallback(
        PixelSize windowSize,
        PixelRect usableArea,
        int margin)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(margin);
        ValidateGeometry(windowSize, usableArea);

        return Clamp(
            new PixelPoint(
                usableArea.X + usableArea.Width - windowSize.Width - margin,
                usableArea.Y + usableArea.Height - windowSize.Height - margin),
            windowSize,
            usableArea);
    }

    public static bool IsValid(WindowPlacementState? state)
    {
        return
            state is not null &&
            state.Version == WindowPlacementState.CurrentVersion &&
            !string.IsNullOrWhiteSpace(state.DisplayId) &&
            state.DisplayIndex >= 0 &&
            double.IsFinite(state.NormalizedX) &&
            double.IsFinite(state.NormalizedY) &&
            state.NormalizedX is >= 0d and <= 1d &&
            state.NormalizedY is >= 0d and <= 1d;
    }

    private static void ValidateGeometry(PixelSize windowSize, PixelRect usableArea)
    {
        if (!windowSize.IsPositive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(windowSize),
                "Window dimensions must be positive.");
        }

        if (!usableArea.IsPositive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(usableArea),
                "Usable display dimensions must be positive.");
        }
    }
}
