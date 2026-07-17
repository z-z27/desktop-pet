namespace DesktopPet.Application.Windowing;

public interface IWindowVisibilityController
{
    bool CanControl(nint windowHandle);

    bool IsVisible(nint windowHandle);

    bool TryShow(nint windowHandle);

    bool TryHide(nint windowHandle);
}
