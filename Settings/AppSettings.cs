using System;
using System.IO;
using System.Text.Json;

namespace BitSync.Settings;

public sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public bool AutoSwitchEnabled { get; set; } = true;
    public bool SwitchBitDepth { get; set; } = true;
    public bool ShowNotifications { get; set; } = true;
    public bool AllowBadgeClick { get; set; } = true;
    public bool EnableSampleRateFallback { get; set; } = true;

    /// <summary>
    /// Optional Core Audio device ID. When null/empty, BitSync switches whichever device is
    /// currently the Windows default playback device. When set, BitSync only switches when
    /// that device is active.
    /// </summary>
    public string? TargetDeviceId { get; set; }

    public bool RestoreFormatOnIdle { get; set; } = false;
    public int IdleSampleRate { get; set; } = 48000;
    public int IdleBitDepth { get; set; } = 24;

    public static string AppDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BitSync");

    public static string LegacyAppDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppleMusicAudioSwitcher");

    private static string SettingsFilePath => Path.Combine(AppDataDirectory, "settings.json");
    private static string LegacySettingsFilePath => Path.Combine(LegacyAppDataDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            MigrateLegacyFileIfNeeded(LegacySettingsFilePath, SettingsFilePath);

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
            Directory.CreateDirectory(AppDataDirectory);
            string json = JsonSerializer.Serialize(this, JsonOptions);
            WriteAllTextAtomic(SettingsFilePath, json);
        }
        catch
        {
            // Ignore write failures.
        }
    }

    public static void MigrateLegacyFileIfNeeded(string legacyPath, string newPath)
    {
        try
        {
            if (!File.Exists(newPath) && File.Exists(legacyPath))
            {
                string? dir = Path.GetDirectoryName(newPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.Copy(legacyPath, newPath, overwrite: false);
            }
        }
        catch
        {
            // Best-effort migration.
        }
    }

    public static void WriteAllTextAtomic(string targetPath, string content)
    {
        string tempPath = targetPath + ".tmp";
        File.WriteAllText(tempPath, content);
        File.Move(tempPath, targetPath, overwrite: true);
    }
}
