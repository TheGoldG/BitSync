using System;
using Microsoft.Win32;

namespace BitSync.Settings;

public static class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValueName = "BitSync";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(AppValueName) is string value && !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// If Start with Windows is enabled and the user moved portable BitSync.exe to a new folder,
    /// automatically updates the Run registry entry to point to the current executable path.
    /// </summary>
    public static bool SyncExecutablePathIfEnabled(out string? message)
    {
        message = null;
        try
        {
            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath))
                return false;

            string expectedValue = $"\"{exePath}\"";

            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key?.GetValue(AppValueName) is not string existing || string.IsNullOrWhiteSpace(existing))
                return false;

            if (!string.Equals(existing.Trim(), expectedValue, StringComparison.OrdinalIgnoreCase))
            {
                key.SetValue(AppValueName, expectedValue);
                message = "Updated Start with Windows path to current executable location.";
                return true;
            }
        }
        catch
        {
            // Best-effort startup path sync.
        }

        return false;
    }

    public static bool SetEnabled(bool enable, out string message)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

            if (key is null)
            {
                message = "Could not open Windows startup registry key.";
                return false;
            }

            if (enable)
            {
                string? exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    message = "Could not determine executable path for startup registration.";
                    return false;
                }

                key.SetValue(AppValueName, $"\"{exePath}\"");
                message = "Start with Windows enabled.";
                return true;
            }
            else
            {
                key.DeleteValue(AppValueName, throwOnMissingValue: false);
                message = "Start with Windows disabled.";
                return true;
            }
        }
        catch (Exception ex)
        {
            message = $"Failed to update Start with Windows: {ex.Message}";
            return false;
        }
    }
}
