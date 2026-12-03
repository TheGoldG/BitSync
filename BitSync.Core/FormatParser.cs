using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BitSync.Core;

public static partial class FormatParser
{
    [GeneratedRegex(@"(\d{2})\s*-?\s*bit[\s/,\u00A0\u202F@|•·-]+(\d{2,3}(?:[.,]\d+)?)\s*kHz", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex FormatRegex();

    [GeneratedRegex(@"(?<!\d)(\d{2,3}(?:[.,]\d+)?)\s*kHz\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SampleRateOnlyRegex();

    public static bool TryParseFormatText(string? text, out DetectedAudioFormat format)
    {
        format = default!;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string normalized = text.Replace('\u00A0', ' ').Replace('\u202F', ' ');

        var match = FormatRegex().Match(normalized);
        if (match.Success)
        {
            string kHzRaw = match.Groups[2].Value.Replace(',', '.');
            if (int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bitDepth) &&
                double.TryParse(kHzRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out double kHz))
            {
                int sampleRate = (int)Math.Round(kHz * 1000.0);
                if (IsValidAudioFormat(bitDepth, sampleRate))
                {
                    var kind = sampleRate > 48000 ? AudioStreamKind.HiResLossless : AudioStreamKind.Lossless;
                    format = new DetectedAudioFormat(bitDepth, sampleRate, "UIA", IsExact: true, Kind: kind);
                    return true;
                }
            }

            return false;
        }

        var srMatch = SampleRateOnlyRegex().Match(normalized);
        if (srMatch.Success)
        {
            string kHzRaw = srMatch.Groups[1].Value.Replace(',', '.');
            if (double.TryParse(kHzRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out double kHzOnly))
            {
                int sampleRate = (int)Math.Round(kHzOnly * 1000.0);
                if (IsValidSampleRate(sampleRate))
                {
                    var kind = sampleRate > 48000 ? AudioStreamKind.HiResLossless : AudioStreamKind.Lossless;
                    // Bit depth is inferred (not explicitly read), so mark IsExact = false to avoid persisting a guess.
                    format = new DetectedAudioFormat(24, sampleRate, "UIA (kHz only)", IsExact: false, Kind: kind);
                    return true;
                }
            }
        }

        return false;
    }

    public static bool TryParseNonLosslessBadge(string? text, out DetectedAudioFormat format)
    {
        format = default!;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (text.Contains("Dolby Atmos", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Spatial Audio", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Dolby Audio", StringComparison.OrdinalIgnoreCase))
        {
            format = new DetectedAudioFormat(24, 48000, "UIA Dolby Atmos", IsExact: false, Kind: AudioStreamKind.DolbyAtmos);
            return true;
        }

        if (text.Equals("AAC", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("High Quality (AAC", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("AAC 256", StringComparison.OrdinalIgnoreCase))
        {
            format = new DetectedAudioFormat(16, 44100, "UIA AAC", IsExact: false, Kind: AudioStreamKind.StandardLossy);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Detects whether Apple Music's transport bar UI is still rendering the previous track's
    /// metadata right after an SMTC track transition, preventing stale badge caching.
    /// </summary>
    public static bool IsLikelyStaleTrackUi(
        IReadOnlyList<string> transportTexts,
        string? currentTitle,
        string? previousTitle)
    {
        if (transportTexts.Count == 0 ||
            string.IsNullOrWhiteSpace(currentTitle) ||
            string.IsNullOrWhiteSpace(previousTitle))
        {
            return false;
        }

        string cur = currentTitle.Trim();
        string prev = previousTitle.Trim();
        if (string.Equals(cur, prev, StringComparison.OrdinalIgnoreCase))
            return false;

        bool sawCurrent = false;
        bool sawPrevious = false;

        for (int i = 0; i < transportTexts.Count; i++)
        {
            string entry = transportTexts[i];
            if (string.IsNullOrWhiteSpace(entry))
                continue;

            if (MatchesTitle(entry, cur))
            {
                sawCurrent = true;
                break;
            }

            if (MatchesTitle(entry, prev))
            {
                sawPrevious = true;
            }
        }

        return !sawCurrent && sawPrevious;
    }

    private static bool MatchesTitle(string elementText, string title)
    {
        string trimmed = elementText.Trim();
        if (string.Equals(trimmed, title, StringComparison.OrdinalIgnoreCase))
            return true;

        // Only allow substring match when the title is long enough to avoid short-word false matches.
        return title.Length >= 4 && trimmed.Contains(title, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsValidAudioFormat(int bitDepth, int sampleRate) =>
        bitDepth is 16 or 24 or 32 && IsValidSampleRate(sampleRate);

    public static bool IsValidSampleRate(int sampleRate) =>
        sampleRate is 44100 or 48000 or 88200 or 96000 or 176400 or 192000 or 352800 or 384000;
}
