using System;
using System.IO;
using System.Text.Json;
using BitSync.Core;

namespace BitSync.Settings;

public sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public bool AutoSwitchEnabled { get; set; } = true;
    public bool SwitchBitDepth { get; set; } = true;
    public bool ShowNotifications { get; set; } = true;
    public bool AllowBadgeClick { get; set; } = true;
    public bool EnableSampleRateFallback { get; set; } = true;
    public bool DynamicTrayIcon { get; set; } = true;

    /// <summary>
    /// Optional upper sample-rate limit in Hz (0 = No Limit). Useful for optical/SPDIF DACs
    /// that accept 192 kHz in Windows without error but drop lock above 96 kHz.
    /// </summary>
    public int MaxSampleRate { get; set; } = 0;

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
                var loaded = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                loaded.Sanitize();
                return loaded;
            }
        }
        catch
        {
            // Fall back to defaults on corrupt or unreadable config.
        }

        return new AppSettings();
    }

    private void Sanitize()
    {
        if (MaxSampleRate != 0 && !FormatParser.IsValidSampleRate(MaxSampleRate))
        {
            MaxSampleRate = 0;
        }

        if (!FormatParser.IsValidSampleRate(IdleSampleRate))
        {
            IdleSampleRate = 48000;
        }

        if (IdleBitDepth is not (16 or 24 or 32))
        {
            IdleBitDepth = 24;
        }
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
