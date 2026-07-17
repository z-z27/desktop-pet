using DesktopPet.Infrastructure.Windowing;
using Xunit;

namespace DesktopPet.Tests;

public sealed class WindowsWindowVisibilityControllerTests
{
    [Fact]
    public void ZeroHandleFailsSafelyWithoutCallingAWindow()
    {
        var controller = new WindowsWindowVisibilityController();

        Assert.False(controller.CanControl(nint.Zero));
        Assert.False(controller.IsVisible(nint.Zero));
        Assert.False(controller.TryShow(nint.Zero));
        Assert.False(controller.TryHide(nint.Zero));
    }
}
