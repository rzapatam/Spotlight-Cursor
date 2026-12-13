using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Windows.Input;
using SpotlightCursor.Services;

namespace SpotlightCursor.Models;

public sealed class AppSettings
{
    // Single source of truth for active visual appearance (serialized in JSON).
    public VisualProfile ActiveVisual { get; set; } = new();

    public HighlightMode LastNonSpotlightMode { get; set; } = HighlightMode.Halo;

    // Convenience passthroughs delegating to ActiveVisual (not duplicated in JSON).
    [JsonIgnore] public bool IsEnabled { get => ActiveVisual.IsEnabled; set => ActiveVisual.IsEnabled = value; }
    [JsonIgnore] public HighlightMode Mode { get => ActiveVisual.Mode; set => ActiveVisual.Mode = value; }
    [JsonIgnore] public HighlightShape Shape { get => ActiveVisual.Shape; set => ActiveVisual.Shape = value; }
    [JsonIgnore] public string PrimaryColorHex { get => ActiveVisual.PrimaryColorHex; set => ActiveVisual.PrimaryColorHex = value; }
    [JsonIgnore] public string BorderColorHex { get => ActiveVisual.BorderColorHex; set => ActiveVisual.BorderColorHex = value; }
    [JsonIgnore] public double Radius { get => ActiveVisual.Radius; set => ActiveVisual.Radius = value; }
    [JsonIgnore] public double Opacity { get => ActiveVisual.Opacity; set => ActiveVisual.Opacity = value; }
    [JsonIgnore] public double BorderThickness { get => ActiveVisual.BorderThickness; set => ActiveVisual.BorderThickness = value; }
    [JsonIgnore] public bool ShowBorder { get => ActiveVisual.ShowBorder; set => ActiveVisual.ShowBorder = value; }
    [JsonIgnore] public bool ShowCrosshair { get => ActiveVisual.ShowCrosshair; set => ActiveVisual.ShowCrosshair = value; }
    [JsonIgnore] public double SpotlightBackdropOpacity { get => ActiveVisual.SpotlightBackdropOpacity; set => ActiveVisual.SpotlightBackdropOpacity = value; }
    [JsonIgnore] public bool EnableClickRipples { get => ActiveVisual.EnableClickRipples; set => ActiveVisual.EnableClickRipples = value; }
    [JsonIgnore] public bool SingleWindowCursorEnabled { get => ActiveVisual.SingleWindowCursorEnabled; set => ActiveVisual.SingleWindowCursorEnabled = value; }
    [JsonIgnore] public int SystemCursorSizePx { get => ActiveVisual.SystemCursorSizePx; set => ActiveVisual.SystemCursorSizePx = value; }
    [JsonIgnore] public bool SyncSystemCursorWithAppearance { get => ActiveVisual.SyncSystemCursorWithAppearance; set => ActiveVisual.SyncSystemCursorWithAppearance = value; }

    // Click ripples and attention pulse
    public string LeftClickColorHex { get; set; } = "#FF4D4F";
    public string RightClickColorHex { get; set; } = "#2F80ED";
    public double ClickRippleMaxRadius { get; set; } = 54;
    public int ClickRippleDurationMs { get; set; } = 420;
    public bool EnableDoubleCtrlPulse { get; set; } = true;
    public string PulseColorHex { get; set; } = "#FF6D00";

    // Circular magnifier
    public bool MagnifierEnabled { get; set; } = false;
    public double MagnifierZoom { get; set; } = 2.0;
    public int MagnifierDiameterPx { get; set; } = 240;
    public string MagnifierRingColorHex { get; set; } = "#00D4FF";

