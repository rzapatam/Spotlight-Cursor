using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SpotlightCursor.Native;

namespace SpotlightCursor.Services;

public sealed class MagnifierLensService : IDisposable
{
    private const string HostClassName = "SpotlightCursor_MagnifierHost";
    private static readonly Win32Native.WndProcDelegate StaticWndProc = HostWndProc;
    private static bool _classRegistered;

    private IntPtr _hwndHost;
    private IntPtr _hwndMag;
    private bool _magInitialized;
    private bool _isVisible;
    private int _diameterPx = 240;
    private double _zoom = 2.0;
    private int _lastCursorX;
    private int _lastCursorY;
    private bool _disposed;

    public bool IsActive => _isVisible && _hwndHost != IntPtr.Zero && _hwndMag != IntPtr.Zero;

    public static bool SelfTestInitialize()
    {
        if (!Win32Native.MagInitialize()) return false;
        Win32Native.MagUninitialize();
        return true;
    }

    public bool Configure(bool enabled, int diameterPx, double zoom, IReadOnlyList<IntPtr> overlayHandles, int cursorX, int cursorY)
    {
        if (_disposed) return false;

        _lastCursorX = cursorX;
        _lastCursorY = cursorY;

        int clampedDiameter = Math.Clamp(diameterPx, 160, 400);
        double clampedZoom = Math.Clamp(zoom, 1.5, 4.0);

        if (!enabled)
        {
            Hide();
            return true;
        }

        if (!EnsureCreated(clampedDiameter))
        {
            return false;
        }

        bool sizeChanged = _diameterPx != clampedDiameter;
        _diameterPx = clampedDiameter;
        _zoom = clampedZoom;

        if (sizeChanged)
        {
            ApplyCircularRegion(_diameterPx);
            Win32Native.MoveWindow(_hwndMag, 0, 0, _diameterPx, _diameterPx, false);
        }

        var transform = MAGTRANSFORM.CreateScale((float)_zoom);
        if (!Win32Native.MagSetWindowTransform(_hwndMag, ref transform))
        {
            Hide();
            return false;
        }

        UpdateFilterList(overlayHandles);

        if (!UpdatePosition(_lastCursorX, _lastCursorY, forceEvenIfHidden: true))
        {
            return false;
        }

        if (!_isVisible)
        {
            _isVisible = true;
            Win32Native.ShowWindow(_hwndHost, 4); // SW_SHOWNOACTIVATE
        }

        WindowStyleHelper.ReassertTopMost(_hwndHost);
        return true;
    }

    public void UpdateFilterList(IReadOnlyList<IntPtr> overlayHandles)
    {
        if (_hwndMag == IntPtr.Zero || _hwndHost == IntPtr.Zero) return;

        var exclude = new List<IntPtr>(overlayHandles.Count + 1) { _hwndHost };
        foreach (IntPtr h in overlayHandles)
        {
            if (h != IntPtr.Zero) exclude.Add(h);
        }

        Win32Native.MagSetWindowFilterList(
            _hwndMag,
            Win32Constants.MW_FILTERMODE_EXCLUDE,
            exclude.Count,
            exclude.ToArray());
    }

    public bool UpdatePosition(int physicalX, int physicalY, bool forceEvenIfHidden = false)
    {
        _lastCursorX = physicalX;
        _lastCursorY = physicalY;
        if (!forceEvenIfHidden && !IsActive) return true;
        if (_hwndHost == IntPtr.Zero || _hwndMag == IntPtr.Zero) return false;

        int half = _diameterPx / 2;
        int winX = physicalX - half;
        int winY = physicalY - half;

        int srcW = Math.Max(16, (int)Math.Round(_diameterPx / _zoom));
        int srcH = Math.Max(16, (int)Math.Round(_diameterPx / _zoom));
        int srcHalfW = srcW / 2;
        int srcHalfH = srcH / 2;

        var sourceRect = new RECT
        {
            Left = physicalX - srcHalfW,
            Top = physicalY - srcHalfH,
            Right = physicalX - srcHalfW + srcW,
            Bottom = physicalY - srcHalfH + srcH
        };

        if (!Win32Native.MagSetWindowSource(_hwndMag, sourceRect))
        {
            Hide();
            return false;
        }

        Win32Native.InvalidateRect(_hwndMag, IntPtr.Zero, false);
        Win32Native.SetWindowPos(
            _hwndHost,
            IntPtr.Zero,
            winX, winY, _diameterPx, _diameterPx,
            Win32Constants.SWP_NOZORDER | Win32Constants.SWP_NOACTIVATE);
        return true;
    }

