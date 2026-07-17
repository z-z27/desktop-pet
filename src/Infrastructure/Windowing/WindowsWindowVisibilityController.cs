using System.Runtime.InteropServices;
using DesktopPet.Application.Windowing;

namespace DesktopPet.Infrastructure.Windowing;

public sealed class WindowsWindowVisibilityController : IWindowVisibilityController
{
    public bool CanControl(nint windowHandle)
    {
        return OperatingSystem.IsWindows()
            && windowHandle != nint.Zero
            && NativeMethods.IsWindow(windowHandle);
    }

    public bool IsVisible(nint windowHandle)
    {
        return CanControl(windowHandle) && NativeMethods.IsWindowVisible(windowHandle);
    }

    public bool TryShow(nint windowHandle)
    {
        if (!CanControl(windowHandle))
        {
            return false;
        }

        _ = NativeMethods.ShowWindow(windowHandle, ShowWindowCommand.Show);
        return NativeMethods.IsWindowVisible(windowHandle);
    }

    public bool TryHide(nint windowHandle)
    {
        if (!CanControl(windowHandle))
        {
            return false;
        }

        _ = NativeMethods.ShowWindow(windowHandle, ShowWindowCommand.Hide);
        return !NativeMethods.IsWindowVisible(windowHandle);
    }

    private enum ShowWindowCommand
    {
        Hide = 0,
        Show = 5,
    }

    private static class NativeMethods
    {
        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindow(nint windowHandle);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindowVisible(nint windowHandle);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ShowWindow(
            nint windowHandle,
            ShowWindowCommand command);
    }
}
