using System.IO;
using System.Windows.Input;
using SpotlightCursor.Models;
using SpotlightCursor.Services;
using Xunit;

namespace SpotlightCursor.Tests;

public class SettingsServiceTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsAndClampsOutOfRangeValues()
    {
        using var temp = new TempDirectoryScope();
        var svc = new SettingsService(temp.Path);
        var s = new AppSettings
        {
            Radius = 999,
            Opacity = -5,
            MagnifierZoom = 12.0,
            MagnifierDiameterPx = 50,
            SystemCursorSizePx = 70,
            PrimaryColorHex = "not-a-hex"
        };

        svc.Save(s);
        AppSettings loaded = svc.Load();

        Assert.Equal(180, loaded.Radius);
        Assert.Equal(0.08, loaded.Opacity);
        Assert.Equal(4.0, loaded.MagnifierZoom);
        Assert.Equal(160, loaded.MagnifierDiameterPx);
        Assert.Equal(80, loaded.SystemCursorSizePx);
        Assert.Equal("#FFD500", loaded.PrimaryColorHex);
    }

    [Fact]
    public void ChangingModeDirectly_PreservesColorRadiusShapeAndOpacity()
    {
        using var temp = new TempDirectoryScope("SpotlightCursorModeTests_");
        var svc = new SettingsService(temp.Path);
        var s = svc.Load();
        s.PrimaryColorHex = "#A855F7";
        s.Radius = 62;
        s.Shape = HighlightShape.Square;
        s.Opacity = 0.68;
        s.Mode = HighlightMode.Spotlight;
        PresetFactory.SaveCurrentIntoActiveProfile(s);
        svc.Save(s);

        AppSettings loaded = svc.Load();
        loaded.Mode = HighlightMode.Halo;
        PresetFactory.SaveCurrentIntoActiveProfile(loaded);
        svc.Save(loaded);

        AppSettings finalLoaded = svc.Load();
        Assert.Equal(HighlightMode.Halo, finalLoaded.Mode);
        Assert.Equal("#A855F7", finalLoaded.PrimaryColorHex);
        Assert.Equal(62, finalLoaded.Radius);
        Assert.Equal(HighlightShape.Square, finalLoaded.Shape);
        Assert.Equal(0.68, finalLoaded.Opacity);
    }

    [Fact]
    public void Load_RecoversGracefullyFromCorruptJsonAndCreatesBackup()
    {
        using var temp = new TempDirectoryScope();
        var svc = new SettingsService(temp.Path);
        File.WriteAllText(svc.SettingsFilePath, "{ corrupt json !!!");

        AppSettings loaded = svc.Load();
        Assert.NotNull(loaded);
        Assert.Equal("#FFD500", loaded.PrimaryColorHex);
        Assert.True(File.Exists(svc.SettingsFilePath + ".corrupt.bak"));
    }

    [Fact]
    public void CursorModifiedFlag_SetsAndClearsCleanly()
    {
        using var temp = new TempDirectoryScope();
        var svc = new SettingsService(temp.Path);

        Assert.False(svc.HasCursorModifiedFlag());
        svc.SetCursorModifiedFlag(true);
        Assert.True(svc.HasCursorModifiedFlag());
        svc.SetCursorModifiedFlag(false);
        Assert.False(svc.HasCursorModifiedFlag());
    }

    [Fact]
    public void AppSettingsClone_DeepCopiesVisualProfileProfilesAndHotkeys()
    {
        var original = new AppSettings();
        original.ValidateAndClamp();

        AppSettings clone = original.Clone();
        clone.Radius = 120;
        clone.PrimaryColorHex = "#112233";
        clone.SavedProfiles[PresetFactory.PresetNames.Presentation].Radius = 99;
        clone.ToggleHighlightHotkey.Key = Key.F9;

        Assert.NotEqual(clone.Radius, original.Radius);
        Assert.NotEqual(clone.PrimaryColorHex, original.PrimaryColorHex);
        Assert.NotEqual(99, original.SavedProfiles[PresetFactory.PresetNames.Presentation].Radius);
        Assert.NotEqual(Key.F9, original.ToggleHighlightHotkey.Key);
    }
}
