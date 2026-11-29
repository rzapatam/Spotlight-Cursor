using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SpotlightCursor.Models;

namespace SpotlightCursor.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string SettingsDirectory { get; }
    public string SettingsFilePath { get; }
    public string CursorFlagFilePath { get; }

    public SettingsService(string? baseDirectory = null)
    {
        SettingsDirectory = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SpotlightCursor");
        SettingsFilePath = Path.Combine(SettingsDirectory, "settings.json");
        CursorFlagFilePath = Path.Combine(SettingsDirectory, "cursor_modified.flag");
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsFilePath))
            {
                var defaults = new AppSettings();
                defaults.ValidateAndClamp();
                return defaults;
            }

            string json = File.ReadAllText(SettingsFilePath);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            loaded.ValidateAndClamp();
            return loaded;
        }
        catch
        {
            var fallback = new AppSettings();
            fallback.ValidateAndClamp();
            return fallback;
        }
    }

    public void Save(AppSettings settings)
    {
        settings.ValidateAndClamp();
        Directory.CreateDirectory(SettingsDirectory);
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        string tempPath = SettingsFilePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, SettingsFilePath, overwrite: true);
    }

    public void SetCursorModifiedFlag(bool modified)
    {
        try
        {
            if (modified)
            {
                Directory.CreateDirectory(SettingsDirectory);
                File.WriteAllText(CursorFlagFilePath, DateTime.UtcNow.ToString("O"));
            }
            else if (File.Exists(CursorFlagFilePath))
            {
                File.Delete(CursorFlagFilePath);
            }
        }
        catch
        {
            // Non-fatal: best-effort recovery flag.
        }
    }

    public bool HasCursorModifiedFlag() => File.Exists(CursorFlagFilePath);
}
