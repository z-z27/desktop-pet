using DesktopPet.Application.Windowing;
using Xunit;

namespace DesktopPet.Tests;

public sealed class LocomotionControllerTests
{
    private static readonly PixelSize WindowSize = new(320, 320);
    private static readonly PixelRect UsableArea = new(0, 0, 1920, 1040);

    [Fact]
    public void WalkMovesAtBoundedSpeedAndStopsAtConfiguredDistance()
    {
        var controller = new LocomotionController(LocomotionSettings.Default);

        Assert.True(
            controller.StartWalk(
                HorizontalDirection.Left,
                new PixelPoint(1000, 720),
                WindowSize,
                UsableArea));

        LocomotionUpdate update = default;
        for (var index = 0; index < 100; index++)
        {
            update = controller.Advance(0.1d);
            if (update.Phase == LocomotionPhase.Idle)
            {
                break;
            }
        }

        Assert.Equal(new PixelPoint(840, 720), update.Position);
        Assert.Equal(LocomotionPhase.Idle, update.Phase);
    }

    [Fact]
    public void WalkNeverCrossesTheTaskbarAwareUsableArea()
    {
        var controller = new LocomotionController(LocomotionSettings.Default);

        Assert.True(
            controller.StartWalk(
                HorizontalDirection.Right,
                new PixelPoint(1550, 720),
                WindowSize,
                UsableArea));

        LocomotionUpdate update = default;
        for (var index = 0; index < 100; index++)
        {
            update = controller.Advance(0.1d);
            if (update.Phase == LocomotionPhase.Idle)
            {
                break;
            }
        }

        Assert.Equal(1600, update.Position.X);
        Assert.Equal(720, update.Position.Y);
    }

    [Fact]
    public void FallTransitionsThroughLandingWithoutCrossingTheFloor()
    {
        var controller = new LocomotionController(LocomotionSettings.Default);
        controller.StartFall(
            new PixelPoint(600, 100),
            WindowSize,
            UsableArea);

        var sawLanding = false;
        LocomotionUpdate update = default;
        for (var index = 0; index < 200; index++)
        {
            update = controller.Advance(0.05d);
            Assert.InRange(update.Position.Y, 100, 720);
            sawLanding |= update.Phase == LocomotionPhase.Landing;
            if (sawLanding && update.Phase == LocomotionPhase.Idle)
            {
                break;
            }
        }

        Assert.True(sawLanding);
        Assert.Equal(new PixelPoint(600, 720), update.Position);
        Assert.Equal(LocomotionPhase.Idle, update.Phase);
    }

    [Fact]
    public void DraggingAndCancelAreExplicitStates()
    {
        var controller = new LocomotionController(LocomotionSettings.Default);

        controller.StartDragging();
        Assert.Equal(LocomotionPhase.Dragging, controller.Phase);

        controller.Cancel();
        Assert.Equal(LocomotionPhase.Idle, controller.Phase);
        Assert.False(controller.IsActive);
    }

    [Theory]
    [InlineData(3d, false, DragReleaseAction.Click)]
    [InlineData(12d, false, DragReleaseAction.Stay)]
    [InlineData(12d, true, DragReleaseAction.Fall)]
    public void DragReleasePolicySeparatesClickStayAndModifiedFall(
        double movement,
        bool shiftPressed,
        DragReleaseAction expected)
    {
        var action = LocomotionInputPolicy.DecideDragRelease(
            movement,
            LocomotionSettings.Default.ClickMovementThresholdPixels,
            shiftPressed);

        Assert.Equal(expected, action);
    }
}
