using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SpotlightCursor.Native;

public sealed record MonitorDescriptor(
    string DeviceName,
    int Left,
    int Top,
    int Width,
    int Height,
    uint DpiX,
    uint DpiY,
    bool IsPrimary)
{
    public int Right => Left + Width;
    public int Bottom => Top + Height;
    public double ScaleX => DpiX / 96.0;
    public double ScaleY => DpiY / 96.0;

    public bool ContainsPhysicalPoint(int x, int y) =>
        x >= Left && x < Right && y >= Top && y < Bottom;
}

internal static class MonitorHelper
{
    public static IReadOnlyList<MonitorDescriptor> GetActiveMonitors()
    {
        var monitors = new List<MonitorDescriptor>();

        Win32Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref RECT _, IntPtr _) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (!Win32Native.GetMonitorInfo(hMon, ref info))
            {
                return true;
            }

            uint dpiX = 96;
            uint dpiY = 96;
            try
            {
                if (Win32Native.GetDpiForMonitor(hMon, Win32Constants.MDT_EFFECTIVE_DPI, out uint dx, out uint dy) == 0)
                {
                    dpiX = dx > 0 ? dx : 96;
                    dpiY = dy > 0 ? dy : 96;
                }
            }
            catch
            {
                // Fallback to 96 DPI on systems without shcore support.
            }

            monitors.Add(new MonitorDescriptor(
                info.szDevice,
                info.rcMonitor.Left,
                info.rcMonitor.Top,
                info.rcMonitor.Width,
                info.rcMonitor.Height,
                dpiX,
                dpiY,
                (info.dwFlags & 1) != 0));

            return true;
        }, IntPtr.Zero);

        return monitors;
    }
}
