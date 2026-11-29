using System;
using System.Windows.Input;
using SpotlightCursor.Services;

namespace SpotlightCursor.Models;

public sealed class AppSettings
{
    // Maestro y apariencia principal
    public bool IsEnabled { get; set; } = true;
    public HighlightMode Mode { get; set; } = HighlightMode.Halo;
    public HighlightShape Shape { get; set; } = HighlightShape.Circle;
    public string PrimaryColorHex { get; set; } = "#FFD500";
    public string BorderColorHex { get; set; } = "#FFFFFF";
    public double Radius { get; set; } = 36;
    public double Opacity { get; set; } = 0.45;
    public double BorderThickness { get; set; } = 3.0;
    public bool ShowBorder { get; set; } = true;
    public bool ShowCrosshair { get; set; } = false;
    public double SpotlightBackdropOpacity { get; set; } = 0.62;

    // Llamados de atención (clics y pulso)
    public bool EnableClickRipples { get; set; } = true;
    public string LeftClickColorHex { get; set; } = "#FF4D4F";
    public string RightClickColorHex { get; set; } = "#2F80ED";
    public double ClickRippleMaxRadius { get; set; } = 54;
    public int ClickRippleDurationMs { get; set; } = 420;
    public bool EnableDoubleCtrlPulse { get; set; } = true;
    public string PulseColorHex { get; set; } = "#FF6D00";

    // Lupa circular
    public bool MagnifierEnabled { get; set; } = false;
    public double MagnifierZoom { get; set; } = 2.0;
    public int MagnifierDiameterPx { get; set; } = 240;
    public string MagnifierRingColorHex { get; set; } = "#00D4FF";

    // Modo Ventana Compartida (cursor del sistema ARGB)
    public bool SingleWindowCursorEnabled { get; set; } = false;
    public int SystemCursorSizePx { get; set; } = 64;
    public bool SyncSystemCursorWithAppearance { get; set; } = true;

    // Atajos globales
    public HotkeyBinding ToggleHighlightHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.H);
    public HotkeyBinding ToggleSpotlightHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.S);
    public HotkeyBinding ToggleMagnifierHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.Z);
    public HotkeyBinding TriggerPulseHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.P);
    public HotkeyBinding ToggleSingleWindowHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.W);
    public HotkeyBinding CyclePresetHotkey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.C);
    public bool EscapeClosesFocusModes { get; set; } = true;

    // Sistema y UI
    public AppThemeMode Theme { get; set; } = AppThemeMode.System;
    public bool StartWithWindows { get; set; } = false;
    public bool StartMinimizedToTray { get; set; } = false;
    public string ActivePresetName { get; set; } = "Presentación";

    public void ValidateAndClamp()
    {
        if (!Enum.IsDefined(Mode)) Mode = HighlightMode.Halo;
        if (!Enum.IsDefined(Shape)) Shape = HighlightShape.Circle;
        if (!Enum.IsDefined(Theme)) Theme = AppThemeMode.System;

        PrimaryColorHex = ColorHelper.NormalizeHex(PrimaryColorHex, "#FFD500");
        BorderColorHex = ColorHelper.NormalizeHex(BorderColorHex, "#FFFFFF");
        LeftClickColorHex = ColorHelper.NormalizeHex(LeftClickColorHex, "#FF4D4F");
        RightClickColorHex = ColorHelper.NormalizeHex(RightClickColorHex, "#2F80ED");
        PulseColorHex = ColorHelper.NormalizeHex(PulseColorHex, "#FF6D00");
        MagnifierRingColorHex = ColorHelper.NormalizeHex(MagnifierRingColorHex, "#00D4FF");

        Radius = Math.Clamp(Radius, 14, 180);
        Opacity = Math.Clamp(Opacity, 0.08, 0.95);
        BorderThickness = Math.Clamp(BorderThickness, 1.0, 12.0);
        SpotlightBackdropOpacity = Math.Clamp(SpotlightBackdropOpacity, 0.15, 0.90);

        ClickRippleMaxRadius = Math.Clamp(ClickRippleMaxRadius, 24, 140);
        ClickRippleDurationMs = Math.Clamp(ClickRippleDurationMs, 180, 1200);

        MagnifierZoom = Math.Clamp(Math.Round(MagnifierZoom, 1), 1.5, 4.0);
        MagnifierDiameterPx = Math.Clamp(MagnifierDiameterPx, 160, 400);

        SystemCursorSizePx = SystemCursorSizePx switch
        {
            <= 48 => 48,
            <= 64 => 64,
            <= 80 => 80,
            _ => 96
        };

        ToggleHighlightHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.H);
        ToggleSpotlightHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.S);
        ToggleMagnifierHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.Z);
        TriggerPulseHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.P);
        ToggleSingleWindowHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.W);
        CyclePresetHotkey ??= new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.C);

        if (string.IsNullOrWhiteSpace(ActivePresetName))
        {
            ActivePresetName = "Personalizado";
        }
    }

    public AppSettings Clone() => new()
    {
        IsEnabled = IsEnabled,
        Mode = Mode,
        Shape = Shape,
        PrimaryColorHex = PrimaryColorHex,
        BorderColorHex = BorderColorHex,
        Radius = Radius,
        Opacity = Opacity,
        BorderThickness = BorderThickness,
        ShowBorder = ShowBorder,
        ShowCrosshair = ShowCrosshair,
        SpotlightBackdropOpacity = SpotlightBackdropOpacity,
        EnableClickRipples = EnableClickRipples,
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
        SingleWindowCursorEnabled = SingleWindowCursorEnabled,
        SystemCursorSizePx = SystemCursorSizePx,
        SyncSystemCursorWithAppearance = SyncSystemCursorWithAppearance,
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
        ActivePresetName = ActivePresetName
    };
}
