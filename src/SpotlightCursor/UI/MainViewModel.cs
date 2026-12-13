using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpotlightCursor.Models;
using SpotlightCursor.Overlay;
using SpotlightCursor.Services;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SpotlightCursor.UI;

public sealed record EnumDisplayOption<T>(T Value, string Label);

public sealed class ProfileOptionViewModel : ObservableObject
{
    private bool _isActive;

    public string Name { get; }
    public string Description { get; }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (SetProperty(ref _isActive, value))
            {
                OnPropertyChanged(nameof(Appearance));
            }
        }
    }

    public ControlAppearance Appearance => IsActive ? ControlAppearance.Primary : ControlAppearance.Secondary;

    public ProfileOptionViewModel(string name, string description, bool isActive)
    {
        Name = name;
        Description = description;
        _isActive = isActive;
    }
}

public sealed partial class MainViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly IOverlayCoordinator _coordinator;
    private readonly ITrayIconManager _tray;
    private readonly Action<bool> _setStartupEnabled;
    private readonly DispatcherTimer _saveDebounceTimer;
    private readonly object _saveChainLock = new();
    private Task _saveChain = Task.CompletedTask;
    private AppSettings _settings;
    private bool _suppressApply;
    private bool _hasPendingSave;
    private bool _preSpotlightEnabled = true;
    private string _hotkeyConflictWarning = string.Empty;

    public event Action<AppSettings>? SettingsUpdated;

    public MainViewModel(
        AppSettings initialSettings,
        SettingsService settingsService,
        IOverlayCoordinator coordinator,
        ITrayIconManager tray,
        Action<bool>? setStartupEnabled = null)
    {
        _settings = initialSettings.Clone();
        _settings.ValidateAndClamp();
        _settingsService = settingsService;
        _coordinator = coordinator;
        _tray = tray;
        _setStartupEnabled = setStartupEnabled ?? StartupService.SetEnabled;

        _saveDebounceTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(150)
        };
        _saveDebounceTimer.Tick += (_, _) => FlushSave();

        var profiles = new List<ProfileOptionViewModel>(PresetFactory.Presets.Count);
        foreach (var preset in PresetFactory.Presets)
        {
            bool active = string.Equals(preset.Name, _settings.ActivePresetName, StringComparison.OrdinalIgnoreCase);
            profiles.Add(new ProfileOptionViewModel(preset.Name, preset.Description, active));
        }
        ProfileOptions = profiles;

        ApplyTheme(_settings.Theme);
        UpdateActiveProfileIndicators();
    }

    [RelayCommand]
    private void ApplyPreset(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        _suppressApply = true;
        PresetFactory.SwitchProfile(_settings, name);
        _suppressApply = false;
        ApplyAndPersist(saveVisualProfile: false, immediateSave: true);
        NotifyAllProperties();
    }

    [RelayCommand]
    private void SetPrimaryColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return;
        PrimaryColorHex = hex;
    }

    [RelayCommand]
    private void TriggerSamplePulse() => _coordinator.TriggerAttentionPulse();

    [RelayCommand]
    private void RestoreSystemCursor()
    {
        _coordinator.RestoreSystemCursorNow();
        _suppressApply = true;
        _settings.SingleWindowCursorEnabled = false;
        _suppressApply = false;
        ApplyAndPersist(saveVisualProfile: true, immediateSave: true);
        OnPropertyChanged(nameof(SingleWindowCursorEnabled));
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        _suppressApply = true;
        var preservedTheme = _settings.Theme;
        _settings = new AppSettings { Theme = preservedTheme };
        PresetFactory.ResetAllProfilesToDefaults(_settings);
        _settings.ValidateAndClamp();
        _setStartupEnabled(_settings.StartWithWindows);
        _suppressApply = false;
        ApplyTheme(_settings.Theme);
        ApplyAndPersist(saveVisualProfile: false, immediateSave: true);
        NotifyAllProperties();
    }

    public IReadOnlyList<string> QuickPalette { get; } = new[]
    {
        "#FFD500", "#FF4D4F", "#00D4FF", "#22C55E", "#A855F7", "#FF6D00", "#FFFFFF"
    };

    public IReadOnlyList<ProfileOptionViewModel> ProfileOptions { get; }
    public IReadOnlyList<int> CursorSizes { get; } = new[] { 48, 64, 80, 96 };

    public IReadOnlyList<EnumDisplayOption<HighlightMode>> ModeOptions { get; } = new[]
    {
        new EnumDisplayOption<HighlightMode>(HighlightMode.Halo, "Halo (Resaltador)"),
        new EnumDisplayOption<HighlightMode>(HighlightMode.Ring, "Anillo (Contorno)"),
        new EnumDisplayOption<HighlightMode>(HighlightMode.Spotlight, "Spotlight (Foco oscuro)"),
        new EnumDisplayOption<HighlightMode>(HighlightMode.Laser, "Láser")
    };

    public IReadOnlyList<EnumDisplayOption<HighlightShape>> ShapeOptions { get; } = new[]
    {
        new EnumDisplayOption<HighlightShape>(HighlightShape.Circle, "Círculo"),
        new EnumDisplayOption<HighlightShape>(HighlightShape.RoundedRectangle, "Cápsula / Rectángulo"),
        new EnumDisplayOption<HighlightShape>(HighlightShape.Square, "Cuadrado")
    };

    public IReadOnlyList<EnumDisplayOption<AppThemeMode>> ThemeOptions { get; } = new[]
    {
        new EnumDisplayOption<AppThemeMode>(AppThemeMode.System, "Sistema"),
        new EnumDisplayOption<AppThemeMode>(AppThemeMode.Dark, "Oscuro"),
        new EnumDisplayOption<AppThemeMode>(AppThemeMode.Light, "Claro")
    };

    public AppSettings CurrentSettings => _settings;

    public string HotkeyConflictWarning => _hotkeyConflictWarning;
    public bool HasHotkeyConflictWarning => !string.IsNullOrEmpty(_hotkeyConflictWarning);

    public void SetHotkeyConflictWarning(IReadOnlyList<HotkeyAction> failedActions)
    {
        string next = failedActions.Count == 0
            ? string.Empty
            : "Algunos atajos globales no se pudieron registrar porque otra aplicación ya los usa: " +
              string.Join(", ", failedActions.Select(FormatActionLabel)) + ".";

        if (string.Equals(_hotkeyConflictWarning, next, StringComparison.Ordinal)) return;
        _hotkeyConflictWarning = next;
        OnPropertyChanged(nameof(HotkeyConflictWarning));
        OnPropertyChanged(nameof(HasHotkeyConflictWarning));
    }

    private static string FormatActionLabel(HotkeyAction action) => action switch
    {
        HotkeyAction.ToggleHighlight => "Resaltador",
        HotkeyAction.ToggleSpotlight => "Spotlight",
        HotkeyAction.ToggleMagnifier => "Lupa",
        HotkeyAction.TriggerPulse => "Pulso",
        HotkeyAction.ToggleSingleWindow => "Ventana Compartida",
        HotkeyAction.CyclePreset => "Siguiente perfil",
        _ => action.ToString()
    };

    public string ToggleHighlightSubtitle =>
        $"Activa o pausa el efecto visual en pantalla ({_settings.ToggleHighlightHotkey.ToDisplayString()})";

    public string MagnifierHeaderText =>
        $"Activar Lupa circular ({_settings.ToggleMagnifierHotkey.ToDisplayString()})";

    public string SingleWindowHeaderText =>
        $"Activar Modo Ventana Compartida ({_settings.ToggleSingleWindowHotkey.ToDisplayString()})";

    public bool IsEnabled
    {
        get => _settings.IsEnabled;
        set { if (SetSetting(_settings.IsEnabled, value, v => _settings.IsEnabled = v, true)) OnPropertyChanged(); }
    }

    public HighlightMode Mode
    {
        get => _settings.Mode;
        set
        {
            if (SetSetting(_settings.Mode, value, v =>
            {
                _settings.Mode = v;
                if (v != HighlightMode.Spotlight)
                {
                    _settings.LastNonSpotlightMode = v;
                }
            }, true))
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsSpotlightMode));
            }
        }
    }

    public bool IsSpotlightMode => _settings.Mode == HighlightMode.Spotlight;

    public HighlightShape Shape
    {
        get => _settings.Shape;
        set { if (SetSetting(_settings.Shape, value, v => _settings.Shape = v, true)) OnPropertyChanged(); }
    }

    public string PrimaryColorHex
    {
        get => _settings.PrimaryColorHex;
        set
        {
            string normalized = ColorHelper.NormalizeHex(value, _settings.PrimaryColorHex);
            if (SetSetting(_settings.PrimaryColorHex, normalized, v => _settings.PrimaryColorHex = v, true)) OnPropertyChanged();
        }
    }

    public string BorderColorHex
    {
        get => _settings.BorderColorHex;
        set
        {
            string normalized = ColorHelper.NormalizeHex(value, _settings.BorderColorHex);
            if (SetSetting(_settings.BorderColorHex, normalized, v => _settings.BorderColorHex = v, true)) OnPropertyChanged();
        }
    }

    public double Radius
    {
        get => _settings.Radius;
        set { if (SetSetting(_settings.Radius, value, v => _settings.Radius = v, true)) OnPropertyChanged(); }
    }

    public double Opacity
    {
        get => _settings.Opacity;
        set { if (SetSetting(_settings.Opacity, value, v => _settings.Opacity = v, true)) OnPropertyChanged(); }
    }

    public double BorderThickness
    {
        get => _settings.BorderThickness;
        set { if (SetSetting(_settings.BorderThickness, value, v => _settings.BorderThickness = v, true)) OnPropertyChanged(); }
    }

    public bool ShowBorder
    {
        get => _settings.ShowBorder;
        set { if (SetSetting(_settings.ShowBorder, value, v => _settings.ShowBorder = v, true)) OnPropertyChanged(); }
    }

    public bool ShowCrosshair
    {
        get => _settings.ShowCrosshair;
        set { if (SetSetting(_settings.ShowCrosshair, value, v => _settings.ShowCrosshair = v, true)) OnPropertyChanged(); }
    }

    public double SpotlightBackdropOpacity
    {
        get => _settings.SpotlightBackdropOpacity;
        set { if (SetSetting(_settings.SpotlightBackdropOpacity, value, v => _settings.SpotlightBackdropOpacity = v, true)) OnPropertyChanged(); }
    }

    public bool EnableClickRipples
    {
        get => _settings.EnableClickRipples;
        set { if (SetSetting(_settings.EnableClickRipples, value, v => _settings.EnableClickRipples = v, true)) OnPropertyChanged(); }
    }

    public string LeftClickColorHex
    {
        get => _settings.LeftClickColorHex;
        set
        {
            string normalized = ColorHelper.NormalizeHex(value, _settings.LeftClickColorHex);
            if (SetSetting(_settings.LeftClickColorHex, normalized, v => _settings.LeftClickColorHex = v, false)) OnPropertyChanged();
        }
    }

    public string RightClickColorHex
    {
        get => _settings.RightClickColorHex;
        set
        {
            string normalized = ColorHelper.NormalizeHex(value, _settings.RightClickColorHex);
            if (SetSetting(_settings.RightClickColorHex, normalized, v => _settings.RightClickColorHex = v, false)) OnPropertyChanged();
        }
    }

    public double ClickRippleMaxRadius
    {
        get => _settings.ClickRippleMaxRadius;
        set { if (SetSetting(_settings.ClickRippleMaxRadius, value, v => _settings.ClickRippleMaxRadius = v, false)) OnPropertyChanged(); }
    }

    public int ClickRippleDurationMs
    {
        get => _settings.ClickRippleDurationMs;
        set { if (SetSetting(_settings.ClickRippleDurationMs, value, v => _settings.ClickRippleDurationMs = v, false)) OnPropertyChanged(); }
    }

    public bool EnableDoubleCtrlPulse
    {
        get => _settings.EnableDoubleCtrlPulse;
        set { if (SetSetting(_settings.EnableDoubleCtrlPulse, value, v => _settings.EnableDoubleCtrlPulse = v, false)) OnPropertyChanged(); }
    }

    public string PulseColorHex
    {
        get => _settings.PulseColorHex;
        set
        {
            string normalized = ColorHelper.NormalizeHex(value, _settings.PulseColorHex);
            if (SetSetting(_settings.PulseColorHex, normalized, v => _settings.PulseColorHex = v, false)) OnPropertyChanged();
        }
    }

    public bool MagnifierEnabled
    {
        get => _settings.MagnifierEnabled;
        set { if (SetSetting(_settings.MagnifierEnabled, value, v => _settings.MagnifierEnabled = v, false)) OnPropertyChanged(); }
    }

    public double MagnifierZoom
    {
        get => _settings.MagnifierZoom;
        set { if (SetSetting(_settings.MagnifierZoom, value, v => _settings.MagnifierZoom = v, false)) OnPropertyChanged(); }
    }

    public int MagnifierDiameterPx
    {
        get => _settings.MagnifierDiameterPx;
        set { if (SetSetting(_settings.MagnifierDiameterPx, value, v => _settings.MagnifierDiameterPx = v, false)) OnPropertyChanged(); }
    }

    public string MagnifierRingColorHex
    {
        get => _settings.MagnifierRingColorHex;
        set
        {
            string normalized = ColorHelper.NormalizeHex(value, _settings.MagnifierRingColorHex);
            if (SetSetting(_settings.MagnifierRingColorHex, normalized, v => _settings.MagnifierRingColorHex = v, false)) OnPropertyChanged();
        }
    }

    public bool SingleWindowCursorEnabled
    {
        get => _settings.SingleWindowCursorEnabled;
        set { if (SetSetting(_settings.SingleWindowCursorEnabled, value, v => _settings.SingleWindowCursorEnabled = v, true)) OnPropertyChanged(); }
    }

    public int SystemCursorSizePx
    {
        get => _settings.SystemCursorSizePx;
        set { if (SetSetting(_settings.SystemCursorSizePx, value, v => _settings.SystemCursorSizePx = v, true)) OnPropertyChanged(); }
    }

    public bool SyncSystemCursorWithAppearance
    {
        get => _settings.SyncSystemCursorWithAppearance;
        set { if (SetSetting(_settings.SyncSystemCursorWithAppearance, value, v => _settings.SyncSystemCursorWithAppearance = v, true)) OnPropertyChanged(); }
    }

    public HotkeyBinding ToggleHighlightHotkey
    {
        get => _settings.ToggleHighlightHotkey;
        set
        {
            var next = value ?? new HotkeyBinding();
            if (SetSetting(_settings.ToggleHighlightHotkey, next, v => _settings.ToggleHighlightHotkey = v, false))
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(ToggleHighlightSubtitle));
            }
        }
    }

    public HotkeyBinding ToggleSpotlightHotkey
    {
        get => _settings.ToggleSpotlightHotkey;
        set
        {
            var next = value ?? new HotkeyBinding();
            if (SetSetting(_settings.ToggleSpotlightHotkey, next, v => _settings.ToggleSpotlightHotkey = v, false)) OnPropertyChanged();
        }
    }

    public HotkeyBinding ToggleMagnifierHotkey
    {
        get => _settings.ToggleMagnifierHotkey;
        set
        {
            var next = value ?? new HotkeyBinding();
            if (SetSetting(_settings.ToggleMagnifierHotkey, next, v => _settings.ToggleMagnifierHotkey = v, false))
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(MagnifierHeaderText));
            }
        }
    }

    public HotkeyBinding TriggerPulseHotkey
    {
        get => _settings.TriggerPulseHotkey;
        set
        {
            var next = value ?? new HotkeyBinding();
            if (SetSetting(_settings.TriggerPulseHotkey, next, v => _settings.TriggerPulseHotkey = v, false)) OnPropertyChanged();
        }
    }

    public HotkeyBinding ToggleSingleWindowHotkey
    {
        get => _settings.ToggleSingleWindowHotkey;
        set
        {
            var next = value ?? new HotkeyBinding();
            if (SetSetting(_settings.ToggleSingleWindowHotkey, next, v => _settings.ToggleSingleWindowHotkey = v, false))
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(SingleWindowHeaderText));
            }
        }
    }

    public HotkeyBinding CyclePresetHotkey
    {
        get => _settings.CyclePresetHotkey;
        set
        {
            var next = value ?? new HotkeyBinding();
            if (SetSetting(_settings.CyclePresetHotkey, next, v => _settings.CyclePresetHotkey = v, false)) OnPropertyChanged();
        }
    }

    public bool EscapeClosesFocusModes
    {
        get => _settings.EscapeClosesFocusModes;
        set { if (SetSetting(_settings.EscapeClosesFocusModes, value, v => _settings.EscapeClosesFocusModes = v, false)) OnPropertyChanged(); }
    }

    public AppThemeMode Theme
    {
        get => _settings.Theme;
        set
        {
            if (SetSetting(_settings.Theme, value, v => _settings.Theme = v, false))
            {
                ApplyTheme(value);
                OnPropertyChanged();
            }
        }
    }

    public bool StartWithWindows
    {
        get => _settings.StartWithWindows;
        set
        {
            if (SetSetting(_settings.StartWithWindows, value, v => _settings.StartWithWindows = v, false))
            {
                _setStartupEnabled(value);
                OnPropertyChanged();
            }
        }
    }

    public bool StartMinimizedToTray
    {
        get => _settings.StartMinimizedToTray;
        set { if (SetSetting(_settings.StartMinimizedToTray, value, v => _settings.StartMinimizedToTray = v, false)) OnPropertyChanged(); }
    }

    public string ActivePresetName => _settings.ActivePresetName;

    public void HandleHotkeyAction(HotkeyAction action)
    {
        switch (action)
        {
            case HotkeyAction.ToggleHighlight:
                IsEnabled = !IsEnabled;
                FlushSave();
                break;
            case HotkeyAction.ToggleSpotlight:
                ToggleSpotlightMode(saveImmediately: true);
                break;
            case HotkeyAction.ToggleMagnifier:
                MagnifierEnabled = !MagnifierEnabled;
                FlushSave();
                break;
            case HotkeyAction.TriggerPulse:
                _coordinator.TriggerAttentionPulse();
                break;
            case HotkeyAction.ToggleSingleWindow:
                SingleWindowCursorEnabled = !SingleWindowCursorEnabled;
                FlushSave();
                break;
            case HotkeyAction.CyclePreset:
                _suppressApply = true;
                PresetFactory.CycleNext(_settings);
                _suppressApply = false;
                ApplyAndPersist(saveVisualProfile: false, immediateSave: true);
                NotifyAllProperties();
                break;
        }
    }

    public void HandleEscapeFocusDismiss()
    {
        if (!_settings.EscapeClosesFocusModes) return;

        bool changed = false;
        _suppressApply = true;

        if (_settings.MagnifierEnabled)
        {
            _settings.MagnifierEnabled = false;
            changed = true;
        }

        if (_settings.Mode == HighlightMode.Spotlight && _settings.IsEnabled)
        {
            ExitSpotlightMode();
            changed = true;
        }

        _suppressApply = false;
        if (changed)
        {
            ApplyAndPersist(saveVisualProfile: false, immediateSave: true);
            NotifyAllProperties();
        }
    }

    public void HandleMagnifierFailure()
    {
        if (!_settings.MagnifierEnabled) return;
        _suppressApply = true;
        _settings.MagnifierEnabled = false;
        _suppressApply = false;
        _tray.UpdateState(_settings);
        OnPropertyChanged(nameof(MagnifierEnabled));
    }

    public void FlushSave()
    {
        _saveDebounceTimer.Stop();
        if (!_hasPendingSave) return;
        _hasPendingSave = false;
        AppSettings snapshot = _settings.Clone();
        lock (_saveChainLock)
        {
            _saveChain = _saveChain.ContinueWith(
                _ => _settingsService.TrySave(snapshot),
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default);
        }
    }

    public void FlushSaveSync()
    {
        if (_hasPendingSave)
        {
            FlushSave();
        }

        Task pending;
        lock (_saveChainLock)
        {
            pending = _saveChain;
        }

        try
        {
            pending.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // TrySave already handles/logs exceptions.
        }
    }

    private void ToggleSpotlightMode(bool saveImmediately)
    {
        _suppressApply = true;
        if (_settings.IsEnabled && _settings.Mode == HighlightMode.Spotlight)
        {
            ExitSpotlightMode();
        }
        else
        {
            _preSpotlightEnabled = _settings.IsEnabled;
            if (_settings.Mode != HighlightMode.Spotlight)
            {
                _settings.LastNonSpotlightMode = _settings.Mode;
            }
            _settings.Mode = HighlightMode.Spotlight;
            _settings.IsEnabled = true;
        }
        _suppressApply = false;

        ApplyAndPersist(saveVisualProfile: false, immediateSave: saveImmediately);
        NotifyAllProperties();
    }

    private void ExitSpotlightMode()
    {
        if (string.Equals(_settings.ActivePresetName, PresetFactory.PresetNames.DarkSpotlight, StringComparison.OrdinalIgnoreCase))
        {
            _settings.IsEnabled = false;
        }
        else
        {
            _settings.Mode = _settings.LastNonSpotlightMode;
            _settings.IsEnabled = _preSpotlightEnabled;
        }
    }

    private bool SetSetting<T>(T currentValue, T newValue, Action<T> assign, bool saveVisualProfile)
    {
        if (EqualityComparer<T>.Default.Equals(currentValue, newValue))
        {
            return false;
        }

        assign(newValue);
        if (!_suppressApply)
        {
            ApplyAndPersist(saveVisualProfile, immediateSave: false);
        }
        return true;
    }

    private void ApplyAndPersist(bool saveVisualProfile, bool immediateSave)
    {
        if (saveVisualProfile)
        {
            PresetFactory.SaveCurrentIntoActiveProfile(_settings);
        }

        _settings.ValidateAndClamp();
        _coordinator.UpdateSettings(_settings);
        _tray.UpdateState(_settings);
        SettingsUpdated?.Invoke(_settings);
        UpdateActiveProfileIndicators();
        OnPropertyChanged(nameof(ActivePresetName));

        _hasPendingSave = true;
        if (immediateSave)
        {
            FlushSave();
        }
        else
        {
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }
    }

    private void UpdateActiveProfileIndicators()
    {
        foreach (var opt in ProfileOptions)
        {
            opt.IsActive = string.Equals(opt.Name, _settings.ActivePresetName, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void NotifyAllProperties()
    {
        OnPropertyChanged(string.Empty);
    }

    private static void ApplyTheme(AppThemeMode mode)
    {
        if (Application.Current is null) return;

        if (mode == AppThemeMode.System)
        {
            ApplicationThemeManager.ApplySystemTheme();
            return;
        }

        var target = mode == AppThemeMode.Light ? ApplicationTheme.Light : ApplicationTheme.Dark;
        ApplicationThemeManager.Apply(target);
    }
}