    public void Hide()
    {
        if (_hwndHost != IntPtr.Zero && _isVisible)
        {
            _isVisible = false;
            Win32Native.ShowWindow(_hwndHost, 0); // SW_HIDE
        }
    }

    private bool EnsureCreated(int diameterPx)
    {
        if (_hwndHost != IntPtr.Zero && _hwndMag != IntPtr.Zero) return true;

        if (!_magInitialized)
        {
            if (!Win32Native.MagInitialize()) return false;
            _magInitialized = true;
        }

        IntPtr hInstance = Win32Native.GetModuleHandle(null);
        if (!_classRegistered)
        {
            var wc = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(StaticWndProc),
                hInstance = hInstance,
                lpszClassName = HostClassName
            };
            if (Win32Native.RegisterClassEx(ref wc) == 0 &&
                Marshal.GetLastWin32Error() != Win32Constants.ERROR_CLASS_ALREADY_EXISTS)
            {
                return false;
            }
            _classRegistered = true;
        }

        int exStyle = Win32Constants.WS_EX_TOPMOST
                    | Win32Constants.WS_EX_TOOLWINDOW
                    | Win32Constants.WS_EX_TRANSPARENT
                    | Win32Constants.WS_EX_NOACTIVATE
                    | Win32Constants.WS_EX_LAYERED;

        _hwndHost = Win32Native.CreateWindowEx(
            exStyle,
            HostClassName,
            string.Empty,
            Win32Constants.WS_POPUP | Win32Constants.WS_CLIPCHILDREN,
            0, 0, diameterPx, diameterPx,
            IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);

        if (_hwndHost == IntPtr.Zero) return false;

        Win32Native.SetLayeredWindowAttributes(_hwndHost, 0, 255, Win32Constants.LWA_ALPHA);
        ApplyCircularRegion(diameterPx);

        _hwndMag = Win32Native.CreateWindowEx(
            0,
            Win32Constants.WC_MAGNIFIER,
            string.Empty,
            Win32Constants.WS_CHILD | Win32Constants.WS_VISIBLE,
            0, 0, diameterPx, diameterPx,
            _hwndHost, IntPtr.Zero, hInstance, IntPtr.Zero);

        if (_hwndMag == IntPtr.Zero)
        {
            Win32Native.DestroyWindow(_hwndHost);
            _hwndHost = IntPtr.Zero;
            return false;
        }

        return true;
    }

    private void ApplyCircularRegion(int diameterPx)
    {
        if (_hwndHost == IntPtr.Zero) return;
        IntPtr hRgn = Win32Native.CreateEllipticRgn(0, 0, diameterPx, diameterPx);
        if (hRgn == IntPtr.Zero) return;

        // If SetWindowRgn succeeds (non-zero), Windows owns hRgn and frees it automatically.
        if (Win32Native.SetWindowRgn(_hwndHost, hRgn, true) == 0)
        {
            Win32Native.DeleteObject(hRgn);
        }
    }

    private static IntPtr HostWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam) =>
        Win32Native.DefWindowProc(hWnd, msg, wParam, lParam);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _isVisible = false;

        if (_hwndHost != IntPtr.Zero)
        {
            Win32Native.DestroyWindow(_hwndHost);
            _hwndHost = IntPtr.Zero;
            _hwndMag = IntPtr.Zero;
        }

        if (_magInitialized)
        {
            Win32Native.MagUninitialize();
            _magInitialized = false;
        }
    }
}
