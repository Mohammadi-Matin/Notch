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
                    if (!text.Contains("SchemaVersion"))      // Phase 1 file: adopt the roomier Phase 2 size
                    {
                        s.ExpandedWidth = 380; s.ExpandedHeight = 280;
                    }
                    s.SchemaVersion = 2;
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
            File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Options));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch { /* never crash the UI because of disk issues */ }
    }
}
