using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Microsoft.Win32;
using SpotlightCursor.Models;
using SpotlightCursor.Native;
using SpotlightCursor.Services;

namespace SpotlightCursor.Overlay;

public interface IOverlayCoordinator
{
    void UpdateSettings(AppSettings newSettings);
    void TriggerAttentionPulse();
    void RestoreSystemCursorNow();
}

public sealed class OverlayCoordinator : IOverlayCoordinator, IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly GlobalMouseHookService _mouseHook;
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly MagnifierLensService _magnifier;
    private readonly SystemCursorService _systemCursor;
    private readonly OverlayState _state = new();
    private readonly List<MonitorOverlayWindow> _windows = new();
    private readonly DispatcherTimer _animTimer;
    private readonly DispatcherTimer _displayRebuildTimer;

    private AppSettings _settings;
    private int _cursorX;
    private int _cursorY;
    private long _lastRenderTick;
    private bool _pendingRender;
    private bool _overlayHasContent = true;
    private bool _disposed;

    public event Action<HotkeyAction>? HotkeyInvoked;
    public event Action? EscapeDismissedFocusModes;
    public event Action? MagnifierFailed;
    public event Action<IReadOnlyList<HotkeyAction>>? HotkeyRegistrationChanged;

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

        _displayRebuildTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(300)
        };
        _displayRebuildTimer.Tick += (_, _) =>
        {
            _displayRebuildTimer.Stop();
            if (_disposed) return;
            RebuildMonitorWindows();
            ApplyModeSideEffects();
            RenderAll(force: true);
        };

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
        if (_hotkeyService.ApplySettings(_settings))
        {
            HotkeyRegistrationChanged?.Invoke(_hotkeyService.FailedRegistrations);
        }
        _mouseHook.Start();
        ApplyModeSideEffects();
        RenderAll(force: true);
    }

    public void UpdateSettings(AppSettings newSettings)
    {
        _settings = newSettings.Clone();

        if (_hotkeyService.ApplySettings(_settings))
        {
            HotkeyRegistrationChanged?.Invoke(_hotkeyService.FailedRegistrations);
        }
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
        bool magOk = _magnifier.Configure(
            _settings.MagnifierEnabled,
            _settings.MagnifierDiameterPx,
            _settings.MagnifierZoom,
            handles,
            _cursorX,
            _cursorY);

        if (_settings.MagnifierEnabled && !magOk)
        {
            _settings.MagnifierEnabled = false;
            MagnifierFailed?.Invoke();
        }
        else if (_settings.MagnifierEnabled)
        {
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
        if (_disposed || _dispatcher.HasShutdownStarted) return;
        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed) return;
            _displayRebuildTimer.Stop();
            _displayRebuildTimer.Start();
        });
    }

    private void OnMouseMoved(int physX, int physY)
    {
        _cursorX = physX;
        _cursorY = physY;

        if (_magnifier.IsActive && !_magnifier.UpdatePosition(physX, physY))
        {
            _settings.MagnifierEnabled = false;
            MagnifierFailed?.Invoke();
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

        if ((_settings.Mode == HighlightMode.Spotlight && _settings.IsEnabled) || _settings.MagnifierEnabled)
        {
            EscapeDismissedFocusModes?.Invoke();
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
            _pendingRender = true;
            EnsureAnimationTimerRunning();
            return;
        }
        _lastRenderTick = now;
        _pendingRender = false;

        bool stillAnimating = _state.PruneExpired(now);
        if (!stillAnimating && !_pendingRender && _animTimer.IsEnabled)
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _displayRebuildTimer.Stop();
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
