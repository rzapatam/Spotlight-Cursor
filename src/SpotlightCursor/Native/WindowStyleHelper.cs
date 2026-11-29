using System;

namespace SpotlightCursor.Native;

internal static class WindowStyleHelper
{
    public static void MakeClickThroughOverlay(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        long exStyle = Win32Native.GetWindowLongPtr(hwnd, Win32Constants.GWL_EXSTYLE).ToInt64();
        exStyle |= Win32Constants.WS_EX_TRANSPARENT
                 | Win32Constants.WS_EX_LAYERED
                 | Win32Constants.WS_EX_TOPMOST
                 | Win32Constants.WS_EX_TOOLWINDOW
                 | Win32Constants.WS_EX_NOACTIVATE;
        Win32Native.SetWindowLongPtr(hwnd, Win32Constants.GWL_EXSTYLE, new IntPtr(exStyle));
    }

    public static void PositionTopMost(IntPtr hwnd, int x, int y, int width, int height)
    {
        if (hwnd == IntPtr.Zero) return;

        Win32Native.SetWindowPos(
            hwnd,
            Win32Constants.HWND_TOPMOST,
            x, y, width, height,
            Win32Constants.SWP_NOACTIVATE | Win32Constants.SWP_SHOWWINDOW);
    }

    public static void ReassertTopMost(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        Win32Native.SetWindowPos(
            hwnd,
            Win32Constants.HWND_TOPMOST,
            0, 0, 0, 0,
            Win32Constants.SWP_NOMOVE | Win32Constants.SWP_NOSIZE | Win32Constants.SWP_NOACTIVATE);
    }
}
