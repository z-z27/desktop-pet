using DesktopPet.Application.Windowing;
using Xunit;

namespace DesktopPet.Tests;

public sealed class WindowPlacementPolicyTests
{
    [Fact]
    public void CaptureAndRestoreRoundTripsOnANegativeOriginDisplay()
    {
        var usableArea = new PixelRect(-1920, 0, 1920, 1040);
        var windowSize = new PixelSize(320, 320);
        var originalPosition = new PixelPoint(-840, 510);

        var state = WindowPlacementPolicy.Capture(
            "-1920,0:1920x1080",
            1,
            originalPosition,
            windowSize,
            usableArea);
        var restoredPosition = WindowPlacementPolicy.Restore(
            state,
            windowSize,
            usableArea);

        Assert.Equal(originalPosition, restoredPosition);
        Assert.True(WindowPlacementPolicy.IsValid(state));
    }

    [Fact]
    public void ClampKeepsTheWholeWindowInsideTheUsableArea()
    {
        var result = WindowPlacementPolicy.Clamp(
            new PixelPoint(-5000, 5000),
            new PixelSize(320, 320),
            new PixelRect(-1920, 0, 1920, 1040));

        Assert.Equal(new PixelPoint(-1920, 720), result);
    }

    [Fact]
    public void BottomRightFallbackRespectsTheTaskbarAwareMargin()
    {
        var result = WindowPlacementPolicy.GetBottomRightFallback(
            new PixelSize(320, 320),
            new PixelRect(0, 0, 1920, 1040),
            margin: 24);

        Assert.Equal(new PixelPoint(1576, 696), result);
    }

    [Theory]
    [InlineData(-0.1, 0.5)]
    [InlineData(0.5, 1.1)]
    [InlineData(double.NaN, 0.5)]
    public void InvalidNormalizedPositionsAreRejected(double x, double y)
    {
        var state = new WindowPlacementState(
            WindowPlacementState.CurrentVersion,
            "0,0:1920x1080",
            0,
            x,
            y);

        Assert.False(WindowPlacementPolicy.IsValid(state));
    }
}
