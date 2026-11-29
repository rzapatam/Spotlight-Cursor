using System;
using System.IO;
using SpotlightCursor.Models;
using SpotlightCursor.Services;
using Xunit;

namespace SpotlightCursor.Tests;

public class SettingsServiceTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsAndClampsOutOfRangeValues()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "SpotlightCursorTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var svc = new SettingsService(tempDir);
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
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void ChangingModeDirectly_PreservesColorRadiusShapeAndOpacity()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "SpotlightCursorModeTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var svc = new SettingsService(tempDir);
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
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Load_RecoversGracefullyFromCorruptJson()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "SpotlightCursorTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            var svc = new SettingsService(tempDir);
            File.WriteAllText(svc.SettingsFilePath, "{ corrupt json !!!");

            AppSettings loaded = svc.Load();
            Assert.NotNull(loaded);
            Assert.Equal("#FFD500", loaded.PrimaryColorHex);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