    // Global hotkeys
    public HotkeyBinding ToggleHighlightHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.H);
    public HotkeyBinding ToggleSpotlightHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.S);
    public HotkeyBinding ToggleMagnifierHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.Z);
    public HotkeyBinding TriggerPulseHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.P);
    public HotkeyBinding ToggleSingleWindowHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.W);
    public HotkeyBinding CyclePresetHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.C);
    public bool EscapeClosesFocusModes { get; set; } = true;

    // System & UI
    public AppThemeMode Theme { get; set; } = AppThemeMode.System;
    public bool StartWithWindows { get; set; } = false;
    public bool StartMinimizedToTray { get; set; } = false;
    public string ActivePresetName { get; set; } = PresetFactory.PresetNames.Presentation;

    // User-customized profiles
    public Dictionary<string, VisualProfile> SavedProfiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public void ValidateAndClamp()
    {
        ActiveVisual ??= new VisualProfile();
        ActiveVisual.ValidateAndClamp();

        if (!Enum.IsDefined(LastNonSpotlightMode) || LastNonSpotlightMode == HighlightMode.Spotlight)
        {
            LastNonSpotlightMode = HighlightMode.Halo;
        }
        if (Mode != HighlightMode.Spotlight)
        {
            LastNonSpotlightMode = Mode;
        }
        if (!Enum.IsDefined(Theme)) Theme = AppThemeMode.System;

        LeftClickColorHex = ColorHelper.NormalizeHex(LeftClickColorHex, "#FF4D4F");
        RightClickColorHex = ColorHelper.NormalizeHex(RightClickColorHex, "#2F80ED");
        PulseColorHex = ColorHelper.NormalizeHex(PulseColorHex, "#FF6D00");
        MagnifierRingColorHex = ColorHelper.NormalizeHex(MagnifierRingColorHex, "#00D4FF");

        ClickRippleMaxRadius = Math.Clamp(ClickRippleMaxRadius, 24, 140);
        ClickRippleDurationMs = Math.Clamp(ClickRippleDurationMs, 180, 1200);

        MagnifierZoom = Math.Clamp(Math.Round(MagnifierZoom, 1), 1.5, 4.0);
        MagnifierDiameterPx = Math.Clamp(MagnifierDiameterPx, 160, 400);

        ToggleHighlightHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.H);
        ToggleSpotlightHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.S);
        ToggleMagnifierHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.Z);
        TriggerPulseHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.P);
        ToggleSingleWindowHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.W);
        CyclePresetHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.C);

        // Rebuild SavedProfiles with case-insensitive comparer (System.Text.Json creates ordinal dictionary).
        var normalized = new Dictionary<string, VisualProfile>(StringComparer.OrdinalIgnoreCase);
        if (SavedProfiles is not null)
        {
            foreach (var kvp in SavedProfiles)
            {
                if (string.IsNullOrWhiteSpace(kvp.Key) || kvp.Value is null) continue;
                kvp.Value.Name = kvp.Key;
                kvp.Value.ValidateAndClamp();
                normalized[kvp.Key] = kvp.Value;
            }
        }
        SavedProfiles = normalized;

        PresetFactory.EnsureDefaultProfiles(this);

        if (string.IsNullOrWhiteSpace(ActivePresetName) || !SavedProfiles.ContainsKey(ActivePresetName))
        {
            ActivePresetName = InferProfileName();
            PresetFactory.SaveCurrentIntoActiveProfile(this);
        }
        else
        {
            ActivePresetName = SavedProfiles[ActivePresetName].Name;
        }
        ActiveVisual.Name = ActivePresetName;
    }

    private string InferProfileName()
    {
        if (SingleWindowCursorEnabled) return PresetFactory.PresetNames.SharedWindow;
        return Mode switch
        {
            HighlightMode.Spotlight => PresetFactory.PresetNames.DarkSpotlight,
            HighlightMode.Ring => PresetFactory.PresetNames.ExcelRing,
            HighlightMode.Laser => PresetFactory.PresetNames.Laser,
            _ => PresetFactory.PresetNames.Presentation
        };
    }

    public AppSettings Clone()
    {
        var clonedProfiles = new Dictionary<string, VisualProfile>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in SavedProfiles)
        {
            clonedProfiles[kvp.Key] = kvp.Value.Clone();
        }

        return new AppSettings
        {
            ActiveVisual = ActiveVisual.Clone(),
            LastNonSpotlightMode = LastNonSpotlightMode,
            LeftClickColorHex = LeftClickColorHex,
            RightClickColorHex = RightClickColorHex,
            ClickRippleMaxRadius = ClickRippleMaxRadius,
            ClickRippleDurationMs = ClickRippleDurationMs,
            EnableDoubleCtrlPulse = EnableDoubleCtrlPulse,
            PulseColorHex = PulseColorHex,
            MagnifierEnabled = MagnifierEnabled,
            MagnifierZoom = MagnifierZoom,
            MagnifierDiameterPx = MagnifierDiameterPx,
            MagnifierRingColorHex = MagnifierRingColorHex,
            ToggleHighlightHotkey = ToggleHighlightHotkey.Clone(),
            ToggleSpotlightHotkey = ToggleSpotlightHotkey.Clone(),
            ToggleMagnifierHotkey = ToggleMagnifierHotkey.Clone(),
            TriggerPulseHotkey = TriggerPulseHotkey.Clone(),
            ToggleSingleWindowHotkey = ToggleSingleWindowHotkey.Clone(),
            CyclePresetHotkey = CyclePresetHotkey.Clone(),
            EscapeClosesFocusModes = EscapeClosesFocusModes,
            Theme = Theme,
            StartWithWindows = StartWithWindows,
            StartMinimizedToTray = StartMinimizedToTray,
            ActivePresetName = ActivePresetName,
            SavedProfiles = clonedProfiles
        };
    }
}
