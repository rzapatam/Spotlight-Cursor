using System;
using System.Collections.Generic;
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

public sealed class MainViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly OverlayCoordinator _coordinator;
    private readonly TrayIconManager _tray;
    private readonly DispatcherTimer _saveDebounceTimer;
    private AppSettings _settings;
    private bool _suppressApply;
    private bool _hasPendingSave;
    private bool _preSpotlightEnabled = true;

    public event Action<AppSettings>? SettingsUpdated;

    public MainViewModel(
        AppSettings initialSettings,
        SettingsService settingsService,
        OverlayCoordinator coordinator,
        TrayIconManager tray)
    {
        _settings = initialSettings.Clone();
        _settings.ValidateAndClamp();
        _settingsService = settingsService;
        _coordinator = coordinator;
        _tray = tray;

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

        ApplyPresetCommand = new RelayCommand<string>(name =>
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            _suppressApply = true;
            PresetFactory.SwitchProfile(_settings, name);
            _suppressApply = false;
            ApplyAndPersist(saveVisualProfile: false, immediateSave: true);
            NotifyAllProperties();
        });

        SetPrimaryColorCommand = new RelayCommand<string>(hex =>
        {
            if (string.IsNullOrWhiteSpace(hex)) return;
            PrimaryColorHex = hex;
        });

        TriggerSamplePulseCommand = new RelayCommand(() => _coordinator.TriggerAttentionPulse());

        RestoreSystemCursorCommand = new RelayCommand(() =>
        {
            _coordinator.RestoreSystemCursorNow();
            _suppressApply = true;
            _settings.SingleWindowCursorEnabled = false;
            _suppressApply = false;
            ApplyAndPersist(saveVisualProfile: true, immediateSave: true);
            OnPropertyChanged(nameof(SingleWindowCursorEnabled));
        });

        ResetDefaultsCommand = new RelayCommand(() =>
        {
            _suppressApply = true;
            var preservedTheme = _settings.Theme;
            _settings = new AppSettings { Theme = preservedTheme };
            PresetFactory.ResetAllProfilesToDefaults(_settings);
            _settings.ValidateAndClamp();
            StartupService.SetEnabled(_settings.StartWithWindows);
            _suppressApply = false;
            ApplyTheme(_settings.Theme);
            ApplyAndPersist(saveVisualProfile: false, immediateSave: true);
            NotifyAllProperties();
        });

        ApplyTheme(_settings.Theme);
        UpdateActiveProfileIndicators();
    }

    public IRelayCommand<string> ApplyPresetCommand { get; }
    public IRelayCommand<string> SetPrimaryColorCommand { get; }
    public IRelayCommand TriggerSamplePulseCommand { get; }
    public IRelayCommand RestoreSystemCursorCommand { get; }
    public IRelayCommand ResetDefaultsCommand { get; }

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

    public bool IsEnabled
    {
        get => _settings.IsEnabled;
        set { if (SetSetting(() => _settings.IsEnabled = value, true)) OnPropertyChanged(); }
    }

    public HighlightMode Mode
    {
        get => _settings.Mode;
        set
        {
            if (SetSetting(() =>
            {
                _settings.Mode = value;
                if (value != HighlightMode.Spotlight)
                {
                    _settings.LastNonSpotlightMode = value;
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
        set { if (SetSetting(() => _settings.Shape = value, true)) OnPropertyChanged(); }
    }

    public string PrimaryColorHex
    {
        get => _settings.PrimaryColorHex;
        set { if (SetSetting(() => _settings.PrimaryColorHex = ColorHelper.NormalizeHex(value, _settings.PrimaryColorHex), true)) OnPropertyChanged(); }
    }

    public string BorderColorHex
    {
        get => _settings.BorderColorHex;
        set { if (SetSetting(() => _settings.BorderColorHex = ColorHelper.NormalizeHex(value, _settings.BorderColorHex), true)) OnPropertyChanged(); }
    }

    public double Radius
    {
        get => _settings.Radius;
        set { if (SetSetting(() => _settings.Radius = value, true)) OnPropertyChanged(); }
    }

    public double Opacity
    {
        get => _settings.Opacity;
        set { if (SetSetting(() => _settings.Opacity = value, true)) OnPropertyChanged(); }
    }

    public double BorderThickness
    {
        get => _settings.BorderThickness;
        set { if (SetSetting(() => _settings.BorderThickness = value, true)) OnPropertyChanged(); }
    }

    public bool ShowBorder
    {
        get => _settings.ShowBorder;
        set { if (SetSetting(() => _settings.ShowBorder = value, true)) OnPropertyChanged(); }
    }

    public bool ShowCrosshair
    {
        get => _settings.ShowCrosshair;
        set { if (SetSetting(() => _settings.ShowCrosshair = value, true)) OnPropertyChanged(); }
    }

    public double SpotlightBackdropOpacity
    {
        get => _settings.SpotlightBackdropOpacity;
        set { if (SetSetting(() => _settings.SpotlightBackdropOpacity = value, true)) OnPropertyChanged(); }
    }

    public bool EnableClickRipples
    {
        get => _settings.EnableClickRipples;
        set { if (SetSetting(() => _settings.EnableClickRipples = value, true)) OnPropertyChanged(); }
    }

    public string LeftClickColorHex
    {
        get => _settings.LeftClickColorHex;
        set { if (SetSetting(() => _settings.LeftClickColorHex = ColorHelper.NormalizeHex(value, _settings.LeftClickColorHex), false)) OnPropertyChanged(); }
    }

    public string RightClickColorHex
    {
        get => _settings.RightClickColorHex;
        set { if (SetSetting(() => _settings.RightClickColorHex = ColorHelper.NormalizeHex(value, _settings.RightClickColorHex), false)) OnPropertyChanged(); }
    }

    public double ClickRippleMaxRadius
    {
        get => _settings.ClickRippleMaxRadius;
        set { if (SetSetting(() => _settings.ClickRippleMaxRadius = value, false)) OnPropertyChanged(); }
    }

    public int ClickRippleDurationMs
    {
        get => _settings.ClickRippleDurationMs;
        set { if (SetSetting(() => _settings.ClickRippleDurationMs = value, false)) OnPropertyChanged(); }
    }

    public bool EnableDoubleCtrlPulse
    {
        get => _settings.EnableDoubleCtrlPulse;
        set { if (SetSetting(() => _settings.EnableDoubleCtrlPulse = value, false)) OnPropertyChanged(); }
    }

    public string PulseColorHex
    {
        get => _settings.PulseColorHex;
        set { if (SetSetting(() => _settings.PulseColorHex = ColorHelper.NormalizeHex(value, _settings.PulseColorHex), false)) OnPropertyChanged(); }
    }

    public bool MagnifierEnabled
    {
        get => _settings.MagnifierEnabled;
        set { if (SetSetting(() => _settings.MagnifierEnabled = value, false)) OnPropertyChanged(); }
    }

    public double MagnifierZoom
    {
        get => _settings.MagnifierZoom;
        set { if (SetSetting(() => _settings.MagnifierZoom = value, false)) OnPropertyChanged(); }
    }

    public int MagnifierDiameterPx
    {
        get => _settings.MagnifierDiameterPx;
        set { if (SetSetting(() => _settings.MagnifierDiameterPx = value, false)) OnPropertyChanged(); }
    }

    public string MagnifierRingColorHex
    {
        get => _settings.MagnifierRingColorHex;
        set { if (SetSetting(() => _settings.MagnifierRingColorHex = ColorHelper.NormalizeHex(value, _settings.MagnifierRingColorHex), false)) OnPropertyChanged(); }
    }

    public bool SingleWindowCursorEnabled
    {
        get => _settings.SingleWindowCursorEnabled;
        set { if (SetSetting(() => _settings.SingleWindowCursorEnabled = value, true)) OnPropertyChanged(); }
    }

    public int SystemCursorSizePx
    {
        get => _settings.SystemCursorSizePx;
        set { if (SetSetting(() => _settings.SystemCursorSizePx = value, true)) OnPropertyChanged(); }
    }

    public bool SyncSystemCursorWithAppearance
    {
        get => _settings.SyncSystemCursorWithAppearance;
        set { if (SetSetting(() => _settings.SyncSystemCursorWithAppearance = value, true)) OnPropertyChanged(); }
    }

    public HotkeyBinding ToggleHighlightHotkey
    {
        get => _settings.ToggleHighlightHotkey;
        set { if (SetSetting(() => _settings.ToggleHighlightHotkey = value ?? new HotkeyBinding(), false)) OnPropertyChanged(); }
    }

    public HotkeyBinding ToggleSpotlightHotkey
    {
        get => _settings.ToggleSpotlightHotkey;
        set { if (SetSetting(() => _settings.ToggleSpotlightHotkey = value ?? new HotkeyBinding(), false)) OnPropertyChanged(); }
    }

    public HotkeyBinding ToggleMagnifierHotkey
    {
        get => _settings.ToggleMagnifierHotkey;
        set { if (SetSetting(() => _settings.ToggleMagnifierHotkey = value ?? new HotkeyBinding(), false)) OnPropertyChanged(); }
    }

    public HotkeyBinding TriggerPulseHotkey
    {
        get => _settings.TriggerPulseHotkey;
        set { if (SetSetting(() => _settings.TriggerPulseHotkey = value ?? new HotkeyBinding(), false)) OnPropertyChanged(); }
    }

    public HotkeyBinding ToggleSingleWindowHotkey
    {
        get => _settings.ToggleSingleWindowHotkey;
        set { if (SetSetting(() => _settings.ToggleSingleWindowHotkey = value ?? new HotkeyBinding(), false)) OnPropertyChanged(); }
    }

    public HotkeyBinding CyclePresetHotkey
    {
        get => _settings.CyclePresetHotkey;
        set { if (SetSetting(() => _settings.CyclePresetHotkey = value ?? new HotkeyBinding(), false)) OnPropertyChanged(); }
    }

    public bool EscapeClosesFocusModes
    {
        get => _settings.EscapeClosesFocusModes;
        set { if (SetSetting(() => _settings.EscapeClosesFocusModes = value, false)) OnPropertyChanged(); }
    }

    public AppThemeMode Theme
    {
        get => _settings.Theme;
        set
        {
            if (SetSetting(() => _settings.Theme = value, false))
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
            if (SetSetting(() => _settings.StartWithWindows = value, false))
            {
                StartupService.SetEnabled(value);
                OnPropertyChanged();
            }
        }
    }

    public bool StartMinimizedToTray
    {
        get => _settings.StartMinimizedToTray;
        set { if (SetSetting(() => _settings.StartMinimizedToTray = value, false)) OnPropertyChanged(); }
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
            if (string.Equals(_settings.ActivePresetName, "Spotlight Oscuro", StringComparison.OrdinalIgnoreCase))
            {
                _settings.IsEnabled = false;
            }
            else
            {
                _settings.Mode = _settings.LastNonSpotlightMode;
                _settings.IsEnabled = _preSpotlightEnabled;
            }
            changed = true;
        }

        _suppressApply = false;
        if (changed)
        {
            ApplyAndPersist(saveVisualProfile: true, immediateSave: true);
            NotifyAllProperties();
        }
    }

    public void FlushSave()
    {
        _saveDebounceTimer.Stop();
        if (!_hasPendingSave) return;
        _hasPendingSave = false;
        _settingsService.Save(_settings);
    }

    private void ToggleSpotlightMode(bool saveImmediately)
    {
        _suppressApply = true;
        if (_settings.IsEnabled && _settings.Mode == HighlightMode.Spotlight)
        {
            if (string.Equals(_settings.ActivePresetName, "Spotlight Oscuro", StringComparison.OrdinalIgnoreCase))
            {
                _settings.IsEnabled = false;
            }
            else
            {
                _settings.Mode = _settings.LastNonSpotlightMode;
                _settings.IsEnabled = _preSpotlightEnabled;
            }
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

        ApplyAndPersist(saveVisualProfile: true, immediateSave: saveImmediately);
        NotifyAllProperties();
    }

    private bool SetSetting(Action mutate, bool saveVisualProfile)
    {
        mutate();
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
        if (mode == AppThemeMode.System)
        {
            ApplicationThemeManager.ApplySystemTheme();
            return;
        }

        var target = mode == AppThemeMode.Light ? ApplicationTheme.Light : ApplicationTheme.Dark;
        ApplicationThemeManager.Apply(target);
    }
}
