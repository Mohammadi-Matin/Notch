using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SLIDE.Services;

/// <summary>Tiny JSON-file helper for everything stored under %APPDATA%\SLIDE.</summary>
public static class Persistence
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Dir
    {
        get
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SLIDE");
            Directory.CreateDirectory(d);
            return d;
        }
    }

    public static T Load<T>(string file, Func<T> fallback)
    {
        try
        {
            string p = Path.Combine(Dir, file);
            if (File.Exists(p))
            {
                var v = JsonSerializer.Deserialize<T>(File.ReadAllText(p), Options);
                if (v != null) return v;
            }
        }
        catch { /* corrupt file -> fallback */ }
        return fallback();
    }

    public static void Save<T>(string file, T value)
    {
        try
        {
            string p = Path.Combine(Dir, file);
            string tmp = p + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
            File.Move(tmp, p, overwrite: true);
        }
        catch { /* never crash the UI because of disk issues */ }
    }
}
