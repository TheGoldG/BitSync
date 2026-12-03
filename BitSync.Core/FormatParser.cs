using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BitSync.Core;

public static partial class FormatParser
{
    [GeneratedRegex(@"(\d{2})\s*-?\s*bit\s*[/,\s@|-]+\s*(\d{2,3}(?:\.\d+)?)\s*kHz", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex FormatRegex();

    [GeneratedRegex(@"(?<!\d)(\d{2,3}(?:\.\d+)?)\s*kHz\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SampleRateOnlyRegex();

    public static bool TryParseFormatText(string? text, out DetectedAudioFormat format)
    {
        format = default!;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var match = FormatRegex().Match(text);
        if (match.Success)
        {
            if (int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bitDepth) &&
                double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double kHz))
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

        var srMatch = SampleRateOnlyRegex().Match(text);
        if (srMatch.Success &&
            double.TryParse(srMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double kHzOnly))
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

        return false;
    }

    public static bool TryParseNonLosslessBadge(string? text, out DetectedAudioFormat format)
    {
        format = default!;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (text.Contains("Dolby Atmos", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Spatial Audio", StringComparison.OrdinalIgnoreCase))
        {
            format = new DetectedAudioFormat(24, 48000, "UIA Dolby Atmos", IsExact: false, Kind: AudioStreamKind.DolbyAtmos);
            return true;
        }

        if (text.Equals("AAC", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("High Quality (AAC", StringComparison.OrdinalIgnoreCase))
        {
            format = new DetectedAudioFormat(16, 44100, "UIA AAC", IsExact: false, Kind: AudioStreamKind.StandardLossy);
            return true;
        }

        return false;
    }

    public static bool IsValidAudioFormat(int bitDepth, int sampleRate) =>
        bitDepth is 16 or 24 or 32 && IsValidSampleRate(sampleRate);

    public static bool IsValidSampleRate(int sampleRate) =>
        sampleRate is 44100 or 48000 or 88200 or 96000 or 176400 or 192000 or 352800 or 384000;
}
