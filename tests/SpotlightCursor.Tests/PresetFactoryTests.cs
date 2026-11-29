using System;
using System.IO;
using SpotlightCursor.Models;
using SpotlightCursor.Services;
using Xunit;

namespace SpotlightCursor.Tests;

public class PresetFactoryTests
{
    [Fact]
    public void AllPresets_SwitchCleanlyAndRemainWithinValidBounds()
    {
        var settings = new AppSettings();
        settings.ValidateAndClamp();

        foreach (var preset in PresetFactory.Presets)
        {
            PresetFactory.SwitchProfile(settings, preset.Name);
            Assert.Equal(preset.Name, settings.ActivePresetName);
            Assert.InRange(settings.Radius, 14, 180);
            Assert.InRange(settings.Opacity, 0.08, 0.95);
        }
    }

    [Fact]
    public void CycleNext_AdvancesAcrossAllPresets()
    {
        var settings = new AppSettings();
        settings.ValidateAndClamp();
        string first = PresetFactory.Presets[0].Name;
        PresetFactory.SwitchProfile(settings, first);

        string second = PresetFactory.CycleNext(settings);
        Assert.NotEqual(first, second);
        Assert.Equal(second, settings.ActivePresetName);
    }

    [Fact]
    public void SingleWindowPreset_DisablesOverlayToAvoidDoubleHalo()
    {
        var settings = new AppSettings { IsEnabled = true, SingleWindowCursorEnabled = false };
        settings.ValidateAndClamp();
        PresetFactory.SwitchProfile(settings, "Ventana Compartida");

        Assert.False(settings.IsEnabled);
        Assert.True(settings.SingleWindowCursorEnabled);
    }

    [Fact]
    public void SwitchProfile_PreservesUserCustomizationsPerProfileAcrossSaveAndLoad()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "SpotlightCursorProfileTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var svc = new SettingsService(tempDir);
            var settings = svc.Load();

            // Customize "Presentación"
            PresetFactory.SwitchProfile(settings, "Presentación");
            settings.PrimaryColorHex = "#22C55E";
            settings.Radius = 72;
            settings.Shape = HighlightShape.RoundedRectangle;
            settings.Opacity = 0.77;
            PresetFactory.SaveCurrentIntoActiveProfile(settings);

            // Switch to "Spotlight Oscuro" and customize it independently
            PresetFactory.SwitchProfile(settings, "Spotlight Oscuro");
            Assert.Equal(HighlightMode.Spotlight, settings.Mode);
            settings.SpotlightBackdropOpacity = 0.82;
            settings.Radius = 135;
            settings.BorderColorHex = "#00D4FF";
            PresetFactory.SaveCurrentIntoActiveProfile(settings);

            svc.Save(settings);
            AppSettings reloaded = svc.Load();

            // Switch back to "Presentación" -> customizations must still be there!
            PresetFactory.SwitchProfile(reloaded, "Presentación");
            Assert.Equal("#22C55E", reloaded.PrimaryColorHex);
            Assert.Equal(72, reloaded.Radius);
            Assert.Equal(HighlightShape.RoundedRectangle, reloaded.Shape);
            Assert.Equal(0.77, reloaded.Opacity);

            // Switch back to "Spotlight Oscuro" -> its customizations must also be intact!
            PresetFactory.SwitchProfile(reloaded, "Spotlight Oscuro");
            Assert.Equal(0.82, reloaded.SpotlightBackdropOpacity);
            Assert.Equal(135, reloaded.Radius);
            Assert.Equal("#00D4FF", reloaded.BorderColorHex);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void ResetAllProfilesToDefaults_RestoresFactoryValues()
    {
        var settings = new AppSettings();
        settings.ValidateAndClamp();

        PresetFactory.SwitchProfile(settings, "Presentación");
        settings.PrimaryColorHex = "#123456";
        settings.Radius = 111;
        PresetFactory.SaveCurrentIntoActiveProfile(settings);

        PresetFactory.ResetAllProfilesToDefaults(settings);

        Assert.Equal("Presentación", settings.ActivePresetName);
        Assert.Equal("#FFD500", settings.PrimaryColorHex);
        Assert.Equal(36, settings.Radius);
    }
}
