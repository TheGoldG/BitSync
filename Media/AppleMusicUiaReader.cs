using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BitSync.Core;
using BitSync.Settings;
using UIA = Interop.UIAutomationClient;

namespace BitSync.Media;

public sealed class AppleMusicUiaReader
{
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;
    private const int VK_ESCAPE = 0x1B;
    private const int TransportBarHeightPx = 150;

    private readonly ConcurrentDictionary<string, DetectedAudioFormat> _trackCache = new();
    private readonly object _cacheFileLock = new();

    private static string CacheFilePath => Path.Combine(AppSettings.AppDataDirectory, "track-cache.json");
    private static string LegacyCacheFilePath => Path.Combine(AppSettings.LegacyAppDataDirectory, "track-cache.json");

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    public int CachedCount => _trackCache.Count;

    public AppleMusicUiaReader()
    {
        LoadCacheFromDisk();
    }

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

    public bool RemoveFromCache(TrackInfo track)
    {
        bool removed = _trackCache.TryRemove(track.CacheKey, out _);
        if (removed)
            SaveCacheToDisk();
        return removed;
    }

    public int ClearCache()
    {
        int count = _trackCache.Count;
        _trackCache.Clear();
        SaveCacheToDisk();
        return count;
    }

    private void LoadCacheFromDisk()
    {
        try
        {
            AppSettings.MigrateLegacyFileIfNeeded(LegacyCacheFilePath, CacheFilePath);

            if (!File.Exists(CacheFilePath))
                return;

            string json = File.ReadAllText(CacheFilePath);
            var entries = JsonSerializer.Deserialize<Dictionary<string, CachedFormatEntry>>(json);
            if (entries is null)
                return;

            foreach (var (key, value) in entries)
            {
                if (FormatParser.IsValidAudioFormat(value.BitDepth, value.SampleRate))
                {
                    var kind = value.SampleRate > 48000 ? AudioStreamKind.HiResLossless : AudioStreamKind.Lossless;
                    _trackCache[key] = new DetectedAudioFormat(value.BitDepth, value.SampleRate, "Disk Cache", true, kind);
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
                Directory.CreateDirectory(AppSettings.AppDataDirectory);

                var snapshot = new Dictionary<string, CachedFormatEntry>(_trackCache.Count);
                foreach (var (key, val) in _trackCache)
                {
                    snapshot[key] = new CachedFormatEntry(val.BitDepth, val.SampleRate);
                }

                string json = JsonSerializer.Serialize(snapshot);
                AppSettings.WriteAllTextAtomic(CacheFilePath, json);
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
        bool bypassCache = false,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        if (!bypassCache && _trackCache.TryGetValue(track.CacheKey, out var cached))
        {
            return cached with { Source = $"{cached.Source} (cached)" };
        }

        // UI Automation COM calls run on an MTA background thread so they never block WinForms UI.
        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            UIA.IUIAutomation automation;
            try
            {
                automation = new UIA.CUIAutomation();
            }
            catch (Exception ex)
            {
                log?.Invoke($"Failed to initialize UI Automation: {ex.Message}");
                return null;
            }

            var (root, windowHandle) = FindAppleMusicWindow(automation);
            if (root is null)
            {
                log?.Invoke("Apple Music window not found for UI Automation.");
                return null;
            }

            // Pass 1: Non-intrusive cached scan scoped to the Now Playing / transport bar first.
            var found = ScanTreeForFormat(
                automation,
                root,
                restrictToTransportBar: true,
                out UIA.IUIAutomationElement? losslessButton,
                out DetectedAudioFormat? nonLosslessBadge);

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
                    if (losslessButton.GetCurrentPattern(UIA.UIA_PatternIds.UIA_InvokePatternId) is UIA.IUIAutomationInvokePattern invokePattern)
                    {
                        invokePattern.Invoke();
                        Thread.Sleep(240);

                        // Flyouts render in a popup layer, so scan the full window tree while it is open.
                        var flyoutFound = ScanTreeForFormat(
                            automation,
                            root,
                            restrictToTransportBar: false,
                            out _,
                            out _);

                        DismissFlyout(invokePattern, windowHandle);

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

            // If no Lossless badge was present, report Dolby Atmos / AAC if detected in the transport bar.
            if (nonLosslessBadge is not null)
            {
                return nonLosslessBadge;
            }

            return null;
        }, cancellationToken);
    }

    private static void DismissFlyout(UIA.IUIAutomationInvokePattern invokePattern, IntPtr windowHandle)
    {
        try
        {
            invokePattern.Invoke();
        }
        catch
        {
            // Fallback: send Escape directly to the Apple Music window without stealing focus.
            if (windowHandle != IntPtr.Zero)
            {
                PostMessage(windowHandle, WM_KEYDOWN, (IntPtr)VK_ESCAPE, IntPtr.Zero);
                PostMessage(windowHandle, WM_KEYUP, (IntPtr)VK_ESCAPE, IntPtr.Zero);
            }
        }
    }

    private static (UIA.IUIAutomationElement? Element, IntPtr Handle) FindAppleMusicWindow(UIA.IUIAutomation automation)
    {
        var processes = Process.GetProcessesByName("AppleMusic");
        try
        {
            foreach (var proc in processes)
            {
                try
                {
                    IntPtr hwnd = proc.MainWindowHandle;
                    if (hwnd != IntPtr.Zero)
                    {
                        var el = automation.ElementFromHandle(hwnd);
                        if (el is not null)
                            return (el, hwnd);
                    }

                    var cond = automation.CreatePropertyCondition(UIA.UIA_PropertyIds.UIA_ProcessIdPropertyId, proc.Id);
                    var win = automation.GetRootElement().FindFirst(UIA.TreeScope.TreeScope_Children, cond);
                    if (win is not null)
                    {
                        IntPtr nativeHwnd = IntPtr.Zero;
                        try { nativeHwnd = win.CurrentNativeWindowHandle; } catch { /* ignore */ }
                        return (win, nativeHwnd);
                    }
                }
                catch
                {
                    // Process may have exited or be elevated.
                }
            }
        }
        finally
        {
            foreach (var proc in processes)
            {
                proc.Dispose();
            }
        }

        return (null, IntPtr.Zero);
    }

    private static DetectedAudioFormat? ScanTreeForFormat(
        UIA.IUIAutomation automation,
        UIA.IUIAutomationElement root,
        bool restrictToTransportBar,
        out UIA.IUIAutomationElement? losslessButton,
        out DetectedAudioFormat? nonLosslessBadge)
    {
        losslessButton = null;
        nonLosslessBadge = null;

        try
        {
            UIA.tagRECT rootRect = default;
            bool hasRootRect = false;
            try
            {
                rootRect = root.CurrentBoundingRectangle;
                hasRootRect = (rootRect.bottom - rootRect.top) > 0;
            }
            catch
            {
                // Continue without geometry filtering if unavailable.
            }

            var textCond = automation.CreatePropertyCondition(
                UIA.UIA_PropertyIds.UIA_ControlTypePropertyId,
                UIA.UIA_ControlTypeIds.UIA_TextControlTypeId);
            var buttonCond = automation.CreatePropertyCondition(
                UIA.UIA_PropertyIds.UIA_ControlTypePropertyId,
                UIA.UIA_ControlTypeIds.UIA_ButtonControlTypeId);
            var customCond = automation.CreatePropertyCondition(
                UIA.UIA_PropertyIds.UIA_ControlTypePropertyId,
                UIA.UIA_ControlTypeIds.UIA_CustomControlTypeId);

            var condition = automation.CreateOrCondition(
                textCond,
                automation.CreateOrCondition(buttonCond, customCond));

            // Batch-fetch properties in one cross-process COM call.
            var cacheRequest = automation.CreateCacheRequest();
            cacheRequest.AddProperty(UIA.UIA_PropertyIds.UIA_NamePropertyId);
            cacheRequest.AddProperty(UIA.UIA_PropertyIds.UIA_HelpTextPropertyId);
            cacheRequest.AddProperty(UIA.UIA_PropertyIds.UIA_ControlTypePropertyId);
            cacheRequest.AddProperty(UIA.UIA_PropertyIds.UIA_BoundingRectanglePropertyId);

            var elements = root.FindAllBuildCache(UIA.TreeScope.TreeScope_Descendants, condition, cacheRequest);
            if (elements is null)
                return null;

            int length = elements.Length;
            int transportBottom = rootRect.top + TransportBarHeightPx;

            for (int i = 0; i < length; i++)
            {
                UIA.IUIAutomationElement el;
                string? name;
                string? helpText;
                int controlType;
                UIA.tagRECT rect;

                try
                {
                    el = elements.GetElement(i);
                    name = el.CachedName;
                    helpText = el.CachedHelpText;
                    controlType = el.CachedControlType;
                    rect = el.CachedBoundingRectangle;
                }
                catch
                {
                    continue;
                }

                // When scanning non-intrusively, ignore album/playlist body text below the top player bar
                // to prevent false positives from track titles or descriptions containing "kHz".
                if (restrictToTransportBar && hasRootRect && rect.top > transportBottom)
                {
                    continue;
                }

                if (FormatParser.TryParseFormatText(name, out var parsedFromName))
                    return parsedFromName with { Source = "UIA Name" };

                if (FormatParser.TryParseFormatText(helpText, out var parsedFromHelp))
                    return parsedFromHelp with { Source = "UIA Tooltip" };

                if (controlType == UIA.UIA_ControlTypeIds.UIA_ButtonControlTypeId &&
                    !string.IsNullOrWhiteSpace(name))
                {
                    if (losslessButton is null &&
                        (name.Contains("Lossless", StringComparison.OrdinalIgnoreCase) ||
                         name.Contains("Hi-Res", StringComparison.OrdinalIgnoreCase)))
                    {
                        losslessButton = el;
                    }
                    else if (nonLosslessBadge is null &&
                             FormatParser.TryParseNonLosslessBadge(name, out var badgeFormat))
                    {
                        nonLosslessBadge = badgeFormat;
                    }
                }
            }
        }
        catch
        {
            // UI tree can mutate mid-traversal when tracks change.
        }

        return null;
    }
}
