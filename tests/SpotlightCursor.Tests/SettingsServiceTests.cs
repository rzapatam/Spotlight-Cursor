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
