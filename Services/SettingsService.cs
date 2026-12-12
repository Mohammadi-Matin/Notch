using System.IO;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using SLIDE.Models;

namespace SLIDE.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string FilePath { get; }

    public SettingsService()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SLIDE");
        Directory.CreateDirectory(dir);
        FilePath = Path.Combine(dir, "settings.json");
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                string text = File.ReadAllText(FilePath);
                var s = JsonSerializer.Deserialize<AppSettings>(text, Options);
                if (s != null)
                {
                    if (s.SchemaVersion < 3) { s.ExpandedWidth = 400; s.ExpandedHeight = 330; }   // roomier layout for Phase 3
                    s.SchemaVersion = 3;
                    s.Normalize();
                    return s;
                }
            }
        }
        catch { /* corrupt file: fall back to defaults */ }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        try
        {
            string tmp = FilePath + ".tmp";
            settings.SchemaVersion = 3;
            File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Options));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch { /* never crash the UI because of disk issues */ }
    }
}
