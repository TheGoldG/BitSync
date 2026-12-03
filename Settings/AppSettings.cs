using System;
using System.IO;
using System.Text.Json;

namespace AppleMusicAudioSwitcher.Settings;

public sealed class AppSettings
{
    public bool AutoSwitchEnabled { get; set; } = true;
    public bool SwitchBitDepth { get; set; } = true;
    public bool ShowNotifications { get; set; } = true;
    public bool AllowBadgeClick { get; set; } = true;

    private static string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppleMusicAudioSwitcher");

    private static string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch
        {
            // Fall back to defaults on corrupt or unreadable config.
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsFilePath, json);
        }
        catch
        {
            // Ignore write failures.
        }
    }
}
