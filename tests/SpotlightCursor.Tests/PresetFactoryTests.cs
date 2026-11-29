using SpotlightCursor.Models;
using Xunit;

namespace SpotlightCursor.Tests;

public class PresetFactoryTests
{
    [Fact]
    public void AllPresets_ApplyCleanlyAndRemainWithinValidBounds()
    {
        var settings = new AppSettings();
        foreach (var preset in PresetFactory.Presets)
        {
            PresetFactory.ApplyPreset(settings, preset.Name);
            Assert.Equal(preset.Name, settings.ActivePresetName);
            Assert.InRange(settings.Radius, 14, 180);
            Assert.InRange(settings.Opacity, 0.08, 0.95);
        }
    }

    [Fact]
    public void CycleNext_AdvancesAcrossAllPresets()
    {
        var settings = new AppSettings();
        string first = PresetFactory.Presets[0].Name;
        PresetFactory.ApplyPreset(settings, first);

        string second = PresetFactory.CycleNext(settings);
        Assert.NotEqual(first, second);
        Assert.Equal(second, settings.ActivePresetName);
    }

    [Fact]
    public void SingleWindowPreset_DisablesOverlayToAvoidDoubleHalo()
    {
        var settings = new AppSettings { IsEnabled = true, SingleWindowCursorEnabled = false };
        PresetFactory.ApplyPreset(settings, "Ventana Compartida");

        Assert.False(settings.IsEnabled);
        Assert.True(settings.SingleWindowCursorEnabled);
    }
}
