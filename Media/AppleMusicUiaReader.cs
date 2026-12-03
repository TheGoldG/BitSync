using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace AppleMusicAudioSwitcher.Media;

public sealed record DetectedAudioFormat(int BitDepth, int SampleRate, string Source, bool IsExact);

public sealed partial class AppleMusicUiaReader
{
    private readonly ConcurrentDictionary<string, DetectedAudioFormat> _trackCache = new();
    private readonly object _cacheFileLock = new();

    private static string CacheFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "AppleMusicAudioSwitcher",
        "track-cache.json");

    public AppleMusicUiaReader()
    {
        LoadCacheFromDisk();
    }

    [GeneratedRegex(@"(\d{2})\s*-?\s*bit\s*[/,\s@|-]+\s*(\d{2,3}(?:\.\d+)?)\s*kHz", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex FormatRegex();

    [GeneratedRegex(@"(\d{2,3}(?:\.\d+)?)\s*kHz", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SampleRateOnlyRegex();

    public bool TryGetCachedFormat(TrackInfo track, out DetectedAudioFormat? format)
    {
        return _trackCache.TryGetValue(track.CacheKey, out format);
    }

    public void CacheFormat(TrackInfo track, DetectedAudioFormat format)
    {
        if (format.IsExact)
        {
            _trackCache[track.CacheKey] = format;
            SaveCacheToDisk();
        }
    }

    private void LoadCacheFromDisk()
    {
        try
        {
            if (!File.Exists(CacheFilePath))
                return;

            string json = File.ReadAllText(CacheFilePath);
            var entries = JsonSerializer.Deserialize<Dictionary<string, CachedFormatEntry>>(json);
            if (entries is null)
                return;

            foreach (var (key, value) in entries)
            {
                if (IsValidAudioFormat(value.BitDepth, value.SampleRate))
                {
                    _trackCache[key] = new DetectedAudioFormat(value.BitDepth, value.SampleRate, "Disk Cache", true);
                }
            }
        }
        catch
        {
            // Ignore corrupt or unreadable cache file.
        }
    }

    private void SaveCacheToDisk()
    {
        lock (_cacheFileLock)
        {
            try
            {
                string? dir = Path.GetDirectoryName(CacheFilePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                var snapshot = new Dictionary<string, CachedFormatEntry>(_trackCache.Count);
                foreach (var (key, val) in _trackCache)
                {
                    snapshot[key] = new CachedFormatEntry(val.BitDepth, val.SampleRate);
                }

                string json = JsonSerializer.Serialize(snapshot);
                File.WriteAllText(CacheFilePath, json);
            }
            catch
            {
                // Ignore disk write failures.
            }
        }
    }

    private sealed record CachedFormatEntry(int BitDepth, int SampleRate);

    public async Task<DetectedAudioFormat?> DetectFormatAsync(
        TrackInfo track,
        bool allowBadgeClick,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        if (_trackCache.TryGetValue(track.CacheKey, out var cached))
        {
            return cached with { Source = $"{cached.Source} (cached)" };
        }

        // UI Automation calls should run on an MTA/background thread, not blocking the WinForms UI thread.
        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            AutomationElement? root = FindAppleMusicWindow();
            if (root is null)
            {
                log?.Invoke("Apple Music window not found for UI Automation.");
                return null;
            }

            // Pass 1: Non-intrusive scan of visible names and tooltips/HelpText.
            var found = ScanTreeForFormat(root, out AutomationElement? losslessButton);
            if (found is not null)
            {
                CacheFormat(track, found);
                return found;
            }

            // Pass 2 (optional): Briefly invoke the Lossless badge to read its flyout, then dismiss it.
            if (allowBadgeClick && losslessButton is not null)
            {
                try
                {
                    if (losslessButton.TryGetCurrentPattern(InvokePattern.Pattern, out object patternObj) &&
                        patternObj is InvokePattern invokePattern)
                    {
                        invokePattern.Invoke();
                        Thread.Sleep(220);

                        var flyoutFound = ScanTreeForFormat(root, out _);

                        // Dismiss flyout by invoking again (or pressing Escape if needed).
                        try { invokePattern.Invoke(); } catch { /* ignore */ }

                        if (flyoutFound is not null)
                        {
                            var result = flyoutFound with { Source = "UIA Lossless Flyout" };
                            CacheFormat(track, result);
                            return result;
                        }
                    }
                }
                catch (Exception ex)
                {
                    log?.Invoke($"Lossless badge inspect failed: {ex.Message}");
                }
            }

            return null;
        }, cancellationToken);
    }

    private static AutomationElement? FindAppleMusicWindow()
    {
        var processes = Process.GetProcessesByName("AppleMusic");
        foreach (var proc in processes)
        {
            try
            {
                if (proc.MainWindowHandle != IntPtr.Zero)
                {
                    return AutomationElement.FromHandle(proc.MainWindowHandle);
                }

                var cond = new PropertyCondition(AutomationElement.ProcessIdProperty, proc.Id);
                var win = AutomationElement.RootElement.FindFirst(TreeScope.Children, cond);
                if (win is not null)
                    return win;
            }
            catch
            {
                // Process may have exited or be elevated.
            }
        }
        return null;
    }

    private static DetectedAudioFormat? ScanTreeForFormat(AutomationElement root, out AutomationElement? losslessButton)
    {
        losslessButton = null;

        try
        {
            var condition = new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Custom));

            var elements = root.FindAll(TreeScope.Descendants, condition);
            foreach (AutomationElement el in elements)
            {
                string? name = null;
                string? helpText = null;

                try
                {
                    name = el.Current.Name;
                    helpText = el.Current.HelpText;
                }
                catch
                {
                    continue;
                }

                if (TryParseFormatText(name, out var parsedFromName))
                    return parsedFromName with { Source = "UIA Name" };

                if (TryParseFormatText(helpText, out var parsedFromHelp))
                    return parsedFromHelp with { Source = "UIA Tooltip" };

                if (losslessButton is null &&
                    !string.IsNullOrWhiteSpace(name) &&
                    (name.Contains("Lossless", StringComparison.OrdinalIgnoreCase) ||
                     name.Contains("Hi-Res", StringComparison.OrdinalIgnoreCase)) &&
                    el.Current.ControlType == ControlType.Button)
                {
                    losslessButton = el;
                }
            }
        }
        catch
        {
            // UI tree can mutate mid-traversal when tracks change.
        }

        return null;
    }

    public static bool TryParseFormatText(string? text, out DetectedAudioFormat format)
    {
        format = default!;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var match = FormatRegex().Match(text);
        if (match.Success &&
            int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bitDepth) &&
            double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double kHz))
        {
            int sampleRate = (int)Math.Round(kHz * 1000.0);
            if (IsValidAudioFormat(bitDepth, sampleRate))
            {
                format = new DetectedAudioFormat(bitDepth, sampleRate, "UIA", true);
                return true;
            }
        }

        var srMatch = SampleRateOnlyRegex().Match(text);
        if (srMatch.Success &&
            double.TryParse(srMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double kHzOnly))
        {
            int sampleRate = (int)Math.Round(kHzOnly * 1000.0);
            if (IsValidSampleRate(sampleRate))
            {
                format = new DetectedAudioFormat(24, sampleRate, "UIA (kHz only)", true);
                return true;
            }
        }

        return false;
    }

    private static bool IsValidAudioFormat(int bitDepth, int sampleRate) =>
        bitDepth is 16 or 24 or 32 && IsValidSampleRate(sampleRate);

    private static bool IsValidSampleRate(int sampleRate) =>
        sampleRate is 44100 or 48000 or 88200 or 96000 or 176400 or 192000 or 352800 or 384000;
}
