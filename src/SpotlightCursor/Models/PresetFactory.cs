using System;
using System.Collections.Generic;

namespace SpotlightCursor.Models;

public sealed record PresetDefinition(
    string Name,
    string Description,
    Action<AppSettings> ApplyVisuals);

public static class PresetFactory
{
    public static class PresetNames
    {
        public const string Presentation = "Presentación";
        public const string ExcelRing = "Anillo Excel / Código";
        public const string DarkSpotlight = "Spotlight Oscuro";
        public const string Laser = "Láser";
        public const string SharedWindow = "Ventana Compartida";
    }

    public static IReadOnlyList<PresetDefinition> Presets { get; } = new[]
    {
        new PresetDefinition(
            PresetNames.Presentation,
            "Halo amarillo cálido de alta visibilidad con ondas de clic",
            s =>
            {
                s.IsEnabled = true;
                s.Mode = HighlightMode.Halo;
                s.Shape = HighlightShape.Circle;
                s.PrimaryColorHex = "#FFD500";
                s.BorderColorHex = "#FFFFFF";
                s.Radius = 36;
                s.Opacity = 0.45;
                s.BorderThickness = 3.0;
                s.ShowBorder = true;
                s.ShowCrosshair = false;
                s.EnableClickRipples = true;
                s.SingleWindowCursorEnabled = false;
            }),
        new PresetDefinition(
            PresetNames.ExcelRing,
            "Contorno limpio sin relleno para leer celdas o código debajo",
            s =>
            {
                s.IsEnabled = true;
                s.Mode = HighlightMode.Ring;
                s.Shape = HighlightShape.RoundedRectangle;
                s.PrimaryColorHex = "#00D4FF";
                s.BorderColorHex = "#00D4FF";
                s.Radius = 34;
                s.Opacity = 0.90;
                s.BorderThickness = 3.5;
                s.ShowBorder = true;
                s.ShowCrosshair = true;
                s.EnableClickRipples = true;
                s.SingleWindowCursorEnabled = false;
            }),
        new PresetDefinition(
            PresetNames.DarkSpotlight,
            "Oscurece el resto de la pantalla dejando un foco iluminado",
            s =>
            {
                s.IsEnabled = true;
                s.Mode = HighlightMode.Spotlight;
                s.Shape = HighlightShape.Circle;
                s.PrimaryColorHex = "#FFFFFF";
                s.BorderColorHex = "#FFD500";
                s.Radius = 90;
                s.Opacity = 0.75;
                s.BorderThickness = 3.0;
                s.ShowBorder = true;
                s.ShowCrosshair = false;
                s.SpotlightBackdropOpacity = 0.65;
                s.SingleWindowCursorEnabled = false;
            }),
        new PresetDefinition(
            PresetNames.Laser,
            "Punto central rojo intenso con halo suave estilo puntero láser",
            s =>
            {
                s.IsEnabled = true;
                s.Mode = HighlightMode.Laser;
                s.Shape = HighlightShape.Circle;
                s.PrimaryColorHex = "#FF2E4C";
                s.BorderColorHex = "#FFFFFF";
                s.Radius = 26;
                s.Opacity = 0.85;
                s.BorderThickness = 2.0;
                s.ShowBorder = false;
                s.ShowCrosshair = false;
                s.SingleWindowCursorEnabled = false;
            }),
        new PresetDefinition(
            PresetNames.SharedWindow,
            "Cursor del sistema con halo integrado para compartir una sola ventana",
            s =>
            {
                s.IsEnabled = false;
                s.Mode = HighlightMode.Halo;
                s.Shape = HighlightShape.Circle;
                s.PrimaryColorHex = "#FFD500";
                s.Radius = 32;
                s.Opacity = 0.55;
                s.SingleWindowCursorEnabled = true;
                s.SystemCursorSizePx = 64;
                s.SyncSystemCursorWithAppearance = true;
            })
    };

    public static void EnsureDefaultProfiles(AppSettings settings)
    {
        foreach (var preset in Presets)
        {
            if (!settings.SavedProfiles.ContainsKey(preset.Name))
            {
                settings.SavedProfiles[preset.Name] = CreateDefaultProfile(preset);
            }
        }
    }

    public static void SaveCurrentIntoActiveProfile(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.ActivePresetName)) return;
        settings.SavedProfiles[settings.ActivePresetName] = VisualProfile.CaptureFrom(settings.ActivePresetName, settings);
    }

    public static void SwitchProfile(AppSettings settings, string targetProfileName)
    {
        EnsureDefaultProfiles(settings);

        if (!settings.SavedProfiles.TryGetValue(targetProfileName, out var targetProfile))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(settings.ActivePresetName) &&
            !string.Equals(settings.ActivePresetName, targetProfile.Name, StringComparison.OrdinalIgnoreCase))
        {
            SaveCurrentIntoActiveProfile(settings);
        }

        targetProfile.ApplyTo(settings);
        settings.ActivePresetName = targetProfile.Name;
        if (settings.Mode != HighlightMode.Spotlight)
        {
            settings.LastNonSpotlightMode = settings.Mode;
        }
    }

    public static void ResetAllProfilesToDefaults(AppSettings settings)
    {
        settings.SavedProfiles.Clear();
        EnsureDefaultProfiles(settings);
        if (settings.SavedProfiles.TryGetValue(PresetNames.Presentation, out var def))
        {
            def.ApplyTo(settings);
            settings.ActivePresetName = def.Name;
        }
        settings.LastNonSpotlightMode = HighlightMode.Halo;
    }

    public static string CycleNext(AppSettings settings)
    {
        int currentIndex = -1;
        for (int i = 0; i < Presets.Count; i++)
        {
            if (string.Equals(Presets[i].Name, settings.ActivePresetName, StringComparison.OrdinalIgnoreCase))
            {
                currentIndex = i;
                break;
            }
        }

        int nextIndex = (currentIndex + 1) % Presets.Count;
        string nextName = Presets[nextIndex].Name;
        SwitchProfile(settings, nextName);
        return nextName;
    }

    private static VisualProfile CreateDefaultProfile(PresetDefinition preset)
    {
        var temp = new AppSettings();
        preset.ApplyVisuals(temp);
        return VisualProfile.CaptureFrom(preset.Name, temp);
    }
}
