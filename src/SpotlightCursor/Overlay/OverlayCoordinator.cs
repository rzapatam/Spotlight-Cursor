using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Microsoft.Win32;
using SpotlightCursor.Models;
using SpotlightCursor.Native;
using SpotlightCursor.Services;

namespace SpotlightCursor.Overlay;

public sealed class OverlayCoordinator : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly GlobalMouseHookService _mouseHook;
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly MagnifierLensService _magnifier;
    private readonly SystemCursorService _systemCursor;
    private readonly OverlayState _state = new();
    private readonly List<MonitorOverlayWindow> _windows = new();
    private readonly DispatcherTimer _animTimer;

    private AppSettings _settings;
    private int _cursorX;
    private int _cursorY;
    private long _lastRenderTick;
    private bool _overlayHasContent = true;
    private bool _disposed;

    public event Action<HotkeyAction>? HotkeyInvoked;
    public event Action? StateChangedByHotkey;

    public OverlayCoordinator(
        Dispatcher dispatcher,
        AppSettings initialSettings,
        SettingsService settingsService)
    {
        _dispatcher = dispatcher;
        _settings = initialSettings.Clone();

        _mouseHook = new GlobalMouseHookService(dispatcher);
        _hotkeyService = new GlobalHotkeyService(dispatcher);
        _magnifier = new MagnifierLensService();
        _systemCursor = new SystemCursorService(settingsService);

        _animTimer = new DispatcherTimer(DispatcherPriority.Render, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _animTimer.Tick += (_, _) => RenderAll();

        _mouseHook.MouseMoved += OnMouseMoved;
        _mouseHook.MouseClicked += OnMouseClicked;
        _hotkeyService.HotkeyPressed += OnHotkeyPressed;
        _hotkeyService.DoubleCtrlTriggered += TriggerAttentionPulse;
        _hotkeyService.EscapePressed += OnEscapePressed;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public void Start()
    {
        _systemCursor.RecoverIfFlagged();
        RebuildMonitorWindows();
        _hotkeyService.ApplySettings(_settings);
        _mouseHook.Start();
        ApplyModeSideEffects();
        RenderAll(force: true);
    }

    public void UpdateSettings(AppSettings newSettings)
    {
        _settings = newSettings.Clone();
        _settings.ValidateAndClamp();

        _hotkeyService.ApplySettings(_settings);
        ApplyModeSideEffects();
        RenderAll(force: true);
    }

    public void TriggerAttentionPulse()
    {
        if (Win32Native.GetCursorPos(out var pt))
        {
            _cursorX = pt.X;
            _cursorY = pt.Y;
        }
        _state.AddAttentionPulse(_cursorX, _cursorY, _settings, Environment.TickCount64);
        EnsureAnimationTimerRunning();
        RenderAll(force: true);
    }

    public void RestoreSystemCursorNow()
    {
        _systemCursor.RestoreOriginal();
        _settings.SingleWindowCursorEnabled = false;
    }

    private void ApplyModeSideEffects()
    {
        if (_settings.SingleWindowCursorEnabled)
        {
            _systemCursor.Apply(_settings);
        }
        else if (_systemCursor.IsApplied)
        {
            _systemCursor.RestoreOriginal();
        }

        var handles = _windows.Select(w => w.Handle).Where(h => h != IntPtr.Zero).ToList();
        _magnifier.Configure(
            _settings.MagnifierEnabled,
            _settings.MagnifierDiameterPx,
            _settings.MagnifierZoom,
            handles);

        if (_settings.MagnifierEnabled)
        {
            _magnifier.UpdatePosition(_cursorX, _cursorY);
            foreach (var w in _windows)
            {
                w.ReassertTopMost();
            }
        }
    }

    private void RebuildMonitorWindows()
    {
        foreach (var w in _windows)
        {
            w.Close();
        }
        _windows.Clear();

        foreach (var mon in MonitorHelper.GetActiveMonitors())
        {
            var win = new MonitorOverlayWindow(mon);
            win.Show();
            _windows.Add(win);
        }

        if (_settings.MagnifierEnabled)
        {
            var handles = _windows.Select(w => w.Handle).Where(h => h != IntPtr.Zero).ToList();
            _magnifier.UpdateFilterList(handles);
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed) return;
            RebuildMonitorWindows();
            ApplyModeSideEffects();
            RenderAll(force: true);
        });
    }

    private void OnMouseMoved(int physX, int physY)
    {
        _cursorX = physX;
        _cursorY = physY;

        if (_magnifier.IsActive)
        {
            _magnifier.UpdatePosition(physX, physY);
        }

        RenderAll();
    }

    private void OnMouseClicked(int physX, int physY, MouseButtonKind button)
    {
        _cursorX = physX;
        _cursorY = physY;
        if (_settings.EnableClickRipples)
        {
            _state.AddClickRipple(physX, physY, button, _settings, Environment.TickCount64);
            EnsureAnimationTimerRunning();
            RenderAll(force: true);
        }
    }

    private void OnHotkeyPressed(HotkeyAction action)
    {
        HotkeyInvoked?.Invoke(action);
    }

    private void OnEscapePressed()
    {
        if (!_settings.EscapeClosesFocusModes) return;

        bool changed = false;
        if (_settings.Mode == HighlightMode.Spotlight && _settings.IsEnabled)
        {
            _settings.IsEnabled = false;
            changed = true;
        }
        if (_settings.MagnifierEnabled)
        {
            _settings.MagnifierEnabled = false;
            changed = true;
        }

        if (changed)
        {
            ApplyModeSideEffects();
            RenderAll(force: true);
            StateChangedByHotkey?.Invoke();
        }
    }

    private void EnsureAnimationTimerRunning()
    {
        if (!_animTimer.IsEnabled)
        {
            _animTimer.Start();
        }
    }

    private void RenderAll(bool force = false)
    {
        if (_disposed) return;

        long now = Environment.TickCount64;
        if (!force && now - _lastRenderTick < 8)
        {
            return;
        }
        _lastRenderTick = now;

        bool stillAnimating = _state.PruneExpired(now);
        if (!stillAnimating && _animTimer.IsEnabled)
        {
            _animTimer.Stop();
        }

        bool showAny = _settings.IsEnabled || _settings.MagnifierEnabled || stillAnimating;
        if (!showAny && !_overlayHasContent)
        {
            return;
        }

        _overlayHasContent = showAny;
        foreach (var win in _windows)
        {
            win.RenderFrame(_cursorX, _cursorY, _settings, _state, now, _magnifier.IsActive);
        }
    }

    public AppSettings CurrentSettingsSnapshot() => _settings.Clone();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _animTimer.Stop();
        _mouseHook.Dispose();
        _hotkeyService.Dispose();
        _magnifier.Dispose();
        _systemCursor.Dispose();

        foreach (var w in _windows)
        {
            w.Close();
        }
        _windows.Clear();
    }
}
