using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using SpotlightCursor.Models;
using SpotlightCursor.Native;

namespace SpotlightCursor.Services;

public sealed class GlobalMouseHookService : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly Win32Native.LowLevelProc _hookProc;
    private IntPtr _hookHandle;
    private int _movePending;
    private int _lastX;
    private int _lastY;
    private readonly ConcurrentQueue<(int X, int Y, MouseButtonKind Button)> _clickQueue = new();
    private int _clickPending;
    private bool _disposed;

    public event Action<int, int>? MouseMoved;
    public event Action<int, int, MouseButtonKind>? MouseClicked;

    public GlobalMouseHookService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _hookProc = HookCallback;
    }

    public void Start()
    {
        if (_disposed || _hookHandle != IntPtr.Zero) return;

        IntPtr hMod = Win32Native.GetCurrentProcessModuleHandle();
        _hookHandle = Win32Native.SetWindowsHookEx(Win32Constants.WH_MOUSE_LL, _hookProc, hMod, 0);
        if (_hookHandle == IntPtr.Zero)
        {
            Trace.WriteLine($"GlobalMouseHookService: SetWindowsHookEx(WH_MOUSE_LL) failed, Win32Error={Marshal.GetLastWin32Error()}");
        }

        if (Win32Native.GetCursorPos(out var pt))
        {
            _lastX = pt.X;
            _lastY = pt.Y;
            MouseMoved?.Invoke(pt.X, pt.Y);
        }
    }

    public void Stop()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            Win32Native.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && !_disposed && !_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
            {
                int msg = wParam.ToInt32();
                if (msg == Win32Constants.WM_MOUSEMOVE ||
                    msg == Win32Constants.WM_LBUTTONDOWN ||
                    msg == Win32Constants.WM_RBUTTONDOWN)
                {
                    var hookStruct = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                    int x = hookStruct.pt.X;
                    int y = hookStruct.pt.Y;

                    Volatile.Write(ref _lastX, x);
                    Volatile.Write(ref _lastY, y);

                    if (Interlocked.Exchange(ref _movePending, 1) == 0)
                    {
                        _dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
                        {
                            Interlocked.Exchange(ref _movePending, 0);
                            if (!_disposed)
                            {
                                MouseMoved?.Invoke(Volatile.Read(ref _lastX), Volatile.Read(ref _lastY));
                            }
                        });
                    }

                    if (msg == Win32Constants.WM_LBUTTONDOWN || msg == Win32Constants.WM_RBUTTONDOWN)
                    {
                        var button = msg == Win32Constants.WM_LBUTTONDOWN
                            ? MouseButtonKind.Left
                            : MouseButtonKind.Right;
                        _clickQueue.Enqueue((x, y, button));

                        if (Interlocked.Exchange(ref _clickPending, 1) == 0)
                        {
                            _dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
                            {
                                Interlocked.Exchange(ref _clickPending, 0);
                                if (_disposed) return;
                                while (_clickQueue.TryDequeue(out var click))
                                {
                                    MouseClicked?.Invoke(click.X, click.Y, click.Button);
                                }
                            });
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"GlobalMouseHookService.HookCallback error: {ex.Message}");
        }

        return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
