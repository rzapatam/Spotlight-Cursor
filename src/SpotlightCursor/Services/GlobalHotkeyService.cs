using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using SpotlightCursor.Models;
using SpotlightCursor.Native;

namespace SpotlightCursor.Services;

public enum HotkeyAction
{
    ToggleHighlight = 1,
    ToggleSpotlight = 2,
    ToggleMagnifier = 3,
    TriggerPulse = 4,
    ToggleSingleWindow = 5,
    CyclePreset = 6
}

public sealed class GlobalHotkeyService : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly HwndSource _messageWindow;
    private readonly Dictionary<int, HotkeyAction> _registeredIds = new();
    private readonly List<HotkeyAction> _failedRegistrations = new();

    public IReadOnlyList<HotkeyAction> FailedRegistrations => _failedRegistrations;
    private readonly Win32Native.LowLevelProc _kbdProc;
    private IntPtr _kbdHook;
    private bool _doubleCtrlEnabled;
    private bool _escapeEnabled;
    private bool _ctrlWasDown;
    private long _lastCtrlReleaseTick;
    private bool _hasRegisteredOnce;
    private (HotkeyBinding, HotkeyBinding, HotkeyBinding, HotkeyBinding, HotkeyBinding, HotkeyBinding)? _lastBindings;
    private bool _disposed;

    public event Action<HotkeyAction>? HotkeyPressed;
    public event Action? DoubleCtrlTriggered;
    public event Action? EscapePressed;

    public GlobalHotkeyService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _kbdProc = KeyboardHookCallback;

        var parameters = new HwndSourceParameters("SpotlightCursor_HotkeySink")
        {
            ParentWindow = Win32Constants.HWND_MESSAGE,
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _messageWindow = new HwndSource(parameters);
        _messageWindow.AddHook(WndProc);
    }

    public bool ApplySettings(AppSettings settings)
    {
        var currentBindings = (
            settings.ToggleHighlightHotkey.Clone(),
            settings.ToggleSpotlightHotkey.Clone(),
            settings.ToggleMagnifierHotkey.Clone(),
            settings.TriggerPulseHotkey.Clone(),
            settings.ToggleSingleWindowHotkey.Clone(),
            settings.CyclePresetHotkey.Clone());

        bool hotkeysChanged = !_hasRegisteredOnce || !Equals(_lastBindings, currentBindings);
        if (hotkeysChanged)
        {
            UnregisterAllHotkeys();
            _failedRegistrations.Clear();

            TryRegister(HotkeyAction.ToggleHighlight, settings.ToggleHighlightHotkey);
            TryRegister(HotkeyAction.ToggleSpotlight, settings.ToggleSpotlightHotkey);
            TryRegister(HotkeyAction.ToggleMagnifier, settings.ToggleMagnifierHotkey);
            TryRegister(HotkeyAction.TriggerPulse, settings.TriggerPulseHotkey);
            TryRegister(HotkeyAction.ToggleSingleWindow, settings.ToggleSingleWindowHotkey);
            TryRegister(HotkeyAction.CyclePreset, settings.CyclePresetHotkey);

            _lastBindings = currentBindings;
            _hasRegisteredOnce = true;
        }

        _doubleCtrlEnabled = settings.EnableDoubleCtrlPulse;
        _escapeEnabled = settings.EscapeClosesFocusModes;

        if (_doubleCtrlEnabled || _escapeEnabled)
        {
            EnsureKeyboardHook();
        }
        else
        {
            RemoveKeyboardHook();
        }

        return hotkeysChanged;
    }

    private void TryRegister(HotkeyAction action, HotkeyBinding binding)
    {
        if (!binding.IsValid) return;
        int id = (int)action;
        if (Win32Native.RegisterHotKey(_messageWindow.Handle, id, binding.ToWin32Modifiers(), binding.ToVirtualKey()))
        {
            _registeredIds[id] = action;
        }
        else
        {
            _failedRegistrations.Add(action);
            Trace.WriteLine($"GlobalHotkeyService: failed to register {action} ({binding.ToDisplayString()}), Win32Error={Marshal.GetLastWin32Error()}");
        }
    }

    private void UnregisterAllHotkeys()
    {
        foreach (int id in _registeredIds.Keys)
        {
            Win32Native.UnregisterHotKey(_messageWindow.Handle, id);
        }
        _registeredIds.Clear();
    }

    private void EnsureKeyboardHook()
    {
        if (_kbdHook != IntPtr.Zero || _disposed) return;

        IntPtr hMod = Win32Native.GetCurrentProcessModuleHandle();
        _kbdHook = Win32Native.SetWindowsHookEx(Win32Constants.WH_KEYBOARD_LL, _kbdProc, hMod, 0);
        if (_kbdHook == IntPtr.Zero)
        {
            Trace.WriteLine($"GlobalHotkeyService: SetWindowsHookEx(WH_KEYBOARD_LL) failed, Win32Error={Marshal.GetLastWin32Error()}");
        }
    }

    private void RemoveKeyboardHook()
    {
        if (_kbdHook != IntPtr.Zero)
        {
            Win32Native.UnhookWindowsHookEx(_kbdHook);
            _kbdHook = IntPtr.Zero;
        }
        _ctrlWasDown = false;
        _lastCtrlReleaseTick = 0;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Constants.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (_registeredIds.TryGetValue(id, out var action))
            {
                handled = true;
                HotkeyPressed?.Invoke(action);
            }
        }
        return IntPtr.Zero;
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && !_disposed && !_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
            {
                int msg = wParam.ToInt32();
                var kbd = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                uint vk = kbd.vkCode;

                if (_escapeEnabled && vk == Win32Constants.VK_ESCAPE &&
                    (msg == Win32Constants.WM_KEYDOWN || msg == Win32Constants.WM_SYSKEYDOWN))
                {
                    _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                    {
                        if (!_disposed) EscapePressed?.Invoke();
                    });
                }

                if (_doubleCtrlEnabled && (vk == Win32Constants.VK_LCONTROL || vk == Win32Constants.VK_RCONTROL))
                {
                    if (msg == Win32Constants.WM_KEYDOWN || msg == Win32Constants.WM_SYSKEYDOWN)
                    {
                        _ctrlWasDown = true;
                    }
                    else if ((msg == Win32Constants.WM_KEYUP || msg == Win32Constants.WM_SYSKEYUP) && _ctrlWasDown)
                    {
                        _ctrlWasDown = false;
                        long now = Environment.TickCount64;
                        if (now - _lastCtrlReleaseTick <= 360)
                        {
                            _lastCtrlReleaseTick = 0;
                            _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                            {
                                if (!_disposed) DoubleCtrlTriggered?.Invoke();
                            });
                        }
                        else
                        {
                            _lastCtrlReleaseTick = now;
                        }
                    }
                }
                else if (msg == Win32Constants.WM_KEYDOWN || msg == Win32Constants.WM_SYSKEYDOWN)
                {
                    // Any other key (e.g. Ctrl+C) cancels both an in-flight Ctrl press and a pending double-Ctrl sequence.
                    _ctrlWasDown = false;
                    _lastCtrlReleaseTick = 0;
                }
            }
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"GlobalHotkeyService.KeyboardHookCallback error: {ex.Message}");
        }

        return Win32Native.CallNextHookEx(_kbdHook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        RemoveKeyboardHook();
        UnregisterAllHotkeys();
        _failedRegistrations.Clear();
        _messageWindow.RemoveHook(WndProc);
        _messageWindow.Dispose();
    }
}
