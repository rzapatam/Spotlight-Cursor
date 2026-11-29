using System;
using SpotlightCursor.Services;

namespace SpotlightCursor.Models;

public sealed class VisualProfile
{
    public string Name { get; set; } = "Presentación";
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
    public bool EnableClickRipples { get; set; } = true;
    public bool SingleWindowCursorEnabled { get; set; } = false;
    public int SystemCursorSizePx { get; set; } = 64;
    public bool SyncSystemCursorWithAppearance { get; set; } = true;

    public static VisualProfile CaptureFrom(string name, AppSettings settings)
    {
        var profile = new VisualProfile
        {
            Name = name,
            IsEnabled = settings.IsEnabled,
            Mode = settings.Mode,
            Shape = settings.Shape,
            PrimaryColorHex = settings.PrimaryColorHex,
            BorderColorHex = settings.BorderColorHex,
            Radius = settings.Radius,
            Opacity = settings.Opacity,
            BorderThickness = settings.BorderThickness,
            ShowBorder = settings.ShowBorder,
            ShowCrosshair = settings.ShowCrosshair,
            SpotlightBackdropOpacity = settings.SpotlightBackdropOpacity,
            EnableClickRipples = settings.EnableClickRipples,
            SingleWindowCursorEnabled = settings.SingleWindowCursorEnabled,
            SystemCursorSizePx = settings.SystemCursorSizePx,
            SyncSystemCursorWithAppearance = settings.SyncSystemCursorWithAppearance
        };
        profile.ValidateAndClamp();
        return profile;
    }

    public void ApplyTo(AppSettings settings)
    {
        ValidateAndClamp();
        settings.IsEnabled = IsEnabled;
        settings.Mode = Mode;
        settings.Shape = Shape;
        settings.PrimaryColorHex = PrimaryColorHex;
        settings.BorderColorHex = BorderColorHex;
        settings.Radius = Radius;
        settings.Opacity = Opacity;
        settings.BorderThickness = BorderThickness;
        settings.ShowBorder = ShowBorder;
        settings.ShowCrosshair = ShowCrosshair;
        settings.SpotlightBackdropOpacity = SpotlightBackdropOpacity;
        settings.EnableClickRipples = EnableClickRipples;
        settings.SingleWindowCursorEnabled = SingleWindowCursorEnabled;
        settings.SystemCursorSizePx = SystemCursorSizePx;
        settings.SyncSystemCursorWithAppearance = SyncSystemCursorWithAppearance;
    }

    public void ValidateAndClamp()
    {
        if (string.IsNullOrWhiteSpace(Name)) Name = "Presentación";
        if (!Enum.IsDefined(Mode)) Mode = HighlightMode.Halo;
        if (!Enum.IsDefined(Shape)) Shape = HighlightShape.Circle;

        PrimaryColorHex = ColorHelper.NormalizeHex(PrimaryColorHex, "#FFD500");
        BorderColorHex = ColorHelper.NormalizeHex(BorderColorHex, "#FFFFFF");

        Radius = Math.Clamp(Radius, 14, 180);
        Opacity = Math.Clamp(Opacity, 0.08, 0.95);
        BorderThickness = Math.Clamp(BorderThickness, 1.0, 12.0);
        SpotlightBackdropOpacity = Math.Clamp(SpotlightBackdropOpacity, 0.15, 0.90);

        SystemCursorSizePx = SystemCursorSizePx switch
        {
            <= 48 => 48,
            <= 64 => 64,
            <= 80 => 80,
            _ => 96
        };
    }

    public VisualProfile Clone() => new()
    {
        Name = Name,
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
        SingleWindowCursorEnabled = SingleWindowCursorEnabled,
        SystemCursorSizePx = SystemCursorSizePx,
        SyncSystemCursorWithAppearance = SyncSystemCursorWithAppearance
    };
}
