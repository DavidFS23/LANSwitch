using System.Text.Json;
using System.Text.Json.Serialization;

namespace LANSwitch.Config;

public enum ThemeMode
{
    System = 0,
    Dark = 1,
    Light = 2
}

public sealed class AppConfig
{
    public string? PairAGuid { get; set; }
    public string? PairBGuid { get; set; }
    public ThemeMode Theme { get; set; } = ThemeMode.System;
    /// <summary>
    /// Null or "auto" follows the Windows UI language; otherwise a 2-letter code like "es" or "en".
    /// </summary>
    public string? Language { get; set; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ConfigDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LANSwitch");

    public static string ConfigPath => Path.Combine(ConfigDirectory, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            }
        }
        catch
        {
            // Fall back to defaults if the config file is unreadable or malformed.
        }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            string json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(ConfigPath, json);
        }
        catch
        {
            // Avoid crashing the tray utility if storage is temporarily unavailable.
        }
    }
}
