using System.IO;
using System.Text.Json;

namespace ReynoldsVinPhoneLookup.App.Services;

/// <summary>Small persisted preferences: last spreadsheet used, so the user doesn't have to re-browse every launch.</summary>
public sealed class AppSettings
{
    public string? LastSpreadsheetPath { get; set; }

    public static AppSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new AppSettings();
        }

        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
